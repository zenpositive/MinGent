using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    sealed partial class BookEdit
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

        Sheet Pick(Dictionary<string, object> e) { Sheet s = Found(e); Changed.Add(s.Name); return s; }

        public readonly HashSet<string> Changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        Sheet Found(Dictionary<string, object> e)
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
            XmlElement before = null, end = data.LastChild as XmlElement;
            if (end != null && end.LocalName == "row") { int n = RowNo(end); if (n == r) return end; if (n > 0 && n < r) { if (!create) return null; XmlElement add = data.OwnerDocument.CreateElement(data.Prefix, "row", S); add.SetAttribute("r", r.ToString(CultureInfo.InvariantCulture)); data.AppendChild(add); return add; } }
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
            XmlElement before = null, end = row.LastChild as XmlElement;
            if (end != null && end.LocalName == "c") { int n = CellCol(end); if (n == col) return end; if (n >= 0 && n < col) { if (!create) return null; XmlElement add = row.OwnerDocument.CreateElement(row.Prefix, "c", S); add.SetAttribute("r", Name(col, RowNo(row))); row.AppendChild(add); if (row.HasAttribute("spans")) row.RemoveAttribute("spans"); return add; } }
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
            return f != null && f.InnerText.Length > 0 ? XlsxWriter.Said(f.InnerText) : null;
        }

        static readonly Regex Plain = new Regex(@"^[-+]?(\d+(\.\d+)?|\.\d+)([eE][-+]?\d{1,3})?$", RegexOptions.CultureInvariant);

        void Set(XmlElement c, object v, string where)
        {
            foreach (string drop in new[] { "f", "v", "is" })
                foreach (XmlElement x in OfficeXml.Children(c, S, drop)) c.RemoveChild(x);
            c.RemoveAttribute("t");
            c.RemoveAttribute("cm");
            c.RemoveAttribute("vm");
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
            XlsxCell typed = s.StartsWith("'", StringComparison.Ordinal) ? null : XlsxWriter.Typed(s, false, null, null);
            if (typed != null && typed.Kind == XlsxCell.Bool) { c.SetAttribute("t", "b"); Add(c, "v", typed.Num != 0 ? "1" : "0"); return; }
            if (typed != null && typed.Kind == XlsxCell.Number)
            {
                Add(c, "v", typed.Num.ToString("R", CultureInfo.InvariantCulture));
                if (typed.Format != null) Shown(c, typed.Format == "yyyy-mm-dd" ? "date" : typed.Format);
                return;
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

        string Now(int s)
        {
            XmlElement st = Styles(), xf = Nth(Slot(st, "cellXfs", Order2, false), s), own = OfficeXml.Child(st, S, "numFmts");
            int id = xf == null ? 0 : Num(xf, "numFmtId");
            if (own != null) foreach (XmlElement f in OfficeXml.Children(own, S, "numFmt")) if (Num(f, "numFmtId") == id) return f.GetAttribute("formatCode");
            return CellFormat.Code(id);
        }

        void Shown(XmlElement c, string code)
        {
            int s = Num(c, "s");
            string had = Now(s);
            bool day = code == "date" || CellFormat.IsDate(code), dayNow = CellFormat.IsDate(had);
            if (had == "General" || day != dayNow || code.IndexOf('%') >= 0 != had.IndexOf('%') >= 0 || SheetMaker.Money(code) && !SheetMaker.Money(had)) c.SetAttribute("s", Restyle(s, new Look { Format = code }, null).ToString(CultureInfo.InvariantCulture));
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
                    if (kv.Key.IndexOf(':') > 0) { n += Fill(data, kv.Key, Arg(kv.Value), sh.Name); continue; }
                    if (!ParseRef(kv.Key.Trim(), out col, out row)) throw new OfficeException("\"" + kv.Key + "\" is not a cell like B4");
                    Put(data, col, row, Arg(kv.Value), sh.Name);
                    n++;
                }
            List<object> block = OfficeArgs.List(e, "values");
            if (block != null)
            {
                string at = OfficeArgs.Str(e, "range") ?? OfficeArgs.Str(e, "cell") ?? OfficeArgs.Str(e, "at") ?? "A1";
                int c0, r0;
                if (!ParseRef(at.Split(':')[0].Trim(), out c0, out r0)) throw new OfficeException("range should start with a cell like B4");
                for (int i = 0; i < block.Count; i++)
                {
                    List<object> row = block[i] as List<object> ?? new List<object> { block[i] };
                    for (int j = 0; j < row.Count; j++) { Put(data, c0 + j, r0 + i, Arg(row[j]), sh.Name); n++; }
                }
            }
            string spot = OfficeArgs.Str(e, "range") ?? OfficeArgs.Str(e, "cell") ?? OfficeArgs.Str(e, "at") ?? OfficeArgs.Str(e, "ref");
            foreach (string one in new[] { "formula", "value", "text" })
                if (block == null && n == 0 && e.ContainsKey(one) && spot != null) n += Fill(data, spot, Arg(e[one]), sh.Name);
            if (n == 0) throw new OfficeException("set needs cells ({\"B4\": 12.5, \"C4\": \"=B4*2\"}) or values with range");
            Done(sh, sd);
            return "Sheet " + sh.Name + ": set " + n + (n == 1 ? " cell" : " cells");
        }

        int Fill(XmlElement data, string area, object v, string sheet)
        {
            string[] ends = area.Replace("$", "").Split(':');
            int c0, r0, c1, r1;
            if (!ParseRef(ends[0].Trim(), out c0, out r0)) throw new OfficeException("\"" + area + "\" is not a range like E2:E300");
            if (ends.Length < 2) { c1 = c0; r1 = r0; }
            else if (!ParseRef(ends[1].Trim(), out c1, out r1)) throw new OfficeException("\"" + area + "\" is not a range like E2:E300");
            if (c1 < c0) { int t = c0; c0 = c1; c1 = t; }
            if (r1 < r0) { int t = r0; r0 = r1; r1 = t; }
            if ((long)(c1 - c0 + 1) * (r1 - r0 + 1) > 400000) throw new OfficeException(area + " is too large to fill in one go");
            string f = v as string;
            bool formula = f != null && f.Length > 1 && f[0] == '=';
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                    Put(data, c, r, formula && (r > r0 || c > c0) ? "=" + MoveFormula(f.Substring(1), r - r0, c - c0) : v, sheet);
            return (c1 - c0 + 1) * (r1 - r0 + 1);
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
                if (ac != null && ac.HasAttribute("s"))
                {
                    string f = v is string && ((string)v).StartsWith("=", StringComparison.Ordinal) ? ((string)v).Substring(1).Trim() : null, up = f == null ? null : Formula(ac);
                    bool same = f == null || up != null && string.Equals(MoveFormula(up, 1, 0).Replace(" ", ""), f.Replace(" ", ""), StringComparison.OrdinalIgnoreCase);
                    c.SetAttribute("s", same ? ac.GetAttribute("s") : Restyle(Num(ac, "s"), new Look { Format = "General" }, null).ToString(CultureInfo.InvariantCulture));
                }
                else if (r.HasAttribute("s") && r.GetAttribute("customFormat") == "1") c.SetAttribute("s", r.GetAttribute("s"));
            }
            Set(c, v, sheet + "!" + Name(col, row));
            Seen(sheet, row);
            if (OfficeXml.Child(c, S, "f") != null) New.Add(sheet + "!" + SheetGrid.Key(col, row).ToString(CultureInfo.InvariantCulture));
        }

        public readonly Dictionary<string, HashSet<int>> Rows = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> New = new HashSet<string>(StringComparer.OrdinalIgnoreCase), Fresh = new HashSet<string>(StringComparer.OrdinalIgnoreCase), Copied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<Dictionary<string, object>> Later = new List<Dictionary<string, object>>();
        public bool Moved;

        void Seen(string sheet, int row) { if (!Rows.ContainsKey(sheet)) Rows[sheet] = new HashSet<int>(); Rows[sheet].Add(row); }

        void Slid(string sheet, int at, int by)
        {
            Moved = true;
            New.Clear();
            HashSet<int> had;
            if (!Rows.TryGetValue(sheet, out had)) return;
            HashSet<int> now = new HashSet<int>();
            foreach (int r in had) if (r < at) now.Add(r); else if (by > 0 || r >= at - by) now.Add(r + by);
            Rows[sheet] = now;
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

        bool Total(XmlElement data, int r)
        {
            XmlElement row = Row(data, r, false);
            if (row == null) return false;
            int sums = 0;
            bool named = false, first = true;
            foreach (XmlElement c in OfficeXml.Children(row, S, "c"))
            {
                string f = Formula(c);
                Match m = f == null ? null : Regex.Match(f, @"^(?:SUM|SUBTOTAL)\((?:\d+,)?\$?([A-Z]{1,3})\$?\d+:\$?([A-Z]{1,3})\$?(\d+)\)$", RegexOptions.IgnoreCase);
                if (m != null && m.Success && ColIndex(m.Groups[1].Value) == CellCol(c) && int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) == r - 1) sums++;
                string v = f == null ? Value(c) : "";
                if (first && v.Length > 0) { named = SheetMaker.Sums(v); first = false; }
            }
            return sums > 0 || named;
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
            bool above = append && last > 2 && Total(data, last);
            int at = above ? last : append ? last + 1 : OfficeArgs.Int(e, "before", OfficeArgs.Int(e, "at", 0));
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
            Slid(sh.Name, at, count);
            for (int i = 0; i < Math.Min(count, 60); i++) Seen(sh.Name, at + i);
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
                    else if (tf != null && (tfEl == null || tfEl.GetAttribute("t") != "array" || tfEl.GetAttribute("ref").IndexOf(':') < 0))
                    {
                        Add(c, "f", XlsxWriter.Stored(MoveFormula(tf, r - tplNow, 0)));
                        copied++;
                    }
                    if (OfficeXml.Child(c, S, "f") != null) Copied.Add(sh.Name + "!" + SheetGrid.Key(col, r).ToString(CultureInfo.InvariantCulture));
                }
            }
            Done(sh, sd);
            string where = above ? "above the total in row " + (last + count) : append ? "after row " + last : "at row " + at;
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
            Slid(sh.Name, from, -(to - from + 1));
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
            List<object> rows = OfficeArgs.List(e, "rows") ?? OfficeArgs.List(e, "data");
            int n = 0;
            List<string> odd = new List<string>();
            if (rows != null)
            {
                List<XlsxSheet> made = new List<XlsxSheet>();
                XlsxWriter.AddJsonSheet(name, rows, made, odd, XlsxWriter.Head(e));
                XmlDocument sd = pkg.Xml(part);
                XmlElement data = Data(sd);
                if (made.Count > 0)
                {
                    XlsxSheet xs = made[0];
                    xs.Name = name;
                    n = xs.Rows.Count;
                    for (int i = 0; i < xs.Rows.Count; i++)
                        for (int j = 0; j < xs.Rows[i].Count; j++)
                        {
                            XlsxCell x = xs.Rows[i][j];
                            if (x.Kind == XlsxCell.Empty) continue;
                            Put(data, j, i + 1, x.Kind == XlsxCell.Number ? (object)x.Num : x.Kind == XlsxCell.Bool ? (object)(x.Num != 0) : x.Kind == XlsxCell.Formula ? "=" + x.Value : "'" + x.Value, name);
                            XmlElement c = Cell(Row(data, i + 1, false), j, false);
                            if (c.HasAttribute("s")) c.RemoveAttribute("s");
                            if (x.Format != null) Shown(c, x.Format == "yyyy-mm-dd" ? "date" : x.Format);
                        }
                    Fresh.Add(name);
                    HashSet<string> own = new HashSet<string>(e.Keys);
                    if (xs.Header && xs.Rows.Count > 1) SheetMaker.Top(xs, own, this);
                    SheetMaker.Dressed(xs, own, this);
                }
                Done(ns, sd);
            }
            Touched.Add(name);
            Changed.Add(name);
            foreach (Dictionary<string, object> op in SheetMaker.Ops(e, name)) if (OfficeArgs.Str(op, "op") == "chart") Later.Add(op); else OfficeTool.Apply(OfficeArgs.Str(op, "op"), op, null, this, null);
            return "Added sheet " + name + (n > 0 ? " with " + n + (n == 1 ? " row" : " rows") : "") + (odd.Count > 0 ? ". " + string.Join(". ", odd.ToArray()) : "");
        }

        List<string> codes;

        string Text(XmlElement c)
        {
            if (c == null) return "";
            double v = Num(c);
            string t = c.GetAttribute("t"), color;
            if (double.IsNaN(v) || t.Length > 0 && t != "n") return Value(c);
            if (codes == null) codes = new SheetBook(pkg).Formats;
            int s = Num(c, "s");
            return CellFormat.Show(v, s < codes.Count ? codes[s] : "General", CultureInfo.InvariantCulture, out color).Replace("\u0002", "").Trim();
        }

        string Code(XmlElement c)
        {
            if (codes == null) codes = new SheetBook(pkg).Formats;
            int s = c == null ? 0 : Num(c, "s");
            return s < codes.Count ? codes[s] : "General";
        }

        Sheet Named(string range, Sheet here, out string cells)
        {
            int cut = range.LastIndexOf('!');
            cells = range.Substring(cut + 1).Replace("$", "").Trim();
            if (cut < 0) return here;
            string n = range.Substring(0, cut).Trim().TrimStart('=');
            if (n.StartsWith("'", StringComparison.Ordinal) && n.EndsWith("'", StringComparison.Ordinal) && n.Length > 1) n = n.Substring(1, n.Length - 2).Replace("''", "'");
            foreach (Sheet s in Sheets()) if (string.Equals(s.Name, n, StringComparison.OrdinalIgnoreCase)) return s;
            throw new OfficeException("there is no sheet " + n);
        }

        static double Px(XmlDocument sd, int col)
        {
            XmlElement cols = OfficeXml.Child(sd.DocumentElement, S, "cols");
            double w = 9.14;
            if (cols != null) foreach (XmlElement x in OfficeXml.Children(cols, S, "col")) if (col + 1 >= Num(x, "min") && col + 1 <= Num(x, "max")) { if (x.GetAttribute("hidden") == "1") return 0; double.TryParse(x.GetAttribute("width"), NumberStyles.Float, CultureInfo.InvariantCulture, out w); }
            return Math.Truncate((256 * w + Math.Truncate(128 / 7.0)) / 256 * 7);
        }

        readonly Dictionary<string, int> below = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        static string Highest(OfficeChartSpec s)
        {
            if (s.Values.Count != 1 || s.Labels.Count != s.Values[0].Length || s.Labels.Count < 2) return "";
            int hi = -1, lo = -1;
            double[] v = s.Values[0];
            for (int i = 0; i < v.Length; i++) if (!double.IsNaN(v[i])) { if (hi < 0 || v[i] > v[hi]) hi = i; if (lo < 0 || v[i] < v[lo]) lo = i; }
            return hi < 0 || hi == lo ? "" : ". Highest: " + s.Labels[hi] + " " + v[hi].ToString("0.####", CultureInfo.InvariantCulture) + ", lowest: " + s.Labels[lo] + " " + v[lo].ToString("0.####", CultureInfo.InvariantCulture);
        }

        public string Chart(Dictionary<string, object> e)
        {
            Sheet sh = Pick(e), from = sh;
            string type = (OfficeArgs.Str(e, "type") ?? "bar").Trim().ToLowerInvariant();
            if (type == "doughnut") type = "donut";
            if (type == "barh" || type == "horizontal") type = "hbar";
            string[] types = { "bar", "column", "hbar", "stacked", "line", "area", "pie", "donut", "scatter" };
            if (Array.IndexOf(types, type) < 0) throw new OfficeException("type must be one of " + string.Join(", ", types));
            string range = OfficeArgs.Str(e, "data") ?? OfficeArgs.Str(e, "range"), said, by = (OfficeArgs.Str(e, "by") ?? "").Trim().ToLowerInvariant();
            List<string> parts = new List<string>();
            foreach (object o in OfficeArgs.List(e, "values") ?? new List<object>()) if (o is string && ((string)o).IndexOfAny("0123456789".ToCharArray()) > 0) parts.AddRange(((string)o).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            string names = OfficeArgs.Str(e, "labels");
            int c1 = 0, r1 = 1, c2 = 0, r2 = 1, label = -1, name = -1, first, last;
            bool across, header = false;
            List<int> lines = new List<int>();
            XmlElement data;
            Func<int, int, XmlElement> at = null;
            if (parts.Count > 0)
            {
                from = Named(parts[0], sh, out said);
                List<int[]> l = new List<int[]>();
                foreach (string p in parts) { string cells; int[] q = new int[4]; if (Named(p, from, out cells).Part != from.Part || !Area(cells, out q[0], out q[1], out q[2], out q[3])) throw new OfficeException("values should be ranges on one sheet, like D4:D15"); l.Add(q); }
                across = l[0][3] == l[0][1] && l[0][2] > l[0][0];
                first = across ? l[0][0] : l[0][1] - 1;
                last = across ? l[0][2] : l[0][3] - 1;
                foreach (int[] q in l)
                {
                    if ((across ? q[0] : q[1] - 1) != first || (across ? q[2] : q[3] - 1) != last) throw new OfficeException("the ranges in values must cover the same " + (across ? "columns" : "rows"));
                    for (int i = across ? q[1] - 1 : q[0]; i <= (across ? q[3] - 1 : q[2]); i++) lines.Add(i);
                }
                if (names != null) { string cells; int[] q = new int[4]; if (Named(names, from, out cells).Part != from.Part || !Area(cells, out q[0], out q[1], out q[2], out q[3])) throw new OfficeException("labels should be a range beside the values, like A4:A15"); label = across ? q[1] - 1 : q[0]; }
                data = Data(pkg.Xml(from.Part));
                Number(data);
                range = string.Join(", ", parts.ToArray());
            }
            else
            {
                string cells = null;
                if (range != null) from = Named(range, sh, out cells);
                if (range == null || !Area(cells, out c1, out r1, out c2, out r2) || c1 == c2 && r1 == r2) throw new OfficeException("data should be a range like A1:C6 (labels in the first column, names in the first row), or give labels and values as ranges");
                data = Data(pkg.Xml(from.Part));
                Number(data);
                across = by.StartsWith("row", StringComparison.Ordinal) || by.Length == 0 && c2 - c1 > r2 - r1;
                if (by.Length == 0 && c2 > c1 && r2 > r1)
                {
                    if (type == "pie" || type == "donut") across = r2 - r1 == 1 && c2 - c1 > 1;
                    else if (type == "line" || type == "area")
                    {
                        List<XmlElement> head = new List<XmlElement>(), side = new List<XmlElement>();
                        foreach (XmlElement r in OfficeXml.Children(data, S, "row"))
                        {
                            int n = RowNo(r);
                            if (n == r1) for (int i = c1 + 1; i <= c2; i++) head.Add(Cell(r, i, false));
                            else if (n > r1 && n <= r2) side.Add(Cell(r, c1, false));
                        }
                        bool there = Timely(head);
                        if (there != Timely(side)) across = there;
                    }
                }
                first = across ? c1 : r1 - 1;
                last = across ? c2 : r2 - 1;
                int a = across ? r1 - 1 : c1, b = across ? r2 - 1 : c2;
                if (b > a) label = a++;
                for (int i = a; i <= b; i++) lines.Add(i);
            }
            Dictionary<int, XmlElement> rows = new Dictionary<int, XmlElement>();
            foreach (XmlElement r in OfficeXml.Children(data, S, "row")) rows[RowNo(r)] = r;
            at = delegate(int line, int point) { XmlElement r; return rows.TryGetValue((across ? line : point) + 1, out r) ? Cell(r, across ? point : line, false) : null; };
            if (parts.Count > 0) { if (first > 0) { bool all = true; foreach (int i in lines) { XmlElement c = at(i, first - 1); if (c == null || Value(c).Length == 0 || !double.IsNaN(Num(c))) all = false; } if (all) name = first - 1; } }
            else
            {
                foreach (int i in lines) { XmlElement c = at(i, first); if (c != null && Value(c).Length > 0 && double.IsNaN(Num(c))) header = true; }
                if (!header && label >= 0 && last > first)
                {
                    XmlElement corner = at(label, first);
                    List<XmlElement> over = lines.ConvertAll<XmlElement>(delegate(int i) { return at(i, first); }), next = lines.ConvertAll<XmlElement>(delegate(int i) { return at(i, first + 1); });
                    if (corner == null || Value(corner).Length == 0) header = lines.Count > 1;
                    else header = double.IsNaN(Num(corner)) && over.TrueForAll(IsYear) && !next.TrueForAll(IsYear);
                }
                if (header) name = first++;
            }
            if (first > last) throw new OfficeException("the range has no data under its names");
            OfficeChartSpec spec = new OfficeChartSpec { Type = type, Title = OfficeArgs.Str(e, "title") ?? "", Format = OfficeArgs.Str(e, "format") };
            if (spec.Round && lines.Count > 1) lines.RemoveRange(1, lines.Count - 1);
            OfficeChart.Source src = new OfficeChart.Source { Sheet = from.Name, FirstRow = first, LastRow = last, NameRow = name, ValueCols = lines.ToArray(), Across = across };
            if (type == "scatter")
            {
                if (label < 0) throw new OfficeException("a scatter chart needs x values in the first column and y values beside them");
                src.XCols = new int[lines.Count];
                for (int i = 0; i < src.XCols.Length; i++) src.XCols[i] = label;
            }
            else src.LabelCol = label;
            int pts = last - first + 1;
            if (type != "scatter") for (int p = first; p <= last; p++) spec.Labels.Add(label >= 0 ? Text(at(label, p)) : (p - first + 1).ToString(CultureInfo.InvariantCulture));
            string code = null;
            foreach (int i in lines)
            {
                string nm = name >= 0 ? Text(at(i, name)) : "";
                spec.Names.Add(nm.Length > 0 ? nm : "Series " + (spec.Names.Count + 1));
                double[] vals = new double[pts], xs = type == "scatter" ? new double[pts] : null;
                for (int p = first; p <= last; p++)
                {
                    XmlElement c = at(i, p);
                    vals[p - first] = c != null ? Num(c) : double.NaN;
                    if (code == null && c != null && !double.IsNaN(vals[p - first]) && Code(c) != "General") code = Code(c);
                    if (xs != null) xs[p - first] = Num(at(label, p));
                }
                spec.Values.Add(vals);
                spec.Xs.Add(xs);
            }
            if (string.IsNullOrEmpty(spec.Format) && code != null && code.IndexOf('\u0001') < 0 && !CellFormat.IsDate(code)) spec.Format = code.Split(';')[0].Replace("_(", "").Replace("_)", "").Replace("* ", "").Replace("*", "");
            foreach (object o in OfficeArgs.List(e, "colors") ?? OfficeArgs.List(e, "color") ?? new List<object>()) if (o is string) { if (spec.Round) spec.Slices.Add((string)o); else spec.Colors.Add((string)o); }
            foreach (object o in OfficeArgs.List(e, "highlight") ?? new List<object>()) { int i = o is double ? (int)(double)o - 1 : spec.Labels.FindIndex(delegate(string s) { return string.Equals(s, o as string, StringComparison.OrdinalIgnoreCase); }); if (i >= 0) spec.Marked.Add(i); }
            spec.Show = OfficeArgs.Has(e, "show") ? OfficeArgs.Bool(e, "show") : spec.Values.Count == 1 && pts <= 12;
            XmlDocument sd = pkg.Xml(sh.Part);
            string drawing = null, place = OfficeArgs.Str(e, "at"), to = OfficeArgs.Str(e, "to");
            foreach (OfficePackage.Rel rel in pkg.Rels(sh.Part))
                if (!rel.External && rel.Type.EndsWith("/drawing", StringComparison.Ordinal) && pkg.Has(rel.Part)) drawing = rel.Part;
            double wide = Math.Max(200, Math.Min(2000, Pixels(OfficeArgs.Num(e, "width", 560)))), high = Math.Max(140, Math.Min(1600, Pixels(OfficeArgs.Num(e, "height", 320))));
            int ac = Right(Data(sd)) + 2, ar = 1, tc = 0, tr = 0;
            if (from.Part == sh.Part && parts.Count == 0) ar = r1;
            if (!string.IsNullOrEmpty(place)) { if (!ParseRef(place.Trim().Replace("$", ""), out ac, out ar)) throw new OfficeException("at should be a cell like F2"); }
            else { int next; if (below.TryGetValue(sh.Name, out next)) ar = next; ar = Free(drawing, ac, ar); below[sh.Name] = ar + (int)Math.Ceiling(high / 20) + 2; }
            if (!string.IsNullOrEmpty(to))
            {
                if (!ParseRef(to.Trim().Replace("$", ""), out tc, out tr) || tc <= ac || tr <= ar) throw new OfficeException("to should be a cell right of and below at, like N18");
                wide = 0;
                for (int c = ac; c < tc; c++) wide += Px(sd, c);
                high = 0;
                for (int r = ar; r < tr; r++) { XmlElement row = Row(Data(sd), r, false); double h; high += row != null && double.TryParse(row.GetAttribute("ht"), NumberStyles.Float, CultureInfo.InvariantCulture, out h) ? h / .75 : 20; }
            }
            OfficeChartLook look = new OfficeChartLook { Width = wide * .75, Height = high * .75, Size = 1000, Strong = "1F2328", Face = "Calibri", Accent = Hex(OfficeArgs.Str(e, "accent"), "accent") };
            if (look.Accent != null) look.Accent = look.Accent.Substring(2);
            bool instead = Vacate(drawing, ac, ar);
            string lies = Under(sd, drawing, ac, ar, wide, high);
            string chartPart = pkg.NewName("xl/charts/chart{0}.xml");
            pkg.Put(chartPart, OfficeChart.Xml(spec, src, false, look));
            pkg.Override(chartPart, OfficeChart.ChartType);
            if (drawing == null)
            {
                drawing = pkg.NewName("xl/drawings/drawing{0}.xml");
                pkg.Put(drawing, "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<xdr:wsDr xmlns:xdr=\"" + XDR + "\" xmlns:a=\"" + A + "\"></xdr:wsDr>");
                pkg.Override(drawing, "application/vnd.openxmlformats-officedocument.drawing+xml");
                OfficeXml.Attr(Slot(sd.DocumentElement, "drawing", Order1, false), "r", "id", R, pkg.AddRel(sh.Part, "http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing", drawing));
                pkg.Touch(sh.Part);
            }
            string crid = pkg.AddRel(drawing, OfficeChart.ChartRel, chartPart);
            XmlDocument dd = pkg.Xml(drawing);
            int id = 1;
            foreach (XmlElement cnv in OfficeXml.All(dd, XDR, "cNvPr")) { int v; if (int.TryParse(cnv.GetAttribute("id"), out v)) id = Math.Max(id, v); }
            id++;
            int charts = OfficeXml.All(dd, C, "chart").Count + 1;
            string tag = tr > 0 ? "twoCellAnchor" : "oneCellAnchor";
            string anchor = "<xdr:" + tag + " xmlns:xdr=\"" + XDR + "\" xmlns:a=\"" + A + "\"" + (tr > 0 ? " editAs=\"oneCell\"" : "") + "><xdr:from><xdr:col>" + ac + "</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>" + (ar - 1) + "</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:from>" +
                (tr > 0 ? "<xdr:to><xdr:col>" + tc + "</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>" + (tr - 1) + "</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:to>" : "<xdr:ext cx=\"" + (long)(wide * 9525) + "\" cy=\"" + (long)(high * 9525) + "\"/>") +
                "<xdr:graphicFrame macro=\"\"><xdr:nvGraphicFramePr><xdr:cNvPr id=\"" + id + "\" name=\"Chart " + charts + "\"" + (spec.Title.Length > 0 ? " descr=\"" + DocXml.Esc(spec.Title) + "\"" : "") + "/><xdr:cNvGraphicFramePr/></xdr:nvGraphicFramePr><xdr:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/></xdr:xfrm>" +
                "<a:graphic><a:graphicData uri=\"" + C + "\"><c:chart xmlns:c=\"" + C + "\" xmlns:r=\"" + R + "\" r:id=\"" + crid + "\"/></a:graphicData></a:graphic></xdr:graphicFrame><xdr:clientData/></xdr:" + tag + ">";
            XmlDocument frag = new XmlDocument();
            frag.LoadXml(anchor);
            dd.DocumentElement.AppendChild(dd.ImportNode(frag.DocumentElement, true));
            pkg.Touch(drawing);
            Touched.Add(sh.Name);
            return "Sheet " + sh.Name + ": " + (instead ? "replaced the chart at " + Name(ac, ar) + " with a " + type + " chart of " + range.ToUpperInvariant() : "added a " + type + " chart of " + range.ToUpperInvariant() + " at " + Name(ac, ar)) + " (" + spec.Values.Count + " series, " + pts + " points" + (across ? ", one line of the chart per row" : "") + ", " + Math.Round(wide) + " x " + Math.Round(high) + " px)" + Highest(spec) + lies;
        }

        static double Pixels(double v) { return v > 0 && v <= 60 ? v * 96 / 2.54 : v; }

        static bool Spot(XmlElement anchor, string side, out int col, out int row)
        {
            col = row = 0;
            XmlElement at = OfficeXml.Child(anchor, XDR, side), c = at == null ? null : OfficeXml.Child(at, XDR, "col"), r = at == null ? null : OfficeXml.Child(at, XDR, "row");
            return c != null && r != null && int.TryParse(c.InnerText, out col) && int.TryParse(r.InnerText, out row);
        }

        List<XmlElement> Placed(string drawing)
        {
            List<XmlElement> l = new List<XmlElement>();
            if (drawing == null) return l;
            foreach (XmlNode n in pkg.Xml(drawing).DocumentElement.ChildNodes)
            {
                XmlElement a = n as XmlElement;
                if (a != null && a.LocalName.EndsWith("CellAnchor", StringComparison.Ordinal) && OfficeXml.All(a, C, "chart").Count > 0) l.Add(a);
            }
            return l;
        }

        static int Foot(XmlElement anchor, int top)
        {
            int c, r;
            if (Spot(anchor, "to", out c, out r)) return r + 1;
            XmlElement ext = OfficeXml.Child(anchor, XDR, "ext");
            double cy;
            return top + (ext != null && double.TryParse(ext.GetAttribute("cy"), NumberStyles.Float, CultureInfo.InvariantCulture, out cy) ? (int)Math.Ceiling(cy / 9525 / 20) : 16);
        }

        int Free(string drawing, int col, int row)
        {
            foreach (XmlElement a in Placed(drawing))
            {
                int c, r;
                if (Spot(a, "from", out c, out r) && Math.Abs(c - col) < 8) row = Math.Max(row, Foot(a, r + 1) + 2);
            }
            return row;
        }

        bool Vacate(string drawing, int col, int row)
        {
            bool gone = false;
            foreach (XmlElement a in Placed(drawing))
            {
                int c, r;
                if (!Spot(a, "from", out c, out r) || c != col || r != row - 1) continue;
                string id = OfficeXml.All(a, C, "chart")[0].GetAttribute("id", R);
                foreach (OfficePackage.Rel rel in new List<OfficePackage.Rel>(pkg.Rels(drawing)))
                    if (rel.Id == id) { pkg.RemoveRel(drawing, rel.Id); if (!rel.External && pkg.Has(rel.Part)) pkg.Remove(rel.Part); }
                a.ParentNode.RemoveChild(a);
                pkg.Touch(drawing);
                gone = true;
            }
            return gone;
        }

        string Under(XmlDocument sheet, string drawing, int col, int row, double wide, double high)
        {
            int right = col, foot = row + (int)Math.Ceiling(high / 20);
            for (double left = wide; left > 0 && right < col + 60; right++) left -= Px(sheet, right);
            foreach (XmlElement a in Placed(drawing))
            {
                int c, r, tc, tr;
                if (!Spot(a, "from", out c, out r)) continue;
                int top = r + 1, end = Foot(a, top), far = c;
                if (Spot(a, "to", out tc, out tr)) far = tc;
                else
                {
                    XmlElement ext = OfficeXml.Child(a, XDR, "ext");
                    double cx;
                    if (ext == null || !double.TryParse(ext.GetAttribute("cx"), NumberStyles.Float, CultureInfo.InvariantCulture, out cx)) continue;
                    for (double left = cx / 9525; left > 0 && far < c + 60; far++) left -= Px(sheet, far);
                }
                if (col < far && c < right && row < end && top < foot) return ". It lies over the chart at " + Name(c, top) + ": give another at, or send that one again with a smaller width or height";
            }
            return "";
        }

        bool IsYear(XmlElement c) { double v = c == null ? double.NaN : Num(c); return v >= 1900 && v <= 2100 && v == Math.Floor(v); }

        static Regex time;

        bool Timely(List<XmlElement> cells)
        {
            if (time == null)
            {
                HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string l in new[] { "en", "fi", "de", "fr", "es", "it", "pt", "sv", "nl", "pl", "da", "nb", CultureInfo.CurrentCulture.TwoLetterISOLanguageName })
                    try
                    {
                        DateTimeFormatInfo f = CultureInfo.GetCultureInfo(l).DateTimeFormat;
                        foreach (string[] a in new[] { f.MonthNames, f.MonthGenitiveNames, f.AbbreviatedMonthNames, f.DayNames, f.AbbreviatedDayNames }) foreach (string s in a) if (s.Length > 1) names.Add(Regex.Escape(s.TrimEnd('.')));
                    }
                    catch (ArgumentException) { }
                const string Year = @"(?:19|20)\d{2}", End = @"(?:[\s./'\u2019\-]*(?:(?:19|20)?\d{2}))?";
                time = new Regex(@"^\s*(?:(?:FY\s?)?" + Year + @"(?:\s?[/\u2013\-]\s?(?:(?:19|20)?\d{2}))?|" + Year + @"-\d{2}-\d{2}.*|" + Year + @"[\s\-]?(?:Q[1-4]|H[12]|W\d{1,2})|(?:Q[1-4]|H[12]|W(?:eek)?\s?\d{1,2}|KW\s?\d{1,2}|Vko?\s?\d{1,2})" + End + @"|\d{1,2}[./\-]\d{1,2}(?:[./\-](?:19|20)?\d{2})?\.?|(?:\d{1,2}\.?\s)?(?:" + string.Join("|", new List<string>(names).ToArray()) + @")\.?" + End + @")\s*[*\u2020]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            int n = 0;
            foreach (XmlElement c in cells)
            {
                if (c == null || Value(c).Length == 0) continue;
                if (!IsYear(c) && !(double.IsNaN(Num(c)) ? time.IsMatch(Text(c)) : CellFormat.IsDate(Code(c)))) return false;
                n++;
            }
            return n > 1;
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

        string Told(XmlElement c)
        {
            double v = Num(c);
            string t = c.GetAttribute("t"), color;
            if (double.IsNaN(v) || t.Length > 0 && t != "n" || !CellFormat.IsDate(Code(c))) return Value(c);
            return CellFormat.Show(v, v == Math.Floor(v) ? "yyyy-mm-dd" : v < 1 ? "hh:mm:ss" : "yyyy-mm-dd hh:mm", CultureInfo.InvariantCulture, out color);
        }

        public string Inspect(string onlySheet, string range, HashSet<string> only) { return Inspect(onlySheet, range, only, null); }

        public string Inspect(string onlySheet, string range, HashSet<string> only, Dictionary<string, HashSet<int>> changed)
        {
            StringBuilder sb = new StringBuilder();
            List<Sheet> ss = Sheets();
            if (only == null && onlySheet == null)
            {
                sb.Append("Excel workbook: ").Append(ss.Count).Append(ss.Count == 1 ? " sheet" : " sheets").Append(". Cells show value, or =formula with its last saved result after →.\n");
            }
            int c1 = 0, r1 = 1, c2 = 25, r2 = int.MaxValue;
            bool ranged = false, up = false;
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
                if (changed == null) foreach (string cp in SheetCharts(sh)) sb.Append("  Chart ").Append(++k).Append(": ").Append(ChartEdit.Describe(pkg, cp)).Append('\n');
                List<XmlElement> rows = OfficeXml.Children(data, S, "row");
                List<XmlElement> keep = new List<XmlElement>();
                foreach (XmlElement row in rows)
                {
                    int r = RowNo(row);
                    if (r < r1 || r > r2 || OfficeXml.Children(row, S, "c").Count == 0) continue;
                    if (changed != null) { HashSet<int> mine; if (!changed.TryGetValue(sh.Name, out mine) || !mine.Contains(r)) continue; }
                    keep.Add(row);
                }
                int limit = ranged ? 400 : changed != null ? 30 : 60, aboveRow = -1;
                string wasTold = null;
                int toldAt = 0, toldFrom = 0, toldTo = 0;
                Dictionary<int, string> above = null;
                for (int i = 0; i < keep.Count; i++)
                {
                    if (keep.Count > limit && i == limit - 10) { sb.Append("  … ").Append(keep.Count - limit).Append(" more rows (use range to see them)\n"); i = keep.Count - 10; }
                    XmlElement row = keep[i];
                    List<string> cells = new List<string>(), keys = new List<string>();
                    List<int> at = new List<int>();
                    List<string[]> said = new List<string[]>();
                    int no = RowNo(row);
                    foreach (XmlElement c in OfficeXml.Children(row, S, "c"))
                    {
                        int col = CellCol(c);
                        if (col < c1 || col > c2) continue;
                        string f = Formula(c), v = Told(c);
                        if (f == null && v.Length == 0) continue;
                        double num;
                        if (f != null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out num)) v = num.ToString("G7", CultureInfo.InvariantCulture);
                        at.Add(col);
                        keys.Add(f == null ? null : Relative(f, col, no));
                        said.Add(new[] { f, f != null ? OfficeXml.Short(v, 40) : OfficeXml.Short(v, 80) });
                    }
                    Dictionary<int, string> now = new Dictionary<int, string>();
                    for (int a = 0; a < at.Count; )
                    {
                        int z = a;
                        while (keys[a] != null && z + 1 < at.Count && at[z + 1] == at[z] + 1 && keys[z + 1] == keys[a]) z++;
                        if (z < a + 2) z = a;
                        string f = said[a][0], name = OfficeChart.Col(at[a]) + (z > a ? RowName(no) + ":" + OfficeChart.Col(at[z]) + RowName(no) : ""), before;
                        bool same = f != null && above != null && aboveRow == no - 1 && above.TryGetValue(at[a], out before) && before == keys[a] + "|" + z;
                        string v = said[a][1] + (z > a ? (z > a + 1 ? ", " + said[a + 1][1] : "") + (z > a + 2 ? " \u2026 " : ", ") + said[z][1] : "");
                        cells.Add(name + (f == null ? " " + v : same ? " \u2191 " + v : " =" + f + (v.Length > 0 ? " \u2192 " + v : "")));
                        if (same) up = true;
                        if (f != null) now[at[a]] = keys[a] + "|" + z;
                        a = z + 1;
                    }
                    above = now;
                    aboveRow = no;
                    if (cells.Count == 0) continue;
                    string told = string.Join(" | ", cells.ToArray());
                    if (told == wasTold && RowNo(row) == toldTo + 1)
                    {
                        sb.Length = toldAt;
                        sb.Append("  ").Append(toldFrom).Append('-').Append(RowNo(row));
                    }
                    else { toldAt = sb.Length; toldFrom = RowNo(row); sb.Append("  ").Append(toldFrom); }
                    toldTo = RowNo(row);
                    wasTold = told;
                    sb.Append(": ").Append(told).Append('\n');
                    if (sb.Length > 16000) { sb.Append("  … (use range to see more)\n"); break; }
                }
            }
            if (up) sb.Append("\u2191 is the formula of the row above, moved down one row.\n");
            return sb.ToString();
        }

        static string RowName(int r) { return r.ToString(CultureInfo.InvariantCulture); }

        static readonly Regex RefSpot = new Regex("\"[^\"]*\"|'[^']*'!|(?<![\\p{L}\\d_.$])(\\$?)([A-Za-z]{1,3})(\\$?)(\\d{1,7})(?![\\p{L}\\d_(.!])", RegexOptions.CultureInvariant);

        internal static string Relative(string formula, int col, int row)
        {
            return RefSpot.Replace(formula, delegate(Match m)
            {
                if (!m.Groups[2].Success) return m.Value;
                int c = 0;
                foreach (char ch in m.Groups[2].Value.ToUpperInvariant()) c = c * 26 + ch - 'A' + 1;
                return (m.Groups[1].Length > 0 ? "$" + c : "c" + (c - 1 - col)) + (m.Groups[3].Length > 0 ? "$" + m.Groups[4].Value : "r" + (int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) - row));
            });
        }
    }
}
