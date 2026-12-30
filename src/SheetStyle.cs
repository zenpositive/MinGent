using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    sealed partial class BookEdit
    {
        static readonly string[] Order1 = { "sheetPr", "dimension", "sheetViews", "sheetFormatPr", "cols", "sheetData", "sheetCalcPr", "sheetProtection", "protectedRanges", "scenarios", "autoFilter", "sortState", "dataConsolidate", "customSheetViews", "mergeCells", "phoneticPr", "conditionalFormatting", "dataValidations", "hyperlinks", "printOptions", "pageMargins", "pageSetup", "headerFooter", "rowBreaks", "colBreaks", "customProperties", "cellWatches", "ignoredErrors", "smartTags", "drawing", "legacyDrawing", "legacyDrawingHF", "picture", "oleObjects", "controls", "webPublishItems", "tableParts", "extLst" };
        static readonly string[] Order2 = { "numFmts", "fonts", "fills", "borders", "cellStyleXfs", "cellXfs", "cellStyles", "dxfs", "tableStyles", "colors", "extLst" };
        static readonly string[] Order3 = { "fileVersion", "fileSharing", "workbookPr", "workbookProtection", "bookViews", "sheets", "functionGroups", "externalReferences", "definedNames", "calcPr", "oleSize", "customWorkbookViews", "pivotCaches", "extLst" };

        static XmlElement Slot(XmlElement root, string name, string[] order, bool again)
        {
            XmlElement had = again ? null : OfficeXml.Child(root, S, name);
            if (had != null) return had;
            int at = Array.IndexOf(order, name);
            XmlElement e = root.OwnerDocument.CreateElement(root.Prefix, name, S);
            XmlNode before = null;
            foreach (XmlNode n in root.ChildNodes) { XmlElement x = n as XmlElement; if (x != null && Array.IndexOf(order, x.LocalName) > at) { before = x; break; } }
            root.InsertBefore(e, before);
            return e;
        }

        string stylePart;

        XmlElement Styles()
        {
            if (stylePart == null) foreach (OfficePackage.Rel r in pkg.Rels(pkg.Main)) if (!r.External && r.Type.EndsWith("/styles", StringComparison.Ordinal) && pkg.Has(r.Part)) stylePart = r.Part;
            if (stylePart == null) throw new OfficeException("the workbook has no styles");
            pkg.Xml(stylePart);
            pkg.Touch(stylePart);
            return pkg.Xml(stylePart).DocumentElement;
        }

        static string Hex(string s, string what)
        {
            if (string.IsNullOrEmpty(s)) return null;
            System.Drawing.Color c = Workspace.ChartColors.Parse(s.Trim().TrimStart('#').Length == 6 && Regex.IsMatch(s.Trim(), "^#?[0-9A-Fa-f]{6}$") ? "#" + s.Trim().TrimStart('#') : s);
            if (c.IsEmpty) throw new OfficeException(what + " \"" + s + "\" is not a colour: use one like #1F6FEB");
            return "FF" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        sealed class Look
        {
            public bool? Bold, Italic, Underline, Strike, Wrap;
            public double Size;
            public string Color, Font, Fill, Align, Up, Format;
            public int Indent = -1, Turn = int.MinValue;
            public string Key(Dictionary<string, string> sides)
            {
                StringBuilder sb = new StringBuilder();
                foreach (object o in new object[] { Bold, Italic, Underline, Strike, Wrap, Size, Color, Font, Fill, Align, Up, Format, Indent, Turn }) sb.Append(o).Append('|');
                if (sides != null) foreach (string k in new[] { "left", "right", "top", "bottom" }) { string v; sb.Append(sides.TryGetValue(k, out v) ? v : "").Append('/'); }
                return sb.ToString();
            }
        }

        readonly Dictionary<string, int> restyled = new Dictionary<string, int>();

        static int Count(XmlElement holder, XmlElement add)
        {
            int n = 0;
            string want = add.OuterXml;
            foreach (XmlNode x in holder.ChildNodes) { if (!(x is XmlElement)) continue; if (((XmlElement)x).OuterXml == want) return n; n++; }
            holder.AppendChild(add);
            holder.SetAttribute("count", (n + 1).ToString(CultureInfo.InvariantCulture));
            return n;
        }

        static XmlElement Nth(XmlElement holder, int i)
        {
            foreach (XmlNode x in holder.ChildNodes) { if (!(x is XmlElement)) continue; if (i-- == 0) return (XmlElement)x; }
            return null;
        }

        static XmlElement Make(XmlElement root, string name, params string[] attrs)
        {
            XmlElement e = root.OwnerDocument.CreateElement(root.Prefix, name, S);
            for (int i = 0; i + 1 < attrs.Length; i += 2) e.SetAttribute(attrs[i], attrs[i + 1]);
            return e;
        }

        static int Num(XmlElement e, string a) { int v; return e != null && int.TryParse(e.GetAttribute(a), out v) ? v : 0; }

        int FormatId(XmlElement st, string code)
        {
            if (code == "General") return 0;
            for (int i = 0; i < 50; i++) if (CellFormat.Code(i) == code && i != 14) return i;
            if (code == "date") return 14;
            XmlElement f = Slot(st, "numFmts", Order2, false);
            int most = 163;
            foreach (XmlElement x in OfficeXml.Children(f, S, "numFmt")) { if (x.GetAttribute("formatCode") == code) return Num(x, "numFmtId"); most = Math.Max(most, Num(x, "numFmtId")); }
            f.AppendChild(Make(st, "numFmt", "numFmtId", (most + 1).ToString(CultureInfo.InvariantCulture), "formatCode", code));
            f.SetAttribute("count", OfficeXml.Children(f, S, "numFmt").Count.ToString(CultureInfo.InvariantCulture));
            return most + 1;
        }

        static XmlElement FontOf(XmlElement st, XmlElement was, Look l)
        {
            Dictionary<string, XmlElement> had = new Dictionary<string, XmlElement>();
            if (was != null) foreach (XmlNode n in was.ChildNodes) if (n is XmlElement) had[n.LocalName] = (XmlElement)n.CloneNode(true);
            Action<string, bool?> flag = delegate(string k, bool? on) { if (on == null) return; if (on.Value) had[k] = Make(st, k); else had.Remove(k); };
            flag("b", l.Bold);
            flag("i", l.Italic);
            flag("u", l.Underline);
            flag("strike", l.Strike);
            if (l.Size > 0) had["sz"] = Make(st, "sz", "val", l.Size.ToString("0.##", CultureInfo.InvariantCulture));
            if (l.Color != null) had["color"] = Make(st, "color", "rgb", l.Color);
            if (l.Font != null) { had["name"] = Make(st, "name", "val", l.Font); had.Remove("scheme"); had.Remove("family"); had.Remove("charset"); }
            XmlElement f = Make(st, "font");
            foreach (string k in new[] { "b", "i", "strike", "u", "vertAlign", "sz", "color", "name", "family", "charset", "scheme" }) if (had.ContainsKey(k)) f.AppendChild(had[k]);
            return f;
        }

        int Restyle(int s, Look l, Dictionary<string, string> sides)
        {
            string key = s + "#" + l.Key(sides);
            int id;
            if (restyled.TryGetValue(key, out id)) return id;
            XmlElement st = Styles(), xfs = Slot(st, "cellXfs", Order2, false), xf = Nth(xfs, s) ?? Nth(xfs, 0);
            xf = xf == null ? Make(st, "xf", "numFmtId", "0", "fontId", "0", "fillId", "0", "borderId", "0", "xfId", "0") : (XmlElement)xf.CloneNode(true);
            if (l.Bold != null || l.Italic != null || l.Underline != null || l.Strike != null || l.Size > 0 || l.Color != null || l.Font != null)
            {
                XmlElement fonts = Slot(st, "fonts", Order2, false);
                xf.SetAttribute("fontId", Count(fonts, FontOf(st, Nth(fonts, Num(xf, "fontId")), l)).ToString(CultureInfo.InvariantCulture));
                xf.SetAttribute("applyFont", "1");
            }
            if (l.Fill != null)
            {
                XmlElement fills = Slot(st, "fills", Order2, false);
                if (l.Fill == "none") xf.SetAttribute("fillId", "0");
                else
                {
                    XmlElement f = Make(st, "fill"), p = Make(st, "patternFill", "patternType", "solid");
                    p.AppendChild(Make(st, "fgColor", "rgb", l.Fill));
                    p.AppendChild(Make(st, "bgColor", "indexed", "64"));
                    f.AppendChild(p);
                    xf.SetAttribute("fillId", Count(fills, f).ToString(CultureInfo.InvariantCulture));
                }
                xf.SetAttribute("applyFill", "1");
            }
            if (sides != null && sides.Count > 0)
            {
                XmlElement borders = Slot(st, "borders", Order2, false), was = Nth(borders, Num(xf, "borderId")), b = Make(st, "border");
                foreach (string k in new[] { "left", "right", "top", "bottom", "diagonal" })
                {
                    string v;
                    XmlElement e = null, old = was == null ? null : OfficeXml.Child(was, S, k);
                    if (sides.TryGetValue(k, out v))
                    {
                        e = Make(st, k);
                        if (v != "none") { string[] q = v.Split(' '); e.SetAttribute("style", q[0]); e.AppendChild(Make(st, "color", "rgb", q[1])); }
                    }
                    b.AppendChild(e ?? (old != null ? (XmlElement)old.CloneNode(true) : Make(st, k)));
                }
                xf.SetAttribute("borderId", Count(borders, b).ToString(CultureInfo.InvariantCulture));
                xf.SetAttribute("applyBorder", "1");
            }
            if (l.Format != null) { xf.SetAttribute("numFmtId", FormatId(st, l.Format).ToString(CultureInfo.InvariantCulture)); xf.SetAttribute("applyNumberFormat", "1"); }
            if (l.Align != null || l.Up != null || l.Wrap != null || l.Indent >= 0 || l.Turn != int.MinValue)
            {
                XmlElement a = OfficeXml.Child(xf, S, "alignment");
                if (a == null) { a = Make(st, "alignment"); xf.PrependChild(a); }
                if (l.Align != null) a.SetAttribute("horizontal", l.Align);
                if (l.Up != null) a.SetAttribute("vertical", l.Up);
                if (l.Wrap != null) a.SetAttribute("wrapText", l.Wrap.Value ? "1" : "0");
                if (l.Indent >= 0) { a.SetAttribute("indent", l.Indent.ToString(CultureInfo.InvariantCulture)); if (!a.HasAttribute("horizontal")) a.SetAttribute("horizontal", "left"); }
                if (l.Turn != int.MinValue) a.SetAttribute("textRotation", (l.Turn < 0 ? 90 - l.Turn : l.Turn).ToString(CultureInfo.InvariantCulture));
                xf.SetAttribute("applyAlignment", "1");
            }
            return restyled[key] = Count(xfs, xf);
        }

        static bool? Flag(Dictionary<string, object> e, string k) { return OfficeArgs.Has(e, k) ? (bool?)OfficeArgs.Bool(e, k) : null; }

        static Look Read(Dictionary<string, object> e)
        {
            Look l = new Look { Bold = Flag(e, "bold"), Italic = Flag(e, "italic"), Underline = Flag(e, "underline"), Strike = Flag(e, "strike"), Wrap = Flag(e, "wrap"), Size = OfficeArgs.Num(e, "size", 0) };
            l.Color = Hex(OfficeArgs.Str(e, "color"), "color");
            l.Font = OfficeArgs.Str(e, "font");
            string fill = OfficeArgs.Str(e, "fill") ?? OfficeArgs.Str(e, "background");
            l.Fill = fill == null ? null : fill.Trim().ToLowerInvariant() == "none" ? "none" : Hex(fill, "fill");
            string a = (OfficeArgs.Str(e, "align") ?? "").Trim().ToLowerInvariant(), v = (OfficeArgs.Str(e, "valign") ?? "").Trim().ToLowerInvariant();
            if (a.Length > 0) l.Align = a == "center" || a == "centre" ? "center" : a == "right" || a == "left" || a == "justify" || a == "general" ? a : null;
            if (v.Length > 0) l.Up = v == "middle" || v == "center" ? "center" : v == "top" || v == "bottom" ? v : null;
            if (OfficeArgs.IsNumber(e, "indent")) l.Indent = Math.Max(0, Math.Min(15, OfficeArgs.Int(e, "indent", 0)));
            if (OfficeArgs.IsNumber(e, "rotate")) l.Turn = Math.Max(-90, Math.Min(90, OfficeArgs.Int(e, "rotate", 0)));
            l.Format = OfficeArgs.Str(e, "format") ?? OfficeArgs.Str(e, "number_format");
            return l;
        }

        static List<string> Ranges(Dictionary<string, object> e, string k)
        {
            object v;
            List<string> l = new List<string>();
            if (!e.TryGetValue(k, out v) || v == null) return l;
            Dictionary<string, object> inside = v as Dictionary<string, object>;
            if (inside != null) { foreach (string x in new[] { "range", "ranges", "cells", "ref" }) if (l.Count == 0) l.AddRange(Ranges(inside, x)); return l; }
            if (v is List<object>) foreach (object o in (List<object>)v) { if (o is Dictionary<string, object>) l.AddRange(Ranges(new Dictionary<string, object> { { k, o } }, k)); else l.Add(Convert.ToString(o, CultureInfo.InvariantCulture)); }
            else l.AddRange(Convert.ToString(v, CultureInfo.InvariantCulture).Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries));
            return l.ConvertAll<string>(delegate(string s) { s = s.Trim(); int cut = s.LastIndexOf('!'); return s.Substring(cut + 1).Replace("$", ""); });
        }

        static bool Spot(string s, XmlElement data, out int c1, out int r1, out int c2, out int r2, out bool cols, out bool rows)
        {
            cols = rows = false;
            c1 = r1 = c2 = r2 = 0;
            Match m = Regex.Match(s, @"^([A-Za-z]{1,3})(?::([A-Za-z]{1,3}))?$");
            if (m.Success) { cols = true; c1 = ColIndex(m.Groups[1].Value); c2 = m.Groups[2].Success ? ColIndex(m.Groups[2].Value) : c1; r1 = 1; r2 = Bottom(data); if (c2 < c1) { int t = c1; c1 = c2; c2 = t; } return true; }
            m = Regex.Match(s, @"^(\d{1,7})(?:[:-](\d{1,7}))?$");
            if (m.Success) { rows = true; r1 = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); r2 = m.Groups[2].Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : r1; c1 = 0; c2 = Right(data); if (r2 < r1) { int t = r1; r1 = r2; r2 = t; } return true; }
            return Area(s, out c1, out r1, out c2, out r2);
        }

        static int Bottom(XmlElement data) { int n = 1; foreach (XmlElement r in OfficeXml.Children(data, S, "row")) n = Math.Max(n, RowNo(r)); return n; }

        static int Right(XmlElement data) { int n = 0; foreach (XmlElement r in OfficeXml.Children(data, S, "row")) { XmlElement last = null; foreach (XmlElement c in OfficeXml.Children(r, S, "c")) last = c; if (last != null) n = Math.Max(n, CellCol(last)); } return n; }

        static readonly string[] Lines = { "thin", "medium", "thick", "double", "hair", "dotted", "dashed" };

        static Dictionary<string, string> Border(object v)
        {
            Dictionary<string, string> r = new Dictionary<string, string>();
            if (v == null) return r;
            Dictionary<string, object> d = v as Dictionary<string, object>;
            if (d != null) { foreach (KeyValuePair<string, object> kv in d) foreach (KeyValuePair<string, string> q in Border(kv.Key + " " + (kv.Value is bool ? (bool)kv.Value ? "" : "none" : Convert.ToString(kv.Value, CultureInfo.InvariantCulture)))) r[q.Key] = q.Value; return r; }
            string line = "thin", color = "FFBFC4CA";
            List<string> sides = new List<string>();
            foreach (string w in Convert.ToString(v, CultureInfo.InvariantCulture).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string x = w.ToLowerInvariant();
                if (Array.IndexOf(Lines, x) >= 0) line = x;
                else if (x == "none" || x == "false") line = "none";
                else if (x == "all" || x == "true" || x == "rows" || x == "columns" || x == "outline" || x == "box" || x == "top" || x == "bottom" || x == "left" || x == "right") sides.Add(x == "box" ? "outline" : x == "true" ? "all" : x);
                else if (x == "solid" || x == "1px" || x == "light" || x == "fine" || x == "normal" || x == "regular" || x == "single" || x == "line") { }
                else if (x == "heavy" || x == "bold" || x == "strong" || x == "2px") line = "medium";
                else if (x == "dash") line = "dashed";
                else if (x == "dot") line = "dotted";
                else color = Hex(w, "border");
            }
            if (sides.Count == 0) sides.Add("all");
            foreach (string s in sides) r[s] = line == "none" ? "none" : line + " " + color;
            return r;
        }

        const int MostStyled = 60000;

        public string Style(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e);
            List<string> at = Ranges(e, "range");
            if (at.Count == 0) at = Ranges(e, "cells");
            if (at.Count == 0) throw new OfficeException("format needs range, like \"A1:F1\", \"C:C\" or \"5\" for a row");
            Look l = Read(e);
            object bv;
            Dictionary<string, string> b = e.TryGetValue("border", out bv) || e.TryGetValue("borders", out bv) ? Border(bv) : new Dictionary<string, string>();
            if (l.Key(null) == new Look().Key(null) && b.Count == 0) throw new OfficeException("format has nothing to change: give bold, italic, size, color, fill, border, align, valign, wrap, indent, font or format (a number format like #,##0.00)");
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement data = Data(sd);
            Number(data);
            int touched = 0;
            foreach (string s in at)
            {
                int c1, r1, c2, r2;
                bool cols, rows;
                if (!Spot(s, data, out c1, out r1, out c2, out r2, out cols, out rows)) throw new OfficeException("\"" + s + "\" is not a range like A1:F1");
                if ((r2 - r1 + 1L) * (c2 - c1 + 1L) > MostStyled && !cols) throw new OfficeException(s + " is too big to format cell by cell: name whole columns, like C:F");
                Dictionary<int, XmlElement> have = new Dictionary<int, XmlElement>();
                foreach (XmlElement row in OfficeXml.Children(data, S, "row")) { int n = RowNo(row); if (n >= r1 && n <= r2) have[n] = row; }
                for (int r = r1; r <= r2; r++)
                {
                    XmlElement row;
                    if (!have.TryGetValue(r, out row)) { if (cols) continue; row = Row(data, r, true); }
                    if (rows && b.Count == 0) { row.SetAttribute("s", Restyle(Num(row, "s"), l, null).ToString(CultureInfo.InvariantCulture)); row.SetAttribute("customFormat", "1"); }
                    Dictionary<int, XmlElement> cells = new Dictionary<int, XmlElement>();
                    foreach (XmlElement c in OfficeXml.Children(row, S, "c")) cells[CellCol(c)] = c;
                    for (int c = c1; c <= c2; c++)
                    {
                        XmlElement cell;
                        if (!cells.TryGetValue(c, out cell)) { if (cols) continue; cell = Cell(row, c, true); }
                        Dictionary<string, string> sides = null;
                        if (b.Count > 0)
                        {
                            sides = new Dictionary<string, string>();
                            string v;
                            if (b.TryGetValue("all", out v)) foreach (string k in new[] { "left", "right", "top", "bottom" }) sides[k] = v;
                            if (b.TryGetValue("rows", out v)) sides["bottom"] = v;
                            if (b.TryGetValue("columns", out v) && c < c2) sides["right"] = v;
                            if ((b.TryGetValue("outline", out v) || b.TryGetValue("top", out v)) && r == r1) sides["top"] = v;
                            if ((b.TryGetValue("outline", out v) || b.TryGetValue("bottom", out v)) && r == r2) sides["bottom"] = v;
                            if ((b.TryGetValue("outline", out v) || b.TryGetValue("left", out v)) && c == c1) sides["left"] = v;
                            if ((b.TryGetValue("outline", out v) || b.TryGetValue("right", out v)) && c == c2) sides["right"] = v;
                        }
                        cell.SetAttribute("s", Restyle(Num(cell, "s"), l, sides).ToString(CultureInfo.InvariantCulture));
                        touched++;
                    }
                }
                if (cols) for (int c = c1; c <= Math.Min(c2, c1 + 200); c++) { XmlElement col = Column(sd, c); col.SetAttribute("style", Restyle(Num(col, "style"), l, null).ToString(CultureInfo.InvariantCulture)); }
            }
            pkg.Touch(sh.Part);
            return "Sheet " + sh.Name + ": formatted " + string.Join(", ", at.ToArray());
        }

        static XmlElement Column(XmlDocument sd, int c)
        {
            XmlElement cols = Slot(sd.DocumentElement, "cols", Order1, false), before = null;
            int n = c + 1;
            foreach (XmlElement x in OfficeXml.Children(cols, S, "col"))
            {
                int a = Num(x, "min"), b = Num(x, "max");
                if (n < a) { before = x; break; }
                if (n > b) continue;
                if (a == b) return x;
                XmlElement one = (XmlElement)x.CloneNode(true);
                one.SetAttribute("min", n.ToString(CultureInfo.InvariantCulture));
                one.SetAttribute("max", n.ToString(CultureInfo.InvariantCulture));
                if (n > a) { XmlElement left = (XmlElement)x.CloneNode(true); left.SetAttribute("max", (n - 1).ToString(CultureInfo.InvariantCulture)); cols.InsertBefore(left, x); }
                cols.InsertBefore(one, x);
                if (n < b) x.SetAttribute("min", (n + 1).ToString(CultureInfo.InvariantCulture)); else cols.RemoveChild(x);
                return one;
            }
            XmlElement made = Make(sd.DocumentElement, "col", "min", n.ToString(CultureInfo.InvariantCulture), "max", n.ToString(CultureInfo.InvariantCulture), "width", "9.14");
            cols.InsertBefore(made, before);
            return made;
        }

        public readonly HashSet<string> Sized = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public string Size(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement data = Data(sd);
            Number(data);
            object v;
            List<string> done = new List<string>();
            if (e.TryGetValue("columns", out v) && v is Dictionary<string, object>)
                foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)v)
                {
                    int c1, r1, c2, r2;
                    bool cols, rows;
                    if (!Spot(kv.Key.Trim(), data, out c1, out r1, out c2, out r2, out cols, out rows) || !cols) throw new OfficeException("columns wants letters, like {\"A\": 24, \"B:E\": 12}");
                    double wide = Graph.Number(kv.Value);
                    for (int c = c1; c <= Math.Min(c2, c1 + 400); c++)
                    {
                        XmlElement x = Column(sd, c);
                        if (double.IsNaN(wide)) { Sized.Remove(sh.Name + "!" + c); Fitted.Add(sh.Name + "!" + c); continue; }
                        if (wide <= 0) x.SetAttribute("hidden", "1");
                        else { x.SetAttribute("width", Math.Min(255, wide).ToString("0.##", CultureInfo.InvariantCulture)); x.SetAttribute("customWidth", "1"); x.RemoveAttribute("hidden"); }
                        Sized.Add(sh.Name + "!" + c);
                    }
                    done.Add("columns " + kv.Key);
                }
            else if (v is string) { for (int c = 0; c <= Right(data); c++) Fitted.Add(sh.Name + "!" + c); done.Add("all columns to fit"); }
            if (e.TryGetValue("rows", out v) && v is Dictionary<string, object>)
                foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)v)
                {
                    int c1, r1, c2, r2;
                    bool cols, rows;
                    if (!Spot(kv.Key.Trim(), data, out c1, out r1, out c2, out r2, out cols, out rows) || !rows || r2 - r1 > 5000) throw new OfficeException("rows wants numbers, like {\"1\": 30, \"2:20\": 18}");
                    double high = Graph.Number(kv.Value);
                    for (int r = r1; r <= r2; r++) { XmlElement x = Row(data, r, true); if (double.IsNaN(high)) Tall.Remove(sh.Name + "!" + r); else Tall.Add(sh.Name + "!" + r); if (double.IsNaN(high)) { x.RemoveAttribute("ht"); x.RemoveAttribute("customHeight"); } else if (high <= 0) x.SetAttribute("hidden", "1"); else { x.SetAttribute("ht", Math.Min(409, high).ToString("0.##", CultureInfo.InvariantCulture)); x.SetAttribute("customHeight", "1"); } }
                    done.Add("rows " + kv.Key);
                }
            if (done.Count == 0) throw new OfficeException("size needs columns {\"A\": 24} or rows {\"1\": 30}; \"auto\" fits columns to what is in them");
            pkg.Touch(sh.Part);
            return "Sheet " + sh.Name + ": sized " + string.Join(", ", done.ToArray());
        }

        public readonly HashSet<string> Fitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public string Merge(Dictionary<string, object> e, bool apart)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement m = Slot(sd.DocumentElement, "mergeCells", Order1, false);
            List<string> at = Ranges(e, "range");
            foreach (string s in at)
            {
                int c1, r1, c2, r2;
                if (!Area(s, out c1, out r1, out c2, out r2) || c1 == c2 && r1 == r2) throw new OfficeException("merge needs a range of cells, like A1:F1");
                foreach (XmlElement x in OfficeXml.Children(m, S, "mergeCell"))
                {
                    int a, b, c, d;
                    if (Area(x.GetAttribute("ref"), out a, out b, out c, out d) && a <= c2 && c >= c1 && b <= r2 && d >= r1) m.RemoveChild(x);
                }
                if (!apart) m.AppendChild(Make(sd.DocumentElement, "mergeCell", "ref", Name(c1, r1) + ":" + Name(c2, r2)));
            }
            int n = OfficeXml.Children(m, S, "mergeCell").Count;
            if (n == 0) sd.DocumentElement.RemoveChild(m); else m.SetAttribute("count", n.ToString(CultureInfo.InvariantCulture));
            pkg.Touch(sh.Part);
            return "Sheet " + sh.Name + ": " + (apart ? "split " : "merged ") + string.Join(", ", at.ToArray());
        }

        public string View(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement root = sd.DocumentElement, views = Slot(root, "sheetViews", Order1, false), v = OfficeXml.Child(views, S, "sheetView");
            if (v == null) { v = Make(root, "sheetView", "workbookViewId", "0"); views.AppendChild(v); }
            List<string> done = new List<string>();
            if (OfficeArgs.Has(e, "freeze"))
            {
                string at = OfficeArgs.Str(e, "freeze").Trim();
                foreach (string k in new[] { "pane", "selection" }) foreach (XmlElement x in OfficeXml.Children(v, S, k)) v.RemoveChild(x);
                int c = 0, r = 1;
                if (at.ToLowerInvariant() != "none" && at != "false")
                {
                    if (!ParseRef(at, out c, out r)) throw new OfficeException("freeze wants the first cell that scrolls, like A2 for a fixed first row or B5");
                    XmlElement p = Make(root, "pane");
                    if (c > 0) p.SetAttribute("xSplit", c.ToString(CultureInfo.InvariantCulture));
                    if (r > 1) p.SetAttribute("ySplit", (r - 1).ToString(CultureInfo.InvariantCulture));
                    string where = c > 0 && r > 1 ? "bottomRight" : c > 0 ? "topRight" : "bottomLeft";
                    p.SetAttribute("topLeftCell", at.ToUpperInvariant());
                    p.SetAttribute("activePane", where);
                    p.SetAttribute("state", "frozen");
                    if (c > 0 || r > 1) { v.PrependChild(p); v.InsertAfter(Make(root, "selection", "pane", where, "activeCell", at.ToUpperInvariant(), "sqref", at.ToUpperInvariant()), p); }
                }
                done.Add("fixed the part above and left of " + at.ToUpperInvariant());
            }
            if (OfficeArgs.Has(e, "grid")) { bool on = OfficeArgs.Bool(e, "grid"); if (on) v.RemoveAttribute("showGridLines"); else v.SetAttribute("showGridLines", "0"); done.Add(on ? "gridlines on" : "gridlines off"); }
            if (OfficeArgs.IsNumber(e, "zoom")) { v.SetAttribute("zoomScale", Math.Max(10, Math.Min(400, OfficeArgs.Int(e, "zoom", 100))).ToString(CultureInfo.InvariantCulture)); done.Add("zoom " + OfficeArgs.Str(e, "zoom") + " %"); }
            if (OfficeArgs.Has(e, "tab"))
            {
                XmlElement pr = Slot(root, "sheetPr", Order1, false), t = OfficeXml.Child(pr, S, "tabColor");
                if (t == null) { t = Make(root, "tabColor"); pr.PrependChild(t); }
                t.SetAttribute("rgb", Hex(OfficeArgs.Str(e, "tab"), "tab"));
                done.Add("tab colour");
            }
            if (OfficeArgs.Has(e, "filter"))
            {
                XmlElement old = OfficeXml.Child(root, S, "autoFilter");
                string f = OfficeArgs.Str(e, "filter");
                if (old != null) root.RemoveChild(old);
                int si = 0;
                foreach (Sheet s in Sheets()) { if (s.Name == sh.Name) break; si++; }
                XmlElement names = OfficeXml.Child(wb.DocumentElement, S, "definedNames");
                if (names != null) foreach (XmlElement n in OfficeXml.Children(names, S, "definedName")) if (n.GetAttribute("name") == "_xlnm._FilterDatabase" && n.GetAttribute("localSheetId") == si.ToString(CultureInfo.InvariantCulture)) names.RemoveChild(n);
                if (names != null && OfficeXml.Children(names, S, "definedName").Count == 0) wb.DocumentElement.RemoveChild(names);
                if (f != "none" && f != "false") { int a, b, c, d; if (!Area(f.Replace("$", ""), out a, out b, out c, out d)) throw new OfficeException("filter wants the table with its heading row, like A4:F40, or none"); Slot(root, "autoFilter", Order1, false).SetAttribute("ref", Name(a, b) + ":" + Name(c, d)); done.Add("filter on " + f); } else done.Add("filter off");
                pkg.Touch(pkg.Main);
            }
            if (OfficeArgs.Has(e, "rename"))
            {
                string to = OfficeArgs.Str(e, "rename").Trim();
                if (to.Length == 0 || to.Length > 31 || to.IndexOfAny(new[] { '[', ']', ':', '*', '?', '/', '\\' }) >= 0) throw new OfficeException("\"" + to + "\" can't be a sheet name");
                throw new OfficeException("a sheet can't be renamed here yet, because formulas point to its name. Make the sheet with the right name from the start");
            }
            if (OfficeArgs.Has(e, "hidden")) { if (OfficeArgs.Bool(e, "hidden")) sh.El.SetAttribute("state", "hidden"); else sh.El.RemoveAttribute("state"); pkg.Touch(pkg.Main); done.Add(OfficeArgs.Bool(e, "hidden") ? "hidden" : "shown"); }
            if (done.Count == 0) throw new OfficeException("view takes freeze, grid, zoom, tab, filter and hidden");
            pkg.Touch(sh.Part);
            return "Sheet " + sh.Name + ": " + string.Join(", ", done.ToArray());
        }

        int Extra(Look l)
        {
            XmlElement st = Styles(), all = Slot(st, "dxfs", Order2, false), d = Make(st, "dxf");
            if (l.Bold != null || l.Italic != null || l.Color != null || l.Strike != null) { XmlElement f = FontOf(st, null, l); d.AppendChild(f); }
            if (l.Fill != null && l.Fill != "none") { XmlElement f = Make(st, "fill"), p = Make(st, "patternFill"); p.AppendChild(Make(st, "bgColor", "rgb", l.Fill)); f.AppendChild(p); d.AppendChild(f); }
            return Count(all, d);
        }

        public string Condition(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement root = sd.DocumentElement;
            List<string> at = Ranges(e, "range");
            int c1, r1, c2, r2;
            if (at.Count == 0 || !Area(at[0], out c1, out r1, out c2, out r2)) throw new OfficeException("condition needs range, like D5:D40");
            string type = (OfficeArgs.Str(e, "type") ?? OfficeArgs.Str(e, "when") ?? (OfficeArgs.Has(e, "formula") ? "formula" : "")).Trim().ToLowerInvariant();
            int most = 0;
            foreach (XmlElement x in OfficeXml.All(sd, S, "cfRule")) most = Math.Max(most, Num(x, "priority"));
            XmlElement last = null;
            foreach (XmlElement x in OfficeXml.Children(root, S, "conditionalFormatting")) last = x;
            XmlElement cf = Slot(root, "conditionalFormatting", Order1, true), rule = Make(root, "cfRule", "priority", (most + 1).ToString(CultureInfo.InvariantCulture));
            cf.SetAttribute("sqref", string.Join(" ", at.ToArray()).ToUpperInvariant());
            cf.AppendChild(rule);
            Look l = Read(e);
            string value = OfficeArgs.Str(e, "value"), and = OfficeArgs.Str(e, "to") ?? OfficeArgs.Str(e, "and"), said = type;
            Action<string> form = delegate(string f) { XmlElement x = Make(root, "formula"); x.InnerText = f.TrimStart('='); rule.AppendChild(x); };
            Func<string, string> quote = delegate(string s) { double d; return s == null ? "\"\"" : s.StartsWith("=", StringComparison.Ordinal) ? s.Substring(1) : double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? s : "\"" + s.Replace("\"", "\"\"") + "\""; };
            if (type == "bar" || type == "bars" || type == "databar")
            {
                rule.SetAttribute("type", "dataBar");
                XmlElement b = Make(root, "dataBar");
                b.AppendChild(Make(root, "cfvo", "type", "num", "val", "0"));
                b.AppendChild(Make(root, "cfvo", "type", "max"));
                b.AppendChild(Make(root, "color", "rgb", l.Color ?? l.Fill ?? "FFBFD8C8"));
                rule.AppendChild(b);
            }
            else if (type == "scale" || type == "colorscale" || type == "heat")
            {
                rule.SetAttribute("type", "colorScale");
                object cs;
                List<string> colors = new List<string>();
                if (e.TryGetValue("colors", out cs) && cs is List<object>) foreach (object o in (List<object>)cs) colors.Add(Hex(Convert.ToString(o, CultureInfo.InvariantCulture), "colors"));
                if (colors.Count < 2) colors = new List<string> { "FFFFFFFF", l.Color ?? l.Fill ?? "FF9CCDB0" };
                XmlElement b = Make(root, "colorScale");
                b.AppendChild(Make(root, "cfvo", "type", "min"));
                if (colors.Count > 2) b.AppendChild(Make(root, "cfvo", "type", "percentile", "val", "50"));
                b.AppendChild(Make(root, "cfvo", "type", "max"));
                foreach (string c in colors.GetRange(0, Math.Min(3, colors.Count))) b.AppendChild(Make(root, "color", "rgb", c));
                rule.AppendChild(b);
            }
            else
            {
                string[] ops = { ">", "greaterThan", "<", "lessThan", ">=", "greaterThanOrEqual", "<=", "lessThanOrEqual", "=", "equal", "<>", "notEqual", "greater", "greaterThan", "above", "greaterThan", "less", "lessThan", "below", "lessThan", "equal", "equal", "equals", "equal", "not", "notEqual" };
                int k = -1;
                for (int i = 0; i < ops.Length; i += 2) if (ops[i] == type) k = i;
                Match m = Regex.Match(type, @"^(<=|>=|<>|<|>|=)\s*(.+)$");
                if (k < 0 && m.Success) { value = m.Groups[2].Value; for (int i = 0; i < ops.Length; i += 2) if (ops[i] == m.Groups[1].Value) k = i; }
                if (k >= 0) { rule.SetAttribute("type", "cellIs"); rule.SetAttribute("operator", ops[k + 1]); form(quote(value)); }
                else if (type == "between") { rule.SetAttribute("type", "cellIs"); rule.SetAttribute("operator", "between"); form(quote(value ?? OfficeArgs.Str(e, "from"))); form(quote(and)); }
                else if (type == "text" || type == "contains") { rule.SetAttribute("type", "containsText"); rule.SetAttribute("operator", "containsText"); rule.SetAttribute("text", value ?? ""); form("NOT(ISERROR(SEARCH(" + quote(value) + "," + Name(c1, r1) + ")))"); }
                else if (type == "duplicate" || type == "duplicates") rule.SetAttribute("type", "duplicateValues");
                else if (type == "top" || type == "bottom") { rule.SetAttribute("type", "top10"); if (type == "bottom") rule.SetAttribute("bottom", "1"); rule.SetAttribute("rank", OfficeArgs.IsNumber(e, "value") ? OfficeArgs.Int(e, "value", 10).ToString(CultureInfo.InvariantCulture) : "10"); }
                else if (type == "formula")
                {
                    string f = OfficeArgs.Str(e, "formula") ?? value, bad;
                    if (string.IsNullOrEmpty(f)) throw new OfficeException("condition of type formula needs formula, written for the first cell of the range, like =$D5<0");
                    if (!XlsxWriter.SafeFormula(f.TrimStart('='), out bad)) throw new OfficeException("the formula uses " + bad + ", which Mingent doesn't write");
                    rule.SetAttribute("type", "expression");
                    form(XlsxWriter.Stored(f.TrimStart('=')));
                }
                else { root.RemoveChild(cf); throw new OfficeException("condition type is bar, scale, >, <, >=, <=, =, <>, between, text, duplicate, top, bottom or formula"); }
                if (l.Color == null && l.Fill == null && l.Bold == null) { l.Color = "FFB42318"; l.Bold = true; }
                rule.SetAttribute("dxfId", Extra(l).ToString(CultureInfo.InvariantCulture));
            }
            pkg.Touch(sh.Part);
            return "Sheet " + sh.Name + ": " + type + " condition on " + string.Join(", ", at.ToArray());
        }

        public string Choices(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement root = sd.DocumentElement, all = Slot(root, "dataValidations", Order1, false);
            List<string> at = Ranges(e, "range");
            if (at.Count == 0) throw new OfficeException("choices needs range, like C5:C40");
            object v;
            XmlElement d = Make(root, "dataValidation", "allowBlank", "1", "showErrorMessage", "1");
            if (OfficeArgs.Has(e, "help")) { d.SetAttribute("showInputMessage", "1"); d.SetAttribute("prompt", OfficeArgs.Str(e, "help")); }
            d.SetAttribute("sqref", string.Join(" ", at.ToArray()).ToUpperInvariant());
            string said;
            if (e.TryGetValue("list", out v) && v != null)
            {
                string f;
                List<object> l = v as List<object>;
                if (l != null) { f = "\"" + string.Join(",", l.ConvertAll<string>(delegate(object o) { return Convert.ToString(o, CultureInfo.InvariantCulture).Replace(",", " ").Replace("\"", "'"); }).ToArray()) + "\""; if (f.Length > 257) throw new OfficeException("the list is too long to write into the cell: put it into cells and give list: \"=Lists!A2:A40\""); }
                else f = Convert.ToString(v, CultureInfo.InvariantCulture).TrimStart('=');
                d.SetAttribute("type", "list");
                XmlElement x = Make(root, "formula1");
                x.InnerText = f;
                d.AppendChild(x);
                said = "a list to choose from";
            }
            else if (OfficeArgs.Has(e, "from") || OfficeArgs.Has(e, "to"))
            {
                d.SetAttribute("type", "decimal");
                bool two = OfficeArgs.Has(e, "from") && OfficeArgs.Has(e, "to");
                if (!two) d.SetAttribute("operator", OfficeArgs.Has(e, "from") ? "greaterThanOrEqual" : "lessThanOrEqual");
                XmlElement x = Make(root, "formula1");
                x.InnerText = (OfficeArgs.Str(e, "from") ?? OfficeArgs.Str(e, "to")).TrimStart('=');
                d.AppendChild(x);
                if (two) { XmlElement y = Make(root, "formula2"); y.InnerText = OfficeArgs.Str(e, "to").TrimStart('='); d.AppendChild(y); }
                said = "only numbers in a range";
            }
            else throw new OfficeException("choices needs list: [\"Open\", \"Paid\"], list: \"=Lists!A2:A9\", or from and to for numbers");
            all.AppendChild(d);
            all.SetAttribute("count", OfficeXml.Children(all, S, "dataValidation").Count.ToString(CultureInfo.InvariantCulture));
            pkg.Touch(sh.Part);
            return "Sheet " + sh.Name + ": " + said + " in " + string.Join(", ", at.ToArray());
        }

        public string CellName(Dictionary<string, object> e)
        {
            string name = (OfficeArgs.Str(e, "name") ?? "").Trim(), at = (OfficeArgs.Str(e, "refers") ?? OfficeArgs.Str(e, "cell") ?? OfficeArgs.Str(e, "range") ?? "").Trim().TrimStart('=');
            if (!Regex.IsMatch(name, @"^[\p{L}_\\][\p{L}\d_.]*$") || Regex.IsMatch(name, @"^[A-Za-z]{1,3}\d+$")) throw new OfficeException("\"" + name + "\" can't be a name: use letters, digits and _, like Tax_rate");
            if (at.Length == 0) throw new OfficeException("name needs refers, like Inputs!B3");
            if (at.IndexOf('!') < 0) { Sheet sh = Pick(e); at = (Regex.IsMatch(sh.Name, @"^[A-Za-z_][A-Za-z0-9_.]*$") ? sh.Name : "'" + sh.Name.Replace("'", "''") + "'") + "!" + at; }
            int cut = at.LastIndexOf('!');
            string cells = Regex.Replace(at.Substring(cut + 1).Replace("$", ""), @"([A-Za-z]{1,3})(\d+)", "$$$1$$$2");
            XmlElement names = Slot(wb.DocumentElement, "definedNames", Order3, false);
            foreach (XmlElement n in OfficeXml.Children(names, S, "definedName")) if (string.Equals(n.GetAttribute("name"), name, StringComparison.OrdinalIgnoreCase) && !n.HasAttribute("localSheetId")) names.RemoveChild(n);
            XmlElement d = Make(wb.DocumentElement, "definedName", "name", name);
            d.InnerText = at.Substring(0, cut + 1) + cells;
            names.AppendChild(d);
            pkg.Touch(pkg.Main);
            return "Named " + d.InnerText + " " + name;
        }

        public string Print(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement root = sd.DocumentElement, page = Slot(root, "pageSetup", Order1, false);
            int si = 0;
            foreach (XmlElement x in OfficeXml.All(wb, S, "sheet")) { if (x == sh.El) break; si++; }
            List<string> done = new List<string>();
            if (!page.HasAttribute("paperSize")) page.SetAttribute("paperSize", OfficeArgs.Str(e, "paper") == "letter" ? "1" : "9");
            if (OfficeArgs.Has(e, "landscape")) { page.SetAttribute("orientation", OfficeArgs.Bool(e, "landscape") ? "landscape" : "portrait"); done.Add(OfficeArgs.Bool(e, "landscape") ? "landscape" : "portrait"); }
            string fit = (OfficeArgs.Str(e, "fit") ?? "").ToLowerInvariant();
            if (fit.Length > 0)
            {
                XmlElement pr = Slot(root, "sheetPr", Order1, false), f = OfficeXml.Child(pr, S, "pageSetUpPr");
                if (f == null) { f = Make(root, "pageSetUpPr"); pr.AppendChild(f); }
                f.SetAttribute("fitToPage", "1");
                page.SetAttribute("fitToWidth", "1");
                page.SetAttribute("fitToHeight", fit == "page" ? "1" : "0");
                done.Add(fit == "page" ? "on one page" : "one page wide");
            }
            Action<string, string> name = delegate(string key, string cells)
            {
                XmlElement names = Slot(wb.DocumentElement, "definedNames", Order3, false);
                foreach (XmlElement n in OfficeXml.Children(names, S, "definedName")) if (n.GetAttribute("name") == key && n.GetAttribute("localSheetId") == si.ToString(CultureInfo.InvariantCulture)) names.RemoveChild(n);
                XmlElement d = Make(wb.DocumentElement, "definedName", "name", key, "localSheetId", si.ToString(CultureInfo.InvariantCulture));
                d.InnerText = "'" + sh.Name.Replace("'", "''") + "'!" + cells;
                names.AppendChild(d);
                pkg.Touch(pkg.Main);
            };
            if (OfficeArgs.Has(e, "repeat")) { Match m = Regex.Match(OfficeArgs.Str(e, "repeat").Replace("$", ""), @"^(\d+)(?::(\d+))?$"); if (!m.Success) throw new OfficeException("repeat wants rows, like 1:4"); name("_xlnm.Print_Titles", "$" + m.Groups[1].Value + ":$" + (m.Groups[2].Success ? m.Groups[2].Value : m.Groups[1].Value)); done.Add("rows " + OfficeArgs.Str(e, "repeat") + " on every page"); }
            if (OfficeArgs.Has(e, "area")) { int a, b, c, d; if (!Area(OfficeArgs.Str(e, "area").Replace("$", ""), out a, out b, out c, out d)) throw new OfficeException("area wants cells, like A1:F40"); name("_xlnm.Print_Area", "$" + OfficeChart.Col(a) + "$" + b + ":$" + OfficeChart.Col(c) + "$" + d); done.Add("area " + OfficeArgs.Str(e, "area")); }
            if (OfficeArgs.Has(e, "header") || OfficeArgs.Has(e, "footer"))
            {
                XmlElement hf = Slot(root, "headerFooter", Order1, false);
                foreach (string k in new[] { "header", "footer" }) if (OfficeArgs.Has(e, k))
                    {
                        string tag = k == "header" ? "oddHeader" : "oddFooter", t = OfficeArgs.Str(e, k).Replace("&", "&&").Replace("{page}", "&P").Replace("{pages}", "&N").Replace("{file}", "&F").Replace("{sheet}", "&A").Replace("{date}", "&D");
                        XmlElement x = OfficeXml.Child(hf, S, tag);
                        if (x == null) { x = Make(root, tag); if (k == "header") hf.PrependChild(x); else hf.AppendChild(x); }
                        x.InnerText = "&L" + t;
                        done.Add(k);
                    }
            }
            pkg.Touch(sh.Part);
            return "Sheet " + sh.Name + ": prints " + (done.Count > 0 ? string.Join(", ", done.ToArray()) : "on A4");
        }

        public string Inputs(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement data = Data(sd);
            Number(data);
            int c1 = 0, r1 = 1, c2 = MostCols, r2 = MostRows, typed = 0, linked = 0;
            List<string> at = Ranges(e, "range");
            if (at.Count > 0 && !Area(at[0], out c1, out r1, out c2, out r2)) throw new OfficeException("inputs takes a range like B3:M20");
            Look blue = new Look { Color = "FF0000FF" }, green = new Look { Color = "FF007A33" };
            foreach (XmlElement row in OfficeXml.Children(data, S, "row"))
                foreach (XmlElement c in OfficeXml.Children(row, S, "c"))
                {
                    int col = CellCol(c), r = RowNo(row);
                    if (col < c1 || col > c2 || r < r1 || r > r2) continue;
                    string f = Formula(c), t = c.GetAttribute("t");
                    bool number = f == null && (t.Length == 0 || t == "n") && OfficeXml.Child(c, S, "v") != null, other = f != null && f.IndexOf('!') >= 0;
                    if (!number && !other) continue;
                    c.SetAttribute("s", Restyle(Num(c, "s"), number ? blue : green, null).ToString(CultureInfo.InvariantCulture));
                    if (number) typed++; else linked++;
                }
            pkg.Touch(sh.Part);
            return "Sheet " + sh.Name + ": " + typed + (typed == 1 ? " typed number" : " typed numbers") + " in blue" + (linked > 0 ? ", " + linked + (linked == 1 ? " link" : " links") + " to other sheets in green" : "");
        }

        public void Fit(SheetBook b, bool fresh)
        {
            XmlElement st = Styles(), fonts = Slot(st, "fonts", Order2, false), xfs = Slot(st, "cellXfs", Order2, false);
            Dictionary<int, double> big = new Dictionary<int, double>(), pushed = new Dictionary<int, double>();
            Dictionary<int, bool> wrapped = new Dictionary<int, bool>();
            int n = 0;
            foreach (XmlElement xf in OfficeXml.Children(xfs, S, "xf"))
            {
                XmlElement f = Nth(fonts, Num(xf, "fontId")), sz = f == null ? null : OfficeXml.Child(f, S, "sz"), al = OfficeXml.Child(xf, S, "alignment");
                double size;
                if (sz == null || !double.TryParse(sz.GetAttribute("val"), NumberStyles.Float, CultureInfo.InvariantCulture, out size)) size = 11;
                big[n] = size / 11 * (f != null && OfficeXml.Child(f, S, "b") != null ? 1.07 : 1);
                wrapped[n] = al != null && al.GetAttribute("wrapText") == "1";
                pushed[n] = al == null ? 0 : Num(al, "indent") * 1.4;
                n++;
            }
            foreach (Sheet sh in Sheets())
            {
                SheetGrid g = b.Calc.Sheet(sh.Name);
                if (g == null) continue;
                bool mine = fresh || Fresh.Contains(sh.Name);
                XmlDocument sd = pkg.Xml(sh.Part);
                HashSet<long> joined = new HashSet<long>(MinGent.Workspace.LongKeys.Mixed);
                foreach (XmlElement m in OfficeXml.All(sd, S, "mergeCell")) { int c1, r1, c2, r2; if (Area(m.GetAttribute("ref"), out c1, out r1, out c2, out r2) && c2 > c1) joined.Add(SheetGrid.Key(c1, r1)); }
                Dictionary<int, double> need = new Dictionary<int, double>(), numbers = new Dictionary<int, double>();
                Dictionary<int, int> many = new Dictionary<int, int>();
                Dictionary<int, double> cut = new Dictionary<int, double>();
                foreach (KeyValuePair<long, SheetCell> kv in g.Cells) if (kv.Value.Value != null) { int row = (int)(kv.Key >> 20), had; many.TryGetValue(row, out had); many[row] = had + 1; }
                foreach (KeyValuePair<long, SheetCell> kv in g.Cells)
                {
                    int col = (int)(kv.Key & 0xFFFFF), row = (int)(kv.Key >> 20);
                    SheetCell s = kv.Value;
                    if (s.Value == null || joined.Contains(kv.Key)) continue;
                    string c;
                    double k;
                    string t = CellFormat.Show(s.Value, s.Style < b.Formats.Count ? b.Formats[s.Style] : "General", CultureInfo.InvariantCulture, out c).Replace("\u0002", " ");
                    double w = XlsxWriter.Units(t) * (big.TryGetValue(s.Style, out k) ? k : 1) + 2 + (pushed.TryGetValue(s.Style, out k) ? k : 0);
                    bool wrap;
                    if (s.Value is double || s.Value is bool) numbers[col] = Math.Max(numbers.ContainsKey(col) ? numbers[col] : 0, w);
                    else if (!(wrapped.TryGetValue(s.Style, out wrap) && wrap)) { HashSet<int> rows; SheetCell side = g.At(col + 1, row); if (!mine && Rows.TryGetValue(sh.Name, out rows) && rows.Contains(row) && side != null && side.Value != null) cut[col] = Math.Max(cut.ContainsKey(col) ? cut[col] : 0, Math.Min(40, w)); }
                    if (s.Value is string && !(wrapped.TryGetValue(s.Style, out wrap) && wrap)) { SheetCell next = g.At(col + 1, row); if (many[row] > 1 && (next != null && next.Value != null || w < 40)) need[col] = Math.Max(need.ContainsKey(col) ? need[col] : 0, Math.Min(60, w)); }
                }
                bool ch = false;
                HashSet<int> all = new HashSet<int>(numbers.Keys);
                foreach (int c in need.Keys) all.Add(c);
                foreach (int col in all)
                {
                    string key = sh.Name + "!" + col;
                    bool fit = Fitted.Contains(key) || mine && !Sized.Contains(key);
                    double a = numbers.ContainsKey(col) ? numbers[col] : 0, t = need.ContainsKey(col) ? need[col] : 0;
                    if (!fit && a == 0 && !cut.ContainsKey(col)) continue;
                    XmlElement x = Column(sd, col);
                    double had;
                    if (!double.TryParse(x.GetAttribute("width"), NumberStyles.Float, CultureInfo.InvariantCulture, out had)) had = 9.14;
                    double want = fit ? Math.Max(8.43, Math.Max(a, t)) : Math.Max(Math.Max(had, a), cut.ContainsKey(col) ? cut[col] : 0);
                    if (Math.Abs(want - had) < 0.05 || x.GetAttribute("hidden") == "1") continue;
                    x.SetAttribute("width", want.ToString("0.##", CultureInfo.InvariantCulture));
                    x.SetAttribute("customWidth", "1");
                    ch = true;
                }
                if (ch) pkg.Touch(sh.Part);
                Heights(b, sh, sd, g, mine, xfs, fonts, wrapped);
            }
        }

        public readonly HashSet<string> Tall = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static double Wide(XmlDocument sd, int col)
        {
            XmlElement cols = OfficeXml.Child(sd.DocumentElement, S, "cols");
            double w = 9.14;
            if (cols != null) foreach (XmlElement x in OfficeXml.Children(cols, S, "col")) if (Num(x, "min") <= col + 1 && Num(x, "max") >= col + 1) { if (x.GetAttribute("hidden") == "1") return 0; double v; if (double.TryParse(x.GetAttribute("width"), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) w = v; }
            return Math.Truncate(w * 7 + 5);
        }

        void Heights(SheetBook b, Sheet sh, XmlDocument sd, SheetGrid g, bool mine, XmlElement xfs, XmlElement fonts, Dictionary<int, bool> wrapped)
        {
            HashSet<int> touched;
            Rows.TryGetValue(sh.Name, out touched);
            if (!mine && touched == null) return;
            SortedDictionary<int, List<KeyValuePair<int, SheetCell>>> rows = new SortedDictionary<int, List<KeyValuePair<int, SheetCell>>>();
            int last = 0;
            foreach (KeyValuePair<long, SheetCell> kv in g.Cells)
            {
                if (kv.Value.Value == null || kv.Value.Value is string && ((string)kv.Value.Value).Length == 0) continue;
                int col = (int)(kv.Key & 0xFFFFF), row = (int)(kv.Key >> 20);
                List<KeyValuePair<int, SheetCell>> l;
                if (!rows.TryGetValue(row, out l)) rows[row] = l = new List<KeyValuePair<int, SheetCell>>();
                l.Add(new KeyValuePair<int, SheetCell>(col, kv.Value));
                last = Math.Max(last, col);
            }
            if (rows.Count == 0 || rows.Count > 20000) return;
            Dictionary<long, int[]> joined = new Dictionary<long, int[]>(MinGent.Workspace.LongKeys.Mixed);
            foreach (XmlElement m in OfficeXml.All(sd, S, "mergeCell")) { int c1, r1, c2, r2; if (Area(m.GetAttribute("ref"), out c1, out r1, out c2, out r2)) joined[SheetGrid.Key(c1, r1)] = new[] { c2, r2 }; }
            Dictionary<int, double> px = new Dictionary<int, double>();
            Func<int, int, double> span = delegate(int from, int to) { double w = 0; for (int c = from; c <= to; c++) { double one; if (!px.TryGetValue(c, out one)) px[c] = one = Wide(sd, c); w += one; } return w; };
            Dictionary<int, SheetFace> faces = new Dictionary<int, SheetFace>();
            Dictionary<int, int> styles = new Dictionary<int, int>();
            XmlElement data = Data(sd);
            bool changed = false;
            using (Bitmap one = new Bitmap(1, 1))
            using (Graphics q = Graphics.FromImage(one))
            using (SheetFonts letters = new SheetFonts(1))
                foreach (KeyValuePair<int, List<KeyValuePair<int, SheetCell>>> r in rows)
                {
                    if (!mine && !touched.Contains(r.Key)) continue;
                    XmlElement row = null;
                    bool firm = Tall.Contains(sh.Name + "!" + r.Key), merged = false;
                    double need = 0, line = 0;
                    foreach (KeyValuePair<int, SheetCell> kv in r.Value)
                    {
                        string t = kv.Value.Value as string;
                        int style = kv.Value.Style, to = kv.Key;
                        SheetFace face;
                        if (!faces.TryGetValue(style, out face)) faces[style] = face = Face(xfs, fonts, style);
                        line = Math.Max(line, SheetLook.Line(face.Size));
                        if (t == null) continue;
                        bool wrap;
                        wrapped.TryGetValue(style, out wrap);
                        int[] join;
                        if (joined.TryGetValue(SheetGrid.Key(kv.Key, r.Key), out join)) { if (join[1] > r.Key) continue; to = join[0]; if (wrap && to > kv.Key) merged = true; }
                        else if (mine && r.Value.Count == 1 && last > kv.Key)
                        {
                            double wide = letters.Width(q, t.Replace("\n", " "), letters.Of(face, face.Bold, face.Italic)), own = span(kv.Key, kv.Key);
                            if (wide > own - 6 && (wrap || wide > span(kv.Key, last) - 6))
                            {
                                while (to < last && span(kv.Key, to) < 640) to++;
                                if (to > kv.Key)
                                {
                                    Merge(new Dictionary<string, object> { { "sheet", sh.Name }, { "range", Name(kv.Key, r.Key) + ":" + Name(to, r.Key) } }, false);
                                    int s;
                                    if (!styles.TryGetValue(style, out s)) styles[style] = s = Restyle(style, new Look { Wrap = true, Up = "top" }, null);
                                    if (row == null) row = Row(data, r.Key, true);
                                    foreach (XmlElement c in OfficeXml.Children(row, S, "c")) if (CellCol(c) == kv.Key) c.SetAttribute("s", s.ToString(CultureInfo.InvariantCulture));
                                    wrap = merged = changed = true;
                                }
                            }
                        }
                        if (wrap) need = Math.Max(need, letters.Lines(q, t, face, (float)Math.Max(8, (span(kv.Key, to) - 6) * .97)).Count * SheetLook.Line(face.Size));
                    }
                    if (mine && !merged && r.Value.Count == 1 && r.Value[0].Value.Value is string)
                    {
                        List<KeyValuePair<int, SheetCell>> next;
                        XmlElement xf = Nth(xfs, r.Value[0].Value.Style);
                        if (xf != null && Num(xf, "fillId") > 1 && rows.TryGetValue(r.Key + 1, out next) && next.Count > 1)
                        {
                            int right = 0;
                            foreach (KeyValuePair<int, SheetCell> kv in next) right = Math.Max(right, kv.Key);
                            if (row == null) row = Row(data, r.Key, true);
                            for (int c = r.Value[0].Key + 1; c <= right; c++)
                            {
                                XmlElement x = Cell(row, c, true);
                                if (Num(x, "s") == 0) { x.SetAttribute("s", r.Value[0].Value.Style.ToString(CultureInfo.InvariantCulture)); changed = true; }
                            }
                        }
                    }
                    double high = Math.Min(409, Math.Ceiling(need * .75)), had;
                    if (row == null) row = Row(data, r.Key, true);
                    if (!double.TryParse(row.GetAttribute("ht"), NumberStyles.Float, CultureInfo.InvariantCulture, out had)) had = 0;
                    bool set = row.GetAttribute("customHeight") == "1";
                    if (need <= line * 1.2 && !merged) { if (mine && !firm && set) { row.RemoveAttribute("ht"); row.RemoveAttribute("customHeight"); changed = true; } continue; }
                    if (firm && had >= high || !mine && !set && !merged) continue;
                    row.SetAttribute("ht", high.ToString("0.##", CultureInfo.InvariantCulture));
                    if (merged || firm || !mine) row.SetAttribute("customHeight", "1"); else row.RemoveAttribute("customHeight");
                    changed = true;
                }
            if (changed) pkg.Touch(sh.Part);
        }

        static SheetFace Face(XmlElement xfs, XmlElement fonts, int style)
        {
            SheetFace f = new SheetFace();
            XmlElement xf = Nth(xfs, style), x = xf == null ? null : Nth(fonts, Num(xf, "fontId"));
            if (x == null) return f;
            XmlElement name = OfficeXml.Child(x, S, "name"), size = OfficeXml.Child(x, S, "sz");
            if (name != null && name.GetAttribute("val").Length > 0) f.Name = name.GetAttribute("val");
            double v;
            if (size != null && double.TryParse(size.GetAttribute("val"), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) f.Size = v;
            f.Bold = OfficeXml.Child(x, S, "b") != null;
            f.Italic = OfficeXml.Child(x, S, "i") != null;
            return f;
        }
    }
}
