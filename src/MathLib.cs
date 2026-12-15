using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace MinGent.Workspace
{
    public sealed class Matrix
    {
        public readonly int Rows, Cols;
        readonly double[] a;

        public Matrix(int rows, int cols)
        {
            if (rows <= 0 || cols <= 0) throw new ArgumentException("a matrix needs at least one row and one column");
            Rows = rows; Cols = cols;
            a = new double[rows * cols];
        }

        public Matrix(double[,] v) : this(v.GetLength(0), v.GetLength(1))
        {
            for (int i = 0; i < Rows; i++) for (int j = 0; j < Cols; j++) a[i * Cols + j] = v[i, j];
        }

        public static Matrix FromRows(params double[][] rows)
        {
            Matrix m = new Matrix(rows.Length, rows[0].Length);
            for (int i = 0; i < m.Rows; i++)
            {
                if (rows[i].Length != m.Cols) throw new ArgumentException("all rows need the same length");
                for (int j = 0; j < m.Cols; j++) m[i, j] = rows[i][j];
            }
            return m;
        }

        public static Matrix Column(params double[] v)
        {
            Matrix m = new Matrix(v.Length, 1);
            for (int i = 0; i < v.Length; i++) m[i, 0] = v[i];
            return m;
        }

        public static Matrix Identity(int n)
        {
            Matrix m = new Matrix(n, n);
            for (int i = 0; i < n; i++) m[i, i] = 1;
            return m;
        }

        public double this[int i, int j] { get { return a[i * Cols + j]; } set { a[i * Cols + j] = value; } }

        public Matrix Clone() { Matrix m = new Matrix(Rows, Cols); Array.Copy(a, m.a, a.Length); return m; }

        public double[] Row(int i) { double[] r = new double[Cols]; Array.Copy(a, i * Cols, r, 0, Cols); return r; }

        public double[] Col(int j) { double[] r = new double[Rows]; for (int i = 0; i < Rows; i++) r[i] = this[i, j]; return r; }

        public double[,] ToArray() { double[,] r = new double[Rows, Cols]; for (int i = 0; i < Rows; i++) for (int j = 0; j < Cols; j++) r[i, j] = this[i, j]; return r; }

        public Matrix Transpose()
        {
            Matrix t = new Matrix(Cols, Rows);
            for (int i = 0; i < Rows; i++) for (int j = 0; j < Cols; j++) t[j, i] = this[i, j];
            return t;
        }

        public static Matrix operator +(Matrix x, Matrix y) { Same(x, y); Matrix r = x.Clone(); for (int i = 0; i < r.a.Length; i++) r.a[i] += y.a[i]; return r; }
        public static Matrix operator -(Matrix x, Matrix y) { Same(x, y); Matrix r = x.Clone(); for (int i = 0; i < r.a.Length; i++) r.a[i] -= y.a[i]; return r; }
        public static Matrix operator *(double k, Matrix x) { Matrix r = x.Clone(); for (int i = 0; i < r.a.Length; i++) r.a[i] *= k; return r; }
        public static Matrix operator *(Matrix x, double k) { return k * x; }

        public static Matrix operator *(Matrix x, Matrix y)
        {
            if (x.Cols != y.Rows) throw new ArgumentException("can't multiply a " + x.Rows + "x" + x.Cols + " matrix by a " + y.Rows + "x" + y.Cols + " one");
            Matrix r = new Matrix(x.Rows, y.Cols);
            for (int i = 0; i < x.Rows; i++)
                for (int k = 0; k < x.Cols; k++)
                {
                    double v = x[i, k];
                    if (v == 0) continue;
                    for (int j = 0; j < y.Cols; j++) r.a[i * r.Cols + j] += v * y.a[k * y.Cols + j];
                }
            return r;
        }

        public static double[] operator *(Matrix x, double[] v)
        {
            if (x.Cols != v.Length) throw new ArgumentException("the vector needs " + x.Cols + " values");
            double[] r = new double[x.Rows];
            for (int i = 0; i < x.Rows; i++) { double s = 0; for (int j = 0; j < x.Cols; j++) s += x[i, j] * v[j]; r[i] = s; }
            return r;
        }

        static void Same(Matrix x, Matrix y) { if (x.Rows != y.Rows || x.Cols != y.Cols) throw new ArgumentException("the matrices need the same size"); }

        void Square() { if (Rows != Cols) throw new InvalidOperationException("this needs a square matrix"); }

        bool Lu(out Matrix lu, out int[] perm, out int sign)
        {
            Square();
            int n = Rows;
            lu = Clone();
            perm = new int[n];
            sign = 1;
            for (int i = 0; i < n; i++) perm[i] = i;
            double scale = 0;
            foreach (double v in a) scale = Math.Max(scale, Math.Abs(v));
            double tiny = Math.Max(scale, 1e-300) * n * 1e-14;
            bool ok = true;
            for (int k = 0; k < n; k++)
            {
                int p = k;
                double best = Math.Abs(lu[k, k]);
                for (int i = k + 1; i < n; i++) if (Math.Abs(lu[i, k]) > best) { best = Math.Abs(lu[i, k]); p = i; }
                if (best <= tiny) { ok = false; continue; }
                if (p != k)
                {
                    for (int j = 0; j < n; j++) { double t = lu[k, j]; lu[k, j] = lu[p, j]; lu[p, j] = t; }
                    int tp = perm[k]; perm[k] = perm[p]; perm[p] = tp;
                    sign = -sign;
                }
                for (int i = k + 1; i < n; i++)
                {
                    double f = lu[i, k] / lu[k, k];
                    lu[i, k] = f;
                    if (f == 0) continue;
                    for (int j = k + 1; j < n; j++) lu[i, j] -= f * lu[k, j];
                }
            }
            return ok;
        }

        public double Determinant
        {
            get
            {
                Matrix lu;
                int[] p;
                int s;
                Lu(out lu, out p, out s);
                double d = s;
                for (int i = 0; i < Rows; i++) d *= lu[i, i];
                return d;
            }
        }

        public double Trace { get { Square(); double t = 0; for (int i = 0; i < Rows; i++) t += this[i, i]; return t; } }

        public double[] Solve(double[] b)
        {
            Matrix lu;
            int[] p;
            int s;
            if (b.Length != Rows) throw new ArgumentException("b needs " + Rows + " values");
            if (!Lu(out lu, out p, out s)) throw new InvalidOperationException("the matrix is singular (no single solution); try LeastSquares");
            int n = Rows;
            double[] x = new double[n];
            for (int i = 0; i < n; i++) { double v = b[p[i]]; for (int j = 0; j < i; j++) v -= lu[i, j] * x[j]; x[i] = v; }
            for (int i = n - 1; i >= 0; i--) { double v = x[i]; for (int j = i + 1; j < n; j++) v -= lu[i, j] * x[j]; x[i] = v / lu[i, i]; }
            return x;
        }

        public Matrix Solve(Matrix b)
        {
            Matrix r = new Matrix(Rows, b.Cols);
            for (int j = 0; j < b.Cols; j++)
            {
                double[] x = Solve(b.Col(j));
                for (int i = 0; i < Rows; i++) r[i, j] = x[i];
            }
            return r;
        }

        public Matrix Inverse() { return Solve(Identity(Rows)); }

        public double[] LeastSquares(double[] b)
        {
            if (b.Length != Rows) throw new ArgumentException("b needs " + Rows + " values");
            Svd s = Decompose();
            double[] utb = new double[s.S.Length];
            for (int k = 0; k < s.S.Length; k++) { double v = 0; for (int i = 0; i < Rows; i++) v += s.U[i, k] * b[i]; utb[k] = v; }
            double tol = s.S.Length > 0 ? s.S[0] * Math.Max(Rows, Cols) * 1e-13 : 0;
            double[] x = new double[Cols];
            for (int k = 0; k < s.S.Length; k++)
            {
                if (s.S[k] <= tol) continue;
                double c = utb[k] / s.S[k];
                for (int j = 0; j < Cols; j++) x[j] += s.V[j, k] * c;
            }
            return x;
        }

        public int Rank
        {
            get
            {
                Svd s = Decompose();
                double tol = s.S.Length > 0 ? s.S[0] * Math.Max(Rows, Cols) * 1e-13 : 0;
                int r = 0;
                foreach (double v in s.S) if (v > tol) r++;
                return r;
            }
        }

        public Matrix PseudoInverse()
        {
            Svd s = Decompose();
            double tol = s.S.Length > 0 ? s.S[0] * Math.Max(Rows, Cols) * 1e-13 : 0;
            Matrix r = new Matrix(Cols, Rows);
            for (int k = 0; k < s.S.Length; k++)
            {
                if (s.S[k] <= tol) continue;
                for (int i = 0; i < Cols; i++)
                    for (int j = 0; j < Rows; j++) r[i, j] += s.V[i, k] * s.U[j, k] / s.S[k];
            }
            return r;
        }

        public sealed class Svd
        {
            public Matrix U, V;
            public double[] S;
        }

        public Svd Decompose()
        {
            bool tall = Rows >= Cols;
            Matrix w = tall ? Clone() : Transpose();
            int m = w.Rows, n = w.Cols;
            Matrix v = Identity(n);
            for (int sweep = 0; sweep < 80; sweep++)
            {
                double off = 0;
                for (int p = 0; p < n - 1; p++)
                    for (int q = p + 1; q < n; q++)
                    {
                        double alpha = 0, beta = 0, gamma = 0;
                        for (int i = 0; i < m; i++) { double x = w[i, p], y = w[i, q]; alpha += x * x; beta += y * y; gamma += x * y; }
                        if (gamma == 0) continue;
                        off = Math.Max(off, Math.Abs(gamma) / Math.Sqrt(alpha * beta));
                        double zeta = (beta - alpha) / (2 * gamma);
                        double t = Math.Sign(zeta) / (Math.Abs(zeta) + Math.Sqrt(1 + zeta * zeta));
                        if (zeta == 0) t = 1;
                        double c = 1 / Math.Sqrt(1 + t * t), s = c * t;
                        for (int i = 0; i < m; i++) { double x = w[i, p], y = w[i, q]; w[i, p] = c * x - s * y; w[i, q] = s * x + c * y; }
                        for (int i = 0; i < n; i++) { double x = v[i, p], y = v[i, q]; v[i, p] = c * x - s * y; v[i, q] = s * x + c * y; }
                    }
                if (off < 1e-15) break;
            }
            double[] sv = new double[n];
            int[] order = new int[n];
            for (int j = 0; j < n; j++) { double s2 = 0; for (int i = 0; i < m; i++) s2 += w[i, j] * w[i, j]; sv[j] = Math.Sqrt(s2); order[j] = j; }
            Array.Sort(order, delegate(int x, int y) { return sv[y].CompareTo(sv[x]); });
            Matrix u = new Matrix(m, n), vv = new Matrix(n, n);
            double[] ss = new double[n];
            for (int k = 0; k < n; k++)
            {
                int j = order[k];
                ss[k] = sv[j];
                for (int i = 0; i < m; i++) u[i, k] = sv[j] > 0 ? w[i, j] / sv[j] : 0;
                for (int i = 0; i < n; i++) vv[i, k] = v[i, j];
            }
            Svd r = new Svd();
            if (tall) { r.U = u; r.V = vv; }
            else { r.U = vv; r.V = u; }
            r.S = ss;
            return r;
        }

        public sealed class EigenResult
        {
            public Complex[] Values;
            public Matrix Vectors;
        }

        public bool IsSymmetric
        {
            get
            {
                if (Rows != Cols) return false;
                double scale = 0;
                foreach (double v in a) scale = Math.Max(scale, Math.Abs(v));
                for (int i = 0; i < Rows; i++) for (int j = i + 1; j < Cols; j++) if (Math.Abs(this[i, j] - this[j, i]) > 1e-12 * Math.Max(1, scale)) return false;
                return true;
            }
        }

        public EigenResult Eigen()
        {
            Square();
            EigenResult r = new EigenResult();
            if (IsSymmetric)
            {
                int n = Rows;
                Matrix m = Clone(), v = Identity(n);
                for (int sweep = 0; sweep < 100; sweep++)
                {
                    double off = 0;
                    for (int p = 0; p < n; p++) for (int q = p + 1; q < n; q++) off += m[p, q] * m[p, q];
                    if (off < 1e-30) break;
                    for (int p = 0; p < n - 1; p++)
                        for (int q = p + 1; q < n; q++)
                        {
                            if (Math.Abs(m[p, q]) < 1e-300) continue;
                            double theta = (m[q, q] - m[p, p]) / (2 * m[p, q]);
                            double t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                            if (theta == 0) t = 1;
                            double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                            for (int k = 0; k < n; k++) { double x = m[k, p], y = m[k, q]; m[k, p] = c * x - s * y; m[k, q] = s * x + c * y; }
                            for (int k = 0; k < n; k++) { double x = m[p, k], y = m[q, k]; m[p, k] = c * x - s * y; m[q, k] = s * x + c * y; }
                            for (int k = 0; k < n; k++) { double x = v[k, p], y = v[k, q]; v[k, p] = c * x - s * y; v[k, q] = s * x + c * y; }
                        }
                }
                int[] order = new int[n];
                for (int i = 0; i < n; i++) order[i] = i;
                Array.Sort(order, delegate(int x, int y) { return m[y, y].CompareTo(m[x, x]); });
                r.Values = new Complex[n];
                r.Vectors = new Matrix(n, n);
                for (int k = 0; k < n; k++)
                {
                    r.Values[k] = m[order[k], order[k]];
                    for (int i = 0; i < n; i++) r.Vectors[i, k] = v[i, order[k]];
                }
                return r;
            }
            r.Values = HessenbergQr(Clone());
            return r;
        }

        static Complex[] HessenbergQr(Matrix h)
        {
            int n = h.Rows;
            for (int m = 1; m < n - 1; m++)
            {
                int p = m;
                double best = 0;
                for (int i = m; i < n; i++) if (Math.Abs(h[i, m - 1]) > best) { best = Math.Abs(h[i, m - 1]); p = i; }
                if (best == 0) continue;
                if (p != m)
                {
                    for (int j = m - 1; j < n; j++) { double t = h[p, j]; h[p, j] = h[m, j]; h[m, j] = t; }
                    for (int i = 0; i < n; i++) { double t = h[i, p]; h[i, p] = h[i, m]; h[i, m] = t; }
                }
                for (int i = m + 1; i < n; i++)
                {
                    double y = h[i, m - 1];
                    if (y == 0) continue;
                    y /= h[m, m - 1];
                    h[i, m - 1] = 0;
                    for (int j = m; j < n; j++) h[i, j] -= y * h[m, j];
                    for (int j = 0; j < n; j++) h[j, m] += y * h[j, i];
                }
            }
            Complex[] w = new Complex[n];
            int nn = n - 1, its = 0;
            double anorm = 0;
            for (int i = 0; i < n; i++) for (int j = Math.Max(i - 1, 0); j < n; j++) anorm += Math.Abs(h[i, j]);
            double t2 = 0;
            while (nn >= 0)
            {
                int l;
                do
                {
                    for (l = nn; l >= 1; l--)
                    {
                        double s = Math.Abs(h[l - 1, l - 1]) + Math.Abs(h[l, l]);
                        if (s == 0) s = anorm;
                        if (Math.Abs(h[l, l - 1]) + s == s) { h[l, l - 1] = 0; break; }
                    }
                    double x = h[nn, nn];
                    if (l == nn) { w[nn--] = x + t2; }
                    else
                    {
                        double y = h[nn - 1, nn - 1], ww = h[nn, nn - 1] * h[nn - 1, nn];
                        if (l == nn - 1)
                        {
                            double p = 0.5 * (y - x), q = p * p + ww, z = Math.Sqrt(Math.Abs(q));
                            x += t2;
                            if (q >= 0)
                            {
                                z = p + (p >= 0 ? Math.Abs(z) : -Math.Abs(z));
                                w[nn - 1] = w[nn] = x + z;
                                if (z != 0) w[nn] = x - ww / z;
                            }
                            else
                            {
                                w[nn - 1] = new Complex(x + p, z);
                                w[nn] = new Complex(x + p, -z);
                            }
                            nn -= 2;
                        }
                        else
                        {
                            if (its == 60) throw new InvalidOperationException("the eigenvalue search did not converge");
                            double p, q, r, z;
                            if (its == 10 || its == 20)
                            {
                                t2 += x;
                                for (int i = 0; i <= nn; i++) h[i, i] -= x;
                                double s = Math.Abs(h[nn, nn - 1]) + Math.Abs(h[nn - 1, nn - 2]);
                                y = x = 0.75 * s;
                                ww = -0.4375 * s * s;
                            }
                            ++its;
                            int m;
                            for (m = nn - 2; m >= l; m--)
                            {
                                z = h[m, m];
                                r = x - z;
                                double s = y - z;
                                p = (r * s - ww) / h[m + 1, m] + h[m, m + 1];
                                q = h[m + 1, m + 1] - z - r - s;
                                r = h[m + 2, m + 1];
                                s = Math.Abs(p) + Math.Abs(q) + Math.Abs(r);
                                p /= s; q /= s; r /= s;
                                if (m == l) break;
                                double u = Math.Abs(h[m, m - 1]) * (Math.Abs(q) + Math.Abs(r));
                                double v = Math.Abs(p) * (Math.Abs(h[m - 1, m - 1]) + Math.Abs(z) + Math.Abs(h[m + 1, m + 1]));
                                if (u + v == v) break;
                            }
                            for (int i = m; i < nn - 1; i++)
                            {
                                h[i + 2, i] = 0;
                                if (i != m) h[i + 2, i - 1] = 0;
                            }
                            for (int k = m; k <= nn - 1; k++)
                            {
                                z = h[k, k];
                                r = x - z;
                                double s0 = y - z;
                                p = (r * s0 - ww) / h[k + 1, k] + h[k, k + 1];
                                q = h[k + 1, k + 1] - z - r - s0;
                                r = k != nn - 1 ? h[k + 2, k + 1] : 0;
                                if (k != m)
                                {
                                    p = h[k, k - 1];
                                    q = h[k + 1, k - 1];
                                    r = k != nn - 1 ? h[k + 2, k - 1] : 0;
                                    x = Math.Abs(p) + Math.Abs(q) + Math.Abs(r);
                                    if (x != 0) { p /= x; q /= x; r /= x; }
                                }
                                double sq = Math.Sqrt(p * p + q * q + r * r);
                                double s = p >= 0 ? sq : -sq;
                                if (s != 0)
                                {
                                    if (k == m) { if (l != m) h[k, k - 1] = -h[k, k - 1]; }
                                    else h[k, k - 1] = -s * x;
                                    p += s;
                                    x = p / s; y = q / s; z = r / s; q /= p; r /= p;
                                    for (int j = k; j <= nn; j++)
                                    {
                                        p = h[k, j] + q * h[k + 1, j];
                                        if (k != nn - 1) { p += r * h[k + 2, j]; h[k + 2, j] -= p * z; }
                                        h[k + 1, j] -= p * y;
                                        h[k, j] -= p * x;
                                    }
                                    int mmin = nn < k + 3 ? nn : k + 3;
                                    for (int i = l; i <= mmin; i++)
                                    {
                                        p = x * h[i, k] + y * h[i, k + 1];
                                        if (k != nn - 1) { p += z * h[i, k + 2]; h[i, k + 2] -= p * r; }
                                        h[i, k + 1] -= p * q;
                                        h[i, k] -= p;
                                    }
                                }
                            }
                        }
                    }
                } while (l < nn - 1);
            }
            Array.Sort(w, delegate(Complex x, Complex y) { int c = y.Real.CompareTo(x.Real); return c != 0 ? c : y.Imaginary.CompareTo(x.Imaginary); });
            return w;
        }

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            string[] cells = new string[Rows * Cols];
            int width = 1;
            for (int i = 0; i < cells.Length; i++) { cells[i] = Num.Format(a[i]); width = Math.Max(width, cells[i].Length); }
            for (int i = 0; i < Rows; i++)
            {
                sb.Append(i == 0 ? "[ " : "  ");
                for (int j = 0; j < Cols; j++) sb.Append(cells[i * Cols + j].PadLeft(width)).Append(j < Cols - 1 ? "  " : "");
                sb.Append(i == Rows - 1 ? " ]" : "\n");
            }
            return sb.ToString();
        }
    }

    static class Num
    {
        public static string Format(double v)
        {
            if (Math.Abs(v) < 1e-12) v = 0;
            double r = Math.Round(v);
            if (Math.Abs(v - r) < 1e-9 * Math.Max(1, Math.Abs(v)) && Math.Abs(v) < 1e15) return r.ToString("0", CultureInfo.InvariantCulture);
            return v.ToString("G6", CultureInfo.InvariantCulture);
        }
    }

    public sealed class OptimumResult
    {
        public double[] X;
        public double Value;
        public int Evaluations;
        public bool Converged;
        public string Status = "";
        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(Converged ? "optimum " : "best found (not converged) ").Append(Num.Format(Value)).Append(" at [");
            for (int i = 0; i < X.Length; i++) sb.Append(i > 0 ? ", " : "").Append(Num.Format(X[i]));
            return sb.Append("]").ToString();
        }
    }

    public static class Solve
    {
        public static double Root(Func<double, double> f, double a, double b, double tol = 1e-12)
        {
            double fa = f(a), fb = f(b);
            if (fa == 0) return a;
            if (fb == 0) return b;
            if (Math.Sign(fa) == Math.Sign(fb)) throw new ArgumentException("f(a) and f(b) have the same sign, so the interval may not hold a root");
            double c = a, fc = fa, d = b - a, e = d;
            for (int it = 0; it < 300; it++)
            {
                if (Math.Sign(fb) == Math.Sign(fc)) { c = a; fc = fa; d = e = b - a; }
                if (Math.Abs(fc) < Math.Abs(fb)) { a = b; b = c; c = a; fa = fb; fb = fc; fc = fa; }
                double t = 2 * 1e-16 * Math.Abs(b) + 0.5 * tol, m = 0.5 * (c - b);
                if (Math.Abs(m) <= t || fb == 0) return b;
                if (Math.Abs(e) >= t && Math.Abs(fa) > Math.Abs(fb))
                {
                    double s = fb / fa, p, q;
                    if (a == c) { p = 2 * m * s; q = 1 - s; }
                    else
                    {
                        double qq = fa / fc, r = fb / fc;
                        p = s * (2 * m * qq * (qq - r) - (b - a) * (r - 1));
                        q = (qq - 1) * (r - 1) * (s - 1);
                    }
                    if (p > 0) q = -q; else p = -p;
                    if (2 * p < Math.Min(3 * m * q - Math.Abs(t * q), Math.Abs(e * q))) { e = d; d = p / q; }
                    else { d = m; e = m; }
                }
                else { d = m; e = m; }
                a = b; fa = fb;
                b += Math.Abs(d) > t ? d : (m > 0 ? t : -t);
                fb = f(b);
            }
            return b;
        }

        public static double Root(Func<double, double> f, double guess)
        {
            double step = Math.Max(1e-3, Math.Abs(guess) * 0.05);
            double f0 = f(guess);
            if (f0 == 0) return guess;
            for (int i = 0; i < 80; i++)
            {
                double lo = guess - step, hi = guess + step;
                double flo = f(lo), fhi = f(hi);
                if (!double.IsNaN(flo) && Math.Sign(flo) != Math.Sign(f0)) return Root(f, lo, guess);
                if (!double.IsNaN(fhi) && Math.Sign(fhi) != Math.Sign(f0)) return Root(f, guess, hi);
                step *= 1.6;
            }
            double x = guess;
            for (int i = 0; i < 200; i++)
            {
                double h = Math.Max(1e-7, Math.Abs(x) * 1e-7), fx = f(x), d = (f(x + h) - f(x - h)) / (2 * h);
                if (d == 0 || double.IsNaN(d)) break;
                double nx = x - fx / d;
                if (Math.Abs(nx - x) < 1e-13 * Math.Max(1, Math.Abs(x))) return nx;
                x = nx;
            }
            throw new InvalidOperationException("no root found near " + Num.Format(guess));
        }

        public static List<double> Roots(Func<double, double> f, double a, double b, int steps = 2000)
        {
            List<double> r = new List<double>();
            double prevX = a, prev = f(a);
            if (prev == 0) r.Add(a);
            for (int i = 1; i <= steps; i++)
            {
                double x = a + (b - a) * i / steps, y = f(x);
                if (double.IsNaN(y) || double.IsInfinity(y) || double.IsNaN(prev) || double.IsInfinity(prev)) { prevX = x; prev = y; continue; }
                if (y == 0) r.Add(x);
                else if (prev != 0 && Math.Sign(y) != Math.Sign(prev))
                {
                    double root = Root(f, prevX, x);
                    double scale = Math.Max(1, Math.Max(Math.Abs(f(prevX)), Math.Abs(f(x))));
                    if (Math.Abs(f(root)) < 1e-6 * scale) r.Add(root);
                }
                else if (i >= 2)
                {
                    double xm = a + (b - a) * (i - 1) / steps;
                    double ym = f(xm), y0 = f(a + (b - a) * (i - 2) / steps);
                    if (Math.Abs(ym) < Math.Abs(y0) && Math.Abs(ym) < Math.Abs(y) && Math.Sign(ym) == Math.Sign(y))
                    {
                        double t = Optimize.Minimize(delegate(double z) { return Math.Abs(f(z)); }, a + (b - a) * (i - 2) / steps, x).X[0];
                        if (Math.Abs(f(t)) < 1e-10 * Math.Max(1, Math.Abs(ym)) + 1e-12) r.Add(t);
                    }
                }
                prevX = x; prev = y;
            }
            r.Sort();
            List<double> d = new List<double>();
            foreach (double x in r) if (d.Count == 0 || Math.Abs(x - d[d.Count - 1]) > 1e-9 * Math.Max(1, Math.Abs(x))) d.Add(x);
            return d;
        }

        public static double[] System(Func<double[], double[]> f, double[] guess)
        {
            int n = guess.Length;
            double[] x = (double[])guess.Clone();
            double[] fx = f(x);
            for (int it = 0; it < 200; it++)
            {
                double norm = 0;
                foreach (double v in fx) norm += v * v;
                if (Math.Sqrt(norm) < 1e-13) return x;
                Matrix j = new Matrix(fx.Length, n);
                for (int k = 0; k < n; k++)
                {
                    double h = Math.Max(1e-8, Math.Abs(x[k]) * 1e-7);
                    double[] xp = (double[])x.Clone();
                    xp[k] += h;
                    double[] fp = f(xp);
                    for (int i = 0; i < fx.Length; i++) j[i, k] = (fp[i] - fx[i]) / h;
                }
                double[] neg = new double[fx.Length];
                for (int i = 0; i < fx.Length; i++) neg[i] = -fx[i];
                double[] dx = fx.Length == n ? TrySolve(j, neg) : j.LeastSquares(neg);
                double lambda = 1;
                bool improved = false;
                for (int ls = 0; ls < 30; ls++)
                {
                    double[] xn = new double[n];
                    for (int k = 0; k < n; k++) xn[k] = x[k] + lambda * dx[k];
                    double[] fn = f(xn);
                    double nn = 0;
                    foreach (double v in fn) nn += v * v;
                    if (!double.IsNaN(nn) && nn < norm)
                    {
                        x = xn; fx = fn; improved = true;
                        break;
                    }
                    lambda /= 2;
                }
                if (!improved) break;
            }
            double fin = 0;
            foreach (double v in fx) fin += v * v;
            if (Math.Sqrt(fin) > 1e-6) throw new InvalidOperationException("no solution found from this starting point (the equations are still off by " + Num.Format(Math.Sqrt(fin)) + "); try another guess");
            return x;
        }

        static double[] TrySolve(Matrix j, double[] b)
        {
            try { return j.Solve(b); }
            catch (InvalidOperationException) { return j.LeastSquares(b); }
        }

        public static Complex[] Polynomial(params double[] highestFirst)
        {
            int start = 0;
            while (start < highestFirst.Length && highestFirst[start] == 0) start++;
            int deg = highestFirst.Length - start - 1;
            if (deg < 1) return new Complex[0];
            int zeros = 0;
            while (highestFirst[highestFirst.Length - 1 - zeros] == 0 && zeros < deg) zeros++;
            int d = deg - zeros;
            List<Complex> roots = new List<Complex>();
            for (int i = 0; i < zeros; i++) roots.Add(Complex.Zero);
            if (d >= 1)
            {
                Matrix c = new Matrix(d, d);
                double lead = highestFirst[start];
                for (int j = 0; j < d; j++) c[0, j] = -highestFirst[start + 1 + j] / lead;
                for (int i = 1; i < d; i++) c[i, i - 1] = 1;
                Complex[] ev = c.Eigen().Values;
                foreach (Complex z in ev)
                {
                    Complex x = z;
                    for (int it = 0; it < 4; it++)
                    {
                        Complex p = 0, dp = 0;
                        for (int k = start; k < highestFirst.Length - zeros; k++) { dp = dp * x + p; p = p * x + highestFirst[k]; }
                        if (dp == Complex.Zero) break;
                        x -= p / dp;
                    }
                    if (Math.Abs(x.Imaginary) < 1e-10 * Math.Max(1, Complex.Abs(x))) x = new Complex(x.Real, 0);
                    roots.Add(x);
                }
            }
            roots.Sort(delegate(Complex x, Complex y) { int k = x.Real.CompareTo(y.Real); return k != 0 ? k : x.Imaginary.CompareTo(y.Imaginary); });
            return roots.ToArray();
        }

        public static double[] Linear(double[,] a, double[] b) { return new Matrix(a).Solve(b); }
    }

    public static class Optimize
    {
        public static OptimumResult Minimize(Func<double, double> f, double a, double b)
        {
            const double gold = 0.3819660112501051;
            double x = a + gold * (b - a), w = x, v = x, fx = f(x), fw = fx, fv = fx, d = 0, e = 0;
            int evals = 1;
            for (int it = 0; it < 500; it++)
            {
                double m = 0.5 * (a + b), tol = 1e-10 * Math.Abs(x) + 1e-12, t2 = 2 * tol;
                if (Math.Abs(x - m) <= t2 - 0.5 * (b - a)) break;
                double u;
                if (Math.Abs(e) > tol)
                {
                    double r = (x - w) * (fx - fv), q = (x - v) * (fx - fw), p = (x - v) * q - (x - w) * r;
                    q = 2 * (q - r);
                    if (q > 0) p = -p; else q = -q;
                    double etemp = e;
                    e = d;
                    if (Math.Abs(p) >= Math.Abs(0.5 * q * etemp) || p <= q * (a - x) || p >= q * (b - x)) { e = x >= m ? a - x : b - x; d = gold * e; }
                    else { d = p / q; u = x + d; if (u - a < t2 || b - u < t2) d = x < m ? tol : -tol; }
                }
                else { e = x >= m ? a - x : b - x; d = gold * e; }
                u = Math.Abs(d) >= tol ? x + d : x + (d > 0 ? tol : -tol);
                double fu = f(u);
                evals++;
                if (fu <= fx)
                {
                    if (u >= x) a = x; else b = x;
                    v = w; fv = fw; w = x; fw = fx; x = u; fx = fu;
                }
                else
                {
                    if (u < x) a = u; else b = u;
                    if (fu <= fw || w == x) { v = w; fv = fw; w = u; fw = fu; }
                    else if (fu <= fv || v == x || v == w) { v = u; fv = fu; }
                }
            }
            OptimumResult res = new OptimumResult();
            res.X = new[] { x };
            res.Value = fx;
            res.Evaluations = evals;
            res.Converged = true;
            return res;
        }

        public static OptimumResult Maximize(Func<double, double> f, double a, double b)
        {
            OptimumResult r = Minimize(delegate(double x) { return -f(x); }, a, b);
            r.Value = -r.Value;
            return r;
        }

        public static OptimumResult Minimize(Func<double[], double> f, double[] start, double[] lower = null, double[] upper = null)
        {
            int n = start.Length;
            Func<double[], double[]> clamp = delegate(double[] x)
            {
                double[] c = (double[])x.Clone();
                for (int i = 0; i < n; i++)
                {
                    if (lower != null && c[i] < lower[i]) c[i] = lower[i];
                    if (upper != null && c[i] > upper[i]) c[i] = upper[i];
                }
                return c;
            };
            int evals = 0;
            Func<double[], double> g = delegate(double[] x)
            {
                evals++;
                double[] c = clamp(x);
                double pen = 0;
                for (int i = 0; i < n; i++) pen += (c[i] - x[i]) * (c[i] - x[i]);
                double v = f(c);
                return double.IsNaN(v) ? double.MaxValue : v + pen * 1e6 * (1 + Math.Abs(v));
            };
            double[] best = clamp(start);
            double bestV = g(best);
            bool converged = false;
            for (int restart = 0; restart < 6; restart++)
            {
                double[][] s = new double[n + 1][];
                double[] fv = new double[n + 1];
                s[0] = (double[])best.Clone();
                fv[0] = bestV;
                for (int i = 0; i < n; i++)
                {
                    double[] p = (double[])best.Clone();
                    double h = Math.Abs(p[i]) > 1e-8 ? 0.1 * Math.Abs(p[i]) : 0.1;
                    if (restart > 0) h *= 0.5;
                    p[i] += h;
                    s[i + 1] = p;
                    fv[i + 1] = g(p);
                }
                for (int it = 0; it < 4000 * n; it++)
                {
                    int[] idx = new int[n + 1];
                    for (int i = 0; i <= n; i++) idx[i] = i;
                    Array.Sort(idx, delegate(int x, int y) { return fv[x].CompareTo(fv[y]); });
                    double[][] s2 = new double[n + 1][];
                    double[] f2 = new double[n + 1];
                    for (int i = 0; i <= n; i++) { s2[i] = s[idx[i]]; f2[i] = fv[idx[i]]; }
                    s = s2; fv = f2;
                    double spread = Math.Abs(fv[n] - fv[0]), size = 0;
                    for (int i = 1; i <= n; i++) for (int k = 0; k < n; k++) size = Math.Max(size, Math.Abs(s[i][k] - s[0][k]));
                    if (spread <= 1e-12 * (Math.Abs(fv[0]) + 1e-12) && size < 1e-9 * (1 + Math.Abs(s[0][0]))) { converged = true; break; }
                    if (size < 1e-12) { converged = true; break; }
                    double[] cen = new double[n];
                    for (int i = 0; i < n; i++) for (int k = 0; k < n; k++) cen[k] += s[i][k] / n;
                    Func<double, double[]> along = delegate(double t) { double[] p = new double[n]; for (int k = 0; k < n; k++) p[k] = cen[k] + t * (s[n][k] - cen[k]); return p; };
                    double[] xr = along(-1);
                    double fr = g(xr);
                    if (fr < fv[0])
                    {
                        double[] xe = along(-2);
                        double fe = g(xe);
                        if (fe < fr) { s[n] = xe; fv[n] = fe; } else { s[n] = xr; fv[n] = fr; }
                    }
                    else if (fr < fv[n - 1]) { s[n] = xr; fv[n] = fr; }
                    else
                    {
                        double[] xc = fr < fv[n] ? along(-0.5) : along(0.5);
                        double fc = g(xc);
                        if (fc < Math.Min(fr, fv[n])) { s[n] = xc; fv[n] = fc; }
                        else
                            for (int i = 1; i <= n; i++)
                            {
                                for (int k = 0; k < n; k++) s[i][k] = s[0][k] + 0.5 * (s[i][k] - s[0][k]);
                                fv[i] = g(s[i]);
                            }
                    }
                }
                int bi = 0;
                for (int i = 1; i <= n; i++) if (fv[i] < fv[bi]) bi = i;
                bool better = fv[bi] < bestV - 1e-12 * Math.Abs(bestV);
                if (fv[bi] <= bestV) { best = s[bi]; bestV = fv[bi]; }
                if (!better && restart > 0) break;
            }
            OptimumResult res = new OptimumResult();
            res.X = clamp(best);
            res.Value = f(res.X);
            res.Evaluations = evals;
            res.Converged = converged;
            return res;
        }

        public static OptimumResult Maximize(Func<double[], double> f, double[] start, double[] lower = null, double[] upper = null)
        {
            OptimumResult r = Minimize(delegate(double[] x) { return -f(x); }, start, lower, upper);
            r.Value = -r.Value;
            return r;
        }
    }

    public sealed class LinearProgram
    {
        readonly int n;
        double[] objective;
        bool maximize;
        readonly List<double[]> rows = new List<double[]>();
        readonly List<int> kinds = new List<int>();
        readonly List<double> rhs = new List<double>();
        readonly bool[] integer;
        readonly double[] upper;

        public LinearProgram(int variables)
        {
            n = variables;
            objective = new double[n];
            integer = new bool[n];
            upper = new double[n];
            for (int i = 0; i < n; i++) upper[i] = double.PositiveInfinity;
        }

        public LinearProgram Maximize(params double[] c) { Objective(c); maximize = true; return this; }
        public LinearProgram Minimize(params double[] c) { Objective(c); maximize = false; return this; }

        void Objective(double[] c)
        {
            if (c.Length != n) throw new ArgumentException("the objective needs " + n + " numbers");
            objective = (double[])c.Clone();
        }

        public LinearProgram Constraint(double[] coefficients, string op, double value)
        {
            if (coefficients.Length != n) throw new ArgumentException("each constraint needs " + n + " numbers");
            int k = op == "<=" || op == "<" ? -1 : op == ">=" || op == ">" ? 1 : op == "=" || op == "==" ? 0 : 9;
            if (k == 9) throw new ArgumentException("use <=, >= or = in a constraint");
            rows.Add((double[])coefficients.Clone());
            kinds.Add(k);
            rhs.Add(value);
            return this;
        }

        public LinearProgram Integer(params int[] variables) { foreach (int v in variables) integer[v] = true; return this; }
        public LinearProgram AllInteger() { for (int i = 0; i < n; i++) integer[i] = true; return this; }
        public LinearProgram Bound(int variable, double max) { upper[variable] = max; return this; }

        public OptimumResult Solve()
        {
            OptimumResult best = null;
            Stack<List<double[]>> extra = new Stack<List<double[]>>();
            extra.Push(new List<double[]>());
            int nodes = 0;
            while (extra.Count > 0 && nodes < 20000)
            {
                nodes++;
                List<double[]> bounds = extra.Pop();
                OptimumResult r = Relaxed(bounds);
                if (r == null) continue;
                if (best != null && (maximize ? r.Value <= best.Value + 1e-9 : r.Value >= best.Value - 1e-9)) continue;
                int split = -1;
                double far = 0;
                for (int i = 0; i < n; i++)
                {
                    if (!integer[i]) continue;
                    double frac = Math.Abs(r.X[i] - Math.Round(r.X[i]));
                    if (frac > 1e-7 && frac > far) { far = frac; split = i; }
                }
                if (split < 0)
                {
                    for (int i = 0; i < n; i++) if (integer[i]) r.X[i] = Math.Round(r.X[i]);
                    best = r;
                    continue;
                }
                List<double[]> down = new List<double[]>(bounds), up = new List<double[]>(bounds);
                down.Add(new double[] { split, -1, Math.Floor(r.X[split]) });
                up.Add(new double[] { split, 1, Math.Ceiling(r.X[split]) });
                extra.Push(down);
                extra.Push(up);
            }
            if (best == null)
            {
                OptimumResult none = new OptimumResult();
                none.X = new double[n];
                none.Value = double.NaN;
                none.Status = Relaxed(new List<double[]>()) == null ? lastStatus : "no integer solution";
                return none;
            }
            best.Converged = true;
            best.Status = "optimal";
            return best;
        }

        string lastStatus = "infeasible";

        OptimumResult Relaxed(List<double[]> bounds)
        {
            List<double[]> a = new List<double[]>(rows);
            List<int> k = new List<int>(kinds);
            List<double> b = new List<double>(rhs);
            for (int i = 0; i < n; i++)
                if (!double.IsPositiveInfinity(upper[i])) { double[] r = new double[n]; r[i] = 1; a.Add(r); k.Add(-1); b.Add(upper[i]); }
            foreach (double[] bd in bounds) { double[] r = new double[n]; r[(int)bd[0]] = 1; a.Add(r); k.Add((int)bd[1]); b.Add(bd[2]); }
            int m = a.Count;
            for (int i = 0; i < m; i++)
                if (b[i] < 0) { double[] r = new double[n]; for (int j = 0; j < n; j++) r[j] = -a[i][j]; a[i] = r; b[i] = -b[i]; k[i] = -k[i]; }
            int slack = 0, art = 0;
            for (int i = 0; i < m; i++) { if (k[i] != 0) slack++; if (k[i] >= 0) art++; }
            int cols = n + slack + art;
            double[,] t = new double[m + 1, cols + 1];
            int[] basis = new int[m];
            int si = n, ai = n + slack;
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++) t[i, j] = a[i][j];
                t[i, cols] = b[i];
                if (k[i] == -1) { t[i, si] = 1; basis[i] = si; si++; }
                else if (k[i] == 1) { t[i, si] = -1; si++; t[i, ai] = 1; basis[i] = ai; ai++; }
                else { t[i, ai] = 1; basis[i] = ai; ai++; }
            }
            if (art > 0)
            {
                double[] obj = new double[cols + 1];
                for (int j = n + slack; j < cols; j++) obj[j] = 1;
                if (!Simplex(t, basis, m, cols, obj)) { lastStatus = "unbounded"; return null; }
                double phase = 0;
                for (int i = 0; i < m; i++) if (basis[i] >= n + slack) phase += t[i, cols];
                if (phase > 1e-7) { lastStatus = "infeasible: the constraints can't all hold"; return null; }
                for (int i = 0; i < m; i++)
                {
                    if (basis[i] < n + slack) continue;
                    for (int j = 0; j < n + slack; j++)
                        if (Math.Abs(t[i, j]) > 1e-9) { Pivot(t, basis, m, cols, i, j); break; }
                }
                for (int i = 0; i <= m; i++) for (int j = n + slack; j < cols; j++) t[i, j] = 0;
            }
            double[] c = new double[cols + 1];
            for (int j = 0; j < n; j++) c[j] = maximize ? -objective[j] : objective[j];
            if (!Simplex(t, basis, m, n + slack, c)) { lastStatus = "unbounded: the objective can grow without limit"; return null; }
            OptimumResult res = new OptimumResult();
            res.X = new double[n];
            for (int i = 0; i < m; i++) if (basis[i] < n) res.X[basis[i]] = t[i, cols];
            double v = 0;
            for (int j = 0; j < n; j++) { if (Math.Abs(res.X[j]) < 1e-11) res.X[j] = 0; v += objective[j] * res.X[j]; }
            res.Value = v;
            return res;
        }

        static void Pivot(double[,] t, int[] basis, int m, int cols, int r, int c)
        {
            int last = t.GetLength(1) - 1;
            double p = t[r, c];
            for (int j = 0; j <= last; j++) t[r, j] /= p;
            for (int i = 0; i < m; i++)
            {
                if (i == r) continue;
                double f = t[i, c];
                if (f == 0) continue;
                for (int j = 0; j <= last; j++) t[i, j] -= f * t[r, j];
            }
            basis[r] = c;
        }

        static bool Simplex(double[,] t, int[] basis, int m, int usable, double[] cost)
        {
            int last = t.GetLength(1) - 1;
            for (int it = 0; it < 50000; it++)
            {
                int enter = -1;
                for (int j = 0; j < usable; j++)
                {
                    double rc = cost[j];
                    for (int i = 0; i < m; i++) rc -= cost[basis[i]] * t[i, j];
                    if (rc < -1e-10) { enter = j; break; }
                }
                if (enter < 0) return true;
                int leave = -1;
                double best = double.MaxValue;
                for (int i = 0; i < m; i++)
                    if (t[i, enter] > 1e-12)
                    {
                        double ratio = t[i, last] / t[i, enter];
                        if (ratio < best - 1e-12 || (Math.Abs(ratio - best) <= 1e-12 && basis[i] < basis[leave])) { best = ratio; leave = i; }
                    }
                if (leave < 0) return false;
                Pivot(t, basis, m, last, leave, enter);
            }
            return true;
        }
    }

    public sealed class CurveFit
    {
        public double[] Parameters, Errors;
        public double R2, Rmse;
        public int Points;
        public Func<double, double> Function;

        public double Predict(double x) { return Function(x); }

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < Parameters.Length; i++) sb.Append(i > 0 ? ", " : "").Append("p").Append(i).Append(" = ").Append(Num.Format(Parameters[i])).Append(" ± ").Append(Num.Format(Errors[i]));
            sb.Append("; R2 = ").Append(R2.ToString("0.0000", CultureInfo.InvariantCulture)).Append(", RMSE = ").Append(Num.Format(Rmse)).Append(", ").Append(Points).Append(" points");
            return sb.ToString();
        }

        public static CurveFit Fit(Func<double[], double, double> model, double[] x, double[] y, params double[] start)
        {
            int n = x.Length, k = start.Length;
            if (y.Length != n || n == 0) throw new ArgumentException("x and y need the same number of values");
            double[] p = (double[])start.Clone();
            Func<double[], double> sse = delegate(double[] q)
            {
                double s = 0;
                for (int i = 0; i < n; i++) { double r = y[i] - model(q, x[i]); s += r * r; }
                return double.IsNaN(s) ? double.MaxValue : s;
            };
            double cur = sse(p), lambda = 1e-3;
            Matrix jac = new Matrix(n, k);
            bool settled = false;
            for (int it = 0; it < 500 && !settled; it++)
            {
                double[] r = new double[n];
                for (int i = 0; i < n; i++) r[i] = y[i] - model(p, x[i]);
                for (int j = 0; j < k; j++)
                {
                    double h = Math.Max(1e-8, Math.Abs(p[j]) * 1e-6);
                    double[] q = (double[])p.Clone();
                    q[j] += h;
                    for (int i = 0; i < n; i++) jac[i, j] = (model(q, x[i]) - (y[i] - r[i])) / h;
                }
                Matrix jt = jac.Transpose(), jtj = jt * jac;
                double[] g = jt * r;
                bool stepped = false;
                for (int tries = 0; tries < 20; tries++)
                {
                    Matrix aug = jtj.Clone();
                    for (int j = 0; j < k; j++) aug[j, j] += lambda * Math.Max(jtj[j, j], 1e-12);
                    double[] d;
                    try { d = aug.Solve(g); } catch (InvalidOperationException) { d = aug.LeastSquares(g); }
                    double[] q = new double[k];
                    for (int j = 0; j < k; j++) q[j] = p[j] + d[j];
                    double ns = sse(q);
                    if (ns < cur)
                    {
                        bool small = Math.Abs(cur - ns) <= 1e-14 * Math.Max(cur, 1e-300);
                        p = q; cur = ns; lambda = Math.Max(lambda / 10, 1e-12); stepped = true;
                        settled = small;
                        break;
                    }
                    lambda *= 10;
                }
                if (!stepped) break;
            }
            CurveFit f = new CurveFit();
            f.Parameters = p;
            f.Points = n;
            double mean = 0;
            foreach (double v in y) mean += v;
            mean /= n;
            double tot = 0;
            foreach (double v in y) tot += (v - mean) * (v - mean);
            f.R2 = tot > 0 ? 1 - cur / tot : 1;
            f.Rmse = Math.Sqrt(cur / n);
            f.Errors = new double[k];
            try
            {
                for (int j = 0; j < k; j++)
                {
                    double h = Math.Max(1e-8, Math.Abs(p[j]) * 1e-6);
                    double[] q = (double[])p.Clone();
                    q[j] += h;
                    for (int i = 0; i < n; i++) jac[i, j] = (model(q, x[i]) - model(p, x[i])) / h;
                }
                Matrix cov = (jac.Transpose() * jac).Inverse() * (cur / Math.Max(1, n - k));
                for (int j = 0; j < k; j++) f.Errors[j] = Math.Sqrt(Math.Max(0, cov[j, j]));
            }
            catch (InvalidOperationException) { for (int j = 0; j < k; j++) f.Errors[j] = double.NaN; }
            double[] fp = (double[])p.Clone();
            f.Function = delegate(double xv) { return model(fp, xv); };
            return f;
        }
    }

    public static class Calculus
    {
        static readonly double[] Xk = { 0.991455371120812639, 0.949107912342758525, 0.864864423359769073, 0.741531185599394440, 0.586087235467691130, 0.405845151377397167, 0.207784955007898468, 0 };
        static readonly double[] Wk = { 0.022935322010529225, 0.063092092629978553, 0.104790010322250184, 0.140653259715525919, 0.169004726639267903, 0.190350578064785410, 0.204432940075298892, 0.209482141084727828 };
        static readonly double[] Wg = { 0.129484966168869693, 0.279705391489276668, 0.381830050505118945, 0.417959183673469388 };

        static double Gk(Func<double, double> f, double a, double b, out double err)
        {
            double c = (a + b) / 2, h = (b - a) / 2, fc = f(c);
            double k = fc * Wk[7], g = fc * Wg[3];
            for (int i = 0; i < 7; i++)
            {
                double x = h * Xk[i], s = f(c - x) + f(c + x);
                k += Wk[i] * s;
                if (i % 2 == 1) g += Wg[i / 2] * s;
            }
            err = Math.Abs((k - g) * h);
            return k * h;
        }

        public static double Integrate(Func<double, double> f, double a, double b, double tol = 1e-10)
        {
            if (a == b) return 0;
            if (a > b) return -Integrate(f, b, a, tol);
            if (double.IsInfinity(a) || double.IsInfinity(b))
            {
                if (double.IsNegativeInfinity(a) && double.IsPositiveInfinity(b))
                    return Integrate(delegate(double t) { double x = t / (1 - t * t); return f(x) * (1 + t * t) / ((1 - t * t) * (1 - t * t)); }, -1 + 1e-15, 1 - 1e-15, tol);
                if (double.IsPositiveInfinity(b))
                    return Integrate(delegate(double t) { return f(a + t / (1 - t)) / ((1 - t) * (1 - t)); }, 0, 1 - 1e-15, tol);
                return Integrate(delegate(double t) { return f(b - (1 - t) / t) / (t * t); }, 1e-15, 1, tol);
            }
            List<double[]> parts = new List<double[]>();
            double e0;
            double v0 = Gk(f, a, b, out e0);
            parts.Add(new[] { a, b, v0, e0 });
            for (int it = 0; it < 2000; it++)
            {
                double total = 0, errSum = 0;
                int worst = 0;
                for (int i = 0; i < parts.Count; i++) { total += parts[i][2]; errSum += parts[i][3]; if (parts[i][3] > parts[worst][3]) worst = i; }
                if (errSum <= Math.Max(tol, 1e-13 * Math.Abs(total))) return total;
                double[] w = parts[worst];
                double m = (w[0] + w[1]) / 2, e1, e2;
                double v1 = Gk(f, w[0], m, out e1), v2 = Gk(f, m, w[1], out e2);
                parts[worst] = new[] { w[0], m, v1, e1 };
                parts.Add(new[] { m, w[1], v2, e2 });
            }
            double sum = 0;
            foreach (double[] p in parts) sum += p[2];
            return sum;
        }

        public static double Derivative(Func<double, double> f, double x, int order = 1)
        {
            if (order == 2) { double h2 = Math.Max(1e-4, Math.Abs(x) * 1e-4); return (f(x + h2) - 2 * f(x) + f(x - h2)) / (h2 * h2); }
            double h = Math.Max(1e-3, Math.Abs(x) * 1e-3);
            double[] d = new double[6];
            for (int i = 0; i < 6; i++) { d[i] = (f(x + h) - f(x - h)) / (2 * h); h /= 2; }
            for (int k = 1; k < 6; k++)
                for (int i = 5; i >= k; i--) d[i] = d[i] + (d[i] - d[i - 1]) / (Math.Pow(4, k) - 1);
            return d[5];
        }

        public static Table Ode(Func<double, double[], double[]> f, double t0, double[] y0, double t1, int points = 101, double tol = 1e-8)
        {
            int n = y0.Length;
            string[] names = new string[n + 1];
            names[0] = "t";
            for (int i = 0; i < n; i++) names[i + 1] = "y" + i;
            Table table = new Table(names);
            double[] y = (double[])y0.Clone();
            double t = t0, h = (t1 - t0) / Math.Max(points - 1, 1) / 4;
            double[] c = { 0, 0.2, 0.3, 0.8, 8.0 / 9, 1, 1 };
            double[][] aa = {
                new double[0],
                new[] { 0.2 },
                new[] { 3.0 / 40, 9.0 / 40 },
                new[] { 44.0 / 45, -56.0 / 15, 32.0 / 9 },
                new[] { 19372.0 / 6561, -25360.0 / 2187, 64448.0 / 6561, -212.0 / 729 },
                new[] { 9017.0 / 3168, -355.0 / 33, 46732.0 / 5247, 49.0 / 176, -5103.0 / 18656 },
                new[] { 35.0 / 384, 0, 500.0 / 1113, 125.0 / 192, -2187.0 / 6784, 11.0 / 84 } };
            double[] b5 = { 35.0 / 384, 0, 500.0 / 1113, 125.0 / 192, -2187.0 / 6784, 11.0 / 84, 0 };
            double[] b4 = { 5179.0 / 57600, 0, 7571.0 / 16695, 393.0 / 640, -92097.0 / 339200, 187.0 / 2100, 1.0 / 40 };
            Action<double, double[]> add = delegate(double tt, double[] yy) { object[] row = new object[n + 1]; row[0] = tt; for (int i = 0; i < n; i++) row[i + 1] = yy[i]; table.Add(row); };
            add(t, y);
            int steps = 0;
            for (int p = 1; p < points; p++)
            {
                double target = t0 + (t1 - t0) * p / (points - 1);
                while ((t1 > t0 ? t < target : t > target) && steps < 2000000)
                {
                    steps++;
                    if (t1 > t0 ? t + h > target : t + h < target) h = target - t;
                    double[][] k = new double[7][];
                    for (int s = 0; s < 7; s++)
                    {
                        double[] yi = (double[])y.Clone();
                        for (int j = 0; j < s; j++) for (int i = 0; i < n; i++) yi[i] += h * aa[s][j] * k[j][i];
                        k[s] = f(t + c[s] * h, yi);
                    }
                    double err = 0;
                    double[] y5 = new double[n];
                    for (int i = 0; i < n; i++)
                    {
                        double s5 = 0, s4 = 0;
                        for (int s = 0; s < 7; s++) { s5 += b5[s] * k[s][i]; s4 += b4[s] * k[s][i]; }
                        y5[i] = y[i] + h * s5;
                        double sc = tol + tol * Math.Max(Math.Abs(y[i]), Math.Abs(y5[i]));
                        err = Math.Max(err, Math.Abs(h * (s5 - s4)) / sc);
                    }
                    if (err <= 1 || Math.Abs(h) < 1e-14 * Math.Max(1, Math.Abs(t)))
                    {
                        t += h;
                        y = y5;
                    }
                    double factor = err == 0 ? 5 : Math.Min(5, Math.Max(0.2, 0.9 * Math.Pow(err, -0.2)));
                    h *= factor;
                }
                add(target, y);
            }
            return table;
        }
    }

    public sealed class Spectrum
    {
        public double[] Frequencies, Magnitudes, Phases;
        public double Rate;

        public double Peak { get { int b = 1; for (int i = 1; i < Magnitudes.Length; i++) if (Magnitudes[i] > Magnitudes[b]) b = i; return Magnitudes.Length > 1 ? Frequencies[b] : 0; } }

        public List<double> Peaks(int count = 5)
        {
            List<int> idx = new List<int>();
            for (int i = 1; i < Magnitudes.Length - 1; i++) if (Magnitudes[i] > Magnitudes[i - 1] && Magnitudes[i] >= Magnitudes[i + 1]) idx.Add(i);
            idx.Sort(delegate(int a, int b) { return Magnitudes[b].CompareTo(Magnitudes[a]); });
            List<double> r = new List<double>();
            for (int i = 0; i < idx.Count && r.Count < count; i++) r.Add(Frequencies[idx[i]]);
            return r;
        }

        public Table ToTable()
        {
            Table t = new Table("frequency_hz", "magnitude", "phase_deg");
            for (int i = 0; i < Frequencies.Length; i++) t.Add(Frequencies[i], Magnitudes[i], Phases[i] * 180 / Math.PI);
            return t;
        }
    }

    public static class Fft
    {
        public static Complex[] Forward(Complex[] x) { return Transform(x, false); }

        public static Complex[] Inverse(Complex[] x)
        {
            Complex[] r = Transform(x, true);
            for (int i = 0; i < r.Length; i++) r[i] /= r.Length;
            return r;
        }

        public static Complex[] Forward(double[] x)
        {
            Complex[] c = new Complex[x.Length];
            for (int i = 0; i < x.Length; i++) c[i] = x[i];
            return Transform(c, false);
        }

        static Complex[] Transform(Complex[] x, bool inverse)
        {
            int n = x.Length;
            if (n == 0) return new Complex[0];
            if ((n & (n - 1)) == 0) { Complex[] r = (Complex[])x.Clone(); Radix2(r, inverse); return r; }
            int m = 1;
            while (m < 2 * n - 1) m <<= 1;
            double sign = inverse ? 1 : -1;
            Complex[] w = new Complex[n];
            for (int k = 0; k < n; k++)
            {
                double ang = sign * Math.PI * ((long)k * k % (2L * n)) / n;
                w[k] = new Complex(Math.Cos(ang), Math.Sin(ang));
            }
            Complex[] a = new Complex[m], b = new Complex[m];
            for (int k = 0; k < n; k++) a[k] = x[k] * w[k];
            b[0] = Complex.Conjugate(w[0]);
            for (int k = 1; k < n; k++) b[k] = b[m - k] = Complex.Conjugate(w[k]);
            Radix2(a, false);
            Radix2(b, false);
            for (int i = 0; i < m; i++) a[i] *= b[i];
            Radix2(a, true);
            Complex[] res = new Complex[n];
            for (int k = 0; k < n; k++) res[k] = a[k] / m * w[k];
            return res;
        }

        static void Radix2(Complex[] a, bool inverse)
        {
            int n = a.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { Complex t = a[i]; a[i] = a[j]; a[j] = t; }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = 2 * Math.PI / len * (inverse ? 1 : -1);
                Complex wl = new Complex(Math.Cos(ang), Math.Sin(ang));
                for (int i = 0; i < n; i += len)
                {
                    Complex w = Complex.One;
                    for (int j = 0; j < len / 2; j++)
                    {
                        Complex u = a[i + j], v = a[i + j + len / 2] * w;
                        a[i + j] = u + v;
                        a[i + j + len / 2] = u - v;
                        w *= wl;
                    }
                }
            }
        }

        public static Spectrum Analyze(double[] samples, double rate, bool window = true)
        {
            int n = samples.Length;
            Complex[] c = new Complex[n];
            double wsum = 0, mean = 0;
            foreach (double s in samples) mean += s;
            mean /= Math.Max(1, n);
            for (int i = 0; i < n; i++)
            {
                double w = window && n > 1 ? 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (n - 1)) : 1;
                wsum += w;
                c[i] = (samples[i] - (window ? mean : 0)) * w;
            }
            Complex[] f = Transform(c, false);
            int half = n / 2 + 1;
            Spectrum s2 = new Spectrum();
            s2.Rate = rate;
            s2.Frequencies = new double[half];
            s2.Magnitudes = new double[half];
            s2.Phases = new double[half];
            for (int k = 0; k < half; k++)
            {
                s2.Frequencies[k] = k * rate / n;
                double mag = f[k].Magnitude / Math.Max(wsum, 1e-300);
                s2.Magnitudes[k] = k == 0 || (n % 2 == 0 && k == n / 2) ? mag : 2 * mag;
                s2.Phases[k] = f[k].Phase;
            }
            return s2;
        }
    }
}
