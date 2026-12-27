using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MinGent.Workspace
{
    public sealed class Forecast
    {
        public double[] Values = new double[0], Low = new double[0], High = new double[0], Likely = new double[0], Likeliest = new double[0];
        public string Method = "", Says = "";
        public int Season, Used;
        public double Error = double.NaN, Plain = double.NaN;
        public List<string> Notes = new List<string>();

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder(Says);
            for (int i = 0; i < Values.Length; i++) sb.Append('\n').Append(i + 1).Append(": ").Append(Values[i].ToString("0.####", CultureInfo.InvariantCulture)).Append(" (").Append(Low[i].ToString("0.####", CultureInfo.InvariantCulture)).Append(" to ").Append(High[i].ToString("0.####", CultureInfo.InvariantCulture)).Append(')');
            foreach (string n in Notes) sb.Append('\n').Append(n);
            return sb.ToString();
        }
    }

    sealed class Smoother
    {
        public bool Trend, Damped, Times, Theta, Last, Drift, Grow;
        public int M = 1;
        double alpha, beta, gamma, phi = 1;

        public string Name
        {
            get
            {
                if (Grow) return "same season as last time, times the growth since then";
                if (Drift) return "last value plus the average change";
                if (Last) return M > 1 ? "same season as last time" : "last value";
                if (Theta) return M > 1 ? "Theta method with a season of " + M : "Theta method";
                string s = Trend ? Damped ? "smoothing with a flattening trend" : "smoothing with a trend" : "smoothing without a trend";
                return M > 1 ? "Holt-Winters " + s + " and a season of " + M : "exponential " + s;
            }
        }

        public Smoother Copy() { return (Smoother)MemberwiseClone(); }

        static double[] Season(double[] y, int n, int m, bool times)
        {
            double[] s = new double[m], c = new double[m];
            for (int t = m / 2; t < n - m / 2; t++)
            {
                double a = 0;
                for (int k = -m / 2; k <= m / 2; k++) { if (t + k < 0 || t + k >= n) { a = double.NaN; break; } a += y[t + k] * (m % 2 == 0 && Math.Abs(k) == m / 2 ? 0.5 : 1); }
                if (double.IsNaN(a)) continue;
                a /= m;
                if (times && a <= 0) continue;
                s[t % m] += times ? y[t] / a : y[t] - a;
                c[t % m]++;
            }
            double mean = 0;
            for (int i = 0; i < m; i++) { s[i] = c[i] > 0 ? s[i] / c[i] : times ? 1 : 0; mean += s[i] / m; }
            for (int i = 0; i < m; i++) s[i] = times ? mean > 0 ? Math.Max(0.01, s[i] / mean) : 1 : s[i] - mean;
            return s;
        }

        double Walk(double[] y, int n, double a, double b, double g, double p, double[] ahead)
        {
            int m = M;
            double[] s = m > 1 ? Season(y, n, m, Times) : new[] { Times ? 1.0 : 0.0 };
            s = (double[])s.Clone();
            int first = Math.Min(n, Math.Max(m > 1 ? 2 * m : 0, Math.Min(10, n)));
            double sx = 0, sy = 0, sxx = 0, sxy = 0;
            for (int t = 0; t < first; t++) { double v = Times ? y[t] / s[t % m] : y[t] - s[t % m]; sx += t; sy += v; sxx += (double)t * t; sxy += t * v; }
            double den = first * sxx - sx * sx, slope = Trend && den > 0 ? (first * sxy - sx * sy) / den : 0, l = (sy - slope * sx) / first - slope, r = slope, sse = 0;
            if (!Trend) l = sy / first;
            int counted = 0, skip = Math.Min(n / 3, m > 1 ? m : 2);
            for (int t = 0; t < n; t++)
            {
                double pre = l + p * r, q = s[t % m], fit = Times ? pre * q : pre + q, e = y[t] - fit;
                if (t >= skip) { sse += e * e; counted++; }
                double el = Times ? q != 0 ? e / q : 0 : e;
                l = pre + a * el;
                r = p * r + a * b * el;
                if (m > 1) s[t % m] = Times ? q + g * (1 - a) * (pre != 0 ? e / pre : 0) : q + g * (1 - a) * e;
            }
            if (ahead != null)
            {
                double damp = 0, pw = 1;
                for (int h = 0; h < ahead.Length; h++) { pw *= p; damp += pw; double v = l + (Trend ? damp * r : 0), q = s[(n + h) % m]; ahead[h] = Times ? v * q : v + q; }
            }
            return counted == 0 ? 0 : sse / counted;
        }

        public void Fit(double[] y, int n)
        {
            if (Last || Drift || Grow) return;
            if (Theta) { FitTheta(y, n); return; }
            double best = double.MaxValue;
            double[] aa = { 0.05, 0.15, 0.3, 0.5, 0.75, 0.95 }, bb = Trend ? new[] { 0.02, 0.1, 0.3 } : new[] { 0.0 }, gg = M > 1 ? new[] { 0.02, 0.15, 0.4 } : new[] { 0.0 }, pp = Damped ? new[] { 0.82, 0.9, 0.97 } : new[] { 1.0 };
            foreach (double a in aa) foreach (double b in bb) foreach (double g in gg) foreach (double p in pp)
                        { double e = Walk(y, n, a, b, g, p, null); if (e < best) { best = e; alpha = a; beta = b; gamma = g; phi = p; } }
            double step = 0.12;
            for (int round = 0; round < 18; round++)
            {
                bool better = false;
                for (int k = 0; k < 4; k++)
                {
                    if (k == 1 && !Trend || k == 2 && M <= 1 || k == 3 && !Damped) continue;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        double a = alpha, b = beta, g = gamma, p = phi, d = sign * step * (k == 3 ? 0.4 : 1);
                        if (k == 0) a = Math.Max(0.005, Math.Min(0.995, a + d)); else if (k == 1) b = Math.Max(0, Math.Min(0.95, b + d)); else if (k == 2) g = Math.Max(0, Math.Min(0.95, g + d)); else p = Math.Max(0.8, Math.Min(0.985, p + d));
                        double e = Walk(y, n, a, b, g, p, null);
                        if (e < best - 1e-12 * Math.Abs(best)) { best = e; alpha = a; beta = b; gamma = g; phi = p; better = true; }
                    }
                }
                if (!better) step /= 2;
            }
        }

        double[] Flat(double[] y, int n, out double[] s)
        {
            s = M > 1 ? Season(y, n, M, Times) : new[] { Times ? 1.0 : 0.0 };
            double[] z = new double[n];
            for (int t = 0; t < n; t++) z[t] = Times ? y[t] / s[t % s.Length] : y[t] - s[t % s.Length];
            return z;
        }

        static double Ses(double[] z, double a, out double level)
        {
            double l = z[0], sse = 0;
            for (int t = 1; t < z.Length; t++) { double e = z[t] - l; sse += e * e; l += a * e; }
            level = l;
            return sse;
        }

        void FitTheta(double[] y, int n)
        {
            double[] s, z = Flat(y, n, out s);
            double best = double.MaxValue, l;
            for (double a = 0.02; a < 1; a += 0.02) { double e = Ses(z, a, out l); if (e < best) { best = e; alpha = a; } }
        }

        public double[] Ahead(double[] y, int n, int steps)
        {
            double[] f = new double[steps];
            if (Last) { for (int h = 0; h < steps; h++) f[h] = y[n - M + h % M]; return f; }
            if (Grow)
            {
                int k = Math.Min(M, n - M);
                double now = 0, then = 0;
                for (int i = n - k; i < n; i++) { now += y[i]; then += y[i - M]; }
                double g = then > 0 ? Math.Max(0.4, Math.Min(2.5, now / then)) : 1;
                g = 1 + (g - 1) * 0.9;
                for (int h = 0; h < steps; h++) f[h] = (h < M ? y[n - M + h] : f[h - M]) * g;
                return f;
            }
            if (Drift) { double d = (y[n - 1] - y[0]) / Math.Max(1, n - 1); for (int h = 0; h < steps; h++) f[h] = y[n - 1] + d * (h + 1); return f; }
            if (Theta)
            {
                double[] s, z = Flat(y, n, out s);
                double l, mx = (n - 1) / 2.0, my = 0, sxy = 0, sxx = 0;
                Ses(z, alpha, out l);
                for (int t = 0; t < n; t++) my += z[t] / n;
                for (int t = 0; t < n; t++) { sxy += (t - mx) * (z[t] - my); sxx += (t - mx) * (t - mx); }
                double b = sxx > 0 ? sxy / sxx : 0;
                for (int h = 0; h < steps; h++) { double v = l + b / 2 * (h + (1 - Math.Pow(1 - alpha, n)) / alpha), q = s[(n + h) % s.Length]; f[h] = Times ? v * q : v + q; }
                return f;
            }
            Walk(y, n, alpha, beta, gamma, phi, f);
            return f;
        }
    }

    public static partial class Stats
    {
        public static Forecast Forecast(double[] y, int steps) { return Forecast(y, steps, 0); }

        public static Forecast Forecast(double[] y, int steps, int season)
        {
            Forecast f = new Forecast();
            steps = Math.Max(1, Math.Min(500, steps));
            int from = 0, to = y == null ? 0 : y.Length;
            while (from < to && !Fine(y[from])) from++;
            while (to > from && !Fine(y[to - 1])) to--;
            int n = to - from;
            if (n > 1200) { from = to - 1200; n = 1200; }
            f.Values = new double[steps]; f.Low = new double[steps]; f.High = new double[steps]; f.Likely = new double[steps]; f.Likeliest = new double[steps];
            if (n < 4)
            {
                for (int h = 0; h < steps; h++) f.Values[h] = f.Low[h] = f.High[h] = f.Likely[h] = f.Likeliest[h] = double.NaN;
                f.Says = "A forecast needs at least four values, and there are " + n + ".";
                return f;
            }
            double[] z = new double[n];
            int holes = 0;
            bool plus = true, zero = true;
            for (int i = 0; i < n; i++) { z[i] = y[from + i]; if (!Fine(z[i])) holes++; else { if (z[i] <= 0) plus = false; if (z[i] < 0) zero = false; } }
            if (holes > 0)
            {
                for (int i = 0; i < n; i++)
                {
                    if (Fine(z[i])) continue;
                    int k = i;
                    while (!Fine(z[k])) k++;
                    double a = z[i - 1], b = z[k];
                    for (int j = i; j < k; j++) z[j] = a + (b - a) * (j - i + 1) / (k - i + 1);
                }
                f.Notes.Add(holes + (holes == 1 ? " missing value was" : " missing values were") + " filled in between the neighbours.");
            }
            int m = season > 1 ? n >= 2 * season ? season : 1 : season == 1 ? 1 : 0;
            if (m == 0) { m = 1; double best = 0; foreach (int k in new[] { 12, 7, 4, 24, 52 }) { double r = Repeats(z, k); if (r > best) { best = r; m = k; } } }
            f.Season = m;
            f.Used = n;
            List<Smoother> all = new List<Smoother>();
            Smoother plain = new Smoother { Last = true, M = m };
            all.Add(plain);
            if (m > 1) { all.Add(new Smoother { Last = true }); if (plus) all.Add(new Smoother { Grow = true, M = m, Times = true }); }
            all.Add(new Smoother { Drift = true });
            all.Add(new Smoother { M = 1 });
            if (n >= 6) all.Add(new Smoother { Trend = true, Damped = true });
            if (n >= 8) all.Add(new Smoother { Theta = true });
            if (m > 1)
            {
                all.Add(new Smoother { M = m, Theta = true, Times = plus });
                all.Add(new Smoother { M = m, Times = plus });
                all.Add(new Smoother { M = m, Trend = true, Damped = true, Times = plus });
                if (plus) all.Add(new Smoother { M = m, Trend = true, Damped = true });
            }
            int least = m > 1 ? m + 3 : 4, reach = Math.Max(1, Math.Min(steps, Math.Max(1, (n - least) / 2))), folds = Math.Min(n - least - reach + 1, n > 400 ? 8 : 16);
            if (folds < 1) { reach = 1; folds = Math.Min(3, Math.Max(1, n - 3)); least = Math.Min(least, n - folds); }
            double[] miss = new double[all.Count];
            double[] known = new double[folds];
            double[][][] errors = new double[all.Count][][];
            for (int k = 0; k < all.Count; k++)
            {
                Smoother one = all[k];
                errors[k] = new double[folds][];
                double sum = 0, against = 0;
                int c = 0;
                Smoother set = null;
                for (int q = 0; q < folds; q++)
                {
                    int cut = n - reach - (folds - 1 - q);
                    if (one.M > 1 && cut < (one.Last ? one.M : one.Grow ? one.M + 3 : 2 * one.M) || cut < 3) continue;
                    if (set == null || n <= 240) { set = one.Copy(); set.Fit(z, cut); }
                    double[] g = set.Ahead(z, cut, reach);
                    errors[k][q] = new double[reach];
                    for (int h = 0; h < reach; h++) { double e = z[cut + h] - g[h]; errors[k][q][h] = e; sum += Math.Abs(e); }
                    if (k == 0) for (int h = 0; h < reach; h++) known[q] += Math.Abs(errors[0][q][h]);
                    against += known[q];
                    c++;
                }
                miss[k] = c < Math.Min(3, folds) ? double.MaxValue : (against > 0 ? sum / against : sum > 0 ? 10 : 0) * (one.Last ? 1 : 1.02);
            }
            int first = 0;
            for (int k = 1; k < all.Count; k++) if (miss[k] < miss[first]) first = k;
            int second = -1;
            for (int k = 0; k < all.Count; k++) if (k != first && miss[k] < miss[first] * 1.08 && (second < 0 || miss[k] < miss[second])) second = k;
            Smoother pick = all[first].Copy(), other = second < 0 ? null : all[second].Copy();
            pick.Fit(z, n);
            double[] v = pick.Ahead(z, n, steps), w = null;
            if (other != null) { other.Fit(z, n); w = other.Ahead(z, n, steps); }
            for (int h = 0; h < steps; h++) f.Values[h] = w == null ? v[h] : (v[h] + w[h]) / 2;
            double[] sq = new double[reach];
            int[] cnt = new int[reach];
            double abs = 0, size = 0, abs0 = 0;
            int got = 0, got0 = 0;
            for (int q = 0; q < folds; q++)
            {
                double[] e = errors[first][q], e2 = second < 0 ? null : errors[second][q], e0 = errors[0][q];
                int cut = n - reach - (folds - 1 - q);
                for (int h = 0; h < reach; h++)
                {
                    if (e0 != null) { abs0 += Math.Abs(e0[h]); got0++; }
                    if (e == null) continue;
                    double x = e2 == null ? e[h] : (e[h] + e2[h]) / 2;
                    sq[h] += x * x; cnt[h]++;
                    abs += Math.Abs(x); size += Math.Abs(z[cut + h]); got++;
                }
            }
            double s1 = 0, lx = 0, ly = 0, lxx = 0, lxy = 0;
            int pts = 0;
            for (int h = 0; h < reach; h++) if (cnt[h] > 0 && sq[h] > 0) { double a = Math.Log(h + 1), b = 0.5 * Math.Log(sq[h] / cnt[h]); lx += a; ly += b; lxx += a * a; lxy += a * b; pts++; }
            double pw = 0.5;
            if (pts >= 3) { double d = pts * lxx - lx * lx; if (d > 0) pw = Math.Max(0.15, Math.Min(0.8, (pts * lxy - lx * ly) / d)); }
            if (pts > 0) s1 = Math.Exp((ly - pw * lx) / pts) * 1.12;
            double df = Math.Max(2, folds + reach - 2), t95 = Chance.TAt(0.05, df), t80 = Chance.TAt(0.2, df);
            for (int h = 0; h < steps; h++)
            {
                double sd = s1 * Math.Pow(h + 1, pw), mid = f.Values[h];
                f.Low[h] = mid - t95 * sd; f.High[h] = mid + t95 * sd; f.Likely[h] = mid - t80 * sd; f.Likeliest[h] = mid + t80 * sd;
                if (zero) { f.Values[h] = Math.Max(0, mid); f.Low[h] = Math.Max(0, f.Low[h]); f.Likely[h] = Math.Max(0, f.Likely[h]); }
            }
            f.Error = got > 0 && size > 0 ? abs / size : double.NaN;
            f.Plain = got0 > 0 && size > 0 ? abs0 / got0 / (size / got) : double.NaN;
            f.Method = pick.Name + (other == null ? "" : ", averaged with " + other.Name);
            Func<double, string> pct = delegate(double x) { return (x * 100).ToString(x < 0.1 ? "0.0" : "0", CultureInfo.InvariantCulture) + " %"; };
            f.Says = "Forecast from " + n + " values with " + f.Method + "." + (double.IsNaN(f.Error) ? "" : " Tried on the past (" + folds + (folds == 1 ? " time" : " times") + ", up to " + reach + (reach == 1 ? " step" : " steps") + " ahead) it was off by " + pct(f.Error) + " on average" + (first == 0 || double.IsNaN(f.Plain) ? "." : ", and simply repeating " + (m > 1 ? "the last season" : "the last value") + " by " + pct(f.Plain) + "."));
            if (n < 12) f.Notes.Add("With only " + n + " values the forecast is a rough guess.");
            if (season > 1 && n < 2 * season) f.Notes.Add("A yearly pattern can't be seen yet: that takes two full rounds (" + 2 * season + " values).");
            if (steps > n / 2) f.Notes.Add("The forecast reaches far ahead for so little past. The first " + Math.Max(1, n / 3) + " steps are the ones to rely on.");
            if (f.Error > 0.3) f.Notes.Add("The values jump a lot, so take the range seriously, not the line.");
            return f;
        }

        static bool Fine(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        static double Repeats(double[] y, int m)
        {
            int n = y.Length;
            if (m < 2 || n < 2 * m || n < m + 5) return 0;
            double[] d = new double[n];
            Fit line = Linear(Range(n), y);
            for (int i = 0; i < n; i++) d[i] = y[i] - line.Predict(i);
            double mean = Mean(d), v = 0;
            foreach (double x in d) v += (x - mean) * (x - mean);
            if (v == 0) return 0;
            double before = 0, at = 0;
            for (int k = 1; k <= m; k++)
            {
                double c = 0;
                for (int i = k; i < n; i++) c += (d[i] - mean) * (d[i - k] - mean);
                c /= v;
                if (k < m) before += c * c; else at = c;
            }
            return at - Math.Min(0.45, 1.28 * Math.Sqrt((1 + 2 * before) / n)) > 0 ? at : 0;
        }

        static double[] Range(int n) { double[] x = new double[n]; for (int i = 0; i < n; i++) x[i] = i; return x; }

        public static Outcome Trend(double[] y)
        {
            double[] c = Clean(y);
            int n = c.Length;
            Outcome o = new Outcome { Test = "Mann-Kendall trend test" };
            if (n < 4) { o.Says = "A trend needs at least four values."; return o; }
            double s = 0;
            List<double> slopes = new List<double>();
            for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) { s += Math.Sign(c[j] - c[i]); if (n <= 800) slopes.Add((c[j] - c[i]) / (j - i)); }
            Dictionary<double, int> same = new Dictionary<double, int>();
            foreach (double v in c) { int k; same.TryGetValue(v, out k); same[v] = k + 1; }
            double var = n * (n - 1.0) * (2.0 * n + 5);
            foreach (int k in same.Values) var -= k * (k - 1.0) * (2.0 * k + 5);
            var /= 18;
            o.Statistic = var <= 0 ? 0 : (s - Math.Sign(s)) / Math.Sqrt(var);
            o.P = var <= 0 ? 1 : Chance.NormalP(o.Statistic);
            o.Difference = n <= 800 ? Median(slopes.ToArray()) : Linear(Range(n), c).Slope;
            o.Effect = s / (n * (n - 1.0) / 2);
            double mid = Median(c);
            o.Says = o.Real ? "There is a real trend " + (o.Difference > 0 ? "up" : "down") + ": typically " + (o.Difference > 0 ? "+" : "") + N(o.Difference) + " per step" + (mid > 0 ? " (" + (o.Difference / mid * 100).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + " % of the middle value)" : "") + ", " + Chance.Say(o.P) + "." : "No trend that chance couldn't explain (" + Chance.Say(o.P) + ").";
            return o;
        }

        public static Table Outliers(Table t, string column)
        {
            double[] v = t.Numbers(column);
            double q1 = Percentile(v, 25), q3 = Percentile(v, 75), w = q3 - q1, mid = Median(v);
            Table r = new Table(t.Columns);
            r.Name = t.Name;
            for (int i = 0; i < v.Length; i++) if (Fine(v[i]) && w > 0 && (v[i] < q1 - 3 * w || v[i] > q3 + 3 * w)) r.Rows.Add(t.Rows[i]);
            return r;
        }

        public static Table Regress(double[] y, string[] names, params double[][] xs)
        {
            int k = xs.Length + 1, n = 0;
            List<double[]> rows = new List<double[]>();
            List<double> ys = new List<double>();
            for (int i = 0; i < y.Length; i++)
            {
                bool ok = Fine(y[i]);
                foreach (double[] x in xs) if (i >= x.Length || !Fine(x[i])) ok = false;
                if (!ok) continue;
                double[] r = new double[k];
                r[0] = 1;
                for (int j = 1; j < k; j++) r[j] = xs[j - 1][i];
                rows.Add(r);
                ys.Add(y[i]);
            }
            n = rows.Count;
            if (n <= k) throw new ArgumentException("Too few complete rows (" + n + ") for " + xs.Length + " influences.");
            double[,] a = new double[k, k];
            double[] b = new double[k];
            for (int i = 0; i < n; i++) for (int p = 0; p < k; p++) { b[p] += rows[i][p] * ys[i]; for (int q = 0; q < k; q++) a[p, q] += rows[i][p] * rows[i][q]; }
            double[] beta = Solve(a, b);
            double res = 0, tot = 0, mean = Mean(ys.ToArray());
            for (int i = 0; i < n; i++) { double f = 0; for (int p = 0; p < k; p++) f += beta[p] * rows[i][p]; res += (ys[i] - f) * (ys[i] - f); tot += (ys[i] - mean) * (ys[i] - mean); }
            double s2 = res / (n - k), r2 = tot > 0 ? 1 - res / tot : double.NaN;
            Table t = new Table("influence", "effect", "from", "to", "p");
            t.Name = "R2 = " + r2.ToString("0.000", CultureInfo.InvariantCulture) + ", " + n + " rows";
            double crit = Chance.TAt(0.05, n - k);
            for (int p = 0; p < k; p++)
            {
                double[] unit = new double[k];
                unit[p] = 1;
                double se = Math.Sqrt(Math.Max(0, Solve(a, unit)[p] * s2));
                t.Add(p == 0 ? "(start value)" : names != null && p - 1 < names.Length ? names[p - 1] : "x" + p, beta[p], beta[p] - crit * se, beta[p] + crit * se, se > 0 ? Chance.TP(beta[p] / se, n - k) : 0);
            }
            return t;
        }
    }
}
