using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    static class SheetMaker
    {
        const long MostDressed = 250000;
        static readonly Regex Totals = new Regex(@"^\W*(grand total|sub ?total|totals?|sum|in total|net total|overall|yhteens\u00E4|summa|loppusumma|v\u00E4lisumma|gesamt|summe|gesamtsumme|zwischensumme|totaal|totalt|i alt|total g\u00E9n\u00E9ral|totale|razem|celkem|\u0438\u0442\u043E\u0433\u043E|\u5408\u8A08|\u5408\u8BA1|\u603B\u8BA1|\uD569\uACC4)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Named = new Regex(@"(^|[\s_#.(-])(id|nr|no|num|number|code|zip|zipcode|postal|postcode|year|phone|tel|sku|ean|order|invoice|row|week|rank|vuosi|nro|numero|vuodet|viikko|puhelin|tilaus|lasku|jahr|nummer|plz|telefon|woche|a\u00F1o|ann\u00E9e|\u00E5r)([\s_#.):-]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Shares = new Regex(@"%|\b(share|margin|percent|percentage|growth|change|rate|ratio of|osuus|kate-?%|prosentti|kasvu|muutos|anteil|marge|wachstum|andel|part)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool Sums(string label) { return Totals.IsMatch(label ?? ""); }

        static Dictionary<string, object> Op(string op, string sheet, params object[] kv)
        {
            Dictionary<string, object> d = new Dictionary<string, object> { { "op", op }, { "sheet", sheet } };
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static object Get(Dictionary<string, object> o, params string[] keys) { object v; foreach (string k in keys) if (o.TryGetValue(k, out v) && v != null) return v; return null; }

        static IEnumerable<Dictionary<string, object>> Many(object v)
        {
            Dictionary<string, object> one = v as Dictionary<string, object>;
            if (one != null) { yield return one; yield break; }
            List<object> l = v as List<object>;
            if (l != null) foreach (object o in l) { one = o as Dictionary<string, object>; if (one != null) yield return one; }
        }

        static void Each(object v, string op, string sheet, List<Dictionary<string, object>> to)
        {
            foreach (Dictionary<string, object> d in Many(v)) { Dictionary<string, object> e = new Dictionary<string, object>(d); e["op"] = op; if (!e.ContainsKey("sheet") && sheet != null) e["sheet"] = sheet; to.Add(e); }
        }

        public static List<Dictionary<string, object>> Ops(Dictionary<string, object> o, string sheet)
        {
            List<Dictionary<string, object>> l = new List<Dictionary<string, object>>();
            object v = Get(o, "columns", "widths", "column_widths");
            if (v is List<object>)
            {
                Dictionary<string, object> w = new Dictionary<string, object>();
                int c = 0;
                foreach (object x in (List<object>)v) { double d = Graph.Number(x is Dictionary<string, object> ? Get((Dictionary<string, object>)x, "width") : x); if (!double.IsNaN(d)) w[XlsxWriter.Col(c)] = d; c++; }
                v = w.Count > 0 ? w : null;
            }
            if (v != null) l.Add(Op("size", sheet, "columns", v));
            v = Get(o, "heights", "row_heights");
            if (v != null) l.Add(Op("size", sheet, "rows", v));
            Each(Get(o, "format", "formats", "styles", "style"), "format", sheet, l);
            v = Get(o, "merge", "merges", "merged");
            if (v != null) l.Add(Op("merge", sheet, "range", v));
            Dictionary<string, object> view = Op("view", sheet);
            foreach (string k in new[] { "freeze", "grid", "tab", "filter", "zoom", "hidden" }) { v = Get(o, k); if (v != null) view[k] = v; }
            v = Get(o, "gridlines");
            if (v != null) view["grid"] = v;
            v = Get(o, "tab_color", "tab_colour");
            if (v != null) view["tab"] = v;
            if (view.Count > 2) l.Add(view);
            Each(Get(o, "conditions", "conditional"), "condition", sheet, l);
            Each(Get(o, "choices", "validation", "dropdowns"), "choices", sheet, l);
            Dictionary<string, object> names = Get(o, "names") as Dictionary<string, object>;
            if (names != null) foreach (KeyValuePair<string, object> kv in names) l.Add(Op("name", sheet, "name", kv.Key, "refers", kv.Value));
            if (Get(o, "inputs") is bool && (bool)Get(o, "inputs")) l.Add(Op("inputs", sheet));
            Each(Get(o, "print"), "print", sheet, l);
            Each(Get(o, "charts", "chart"), "chart", sheet, l);
            foreach (Dictionary<string, object> d in Many(Get(o, "edits"))) { if (!d.ContainsKey("sheet") && sheet != null) d["sheet"] = sheet; if (d.ContainsKey("op")) l.Add(d); }
            return l;
        }

        static int Filled(List<XlsxCell> r) { int n = 0; foreach (XlsxCell c in r) if (c.Kind != XlsxCell.Empty) n++; return n; }

        static bool Texts(List<XlsxCell> r) { foreach (XlsxCell c in r) if (c.Kind != XlsxCell.Empty && c.Kind != XlsxCell.Text) return false; return true; }

        static int Heading(XlsxSheet s)
        {
            if (s.Header && (s.Rows.Count < 2 || Filled(s.Rows[0]) > 1 || Filled(s.Rows[1]) < 2)) return 0;
            for (int i = 0; i < Math.Min(12, s.Rows.Count - 1); i++)
            {
                if (Filled(s.Rows[i]) < 2 || !Texts(s.Rows[i])) continue;
                if (Filled(s.Rows[i + 1]) >= 2 && !Texts(s.Rows[i + 1])) return i;
                if (i + 2 < s.Rows.Count && Filled(s.Rows[i]) > 2 && Filled(s.Rows[i + 1]) > 2 && Filled(s.Rows[i + 2]) > 2) return i;
                return -1;
            }
            return -1;
        }

        static int Decimals(double v) { string t = Math.Abs(v).ToString("0.##########", CultureInfo.InvariantCulture); int d = t.IndexOf('.'); return d < 0 ? 0 : t.Length - d - 1; }

        static readonly Regex Simple = new Regex(@"^(#,##0|0)(\.0+)?$");

        static string Numbers(List<double> l, string head, int dec)
        {
            double most = 0;
            bool years = true;
            foreach (double v in l) { most = Math.Max(most, Math.Abs(v)); dec = Math.Max(dec, Decimals(v)); if (v != Math.Floor(v) || v < 1900 || v > 2100) years = false; }
            if (l.Count == 0 || years || Named.IsMatch(head)) return null;
            if (dec == 0) return most >= 1000 ? "#,##0" : null;
            if (most <= 1.5 && head.IndexOf('%') >= 0) return dec > 3 ? "0.0%" : "0%";
            if (dec > 2 && most < 10) return null;
            return (most >= 1000 ? "#,##0." : "0.") + (dec == 1 ? "0" : "00");
        }

        public static void Top(XlsxSheet s, HashSet<string> own, BookEdit be)
        {
            int cols = s.Rows[0].Count;
            string right = XlsxWriter.Col(cols - 1);
            be.Style(Op("format", s.Name, "range", "A1:" + right + "1", "bold", true, "fill", "#F2F4F7", "border", "bottom #B8C0CC", "valign", "top"));
            for (int c = 0; c < cols; c++)
            {
                int nums = 0, texts = 0;
                for (int r = 1; r < s.Rows.Count; r++) if (c < s.Rows[r].Count) { int k = s.Rows[r][c].Kind; if (k == XlsxCell.Number || k == XlsxCell.Formula) nums++; else if (k == XlsxCell.Text) texts++; }
                if (nums > 0 && nums >= texts * 2) be.Style(Op("format", s.Name, "range", XlsxWriter.Col(c) + "1", "align", "right"));
            }
            if (!own.Contains("freeze") && s.Rows.Count > 8) be.View(Op("view", s.Name, "freeze", "A2"));
            if (!own.Contains("filter") && s.Rows.Count > 12) be.View(Op("view", s.Name, "filter", "A1:" + right + s.Rows.Count));
        }

        public static void Dressed(XlsxSheet s, HashSet<string> own, BookEdit be)
        {
            List<Dictionary<string, object>> l = new List<Dictionary<string, object>>();
            Dress(s, own, l);
            foreach (Dictionary<string, object> e in l) try { OfficeTool.Apply((string)e["op"], e, null, be, null); } catch (OfficeException) { }
        }

        static void Dress(XlsxSheet s, HashSet<string> own, List<Dictionary<string, object>> to)
        {
            int cols = 0, h = Heading(s);
            foreach (List<XlsxCell> r in s.Rows) cols = Math.Max(cols, r.Count);
            if (cols == 0) return;
            string right = XlsxWriter.Col(cols - 1);
            for (int i = 0; i < Math.Min(h < 0 ? 1 : h, s.Rows.Count); i++)
            {
                if (Filled(s.Rows[i]) != 1 || s.Rows[i].Count == 0 || s.Rows[i][0].Kind != XlsxCell.Text) continue;
                if (i == 0 && s.Rows.Count > 2) to.Add(Op("format", s.Name, "range", "A1", "bold", true, "size", 16.0, "wrap", false));
                else if (i > 0) to.Add(Op("format", s.Name, "range", "A" + (i + 1), "color", "#57606A", "wrap", false));
            }
            if (h < 0) return;
            int end = h;
            while (end + 1 < s.Rows.Count && Filled(s.Rows[end + 1]) > 0) end++;
            int first = 0;
            Func<int, bool> bare = delegate(int c) { for (int r = h; r <= end; r++) if (c < s.Rows[r].Count && s.Rows[r][c].Kind != XlsxCell.Empty) return false; return true; };
            while (first < cols - 1 && bare(first)) first++;
            string left = XlsxWriter.Col(first), top = (h + 1).ToString(CultureInfo.InvariantCulture);
            int last = Math.Max(first, s.Rows[h].Count - 1);
            right = XlsxWriter.Col(last);
            if (h > 0)
            {
                to.Add(Op("format", s.Name, "range", left + top + ":" + right + top, "bold", true, "fill", "#F2F4F7", "border", "bottom #B8C0CC", "valign", "top"));
                for (int c = first; c <= last; c++)
                {
                    int nums = 0, texts = 0;
                    for (int r = h + 1; r <= end; r++) if (c < s.Rows[r].Count) { int k = s.Rows[r][c].Kind; if (k == XlsxCell.Number || k == XlsxCell.Formula) nums++; else if (k == XlsxCell.Text) texts++; }
                    if (nums > 0 && nums >= texts * 2) to.Add(Op("format", s.Name, "range", XlsxWriter.Col(c) + top, "align", "right"));
                }
                if (end - h >= 8 && !own.Contains("freeze")) to.Add(Op("view", s.Name, "freeze", "A" + (h + 2)));
                if (end - h >= 12 && !own.Contains("filter")) to.Add(Op("view", s.Name, "filter", left + top + ":" + right + (end + 1)));
                if (!own.Contains("grid") && s.Rows.Count < 80) to.Add(Op("view", s.Name, "grid", false));
            }
            for (int i = end + 1; i + 1 < s.Rows.Count; i++)
            {
                List<XlsxCell> top2 = s.Rows[i], below = s.Rows[i + 1];
                if (Filled(top2) < 2 || top2.Exists(delegate(XlsxCell x) { return x.Kind != XlsxCell.Empty && x.Kind != XlsxCell.Text; }) || Filled(s.Rows[i - 1]) > 1) continue;
                if (!below.Exists(delegate(XlsxCell x) { return x.Kind == XlsxCell.Number || x.Kind == XlsxCell.Formula; })) continue;
                int from = top2.FindIndex(delegate(XlsxCell x) { return x.Kind != XlsxCell.Empty; }), to2 = top2.FindLastIndex(delegate(XlsxCell x) { return x.Kind != XlsxCell.Empty; }), stop = i;
                while (stop + 1 < s.Rows.Count && Filled(s.Rows[stop + 1]) > 0) stop++;
                string no = (i + 1).ToString(CultureInfo.InvariantCulture);
                to.Add(Op("format", s.Name, "range", XlsxWriter.Col(from) + no + ":" + XlsxWriter.Col(to2) + no, "bold", true, "fill", "#F2F4F7", "border", "bottom #B8C0CC", "valign", "top"));
                for (int c = from; c <= to2; c++)
                {
                    int nums = 0, texts = 0;
                    for (int r = i + 1; r <= stop; r++) if (c < s.Rows[r].Count) { int k = s.Rows[r][c].Kind; if (k == XlsxCell.Number || k == XlsxCell.Formula) nums++; else if (k == XlsxCell.Text) texts++; }
                    if (nums > 0 && nums >= texts * 2) to.Add(Op("format", s.Name, "range", XlsxWriter.Col(c) + no, "align", "right"));
                }
                i = stop;
            }
            bool right0 = false;
            for (int c = first; c <= last; c++)
            {
                List<double> l = new List<double>();
                bool plain = true;
                int numbers = 0, texts = 0, dec = 0;
                for (int r = h + 1; r <= end; r++)
                {
                    if (c >= s.Rows[r].Count) continue;
                    XlsxCell x = s.Rows[r][c];
                    if (x.Kind == XlsxCell.Number) { if (x.Format != null && !Simple.IsMatch(x.Format)) plain = false; l.Add(x.Num); if (x.Format != null && x.Format.IndexOf('.') >= 0) dec = Math.Max(dec, x.Format.Length - x.Format.IndexOf('.') - 1); if (r <= end) numbers++; }
                    else if (x.Kind == XlsxCell.Formula) numbers++;
                    else if (x.Kind == XlsxCell.Text) texts++;
                }
                if (numbers == 0 && texts > 0 && right0) to.Add(Op("format", s.Name, "range", XlsxWriter.Col(c) + top + ":" + XlsxWriter.Col(c) + (end + 1), "indent", 1.0));
                right0 = numbers > 0 && numbers >= texts * 2;
                string head = c < s.Rows[h].Count ? s.Rows[h][c].Value : "", f = plain && l.Count > 0 ? Numbers(l, head, dec) : null;
                if (f != null) to.Add(Op("format", s.Name, "range", XlsxWriter.Col(c) + (h + 2) + ":" + XlsxWriter.Col(c) + (end + 1), "format", f));
            }
            for (int r = Math.Max(h + 2, end - 2); r <= end; r++)
            {
                XlsxCell name = null;
                foreach (XlsxCell x in s.Rows[r]) if (x.Kind == XlsxCell.Text) { name = x; break; }
                int sums = 0, others = 0;
                foreach (XlsxCell x in s.Rows[r]) if (x.Kind == XlsxCell.Formula) { if (Regex.IsMatch(x.Value, @"^(SUM|SUBTOTAL)\(", RegexOptions.IgnoreCase)) sums++; else others++; } else if (x.Kind == XlsxCell.Number) others++;
                if (name != null && Totals.IsMatch(name.Value) || sums > 0 && sums >= others && r == end && end - h > 2 && Down(s.Rows[r])) to.Add(Op("format", s.Name, "range", left + (r + 1) + ":" + right + (r + 1), "bold", true, "border", "top #8C959F"));
            }
        }

        static bool Down(List<XlsxCell> row)
        {
            for (int c = 0; c < row.Count; c++)
            {
                if (row[c].Kind != XlsxCell.Formula) continue;
                Match m = Regex.Match(row[c].Value, @"^(?:SUM|SUBTOTAL)\((?:\d+,)?\$?([A-Z]{1,3})\$?\d+:\$?([A-Z]{1,3})\$?\d+\)$", RegexOptions.IgnoreCase);
                if (m.Success && m.Groups[1].Value.ToUpperInvariant() == XlsxWriter.Col(c) && m.Groups[2].Value.ToUpperInvariant() == XlsxWriter.Col(c)) return true;
            }
            return false;
        }

        static string Said(SheetBook b, SheetCell c) { return c.Style < b.Formats.Count ? b.Formats[c.Style] : "General"; }

        static string From(SheetBook b, Dictionary<SheetCell, string> given, SheetGrid g, int col, int row, SheetNode n, int deep)
        {
            if (n == null || deep > 6) return null;
            if (n.Kind == SheetNode.Name)
            {
                string at;
                if (!b.Calc.Names.TryGetValue(n.Text, out at)) return null;
                try { return From(b, given, g, 0, 1, SheetParser.Parse(at, 0, 1), deep + 1); } catch (FormulaException) { return null; }
            }
            if (n.Kind == SheetNode.Ref)
            {
                SheetGrid s = n.Sheet == null ? g : b.Calc.Sheet(n.Sheet);
                if (s == null) return null;
                int c1 = n.C1 + (n.AC1 ? 0 : col), r1 = n.R1 + (n.AR1 ? 0 : row), c2 = n.C2 + (n.AC2 ? 0 : col), r2 = n.R2 + (n.AR2 ? 0 : row);
                if (!n.Area) { c2 = c1; r2 = r1; }
                for (int r = Math.Min(r1, r2); r <= Math.Min(Math.Max(r1, r2), Math.Min(r1, r2) + 200); r++)
                    for (int c = Math.Min(c1, c2); c <= Math.Min(Math.Max(c1, c2), Math.Min(c1, c2) + 60); c++)
                    {
                        SheetCell x = s.At(c, r);
                        if (x == null || !(x.Value is double)) continue;
                        string f;
                        if (given.TryGetValue(x, out f)) return f;
                        f = Said(b, x);
                        return f == "General" && x.Formula != null && x != g.At(col, row) ? "?" : f;
                    }
                return null;
            }
            if (n.Args == null) return null;
            if (n.Kind == SheetNode.Call)
            {
                if (n.Text.StartsWith("COUNT", StringComparison.Ordinal) || Array.IndexOf(Whole, n.Text) >= 0) return "0";
                if (n.Text == "IF" || n.Text == "IFERROR" || n.Text == "IFNA") { for (int i = n.Text == "IF" ? 1 : 0; i < n.Args.Length; i++) { string f = From(b, given, g, col, row, n.Args[i], deep + 1); if (f != null && f != "General") return f; } return null; }
                if (n.Text == "SUMIF" || n.Text == "SUMIFS" || n.Text == "AVERAGEIF" || n.Text == "AVERAGEIFS" || n.Text == "MAXIFS" || n.Text == "MINIFS")
                    return n.Args.Length == 0 ? null : From(b, given, g, col, row, n.Text.EndsWith("IFS", StringComparison.Ordinal) || n.Args.Length < 3 ? n.Args[0] : n.Args[2], deep + 1);
                if (n.Text.EndsWith("LOOKUP", StringComparison.Ordinal) || n.Text == "INDEX") return n.Args.Length < 2 ? null : From(b, given, g, col, row, n.Text == "XLOOKUP" && n.Args.Length > 2 ? n.Args[2] : n.Args[n.Text == "INDEX" ? 0 : 1], deep + 1);
                if (Array.IndexOf(Same, n.Text) >= 0) foreach (SheetNode a in n.Args) { string f = From(b, given, g, col, row, a, deep + 1); if (f != null && f != "General") return f; }
                return null;
            }
            if (n.Kind == SheetNode.Op && n.Text == "/")
            {
                string a = From(b, given, g, col, row, n.Args[0], deep + 1), d = From(b, given, g, col, row, n.Args[1], deep + 1);
                if (a == "?" || d == "?") return "?";
                if (a != null && a != "General" && a != "0" && (d == null || d == "General" || d == "0" || Money(a) && !Money(d))) return a;
                return "/";
            }
            string got = null;
            foreach (SheetNode a in n.Args)
            {
                string f = From(b, given, g, col, row, a, deep + 1);
                if (f == null || f == "General") continue;
                if (f == "?") { got = f; break; }
                if (n.Text == "-" && f == "/" && Array.IndexOf(n.Args, a) == 0) return "%";
                if (got == null || got.EndsWith("%", StringComparison.Ordinal) && n.Text == "*" || Money(f) && !Money(got)) got = f;
            }
            return got;
        }

        public static bool Money(string f) { return f.IndexOfAny(new[] { '\u20AC', '$', '\u00A3', '\u00A5' }) >= 0 || f.IndexOf("kr", StringComparison.OrdinalIgnoreCase) >= 0; }

        static readonly string[] Whole = { "ROW", "ROWS", "COLUMN", "COLUMNS", "MATCH", "LEN", "YEAR", "MONTH", "DAY", "WEEKDAY", "WEEKNUM", "ISOWEEKNUM", "RANK", "RANK.EQ", "DAYS", "NETWORKDAYS", "DATEDIF" };
        static readonly string[] Same = { "SUM", "AVERAGE", "MIN", "MAX", "MEDIAN", "SUBTOTAL", "ROUND", "ROUNDUP", "ROUNDDOWN", "ABS", "SUMPRODUCT", "LARGE", "SMALL", "STDEV", "STDEV.S", "STDEV.P", "CEILING", "FLOOR", "MROUND", "INT", "TRUNC", "QUARTILE", "PERCENTILE", "EDATE", "EOMONTH", "WORKDAY", "FV", "PV", "PMT", "NPV", "IPMT", "PPMT", "FORECAST", "TREND" };

        static string Label(SheetGrid g, int col, int row)
        {
            StringBuilder s = new StringBuilder();
            for (int c = col - 1; c >= 0; c--) { SheetCell x = g.At(c, row); if (x != null && x.Value is string) { s.Append(x.Value).Append(' '); break; } }
            for (int r = row - 1; r > 0; r--) { SheetCell x = g.At(col, r); if (x != null && x.Value is string) { s.Append(x.Value); break; } }
            return s.ToString();
        }

        static void Shape(BookEdit be, SheetBook b, bool fresh)
        {
            Dictionary<SheetCell, string> given = new Dictionary<SheetCell, string>();
            foreach (SheetGrid g in b.Calc.Sheets)
            {
                List<long> keys = new List<long>();
                foreach (KeyValuePair<long, SheetCell> kv in g.Cells) if (kv.Value.Formula != null && kv.Value.Value is double && Said(b, kv.Value) == "General" && (fresh || be.Fresh.Contains(g.Name) || be.New.Contains(g.Name + "!" + kv.Key.ToString(CultureInfo.InvariantCulture)))) keys.Add(kv.Key);
                if (keys.Count == 0) continue;
                keys.Sort();
                for (int pass = 0; pass < 4; pass++)
                    foreach (long key in keys)
                    {
                        SheetCell c = g.Cells[key];
                        if (given.ContainsKey(c)) continue;
                        int col = (int)(key & 0xFFFFF), row = (int)(key >> 20);
                        double v = (double)c.Value;
                        string f = From(b, given, g, col, row, c.Node, 0), label = null;
                        if (f == "?") { if (pass < 3) continue; f = null; }
                        if (f == "/") { label = Label(g, col, row); f = Shares.IsMatch(label) || Math.Abs(v) < 1 && v != 0 && Decimals(v) > 1 ? "%" : null; if (f == null && pass < 3) f = "/"; }
                        if (f == "%") f = "0.0%";
                        if (f == "/" || f == null && pass < 3) continue;
                        if (f == "0" || f == null || f == "General") f = v == Math.Floor(v) ? Math.Abs(v) >= 1000 && !(f == "0" && v >= 1900 && v <= 2100) ? "#,##0" : null : Shares.IsMatch(label ?? Label(g, col, row)) && Math.Abs(v) <= 1.5 ? "0.0%" : Math.Abs(v) >= 1000 ? "#,##0.00" : Math.Abs(v) >= 0.01 ? "0.00" : null;
                        if (f != null) given[c] = f;
                    }
                Even(g, keys, given, true);
                Even(g, keys, given, false);
                Money(g, keys, given);
                Dictionary<string, List<string>> want = new Dictionary<string, List<string>>();
                foreach (long key in keys)
                {
                    string f;
                    if (!given.TryGetValue(g.Cells[key], out f)) continue;
                    if (!want.ContainsKey(f)) want[f] = new List<string>();
                    want[f].Add(BookEdit.Name((int)(key & 0xFFFFF), (int)(key >> 20)));
                    b.Formats.Add(f);
                    g.Cells[key].Style = b.Formats.Count - 1;
                }
                foreach (KeyValuePair<string, List<string>> kv in want)
                {
                    List<object> l = new List<object>();
                    foreach (string r in Blocks(kv.Value)) l.Add(r);
                    be.Style(Op("format", g.Name, "range", l, "format", kv.Key == "\u0001" ? "date" : kv.Key));
                }
            }
        }

        static void Spilled(BookEdit be, SheetBook b, Func<SheetGrid, long, bool> own)
        {
            foreach (SheetGrid g in b.Calc.Sheets)
                foreach (KeyValuePair<long, SheetCell> kv in new List<KeyValuePair<long, SheetCell>>(g.Cells))
                {
                    SheetCell c = kv.Value;
                    if (!c.Dynamic || c.SpanCols * (long)c.SpanRows < 2 || !own(g, kv.Key)) continue;
                    int col = (int)(kv.Key & 0xFFFFF), row = (int)(kv.Key >> 20);
                    SheetNode from = SheetArrays.Source(c.Node);
                    SheetArea a = from == null ? null : b.Calc.Area(g, col, row, from);
                    for (int k = 0; k < c.SpanCols; k++)
                    {
                        string f = a == null || a.Wide != c.SpanCols ? Said(b, c) : null;
                        for (int r = a == null ? 1 : a.R1; f == null && r <= Math.Min(a.R2, a.R1 + 60); r++)
                        {
                            SheetCell o = a.Sheet.At(a.C1 + k, r);
                            if (o != null && o.Value is double) f = Said(b, o);
                        }
                        if (f == null || f == "General") continue;
                        be.Style(Op("format", g.Name, "range", BookEdit.Name(col + k, row) + ":" + BookEdit.Name(col + k, row + c.SpanRows - 1), "format", f));
                    }
                }
        }

        static void Links(BookEdit be, SheetBook b, Func<SheetGrid, long, bool> own)
        {
            foreach (SheetGrid g in b.Calc.Sheets)
            {
                List<string> l = new List<string>();
                foreach (KeyValuePair<long, SheetCell> kv in g.Cells)
                    if (kv.Value.Node != null && kv.Value.Node.Kind == SheetNode.Call && kv.Value.Node.Text == "HYPERLINK" && own(g, kv.Key)) l.Add(BookEdit.Name((int)(kv.Key & 0xFFFFF), (int)(kv.Key >> 20)));
                if (l.Count == 0) continue;
                List<object> at = new List<object>();
                foreach (string r in Blocks(l)) at.Add(r);
                be.Style(Op("format", g.Name, "range", at, "color", "#0563C1", "underline", true));
            }
        }

        static readonly Regex Digits = new Regex(@"0(\.0+)?");

        static void Money(SheetGrid g, List<long> keys, Dictionary<SheetCell, string> given)
        {
            HashSet<int> full = new HashSet<int>();
            foreach (KeyValuePair<long, SheetCell> kv in g.Cells) if (kv.Value.Value != null) full.Add((int)(kv.Key >> 20));
            Dictionary<string, List<SheetCell>> now = new Dictionary<string, List<SheetCell>>();
            Action level = delegate
            {
                foreach (List<SheetCell> l in now.Values)
                {
                    string most = null;
                    foreach (SheetCell c in l) if (most == null || Digits.Match(given[c]).Length > Digits.Match(most).Length) most = given[c];
                    foreach (SheetCell c in l) given[c] = most;
                }
                now.Clear();
            };
            int last = -1;
            foreach (long key in keys)
            {
                int row = (int)(key >> 20);
                bool cut = false;
                for (int r = last + 1; last >= 0 && r < row; r++) if (!full.Contains(r)) cut = true;
                if (cut) level();
                last = row;
                string f;
                if (!given.TryGetValue(g.Cells[key], out f) || !Money(f)) continue;
                string kind = Digits.Replace(f, "0");
                if (!now.ContainsKey(kind)) now[kind] = new List<SheetCell>();
                now[kind].Add(g.Cells[key]);
            }
            level();
        }

        static void Even(SheetGrid g, List<long> keys, Dictionary<SheetCell, string> given, bool rows)
        {
            Dictionary<int, List<SheetCell>> lines = new Dictionary<int, List<SheetCell>>();
            foreach (long key in keys)
            {
                SheetCell c = g.Cells[key];
                string f;
                if (given.TryGetValue(c, out f) && !Simple.IsMatch(f)) continue;
                int at = rows ? (int)(key >> 20) : (int)(key & 0xFFFFF);
                if (!lines.ContainsKey(at)) lines[at] = new List<SheetCell>();
                lines[at].Add(c);
            }
            foreach (List<SheetCell> l in lines.Values)
            {
                if (l.Count < 3) continue;
                Dictionary<string, int> shapes = new Dictionary<string, int>();
                int most = 0, dec = 0;
                bool sep = false;
                foreach (SheetCell c in l)
                {
                    if (c.Node == null) continue;
                    string s = SheetCheck.Shape(c.Node), f;
                    int n;
                    shapes.TryGetValue(s, out n);
                    shapes[s] = n + 1;
                    most = Math.Max(most, n + 1);
                    if (!given.TryGetValue(c, out f)) continue;
                    sep |= f[0] == '#';
                    if (f.IndexOf('.') >= 0) dec = Math.Max(dec, f.Length - f.IndexOf('.') - 1);
                }
                if (most < l.Count * 0.6 || !sep && dec == 0) continue;
                foreach (SheetCell c in l) given[c] = (sep ? "#,##0" : "0") + (dec > 0 ? "." + new string('0', dec) : "");
            }
        }

        static List<string> Blocks(List<string> cells)
        {
            Dictionary<int, List<int>> cols = new Dictionary<int, List<int>>();
            foreach (string s in cells) { int c, r; BookEdit.ParseRef(s, out c, out r); if (!cols.ContainsKey(c)) cols[c] = new List<int>(); cols[c].Add(r); }
            List<string> l = new List<string>();
            foreach (KeyValuePair<int, List<int>> kv in cols)
            {
                kv.Value.Sort();
                int from = kv.Value[0], to = from;
                for (int i = 1; i <= kv.Value.Count; i++)
                {
                    if (i < kv.Value.Count && kv.Value[i] == to + 1) { to++; continue; }
                    l.Add(BookEdit.Name(kv.Key, from) + (to > from ? ":" + BookEdit.Name(kv.Key, to) : ""));
                    if (i < kv.Value.Count) from = to = kv.Value[i];
                }
            }
            return l;
        }

        static string Word(string op, string said, Exception e) { return (said != null ? said + ": " : "") + op + " left out: " + e.Message; }

        public static byte[] Finish(byte[] data, List<XlsxSheet> sheets, List<string> problems, out string check)
        {
            check = "";
            long count = 0;
            bool any = false;
            foreach (XlsxSheet s in sheets) { foreach (List<XlsxCell> r in s.Rows) count += r.Count; if (s.Edits != null && s.Edits.Count > 0) any = true; }
            bool dress = count <= MostDressed;
            if (!dress) { if (any) problems.Add("the sheets hold over 250,000 cells, so the formatting was left out"); return SheetCheck.Report(data, out data).Length == 0 ? data : Reported(data, out check); }
            OfficePackage p = new OfficePackage(data);
            BookEdit be = new BookEdit(p);
            List<Dictionary<string, object>> all = new List<Dictionary<string, object>>(), late = new List<Dictionary<string, object>>();
            foreach (XlsxSheet s in sheets)
            {
                HashSet<string> own = new HashSet<string>();
                if (s.Edits != null) foreach (Dictionary<string, object> e in s.Edits) foreach (string k in e.Keys) own.Add(k);
                Dress(s, own, all);
            }
            foreach (Dictionary<string, object> e in all) try { OfficeTool.Apply((string)e["op"], e, null, be, null); } catch (OfficeException) { }
            foreach (XlsxSheet s in sheets) if (s.Edits != null) foreach (Dictionary<string, object> e in s.Edits)
                    {
                        string op = (OfficeArgs.Str(e, "op") ?? "").Trim().ToLowerInvariant();
                        if (op == "chart" || op == "add_chart") { late.Add(e); continue; }
                        try { OfficeTool.Apply(op, e, null, be, null); } catch (OfficeException ex) { problems.Add(Word(op, OfficeArgs.Str(e, "sheet"), ex)); }
                    }
            StringBuilder charts = new StringBuilder();
            check = Settle(p, be, true, late, delegate(Dictionary<string, object> e, string said, OfficeException ex) { if (ex != null) problems.Add(Word("chart", OfficeArgs.Str(e, "sheet"), ex)); else charts.Append(said).Append(".\n"); });
            check = charts + check;
            return p.Save();
        }

        static byte[] Reported(byte[] data, out string check) { SheetBook b = new SheetBook(new OfficePackage(data)); b.Calc.All(); check = SheetCheck.Say(SheetCheck.Look(b)); return data; }

        public static string Settle(OfficePackage p, BookEdit be, bool fresh, List<Dictionary<string, object>> charts, Action<Dictionary<string, object>, string, OfficeException> told)
        {
            be.Finish();
            string check = "";
            SheetBook b = new SheetBook(p);
            if (b.Formulas)
            {
                Func<SheetGrid, long, bool> own = delegate(SheetGrid g, long key) { return fresh || be.Fresh.Contains(g.Name) || be.New.Contains(g.Name + "!" + key.ToString(CultureInfo.InvariantCulture)); };
                SheetArrays.Mark(b, delegate(SheetGrid g, long key) { return own(g, key) || be.Copied.Contains(g.Name + "!" + key.ToString(CultureInfo.InvariantCulture)); });
                b.Calc.All();
                b.Trust();
                Shape(be, b, fresh);
                Spilled(be, b, own);
                Links(be, b, own);
                check = SheetCheck.Say(SheetCheck.Look(b));
                b.Keep();
            }
            be.Fit(b, fresh);
            foreach (Dictionary<string, object> e in be.Later) told(null, be.Chart(e), null);
            foreach (Dictionary<string, object> e in charts)
            {
                string said = null;
                OfficeException bad = null;
                try { said = be.Chart(e); } catch (OfficeException ex) { bad = ex; }
                told(e, said, bad);
            }
            return check;
        }
    }
}
