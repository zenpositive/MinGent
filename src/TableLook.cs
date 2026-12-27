using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    static class TableLook
    {
        static readonly Regex Day = new Regex(@"^\d{4}-(?:0[1-9]|1[0-2])(?:-\d{2}(?: \d{2}:\d{2}(?::\d{2})?)?)?$", RegexOptions.CultureInvariant);
        static readonly Regex Sum = new Regex(@"^(grand )?(total|totals|sum|summe|gesamt|yhteens\u00e4|summa|totalt|totale|total general|razem|kokku)\b:?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string N(double v) { double a = Math.Abs(v); return v.ToString(a >= 1000 ? "#,0.##" : a >= 1 || a == 0 ? "0.##" : "0.####", CultureInfo.InvariantCulture); }
        static string C(int n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }
        static string Cut(string s, int most) { s = Regex.Replace(s ?? "", @"\s+", " ").Trim(); return s.Length > most ? s.Substring(0, most - 1) + "\u2026" : s; }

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

        static Table Without(Table t)
        {
            Table r = new Table(t.Columns) { Name = t.Name, Offset = t.Offset };
            r.Rows.AddRange(t.Rows.GetRange(0, t.Rows.Count - 1));
            return r;
        }

        static string Row(Table t, int i, int but)
        {
            List<string> l = new List<string>();
            for (int c = 0; c < t.Columns.Length && l.Count < 3; c++) if (c != but && t.Rows[i][c] != null) l.Add(Cut(Table.Show(t.Rows[i][c]), 24));
            return (t.Offset < 0 ? "data row " + C(i + 1) : "row " + C(i + 1 + t.Offset)) + (l.Count > 0 ? ": " + string.Join(", ", l.ToArray()) : "");
        }

        public static string Describe(Table t, string name, DateTime now)
        {
            StringBuilder sb = new StringBuilder();
            List<string> odd = new List<string>(t.Notes);
            int n = t.Rows.Count, w = t.Columns.Length;
            sb.Append(name).Append(" (").Append(C(n)).Append(n == 1 ? " row, " : " rows, ").Append(w).Append(w == 1 ? " column)\n" : " columns)\n");
            if (n == 0) return sb.ToString();
            Dictionary<string, int>[] kinds = new Dictionary<string, int>[w];
            double[][] nums = new double[w][];
            HashSet<string> whole = new HashSet<string>();
            int twice = 0;
            foreach (object[] r in t.Rows)
            {
                StringBuilder k = new StringBuilder();
                foreach (object o in r) k.Append(o == null ? "" : Table.Show(o)).Append('\u0001');
                if (!whole.Add(k.ToString())) twice++;
            }
            if (twice > 0) odd.Add(C(twice) + (twice == 1 ? " row is" : " rows are") + " an exact copy of another row.");
            Object[] end = t.Rows[n - 1];
            string lead = "";
            foreach (object o in end) if (o is string) { lead = ((string)o).Trim(); break; }
            bool total = n > 3 && Sum.IsMatch(lead);
            for (int c = 0; c < w && n > 3 && !total; c++)
            {
                if (!(end[c] is long || end[c] is double)) continue;
                double rest = 0, last = Table.Num(end[c]);
                bool plain = true;
                for (int i = 0; i < n - 1 && plain; i++) { object o = t.Rows[i][c]; if (o == null) continue; if (!(o is long || o is double)) plain = false; else rest += Table.Num(o); }
                if (plain && Math.Abs(rest) > 0 && Math.Abs(rest - last) < Math.Abs(rest) * 1e-9 && Array.FindAll(end, delegate(object o) { return o == null; }).Length > 0) total = true;
            }
            if (total) { t = Without(t); n--; }
            for (int c = 0; c < Math.Min(w, 60); c++)
            {
                List<double> v = new List<double>();
                Dictionary<string, int> seen = new Dictionary<string, int>();
                int empty = 0, words = 0, ints = 0, days = 0;
                double[] y = new double[n];
                foreach (object[] r in t.Rows)
                {
                    object o = r[c];
                    int at = v.Count + words + empty;
                    y[at] = double.NaN;
                    if (o == null) { empty++; continue; }
                    string s = Table.Show(o);
                    int k;
                    seen.TryGetValue(s, out k);
                    seen[s] = k + 1;
                    if (o is long || o is double) { double d = Table.Num(o); v.Add(d); y[at] = d; if (d == Math.Floor(d)) ints++; continue; }
                    words++;
                    if (Day.IsMatch(s)) days++;
                }
                kinds[c] = seen;
                nums[c] = y;
                sb.Append("- ").Append(t.Columns[c]).Append(": ");
                string gone = empty > 0 ? ", empty in " + C(empty) + (empty == 1 ? " row" : " rows") + (empty * 10 >= n ? " (" + (empty * 100.0 / n).ToString("0", CultureInfo.InvariantCulture) + " %)" : "") : "";
                if (v.Count + words == 0) { sb.Append("empty\n"); continue; }
                string id = "";
                if (seen.Count == n - empty && n > 3) id = ", every one different";
                else if (n > 20 && seen.Count > (n - empty) * 0.93)
                {
                    List<string> again = new List<string>();
                    foreach (KeyValuePair<string, int> kv in seen) if (kv.Value > 1 && again.Count < 5) again.Add(Cut(kv.Key, 30) + " (" + kv.Value + " times)");
                    id = ", nearly all different";
                    if (again.Count > 0 && days < words + 1 && (words > 0 && days == 0 || words == 0 && ints == v.Count)) odd.Add(t.Columns[c] + " is nearly always different, except for " + string.Join(", ", again.ToArray()) + ". Doubled?");
                }
                if (words > 0 && days == words && v.Count == 0) { Days(t, c, seen, sb, odd, now); sb.Append(id.StartsWith(", every", StringComparison.Ordinal) ? "" : id).Append(gone).Append('\n'); continue; }
                if (v.Count > 0 && words == 0)
                {
                    double[] a = v.ToArray();
                    double lo = Stats.Min(a), hi = Stats.Max(a);
                    sb.Append(ints == v.Count ? "whole number" : "number");
                    if (seen.Count == 1) sb.Append(", always ").Append(N(lo));
                    else if (seen.Count == 2 && lo == 0 && hi == 1) sb.Append(", 1 in ").Append(C(seen["1"])).Append(" rows, 0 in ").Append(C(seen["0"]));
                    else sb.Append(", ").Append(N(lo)).Append(" to ").Append(N(hi)).Append(id.Length > 0 && ints == v.Count ? "" : ", middle " + N(Stats.Median(a)) + ", average " + N(Stats.Mean(a)) + ", sum " + N(Stats.Sum(a)));
                    sb.Append(id).Append(gone).Append('\n');
                    int below = 0;
                    foreach (double d in a) if (d < 0) below++;
                    if (below > 0 && below * 20 <= a.Length) odd.Add(t.Columns[c] + " is negative in " + C(below) + (below == 1 ? " row" : " rows") + " only, positive in all others.");
                    if (id.Length == 0) Alone(t, c, y, odd, n);
                    continue;
                }
                List<KeyValuePair<string, int>> top = new List<KeyValuePair<string, int>>(seen);
                top.Sort(delegate(KeyValuePair<string, int> p, KeyValuePair<string, int> q) { int k = q.Value.CompareTo(p.Value); return k != 0 ? k : string.CompareOrdinal(p.Key, q.Key); });
                sb.Append("text, ").Append(id.Length > 0 && seen.Count == n - empty ? "every one different, like " : C(seen.Count) + " different: ");
                int show = id.Length > 0 ? 3 : seen.Count <= 12 ? 12 : 8;
                List<string> l = new List<string>();
                foreach (KeyValuePair<string, int> kv in top) { if (l.Count >= show) break; l.Add(Cut(kv.Key, 32) + (id.Length > 0 ? "" : " (" + C(kv.Value) + ")")); }
                sb.Append(string.Join(", ", l.ToArray())).Append(seen.Count > l.Count ? ", ..." : "").Append(gone).Append('\n');
                if (v.Count > 0 && v.Count > words * 3)
                {
                    List<string> bad = new List<string>();
                    foreach (object[] r in t.Rows) if (r[c] is string && bad.Count < 5 && !bad.Contains(Cut((string)r[c], 24))) bad.Add(Cut((string)r[c], 24));
                    odd.Add(t.Columns[c] + " holds numbers in most rows and text in " + C(words) + ": " + string.Join(", ", bad.ToArray()) + ".");
                }
                else if (id.Length == 0) Spelled(t.Columns[c], top, odd);
            }
            if (w > 60) sb.Append("- and ").Append(w - 60).Append(" more columns\n");
            if (total) odd.Insert(0, "The last row" + (lead.Length > 0 ? " (" + Cut(lead, 30) + ")" : "") + " is the sum of the others. It is left out here: leave it out too before you add anything up.");
            Within(t, kinds, nums, odd, n);
            if (odd.Count > 0)
            {
                sb.Append("Worth a look:\n");
                for (int i = 0; i < Math.Min(14, odd.Count); i++) sb.Append("- ").Append(odd[i]).Append('\n');
            }
            return sb.ToString();
        }

        static void Days(Table t, int c, Dictionary<string, int> seen, StringBuilder sb, List<string> odd, DateTime now)
        {
            List<DateTime> l = new List<DateTime>();
            foreach (string s in seen.Keys) { DateTime d; if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) l.Add(d); }
            l.Sort();
            if (l.Count == 0) { sb.Append("date"); return; }
            bool monthly = true;
            foreach (string s in seen.Keys) if (s.Length != 7) { monthly = false; break; }
            sb.Append(monthly ? "month, " : l.Exists(delegate(DateTime d) { return d.TimeOfDay.Ticks != 0; }) ? "date and time, " : "date, ").Append(l[0].ToString(monthly ? "yyyy-MM" : "yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(" to ").Append(l[l.Count - 1].ToString(monthly ? "yyyy-MM" : "yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(", ").Append(C(seen.Count)).Append(" different");
            int late = l.FindAll(delegate(DateTime d) { return d > now.AddDays(1); }).Count;
            if (late > 0 && late * 5 < l.Count) odd.Add(t.Columns[c] + " goes into the future in " + C(late) + (late == 1 ? " case (" : " cases (up to ") + l[l.Count - 1].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ").");
            if (l.Count > 5 && (l[1] - l[0]).TotalDays > 730 && (l[1] - l[0]).TotalDays > (l[l.Count - 1] - l[1]).TotalDays) odd.Add(t.Columns[c] + " has a date far before all others: " + l[0].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".");
            HashSet<int> months = new HashSet<int>();
            foreach (DateTime d in l) months.Add(d.Year * 12 + d.Month);
            int a = l[0].Year * 12 + l[0].Month, b = l[l.Count - 1].Year * 12 + l[l.Count - 1].Month;
            List<string> hole = new List<string>();
            for (int m = a; m <= b; m++) if (!months.Contains(m)) hole.Add((m - 1) / 12 + "-" + ((m - 1) % 12 + 1).ToString("00", CultureInfo.InvariantCulture));
            if (hole.Count > 0 && hole.Count * 4 <= b - a) odd.Add("No row at all for " + string.Join(", ", hole.GetRange(0, Math.Min(6, hole.Count)).ToArray()) + (hole.Count > 6 ? " and " + (hole.Count - 6) + " more months" : "") + " (" + t.Columns[c] + ").");
            DateTime end = l[l.Count - 1];
            if (b > a && end.Year == now.Year && end.Month == now.Month && end.Day < DateTime.DaysInMonth(end.Year, end.Month)) odd.Add(end.ToString("yyyy-MM", CultureInfo.InvariantCulture) + " isn't over yet, so don't compare it with whole months.");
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

        static void Alone(Table t, int c, double[] y, List<string> odd, int n)
        {
            List<int> at = new List<int>();
            for (int i = 0; i < n; i++) if (!double.IsNaN(y[i])) at.Add(i);
            if (at.Count < 12) return;
            at.Sort(delegate(int a, int b) { return y[b].CompareTo(y[a]); });
            double[] v = at.ConvertAll(delegate(int i) { return y[i]; }).ToArray();
            double q1 = Stats.Percentile(v, 25), q3 = Stats.Percentile(v, 75), w = q3 - q1;
            if (w <= 0) return;
            for (int k = 1; k <= Math.Min(3, at.Count / 20 + 1); k++)
                if (v[k - 1] > q3 + 3 * w && v[k - 1] > 3 * v[k] && v[k] > 0)
                {
                    odd.Add(t.Columns[c] + ": " + (k == 1 ? "one value stands" : k + " values stand") + " far above all others: " + N(v[0]) + " (" + Row(t, at[0], c) + "), the next one is " + N(v[k]) + ". Check that it is right.");
                    return;
                }
        }

        static void Within(Table t, Dictionary<string, int>[] kinds, double[][] nums, List<string> odd, int n)
        {
            if (n < 12) return;
            HashSet<string> told = new HashSet<string>();
            for (int c = 0; c < Math.Min(t.Columns.Length, 60) && told.Count < 5; c++)
            {
                if (nums[c] == null || kinds[c].Count < 5) continue;
                for (int g = 0; g < Math.Min(t.Columns.Length, 60) && told.Count < 5; g++)
                {
                    if (g == c || kinds[g] == null || kinds[g].Count < 2 || kinds[g].Count > n / 4 || !(t.Rows[0][g] is string) || Day.IsMatch((string)t.Rows[0][g])) continue;
                    Dictionary<string, List<int>> groups = new Dictionary<string, List<int>>();
                    for (int i = 0; i < n; i++) if (t.Rows[i][g] is string && nums[c][i] > 0) { List<int> l; if (!groups.TryGetValue((string)t.Rows[i][g], out l)) groups[(string)t.Rows[i][g]] = l = new List<int>(); l.Add(i); }
                    foreach (KeyValuePair<string, List<int>> kv in groups)
                    {
                        if (kv.Value.Count < 5) continue;
                        double[] v = kv.Value.ConvertAll(delegate(int i) { return nums[c][i]; }).ToArray();
                        double mid = Stats.Median(v), lo = Stats.Percentile(v, 15), hi = Stats.Percentile(v, 85);
                        if (mid <= 0 || hi > mid * 1.6 || lo < mid / 1.6) continue;
                        List<int> far = kv.Value.FindAll(delegate(int i) { return nums[c][i] > mid * 4.5 || nums[c][i] < mid / 4.5; });
                        if (far.Count == 0 || far.Count > Math.Max(1, v.Length / 10)) continue;
                        foreach (int i in far)
                        {
                            if (told.Count >= 5 || !told.Add(c + ":" + i)) continue;
                            double by = nums[c][i] / mid;
                            odd.RemoveAll(delegate(string s) { return s.StartsWith(t.Columns[c] + ": one value stands", StringComparison.Ordinal); });
                            odd.Add(t.Columns[c] + " " + N(nums[c][i]) + " for \"" + Cut(kv.Key, 28) + "\" (" + Row(t, i, c) + ") is " + (by > 1 ? N(Math.Round(by, by < 10 ? 1 : 0)) + " times" : "1/" + N(Math.Round(1 / by))) + " the usual " + N(mid) + ". " + (Math.Abs(by - 10) < 0.6 || Math.Abs(by - 100) < 6 || Math.Abs(1 / by - 10) < 0.6 || Math.Abs(1 / by - 100) < 6 ? "Probably a slipped decimal point." : "Check that it is right."));
                        }
                    }
                }
            }
        }
    }
}
