using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    sealed class Strip
    {
        const int MostWords = 4000000;
        const long MostText = 200000000;

        public readonly string Name;
        public double[] Num;
        public int[] Code;
        public readonly List<string> Words = new List<string>();
        public int[] Times;
        public double[] Sorted = new double[0];
        public double Sum;
        public int Said, Other, Kinds, Ints, Days;

        readonly Dictionary<string, int> find = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly int rows;
        long text;

        public Strip(string name, int rows) { Name = name; this.rows = rows; }

        public bool Many { get { return Other > 0; } }

        public void Number(int at, double d)
        {
            if (Num == null) { Num = new double[rows]; for (int i = 0; i < rows; i++) Num[i] = double.NaN; }
            Num[at] = d;
        }

        public void Word(int at, string s)
        {
            if (Code == null) Code = new int[rows];
            int k;
            if (!find.TryGetValue(s, out k))
            {
                if (Words.Count >= MostWords || text > MostText) k = -1;
                else { Words.Add(s); text += s.Length; find[s] = k = Words.Count; }
            }
            Code[at] = k;
        }

        public bool IsNumber(int i) { return Num != null && !double.IsNaN(Num[i]); }

        public string WordAt(int i) { int k = Code == null ? 0 : Code[i]; return k > 0 ? Words[k - 1] : k < 0 ? "" : null; }

        public static string Show(double d) { return d == Math.Floor(d) && Math.Abs(d) < 9e15 ? ((long)d).ToString(CultureInfo.InvariantCulture) : Table.Show(d); }

        public string At(int i) { return IsNumber(i) ? Show(Num[i]) : WordAt(i); }

        public void Count(int n)
        {
            if (Num != null)
            {
                int k = 0;
                for (int i = 0; i < n; i++) if (!double.IsNaN(Num[i])) k++;
                Sorted = new double[k];
                k = 0;
                for (int i = 0; i < n; i++) { double d = Num[i]; if (double.IsNaN(d)) continue; Sorted[k++] = d; Sum += d; if (d == Math.Floor(d)) Ints++; }
                Array.Sort(Sorted);
                for (int i = 0; i < k; i++) if (i == 0 || Sorted[i] != Sorted[i - 1]) Kinds++;
            }
            Times = new int[Words.Count + 1];
            if (Code == null) return;
            for (int i = 0; i < n; i++) { int k = Code[i]; if (k > 0) Times[k]++; else if (k < 0) Other++; }
            for (int k = 1; k < Times.Length; k++) if (Times[k] > 0) { Kinds++; Said += Times[k]; if (TableLook.IsDay(Words[k - 1])) Days += Times[k]; }
            Said += Other;
        }

        public double Part(double p)
        {
            double pos = (Sorted.Length - 1) * p / 100.0;
            int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
            return Sorted[lo] + (Sorted[hi] - Sorted[lo]) * (pos - lo);
        }

        public int First(double d) { for (int i = 0; i < Num.Length; i++) if (Num[i] == d) return i; return 0; }
    }

    sealed class Grid
    {
        public Strip[] Strips;
        public int Rows, Columns, Twice;
        public long All;
        public bool Compared;
        public List<string> Notes = new List<string>();
        public int Offset = -1;

        static long Hash(string s)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in s) h = (h ^ c) * 1099511628211UL;
            return (long)h;
        }

        public static Grid Of(Db db, string name)
        {
            Grid g = new Grid();
            Table one = db.Query("select * from " + Db.Name(name) + " limit 1");
            int w = g.Columns = one.Columns.Length, kept = Math.Min(w, 60);
            g.All = Convert.ToInt64(db.Scalar("select count(*) from " + Db.Name(name)) ?? 0L);
            int n = g.Rows = (int)Math.Min(g.All, Math.Min(20000000, 150000000 / Math.Max(1, kept)));
            db.Told(name, g);
            g.Strips = new Strip[kept];
            for (int i = 0; i < kept; i++) g.Strips[i] = new Strip(one.Columns[i], n);
            HashSet<long> rows = n <= 6000000 ? new HashSet<long>() : null;
            g.Compared = rows != null;
            int at = 0;
            db.Walk("select * from " + Db.Name(name) + " limit " + n, delegate(IntPtr st)
            {
                ulong h = 14695981039346656037UL;
                for (int i = 0; i < w; i++)
                {
                    long v;
                    int kind = Sqlite.sqlite3_column_type(st, i);
                    if (kind == Sqlite.Null) v = 7;
                    else
                    {
                        double d = double.NaN;
                        string s = null;
                        if (kind == Sqlite.Integer)
                        {
                            long l = Sqlite.sqlite3_column_int64(st, i);
                            if (l > 9000000000000000 || l < -9000000000000000) s = l.ToString(CultureInfo.InvariantCulture);
                            else d = l;
                        }
                        else if (kind == Sqlite.Float) d = Sqlite.sqlite3_column_double(st, i);
                        else if (kind == Sqlite.Blob) s = "(" + Sqlite.sqlite3_column_bytes16(st, i) + " bytes)";
                        else s = Marshal.PtrToStringUni(Sqlite.sqlite3_column_text16(st, i), Sqlite.sqlite3_column_bytes16(st, i) / 2);
                        if (s != null) { v = Hash(s); if (i < kept) g.Strips[i].Word(at, s); }
                        else { v = BitConverter.DoubleToInt64Bits(d) ^ 0x55; if (i < kept) g.Strips[i].Number(at, d); }
                    }
                    h = (h ^ (ulong)v) * 11400714819323198485UL;
                    h ^= h >> 32;
                }
                if (rows != null && !rows.Add((long)h)) g.Twice++;
                at++;
            });
            return g;
        }

        public string Row(int i, Strip but)
        {
            List<string> l = new List<string>();
            foreach (Strip s in Strips) { if (l.Count >= 3) break; string x; if (s != but && (x = s.At(i)) != null) l.Add(TableLook.Cut(x, 24)); }
            return (Offset < 0 ? "data row " + TableLook.C(i + 1) : "row " + TableLook.C(i + 1 + Offset)) + (l.Count > 0 ? ": " + string.Join(", ", l.ToArray()) : "");
        }
    }

    static class TableLook
    {
        static readonly Regex Sum = new Regex(@"^(grand )?(total|totals|sum|summe|gesamt|yhteens\u00e4|summa|totalt|totale|total general|razem|kokku)\b:?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string N(double v) { double a = Math.Abs(v); return v.ToString(a >= 1000 ? "#,0.##" : a >= 1 || a == 0 ? "0.##" : "0.####", CultureInfo.InvariantCulture); }
        internal static string C(int n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }
        internal static string Cut(string s, int most) { s = Regex.Replace(s ?? "", @"\s+", " ").Trim(); return s.Length > most ? s.Substring(0, most - 1) + "\u2026" : s; }

        static string Key(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (s ?? "").Normalize(NormalizationForm.FormD)) if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        static int Far(string a, string b)
        {
            if (Math.Abs(a.Length - b.Length) > 1) return 9;
            int[,] d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                {
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                }
            return d[a.Length, b.Length];
        }

        internal static bool IsDay(string s)
        {
            if (s.Length != 7 && s.Length != 10 && s.Length != 16 && s.Length != 19) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (i == 4 || i == 7 ? c != '-' : i == 10 ? c != ' ' : i == 13 || i == 16 ? c != ':' : c < '0' || c > '9') return false;
            }
            int m = (s[5] - '0') * 10 + s[6] - '0';
            return m >= 1 && m <= 12;
        }

        static int Two(string s, int at) { return (s[at] - '0') * 10 + s[at + 1] - '0'; }

        static bool Date(string s, out DateTime d)
        {
            d = DateTime.MinValue;
            int y = Two(s, 0) * 100 + Two(s, 2), m = Two(s, 5), day = s.Length > 7 ? Two(s, 8) : 1, h = s.Length > 10 ? Two(s, 11) : 0, mi = s.Length > 10 ? Two(s, 14) : 0, sec = s.Length > 16 ? Two(s, 17) : 0;
            if (y < 1 || day < 1 || day > DateTime.DaysInMonth(y, m) || h > 23 || mi > 59 || sec > 59) return false;
            d = new DateTime(y, m, day, h, mi, sec);
            return true;
        }

        static bool Before(KeyValuePair<string, int> p, KeyValuePair<string, int> q) { return p.Value != q.Value ? p.Value > q.Value : string.CompareOrdinal(p.Key, q.Key) < 0; }

        static List<KeyValuePair<string, int>> Top(Strip s, int most)
        {
            List<KeyValuePair<string, int>> l = new List<KeyValuePair<string, int>>();
            bool all = s.Kinds <= 5000;
            Action<string, int> put = delegate(string word, int times)
            {
                KeyValuePair<string, int> kv = new KeyValuePair<string, int>(word, times);
                if (all) { l.Add(kv); return; }
                if (l.Count == most && !Before(kv, l[most - 1])) return;
                int at = l.Count;
                while (at > 0 && Before(kv, l[at - 1])) at--;
                l.Insert(at, kv);
                if (l.Count > most) l.RemoveAt(most);
            };
            for (int k = 1; k < s.Times.Length; k++) if (s.Times[k] > 0) put(s.Words[k - 1], s.Times[k]);
            for (int i = 0; i < s.Sorted.Length; )
            {
                int from = i;
                while (i < s.Sorted.Length && s.Sorted[i] == s.Sorted[from]) i++;
                put(Strip.Show(s.Sorted[from]), i - from);
            }
            if (all) l.Sort(delegate(KeyValuePair<string, int> p, KeyValuePair<string, int> q) { int k = q.Value.CompareTo(p.Value); return k != 0 ? k : string.CompareOrdinal(p.Key, q.Key); });
            return l;
        }

        static readonly Regex Yearly = new Regex(@"(?<!\p{L})(?:year|yr|vuosi|jahr|ann\u00e9e|a\u00f1o|anno|ano|jaar|\u00e5r|rok|aasta)(?!\p{L})|(?:Year|jahr|vuosi)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        static bool SumOfOthers(Grid g, int n, string lead)
        {
            if (n <= 3) return false;
            if (Sum.IsMatch(lead)) return true;
            if (Array.TrueForAll(g.Strips, delegate(Strip s) { return s.At(n - 1) != null; })) return false;
            foreach (Strip s in g.Strips)
            {
                if (!s.IsNumber(n - 1)) continue;
                double rest = 0;
                bool plain = true;
                for (int i = 0; i < n - 1 && plain; i++) if (s.IsNumber(i)) rest += s.Num[i]; else if (s.Code != null && s.Code[i] != 0) plain = false;
                if (plain && Math.Abs(rest) > 0 && Math.Abs(rest - s.Num[n - 1]) < Math.Abs(rest) * 1e-9) return true;
            }
            return false;
        }

        public static string Describe(Db db, string name, DateTime now)
        {
            Grid g = Grid.Of(db, name);
            StringBuilder sb = new StringBuilder();
            List<string> odd = new List<string>(g.Notes);
            int n = g.Rows, w = g.Columns;
            sb.Append(name).Append(" (").Append(g.All.ToString("#,0", CultureInfo.InvariantCulture)).Append(g.All == 1 ? " row, " : " rows, ").Append(w).Append(w == 1 ? " column)\n" : " columns)\n");
            if (n == 0) return sb.ToString();
            if (n < g.All) sb.Append("Only the first ").Append(C(n)).Append(" rows are looked at here. With sql you get all of them.\n");
            if (g.Twice > 0) odd.Add(C(g.Twice) + (g.Twice == 1 ? " row is" : " rows are") + " an exact copy of another row.");
            string lead = "";
            foreach (Strip s in g.Strips) { string x = s.WordAt(n - 1); if (x != null) { lead = x.Trim(); break; } }
            bool total = n == g.All && SumOfOthers(g, n, lead);
            if (total) n--;
            foreach (Strip s in g.Strips)
            {
                s.Count(n);
                int nums = s.Sorted.Length, words = s.Said, empty = n - nums - words;
                sb.Append("- ").Append(s.Name).Append(": ");
                string gone = empty > 0 ? ", empty in " + C(empty) + (empty == 1 ? " row" : " rows") + ((long)empty * 10 >= n ? " (" + (empty * 100.0 / n).ToString("0", CultureInfo.InvariantCulture) + " %)" : "") : "";
                if (nums + words == 0) { sb.Append("empty\n"); continue; }
                string id = "";
                if (s.Many) id = ", more than " + C(s.Kinds) + " different";
                else if (s.Kinds == n - empty && n > 3) id = ", every one different";
                else if (n > 20 && s.Kinds > (n - empty) * 0.93)
                {
                    id = ", nearly all different";
                    if (words > 0 && s.Days == 0 || words == 0 && s.Ints == nums)
                    {
                        List<string> again = new List<string>();
                        for (int k = 1; k < s.Times.Length && again.Count < 5; k++) if (s.Times[k] > 1) again.Add(Cut(s.Words[k - 1], 30) + " (" + s.Times[k] + " times)");
                        for (int i = 0; i < nums && again.Count < 5; ) { int a = i; while (i < nums && s.Sorted[i] == s.Sorted[a]) i++; if (i - a > 1) again.Add(Strip.Show(s.Sorted[a]) + " (" + (i - a) + " times)"); }
                        if (again.Count > 0) odd.Add(s.Name + " is nearly always different, except for " + string.Join(", ", again.ToArray()) + ". Doubled?");
                    }
                }
                bool each = id.StartsWith(", every", StringComparison.Ordinal);
                if (words > 0 && s.Days == words && nums == 0) { Days(s, sb, odd, now); sb.Append(each ? "" : id).Append(gone).Append('\n'); continue; }
                if (nums > 0 && words == 0)
                {
                    double lo = s.Sorted[0], hi = s.Sorted[nums - 1];
                    if (s.Ints == nums && lo >= 1000 && hi <= 2200 && Yearly.IsMatch(s.Name))
                    {
                        List<string> lack = new List<string>();
                        for (int y = (int)lo; y <= hi && lack.Count < 13; y++) if (Array.BinarySearch(s.Sorted, (double)y) < 0) lack.Add(y.ToString(CultureInfo.InvariantCulture));
                        sb.Append("year, ").Append(lo == hi ? "always " : lo.ToString("0", CultureInfo.InvariantCulture) + " to ").Append(hi.ToString("0", CultureInfo.InvariantCulture));
                        if (lack.Count > 0 && lack.Count < 13) sb.Append(", without ").Append(string.Join(", ", lack.ToArray()));
                        sb.Append(id).Append(gone).Append('\n');
                        continue;
                    }
                    sb.Append(s.Ints == nums ? "whole number" : "number");
                    if (s.Kinds == 1) sb.Append(", always ").Append(N(lo));
                    else if (s.Kinds == 2 && lo == 0 && hi == 1) sb.Append(", 1 in ").Append(C((int)s.Sum)).Append(" rows, 0 in ").Append(C(nums - (int)s.Sum));
                    else sb.Append(", ").Append(N(lo)).Append(" to ").Append(N(hi)).Append(id.Length > 0 && s.Ints == nums ? "" : ", middle " + N(s.Part(50)) + ", average " + N(s.Sum / nums) + ", sum " + N(s.Sum));
                    sb.Append(id).Append(gone).Append('\n');
                    int below = 0;
                    while (below < nums && s.Sorted[below] < 0) below++;
                    if (below > 0 && below * 20L <= nums) odd.Add(s.Name + " is negative in " + C(below) + (below == 1 ? " row" : " rows") + " only, positive in all others.");
                    if (id.Length == 0) Alone(g, s, odd);
                    continue;
                }
                int show = id.Length > 0 ? 3 : s.Kinds <= 12 ? 12 : 8;
                List<KeyValuePair<string, int>> top = Top(s, show);
                sb.Append("text, ").Append(each ? "every one different, like " : s.Many ? "more than " + C(s.Kinds) + " different, like " : C(s.Kinds) + " different: ");
                List<string> l = new List<string>();
                foreach (KeyValuePair<string, int> kv in top) { if (l.Count >= show) break; l.Add(Cut(kv.Key, 32) + (id.Length > 0 ? "" : " (" + C(kv.Value) + ")")); }
                sb.Append(string.Join(", ", l.ToArray())).Append(s.Kinds > l.Count ? ", ..." : "").Append(gone).Append('\n');
                if (nums > 0 && nums > words * 3L)
                {
                    List<string> bad = new List<string>();
                    for (int k = 1; k < s.Times.Length && bad.Count < 5; k++) { string x = Cut(s.Words[k - 1], 24); if (s.Times[k] > 0 && !bad.Contains(x)) bad.Add(x); }
                    odd.Add(s.Name + " holds numbers in most rows and text in " + C(words) + ": " + string.Join(", ", bad.ToArray()) + ".");
                }
                else if (id.Length == 0) Spelled(s.Name, top, odd);
            }
            if (w > 60) sb.Append("- and ").Append(w - 60).Append(" more columns\n");
            if (total) odd.Insert(0, "The last row" + (lead.Length > 0 ? " (" + Cut(lead, 30) + ")" : "") + " is the sum of the others. It is left out here: leave it out too before you add anything up.");
            Within(g, odd, n);
            if (odd.Count > 0)
            {
                sb.Append("Worth a look:\n");
                for (int i = 0; i < Math.Min(14, odd.Count); i++) sb.Append("- ").Append(odd[i]).Append('\n');
            }
            return sb.ToString();
        }

        static void Days(Strip s, StringBuilder sb, List<string> odd, DateTime now)
        {
            List<DateTime> l = new List<DateTime>();
            bool monthly = true, timed = false;
            for (int k = 1; k < s.Times.Length; k++)
            {
                if (s.Times[k] == 0) continue;
                DateTime d;
                if (s.Words[k - 1].Length != 7) monthly = false;
                if (Date(s.Words[k - 1], out d)) { l.Add(d); if (d.TimeOfDay.Ticks != 0) timed = true; }
            }
            l.Sort();
            if (l.Count == 0) { sb.Append("date"); return; }
            sb.Append(monthly ? "month, " : timed ? "date and time, " : "date, ").Append(l[0].ToString(monthly ? "yyyy-MM" : "yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(" to ").Append(l[l.Count - 1].ToString(monthly ? "yyyy-MM" : "yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(", ").Append(C(s.Kinds)).Append(" different");
            int late = l.FindAll(delegate(DateTime d) { return d > now.AddDays(1); }).Count;
            if (late > 0 && late * 5L < l.Count) odd.Add(s.Name + " goes into the future in " + C(late) + (late == 1 ? " case (" : " cases (up to ") + l[l.Count - 1].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ").");
            if (l.Count > 5 && (l[1] - l[0]).TotalDays > 730 && (l[1] - l[0]).TotalDays > (l[l.Count - 1] - l[1]).TotalDays) odd.Add(s.Name + " has a date far before all others: " + l[0].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".");
            HashSet<int> months = new HashSet<int>();
            foreach (DateTime d in l) months.Add(d.Year * 12 + d.Month);
            int a = l[0].Year * 12 + l[0].Month, b = l[l.Count - 1].Year * 12 + l[l.Count - 1].Month;
            List<string> hole = new List<string>();
            for (int m = a; m <= b; m++) if (!months.Contains(m)) hole.Add((m - 1) / 12 + "-" + ((m - 1) % 12 + 1).ToString("00", CultureInfo.InvariantCulture));
            if (hole.Count > 0 && hole.Count * 4 <= b - a) odd.Add("No row at all for " + string.Join(", ", hole.GetRange(0, Math.Min(6, hole.Count)).ToArray()) + (hole.Count > 6 ? " and " + (hole.Count - 6) + " more months" : "") + " (" + s.Name + ").");
            DateTime end = l[l.Count - 1];
            if (b > a && end.Year == now.Year && end.Month == now.Month && end.Day < DateTime.DaysInMonth(end.Year, end.Month) - 1) odd.Add(end.ToString("yyyy-MM", CultureInfo.InvariantCulture) + " isn't over yet, so don't compare it with whole months.");
            else if (b > a + 1 && !monthly && end.Day < 20 && l.Count > 40) odd.Add("The data ends on " + end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ", so the last month isn't complete.");
        }

        static void Spelled(string column, List<KeyValuePair<string, int>> top, List<string> odd)
        {
            if (top.Count > 400) return;
            Dictionary<string, List<string>> same = new Dictionary<string, List<string>>();
            foreach (KeyValuePair<string, int> kv in top) { string k = Key(kv.Key); if (k.Length == 0) continue; List<string> l; if (!same.TryGetValue(k, out l)) same[k] = l = new List<string>(); l.Add("\"" + Cut(kv.Key, 28) + "\" (" + C(kv.Value) + ")"); }
            List<string> found = new List<string>();
            foreach (List<string> l in same.Values) if (l.Count > 1) found.Add(string.Join(" and ", l.ToArray()));
            if (found.Count < 6)
                for (int i = 0; i < top.Count && found.Count < 6; i++)
                    for (int j = i + 1; j < top.Count && found.Count < 6; j++)
                    {
                        string a = Key(top[i].Key), b = Key(top[j].Key);
                        if (a == b || a.Length < 5 || b.Length < 5 || top[j].Value * 8 > top[i].Value || Regex.IsMatch(a + b, @"\d")) continue;
                        if (Far(a, b) == 1) found.Add("\"" + Cut(top[i].Key, 28) + "\" (" + C(top[i].Value) + ") and \"" + Cut(top[j].Key, 28) + "\" (" + C(top[j].Value) + ")");
                    }
            if (found.Count > 0) odd.Add(column + " is probably written in different ways: " + string.Join("; ", found.GetRange(0, Math.Min(6, found.Count)).ToArray()) + ". Join them before you group.");
        }

        static void Alone(Grid g, Strip s, List<string> odd)
        {
            int m = s.Sorted.Length;
            if (m < 12) return;
            double q3 = s.Part(75), w = q3 - s.Part(25);
            if (w <= 0) return;
            for (int k = 1; k <= Math.Min(3, m / 20 + 1); k++)
            {
                double last = s.Sorted[m - k], next = s.Sorted[m - 1 - k], top = s.Sorted[m - 1];
                if (last <= q3 + 3 * w || last <= 3 * next || next <= 0) continue;
                odd.Add(s.Name + ": " + (k == 1 ? "one value stands" : k + " values stand") + " far above all others: " + N(top) + " (" + g.Row(s.First(top), s) + "), the next one is " + N(next) + ". Check that it is right.");
                return;
            }
        }

        static void Within(Grid g, List<string> odd, int n)
        {
            if (n < 12) return;
            int told = 0;
            long work = 0;
            HashSet<string> had = new HashSet<string>();
            foreach (Strip s in g.Strips)
            {
                if (s.Num == null || s.Kinds < 5) continue;
                foreach (Strip by in g.Strips)
                {
                    if (told >= 5 || by == s || by.Code == null || by.Many || by.Kinds < 2 || by.Kinds > n / 4 || by.Code[0] <= 0 || IsDay(by.Words[by.Code[0] - 1])) continue;
                    if ((work += n) > 400000000) return;
                    int[] start = new int[by.Words.Count + 2];
                    for (int i = 0; i < n; i++) if (by.Code[i] > 0 && s.Num[i] > 0) start[by.Code[i] + 1]++;
                    for (int k = 1; k < start.Length; k++) start[k] += start[k - 1];
                    int[] at = (int[])start.Clone(), rows = new int[start[start.Length - 1]];
                    for (int i = 0; i < n; i++) if (by.Code[i] > 0 && s.Num[i] > 0) rows[at[by.Code[i]]++] = i;
                    for (int k = 1; k <= by.Words.Count; k++)
                    {
                        int from = start[k], many = start[k + 1] - from;
                        if (many < 5) continue;
                        double[] v = new double[Math.Min(many, 5000)];
                        for (int i = 0; i < v.Length; i++) v[i] = s.Num[rows[from + (int)((long)i * many / v.Length)]];
                        double mid = Stats.Median(v), lo = Stats.Percentile(v, 15), hi = Stats.Percentile(v, 85);
                        if (mid <= 0 || hi > mid * 1.6 || lo < mid / 1.6) continue;
                        List<int> far = new List<int>();
                        for (int i = from; i < from + many; i++) if (s.Num[rows[i]] > mid * 4.5 || s.Num[rows[i]] < mid / 4.5) far.Add(rows[i]);
                        if (far.Count == 0 || far.Count > Math.Max(1, many / 10)) continue;
                        foreach (int i in far)
                        {
                            if (told >= 5 || !had.Add(s.Name + ":" + i)) continue;
                            told++;
                            double times = s.Num[i] / mid;
                            odd.RemoveAll(delegate(string x) { return x.StartsWith(s.Name + ": one value stands", StringComparison.Ordinal); });
                            odd.Add(s.Name + " " + N(s.Num[i]) + " for \"" + Cut(by.Words[k - 1], 28) + "\" (" + g.Row(i, s) + ") is " + (times > 1 ? N(Math.Round(times, times < 10 ? 1 : 0)) + " times" : "1/" + N(Math.Round(1 / times))) + " the usual " + N(mid) + ". " + (Math.Abs(times - 10) < 0.6 || Math.Abs(times - 100) < 6 || Math.Abs(1 / times - 10) < 0.6 || Math.Abs(1 / times - 100) < 6 ? "Probably a slipped decimal point." : "Check that it is right."));
                        }
                    }
                }
            }
        }
    }
}
