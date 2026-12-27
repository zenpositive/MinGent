using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class RowSlide
    {
        public const double Length = 260;
        public int From;
        public double Born;
        public bool Moving { get { return Motion.Now - Born < Length; } }
        public int Now { get { double t = (Motion.Now - Born) / Length; return t >= 1 ? 0 : (int)Math.Round(From * (1 - Curve.Out(Math.Max(0, t)))); } }
    }

    sealed class TableState
    {
        public int Col = -1;
        public bool Down, Sorts, Foot;
        public double Born = -10000;
        public char[] Kinds;
        public List<object[]> Keys = new List<object[]>();
        public int[] Order;
        public Dictionary<int, int> Tops = new Dictionary<int, int>(), Before = new Dictionary<int, int>();

        public bool First(int c) { return Kinds[c] == 'n'; }

        public void Click(int c, bool move)
        {
            if (c < 0 || c >= Kinds.Length) return;
            if (Col != c) { Col = c; Down = First(c); }
            else if (Down == First(c)) Down = !Down;
            else Col = -1;
            Before = new Dictionary<int, int>(Tops);
            Born = move ? Motion.Now : -10000;
            int n = Keys.Count - (Foot ? 1 : 0);
            List<int> l = new List<int>();
            for (int i = 0; i < n; i++) l.Add(i);
            if (Col >= 0)
                l.Sort(delegate(int a, int b)
                {
                    object x = Keys[a][Col], y = Keys[b][Col];
                    if (x == null || y == null) return x == null && y == null ? a.CompareTo(b) : x == null ? 1 : -1;
                    int k = x is double && y is double ? ((double)x).CompareTo((double)y) : TableOrder.Natural(Convert.ToString(x, CultureInfo.CurrentCulture), Convert.ToString(y, CultureInfo.CurrentCulture));
                    return k == 0 ? a.CompareTo(b) : Down ? -k : k;
                });
            if (Foot) l.Add(n);
            Order = l.ToArray();
        }
    }

    static class TableOrder
    {
        public const int Tag = 5 << 20;
        static readonly Dictionary<string, TableState> all = new Dictionary<string, TableState>();
        static readonly Regex Amount = new Regex(@"^\s*[~\u2248<>\u2264\u2265]?\s*(?<neg>[-\u2212\u2013+(])?\s*(?:[\u20AC$\u00A3\u00A5]|[A-Z]{3}\s)?\s*(?<neg2>[-\u2212])?(?<num>\d[\d\u00a0\u202f .,']*)(?:(?<mul>k|K|M|B|bn)(?=\s*(?:[\u20AC$\u00A3\u00A5%]|$)))?\s*(?<unit>[%\u2030\u00B0\u20AC$\u00A3\u00A5\u2033\u2032""]|[\p{L}\u00B2\u00B3\u00B0%\u00B5/.]{1,12}(?:\s?/\s?\p{L}{1,8})?)?\)?\s*$", RegexOptions.CultureInvariant);
        static readonly Dictionary<string, double> Units = new Dictionary<string, double> { { "KB", 1e3 }, { "kB", 1e3 }, { "MB", 1e6 }, { "GB", 1e9 }, { "TB", 1e12 }, { "KiB", 1024 }, { "MiB", 1048576 }, { "GiB", 1073741824 }, { "ms", .001 }, { "min", 60 }, { "mins", 60 }, { "minute", 60 }, { "minutes", 60 }, { "h", 3600 }, { "hour", 3600 }, { "hours", 3600 }, { "d", 86400 }, { "day", 86400 }, { "days", 86400 }, { "week", 604800 }, { "weeks", 604800 }, { "month", 2629800 }, { "months", 2629800 }, { "year", 31557600 }, { "years", 31557600 }, { "mm", .001 }, { "cm", .01 }, { "km", 1e3 }, { "mg", .001 }, { "kg", 1e3 }, { "t", 1e6 }, { "ml", .001 }, { "dl", .1 } };
        static readonly string[] Dates = { "yyyy-MM-dd", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM", "d.M.yyyy", "d.M.yy", "d/M/yyyy", "M/d/yyyy", "d MMM yyyy", "d MMMM yyyy", "MMM yyyy", "MMMM yyyy", "MMM d, yyyy", "MMMM d, yyyy", "MMM d", "MMMM d", "d MMM", "d MMMM", "MMM", "MMMM", "HH:mm", "H:mm" };

        public static bool Number(string s, out double v)
        {
            v = 0;
            Match m = Amount.Match(s);
            if (!m.Success) return false;
            string n = Regex.Replace(m.Groups["num"].Value, "[\\u00a0\\u202f ']", "").TrimEnd('.', ',');
            if (m.Groups["neg"].Value == "+" && n.Length > 7) return false;
            int dot = n.LastIndexOf('.'), comma = n.LastIndexOf(',');
            if (dot >= 0 && comma >= 0) n = dot > comma ? n.Replace(",", "") : n.Replace(".", "").Replace(',', '.');
            else if (comma >= 0) n = Regex.IsMatch(n, @"^\d{1,3}(,\d{3})+$") ? n.Replace(",", "") : n.Replace(',', '.');
            else if (Regex.IsMatch(n, @"^\d{1,3}(\.\d{3}){2,}$")) n = n.Replace(".", "");
            if (!double.TryParse(n, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v)) return false;
            string k = m.Groups["mul"].Value;
            double by;
            if (Units.TryGetValue(m.Groups["unit"].Value, out by)) v *= by;
            v *= k.Length == 0 ? 1 : k == "k" || k == "K" ? 1e3 : k == "M" ? 1e6 : 1e9;
            if ("-\u2212\u2013(".IndexOf(m.Groups["neg"].Value + "\0", StringComparison.Ordinal) >= 0 || m.Groups["neg"].Length > 0 && m.Groups["neg"].Value != "+" || m.Groups["neg2"].Length > 0) v = -v;
            return true;
        }

        static bool Day(string s, out double v)
        {
            DateTime d;
            v = 0;
            foreach (CultureInfo c in new[] { CultureInfo.InvariantCulture, CultureInfo.CurrentCulture })
                if (DateTime.TryParseExact(s, Dates, c, DateTimeStyles.AllowWhiteSpaces, out d)) { v = d.Ticks / 1e7; return true; }
            return false;
        }

        public static int Natural(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int p = i, q = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string x = a.Substring(p, i - p).TrimStart('0'), y = b.Substring(q, j - q).TrimStart('0');
                    int k = x.Length != y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x, y);
                    if (k != 0) return k;
                    continue;
                }
                int e = i, f = j;
                while (e < a.Length && !char.IsDigit(a[e])) e++;
                while (f < b.Length && !char.IsDigit(b[f])) f++;
                int r = string.Compare(a.Substring(i, e - i), b.Substring(j, f - j), CultureInfo.CurrentCulture, CompareOptions.IgnoreCase);
                if (r != 0) return r;
                i = e;
                j = f;
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }

        static bool None(string s) { return s.Length == 0 || s == "-" || s == "\u2013" || s == "\u2014" || s == "?" || s.Equals("n/a", StringComparison.OrdinalIgnoreCase); }

        static TableState Read(MdBlock b, int cols)
        {
            TableState s = new TableState { Kinds = new char[cols] };
            List<string[]> text = new List<string[]>();
            for (int r = 1; r < b.Rows.Count; r++)
            {
                string[] t = new string[cols];
                for (int c = 0; c < cols; c++) t[c] = c < b.Rows[r].Count ? Markdown.PlainText(Markdown.Inline(b.Rows[r][c])).Trim() : "";
                text.Add(t);
                s.Keys.Add(new object[cols]);
            }
            if (text.Count > 1)
            {
                List<string> last = b.Rows[b.Rows.Count - 1];
                bool bold = true;
                foreach (string x in last) if (x.Trim().Length > 0 && !(x.Trim().StartsWith("**", StringComparison.Ordinal) && x.Trim().EndsWith("**", StringComparison.Ordinal))) bold = false;
                bool other = false;
                foreach (string x in b.Rows[b.Rows.Count - 2]) if (x.Trim().StartsWith("**", StringComparison.Ordinal)) other = true;
                s.Foot = SheetMaker.Sums(text[text.Count - 1][0]) || bold && !other;
            }
            int n = text.Count - (s.Foot ? 1 : 0);
            for (int c = 0; c < cols; c++)
            {
                int full = 0, nums = 0, days = 0;
                double v;
                for (int r = 0; r < n; r++) { string t = text[r][c]; if (None(t)) continue; full++; if (Number(t, out v)) nums++; else if (Day(t, out v)) days++; }
                s.Kinds[c] = full > 0 && nums >= full * 0.8 ? 'n' : full > 0 && days >= full * 0.8 ? 'd' : 't';
                for (int r = 0; r < text.Count; r++)
                {
                    string t = text[r][c];
                    if (None(t)) continue;
                    if (s.Kinds[c] == 't') s.Keys[r][c] = t;
                    else if (s.Kinds[c] == 'n' ? Number(t, out v) : Day(t, out v)) s.Keys[r][c] = v;
                }
            }
            s.Sorts = n >= 3;
            return s;
        }

        public static void Arrange(MdBlock b)
        {
            if (b.State != null || b.Rows == null || b.Rows.Count < 2) return;
            int cols = 0;
            foreach (List<string> r in b.Rows) cols = Math.Max(cols, r.Count);
            if (cols == 0 || cols > 60 || b.Rows.Count > 5000 || b.Rows[0].TrueForAll(delegate(string x) { return string.IsNullOrEmpty(x) || x.Trim().Length == 0; })) return;
            StringBuilder key = new StringBuilder();
            foreach (List<string> r in b.Rows) { foreach (string c in r) key.Append(c).Append('\u0001'); key.Append('\u0002'); }
            TableState s;
            if (!all.TryGetValue(key.ToString(), out s))
            {
                if (all.Count > 300) all.Clear();
                all[key.ToString()] = s = Read(b, cols);
            }
            b.State = s;
            if (b.Align == null) b.Align = new List<char>();
            while (b.Align.Count < cols) b.Align.Add('l');
            for (int c = 1; c < cols; c++) if (b.Align[c] == 'l' && s.Kinds[c] == 'n') b.Align[c] = 'r';
            b.From = new int[b.Rows.Count - 1];
            for (int i = 0; i < b.From.Length; i++) b.From[i] = s.Order != null ? s.Order[i] : i;
            if (s.Order == null) return;
            List<List<string>> rows = new List<List<string>> { b.Rows[0] };
            foreach (int i in b.From) rows.Add(b.Rows[i + 1]);
            b.Rows = rows;
        }
    }
}
