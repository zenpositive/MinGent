using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    sealed class SheetBook
    {
        const string S = OfficePackage.S, R = OfficePackage.R;
        public readonly SheetCalc Calc = new SheetCalc();
        public readonly OfficePackage Pkg;
        public readonly List<string> Parts = new List<string>(), Formats = new List<string>();

        public SheetBook(OfficePackage p)
        {
            Pkg = p;
            XmlDocument wb = p.Xml(p.Main);
            List<string> shared = new List<string>();
            foreach (OfficePackage.Rel r in p.Rels(p.Main))
            {
                if (r.External || !p.Has(r.Part)) continue;
                if (r.Type.EndsWith("/sharedStrings", StringComparison.Ordinal)) Strings(p.Bytes(r.Part), shared);
                if (r.Type.EndsWith("/styles", StringComparison.Ordinal)) Styles(p.Xml(r.Part));
            }
            XmlElement pr = OfficeXml.Child(wb.DocumentElement, S, "workbookPr");
            Calc.Date1904 = pr != null && (pr.GetAttribute("date1904") == "1" || pr.GetAttribute("date1904") == "true");
            List<string> all = new List<string>();
            foreach (XmlElement s in OfficeXml.All(wb, S, "sheet"))
            {
                all.Add(s.GetAttribute("name"));
                OfficePackage.Rel r = p.RelById(p.Main, s.GetAttribute("id", R));
                if (r == null || r.External || !p.Has(r.Part) || !r.Type.EndsWith("/worksheet", StringComparison.Ordinal)) continue;
                SheetGrid g = new SheetGrid { Name = s.GetAttribute("name"), Index = Calc.Sheets.Count, Hidden = s.GetAttribute("state").Length > 0 && s.GetAttribute("state") != "visible" };
                Calc.Sheets.Add(g);
                Parts.Add(r.Part);
            }
            foreach (XmlElement n in OfficeXml.All(wb, S, "definedName"))
            {
                string name = n.GetAttribute("name"), at = n.GetAttribute("localSheetId");
                int i;
                if (name.StartsWith("_xlnm.", StringComparison.OrdinalIgnoreCase) || n.InnerText.Length == 0) continue;
                if (at.Length > 0 && int.TryParse(at, out i) && i >= 0 && i < all.Count) Calc.Names[all[i] + "!" + name] = n.InnerText; else Calc.Names[name] = n.InnerText;
            }
            for (int i = 0; i < Calc.Sheets.Count; i++)
            {
                Cells(p.Bytes(Parts[i]), Calc.Sheets[i], shared);
                foreach (OfficePackage.Rel r in p.Rels(Parts[i])) if (!r.External && r.Type.EndsWith("/table", StringComparison.Ordinal) && p.Has(r.Part)) Table(p.Xml(r.Part).DocumentElement, Calc.Sheets[i]);
            }
        }

        static XmlReader Open(byte[] b) { return XmlReader.Create(new MemoryStream(b), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }); }

        static void Strings(byte[] b, List<string> l)
        {
            using (XmlReader r = Open(b))
            {
                StringBuilder now = null;
                bool ruby = false, held = false;
                while (held || r.Read())
                {
                    held = false;
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        if (r.LocalName == "si") { now = new StringBuilder(); if (r.IsEmptyElement) { l.Add(""); now = null; } }
                        else if (r.LocalName == "rPh") ruby = !r.IsEmptyElement;
                        else if (r.LocalName == "t" && now != null && !ruby && !r.IsEmptyElement) { now.Append(r.ReadElementContentAsString()); held = true; }
                    }
                    else if (r.NodeType == XmlNodeType.EndElement)
                    {
                        if (r.LocalName == "rPh") ruby = false;
                        else if (r.LocalName == "si" && now != null) { l.Add(now.ToString()); now = null; }
                    }
                }
            }
        }

        void Styles(XmlDocument d)
        {
            Dictionary<int, string> own = new Dictionary<int, string>();
            foreach (XmlElement f in OfficeXml.All(d, S, "numFmt")) { int id; if (int.TryParse(f.GetAttribute("numFmtId"), out id)) own[id] = f.GetAttribute("formatCode"); }
            XmlElement x = OfficeXml.Child(d.DocumentElement, S, "cellXfs");
            if (x == null) return;
            foreach (XmlElement f in OfficeXml.Children(x, S, "xf")) { int id; int.TryParse(f.GetAttribute("numFmtId"), out id); string c; Formats.Add(own.TryGetValue(id, out c) ? c : CellFormat.Code(id)); }
        }

        void Table(XmlElement t, SheetGrid g)
        {
            string[] p = t.GetAttribute("ref").Split(':');
            SheetTable s = new SheetTable { Name = t.GetAttribute("displayName"), Sheet = g };
            if (p.Length != 2 || !BookEdit.ParseRef(p[0], out s.C1, out s.R1) || !BookEdit.ParseRef(p[1], out s.C2, out s.R2)) return;
            if (t.GetAttribute("headerRowCount") == "0") s.Head = 0;
            int foot;
            if (int.TryParse(t.GetAttribute("totalsRowCount"), out foot)) s.Foot = foot;
            foreach (XmlElement c in OfficeXml.All(t.OwnerDocument, S, "tableColumn")) s.Columns.Add(Regex.Replace(c.GetAttribute("name"), "_x000a_", "\n", RegexOptions.IgnoreCase));
            Calc.Tables.Add(s);
        }

        static void Cells(byte[] b, SheetGrid g, List<string> shared)
        {
            Dictionary<string, SheetCell> masters = new Dictionary<string, SheetCell>();
            Dictionary<string, int[]> places = new Dictionary<string, int[]>();
            using (XmlReader r = Open(b))
            {
                int row = 0, col = -1;
                bool held = false;
                while (held || r.Read())
                {
                    held = false;
                    if (r.NodeType != XmlNodeType.Element) continue;
                    if (r.LocalName == "row") { int n; row = int.TryParse(r.GetAttribute("r"), out n) ? n : row + 1; col = -1; continue; }
                    if (r.LocalName != "c") continue;
                    string at = r.GetAttribute("r"), t = r.GetAttribute("t"), cm = r.GetAttribute("cm"), v = null, text = null, f = null, kind = null, si = null, area = null;
                    int c0, r0, style;
                    if (at != null && BookEdit.ParseRef(at, out c0, out r0)) { col = c0; row = r0; } else col++;
                    int.TryParse(r.GetAttribute("s"), out style);
                    bool formula = false;
                    if (!r.IsEmptyElement)
                    {
                        int deep = r.Depth;
                        r.Read();
                        while (r.Depth > deep)
                        {
                            if (r.NodeType == XmlNodeType.Element && r.LocalName == "v" && !r.IsEmptyElement) { v = r.ReadElementContentAsString(); continue; }
                            if (r.NodeType == XmlNodeType.Element && r.LocalName == "f")
                            {
                                formula = true;
                                kind = r.GetAttribute("t");
                                si = r.GetAttribute("si");
                                area = r.GetAttribute("ref");
                                if (!r.IsEmptyElement) { f = r.ReadElementContentAsString(); continue; }
                            }
                            else if (r.NodeType == XmlNodeType.Element && r.LocalName == "t" && !r.IsEmptyElement) { text = (text ?? "") + r.ReadElementContentAsString(); continue; }
                            r.Read();
                        }
                    }
                    if (v == null && text == null && !formula && style == 0) continue;
                    SheetCell c = g.Put(col, row);
                    c.Style = style;
                    double d;
                    int k;
                    if (t == "s") c.Value = v != null && int.TryParse(v, out k) && k >= 0 && k < shared.Count ? shared[k] : null;
                    else if (t == "inlineStr") c.Value = text ?? "";
                    else if (t == "str") c.Value = v ?? "";
                    else if (t == "b") c.Value = v == "1" || v == "true";
                    else if (t == "e") c.Value = XlError.Of(v ?? "") ?? XlError.Value;
                    else if (t == "d") c.Value = v != null && SheetCalc.When(v.Replace("T", " ").TrimEnd('Z'), out d) ? (object)d : v;
                    else if (v != null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) c.Value = d;
                    if (!formula || kind == "dataTable") continue;
                    if (kind == "shared" && si != null)
                    {
                        if (!string.IsNullOrEmpty(f)) { masters[si] = c; places[si] = new[] { col, row }; }
                        else
                        {
                            SheetCell m;
                            if (!masters.TryGetValue(si, out m)) continue;
                            try { if (m.Node == null) m.Node = SheetParser.Parse(m.Formula, places[si][0], places[si][1]); c.Node = m.Node; } catch (FormulaException) { }
                            f = Slide(m.Formula, col - places[si][0], row - places[si][1]);
                        }
                    }
                    if (string.IsNullOrEmpty(f)) continue;
                    c.Formula = XlsxWriter.Said(f);
                    c.Was = c.Value;
                    if (kind == "array")
                    {
                        c.Array = true;
                        c.Dynamic = !string.IsNullOrEmpty(cm) && cm != "0";
                        string[] p = (area ?? "").Split(':');
                        int c1, r1, c2, r2;
                        if (p.Length == 2 && BookEdit.ParseRef(p[0], out c1, out r1) && BookEdit.ParseRef(p[1], out c2, out r2)) { c.SpanCols = Math.Min(2000, c2 - c1 + 1); c.SpanRows = Math.Min(20000, r2 - r1 + 1); }
                    }
                }
            }
        }

        static readonly Regex Text = new Regex("\"(?:[^\"]|\"\")*\"|'(?:[^']|'')*'!", RegexOptions.CultureInvariant);
        static readonly Regex Ref = new Regex(@"(?<![A-Za-z0-9_.$])(\$?)([A-Za-z]{1,3})(\$?)(\d{1,7})(?![A-Za-z0-9_.(])", RegexOptions.CultureInvariant);

        public static string Slide(string f, int dc, int dr)
        {
            List<string> kept = new List<string>();
            string s = Text.Replace(f, delegate(Match m) { kept.Add(m.Value); return "\u0001" + (kept.Count - 1).ToString(CultureInfo.InvariantCulture) + "\u0002"; });
            s = Ref.Replace(s, delegate(Match m)
            {
                int c = BookEdit.ColIndex(m.Groups[2].Value), r = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
                if (m.Groups[1].Length == 0) c += dc;
                if (m.Groups[3].Length == 0) r += dr;
                return c < 0 || r < 1 ? "#REF!" : m.Groups[1].Value + OfficeChart.Col(c) + m.Groups[3].Value + r.ToString(CultureInfo.InvariantCulture);
            });
            return Regex.Replace(s, "\u0001(\\d+)\u0002", delegate(Match m) { return kept[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)]; });
        }

        public bool Formulas { get { foreach (SheetGrid g in Calc.Sheets) foreach (SheetCell c in g.Cells.Values) if (c.Formula != null) return true; return false; } }

        public void Trust()
        {
            foreach (SheetGrid g in Calc.Sheets)
                foreach (SheetCell c in g.Cells.Values)
                    if (c.Formula != null && c.Was != null && !(c.Was is XlError) && (c.Value is XlError || c.Problem != null))
                    {
                        c.Value = c.Was;
                        if (c.Problem == null) c.Problem = "it gives an error here, the file holds a value";
                        if (!c.Dynamic || c.Old == null) continue;
                        c.SpanRows = c.Old[0];
                        c.SpanCols = c.Old[1];
                        foreach (SheetCell o in g.Cells.Values) if (o.Of == c) o.Value = o.Was;
                    }
        }

        public bool Missing { get { foreach (SheetGrid g in Calc.Sheets) foreach (SheetCell c in g.Cells.Values) if (c.Formula != null && c.Was == null) return true; return false; } }

        public void Keep()
        {
            string cm = null;
            for (int i = 0; i < Parts.Count; i++)
            {
                bool any = false;
                foreach (SheetCell c in Calc.Sheets[i].Cells.Values)
                {
                    any |= c.Formula != null;
                    if (c.Dynamic) { if (cm == null) cm = SheetArrays.Meta(Pkg); break; }
                }
                if (any) Pkg.Put(Parts[i], Rewrite(Pkg.Bytes(Parts[i]), Calc.Sheets[i], cm));
            }
        }

        static void Added(XmlWriter w, XmlDocument doc, string prefix, int row, SortedDictionary<int, SheetCell> cells, int before)
        {
            foreach (int k in new List<int>(cells.Keys))
            {
                if (k >= before) break;
                XmlElement c = doc.CreateElement(prefix, "c", S);
                c.SetAttribute("r", BookEdit.Name(k, row));
                Say(c, cells[k].Value);
                c.WriteTo(w);
                cells.Remove(k);
            }
        }

        static void AddedRows(XmlWriter w, XmlDocument doc, string prefix, SortedDictionary<int, SortedDictionary<int, SheetCell>> rows, int before)
        {
            foreach (int n in new List<int>(rows.Keys))
            {
                if (n >= before) break;
                w.WriteStartElement(prefix, "row", S);
                w.WriteAttributeString("r", n.ToString(CultureInfo.InvariantCulture));
                Added(w, doc, prefix, n, rows[n], int.MaxValue);
                w.WriteEndElement();
                rows.Remove(n);
            }
        }

        static void Ranged(XmlElement c, SheetCell s, int col, int row, string cm)
        {
            XmlElement f = OfficeXml.Child(c, S, "f");
            if (f == null) return;
            if (!s.Dynamic)
            {
                string[] p = f.GetAttribute("ref").Split(':');
                int c1, r1, c2, r2;
                if (!BookEdit.ParseRef(p[0], out c1, out r1) || c1 == col && r1 == row) return;
                if (p.Length < 2 || !BookEdit.ParseRef(p[1], out c2, out r2)) { c2 = c1; r2 = r1; }
                f.SetAttribute("ref", BookEdit.Name(col, row) + (p.Length > 1 ? ":" + BookEdit.Name(col + c2 - c1, row + r2 - r1) : ""));
                return;
            }
            f.SetAttribute("t", "array");
            f.SetAttribute("ref", BookEdit.Name(col, row) + (s.SpanCols * (long)s.SpanRows > 1 ? ":" + BookEdit.Name(col + s.SpanCols - 1, row + s.SpanRows - 1) : ""));
            if (cm != null) c.SetAttribute("cm", cm);
        }

        static byte[] Rewrite(byte[] b, SheetGrid g, string cm)
        {
            SortedDictionary<int, SortedDictionary<int, SheetCell>> more = new SortedDictionary<int, SortedDictionary<int, SheetCell>>();
            foreach (KeyValuePair<long, SheetCell> kv in g.Cells)
            {
                if (!kv.Value.Spilled || kv.Value.Value == null) continue;
                int at = (int)(kv.Key >> 20);
                SortedDictionary<int, SheetCell> l;
                if (!more.TryGetValue(at, out l)) more[at] = l = new SortedDictionary<int, SheetCell>();
                l[(int)(kv.Key & 0xFFFFF)] = kv.Value;
            }
            string prefix = "";
            XmlDocument doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            using (MemoryStream to = new MemoryStream())
            {
                using (XmlReader r = Open(b))
                using (XmlWriter w = XmlWriter.Create(to, new XmlWriterSettings { Encoding = new UTF8Encoding(false), NewLineHandling = NewLineHandling.None }))
                {
                    r.Read();
                    int row = 0, col = -1;
                    while (!r.EOF)
                    {
                        SortedDictionary<int, SheetCell> here = null;
                        if (r.NodeType == XmlNodeType.Element && r.LocalName == "row")
                        {
                            int n;
                            row = int.TryParse(r.GetAttribute("r"), out n) ? n : row + 1;
                            col = -1;
                            prefix = r.Prefix;
                            if (more.Count > 0)
                            {
                                AddedRows(w, doc, prefix, more, row);
                                if (more.TryGetValue(row, out here))
                                {
                                    bool none = r.IsEmptyElement;
                                    w.WriteStartElement(r.Prefix, r.LocalName, r.NamespaceURI);
                                    while (r.MoveToNextAttribute()) if (r.LocalName != "spans") w.WriteAttributeString(r.Prefix, r.LocalName, r.NamespaceURI, r.Value);
                                    r.MoveToElement();
                                    if (none) { Added(w, doc, prefix, row, here, int.MaxValue); more.Remove(row); w.WriteEndElement(); }
                                    r.Read();
                                    continue;
                                }
                            }
                        }
                        if (more.Count > 0 && r.NodeType == XmlNodeType.EndElement)
                        {
                            if (r.LocalName == "row" && more.TryGetValue(row, out here)) { Added(w, doc, prefix, row, here, int.MaxValue); more.Remove(row); }
                            else if (r.LocalName == "sheetData") AddedRows(w, doc, prefix, more, int.MaxValue);
                        }
                        if (r.NodeType == XmlNodeType.Element && r.LocalName == "c" && r.NamespaceURI == S)
                        {
                            XmlElement c = (XmlElement)doc.ReadNode(r);
                            int c0, r0;
                            if (BookEdit.ParseRef(c.GetAttribute("r"), out c0, out r0)) { col = c0; row = r0; } else col++;
                            SheetCell s = g.At(col, row);
                            if (s != null && (s.Formula != null && s.State == 2 && s.Problem == null || s.Spilled)) Say(c, s.Value);
                            if (s != null && s.Formula != null && s.Array) Ranged(c, s, col, row, cm);
                            if (more.TryGetValue(row, out here)) { Added(w, doc, prefix, row, here, col); here.Remove(col); }
                            c.WriteTo(w);
                            continue;
                        }
                        switch (r.NodeType)
                        {
                            case XmlNodeType.Element:
                                w.WriteStartElement(r.Prefix, r.LocalName, r.NamespaceURI);
                                w.WriteAttributes(r, true);
                                if (r.IsEmptyElement) w.WriteEndElement();
                                break;
                            case XmlNodeType.Text: w.WriteString(r.Value); break;
                            case XmlNodeType.CDATA: w.WriteCData(r.Value); break;
                            case XmlNodeType.Whitespace: case XmlNodeType.SignificantWhitespace: w.WriteWhitespace(r.Value); break;
                            case XmlNodeType.EndElement: w.WriteFullEndElement(); break;
                            case XmlNodeType.XmlDeclaration: w.WriteStartDocument(true); break;
                            case XmlNodeType.Comment: w.WriteComment(r.Value); break;
                            case XmlNodeType.ProcessingInstruction: w.WriteProcessingInstruction(r.Name, r.Value); break;
                        }
                        r.Read();
                    }
                }
                return to.ToArray();
            }
        }

        static void Say(XmlElement c, object v)
        {
            foreach (string n in new[] { "v", "is" }) { XmlElement old = OfficeXml.Child(c, S, n); if (old != null) c.RemoveChild(old); }
            if (v == null) { c.RemoveAttribute("t"); return; }
            string t = v is string ? "str" : v is bool ? "b" : v is XlError ? "e" : null;
            if (t == null) c.RemoveAttribute("t"); else c.SetAttribute("t", t);
            XmlElement e = c.OwnerDocument.CreateElement(c.Prefix, "v", S);
            e.InnerText = v is double ? ((double)v).ToString("R", CultureInfo.InvariantCulture) : v is bool ? (bool)v ? "1" : "0" : Regex.Replace(v.ToString(), "[\\x00-\\x08\\x0B\\x0C\\x0E-\\x1F]", "");
            if (v is string && ((string)v).Length > 0 && (char.IsWhiteSpace(((string)v)[0]) || char.IsWhiteSpace(((string)v)[((string)v).Length - 1]))) e.SetAttribute("space", OfficePackage.XmlNs, "preserve");
            c.AppendChild(e);
        }

        static bool Blank(OfficePackage p)
        {
            foreach (OfficePackage.Rel rel in p.Rels(p.Main))
            {
                if (rel.External || !rel.Type.EndsWith("/worksheet", StringComparison.Ordinal) || !p.Has(rel.Part)) continue;
                using (XmlReader r = Open(p.Bytes(rel.Part)))
                {
                    bool formula = false, value = false, inside = false;
                    while (r.Read())
                    {
                        if (r.NodeType == XmlNodeType.Element) { inside = r.LocalName == "v" || r.LocalName == "is" || r.LocalName == "t"; if (r.LocalName == "c") formula = value = false; else if (r.LocalName == "f") formula = true; }
                        else if (inside && (r.NodeType == XmlNodeType.Text || r.NodeType == XmlNodeType.CDATA)) value = true;
                        else if (r.NodeType == XmlNodeType.EndElement && r.LocalName == "c" && formula && !value) return true;
                    }
                }
            }
            return false;
        }

        public static byte[] Solved(byte[] xlsx)
        {
            if (xlsx.Length > 30 * 1024 * 1024) return xlsx;
            try { return Blank(new OfficePackage(xlsx)) ? Worked(xlsx) : xlsx; }
            catch (OfficeException) { return xlsx; }
            catch (XmlException) { return xlsx; }
        }

        static byte[] Worked(byte[] xlsx)
        {
            try
            {
                SheetBook b = new SheetBook(new OfficePackage(xlsx));
                if (!b.Formulas) return xlsx;
                b.Calc.All();
                b.Trust();
                b.Keep();
                return b.Pkg.Save();
            }
            catch (OfficeException) { return xlsx; }
            catch (XmlException) { return xlsx; }
        }
    }
}
