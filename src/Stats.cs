using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MinGent.Workspace
{
    public sealed class Fit
    {
        public double[] Coefficients = new double[0];
        public double R2 = double.NaN;
        public int Points;

        public double Slope { get { return Coefficients.Length > 1 ? Coefficients[1] : double.NaN; } }
        public double Intercept { get { return Coefficients.Length > 0 ? Coefficients[0] : double.NaN; } }

        public double Predict(double x)
        {
            double y = 0, p = 1;
            foreach (double c in Coefficients) { y += c * p; p *= x; }
            return y;
        }

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder("y = ");
            for (int i = Coefficients.Length - 1; i >= 0; i--)
            {
                double c = Coefficients[i];
                if (i < Coefficients.Length - 1) sb.Append(c < 0 ? " - " : " + ");
                else if (c < 0) sb.Append('-');
                sb.Append(Math.Abs(c).ToString("G6", CultureInfo.InvariantCulture));
                if (i >= 1) sb.Append('x');
                if (i >= 2) sb.Append('^').Append(i);
            }
            return sb.Append("  (R² = ").Append(R2.ToString("F4", CultureInfo.InvariantCulture)).Append(", ").Append(Points).Append(" points)").ToString();
        }
    }

    public static partial class Stats
    {
        static double[] Clean(double[] x)
        {
            List<double> l = new List<double>();
            if (x != null) foreach (double v in x) if (!double.IsNaN(v) && !double.IsInfinity(v)) l.Add(v);
            return l.ToArray();
        }

        static void Pairs(double[] x, double[] y, out double[] a, out double[] b)
        {
            List<double> la = new List<double>(), lb = new List<double>();
            int n = Math.Min(x == null ? 0 : x.Length, y == null ? 0 : y.Length);
            for (int i = 0; i < n; i++)
                if (!double.IsNaN(x[i]) && !double.IsNaN(y[i]) && !double.IsInfinity(x[i]) && !double.IsInfinity(y[i])) { la.Add(x[i]); lb.Add(y[i]); }
            a = la.ToArray();
            b = lb.ToArray();
        }

        public static int Count(double[] x) { return Clean(x).Length; }

        public static double Sum(double[] x) { double s = 0; foreach (double v in Clean(x)) s += v; return s; }

        public static double Mean(double[] x) { double[] c = Clean(x); return c.Length == 0 ? double.NaN : Sum(c) / c.Length; }

        public static double Min(double[] x) { double[] c = Clean(x); if (c.Length == 0) return double.NaN; double m = c[0]; foreach (double v in c) if (v < m) m = v; return m; }

        public static double Max(double[] x) { double[] c = Clean(x); if (c.Length == 0) return double.NaN; double m = c[0]; foreach (double v in c) if (v > m) m = v; return m; }

        public static double Median(double[] x) { return Percentile(x, 50); }

        public static double Percentile(double[] x, double p)
        {
            double[] c = Clean(x);
            if (c.Length == 0) return double.NaN;
            Array.Sort(c);
            p = Math.Max(0, Math.Min(100, p));
            double pos = (c.Length - 1) * p / 100.0;
            int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
            return c[lo] + (c[hi] - c[lo]) * (pos - lo);
        }

        public static double VariancePop(double[] x)
        {
            double[] c = Clean(x);
            if (c.Length == 0) return double.NaN;
            double m = Mean(c), s = 0;
            foreach (double v in c) s += (v - m) * (v - m);
            return s / c.Length;
        }

        public static double Variance(double[] x)
        {
            double[] c = Clean(x);
            if (c.Length < 2) return double.NaN;
            return VariancePop(c) * c.Length / (c.Length - 1);
        }

        public static double StdDev(double[] x) { return Math.Sqrt(Variance(x)); }

        public static double StdDevPop(double[] x) { return Math.Sqrt(VariancePop(x)); }

        public static double Mode(double[] x)
        {
            double[] c = Clean(x);
            if (c.Length == 0) return double.NaN;
            Dictionary<double, int> n = new Dictionary<double, int>();
            double best = c[0];
            int most = 0;
            foreach (double v in c)
            {
                int k;
                n.TryGetValue(v, out k);
                n[v] = ++k;
                if (k > most || (k == most && v < best)) { most = k; best = v; }
            }
            return best;
        }

        public static double Covariance(double[] x, double[] y)
        {
            double[] a, b;
            Pairs(x, y, out a, out b);
            if (a.Length < 2) return double.NaN;
            double ma = Mean(a), mb = Mean(b), s = 0;
            for (int i = 0; i < a.Length; i++) s += (a[i] - ma) * (b[i] - mb);
            return s / (a.Length - 1);
        }

        public static double Correlation(double[] x, double[] y)
        {
            double[] a, b;
            Pairs(x, y, out a, out b);
            if (a.Length < 2) return double.NaN;
            double sa = StdDev(a), sb = StdDev(b);
            return sa == 0 || sb == 0 ? double.NaN : Covariance(a, b) / (sa * sb);
        }

        public static double Spearman(double[] x, double[] y)
        {
            double[] a, b;
            Pairs(x, y, out a, out b);
            return Correlation(Ranks(a), Ranks(b));
        }

        public static double[] Ranks(double[] x)
        {
            int n = x.Length;
            int[] idx = new int[n];
            for (int i = 0; i < n; i++) idx[i] = i;
            Array.Sort(idx, delegate(int i, int j) { return x[i].CompareTo(x[j]); });
            double[] r = new double[n];
            for (int i = 0; i < n; )
            {
                int j = i;
                while (j + 1 < n && x[idx[j + 1]] == x[idx[i]]) j++;
                double avg = (i + j) / 2.0 + 1;
                for (int k = i; k <= j; k++) r[idx[k]] = avg;
                i = j + 1;
            }
            return r;
        }

        public static Fit Linear(double[] x, double[] y) { return Poly(x, y, 1); }

        public static Fit Poly(double[] x, double[] y, int degree)
        {
            double[] a, b;
            Pairs(x, y, out a, out b);
            Fit f = new Fit();
            f.Points = a.Length;
            degree = Math.Max(0, Math.Min(10, degree));
            if (a.Length <= degree) { f.Coefficients = new double[degree + 1]; for (int i = 0; i <= degree; i++) f.Coefficients[i] = double.NaN; return f; }
            int m = degree + 1;
            double[,] ata = new double[m, m];
            double[] atb = new double[m];
            for (int i = 0; i < a.Length; i++)
            {
                double[] pw = new double[2 * m];
                pw[0] = 1;
                for (int k = 1; k < pw.Length; k++) pw[k] = pw[k - 1] * a[i];
                for (int r = 0; r < m; r++)
                {
                    atb[r] += pw[r] * b[i];
                    for (int c = 0; c < m; c++) ata[r, c] += pw[r + c];
                }
            }
            f.Coefficients = Solve(ata, atb);
            double mean = Mean(b), ssTot = 0, ssRes = 0;
            for (int i = 0; i < a.Length; i++) { double e = b[i] - f.Predict(a[i]); ssRes += e * e; ssTot += (b[i] - mean) * (b[i] - mean); }
            f.R2 = ssTot == 0 ? (ssRes == 0 ? 1 : 0) : 1 - ssRes / ssTot;
            return f;
        }

        public static double[] Solve(double[,] a, double[] b)
        {
            int n = b.Length;
            double[,] m = (double[,])a.Clone();
            double[] v = (double[])b.Clone();
            for (int col = 0; col < n; col++)
            {
                int piv = col;
                for (int r = col + 1; r < n; r++) if (Math.Abs(m[r, col]) > Math.Abs(m[piv, col])) piv = r;
                if (Math.Abs(m[piv, col]) < 1e-300) throw new ArithmeticException("The system has no single solution (the matrix is singular).");
                if (piv != col)
                {
                    for (int c = 0; c < n; c++) { double t = m[col, c]; m[col, c] = m[piv, c]; m[piv, c] = t; }
                    double tv = v[col]; v[col] = v[piv]; v[piv] = tv;
                }
                for (int r = 0; r < n; r++)
                {
                    if (r == col) continue;
                    double f = m[r, col] / m[col, col];
                    if (f == 0) continue;
                    for (int c = col; c < n; c++) m[r, c] -= f * m[col, c];
                    v[r] -= f * v[col];
                }
            }
            double[] x = new double[n];
            for (int i = 0; i < n; i++) x[i] = v[i] / m[i, i];
            return x;
        }

        public static double[] MovingAverage(double[] x, int window)
        {
            double[] r = new double[x.Length];
            window = Math.Max(1, window);
            for (int i = 0; i < x.Length; i++)
            {
                if (i + 1 < window) { r[i] = double.NaN; continue; }
                double s = 0;
                int n = 0;
                for (int k = i - window + 1; k <= i; k++) if (!double.IsNaN(x[k])) { s += x[k]; n++; }
                r[i] = n == 0 ? double.NaN : s / n;
            }
            return r;
        }

        public static double[] Change(double[] x)
        {
            double[] r = new double[x.Length];
            for (int i = 0; i < x.Length; i++) r[i] = i == 0 || x[i - 1] == 0 ? double.NaN : (x[i] - x[i - 1]) / Math.Abs(x[i - 1]);
            return r;
        }

        public static Table Histogram(double[] x, int bins)
        {
            double[] c = Clean(x);
            Table t = new Table("from", "to", "count");
            if (c.Length == 0) return t;
            if (bins <= 0) bins = Math.Max(1, (int)Math.Ceiling(Math.Log(c.Length, 2) + 1));
            double lo = Min(c), hi = Max(c);
            if (hi == lo) hi = lo + 1;
            double w = (hi - lo) / bins;
            long[] n = new long[bins];
            foreach (double v in c) n[Math.Min(bins - 1, (int)((v - lo) / w))]++;
            for (int i = 0; i < bins; i++) t.Add(lo + i * w, lo + (i + 1) * w, n[i]);
            return t;
        }

        public static Table Describe(Table t)
        {
            Table d = new Table("column", "count", "mean", "std", "min", "p25", "median", "p75", "max");
            for (int c = 0; c < t.Columns.Length; c++)
            {
                double[] v = new double[t.Rows.Count];
                int numeric = 0, filled = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    object o = t.Rows[i][c];
                    if (o != null) filled++;
                    v[i] = o is double || o is long ? Table.Num(o) : double.NaN;
                    if (!double.IsNaN(v[i])) numeric++;
                }
                if (numeric == 0 || numeric < filled) continue;
                d.Add(t.Columns[c], (long)numeric, Mean(v), StdDev(v), Min(v), Percentile(v, 25), Median(v), Percentile(v, 75), Max(v));
            }
            return d;
        }
    }
}
