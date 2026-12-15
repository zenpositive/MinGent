using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    sealed class BookEdit
    {
        const string S = OfficePackage.S, R = OfficePackage.R, A = OfficePackage.A, C = OfficePackage.C, XDR = OfficePackage.XDR;
        const int MostRows = 1048576, MostCols = 16384;
        readonly OfficePackage pkg;
        readonly XmlDocument wb;
        List<string> shared;
        string sharedPart;
        public readonly HashSet<string> Touched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool unshared;

        public BookEdit(OfficePackage p)
        {
            pkg = p;
            wb = p.Xml(p.Main);
            foreach (OfficePackage.Rel r in p.Rels(p.Main))
                if (!r.External && r.Type.EndsWith("/sharedStrings", StringComparison.Ordinal) && p.Has(r.Part)) sharedPart = r.Part;
        }

        sealed class Sheet
        {
            public string Name, Part, Rid;
            public XmlElement El;
        }

        List<Sheet> Sheets()
        {
            List<Sheet> l = new List<Sheet>();
            foreach (XmlElement s in OfficeXml.All(wb, S, "sheet"))
            {
                string rid = s.GetAttribute("id", R);
                OfficePackage.Rel r = pkg.RelById(pkg.Main, rid);
                if (r == null || r.External || !pkg.Has(r.Part) || !r.Type.EndsWith("/worksheet", StringComparison.Ordinal)) continue;
                l.Add(new Sheet { Name = s.GetAttribute("name"), Part = r.Part, Rid = rid, El = s });
            }
            return l;
        }

        Sheet Pick(Dictionary<string, object> e)
        {
            List<Sheet> ss = Sheets();
            if (ss.Count == 0) throw new OfficeException("the workbook has no worksheets");
            string want = OfficeArgs.Str(e, "sheet");
            if (string.IsNullOrEmpty(want)) return ss[0];
            foreach (Sheet s in ss) if (string.Equals(s.Name, want.Trim(), StringComparison.OrdinalIgnoreCase)) return s;
            int n;
            if (int.TryParse(want.Trim(), out n) && n >= 1 && n <= ss.Count) return ss[n - 1];
            List<string> names = new List<string>();
            foreach (Sheet s in ss) names.Add(s.Name);
            throw new OfficeException("there is no sheet \"" + want + "\". Sheets: " + string.Join(", ", names.ToArray()));
        }

        List<string> Shared()
        {
            if (shared != null) return shared;
            shared = new List<string>();
            if (sharedPart == null) return shared;
            foreach (XmlElement si in OfficeXml.Children(pkg.Xml(sharedPart).DocumentElement, S, "si")) shared.Add(SiText(si));
            return shared;
        }

        static string SiText(XmlElement si)
        {
            StringBuilder sb = new StringBuilder();
            foreach (XmlNode n in si.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e == null) continue;
                if (e.LocalName == "t") sb.Append(e.InnerText);
                else if (e.LocalName == "r") { XmlElement t = OfficeXml.Child(e, S, "t"); if (t != null) sb.Append(t.InnerText); }
            }
            return sb.ToString();
        }

        public static bool ParseRef(string s, out int col, out int row)
        {
            col = -1; row = -1;
            Match m = Regex.Match(s ?? "", @"^\$?([A-Za-z]{1,3})\$?(\d{1,7})$");
            if (!m.Success) return false;
            col = ColIndex(m.Groups[1].Value);
            row = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            return col >= 0 && col < MostCols && row >= 1 && row <= MostRows;
        }

        public static int ColIndex(string letters)
        {
            int c = 0;
            foreach (char ch in letters.ToUpperInvariant()) c = c * 26 + (ch - 'A' + 1);
            return c - 1;
        }

        public static string Name(int col, int row) { return OfficeChart.Col(col) + row.ToString(CultureInfo.InvariantCulture); }

        static bool Area(string s, out int c1, out int r1, out int c2, out int r2)
        {
            c2 = r2 = -1;
            string[] p = (s ?? "").Trim().Split(':');
            if (!ParseRef(p[0], out c1, out r1)) return false;
            if (p.Length == 1) { c2 = c1; r2 = r1; return true; }
            if (p.Length != 2 || !ParseRef(p[1], out c2, out r2)) return false;
            if (c2 < c1) { int t = c1; c1 = c2; c2 = t; }
            if (r2 < r1) { int t = r1; r1 = r2; r2 = t; }
            return true;
        }

        static XmlElement Data(XmlDocument sd)
        {
            XmlElement d = OfficeXml.Child(sd.DocumentElement, S, "sheetData");
            if (d == null) throw new OfficeException("the sheet has no cell data");
            return d;
        }

        static int RowNo(XmlElement row)
        {
            int r;
            return int.TryParse(row.GetAttribute("r"), out r) ? r : -1;
        }

        static void Number(XmlElement data)
        {
            int last = 0;
            foreach (XmlElement row in OfficeXml.Children(data, S, "row"))
            {
                int r = RowNo(row);
                if (r < 0) { r = last + 1; row.SetAttribute("r", r.ToString(CultureInfo.InvariantCulture)); }
                last = r;
                int lastCol = -1;
                foreach (XmlElement c in OfficeXml.Children(row, S, "c"))
                {
                    int col, rr;
                    if (!ParseRef(c.GetAttribute("r"), out col, out rr)) { col = lastCol + 1; c.SetAttribute("r", Name(col, r)); }
                    lastCol = col;
                }
            }
        }

        static XmlElement Row(XmlElement data, int r, bool create)
        {
            XmlElement before = null;
            foreach (XmlElement row in OfficeXml.Children(data, S, "row"))
            {
                int n = RowNo(row);
                if (n == r) return row;
                if (n > r) { before = row; break; }
            }
            if (!create) return null;
            XmlElement nr = data.OwnerDocument.CreateElement(data.Prefix, "row", S);
            nr.SetAttribute("r", r.ToString(CultureInfo.InvariantCulture));
            data.InsertBefore(nr, before);
            return nr;
        }

        static int CellCol(XmlElement c)
        {
            int col, row;
            return ParseRef(c.GetAttribute("r"), out col, out row) ? col : -1;
        }

        static XmlElement Cell(XmlElement row, int col, bool create)
        {
            XmlElement before = null;
            foreach (XmlElement c in OfficeXml.Children(row, S, "c"))
            {
                int n = CellCol(c);
                if (n == col) return c;
                if (n > col) { before = c; break; }
            }
            if (!create) return null;
            XmlElement nc = row.OwnerDocument.CreateElement(row.Prefix, "c", S);
            nc.SetAttribute("r", Name(col, RowNo(row)));
            row.InsertBefore(nc, before);
            XmlAttribute spans = row.GetAttributeNode("spans");
            if (spans != null) row.RemoveAttribute("spans");
            return nc;
        }

        string Value(XmlElement c)
        {
            if (c == null) return "";
            string t = c.GetAttribute("t");
            XmlElement v = OfficeXml.Child(c, S, "v");
            if (t == "inlineStr")
            {
                XmlElement isEl = OfficeXml.Child(c, S, "is");
                return isEl != null ? SiText(isEl) : "";
            }
            if (v == null) return "";
            string raw = v.InnerText;
            if (t == "s")
            {
                int i;
                List<string> sh = Shared();
                return int.TryParse(raw, out i) && i >= 0 && i < sh.Count ? sh[i] : "";
            }
            if (t == "b") return raw == "1" ? "TRUE" : "FALSE";
            if (t == "str" || t == "e") return raw;
            double d;
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d.ToString("0.##########", CultureInfo.InvariantCulture);
            return raw;
        }

        double Num(XmlElement c)
        {
            if (c == null) return double.NaN;
            string t = c.GetAttribute("t");
            XmlElement v = OfficeXml.Child(c, S, "v");
            double d;
            if ((t.Length == 0 || t == "n") && v != null && double.TryParse(v.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            string s = Value(c).Trim();
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            return double.NaN;
        }

        static string Formula(XmlElement c)
        {
            XmlElement f = OfficeXml.Child(c, S, "f");
            return f != null && f.InnerText.Length > 0 ? f.InnerText : null;
        }

        static readonly Regex Plain = new Regex(@"^[-+]?(\d+(\.\d+)?|\.\d+)([eE][-+]?\d{1,3})?$", RegexOptions.CultureInvariant);

        void Set(XmlElement c, object v, string where)
        {
            foreach (string drop in new[] { "f", "v", "is" })
                foreach (XmlElement x in OfficeXml.Children(c, S, drop)) c.RemoveChild(x);
            c.RemoveAttribute("t");
            if (v == null) return;
            XmlDocument d = c.OwnerDocument;
            if (v is bool) { c.SetAttribute("t", "b"); Add(c, "v", (bool)v ? "1" : "0"); return; }
            if (v is double || v is long || v is int)
            {
                double n = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                if (double.IsNaN(n) || double.IsInfinity(n)) throw new OfficeException(where + ": the number is not finite");
                Add(c, "v", n.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            string s = Convert.ToString(v, CultureInfo.InvariantCulture);
            if (s.Length > 1 && s[0] == '=')
            {
                string f = s.Substring(1).Trim(), bad, shaped;
                if (!XlsxWriter.SafeFormula(f, out bad)) throw new OfficeException(where + ": formulas can't use " + bad);
                string flaw = XlsxWriter.Shape(f, out shaped);
                if (flaw != null) throw new OfficeException(where + ": the formula " + flaw);
                Add(c, "f", XlsxWriter.Stored(shaped));
                return;
            }
            if (Plain.IsMatch(s.Trim()))
            {
                double n = double.Parse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
                if (!double.IsInfinity(n)) { Add(c, "v", n.ToString("R", CultureInfo.InvariantCulture)); return; }
            }
            if (s.StartsWith("'", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.Length == 0) return;
            if (s.Length > 32767) throw new OfficeException(where + ": a cell holds at most 32767 characters");
            c.SetAttribute("t", "inlineStr");
            XmlElement isEl = d.CreateElement(c.Prefix, "is", S);
            XmlElement t = d.CreateElement(c.Prefix, "t", S);
            t.InnerText = s;
            OfficeXml.Preserve(t);
            isEl.AppendChild(t);
            c.AppendChild(isEl);
        }

        static void Add(XmlElement c, string local, string text)
        {
            XmlElement e = c.OwnerDocument.CreateElement(c.Prefix, local, S);
            e.InnerText = text;
            if (local == "f") c.PrependChild(e); else c.AppendChild(e);
        }

        static object Arg(object o)
        {
            List<object> l = o as List<object>;
            if (l != null) throw new OfficeException("a cell value can't be a list");
            return o is Dictionary<string, object> ? Convert.ToString(Json.Str(o, "value"), CultureInfo.InvariantCulture) : o;
        }

        public string SetCells(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement data = Data(sd);
            Number(data);
            int n = 0;
            object cells;
            e.TryGetValue("cells", out cells);
            Dictionary<string, object> map = cells as Dictionary<string, object>;
            if (map == null && cells is string) map = Json.TryParse((string)cells) as Dictionary<string, object>;
            if (map != null)
                foreach (KeyValuePair<string, object> kv in map)
                {
                    int col, row;
                    if (!ParseRef(kv.Key.Trim(), out col, out row)) throw new OfficeException("\"" + kv.Key + "\" is not a cell like B4");
                    Put(data, col, row, Arg(kv.Value), sh.Name);
                    n++;
                }
            List<object> block = OfficeArgs.List(e, "values");
            if (block != null)
            {
                string at = OfficeArgs.Str(e, "range") ?? OfficeArgs.Str(e, "at") ?? "A1";
                int c0, r0;
                if (!ParseRef(at.Split(':')[0].Trim(), out c0, out r0)) throw new OfficeException("range should start with a cell like B4");
                for (int i = 0; i < block.Count; i++)
                {
                    List<object> row = block[i] as List<object> ?? new List<object> { block[i] };
                    for (int j = 0; j < row.Count; j++) { Put(data, c0 + j, r0 + i, Arg(row[j]), sh.Name); n++; }
                }
            }
            if (n == 0) throw new OfficeException("set needs cells ({\"B4\": 12.5, \"C4\": \"=B4*2\"}) or values with range");
            Done(sh, sd);
            return "Sheet " + sh.Name + ": set " + n + (n == 1 ? " cell" : " cells");
        }

        void Put(XmlElement data, int col, int row, object v, string sheet)
        {
            if (row > MostRows || col >= MostCols) throw new OfficeException(Name(col, row) + " is outside the sheet");
            XmlElement r = Row(data, row, true);
            XmlElement c = Cell(r, col, false);
            if (c == null)
            {
                c = Cell(r, col, true);
                XmlElement above = row > 1 ? Row(data, row - 1, false) : null;
                XmlElement ac = above != null ? Cell(above, col, false) : null;
                if (ac != null && ac.HasAttribute("s")) c.SetAttribute("s", ac.GetAttribute("s"));
                else if (r.HasAttribute("s") && r.GetAttribute("customFormat") == "1") c.SetAttribute("s", r.GetAttribute("s"));
            }
            Set(c, v, sheet + "!" + Name(col, row));
        }

        void Done(Sheet sh, XmlDocument sd)
        {
            Dimension(sd);
            pkg.Touch(sh.Part);
            Touched.Add(sh.Name);
        }

        static void Dimension(XmlDocument sd)
        {
            XmlElement dim = OfficeXml.Child(sd.DocumentElement, S, "dimension");
            if (dim == null) return;
            int c1 = int.MaxValue, r1 = int.MaxValue, c2 = -1, r2 = -1;
            foreach (XmlElement row in OfficeXml.Children(Data(sd), S, "row"))
                foreach (XmlElement c in OfficeXml.Children(row, S, "c"))
                {
                    int col, r;
                    if (!ParseRef(c.GetAttribute("r"), out col, out r)) continue;
                    c1 = Math.Min(c1, col); c2 = Math.Max(c2, col); r1 = Math.Min(r1, r); r2 = Math.Max(r2, r);
                }
            dim.SetAttribute("ref", c2 < 0 ? "A1" : (c1 == c2 && r1 == r2 ? Name(c1, r1) : Name(c1, r1) + ":" + Name(c2, r2)));
        }

        sealed class Shift
        {
            public string Sheet;
            public int At, Count;
            public int End { get { return At - Count - 1; } }

            public bool Row(ref int r)
            {
                if (Count > 0) { if (r >= At) r += Count; return true; }
                if (r < At) return true;
                if (r <= End) return false;
                r += Count;
                return true;
            }

            public bool Range(ref int r1, ref int r2, bool expand)
            {
                if (Count > 0)
                {
                    bool grow = expand && r2 == At - 1 && r1 < r2;
                    if (r1 >= At) r1 += Count;
                    if (r2 >= At || grow) r2 += Count;
                    return true;
                }
                if (r1 >= At && r2 <= End) return false;
                int n1 = r1 < At ? r1 : (r1 <= End ? At : r1 + Count);
                int n2 = r2 < At ? r2 : (r2 <= End ? At - 1 : r2 + Count);
                r1 = n1; r2 = n2;
                return true;
            }
        }

        static readonly Regex Masks = new Regex("\"(?:[^\"]|\"\")*\"|\\[[^\\]]*\\]", RegexOptions.CultureInvariant);
        static readonly Regex RefRx = new Regex(@"(?<![\p{L}\p{N}_.$])(?:(?<sh>'(?:[^']|'')+'|[\p{L}_][\p{L}\p{N}_.]*)!)?(?:(?<c1>\$?[A-Za-z]{1,3})(?<r1>\$?\d{1,7})(?::(?<c2>\$?[A-Za-z]{1,3})(?<r2>\$?\d{1,7}))?|(?<w1>\$?\d{1,7}):(?<w2>\$?\d{1,7}))(?![\p{L}\p{N}_(!.])", RegexOptions.CultureInvariant);

        static string Unquote(string s)
        {
            if (s.Length >= 2 && s[0] == '\'' && s[s.Length - 1] == '\'') return s.Substring(1, s.Length - 2).Replace("''", "'");
            return s;
        }

        static string Rewrite(string f, Func<Match, string> each)
        {
            List<string> saved = new List<string>();
            string masked = Masks.Replace(f, delegate(Match m) { saved.Add(m.Value); return "\u0001" + (saved.Count - 1).ToString(CultureInfo.InvariantCulture) + "\u0002"; });
            string done = RefRx.Replace(masked, delegate(Match m) { return each(m); });
            return Regex.Replace(done, "\u0001(\\d+)\u0002", delegate(Match m) { return saved[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)]; });
        }

        static string Rn(string raw, int n) { return (raw.StartsWith("$", StringComparison.Ordinal) ? "$" : "") + n.ToString(CultureInfo.InvariantCulture); }
        static int RowOf(string raw) { return int.Parse(raw.TrimStart('$'), CultureInfo.InvariantCulture); }

        static string ShiftFormula(string f, string own, Shift s, bool expand)
        {
            return Rewrite(f, delegate(Match m)
            {
                string shRaw = m.Groups["sh"].Value;
                string sheet = shRaw.Length > 0 ? Unquote(shRaw) : own;
                if (sheet == null || !string.Equals(sheet, s.Sheet, StringComparison.OrdinalIgnoreCase)) return m.Value;
                string prefix = shRaw.Length > 0 ? shRaw + "!" : "";
                if (m.Groups["w1"].Success)
                {
                    int a = RowOf(m.Groups["w1"].Value), b = RowOf(m.Groups["w2"].Value);
                    if (!s.Range(ref a, ref b, expand)) return prefix + "#REF!";
                    return prefix + Rn(m.Groups["w1"].Value, a) + ":" + Rn(m.Groups["w2"].Value, b);
                }
                int r1 = RowOf(m.Groups["r1"].Value);
                if (m.Groups["c2"].Success)
                {
                    int r2 = RowOf(m.Groups["r2"].Value);
                    bool flip = r2 < r1;
                    int lo = Math.Min(r1, r2), hi = Math.Max(r1, r2);
                    if (!s.Range(ref lo, ref hi, expand)) return prefix + "#REF!";
                    if (flip) { int t = lo; lo = hi; hi = t; }
                    return prefix + m.Groups["c1"].Value + Rn(m.Groups["r1"].Value, lo) + ":" + m.Groups["c2"].Value + Rn(m.Groups["r2"].Value, hi);
                }
                if (!s.Row(ref r1)) return prefix + "#REF!";
                return prefix + m.Groups["c1"].Value + Rn(m.Groups["r1"].Value, r1);
            });
        }

        static string MoveFormula(string f, int dRow, int dCol)
        {
            return Rewrite(f, delegate(Match m)
            {
                string prefix = m.Groups["sh"].Value.Length > 0 ? m.Groups["sh"].Value + "!" : "";
                if (m.Groups["w1"].Success)
                    return prefix + MoveRow(m.Groups["w1"].Value, dRow) + ":" + MoveRow(m.Groups["w2"].Value, dRow);
                string a = MoveCol(m.Groups["c1"].Value, dCol) + MoveRow(m.Groups["r1"].Value, dRow);
                if (!m.Groups["c2"].Success) return prefix + a;
                return prefix + a + ":" + MoveCol(m.Groups["c2"].Value, dCol) + MoveRow(m.Groups["r2"].Value, dRow);
            });
        }

        static string MoveRow(string raw, int d)
        {
            if (raw.StartsWith("$", StringComparison.Ordinal) || d == 0) return raw;
            int r = int.Parse(raw, CultureInfo.InvariantCulture) + d;
            return r < 1 || r > MostRows ? "#REF!" : r.ToString(CultureInfo.InvariantCulture);
        }

        static string MoveCol(string raw, int d)
        {
            if (raw.StartsWith("$", StringComparison.Ordinal) || d == 0) return raw;
            int c = ColIndex(raw) + d;
            return c < 0 || c >= MostCols ? "#REF!" : OfficeChart.Col(c);
        }

        static string ShiftArea(string sqref, Shift s, bool expand)
        {
            List<string> outp = new List<string>();
            foreach (string part in (sqref ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int c1, r1, c2, r2;
                if (!Area(part.Replace("$", ""), out c1, out r1, out c2, out r2)) { outp.Add(part); continue; }
                bool single = part.IndexOf(':') < 0;
                if (single)
                {
                    if (!s.Row(ref r1)) continue;
                    outp.Add(Name(c1, r1));
                }
                else
                {
                    if (!s.Range(ref r1, ref r2, expand)) continue;
                    outp.Add(Name(c1, r1) + ":" + Name(c2, r2));
                }
            }
            return outp.Count == 0 ? null : string.Join(" ", outp.ToArray());
        }

        void Unshare()
        {
            if (unshared) return;
            unshared = true;
            foreach (Sheet sh in Sheets())
            {
                XmlDocument sd = pkg.Xml(sh.Part);
                Dictionary<string, KeyValuePair<string, int[]>> masters = new Dictionary<string, KeyValuePair<string, int[]>>();
                List<XmlElement> fs = OfficeXml.All(sd, S, "f");
                bool any = false;
                foreach (XmlElement f in fs)
                {
                    if (f.GetAttribute("t") != "shared") continue;
                    any = true;
                    int col, row;
                    XmlElement c = f.ParentNode as XmlElement;
                    if (f.InnerText.Length > 0 && c != null && ParseRef(c.GetAttribute("r"), out col, out row))
                        masters[f.GetAttribute("si")] = new KeyValuePair<string, int[]>(f.InnerText, new[] { col, row });
                }
                if (!any) continue;
                foreach (XmlElement f in fs)
                {
                    if (f.GetAttribute("t") != "shared") continue;
                    XmlElement c = f.ParentNode as XmlElement;
                    KeyValuePair<string, int[]> m;
                    int col, row;
                    if (f.InnerText.Length == 0 && c != null && masters.TryGetValue(f.GetAttribute("si"), out m) && ParseRef(c.GetAttribute("r"), out col, out row))
                        f.InnerText = MoveFormula(m.Key, row - m.Value[1], col - m.Value[0]);
                    f.RemoveAttribute("t");
                    f.RemoveAttribute("ref");
                    f.RemoveAttribute("si");
                }
                pkg.Touch(sh.Part);
            }
        }

        void Apply(Shift s)
        {
            Unshare();
            foreach (Sheet sh in Sheets())
            {
                XmlDocument sd = pkg.Xml(sh.Part);
                bool own = string.Equals(sh.Name, s.Sheet, StringComparison.OrdinalIgnoreCase);
                bool changed = false;
                foreach (XmlElement f in OfficeXml.All(Data(sd), S, "f"))
                {
                    string nf = ShiftFormula(f.InnerText, sh.Name, s, true);
                    if (nf != f.InnerText) { f.InnerText = nf; changed = true; }
                }
                if (own)
                {
                    XmlElement data = Data(sd);
                    Number(data);
                    foreach (XmlElement row in OfficeXml.Children(data, S, "row"))
                    {
                        int r = RowNo(row);
                        if (!s.Row(ref r)) { data.RemoveChild(row); continue; }
                        row.SetAttribute("r", r.ToString(CultureInfo.InvariantCulture));
                        foreach (XmlElement c in OfficeXml.Children(row, S, "c")) c.SetAttribute("r", Name(CellCol(c), r));
                    }
                    Areas(sd, "mergeCell", "ref", s, false);
                    Areas(sd, "autoFilter", "ref", s, true);
                    Areas(sd, "conditionalFormatting", "sqref", s, true);
                    Areas(sd, "dataValidation", "sqref", s, true);
                    Areas(sd, "hyperlink", "ref", s, false);
                    Areas(sd, "selection", "sqref", s, false);
                    Areas(sd, "selection", "activeCell", s, false);
                    foreach (string tag in new[] { "formula", "formula1", "formula2" })
                        foreach (XmlElement f in OfficeXml.All(sd, S, tag)) f.InnerText = ShiftFormula(f.InnerText, sh.Name, s, false);
                    foreach (XmlElement b in OfficeXml.All(sd, S, "brk"))
                    {
                        XmlElement parent = b.ParentNode as XmlElement;
                        if (parent == null || parent.LocalName != "rowBreaks") continue;
                        int r;
                        if (!int.TryParse(b.GetAttribute("id"), out r)) continue;
                        r++;
                        if (!s.Row(ref r)) parent.RemoveChild(b); else b.SetAttribute("id", (r - 1).ToString(CultureInfo.InvariantCulture));
                    }
                    foreach (OfficePackage.Rel rel in pkg.Rels(sh.Part))
                    {
                        if (rel.External || !pkg.Has(rel.Part)) continue;
                        if (rel.Type.EndsWith("/table", StringComparison.Ordinal))
                        {
                            XmlDocument td = pkg.Xml(rel.Part);
                            string nr = ShiftArea(td.DocumentElement.GetAttribute("ref"), s, true);
                            if (nr != null) td.DocumentElement.SetAttribute("ref", nr);
                            Areas(td, "autoFilter", "ref", s, true);
                            pkg.Touch(rel.Part);
                        }
                        else if (rel.Type.EndsWith("/drawing", StringComparison.Ordinal))
                        {
                            XmlDocument dd = pkg.Xml(rel.Part);
                            bool moved = false;
                            foreach (string edge in new[] { "from", "to" })
                                foreach (XmlElement a in OfficeXml.All(dd, XDR, edge))
                                {
                                    XmlElement re = OfficeXml.Child(a, XDR, "row");
                                    int r;
                                    if (re == null || !int.TryParse(re.InnerText, out r)) continue;
                                    int r1 = r + 1;
                                    if (!s.Row(ref r1)) r1 = s.At;
                                    if (r1 - 1 != r) { re.InnerText = Math.Max(0, r1 - 1).ToString(CultureInfo.InvariantCulture); moved = true; }
                                }
                            if (moved) pkg.Touch(rel.Part);
                        }
                    }
                    changed = true;
                }
                if (changed) { Dimension(sd); pkg.Touch(sh.Part); Touched.Add(sh.Name); }
            }
            foreach (XmlElement dn in OfficeXml.All(wb, S, "definedName"))
            {
                string nf = ShiftFormula(dn.InnerText, null, s, true);
                if (nf != dn.InnerText) { dn.InnerText = nf; pkg.Touch(pkg.Main); }
            }
            foreach (string part in new List<string>(pkg.Parts))
            {
                if (!part.StartsWith("xl/charts/chart", StringComparison.Ordinal) || !part.EndsWith(".xml", StringComparison.Ordinal)) continue;
                XmlDocument cd = pkg.Xml(part);
                bool ch = false;
                foreach (XmlElement f in OfficeXml.All(cd, C, "f"))
                {
                    string nf = ShiftFormula(f.InnerText, null, s, true);
                    if (nf != f.InnerText) { f.InnerText = nf; ch = true; }
                }
                if (ch) pkg.Touch(part);
            }
        }

        static void Areas(XmlDocument d, string tag, string attr, Shift s, bool expand)
        {
            foreach (XmlElement e in OfficeXml.All(d, S, tag))
            {
                if (!e.HasAttribute(attr)) continue;
                string n = ShiftArea(e.GetAttribute(attr), s, expand);
                if (n == null)
                {
                    if (tag == "mergeCell" || tag == "hyperlink" || tag == "dataValidation" || tag == "conditionalFormatting") e.ParentNode.RemoveChild(e);
                    continue;
                }
                e.SetAttribute(attr, n);
            }
            foreach (string parent in new[] { "mergeCells", "hyperlinks", "dataValidations" })
                foreach (XmlElement p in OfficeXml.All(d, S, parent))
                {
                    int k = 0;
                    foreach (XmlNode c in p.ChildNodes) if (c is XmlElement) k++;
                    if (k == 0) p.ParentNode.RemoveChild(p);
                    else if (p.HasAttribute("count")) p.SetAttribute("count", k.ToString(CultureInfo.InvariantCulture));
                }
        }

        static int LastRow(XmlElement data)
        {
            int last = 0;
            foreach (XmlElement row in OfficeXml.Children(data, S, "row"))
                if (OfficeXml.Children(row, S, "c").Count > 0) last = Math.Max(last, RowNo(row));
            return last;
        }

        public string InsertRows(Dictionary<string, object> e, bool append)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement data = Data(sd);
            Number(data);
            List<object> rows = OfficeArgs.List(e, "rows");
            int count = rows != null ? rows.Count : OfficeArgs.Int(e, "count", 0);
            if (count < 1) throw new OfficeException("rows (a list of rows, each a list of values) is required");
            if (count > 100000) throw new OfficeException("too many rows at once");
            int last = LastRow(data);
            int at = append ? last + 1 : OfficeArgs.Int(e, "before", OfficeArgs.Int(e, "at", 0));
            if (at < 1 || at > last + 1) throw new OfficeException("before must be a row number from 1 to " + (last + 1));
            if (last + count > MostRows) throw new OfficeException("the sheet would pass Excel's row limit");
            int c0 = 0;
            string colArg = OfficeArgs.Str(e, "col") ?? OfficeArgs.Str(e, "column");
            if (!string.IsNullOrEmpty(colArg)) { int rr; if (!ParseRef(colArg.Trim() + "1", out c0, out rr)) throw new OfficeException("col should be a column letter like B"); }
            int tpl = at - 1;
            if (tpl < 1 || (tpl == 1 && at <= last)) tpl = at <= last ? at : -1;
            if (tpl == 1 && last == 1) tpl = -1;
            Shift s = new Shift { Sheet = sh.Name, At = at, Count = count };
            Apply(s);
            data = Data(sd);
            int tplNow = tpl < 0 ? -1 : (tpl >= at ? tpl + count : tpl);
            XmlElement tplRow = tplNow > 0 ? Row(data, tplNow, false) : null;
            XmlElement before = null;
            foreach (XmlElement row in OfficeXml.Children(data, S, "row")) if (RowNo(row) > at + count - 1) { before = row; break; }
            int copied = 0;
            for (int i = 0; i < count; i++)
            {
                int r = at + i;
                XmlElement nr = sd.CreateElement(data.Prefix, "row", S);
                nr.SetAttribute("r", r.ToString(CultureInfo.InvariantCulture));
                if (tplRow != null)
                    foreach (string a in new[] { "s", "customFormat", "ht", "customHeight", "outlineLevel" })
                        if (tplRow.HasAttribute(a)) nr.SetAttribute(a, tplRow.GetAttribute(a));
                data.InsertBefore(nr, before);
                List<object> vals = rows != null ? (rows[i] as List<object> ?? new List<object> { rows[i] }) : new List<object>();
                HashSet<int> cols = new HashSet<int>();
                if (tplRow != null)
                    foreach (XmlElement tc in OfficeXml.Children(tplRow, S, "c")) cols.Add(CellCol(tc));
                for (int j = 0; j < vals.Count; j++) cols.Add(c0 + j);
                List<int> order = new List<int>(cols);
                order.Sort();
                foreach (int col in order)
                {
                    XmlElement tc = tplRow != null ? Cell(tplRow, col, false) : null;
                    int j = col - c0;
                    bool given = j >= 0 && j < vals.Count && vals[j] != null;
                    string tf = tc != null && !given ? Formula(tc) : null;
                    XmlElement tfEl = tc != null ? OfficeXml.Child(tc, S, "f") : null;
                    if (!given && tf == null && (tc == null || !tc.HasAttribute("s"))) continue;
                    XmlElement c = sd.CreateElement(data.Prefix, "c", S);
                    c.SetAttribute("r", Name(col, r));
                    if (tc != null && tc.HasAttribute("s")) c.SetAttribute("s", tc.GetAttribute("s"));
                    nr.AppendChild(c);
                    if (given) Set(c, Arg(vals[j]), sh.Name + "!" + Name(col, r));
                    else if (tf != null && (tfEl == null || tfEl.GetAttribute("t") != "array"))
                    {
                        Add(c, "f", MoveFormula(tf, r - tplNow, 0));
                        copied++;
                    }
                }
            }
            Done(sh, sd);
            string where = append ? "after row " + last : "at row " + at;
            return "Sheet " + sh.Name + ": " + (append ? "added " : "inserted ") + count + (count == 1 ? " row " : " rows ") + where + (copied > 0 ? "; formulas copied from the row " + (tpl < at ? "above" : "below") : "") + (append ? "" : "; formulas, tables, charts and merged cells below moved down");
        }

        public string DeleteRows(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            Number(Data(sd));
            string spec = OfficeArgs.Str(e, "rows") ?? OfficeArgs.Str(e, "row");
            int from, to;
            Match m = Regex.Match(spec ?? "", @"^\s*(\d+)\s*(?:[-:]\s*(\d+))?\s*$");
            if (!m.Success) throw new OfficeException("rows should look like \"5\" or \"5-8\"");
            from = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            to = m.Groups[2].Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : from;
            if (to < from || from < 1 || to > MostRows) throw new OfficeException("rows should look like \"5\" or \"5-8\"");
            Apply(new Shift { Sheet = sh.Name, At = from, Count = -(to - from + 1) });
            Done(sh, sd);
            return "Sheet " + sh.Name + ": deleted " + (to == from ? "row " + from : "rows " + from + "-" + to) + "; rows below moved up and formulas, tables and charts were updated (formulas that pointed only at deleted cells now show #REF!)";
        }

        public string Replace(string find, string with, bool all)
        {
            int n = 0, loose = 0;
            List<XmlElement> sis = new List<XmlElement>();
            if (sharedPart != null) sis.AddRange(OfficeXml.Children(pkg.Xml(sharedPart).DocumentElement, S, "si"));
            List<KeyValuePair<Sheet, XmlElement>> inl = new List<KeyValuePair<Sheet, XmlElement>>();
            foreach (Sheet sh in Sheets())
                foreach (XmlElement isEl in OfficeXml.All(pkg.Xml(sh.Part), S, "is")) inl.Add(new KeyValuePair<Sheet, XmlElement>(sh, isEl));
            foreach (XmlElement si in sis) { n += OfficeXml.Count(SiText(si), find, StringComparison.Ordinal); loose += OfficeXml.Count(SiText(si), find, StringComparison.OrdinalIgnoreCase); }
            foreach (KeyValuePair<Sheet, XmlElement> kv in inl) { n += OfficeXml.Count(SiText(kv.Value), find, StringComparison.Ordinal); loose += OfficeXml.Count(SiText(kv.Value), find, StringComparison.OrdinalIgnoreCase); }
            if (n == 0) throw new OfficeException("\"" + OfficeXml.Short(find, 60) + "\" is not in any text cell" + (loose > 0 ? " (found " + loose + " with different capitals)" : "") + ". To change numbers or formulas, use set");
            if (n > 1 && !all) throw new OfficeException("\"" + OfficeXml.Short(find, 60) + "\" is in the workbook " + n + " times: set all to replace every one, or use set for single cells");
            int done = 0;
            foreach (XmlElement si in sis) done += OfficeXml.Replace(si, S, "si", "t", find, with, true);
            if (sharedPart != null && done > 0) { pkg.Touch(sharedPart); shared = null; foreach (Sheet sh in Sheets()) Touched.Add(sh.Name); }
            foreach (KeyValuePair<Sheet, XmlElement> kv in inl)
            {
                int k = OfficeXml.Replace(kv.Value, S, "is", "t", find, with, true);
                if (k > 0) { done += k; pkg.Touch(kv.Key.Part); Touched.Add(kv.Key.Name); }
            }
            return "Replaced " + done + (done == 1 ? " match" : " matches");
        }

        public string AddSheet(Dictionary<string, object> e)
        {
            string name = (OfficeArgs.Str(e, "name") ?? "").Trim();
            if (name.Length == 0 || name.Length > 31 || name.IndexOfAny(new[] { ':', '\\', '/', '?', '*', '[', ']' }) >= 0 || name.StartsWith("'", StringComparison.Ordinal) || name.EndsWith("'", StringComparison.Ordinal))
                throw new OfficeException("name must be 1-31 characters without : \\ / ? * [ ] and not start or end with '");
            List<Sheet> ss = Sheets();
            foreach (Sheet s in ss) if (string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)) throw new OfficeException("there is already a sheet " + name);
            string part = pkg.NewName("xl/worksheets/sheet{0}.xml");
            pkg.Put(part, "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<worksheet xmlns=\"" + S + "\" xmlns:r=\"" + R + "\"><dimension ref=\"A1\"/><sheetViews><sheetView workbookViewId=\"0\"/></sheetViews><sheetFormatPr defaultRowHeight=\"15\"/><sheetData/><pageMargins left=\"0.7\" right=\"0.7\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/></worksheet>");
            pkg.Override(part, "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml");
            string rid = pkg.AddRel(pkg.Main, "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet", part);
            XmlElement sheets = OfficeXml.Child(wb.DocumentElement, S, "sheets");
            int id = 0;
            foreach (XmlElement s in OfficeXml.Children(sheets, S, "sheet")) { int v; if (int.TryParse(s.GetAttribute("sheetId"), out v)) id = Math.Max(id, v); }
            XmlElement el = wb.CreateElement(sheets.Prefix, "sheet", S);
            el.SetAttribute("name", name);
            el.SetAttribute("sheetId", (id + 1).ToString(CultureInfo.InvariantCulture));
            OfficeXml.Attr(el, "r", "id", R, rid);
            sheets.AppendChild(el);
            pkg.Touch(pkg.Main);
            Sheet ns = new Sheet { Name = name, Part = part, Rid = rid, El = el };
            List<object> rows = OfficeArgs.List(e, "rows");
            int n = 0;
            if (rows != null)
            {
                XmlDocument sd = pkg.Xml(part);
                XmlElement data = Data(sd);
                for (int i = 0; i < rows.Count; i++)
                {
                    List<object> row = rows[i] as List<object> ?? new List<object> { rows[i] };
                    for (int j = 0; j < row.Count; j++) if (row[j] != null) { Put(data, j, i + 1, Arg(row[j]), name); n++; }
                }
                Done(ns, sd);
            }
            Touched.Add(name);
            return "Added sheet " + name + (n > 0 ? " with " + rows.Count + (rows.Count == 1 ? " row" : " rows") : "");
        }

        public string Chart(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e);
            XmlDocument sd = pkg.Xml(sh.Part);
            XmlElement data = Data(sd);
            Number(data);
            string range = OfficeArgs.Str(e, "data") ?? OfficeArgs.Str(e, "range");
            int c1, r1, c2, r2;
            if (range != null && range.IndexOf('!') >= 0) range = range.Substring(range.LastIndexOf('!') + 1);
            if (range == null || !Area(range.Replace("$", ""), out c1, out r1, out c2, out r2) || (c1 == c2 && r1 == r2)) throw new OfficeException("data should be a range like A1:C6 (labels in the first column, names in the first row)");
            string type = (OfficeArgs.Str(e, "type") ?? "bar").Trim().ToLowerInvariant();
            if (type == "doughnut") type = "donut";
            if (type == "barh" || type == "horizontal") type = "hbar";
            string[] types = { "bar", "column", "hbar", "stacked", "line", "area", "pie", "donut", "scatter" };
            if (Array.IndexOf(types, type) < 0) throw new OfficeException("type must be one of " + string.Join(", ", types));
            bool header = false;
            for (int c = (c2 > c1 ? c1 + 1 : c1); c <= c2; c++)
            {
                XmlElement row = Row(data, r1, false);
                XmlElement cell = row != null ? Cell(row, c, false) : null;
                if (cell != null && Value(cell).Length > 0 && double.IsNaN(Num(cell))) header = true;
            }
            int first = header ? r1 + 1 : r1;
            if (first > r2) throw new OfficeException("the range has no data rows under its names");
            bool labels = c2 > c1;
            OfficeChartSpec spec = new OfficeChartSpec();
            spec.Type = type;
            spec.Title = OfficeArgs.Str(e, "title") ?? "";
            spec.Format = OfficeArgs.Str(e, "format");
            OfficeChart.Source src = new OfficeChart.Source { Sheet = sh.Name, FirstRow = first - 1, LastRow = r2 - 1, NameRow = header ? r1 - 1 : -1 };
            List<int> valueCols = new List<int>();
            for (int c = labels ? c1 + 1 : c1; c <= c2; c++) valueCols.Add(c);
            if (spec.Round && valueCols.Count > 1) valueCols.RemoveRange(1, valueCols.Count - 1);
            src.ValueCols = valueCols.ToArray();
            if (type == "scatter")
            {
                if (!labels) throw new OfficeException("a scatter chart needs x values in the first column and y values beside them");
                src.XCols = new int[valueCols.Count];
                for (int i = 0; i < src.XCols.Length; i++) src.XCols[i] = c1;
            }
            else if (labels) src.LabelCol = c1;
            int pts = r2 - first + 1;
            for (int r = first; r <= r2; r++)
            {
                XmlElement row = Row(data, r, false);
                if (labels && type != "scatter") spec.Labels.Add(row != null ? Value(Cell(row, c1, false)) : "");
                if (!labels) spec.Labels.Add((r - first + 1).ToString(CultureInfo.InvariantCulture));
            }
            foreach (int c in valueCols)
            {
                XmlElement hr = header ? Row(data, r1, false) : null;
                string nm = hr != null ? Value(Cell(hr, c, false)) : "";
                spec.Names.Add(nm.Length > 0 ? nm : "Series " + (spec.Names.Count + 1));
                double[] vals = new double[pts];
                double[] xs = type == "scatter" ? new double[pts] : null;
                for (int r = first; r <= r2; r++)
                {
                    XmlElement row = Row(data, r, false);
                    vals[r - first] = row != null ? Num(Cell(row, c, false)) : double.NaN;
                    if (xs != null) xs[r - first] = row != null ? Num(Cell(row, c1, false)) : double.NaN;
                }
                spec.Values.Add(vals);
                spec.Xs.Add(xs);
            }
            string chartPart = pkg.NewName("xl/charts/chart{0}.xml");
            pkg.Put(chartPart, OfficeChart.Xml(spec, src, false));
            pkg.Override(chartPart, OfficeChart.ChartType);
            string drawing = null;
            foreach (OfficePackage.Rel rel in pkg.Rels(sh.Part))
                if (!rel.External && rel.Type.EndsWith("/drawing", StringComparison.Ordinal) && pkg.Has(rel.Part)) drawing = rel.Part;
            if (drawing == null)
            {
                drawing = pkg.NewName("xl/drawings/drawing{0}.xml");
                pkg.Put(drawing, "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<xdr:wsDr xmlns:xdr=\"" + XDR + "\" xmlns:a=\"" + A + "\"></xdr:wsDr>");
                pkg.Override(drawing, "application/vnd.openxmlformats-officedocument.drawing+xml");
                string drid = pkg.AddRel(sh.Part, "http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing", drawing);
                XmlElement del = sd.CreateElement(sd.DocumentElement.Prefix, "drawing", S);
                OfficeXml.Attr(del, "r", "id", R, drid);
                string[] after = { "legacyDrawing", "legacyDrawingHF", "drawingHF", "picture", "oleObjects", "controls", "webPublishItems", "tableParts", "extLst" };
                XmlNode refNode = null;
                foreach (XmlNode n in sd.DocumentElement.ChildNodes)
                {
                    XmlElement x = n as XmlElement;
                    if (x != null && Array.IndexOf(after, x.LocalName) >= 0) { refNode = x; break; }
                }
                sd.DocumentElement.InsertBefore(del, refNode);
                pkg.Touch(sh.Part);
            }
            string crid = pkg.AddRel(drawing, OfficeChart.ChartRel, chartPart);
            int ac = c2 + 2, ar = r1;
            string at = OfficeArgs.Str(e, "at");
            if (!string.IsNullOrEmpty(at) && !ParseRef(at.Trim(), out ac, out ar)) throw new OfficeException("at should be a cell like F2");
            int tc = ac + 8, tr = ar + 15;
            string to = OfficeArgs.Str(e, "to");
            if (!string.IsNullOrEmpty(to) && !ParseRef(to.Trim(), out tc, out tr)) throw new OfficeException("to should be a cell like N18");
            XmlDocument dd = pkg.Xml(drawing);
            int id = 1;
            foreach (XmlElement cnv in OfficeXml.All(dd, XDR, "cNvPr")) { int v; if (int.TryParse(cnv.GetAttribute("id"), out v)) id = Math.Max(id, v); }
            id++;
            int charts = OfficeXml.All(dd, C, "chart").Count + 1;
            string anchor = "<xdr:twoCellAnchor xmlns:xdr=\"" + XDR + "\" xmlns:a=\"" + A + "\" editAs=\"oneCell\"><xdr:from><xdr:col>" + ac + "</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>" + (ar - 1) + "</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:from><xdr:to><xdr:col>" + tc + "</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>" + (tr - 1) + "</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:to>" +
                "<xdr:graphicFrame macro=\"\"><xdr:nvGraphicFramePr><xdr:cNvPr id=\"" + id + "\" name=\"Chart " + charts + "\"" + (spec.Title.Length > 0 ? " descr=\"" + DocXml.Esc(spec.Title) + "\"" : "") + "/><xdr:cNvGraphicFramePr/></xdr:nvGraphicFramePr><xdr:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/></xdr:xfrm>" +
                "<a:graphic><a:graphicData uri=\"" + C + "\"><c:chart xmlns:c=\"" + C + "\" xmlns:r=\"" + R + "\" r:id=\"" + crid + "\"/></a:graphicData></a:graphic></xdr:graphicFrame><xdr:clientData/></xdr:twoCellAnchor>";
            XmlDocument frag = new XmlDocument();
            frag.LoadXml(anchor);
            dd.DocumentElement.AppendChild(dd.ImportNode(frag.DocumentElement, true));
            pkg.Touch(drawing);
            Touched.Add(sh.Name);
            return "Sheet " + sh.Name + ": added a " + type + " chart of " + range.ToUpperInvariant() + " at " + Name(ac, ar) + " (" + spec.Values.Count + (spec.Values.Count == 1 ? " series, " : " series, ") + pts + " points); it follows the cells";
        }

        public void Finish()
        {
            foreach (OfficePackage.Rel r in pkg.Rels(pkg.Main))
                if (r.Type.EndsWith("/calcChain", StringComparison.Ordinal))
                {
                    pkg.RemoveRel(pkg.Main, r.Id);
                    if (pkg.Has(r.Part)) pkg.Remove(r.Part);
                }
            XmlElement calc = OfficeXml.Child(wb.DocumentElement, S, "calcPr");
            if (calc == null)
            {
                calc = wb.CreateElement(wb.DocumentElement.Prefix, "calcPr", S);
                string[] before = { "sheets", "functionGroups", "externalReferences", "definedNames" };
                XmlNode refNode = null;
                foreach (XmlNode n in wb.DocumentElement.ChildNodes)
                {
                    XmlElement x = n as XmlElement;
                    if (x != null && Array.IndexOf(before, x.LocalName) >= 0) refNode = x;
                }
                if (refNode != null) wb.DocumentElement.InsertAfter(calc, refNode); else wb.DocumentElement.AppendChild(calc);
            }
            calc.SetAttribute("fullCalcOnLoad", "1");
            pkg.Touch(pkg.Main);
            if (Touched.Count == 0) return;
            List<string> names = new List<string>(Touched);
            foreach (Sheet sh in Sheets())
            {
                XmlDocument sd = pkg.Xml(sh.Part);
                bool mine = Touched.Contains(sh.Name), ch = false;
                foreach (XmlElement f in OfficeXml.All(sd, S, "f"))
                {
                    XmlElement c = f.ParentNode as XmlElement;
                    if (c == null || c.LocalName != "c") continue;
                    if (!mine && !Mentions(f.InnerText, names)) continue;
                    XmlElement v = OfficeXml.Child(c, S, "v");
                    if (v != null) { c.RemoveChild(v); ch = true; }
                    if (c.HasAttribute("t") && c.GetAttribute("t") != "inlineStr") { c.RemoveAttribute("t"); ch = true; }
                }
                if (ch) pkg.Touch(sh.Part);
            }
        }

        static bool Mentions(string f, List<string> names)
        {
            foreach (Match m in RefRx.Matches(Masks.Replace(f, "")))
            {
                string sh = m.Groups["sh"].Value;
                if (sh.Length == 0) continue;
                string n = Unquote(sh);
                foreach (string x in names) if (string.Equals(x, n, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        List<string> SheetCharts(Sheet sh)
        {
            List<string> l = new List<string>();
            foreach (OfficePackage.Rel rel in pkg.Rels(sh.Part))
                if (!rel.External && rel.Type.EndsWith("/drawing", StringComparison.Ordinal) && pkg.Has(rel.Part))
                    foreach (OfficePackage.Rel cr in pkg.Rels(rel.Part))
                        if (!cr.External && cr.Type.EndsWith("/chart", StringComparison.Ordinal) && pkg.Has(cr.Part)) l.Add(cr.Part);
            return l;
        }

        public string Inspect(string onlySheet, string range, HashSet<string> only)
        {
            StringBuilder sb = new StringBuilder();
            List<Sheet> ss = Sheets();
            if (only == null && onlySheet == null)
            {
                sb.Append("Excel workbook: ").Append(ss.Count).Append(ss.Count == 1 ? " sheet" : " sheets").Append(". Cells show value, or =formula with its last saved result after →.\n");
            }
            int c1 = 0, r1 = 1, c2 = 25, r2 = int.MaxValue;
            bool ranged = false;
            if (!string.IsNullOrEmpty(range))
            {
                if (!Area(range.Replace("$", ""), out c1, out r1, out c2, out r2)) throw new OfficeException("range should look like A1:F40");
                ranged = true;
            }
            foreach (Sheet sh in ss)
            {
                if (onlySheet != null && !string.Equals(sh.Name, onlySheet, StringComparison.OrdinalIgnoreCase)) continue;
                if (only != null && !only.Contains(sh.Name)) continue;
                XmlDocument sd = pkg.Xml(sh.Part);
                XmlElement data = Data(sd);
                Number(data);
                XmlElement dim = OfficeXml.Child(sd.DocumentElement, S, "dimension");
                sb.Append("Sheet \"").Append(sh.Name).Append('"');
                if (dim != null) sb.Append(' ').Append(dim.GetAttribute("ref"));
                if (sh.El.GetAttribute("state") == "hidden" || sh.El.GetAttribute("state") == "veryHidden") sb.Append(" [hidden]");
                foreach (OfficePackage.Rel rel in pkg.Rels(sh.Part))
                    if (!rel.External && rel.Type.EndsWith("/table", StringComparison.Ordinal) && pkg.Has(rel.Part))
                    {
                        XmlElement t = pkg.Xml(rel.Part).DocumentElement;
                        sb.Append(" [table ").Append(t.GetAttribute("displayName")).Append(' ').Append(t.GetAttribute("ref")).Append(']');
                    }
                List<string> merges = new List<string>();
                foreach (XmlElement m in OfficeXml.All(sd, S, "mergeCell")) { merges.Add(m.GetAttribute("ref")); if (merges.Count == 8) break; }
                if (merges.Count > 0) sb.Append(" [merged ").Append(string.Join(", ", merges.ToArray())).Append(']');
                sb.Append('\n');
                int k = 0;
                foreach (string cp in SheetCharts(sh)) sb.Append("  Chart ").Append(++k).Append(": ").Append(ChartEdit.Describe(pkg, cp)).Append('\n');
                List<XmlElement> rows = OfficeXml.Children(data, S, "row");
                List<XmlElement> keep = new List<XmlElement>();
                foreach (XmlElement row in rows)
                {
                    int r = RowNo(row);
                    if (r < r1 || r > r2 || OfficeXml.Children(row, S, "c").Count == 0) continue;
                    keep.Add(row);
                }
                int limit = ranged ? 400 : 60;
                for (int i = 0; i < keep.Count; i++)
                {
                    if (keep.Count > limit && i == limit - 10) { sb.Append("  … ").Append(keep.Count - limit).Append(" more rows (use range to see them)\n"); i = keep.Count - 10; }
                    XmlElement row = keep[i];
                    List<string> cells = new List<string>();
                    foreach (XmlElement c in OfficeXml.Children(row, S, "c"))
                    {
                        int col = CellCol(c);
                        if (col < c1 || col > c2) continue;
                        string f = Formula(c), v = Value(c);
                        if (f == null && v.Length == 0) continue;
                        string shown = f != null ? "=" + f + (v.Length > 0 ? " → " + OfficeXml.Short(v, 40) : "") : OfficeXml.Short(v, 80);
                        cells.Add(OfficeChart.Col(col) + " " + shown);
                    }
                    if (cells.Count == 0) continue;
                    sb.Append("  ").Append(RowNo(row)).Append(": ").Append(string.Join(" | ", cells.ToArray())).Append('\n');
                    if (sb.Length > 16000) { sb.Append("  … (use range to see more)\n"); break; }
                }
            }
            return sb.ToString();
        }
    }
}
