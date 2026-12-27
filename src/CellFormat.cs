using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class CellFormat
    {
        static readonly Dictionary<int, string> BuiltIn = new Dictionary<int, string>
        {
            { 0, "General" }, { 1, "0" }, { 2, "0.00" }, { 3, "#,##0" }, { 4, "#,##0.00" }, { 5, "$#,##0;-$#,##0" }, { 6, "$#,##0;[Red]-$#,##0" }, { 7, "$#,##0.00;-$#,##0.00" }, { 8, "$#,##0.00;[Red]-$#,##0.00" }, { 9, "0%" }, { 10, "0.00%" }, { 11, "0.00E+00" }, { 12, "# ?/?" }, { 13, "# ??/??" },
            { 14, "\u0001" }, { 15, "d-mmm-yy" }, { 16, "d-mmm" }, { 17, "mmm-yy" }, { 18, "h:mm AM/PM" }, { 19, "h:mm:ss AM/PM" }, { 20, "h:mm" }, { 21, "h:mm:ss" }, { 22, "\u0001 h:mm" }, { 37, "#,##0;(#,##0)" }, { 38, "#,##0;[Red](#,##0)" }, { 39, "#,##0.00;(#,##0.00)" }, { 40, "#,##0.00;[Red](#,##0.00)" },
            { 41, "_(* #,##0_);_(* (#,##0);_(* \"-\"_);_(@_)" }, { 42, "_($* #,##0_);_($* (#,##0);_($* \"-\"_);_(@_)" }, { 43, "_(* #,##0.00_);_(* (#,##0.00);_(* \"-\"??_);_(@_)" }, { 44, "_($* #,##0.00_);_($* (#,##0.00);_($* \"-\"??_);_(@_)" }, { 45, "mm:ss" }, { 46, "[h]:mm:ss" }, { 47, "mm:ss.0" }, { 48, "##0.0E+0" }, { 49, "@" }
        };

        public static string Code(int id) { string s; return BuiltIn.TryGetValue(id, out s) ? s : id >= 27 && id <= 36 || id >= 50 && id <= 58 ? "\u0001" : "General"; }

        sealed class Part { public string Text; public char Kind; }

        static readonly Dictionary<string, List<List<Part>>> known = new Dictionary<string, List<List<Part>>>(StringComparer.Ordinal);

        static List<List<Part>> Read(string code)
        {
            lock (known)
            {
                List<List<Part>> r;
                if (known.TryGetValue(code, out r)) return r;
                r = new List<List<Part>>();
                List<Part> now = new List<Part>();
                r.Add(now);
                Action<char, string> add = delegate(char k, string s) { if (k == 'L' && now.Count > 0 && now[now.Count - 1].Kind == 'L') now[now.Count - 1].Text += s; else now.Add(new Part { Kind = k, Text = s }); };
                for (int i = 0; i < code.Length; i++)
                {
                    char c = code[i];
                    if (c == ';') { now = new List<Part>(); r.Add(now); continue; }
                    if (c == '"') { int j = code.IndexOf('"', i + 1); if (j < 0) j = code.Length; add('L', code.Substring(i + 1, j - i - 1)); i = j; continue; }
                    if (c == '\\' && i + 1 < code.Length) { add('L', code.Substring(++i, 1)); continue; }
                    if (c == '_' && i + 1 < code.Length) { i++; add('L', " "); continue; }
                    if (c == '*' && i + 1 < code.Length) { i++; add('*', code.Substring(i, 1)); continue; }
                    if (c == '[')
                    {
                        int j = code.IndexOf(']', i);
                        if (j < 0) { add('L', "["); continue; }
                        string s = code.Substring(i + 1, j - i - 1);
                        i = j;
                        if (s.StartsWith("$", StringComparison.Ordinal)) { int dash = s.IndexOf('-', 1); string sym = dash < 0 ? s.Substring(1) : s.Substring(1, dash - 1); if (sym.Length > 0) add('L', sym); continue; }
                        if (Regex.IsMatch(s, "^[hms]+$", RegexOptions.IgnoreCase)) { add('E', s.ToLowerInvariant()); continue; }
                        if (Regex.IsMatch(s, "^(<=|>=|<>|<|>|=)")) { add('?', s); continue; }
                        if (Regex.IsMatch(s, "^(black|blue|cyan|green|magenta|red|white|yellow|color ?\\d+)$", RegexOptions.IgnoreCase)) add('C', s.ToLowerInvariant());
                        continue;
                    }
                    if (c == '\u0001') { add('X', ""); continue; }
                    if (c == 'G' && string.CompareOrdinal(code, i, "General", 0, 7) == 0) { add('G', ""); i += 6; continue; }
                    if ((c == 'A' || c == 'a') && (string.Compare(code, i, "AM/PM", 0, 5, StringComparison.OrdinalIgnoreCase) == 0)) { add('A', "AM/PM"); i += 4; continue; }
                    if ((c == 'A' || c == 'a') && (string.Compare(code, i, "A/P", 0, 3, StringComparison.OrdinalIgnoreCase) == 0)) { add('A', "A/P"); i += 2; continue; }
                    if ("dmyhs".IndexOf(char.ToLowerInvariant(c)) >= 0)
                    {
                        int j = i;
                        while (j + 1 < code.Length && char.ToLowerInvariant(code[j + 1]) == char.ToLowerInvariant(c)) j++;
                        add('D', code.Substring(i, j - i + 1).ToLowerInvariant());
                        i = j;
                        continue;
                    }
                    if (c == '0' || c == '#' || c == '?') { add('N', c.ToString()); continue; }
                    if (c == '.') { add('.', "."); continue; }
                    if (c == ',') { add(',', ","); continue; }
                    if (c == '%') { add('%', "%"); continue; }
                    if (c == '@') { add('@', "@"); continue; }
                    if ((c == 'E' || c == 'e') && i + 1 < code.Length && (code[i + 1] == '+' || code[i + 1] == '-')) { add('e', code.Substring(i, 2)); i++; continue; }
                    if (c == '/') { add('/', "/"); continue; }
                    add('L', c.ToString());
                }
                if (known.Count > 2000) known.Clear();
                known[code] = r;
                return r;
            }
        }

        public static bool IsDate(string code)
        {
            if (string.IsNullOrEmpty(code) || code == "General") return false;
            foreach (Part p in Read(code)[0]) if (p.Kind == 'D' || p.Kind == 'E' || p.Kind == 'X') return true;
            return false;
        }

        public static string General(double v, CultureInfo c)
        {
            if (v == 0) return "0";
            double a = Math.Abs(v);
            string s;
            if (a >= 1e11 || a < 1e-9) s = v.ToString("0.#####E+00", CultureInfo.InvariantCulture);
            else
            {
                int whole = a >= 1 ? (int)Math.Floor(Math.Log10(a)) + 1 : 1;
                s = Math.Round(v, Math.Max(0, Math.Min(9, 10 - whole))).ToString("0.##########", CultureInfo.InvariantCulture);
            }
            return c.NumberFormat.NumberDecimalSeparator == "." ? s : s.Replace(".", c.NumberFormat.NumberDecimalSeparator);
        }

        public static string Show(object v, string code, CultureInfo c, out string color)
        {
            color = null;
            if (v == null) return "";
            if (v is bool) return (bool)v ? "TRUE" : "FALSE";
            if (string.IsNullOrEmpty(code)) code = "General";
            List<List<Part>> all = Read(code);
            string text = v as string;
            if (text != null || !(v is double))
            {
                text = text ?? v.ToString();
                List<Part> t = all.Count > 3 ? all[3] : all.Find(delegate(List<Part> l) { return l.Exists(delegate(Part p) { return p.Kind == '@'; }); });
                if (t == null) return text;
                StringBuilder sb = new StringBuilder();
                foreach (Part p in t) { if (p.Kind == '@') sb.Append(text); else if (p.Kind == 'L') sb.Append(p.Text); else if (p.Kind == 'C') color = p.Text; }
                return sb.ToString();
            }
            double d = (double)v;
            if (double.IsNaN(d) || double.IsInfinity(d)) return "#NUM!";
            List<Part> use = all[0];
            bool strip = false;
            if (all.Exists(delegate(List<Part> l) { return l.Exists(delegate(Part p) { return p.Kind == '?'; }); }))
            {
                use = null;
                for (int i = 0; i < Math.Min(3, all.Count) && use == null; i++)
                {
                    Part q = all[i].Find(delegate(Part p) { return p.Kind == '?'; });
                    if (q == null) { use = all[i]; break; }
                    Match m = Regex.Match(q.Text, @"^(<=|>=|<>|<|>|=)(.*)$");
                    double by;
                    if (!double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out by)) continue;
                    string op = m.Groups[1].Value;
                    if (op == "<" ? d < by : op == ">" ? d > by : op == "<=" ? d <= by : op == ">=" ? d >= by : op == "=" ? d == by : d != by) use = all[i];
                }
                if (use == null) use = all[all.Count - 1];
            }
            else if (d < 0 && all.Count > 1) { use = all[1]; strip = true; }
            else if (d == 0 && all.Count > 2) use = all[2];
            foreach (Part p in use) if (p.Kind == 'C') color = p.Text;
            if (use.Exists(delegate(Part p) { return p.Kind == 'D' || p.Kind == 'E' || p.Kind == 'X'; })) return Date(d, use, c);
            return Number(strip ? -d : d, use, c);
        }

        static string Number(double d, List<Part> use, CultureInfo c)
        {
            if (use.Exists(delegate(Part p) { return p.Kind == 'G'; }))
            {
                StringBuilder g = new StringBuilder();
                foreach (Part p in use) if (p.Kind == 'G') g.Append(General(d, c)); else if (p.Kind == 'L') g.Append(p.Text); else if (p.Kind == '%') g.Append('%');
                return g.ToString();
            }
            if (!use.Exists(delegate(Part p) { return p.Kind == 'N'; }))
            {
                StringBuilder l = new StringBuilder();
                foreach (Part p in use) if (p.Kind == 'L' || p.Kind == '%') l.Append(p.Text); else if (p.Kind == '@') l.Append(General(d, c));
                return l.ToString();
            }
            int slash = use.FindIndex(delegate(Part p) { return p.Kind == '/'; });
            if (slash > 0) return Fraction(d, use, slash);
            int percent = use.FindAll(delegate(Part p) { return p.Kind == '%'; }).Count, dot = use.FindIndex(delegate(Part p) { return p.Kind == '.'; }), exp = use.FindIndex(delegate(Part p) { return p.Kind == 'e'; });
            for (int i = 0; i < percent; i++) d *= 100;
            int end = exp >= 0 ? exp : use.Count, last = -1;
            for (int i = 0; i < end; i++) if (use[i].Kind == 'N') last = i;
            bool group = false;
            int scale = 0;
            for (int i = 0; i < end; i++)
                if (use[i].Kind == ',')
                {
                    bool before = false, after = false;
                    for (int k = 0; k < i; k++) if (use[k].Kind == 'N') before = true;
                    for (int k = i + 1; k < (dot >= 0 ? dot : end); k++) if (use[k].Kind == 'N') after = true;
                    if (before && after && (dot < 0 || i < dot)) group = true;
                    else if (before && !after && i > last - 0 || before && dot >= 0 && i == dot - 1) scale++;
                }
            for (int i = 0; i < scale; i++) d /= 1000;
            int whole = 0, wholeZero = 0, places = 0, placesZero = 0;
            for (int i = 0; i < end; i++) if (use[i].Kind == 'N') { if (dot < 0 || i < dot) { whole++; if (use[i].Text == "0") wholeZero++; else if (wholeZero > 0) wholeZero++; } else { places++; if (use[i].Text != "#") placesZero = places; } }
            int power = 0;
            if (exp >= 0 && d != 0)
            {
                power = (int)Math.Floor(Math.Log10(Math.Abs(d)));
                if (whole > 1) power = (int)Math.Floor(power / (double)whole) * whole;
                d /= Math.Pow(10, power);
                if (Math.Abs(Math.Round(d, Math.Min(15, places))) >= Math.Pow(10, Math.Max(1, whole))) { d /= Math.Pow(10, Math.Max(1, whole)); power += Math.Max(1, whole); }
            }
            bool minus = d < 0;
            string s = Fixed(Math.Abs(d), places);
            string left = s, right = "";
            int at = s.IndexOf('.');
            if (at >= 0) { left = s.Substring(0, at); right = s.Substring(at + 1); }
            while (right.Length > placesZero && right.EndsWith("0", StringComparison.Ordinal)) right = right.Substring(0, right.Length - 1);
            if (left == "0" && wholeZero == 0) left = "";
            left = left.PadLeft(wholeZero, '0');
            if (minus && left.Trim('0').Length == 0 && right.Trim('0').Length == 0 && exp < 0) minus = false;
            StringBuilder sb = new StringBuilder();
            int slots = whole, put = 0;
            bool started = false;
            for (int i = 0; i < use.Count; i++)
            {
                Part p = use[i];
                if (p.Kind == 'N' && i < end)
                {
                    if (dot >= 0 && i > dot) { int k = 0; for (int q = dot + 1; q < i; q++) if (use[q].Kind == 'N') k++; if (k < right.Length) sb.Append(right[k]); else if (p.Text == "?") sb.Append(' '); continue; }
                    if (!started) { if (minus) sb.Append('-'); started = true; }
                    int take = put == 0 ? Math.Max(0, left.Length - slots) + 1 : 1, from = put == 0 ? 0 : left.Length - (slots - put);
                    if (put == 0 && left.Length < slots) { from = left.Length - slots; take = 1; }
                    for (int q = from; q < from + take; q++)
                    {
                        if (q < 0) { if (p.Text == "?") sb.Append(' '); continue; }
                        if (q >= left.Length) continue;
                        sb.Append(left[q]);
                        int rest = left.Length - q - 1;
                        if (group && rest > 0 && rest % 3 == 0) sb.Append(c.NumberFormat.NumberGroupSeparator);
                    }
                    put++;
                }
                else if (p.Kind == 'N') { }
                else if (p.Kind == '.' && i == dot) { if (!started) { if (minus) sb.Append('-'); started = true; } if (right.Length > 0 || placesZero > 0) sb.Append(c.NumberFormat.NumberDecimalSeparator); }
                else if (p.Kind == 'e') { int digits = 0; for (int q = i + 1; q < use.Count && use[q].Kind == 'N'; q++) digits++; sb.Append('E').Append(power < 0 ? "-" : p.Text[1] == '+' ? "+" : "").Append(Math.Abs(power).ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0')); }
                else if (p.Kind == '%') sb.Append('%');
                else if (p.Kind == 'L') { if (minus && !started && p.Text.Trim().Length > 0) { sb.Append('-'); started = true; } sb.Append(p.Text); }
                else if (p.Kind == '*') sb.Append('\u0002');
            }
            return sb.ToString();
        }

        static string Fixed(double a, int places)
        {
            if (a < 7e27)
            {
                decimal m = (decimal)a;
                return Math.Round(m, Math.Min(28, places), MidpointRounding.AwayFromZero).ToString("0." + new string('0', places), CultureInfo.InvariantCulture).TrimEnd('.');
            }
            return a.ToString("0", CultureInfo.InvariantCulture);
        }

        static string Fraction(double d, List<Part> use, int slash)
        {
            int digits = 0, fixedBy = 0;
            string after = "";
            for (int i = slash + 1; i < use.Count; i++) { if (use[i].Kind == 'N') digits++; else if (use[i].Kind == 'L') after += use[i].Text; }
            int.TryParse(after.Trim(), out fixedBy);
            bool minus = d < 0;
            d = Math.Abs(d);
            double whole = Math.Floor(d), part = d - whole;
            int best = 1, top = 0;
            if (fixedBy > 0) { best = fixedBy; top = (int)Math.Round(part * fixedBy); }
            else
            {
                double miss = double.MaxValue;
                for (int q = 1; q <= Math.Min(999, (int)Math.Pow(10, Math.Max(1, digits)) - 1); q++) { double t = Math.Round(part * q), e = Math.Abs(part - t / q); if (e < miss - 1e-12) { miss = e; best = q; top = (int)t; } }
            }
            if (top == best) { whole++; top = 0; }
            return (minus ? "-" : "") + (top == 0 ? whole.ToString("0", CultureInfo.InvariantCulture) : (whole > 0 ? whole.ToString("0", CultureInfo.InvariantCulture) + " " : "") + top + "/" + best);
        }

        public static DateTime Day(double serial)
        {
            if (serial < 60) serial += 1;
            return new DateTime(1899, 12, 30).AddDays(Math.Floor(serial)).AddSeconds(Math.Round((serial - Math.Floor(serial)) * 86400, 3));
        }

        static string Date(double d, List<Part> use, CultureInfo c)
        {
            if (d < 0 || d > 2958465.99999) return "########";
            DateTime t = Day(d);
            bool half = use.Exists(delegate(Part p) { return p.Kind == 'A'; });
            StringBuilder sb = new StringBuilder();
            int places = 0;
            int dot = use.FindIndex(delegate(Part p) { return p.Kind == '.'; });
            if (dot > 0) for (int i = dot + 1; i < use.Count && use[i].Kind == 'N'; i++) places++;
            if (places == 0) t = t.AddMilliseconds(t.Millisecond >= 500 ? 1000 - t.Millisecond : -t.Millisecond);
            for (int i = 0; i < use.Count; i++)
            {
                Part p = use[i];
                if (p.Kind == 'X') { sb.Append(t.ToString(c.Equals(CultureInfo.InvariantCulture) ? "yyyy-MM-dd" : c.DateTimeFormat.ShortDatePattern, c)); continue; }
                if (p.Kind == 'E') { double all = p.Text[0] == 'h' ? d * 24 : p.Text[0] == 'm' ? d * 1440 : d * 86400; sb.Append(Math.Floor(all + 1e-6).ToString("0", CultureInfo.InvariantCulture).PadLeft(p.Text.Length, '0')); continue; }
                if (p.Kind == 'A') { sb.Append(p.Text == "A/P" ? t.Hour < 12 ? "A" : "P" : t.Hour < 12 ? "AM" : "PM"); continue; }
                if (p.Kind == 'L') { sb.Append(p.Text); continue; }
                if (p.Kind == '/') { sb.Append('/'); continue; }
                if (p.Kind == ',') { sb.Append(','); continue; }
                if (p.Kind == '.') { if (i == dot && places > 0) sb.Append(c.NumberFormat.NumberDecimalSeparator).Append(t.Millisecond.ToString("000", CultureInfo.InvariantCulture).Substring(0, Math.Min(3, places))); else sb.Append('.'); continue; }
                if (p.Kind != 'D') continue;
                char k = p.Text[0];
                int n = p.Text.Length;
                if (k == 'm')
                {
                    bool minute = false;
                    for (int q = i - 1; q >= 0; q--) if (use[q].Kind == 'D' || use[q].Kind == 'E') { minute = use[q].Text[0] == 'h'; break; }
                    for (int q = i + 1; q < use.Count && !minute; q++) if (use[q].Kind == 'D' || use[q].Kind == 'E') { minute = use[q].Text[0] == 's'; break; }
                    if (minute && n <= 2) { sb.Append(t.Minute.ToString(n == 2 ? "00" : "0", CultureInfo.InvariantCulture)); continue; }
                    sb.Append(n == 1 ? t.Month.ToString(CultureInfo.InvariantCulture) : n == 2 ? t.Month.ToString("00", CultureInfo.InvariantCulture) : n == 3 ? c.DateTimeFormat.GetAbbreviatedMonthName(t.Month).TrimEnd('.') : n == 5 ? c.DateTimeFormat.GetMonthName(t.Month).Substring(0, 1).ToUpper(c) : c.DateTimeFormat.GetMonthName(t.Month));
                }
                else if (k == 'd') sb.Append(n == 1 ? t.Day.ToString(CultureInfo.InvariantCulture) : n == 2 ? t.Day.ToString("00", CultureInfo.InvariantCulture) : n == 3 ? c.DateTimeFormat.GetAbbreviatedDayName(t.DayOfWeek).TrimEnd('.') : c.DateTimeFormat.GetDayName(t.DayOfWeek));
                else if (k == 'y') sb.Append(n <= 2 ? (t.Year % 100).ToString("00", CultureInfo.InvariantCulture) : t.Year.ToString("0000", CultureInfo.InvariantCulture));
                else if (k == 'h') { int h = half ? (t.Hour + 11) % 12 + 1 : t.Hour; sb.Append(h.ToString(n >= 2 ? "00" : "0", CultureInfo.InvariantCulture)); }
                else if (k == 's') sb.Append(t.Second.ToString(n >= 2 ? "00" : "0", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }
}
