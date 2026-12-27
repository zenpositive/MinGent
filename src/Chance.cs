using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MinGent.Workspace
{
    public static class Chance
    {
        static readonly double[] Lanczos = { 676.5203681218851, -1259.1392167224028, 771.32342877765313, -176.61502916214059, 12.507343278686905, -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7 };

        public static double LogGamma(double x)
        {
            if (x < 0.5) return Math.Log(Math.PI / Math.Abs(Math.Sin(Math.PI * x))) - LogGamma(1 - x);
            x -= 1;
            double a = 0.99999999999980993, t = x + 7.5;
            for (int i = 0; i < 8; i++) a += Lanczos[i] / (x + i + 1);
            return 0.5 * Math.Log(2 * Math.PI) + (x + 0.5) * Math.Log(t) - t + Math.Log(a);
        }

        public static double GammaPart(double a, double x)
        {
            if (x <= 0) return 0;
            if (double.IsInfinity(x)) return 1;
            double head = a * Math.Log(x) - x - LogGamma(a);
            if (x < a + 1)
            {
                double sum = 1 / a, term = sum;
                for (int n = 1; n < 10000; n++) { term *= x / (a + n); sum += term; if (Math.Abs(term) < Math.Abs(sum) * 1e-16) break; }
                return Math.Min(1, sum * Math.Exp(head));
            }
            const double tiny = 1e-300;
            double b = x + 1 - a, c = 1 / tiny, d = 1 / b, h = d;
            for (int i = 1; i < 10000; i++)
            {
                double an = -i * (i - a);
                b += 2;
                d = an * d + b; if (Math.Abs(d) < tiny) d = tiny;
                c = b + an / c; if (Math.Abs(c) < tiny) c = tiny;
                d = 1 / d;
                double del = d * c;
                h *= del;
                if (Math.Abs(del - 1) < 1e-15) break;
            }
            return Math.Max(0, 1 - Math.Exp(head) * h);
        }

        public static double BetaPart(double a, double b, double x)
        {
            if (x <= 0) return 0;
            if (x >= 1) return 1;
            double front = Math.Exp(LogGamma(a + b) - LogGamma(a) - LogGamma(b) + a * Math.Log(x) + b * Math.Log(1 - x));
            return x < (a + 1) / (a + b + 2) ? front * Fraction(a, b, x) / a : 1 - front * Fraction(b, a, 1 - x) / b;
        }

        static double Fraction(double a, double b, double x)
        {
            const double tiny = 1e-300;
            double qab = a + b, qap = a + 1, qam = a - 1, c = 1, d = 1 - qab * x / qap;
            if (Math.Abs(d) < tiny) d = tiny;
            d = 1 / d;
            double h = d;
            for (int m = 1; m < 10000; m++)
            {
                int m2 = 2 * m;
                double aa = m * (b - m) * x / ((qam + m2) * (a + m2));
                d = 1 + aa * d; if (Math.Abs(d) < tiny) d = tiny;
                c = 1 + aa / c; if (Math.Abs(c) < tiny) c = tiny;
                d = 1 / d;
                h *= d * c;
                aa = -(a + m) * (qab + m) * x / ((a + m2) * (qap + m2));
                d = 1 + aa * d; if (Math.Abs(d) < tiny) d = tiny;
                c = 1 + aa / c; if (Math.Abs(c) < tiny) c = tiny;
                d = 1 / d;
                double del = d * c;
                h *= del;
                if (Math.Abs(del - 1) < 1e-15) break;
            }
            return h;
        }

        public static double Normal(double z) { return z >= 0 ? 0.5 + 0.5 * GammaPart(0.5, z * z / 2) : 0.5 * Upper(0.5, z * z / 2); }

        static double Upper(double a, double x)
        {
            if (x < a + 1) return 1 - GammaPart(a, x);
            const double tiny = 1e-300;
            double head = a * Math.Log(x) - x - LogGamma(a), b = x + 1 - a, c = 1 / tiny, d = 1 / b, h = d;
            for (int i = 1; i < 10000; i++)
            {
                double an = -i * (i - a);
                b += 2;
                d = an * d + b; if (Math.Abs(d) < tiny) d = tiny;
                c = b + an / c; if (Math.Abs(c) < tiny) c = tiny;
                d = 1 / d;
                double del = d * c;
                h *= del;
                if (Math.Abs(del - 1) < 1e-15) break;
            }
            return Math.Exp(head) * h;
        }

        public static double NormalP(double z) { z = Math.Abs(z); return z == 0 ? 1 : Upper(0.5, z * z / 2); }

        public static double TP(double t, double df) { return double.IsNaN(t) || df <= 0 ? double.NaN : double.IsInfinity(t) ? 0 : BetaPart(df / 2, 0.5, df / (df + t * t)); }

        public static double ChiP(double x, double df) { return x <= 0 ? 1 : Upper(df / 2, x / 2); }

        public static double FP(double f, double d1, double d2) { return f <= 0 ? 1 : double.IsInfinity(f) ? 0 : BetaPart(d2 / 2, d1 / 2, d2 / (d2 + d1 * f)); }

        static double Solve(Func<double, double> falling, double p, double hi)
        {
            double lo = 0;
            while (falling(hi) > p && hi < 1e12) hi *= 2;
            for (int i = 0; i < 200 && hi - lo > 1e-13 * Math.Max(1, hi); i++) { double mid = (lo + hi) / 2; if (falling(mid) > p) lo = mid; else hi = mid; }
            return (lo + hi) / 2;
        }

        public static double NormalAt(double both) { return Solve(NormalP, both, 4); }

        public static double TAt(double both, double df) { return Solve(delegate(double t) { return TP(t, df); }, both, 4); }

        public static double Choose(double n, double k) { return Math.Exp(LogGamma(n + 1) - LogGamma(k + 1) - LogGamma(n - k + 1)); }

        public static string Say(double p) { return double.IsNaN(p) ? "p unknown" : p < 0.0001 ? "p < 0.0001" : "p = " + p.ToString(p < 0.001 ? "0.0000" : p < 0.1 ? "0.000" : "0.00", CultureInfo.InvariantCulture); }
    }

    public sealed class Outcome
    {
        public string Test = "";
        public double P = double.NaN, Statistic = double.NaN, Df = double.NaN, Df2 = double.NaN, Difference = double.NaN, Low = double.NaN, High = double.NaN, Effect = double.NaN;
        public List<string> Names = new List<string>();
        public List<string> Lines = new List<string>();
        public string Says = "";

        public bool Real { get { return P < 0.05; } }

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder(Says);
            foreach (string l in Lines) sb.Append('\n').Append(l);
            return sb.ToString();
        }
    }

    public static partial class Stats
    {
        static string N(double v)
        {
            if (double.IsNaN(v)) return "unknown";
            double a = Math.Abs(v);
            if (a > 0 && a < 1) v = Math.Round(v, Math.Min(15, 1 - (int)Math.Floor(Math.Log10(a))));
            return v.ToString(a >= 1000 ? "#,0" : a >= 100 ? "0.#" : a >= 1 || a == 0 ? "0.##" : "0.###############", CultureInfo.InvariantCulture);
        }

        static string Sure(double p) { return p < 0.001 ? "Chance practically can't explain this" : p < 0.05 ? "Chance alone would rarely give a difference like this" : p < 0.15 ? "This could still be chance: a hint, not proof" : "This is well within what chance gives, so the data shows no difference"; }

        public static double[] Interval(double[] x) { return Interval(x, 95); }

        public static double[] Interval(double[] x, double percent)
        {
            double[] c = Clean(x);
            if (c.Length < 2) return new[] { double.NaN, double.NaN };
            double half = Chance.TAt(1 - percent / 100, c.Length - 1) * StdDev(c) / Math.Sqrt(c.Length), m = Mean(c);
            return new[] { m - half, m + half };
        }

        public static Outcome Compare(double[] a, double[] b) { return Compare("The first group", a, "the second", b); }

        public static Outcome Compare(string nameA, double[] a, string nameB, double[] b)
        {
            a = Clean(a);
            b = Clean(b);
            Outcome o = new Outcome { Test = "Welch's t-test" };
            o.Names.Add(nameA);
            o.Names.Add(nameB);
            if (a.Length < 2 || b.Length < 2) { o.Says = "Each group needs at least two values to be compared."; return o; }
            double ma = Mean(a), mb = Mean(b), va = Variance(a) / a.Length, vb = Variance(b) / b.Length, se = Math.Sqrt(va + vb);
            o.Difference = mb - ma;
            if (se == 0) { o.P = o.Difference == 0 ? 1 : 0; o.Low = o.High = o.Difference; o.Statistic = o.Difference == 0 ? 0 : double.PositiveInfinity; o.Df = a.Length + b.Length - 2; }
            else
            {
                o.Df = (va + vb) * (va + vb) / (va * va / (a.Length - 1) + vb * vb / (b.Length - 1));
                o.Statistic = o.Difference / se;
                o.P = Chance.TP(o.Statistic, o.Df);
                double half = Chance.TAt(0.05, o.Df) * se;
                o.Low = o.Difference - half;
                o.High = o.Difference + half;
            }
            double pool = Math.Sqrt(((a.Length - 1) * Variance(a) + (b.Length - 1) * Variance(b)) / (a.Length + b.Length - 2));
            o.Effect = pool > 0 ? o.Difference / pool : double.NaN;
            Outcome r = Ranked(nameA, a, nameB, b);
            double kurt = Math.Max(Skew(a), Skew(b));
            bool odd = kurt > 1.5 && Math.Min(a.Length, b.Length) < 200 || Far(a) + Far(b) > 0 && Math.Min(a.Length, b.Length) < 60;
            string size = double.IsNaN(o.Effect) ? "" : Math.Abs(o.Effect) < 0.2 ? "very small" : Math.Abs(o.Effect) < 0.5 ? "small" : Math.Abs(o.Effect) < 0.8 ? "medium" : "large";
            double p = odd ? r.P : o.P;
            o.Says = nameA + ": average " + N(ma) + " (" + a.Length + " values). " + nameB + ": average " + N(mb) + " (" + b.Length + " values). Difference " + (o.Difference >= 0 ? "+" : "") + N(o.Difference) + (ma > 0 ? " (" + (o.Difference >= 0 ? "+" : "") + (o.Difference / ma * 100).ToString("0.#", CultureInfo.InvariantCulture) + " %)" : "") + ", with 95 % certainty between " + N(o.Low) + " and " + N(o.High) + ". " + Sure(p) + " (" + Chance.Say(p) + ").";
            if (size.Length > 0) o.Lines.Add("Next to how much the values vary anyway, the difference is " + size + " (Cohen's d " + o.Effect.ToString("0.00", CultureInfo.InvariantCulture) + ").");
            o.Lines.Add("Medians: " + N(Median(a)) + " and " + N(Median(b)) + ". Tests: Welch's t " + Chance.Say(o.P) + ", Mann-Whitney (ranks) " + Chance.Say(r.P) + ".");
            if (odd) { o.Lines.Add("Some values lie far out, so the rank test counts here, and the medians say more than the averages."); o.P = r.P; o.Test = "Mann-Whitney U test"; }
            if (Math.Min(a.Length, b.Length) < 10) o.Lines.Add("With fewer than 10 values in a group, only big differences can show up.");
            return o;
        }

        static double Skew(double[] c)
        {
            if (c.Length < 3) return 0;
            double m = Mean(c), s = StdDevPop(c), t = 0;
            if (s == 0) return 0;
            foreach (double v in c) t += Math.Pow((v - m) / s, 3);
            return Math.Abs(t / c.Length);
        }

        static int Far(double[] c)
        {
            double q1 = Percentile(c, 25), q3 = Percentile(c, 75), w = q3 - q1;
            int n = 0;
            if (w > 0) foreach (double v in c) if (v < q1 - 3 * w || v > q3 + 3 * w) n++;
            return n;
        }

        public static Outcome Ranked(string nameA, double[] a, string nameB, double[] b)
        {
            a = Clean(a);
            b = Clean(b);
            Outcome o = new Outcome { Test = "Mann-Whitney U test" };
            o.Names.Add(nameA);
            o.Names.Add(nameB);
            int n = a.Length, m = b.Length;
            if (n == 0 || m == 0) return o;
            double[] all = new double[n + m];
            a.CopyTo(all, 0);
            b.CopyTo(all, n);
            double[] r = Ranks(all);
            double ra = 0;
            for (int i = 0; i < n; i++) ra += r[i];
            double u = ra - n * (n + 1) / 2.0, mean = n * (double)m / 2, ties = 0;
            Dictionary<double, int> same = new Dictionary<double, int>();
            foreach (double v in all) { int k; same.TryGetValue(v, out k); same[v] = k + 1; }
            foreach (int k in same.Values) ties += (double)k * k * k - k;
            double total = n + m, sd = Math.Sqrt(n * (double)m / 12 * (total + 1 - ties / (total * (total - 1))));
            o.Statistic = u;
            o.Difference = Median(b) - Median(a);
            if (ties == 0 && n <= 25 && m <= 25) o.P = ExactU(n, m, Math.Min(u, n * (double)m - u));
            else o.P = sd == 0 ? 1 : Math.Min(1, Chance.NormalP(Math.Max(0, Math.Abs(u - mean) - 0.5) / sd));
            o.Effect = u / (n * (double)m);
            o.Says = nameA + ": median " + N(Median(a)) + ". " + nameB + ": median " + N(Median(b)) + ". " + Sure(o.P) + " (" + Chance.Say(o.P) + ").";
            return o;
        }

        static double ExactU(int n, int m, double u)
        {
            int top = n * m;
            double[] ways = new double[top + 1];
            ways[0] = 1;
            for (int i = 1; i <= n; i++)
            {
                for (int k = top; k >= m + i; k--) ways[k] -= ways[k - m - i];
                for (int k = i; k <= top; k++) ways[k] += ways[k - i];
            }
            double all = 0, low = 0;
            for (int k = 0; k <= top; k++) { all += ways[k]; if (k <= u + 1e-9) low += ways[k]; }
            return Math.Min(1, 2 * low / all);
        }

        public static Outcome Paired(double[] before, double[] after)
        {
            double[] a, b;
            Pairs(before, after, out a, out b);
            Outcome o = new Outcome { Test = "Paired t-test" };
            if (a.Length < 2) { o.Says = "A before-and-after comparison needs at least two pairs."; return o; }
            double[] d = new double[a.Length];
            int up = 0, down = 0;
            for (int i = 0; i < d.Length; i++) { d[i] = b[i] - a[i]; if (d[i] > 0) up++; else if (d[i] < 0) down++; }
            double se = StdDev(d) / Math.Sqrt(d.Length);
            o.Difference = Mean(d);
            o.Df = d.Length - 1;
            o.Statistic = se == 0 ? o.Difference == 0 ? 0 : double.PositiveInfinity : o.Difference / se;
            o.P = se == 0 ? o.Difference == 0 ? 1 : 0 : Chance.TP(o.Statistic, o.Df);
            double half = se * Chance.TAt(0.05, o.Df);
            o.Low = o.Difference - half;
            o.High = o.Difference + half;
            o.Effect = StdDev(d) > 0 ? o.Difference / StdDev(d) : double.NaN;
            o.Says = "Average before " + N(Mean(a)) + ", after " + N(Mean(b)) + ". Change " + (o.Difference >= 0 ? "+" : "") + N(o.Difference) + ", with 95 % certainty between " + N(o.Low) + " and " + N(o.High) + ". It went up in " + up + " and down in " + down + " of " + d.Length + " pairs. " + Sure(o.P) + " (" + Chance.Say(o.P) + ").";
            return o;
        }

        public static Outcome Shares(double hitsA, double totalA, double hitsB, double totalB) { return Shares("The first group", hitsA, totalA, "the second", hitsB, totalB); }

        public static Outcome Shares(string nameA, double hitsA, double totalA, string nameB, double hitsB, double totalB)
        {
            Outcome o = new Outcome { Test = "Two-proportion z-test" };
            o.Names.Add(nameA);
            o.Names.Add(nameB);
            if (totalA < 1 || totalB < 1 || hitsA < 0 || hitsB < 0 || hitsA > totalA || hitsB > totalB) { o.Says = "Give the hits and the total of each group, with no more hits than the total."; return o; }
            double pa = hitsA / totalA, pb = hitsB / totalB, pool = (hitsA + hitsB) / (totalA + totalB), se = Math.Sqrt(pool * (1 - pool) * (1 / totalA + 1 / totalB));
            o.Difference = pb - pa;
            double least = Math.Min(Math.Min(hitsA, totalA - hitsA), Math.Min(hitsB, totalB - hitsB));
            if (least < 10 && totalA + totalB < 200000) { o.Test = "Fisher's exact test"; o.P = Fisher(hitsA, totalA - hitsA, hitsB, totalB - hitsB); }
            else { o.Statistic = se == 0 ? 0 : o.Difference / se; o.P = se == 0 ? 1 : Chance.NormalP(o.Statistic); }
            double la, ha, lb, hb;
            Wilson(hitsA, totalA, out la, out ha);
            Wilson(hitsB, totalB, out lb, out hb);
            o.Low = o.Difference - Math.Sqrt((pb - lb) * (pb - lb) + (ha - pa) * (ha - pa));
            o.High = o.Difference + Math.Sqrt((hb - pb) * (hb - pb) + (pa - la) * (pa - la));
            Func<double, string> pct = delegate(double v) { return (v * 100).ToString("0.##", CultureInfo.InvariantCulture) + " %"; };
            Func<double, string> pts = delegate(double v) { return (v * 100).ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture); };
            Func<double, double, string> range = delegate(double lo, double hi) { return "95 % range " + pct(lo).Replace(" %", "") + " to " + pct(hi); };
            o.Says = nameA + ": " + pct(pa) + " (" + N(hitsA) + " of " + N(totalA) + ", " + range(la, ha) + "). " + nameB + ": " + pct(pb) + " (" + N(hitsB) + " of " + N(totalB) + ", " + range(lb, hb) + "). Difference " + pts(o.Difference) + " percentage points" + (pa > 0 ? " (" + ((pb / pa - 1) * 100).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + " %)" : "") + ", with 95 % certainty between " + pts(o.Low) + " and " + pts(o.High) + ". " + Sure(o.P) + " (" + Chance.Say(o.P) + ").";
            if (!o.Real && pa > 0 && pa < 1 && o.Difference != 0) o.Lines.Add("To prove a difference of this size you would need about " + N(Needed(pa, pb)) + " in each group.");
            return o;
        }

        static void Wilson(double hits, double n, out double lo, out double hi)
        {
            const double z = 1.959963984540054;
            double p = hits / n, d = 1 + z * z / n, c = p + z * z / (2 * n), h = z * Math.Sqrt(p * (1 - p) / n + z * z / (4 * n * n));
            lo = Math.Max(0, (c - h) / d);
            hi = Math.Min(1, (c + h) / d);
        }

        public static double Needed(double shareNow, double shareThen)
        {
            double d = Math.Abs(shareThen - shareNow), m = (shareNow + shareThen) / 2;
            if (d == 0) return double.PositiveInfinity;
            double z = 1.959963984540054 * Math.Sqrt(2 * m * (1 - m)) + 0.8416212335729143 * Math.Sqrt(shareNow * (1 - shareNow) + shareThen * (1 - shareThen));
            return Math.Ceiling(z * z / (d * d));
        }

        static double Fisher(double a, double b, double c, double d)
        {
            double r1 = a + b, r2 = c + d, c1 = a + c, n = r1 + r2, all = Chance.LogGamma(n + 1) - Chance.LogGamma(c1 + 1) - Chance.LogGamma(n - c1 + 1);
            Func<double, double> log = delegate(double k) { return Chance.LogGamma(r1 + 1) - Chance.LogGamma(k + 1) - Chance.LogGamma(r1 - k + 1) + Chance.LogGamma(r2 + 1) - Chance.LogGamma(c1 - k + 1) - Chance.LogGamma(r2 - c1 + k + 1) - all; };
            double mine = log(a), p = 0;
            for (double k = Math.Max(0, c1 - r2); k <= Math.Min(r1, c1); k++) { double l = log(k); if (l <= mine + 1e-7) p += Math.Exp(l); }
            return Math.Min(1, p);
        }

        public static Outcome Counts(double[,] seen)
        {
            int rows = seen.GetLength(0), cols = seen.GetLength(1);
            double[] r = new double[rows], c = new double[cols];
            double n = 0, chi = 0;
            int thin = 0;
            for (int i = 0; i < rows; i++) for (int j = 0; j < cols; j++) { r[i] += seen[i, j]; c[j] += seen[i, j]; n += seen[i, j]; }
            Outcome o = new Outcome { Test = "Chi-square test", Df = (rows - 1.0) * (cols - 1) };
            if (n == 0 || o.Df < 1 || Array.IndexOf(r, 0) >= 0 || Array.IndexOf(c, 0) >= 0) { o.Says = "The table needs at least two rows and two columns, none of them empty."; return o; }
            for (int i = 0; i < rows; i++) for (int j = 0; j < cols; j++) { double e = r[i] * c[j] / n; chi += (seen[i, j] - e) * (seen[i, j] - e) / e; if (e < 5) thin++; }
            o.Statistic = chi;
            o.P = Chance.ChiP(chi, o.Df);
            o.Effect = Math.Sqrt(chi / (n * Math.Min(rows - 1, cols - 1)));
            o.Says = "Chi-square " + N(chi) + " with " + N(o.Df) + (o.Df == 1 ? " degree" : " degrees") + " of freedom, " + Chance.Say(o.P) + ". " + (o.Real ? "The two things are connected: chance alone would rarely give a table like this." : "The table fits two things that have nothing to do with each other.") + " Strength (Cram\u00e9r's V) " + o.Effect.ToString("0.00", CultureInfo.InvariantCulture) + ".";
            if (thin > rows * cols / 5.0) o.Lines.Add("Many cells are nearly empty, so take this with care: join small groups first.");
            return o;
        }

        public static Outcome Groups(IList<string> names, IList<double[]> groups)
        {
            List<double[]> l = new List<double[]>();
            List<string> who = new List<string>();
            for (int i = 0; i < groups.Count; i++) { double[] g = Clean(groups[i]); if (g.Length > 0) { l.Add(g); who.Add(names != null && i < names.Count ? names[i] : "Group " + (i + 1)); } }
            if (l.Count == 2) return Compare(who[0], l[0], who[1], l[1]);
            Outcome o = new Outcome { Test = "Analysis of variance (Welch)" };
            o.Names.AddRange(who);
            if (l.Count < 2 || l.Exists(delegate(double[] g) { return g.Length < 2; })) { o.Says = "Each group needs at least two values to be compared."; return o; }
            double w = 0, m = 0, a = 0, b = 0, k = l.Count;
            double[] ws = new double[l.Count];
            for (int i = 0; i < l.Count; i++) { double v = Variance(l[i]); ws[i] = l[i].Length / (v > 0 ? v : 1e-12); w += ws[i]; m += ws[i] * Mean(l[i]); }
            m /= w;
            for (int i = 0; i < l.Count; i++) { double d = Mean(l[i]) - m; a += ws[i] * d * d; b += (1 - ws[i] / w) * (1 - ws[i] / w) / (l[i].Length - 1); }
            o.Statistic = a / (k - 1) / (1 + 2 * (k - 2) / (k * k - 1) * b);
            o.Df = k - 1;
            o.Df2 = (k * k - 1) / (3 * b);
            o.P = Chance.FP(o.Statistic, o.Df, o.Df2);
            o.Says = (o.Real ? "At least one group differs from the others beyond chance" : "The groups don't differ more than chance allows") + " (" + Chance.Say(o.P) + ").";
            List<int> order = new List<int>();
            for (int i = 0; i < l.Count; i++) order.Add(i);
            order.Sort(delegate(int x, int y) { return Mean(l[y]).CompareTo(Mean(l[x])); });
            foreach (int i in order) { double[] f = Interval(l[i]); o.Lines.Add(who[i] + ": average " + N(Mean(l[i])) + " (95 %: " + N(f[0]) + " to " + N(f[1]) + "), median " + N(Median(l[i])) + ", " + l[i].Length + " values"); }
            if (o.Real && l.Count <= 12)
            {
                List<KeyValuePair<double, string>> pairs = new List<KeyValuePair<double, string>>();
                for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) { int hi = Mean(l[i]) >= Mean(l[j]) ? i : j, lo = hi == i ? j : i; pairs.Add(new KeyValuePair<double, string>(Compare(who[lo], l[lo], who[hi], l[hi]).P, who[hi] + " above " + who[lo])); }
                pairs.Sort(delegate(KeyValuePair<double, string> x, KeyValuePair<double, string> y) { return x.Key.CompareTo(y.Key); });
                List<string> sure = new List<string>();
                for (int i = 0; i < pairs.Count; i++) { if (pairs[i].Key * (pairs.Count - i) >= 0.05) break; sure.Add(pairs[i].Value); }
                o.Lines.Add(sure.Count == 0 ? "No single pair is certain once the many comparisons are allowed for." : "Certain pairs (allowing for the many comparisons): " + string.Join(", ", sure.GetRange(0, Math.Min(12, sure.Count)).ToArray()) + (sure.Count > 12 ? " and " + (sure.Count - 12) + " more" : "") + ".");
            }
            return o;
        }

        public static Outcome Related(double[] x, double[] y)
        {
            double[] a, b;
            Pairs(x, y, out a, out b);
            Outcome o = new Outcome { Test = "Pearson correlation", Df = a.Length - 2 };
            if (a.Length < 3) { o.Says = "A connection needs at least three pairs of values."; return o; }
            double r = Correlation(a, b), rank = Spearman(a, b);
            if (double.IsNaN(r)) { o.Says = "One of the two never changes, so there is no connection to measure."; return o; }
            o.Effect = r;
            o.Statistic = Math.Abs(r) >= 1 ? double.PositiveInfinity : r * Math.Sqrt((a.Length - 2) / (1 - r * r));
            o.P = Chance.TP(o.Statistic, o.Df);
            if (a.Length > 3 && Math.Abs(r) < 1) { double z = 0.5 * Math.Log((1 + r) / (1 - r)), h = 1.959963984540054 / Math.Sqrt(a.Length - 3); o.Low = Math.Tanh(z - h); o.High = Math.Tanh(z + h); }
            string how = Math.Abs(r) < 0.1 ? "no" : Math.Abs(r) < 0.3 ? "a weak" : Math.Abs(r) < 0.6 ? "a moderate" : "a strong";
            o.Says = "Correlation " + r.ToString("0.00", CultureInfo.InvariantCulture) + " over " + a.Length + " pairs (95 %: " + o.Low.ToString("0.00", CultureInfo.InvariantCulture) + " to " + o.High.ToString("0.00", CultureInfo.InvariantCulture) + "), " + Chance.Say(o.P) + ": " + (o.Real ? how + " connection" + (Math.Abs(r) >= 0.1 ? r > 0 ? ", both rise together" : ", one falls as the other rises" : "") : "too little to tell it from chance") + ". It explains " + (r * r * 100).ToString("0", CultureInfo.InvariantCulture) + " % of the ups and downs. A connection alone doesn't show what causes what.";
            if (Math.Abs(rank - r) > 0.15) o.Lines.Add("By rank it is " + rank.ToString("0.00", CultureInfo.InvariantCulture) + ", so single far-out values or a bent curve play a part: look at a scatter chart.");
            return o;
        }
    }
}
