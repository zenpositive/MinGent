using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    abstract class StepCurve
    {
        public double Period, Lo = double.NegativeInfinity, Hi = double.PositiveInfinity;

        public abstract Vec3 At(double t);
        public abstract double Near(Vec3 p);

        public bool Bounded { get { return !double.IsInfinity(Lo) && !double.IsInfinity(Hi); } }

        public virtual List<Vec3> Walk(Vec3 a, Vec3 b, bool same, bool loop, double tol)
        {
            double s, t;
            Ends(a, b, same, loop, out s, out t);
            List<double> at = Steps(s, t, tol);
            return at.ConvertAll(delegate(double x) { return At(x); });
        }

        protected void Ends(Vec3 a, Vec3 b, bool same, bool loop, out double s, out double t)
        {
            s = Near(a);
            t = Near(b);
            if (Period > 0)
            {
                if (loop) t = s + (same ? Period : -Period);
                else if (same) { while (t <= s + 1e-9 * Period) t += Period; while (t > s + Period * (1 + 1e-9)) t -= Period; }
                else { while (t >= s - 1e-9 * Period) t -= Period; while (t < s - Period * (1 + 1e-9)) t += Period; }
                return;
            }
            if (!Bounded) return;
            double little = 1e-6 * (Hi - Lo);
            if (loop) { s = same ? Lo : Hi; t = same ? Hi : Lo; }
            else if (same && s > t) { if (Hi - s < s - Lo || Math.Abs(s - Hi) < little) s = Lo; else t = Hi; }
            else if (!same && s < t) { if (s - Lo < Hi - s) s = Hi; else t = Lo; }
        }

        public virtual List<double> Steps(double s, double t, double tol)
        {
            List<double> at = new List<double> { s };
            Halve(s, At(s), t, At(t), tol, 0, at);
            return at;
        }

        void Halve(double s, Vec3 p, double t, Vec3 q, double tol, int depth, List<double> at)
        {
            double m = (s + t) / 2;
            Vec3 c = At(m);
            bool bent = depth < 1 || depth < 12 && (Off(c, p, q) > tol || Off(At((s + m) / 2), p, c) > tol || Off(At((m + t) / 2), c, q) > tol || Sharp(p, c, q));
            if (!bent) { at.Add(t); return; }
            Halve(s, p, m, c, tol, depth + 1, at);
            Halve(m, c, t, q, tol, depth + 1, at);
        }

        static bool Sharp(Vec3 p, Vec3 c, Vec3 q)
        {
            Vec3 a = c - p, b = q - c;
            double l = a.Length * b.Length;
            return l > 1e-12 && a.Dot(b) < 0.85 * l;
        }

        public static double Off(Vec3 c, Vec3 p, Vec3 q)
        {
            Vec3 d = q - p;
            double l = d.Dot(d);
            if (l < 1e-24) return (c - p).Length;
            double t = Math.Max(0, Math.Min(1, (c - p).Dot(d) / l));
            return (c - (p + d * t)).Length;
        }

        double[] dots;
        Vec3[] spots;

        protected double Search(Func<Vec3, double> away)
        {
            if (dots == null)
            {
                double lo = Bounded ? Lo : 0, hi = Bounded ? Hi : Period;
                List<double> at = Bounded ? Knots() : new List<double> { lo, hi };
                List<double> all = new List<double>();
                for (int i = 0; i + 1 < at.Count; i++) { int n = Math.Max(4, 48 / at.Count); for (int k = 0; k < n; k++) all.Add(at[i] + (at[i + 1] - at[i]) * k / n); }
                all.Add(hi);
                dots = all.ToArray();
                spots = Array.ConvertAll(dots, delegate(double t) { return At(t); });
            }
            int best = 0;
            double least = double.MaxValue;
            for (int i = 0; i < spots.Length; i++) { double d = away(spots[i]); if (d < least) { least = d; best = i; } }
            double a = dots[Math.Max(0, best - 1)], b = dots[Math.Min(dots.Length - 1, best + 1)];
            const double g = 0.6180339887498949;
            double x = b - g * (b - a), y = a + g * (b - a), fx = away(At(x)), fy = away(At(y));
            for (int i = 0; i < 60 && b - a > 1e-12 * (1 + Math.Abs(a)); i++)
                if (fx < fy) { b = y; y = x; fy = fx; x = b - g * (b - a); fx = away(At(x)); }
                else { a = x; x = y; fx = fy; y = a + g * (b - a); fy = away(At(y)); }
            double m = (a + b) / 2, low = dots[best];
            return away(At(m)) <= least ? m : low;
        }

        protected virtual List<double> Knots() { return new List<double> { Lo, Hi }; }

        public double Near(Vec3 p, Vec3 along)
        {
            return Search(delegate(Vec3 q) { Vec3 d = q - p; d = d - along * d.Dot(along); return d.Dot(d); });
        }

        public double Near(Vec3 o, Vec3 z, double h, double r)
        {
            return Search(delegate(Vec3 q) { Vec3 d = q - o; double x = d.Dot(z), y = (d - z * x).Length; return (x - h) * (x - h) + (y - r) * (y - r); });
        }
    }

    sealed class StepLine : StepCurve
    {
        public Vec3 O, D;
        public override Vec3 At(double t) { return O + D * t; }
        public override double Near(Vec3 p) { return (p - O).Dot(D); }
        public override List<Vec3> Walk(Vec3 a, Vec3 b, bool same, bool loop, double tol) { return new List<Vec3> { a, b }; }
    }

    sealed class StepRound : StepCurve
    {
        public StepFrame F;
        public double A, B;
        public StepRound() { Period = 2 * Math.PI; }
        public override Vec3 At(double t) { return F.Out(A * Math.Cos(t), B * Math.Sin(t), 0); }
        public override double Near(Vec3 p) { Vec3 q = F.In(p); return Math.Atan2(q.Y / B, q.X / A); }

        public static double Turn(double r, double tol)
        {
            double t = r <= tol ? 1 : 2 * Math.Acos(1 - tol / r);
            return Math.Max(2 * Math.PI / 180, Math.Min(Math.PI / 6, t));
        }

        public override List<double> Steps(double s, double t, double tol)
        {
            int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(t - s) / Turn(Math.Max(A, B), tol) - 1e-6));
            if (Math.Abs(t - s) > 6.2) n = Math.Max(n, 12);
            List<double> l = new List<double>();
            for (int i = 0; i <= n; i++) l.Add(s + (t - s) * i / n);
            return l;
        }
    }

    sealed class StepBack : StepCurve
    {
        public StepCurve C;
        public override Vec3 At(double t) { return C.At(t); }
        public override double Near(Vec3 p) { return C.Near(p); }
        public override List<Vec3> Walk(Vec3 a, Vec3 b, bool same, bool loop, double tol) { return C.Walk(a, b, !same, loop, tol); }
    }

    sealed class StepParabola : StepCurve
    {
        public StepFrame F;
        public double D;
        public override Vec3 At(double t) { return F.Out(D * t * t, 2 * D * t, 0); }
        public override double Near(Vec3 p) { return F.In(p).Y / (2 * D); }
    }

    sealed class StepHyperbola : StepCurve
    {
        public StepFrame F;
        public double A, B;
        public override Vec3 At(double t) { return F.Out(A * Math.Cosh(t), B * Math.Sinh(t), 0); }
        public override double Near(Vec3 p) { double y = F.In(p).Y / B; return Math.Log(y + Math.Sqrt(y * y + 1)); }
    }

    sealed class StepSpline : StepCurve
    {
        public int Degree;
        public readonly List<Vec3> P = new List<Vec3>();
        public List<double> Beads, W;
        double[] k, w;
        Vec3[] p;

        public bool Ready()
        {
            if (P.Count < 2 || Degree < 1 || Degree > 25 || Beads.Count < P.Count + Degree + 1) return false;
            k = Beads.ToArray();
            p = P.ToArray();
            if (W != null && W.Count == p.Length) w = W.ToArray();
            Lo = k[Degree];
            Hi = k[p.Length];
            return Hi > Lo;
        }

        internal static int Span(double[] k, int n, int degree, double t)
        {
            int lo = degree, hi = n;
            if (t >= k[n]) { lo = n - 1; while (lo > degree && k[lo] >= k[n]) lo--; return lo; }
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (t < k[m]) hi = m; else lo = m; }
            return lo;
        }

        public override Vec3 At(double t)
        {
            t = Math.Max(Lo, Math.Min(Hi, t));
            int s = Span(k, p.Length, Degree, t);
            double[] d = new double[4 * (Degree + 1)];
            for (int j = 0; j <= Degree; j++)
            {
                int i = s - Degree + j;
                double q = w == null ? 1 : w[i];
                d[4 * j] = p[i].X * q; d[4 * j + 1] = p[i].Y * q; d[4 * j + 2] = p[i].Z * q; d[4 * j + 3] = q;
            }
            for (int r = 1; r <= Degree; r++)
                for (int j = Degree; j >= r; j--)
                {
                    int i = s - Degree + j;
                    double span = k[i + Degree - r + 1] - k[i], a = span <= 0 ? 0 : (t - k[i]) / span;
                    for (int c = 0; c < 4; c++) d[4 * j + c] = (1 - a) * d[4 * (j - 1) + c] + a * d[4 * j + c];
                }
            int e = 4 * Degree;
            return new Vec3(d[e] / d[e + 3], d[e + 1] / d[e + 3], d[e + 2] / d[e + 3]);
        }

        protected override List<double> Knots()
        {
            List<double> l = new List<double>();
            foreach (double x in k) if (x >= Lo && x <= Hi && (l.Count == 0 || x > l[l.Count - 1] + 1e-12)) l.Add(x);
            return l;
        }

        public override double Near(Vec3 q)
        {
            double close = 1e-7 * (1 + q.Length);
            if ((At(Lo) - q).Length < close) return Lo;
            if ((At(Hi) - q).Length < close) return Hi;
            return Search(delegate(Vec3 c) { Vec3 d = c - q; return d.Dot(d); });
        }

        public override List<double> Steps(double s, double t, double tol)
        {
            List<double> at = new List<double> { s };
            List<double> inner = Knots().FindAll(delegate(double x) { return x > Math.Min(s, t) + 1e-9 * (Hi - Lo) && x < Math.Max(s, t) - 1e-9 * (Hi - Lo); });
            if (s > t) inner.Reverse();
            if (inner.Count > 400) inner.Clear();
            inner.Add(t);
            foreach (double x in inner)
            {
                double from = at[at.Count - 1];
                if (Degree == 1) { at.Add(x); continue; }
                List<double> l = base.Steps(from, x, tol);
                at.AddRange(l.GetRange(1, l.Count - 1));
            }
            if (Degree == 1 || inner.Count < 3) return at;
            List<double> thin = new List<double> { at[0] };
            for (int i = 1; i < at.Count - 1; i++)
            {
                Vec3 p0 = At(thin[thin.Count - 1]), p1 = At(at[i + 1]);
                bool keep = false;
                for (int j = i; j >= 0 && at[j] != thin[thin.Count - 1]; j--) if (Off(At(at[j]), p0, p1) > tol / 2) { keep = true; break; }
                if (!keep) { Vec3 a = At(at[i]) - p0, b = p1 - At(at[i]); keep = a.Dot(b) < 0.9 * a.Length * b.Length; }
                if (keep) thin.Add(at[i]);
            }
            thin.Add(at[at.Count - 1]);
            return thin;
        }
    }

    abstract class StepSurface
    {
        public double Pu, Pv, Su = 1, Sv = 1, Lowest = double.NaN, Highest = double.NaN, Left = double.NaN, Right = double.NaN;
        public bool Exact = true;

        public abstract Vec3 At(double u, double v);
        public abstract void Find(Vec3 p, ref double u, ref double v);
        public virtual bool Ready(double tol) { return true; }
        public virtual bool Blind(Vec3 p) { return false; }
        public virtual bool Dead(Vec3 p) { return false; }
        public virtual void Scale(double height) { }
    }

    sealed class StepPlane : StepSurface
    {
        public StepFrame F;
        public override Vec3 At(double u, double v) { return F.Out(u, v, 0); }
        public override void Find(Vec3 p, ref double u, ref double v) { Vec3 q = F.In(p); u = q.X; v = q.Y; }
    }

    sealed class StepCone : StepSurface
    {
        public StepFrame F;
        public double R, T;

        public override bool Ready(double tol)
        {
            Pu = 2 * Math.PI;
            Su = StepRound.Turn(Math.Max(R, tol), tol);
            if (T != 0) { double tip = -R / T; if (T > 0) Lowest = tip; else Highest = tip; }
            return R > 0 || T != 0;
        }

        public override Vec3 At(double u, double v) { double r = R + T * v; return F.Out(r * Math.Cos(u), r * Math.Sin(u), v); }
        public override void Find(Vec3 p, ref double u, ref double v) { Vec3 q = F.In(p); u = Math.Atan2(q.Y, q.X); if (R + T * q.Z < 0) u += Math.PI; v = q.Z; }
        public override bool Blind(Vec3 p) { Vec3 q = F.In(p); return T != 0 && Math.Sqrt(q.X * q.X + q.Y * q.Y) < 1e-6 * (1 + R); }
        public override void Scale(double height) { Sv = Math.Max(1e-9, height); }
    }

    sealed class StepRing : StepSurface
    {
        public StepFrame F;
        public double R, Q;

        public override bool Ready(double tol)
        {
            Pu = Pv = 2 * Math.PI;
            Su = StepRound.Turn(R + Q, tol);
            Sv = StepRound.Turn(Q, tol);
            return Q > 0;
        }

        public override Vec3 At(double u, double v) { double r = R + Q * Math.Cos(v); return F.Out(r * Math.Cos(u), r * Math.Sin(u), Q * Math.Sin(v)); }

        public override void Find(Vec3 p, ref double u, ref double v)
        {
            Vec3 q = F.In(p);
            double r = Math.Sqrt(q.X * q.X + q.Y * q.Y);
            u = Math.Atan2(q.Y, q.X);
            v = Math.Atan2(q.Z, r - R);
        }

        public override bool Blind(Vec3 p) { Vec3 q = F.In(p); return R <= Q && Math.Sqrt(q.X * q.X + q.Y * q.Y) < 1e-6 * (1 + R); }
    }

    sealed class StepBall : StepSurface
    {
        public StepFrame F;
        public double R;
        Vec3 x, y, z;

        public override bool Ready(double tol) { Su = Sv = StepRound.Turn(R, tol) / 2; Aim(F.Z); return R > 0; }

        public void Aim(Vec3 c)
        {
            z = c;
            x = Math.Abs(c.X) < 0.8 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0);
            x = (x - z * x.Dot(z)).Normalized;
            y = z.Cross(x);
        }

        public override Vec3 At(double u, double v)
        {
            double s = 1 + u * u + v * v;
            return F.O + (x * (2 * u / s) + y * (2 * v / s) + z * ((1 - u * u - v * v) / s)) * R;
        }

        public override void Find(Vec3 p, ref double u, ref double v)
        {
            Vec3 d = (p - F.O).Normalized;
            double s = Math.Max(1e-9, 1 + d.Dot(z));
            u = d.Dot(x) / s;
            v = d.Dot(y) / s;
        }
    }

    sealed class StepPulled : StepSurface
    {
        public StepCurve C;
        public Vec3 D;

        public override bool Ready(double tol)
        {
            StepLine l = C as StepLine;
            if (l == null && C.Period == 0 && !C.Bounded) return false;
            if (l != null) { Su = 1; return true; }
            Pu = C.Period;
            if (C.Bounded && (C.At(C.Lo) - C.At(C.Hi)).Length < 1e-7 * (1 + C.At(C.Lo).Length)) Pu = C.Hi - C.Lo;
            double lo = C.Bounded ? C.Lo : 0, hi = C.Bounded ? C.Hi : C.Period;
            Su = (hi - lo) / Math.Max(1, C.Steps(lo, hi, tol).Count - 1);
            Exact = C is StepRound;
            return true;
        }

        public override Vec3 At(double u, double v)
        {
            if (C.Bounded && Pu > 0 && (u < C.Lo || u > C.Hi)) u -= Pu * Math.Floor((u - C.Lo) / Pu);
            return C.At(u) + D * v;
        }

        public override void Find(Vec3 p, ref double u, ref double v)
        {
            StepLine l = C as StepLine;
            if (l != null)
            {
                double c = l.D.Dot(D), a = (p - l.O).Dot(l.D), b = (p - l.O).Dot(D), n = 1 - c * c;
                u = n < 1e-12 ? 0 : (a - c * b) / n;
                v = n < 1e-12 ? 0 : (b - c * a) / n;
                return;
            }
            u = C.Near(p, D);
            v = (p - C.At(u)).Dot(D);
        }

        public override void Scale(double height) { Sv = Math.Max(1e-9, height); }
    }

    sealed class StepTurned : StepSurface
    {
        public StepCurve C;
        public Vec3 O, Z;
        Vec3 x, y;

        double Far(Vec3 p) { Vec3 d = p - O; return (d - Z * d.Dot(Z)).Length; }
        double Angle(Vec3 p) { Vec3 d = p - O; return Math.Atan2(d.Dot(y), d.Dot(x)); }

        public override bool Ready(double tol)
        {
            x = Math.Abs(Z.X) < 0.8 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0);
            x = (x - Z * x.Dot(Z)).Normalized;
            y = Z.Cross(x);
            Pu = 2 * Math.PI;
            Pv = C.Period;
            if (C.Bounded && (C.At(C.Lo) - C.At(C.Hi)).Length < 1e-7 * (1 + C.At(C.Lo).Length)) Pv = C.Hi - C.Lo;
            if (C is StepLine) { Su = 0.35; return true; }
            if (!C.Bounded && C.Period == 0) return false;
            double lo = C.Bounded ? C.Lo : 0, hi = C.Bounded ? C.Hi : C.Period, r = 0;
            List<double> at = C.Steps(lo, hi, tol);
            foreach (double t in at) r = Math.Max(r, Far(C.At(t)));
            Su = StepRound.Turn(Math.Max(r, tol), tol);
            Sv = (hi - lo) / Math.Max(1, at.Count - 1);
            double little = 1e-6 * (1 + r);
            if (C.Bounded && Far(C.At(lo)) < little) Lowest = lo;
            if (C.Bounded && Far(C.At(hi)) < little) Highest = hi;
            Exact = false;
            return true;
        }

        public override Vec3 At(double u, double v)
        {
            if (C.Bounded && Pv > 0 && (v < C.Lo || v > C.Hi)) v -= Pv * Math.Floor((v - C.Lo) / Pv);
            Vec3 d = C.At(v) - O;
            double c = Math.Cos(u), s = Math.Sin(u);
            return O + d * c + Z.Cross(d) * s + Z * (Z.Dot(d) * (1 - c));
        }

        public override void Find(Vec3 p, ref double u, ref double v)
        {
            Vec3 d = p - O;
            double h = d.Dot(Z), r = (d - Z * h).Length;
            StepLine l = C as StepLine;
            if (l != null)
            {
                double c = l.D.Dot(Z);
                if (Math.Abs(c) > 1e-6) v = (h - (l.O - O).Dot(Z)) / c;
                else { double a = Far(l.At(1)) - Far(l.At(0)); v = Math.Abs(a) < 1e-12 ? 0 : (r - Far(l.At(0))) / a; }
            }
            else v = C.Near(O, Z, h, r);
            Vec3 q = C.At(v);
            u = Far(q) < 1e-9 ? 0 : Angle(p) - Angle(q);
        }

        public override bool Blind(Vec3 p) { return Far(p) < 1e-6 * (1 + (p - O).Length); }
    }

    sealed class StepNet : StepSurface
    {
        public int Du, Dv;
        public readonly List<Vec3[]> P = new List<Vec3[]>();
        public readonly List<double[]> W = new List<double[]>();
        public List<double> Ku, Kv;
        double[] ku, kv, gu, gv;
        double little;
        double u0, u1, v0, v1;
        Vec3[,] grid;

        public override bool Ready(double tol)
        {
            Exact = false;
            int m = P.Count, n = P[0].Length;
            foreach (Vec3[] r in P) if (r.Length != n) return false;
            if (Du < 1 || Dv < 1 || Du > 25 || Dv > 25 || Ku.Count < m + Du + 1 || Kv.Count < n + Dv + 1) return false;
            ku = Ku.ToArray(); kv = Kv.ToArray();
            u0 = ku[Du]; u1 = ku[m]; v0 = kv[Dv]; v1 = kv[n];
            if (!(u1 > u0) || !(v1 > v0)) return false;
            gu = Marks(ku, u0, u1, Du); gv = Marks(kv, v0, v1, Dv);
            grid = new Vec3[gu.Length, gv.Length];
            double big = 0;
            for (int i = 0; i < gu.Length; i++) for (int j = 0; j < gv.Length; j++) { grid[i, j] = At(gu[i], gv[j]); big = Math.Max(big, (grid[i, j] - grid[0, 0]).Length); }
            double close = little = 1e-6 * (big + 1e-9);
            bool cu = true, cv = true, pl = true, ph = true, ql = true, qh = true;
            for (int j = 0; j < gv.Length; j++) { cu &= (grid[0, j] - grid[gu.Length - 1, j]).Length < close; ql &= (grid[0, j] - grid[0, 0]).Length < close; qh &= (grid[gu.Length - 1, j] - grid[gu.Length - 1, 0]).Length < close; }
            for (int i = 0; i < gu.Length; i++) { cv &= (grid[i, 0] - grid[i, gv.Length - 1]).Length < close; pl &= (grid[i, 0] - grid[0, 0]).Length < close; ph &= (grid[i, gv.Length - 1] - grid[0, gv.Length - 1]).Length < close; }
            if (cu) Pu = u1 - u0;
            if (cv) Pv = v1 - v0;
            if (pl) Lowest = v0;
            if (ph) Highest = v1;
            if (ql) Left = u0;
            if (qh) Right = u1;
            Su = (u1 - u0) / Count(true, tol);
            Sv = (v1 - v0) / Count(false, tol);
            return true;
        }

        public override bool Blind(Vec3 p) { return !double.IsNaN(Lowest) && (p - grid[0, 0]).Length < 10 * little || !double.IsNaN(Highest) && (p - grid[0, gv.Length - 1]).Length < 10 * little; }
        public override bool Dead(Vec3 p) { return !double.IsNaN(Left) && (p - grid[0, 0]).Length < 10 * little || !double.IsNaN(Right) && (p - grid[gu.Length - 1, 0]).Length < 10 * little; }

        int Count(bool along, double tol)
        {
            int n = along ? gu.Length : gv.Length, m = along ? gv.Length : gu.Length;
            double worst = 0;
            for (int j = 0; j < m; j += Math.Max(1, m / 6))
                for (int i = 1; i + 1 < n; i++)
                {
                    Vec3 a = along ? grid[i - 1, j] : grid[j, i - 1], b = along ? grid[i, j] : grid[j, i], c = along ? grid[i + 1, j] : grid[j, i + 1];
                    worst = Math.Max(worst, StepCurve.Off(b, a, c));
                }
            double f = Math.Sqrt(worst / 4 / tol);
            return Math.Max(1, Math.Min(400, (int)Math.Ceiling((n - 1) * f)));
        }

        static double[] Marks(double[] k, double a, double b, int degree)
        {
            List<double> at = new List<double> { a };
            foreach (double x in k) if (x > at[at.Count - 1] + 1e-12 * (b - a) && x < b - 1e-12 * (b - a)) at.Add(x);
            at.Add(b);
            int n = Math.Max(degree == 1 ? 1 : 3, (int)Math.Ceiling(9.0 / at.Count));
            if (at.Count > 40) n = degree == 1 ? 1 : 2;
            List<double> l = new List<double>();
            for (int i = 0; i + 1 < at.Count; i++) for (int j = 0; j < n; j++) l.Add(at[i] + (at[i + 1] - at[i]) * j / n);
            l.Add(b);
            return l.ToArray();
        }

        static void Basis(double[] k, int span, int degree, double t, double[] n)
        {
            double[] left = new double[degree + 1], right = new double[degree + 1];
            n[0] = 1;
            for (int j = 1; j <= degree; j++)
            {
                left[j] = t - k[span + 1 - j];
                right[j] = k[span + j] - t;
                double saved = 0;
                for (int r = 0; r < j; r++)
                {
                    double d = right[r + 1] + left[j - r], x = d == 0 ? 0 : n[r] / d;
                    n[r] = saved + right[r + 1] * x;
                    saved = left[j - r] * x;
                }
                n[j] = saved;
            }
        }

        double Fold(double t, double a, double b, double period)
        {
            if (period > 0 && (t < a || t > b)) t -= period * Math.Floor((t - a) / period);
            return Math.Max(a, Math.Min(b, t));
        }

        public override Vec3 At(double u, double v)
        {
            u = Fold(u, u0, u1, Pu);
            v = Fold(v, v0, v1, Pv);
            int su = StepSpline.Span(ku, P.Count, Du, u), sv = StepSpline.Span(kv, P[0].Length, Dv, v);
            double[] nu = new double[Du + 1], nv = new double[Dv + 1];
            Basis(ku, su, Du, u, nu);
            Basis(kv, sv, Dv, v, nv);
            double x = 0, y = 0, z = 0, w = 0;
            for (int i = 0; i <= Du; i++)
            {
                Vec3[] row = P[su - Du + i];
                double[] weight = W[su - Du + i];
                for (int j = 0; j <= Dv; j++)
                {
                    double f = nu[i] * nv[j] * weight[sv - Dv + j];
                    Vec3 p = row[sv - Dv + j];
                    x += f * p.X; y += f * p.Y; z += f * p.Z; w += f;
                }
            }
            return new Vec3(x / w, y / w, z / w);
        }

        public override void Find(Vec3 p, ref double u, ref double v)
        {
            double best = double.MaxValue, bu = u0, bv = v0;
            if (!double.IsNaN(u) && !double.IsNaN(v))
            {
                bu = Fold(u, u0, u1, Pu); bv = Fold(v, v0, v1, Pv);
                best = Closer(p, ref bu, ref bv);
                if (best < 1e-5) { u = bu; v = bv; return; }
            }
            List<double[]> tries = new List<double[]>();
            for (int i = 0; i < gu.Length; i++)
                for (int j = 0; j < gv.Length; j++)
                {
                    double d = (grid[i, j] - p).Length;
                    if (tries.Count < 3) tries.Add(new[] { d, gu[i], gv[j] });
                    else { int k = tries[0][0] > tries[1][0] ? 0 : 1; if (tries[2][0] > tries[k][0]) k = 2; if (d < tries[k][0]) tries[k] = new[] { d, gu[i], gv[j] }; }
                }
            tries.Sort(delegate(double[] a, double[] b) { return a[0].CompareTo(b[0]); });
            foreach (double[] t in tries)
            {
                double x = t[1], y = t[2], d = Closer(p, ref x, ref y);
                if (d < best - 1e-9) { best = d; bu = x; bv = y; }
                if (best < 1e-6) break;
            }
            u = bu;
            v = bv;
        }

        double Closer(Vec3 p, ref double u, ref double v)
        {
            double hu = 1e-5 * (u1 - u0), hv = 1e-5 * (v1 - v0), d = (At(u, v) - p).Length;
            for (int i = 0; i < 24 && d > 1e-9; i++)
            {
                double ua = Pu > 0 ? u - hu : Math.Max(u0, u - hu), ub = Pu > 0 ? u + hu : Math.Min(u1, u + hu), va = Pv > 0 ? v - hv : Math.Max(v0, v - hv), vb = Pv > 0 ? v + hv : Math.Min(v1, v + hv);
                Vec3 q = At(u, v), a = (At(ub, v) - At(ua, v)) / (ub - ua), b = (At(u, vb) - At(u, va)) / (vb - va), e = p - q;
                double aa = a.Dot(a), bb = b.Dot(b), ab = a.Dot(b), ea = e.Dot(a), eb = e.Dot(b), n = aa * bb - ab * ab, du, dv;
                if (n > 1e-14 * aa * bb) { du = (ea * bb - eb * ab) / n; dv = (eb * aa - ea * ab) / n; }
                else { du = aa > 0 ? ea / aa : 0; dv = 0; if (bb > aa) { du = 0; dv = eb / bb; } }
                double f = 1;
                bool better = false;
                for (int k = 0; k < 8; k++, f /= 2)
                {
                    double x = Pu > 0 ? u + f * du : Math.Max(u0, Math.Min(u1, u + f * du)), y = Pv > 0 ? v + f * dv : Math.Max(v0, Math.Min(v1, v + f * dv)), g = (At(x, y) - p).Length;
                    if (g >= d) continue;
                    better = d - g > 1e-12;
                    u = x; v = y; d = g;
                    break;
                }
                if (!better) break;
            }
            u = Fold(u, u0, u1, Pu);
            v = Fold(v, v0, v1, Pv);
            return d;
        }
    }

    sealed class StepOver : StepSurface
    {
        public StepSurface S;
        public override Vec3 At(double u, double v) { return S.At(v, u); }
        public override void Find(Vec3 p, ref double u, ref double v) { S.Find(p, ref v, ref u); }
        public override bool Blind(Vec3 p) { return S.Dead(p); }
    }

    static class StepFill
    {
        sealed class Ring
        {
            public readonly List<double> U = new List<double>(), V = new List<double>();
            public readonly List<int> Id = new List<int>();
            public int Wu, Wv;
            public double Area { get { double a = 0; for (int i = 0; i < U.Count; i++) { int j = (i + 1) % U.Count; a += U[i] * V[j] - U[j] * V[i]; } return a / 2; } }
            public double Mean { get { double a = 0; foreach (double v in V) a += v; return a / V.Count; } }
            public void Add(double u, double v, int id) { U.Add(u); V.Add(v); Id.Add(id); }
            public void Turn() { U.Reverse(); V.Reverse(); Id.Reverse(); Wu = -Wu; Wv = -Wv; }

            public void Roll(int k, double period)
            {
                if (k == 0) return;
                List<double> u = U.GetRange(0, k), v = V.GetRange(0, k);
                List<int> id = Id.GetRange(0, k);
                U.RemoveRange(0, k); V.RemoveRange(0, k); Id.RemoveRange(0, k);
                foreach (double x in u) U.Add(x + Wu * period);
                V.AddRange(v);
                Id.AddRange(id);
            }
        }

        public static bool Do(StepSurface s, List<List<Vec3>> rings, double tol, out List<Vec3> pts, out List<int[]> tris)
        {
            pts = new List<Vec3>();
            tris = new List<int[]>();
            StepBall ball = s as StepBall;
            if (ball != null)
            {
                if (rings.Count == 0) { Closed(s, ball, tol, pts, tris); return true; }
                Vec3 way = new Vec3(0, 0, 0);
                foreach (List<Vec3> r in rings)
                {
                    Vec3 a = new Vec3(0, 0, 0);
                    for (int i = 0; i < r.Count; i++) a = a + (r[i] - ball.F.O).Cross(r[(i + 1) % r.Count] - ball.F.O);
                    if (a.Length > way.Length) way = a;
                }
                if (way.Length < 1e-14) return false;
                ball.Aim(way.Normalized);
            }
            if (rings.Count == 0) { if (s is StepRing) { Closed(s, null, tol, pts, tris); return true; } return false; }
            List<Ring> all = new List<Ring>();
            if (rings.Exists(delegate(List<Vec3> r) { return r.Exists(delegate(Vec3 p) { return s.Dead(p); }); })) s = new StepOver { S = s, Pu = s.Pv, Pv = s.Pu, Su = s.Sv, Sv = s.Su, Lowest = s.Left, Highest = s.Right, Left = s.Lowest, Right = s.Highest, Exact = s.Exact };
            bool over = s is StepOver;
            if (over) foreach (List<Vec3> r in rings) r.Reverse();
            foreach (List<Vec3> r in rings)
            {
                Ring k = Trace(s, r, pts);
                if (k != null) all.Add(k);
            }
            all.RemoveAll(delegate(Ring r) { return r.Wu == 0 && r.Wv == 0 && Math.Abs(r.Area) < 1e-9 * (s.Su * s.Sv) && all.Count > 1; });
            if (all.Count == 0) return false;
            bool swap = !all.Exists(delegate(Ring r) { return r.Wu != 0; }) && all.Exists(delegate(Ring r) { return r.Wv != 0; });
            if (swap)
                foreach (Ring r in all)
                {
                    for (int i = 0; i < r.U.Count; i++) { double t = r.U[i]; r.U[i] = r.V[i]; r.V[i] = t; }
                    int w = r.Wu;
                    r.Wu = r.Wv;
                    r.Wv = w;
                    r.Turn();
                }
            double pu = swap ? s.Pv : s.Pu, pv = swap ? s.Pu : s.Pv, low = double.MaxValue, high = -double.MaxValue;
            foreach (Ring r in all) foreach (double v in r.V) { low = Math.Min(low, v); high = Math.Max(high, v); }
            if (!swap) s.Scale(high - low);
            double su = swap ? s.Sv : s.Su, sv = swap ? s.Su : s.Sv;
            List<Ring> round = all.FindAll(delegate(Ring r) { return r.Wu != 0; }), flat = all.FindAll(delegate(Ring r) { return r.Wu == 0; });
            Func<double, double, Vec3> at = delegate(double u, double v) { return swap ? s.At(v, u) : s.At(u, v); };
            List<List<Ring>> groups = new List<List<Ring>>();
            if (round.Count > 0)
            {
                if (round.Count % 2 == 0 && round.FindAll(delegate(Ring r) { return r.Wu > 0; }).Count != round.Count / 2)
                {
                    round.Sort(delegate(Ring a, Ring b) { return a.Mean.CompareTo(b.Mean); });
                    for (int i = 0; i < round.Count; i++) if (round[i].Wu > 0 != (i % 2 == 0)) round[i].Turn();
                }
                List<Ring> ups = round.FindAll(delegate(Ring r) { return r.Wu > 0; }), downs = round.FindAll(delegate(Ring r) { return r.Wu < 0; });
                ups.Sort(delegate(Ring a, Ring b) { return a.Mean.CompareTo(b.Mean); });
                downs.Sort(delegate(Ring a, Ring b) { return a.Mean.CompareTo(b.Mean); });
                double least = swap ? s.Left : s.Lowest, most = swap ? s.Right : s.Highest;
                while (ups.Count > 0 || downs.Count > 0)
                {
                    Ring a = ups.Count > 0 ? ups[0] : null, d = null;
                    if (a != null)
                    {
                        ups.RemoveAt(0);
                        d = downs.Find(delegate(Ring r) { return r.Mean >= a.Mean; });
                        if (d == null && double.IsNaN(most) && downs.Count > 0) d = downs[0];
                        if (d == null && pv > 0 && downs.Count > 0) d = downs[0];
                    }
                    else d = downs[0];
                    if (d != null) downs.Remove(d);
                    if (a != null && d != null && pv > 0) while (d.Mean < a.Mean) for (int i = 0; i < d.V.Count; i++) d.V[i] += pv;
                    double tip = a == null ? least : d == null ? most : double.NaN;
                    if ((a == null || d == null) && double.IsNaN(tip))
                    {
                        tip = a == null ? most : least;
                        if (double.IsNaN(tip)) return false;
                        if (a == null) { a = d; d = null; } else { d = a; a = null; }
                        (a ?? d).Turn();
                    }
                    int meet = Open(a, d, tip, pu, su, sv, all);
                    groups.Add(new List<Ring> { Strip(a, d, tip, pu, su, sv, at, pts, tol, meet) });
                }
            }
            else
            {
                flat.Sort(delegate(Ring a, Ring b) { return Math.Abs(b.Area).CompareTo(Math.Abs(a.Area)); });
                if (flat[0].Area < 0) foreach (Ring r in flat) r.Turn();
                foreach (Ring r in flat.FindAll(delegate(Ring x) { return x == flat[0] || x.Area > 0 && !(s is StepPlane); })) groups.Add(new List<Ring> { r });
            }
            foreach (Ring h in flat)
            {
                if (groups.Exists(delegate(List<Ring> g) { return g[0] == h; })) continue;
                bool put = false;
                foreach (List<Ring> g in groups)
                {
                    for (int k = -2; k <= 2 && !put; k++)
                        for (int j = pv > 0 ? -1 : 0; j <= (pv > 0 ? 1 : 0) && !put; j++)
                        {
                            if (k != 0 && pu <= 0) continue;
                            if (!Within(g[0], h.U[0] + k * pu, h.V[0] + j * pv)) continue;
                            for (int i = 0; i < h.U.Count; i++) { h.U[i] += k * pu; h.V[i] += j * pv; }
                            g.Add(h);
                            put = true;
                        }
                    if (put) break;
                }
                if (!put && groups.Count > 0) groups[0].Add(h);
            }
            foreach (List<Ring> g in groups) Fill(s, g, su, sv, at, swap != over, tol, pts, tris);
            return tris.Count > 0;
        }

        static bool Within(Ring r, double u, double v)
        {
            bool odd = false;
            for (int i = 0, j = r.U.Count - 1; i < r.U.Count; j = i++)
                if (r.V[i] > v != r.V[j] > v && u < (r.U[j] - r.U[i]) * (v - r.V[i]) / (r.V[j] - r.V[i]) + r.U[i]) odd = !odd;
            return odd;
        }

        static Ring Trace(StepSurface s, List<Vec3> loop, List<Vec3> pts)
        {
            int n = loop.Count, tip = loop.FindLastIndex(delegate(Vec3 p) { return s.Blind(p); });
            if (tip >= 0 && tip < n - 1) { loop = new List<Vec3>(loop); loop.AddRange(loop.GetRange(0, tip + 1)); loop.RemoveRange(0, tip + 1); }
            double[] u = new double[n], v = new double[n];
            bool[] blind = new bool[n];
            double pu = double.NaN, pv = double.NaN;
            int first = -1;
            for (int i = 0; i < n; i++)
            {
                double a = pu, c = pv;
                s.Find(loop[i], ref a, ref c);
                blind[i] = tip >= 0 && s.Blind(loop[i]);
                if (!double.IsNaN(pv) && s.Pv > 0) c += s.Pv * Math.Round((pv - c) / s.Pv);
                v[i] = c;
                if (blind[i]) continue;
                if (first < 0) first = i;
                if (!double.IsNaN(pu) && s.Pu > 0) a += s.Pu * Math.Round((pu - a) / s.Pu);
                u[i] = pu = a;
                pv = c;
            }
            if (first < 0) return null;
            Ring r = new Ring();
            if (tip < 0 && s.Pu > 0) r.Wu = (int)Math.Round((pu + Close(u[first] - pu, s.Pu) - u[first]) / s.Pu);
            if (tip < 0 && s.Pv > 0) r.Wv = (int)Math.Round((pv + Close(v[first] - pv, s.Pv) - v[first]) / s.Pv);
            int start = pts.Count;
            pts.AddRange(loop);
            double before = u[first];
            for (int i = 0; i < n; i++)
            {
                if (!blind[i]) { r.Add(before = u[i], v[i], start + i); continue; }
                double after = u[first];
                for (int j = i + 1; j < n; j++) if (!blind[j]) { after = u[j]; break; }
                r.Add(before, v[i], start + i);
                if (Math.Abs(after - before) > 1e-12) r.Add(after, v[i], start + i);
                before = after;
            }
            return r;
        }

        static double Close(double d, double period) { return d - period * Math.Round(d / period); }

        static Ring Strip(Ring a, Ring d, double tip, double pu, double su, double sv, Func<double, double, Vec3> at, List<Vec3> pts, double tol, int meet)
        {
            Ring r = new Ring();
            if (a == null)
            {
                double u0 = d.U[0], u1 = u0 - pu;
                int top = Tip(tip, u0, at, pts);
                r.Add(u1, tip, top);
                r.Add(u0, tip, top);
                List<int> seam = Seam(u0, tip, u0, d.V[0], top, d.Id[0], su, sv, at, pts, tol);
                Along(r, seam, u0, tip, u0, d.V[0]);
                for (int i = 0; i < d.U.Count; i++) r.Add(d.U[i], d.V[i], d.Id[i]);
                r.Add(u1, d.V[0], d.Id[0]);
                seam.Reverse();
                Along(r, seam, u1, d.V[0], u1, tip);
                return r;
            }
            double s0 = a.U[0], s1 = s0 + pu;
            for (int i = 0; i < a.U.Count; i++) r.Add(a.U[i], a.V[i], a.Id[i]);
            r.Add(s1, a.V[0], a.Id[0]);
            if (d == null)
            {
                int top = Tip(tip, s0, at, pts);
                List<int> seam = Seam(s1, a.V[0], s1, tip, a.Id[0], top, su, sv, at, pts, tol);
                Along(r, seam, s1, a.V[0], s1, tip);
                r.Add(s1, tip, top);
                r.Add(s0, tip, top);
                seam.Reverse();
                Along(r, seam, s0, tip, s0, a.V[0]);
                return r;
            }
            int best = 0;
            double near = double.MaxValue;
            if (meet >= 0) best = meet;
            else for (int i = 0; i < d.U.Count; i++) { double g = Math.Abs(Close(d.U[i] - s1, pu)); if (g < near) { near = g; best = i; } }
            double b0 = s1 + Close(d.U[best] - s1, pu), shift = b0 - d.U[best];
            List<int> cut = Seam(s1, a.V[0], b0, d.V[best], a.Id[0], d.Id[best], su, sv, at, pts, tol);
            Along(r, cut, s1, a.V[0], b0, d.V[best]);
            for (int k = 0; k < d.U.Count; k++) { int i = (best + k) % d.U.Count; r.Add(d.U[i] + shift - (i < best ? pu : 0), d.V[i], d.Id[i]); }
            r.Add(b0 - pu, d.V[best], d.Id[best]);
            cut.Reverse();
            Along(r, cut, b0 - pu, d.V[best], s0, a.V[0]);
            return r;
        }

        static int Open(Ring a, Ring d, double tip, double pu, double su, double sv, List<Ring> all)
        {
            Ring from = a ?? d;
            List<double[]> ways = new List<double[]>();
            int step = Math.Max(1, from.U.Count / 300);
            for (int i = 0; i < from.U.Count; i += step)
            {
                double u = from.U[i], v = from.V[i], x = u, y = tip, best = double.MaxValue, meet = -1;
                if (a != null && d != null)
                    for (int j = 0; j < d.U.Count; j++)
                    {
                        double du = Close(d.U[j] - u, pu), far = du * du / su / su + (d.V[j] - v) * (d.V[j] - v) / sv / sv;
                        if (far < best) { best = far; x = u + du; y = d.V[j]; meet = j; }
                    }
                else best = (tip - v) * (tip - v) / sv / sv;
                ways.Add(new[] { best, i, u, v, x, y, meet });
            }
            ways.Sort(delegate(double[] p, double[] q) { return p[0].CompareTo(q[0]); });
            foreach (double[] w in ways)
                if (Clear(w[2], w[3], w[4], w[5], all, pu, su, sv)) { from.Roll((int)w[1], pu); return (int)w[6]; }
            from.Roll((int)ways[0][1], pu);
            return (int)ways[0][6];
        }

        static bool Clear(double u0, double v0, double u1, double v1, List<Ring> all, double pu, double su, double sv)
        {
            double lo = Math.Min(u0, u1), hi = Math.Max(u0, u1);
            foreach (Ring r in all)
                for (int i = 0; i < r.U.Count; i++)
                {
                    int j = (i + 1) % r.U.Count;
                    double a = r.U[i], b = r.U[j] + (j == 0 ? r.Wu * pu : 0), c = r.V[i], d = r.V[j], low = Math.Min(a, b), high = Math.Max(a, b);
                    if (Math.Max(c, d) < Math.Min(v0, v1) || Math.Min(c, d) > Math.Max(v0, v1)) continue;
                    for (double k = Math.Ceiling((lo - high) / pu - 1e-9) * pu; low + k <= hi + 1e-9; k += pu)
                        if (Meets(u0 / su, v0 / sv, u1 / su, v1 / sv, (a + k) / su, c / sv, (b + k) / su, d / sv)) return false;
                }
            return true;
        }

        static bool Meets(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
        {
            double l = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            if (l < 1e-12) return false;
            double c = ((bx - ax) * (cy - ay) - (by - ay) * (cx - ax)) / l, d = ((bx - ax) * (dy - ay) - (by - ay) * (dx - ax)) / l;
            double t = ((cx - ax) * (bx - ax) + (cy - ay) * (by - ay)) / (l * l);
            if (Math.Abs(c) < 1e-7 && t > 1e-7 && t < 1 - 1e-7) return true;
            if (c > 0 == d > 0 || Math.Abs(c) < 1e-7 || Math.Abs(d) < 1e-7) return false;
            double f = c / (c - d), x = cx + (dx - cx) * f, y = cy + (dy - cy) * f;
            t = ((x - ax) * (bx - ax) + (y - ay) * (by - ay)) / (l * l);
            return t > 1e-7 && t < 1 - 1e-7;
        }

        static int Tip(double v, double u, Func<double, double, Vec3> at, List<Vec3> pts) { pts.Add(at(u, v)); return pts.Count - 1; }

        static List<int> Seam(double u0, double v0, double u1, double v1, int from, int to, double su, double sv, Func<double, double, Vec3> at, List<Vec3> pts, double tol)
        {
            List<int> l = new List<int>();
            int n = 1;
            for (; n < 64; n *= 2)
            {
                bool good = true;
                Vec3 p = pts[from];
                for (int i = 1; i <= n && good; i++)
                {
                    Vec3 q = i == n ? pts[to] : at(u0 + (u1 - u0) * i / n, v0 + (v1 - v0) * i / n), m = at(u0 + (u1 - u0) * (i - 0.5) / n, v0 + (v1 - v0) * (i - 0.5) / n);
                    good = StepCurve.Off(m, p, q) <= tol;
                    p = q;
                }
                if (good) break;
            }
            for (int i = 1; i < n; i++) { pts.Add(at(u0 + (u1 - u0) * i / n, v0 + (v1 - v0) * i / n)); l.Add(pts.Count - 1); }
            return l;
        }

        static void Along(Ring r, List<int> seam, double u0, double v0, double u1, double v1)
        {
            for (int i = 0; i < seam.Count; i++) { double t = (i + 1.0) / (seam.Count + 1); r.Add(u0 + (u1 - u0) * t, v0 + (v1 - v0) * t, seam[i]); }
        }

        static void Closed(StepSurface s, StepBall ball, double tol, List<Vec3> pts, List<int[]> tris)
        {
            int n = Math.Max(8, (int)Math.Ceiling(2 * Math.PI / (ball != null ? 2 * s.Su : s.Su))), m = ball != null ? Math.Max(4, n / 2) : Math.Max(8, (int)Math.Ceiling(2 * Math.PI / s.Sv));
            for (int i = 0; i < n; i++)
                for (int j = 0; j <= m; j++)
                {
                    double u = 2 * Math.PI * i / n;
                    if (ball != null) { double v = -Math.PI / 2 + Math.PI * j / m; pts.Add(ball.F.Out(ball.R * Math.Cos(v) * Math.Cos(u), ball.R * Math.Cos(v) * Math.Sin(u), ball.R * Math.Sin(v))); }
                    else pts.Add(s.At(u, 2 * Math.PI * (j % m) / m));
                }
            if (ball != null) for (int i = 1; i < n; i++) { pts[i * (m + 1)] = pts[0]; pts[i * (m + 1) + m] = pts[m]; }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++)
                {
                    int a = i * (m + 1) + j, b = ((i + 1) % n) * (m + 1) + j;
                    if (ball == null || j > 0) tris.Add(new[] { a, b, b + 1 });
                    if (ball == null || j < m - 1) tris.Add(new[] { a, b + 1, a + 1 });
                    if (ball != null && j == 0) { }
                }
        }

        static void Fill(StepSurface s, List<Ring> g, double su, double sv, Func<double, double, Vec3> at, bool swap, double tol, List<Vec3> pts, List<int[]> tris)
        {
            List<List<Vec2>> flat = new List<List<Vec2>>();
            List<int> id = new List<int>();
            List<double> us = new List<double>(), vs = new List<double>();
            foreach (Ring r in g)
            {
                List<Vec2> l = new List<Vec2>();
                for (int i = 0; i < r.U.Count; i++) { l.Add(new Vec2(r.U[i] / su, r.V[i] / sv)); id.Add(r.Id[i]); us.Add(r.U[i]); vs.Add(r.V[i]); }
                flat.Add(l);
            }
            List<Vec2> p;
            List<int[]> t;
            if (!Ears.WithHoles(flat, out p, out t) && !Whole(p, t, flat))
            {
                bool good = false;
                for (int k = 1; k < 5 && !good; k++)
                {
                    double c = Math.Cos(0.7 * k), q = Math.Sin(0.7 * k);
                    List<List<Vec2>> turned = flat.ConvertAll(delegate(List<Vec2> l) { return l.ConvertAll(delegate(Vec2 x) { return new Vec2(c * x.X - q * x.Y, q * x.X + c * x.Y); }); });
                    good = Ears.WithHoles(turned, out p, out t) || Whole(p, t, turned);
                }
                if (!good) return;
            }
            if (!(s is StepPlane)) Smooth(t, id, us, vs, su, sv, at, s.Exact, tol, pts, (swap ? s.Pv : s.Pu) / 4, (swap ? s.Pu : s.Pv) / 4);
            foreach (int[] k in t) tris.Add(swap ? new[] { id[k[0]], id[k[2]], id[k[1]] } : new[] { id[k[0]], id[k[1]], id[k[2]] });
        }

        static bool Whole(List<Vec2> p, List<int[]> t, List<List<Vec2>> rings)
        {
            if (t == null) return false;
            double want = 0, got = 0, back = 0;
            for (int i = 0; i < rings.Count; i++) want += (i == 0 ? 1 : -1) * Math.Abs(Shape2D.SignedArea(rings[i]));
            foreach (int[] k in t) { double c = (p[k[1]] - p[k[0]]).Cross(p[k[2]] - p[k[0]]) / 2; got += c; if (c < 0) back -= c; }
            return back < 0.02 * want && Math.Abs(got - want) < 0.05 * want;
        }

        static long Key(int a, int b) { return ((long)a << 32) | (uint)b; }

        static void Smooth(List<int[]> t, List<int> id, List<double> us, List<double> vs, double su, double sv, Func<double, double, Vec3> at, bool exact, double tol, List<Vec3> pts, double wide, double tall)
        {
            Dictionary<long, int> side = new Dictionary<long, int>(3 * t.Count, LongKeys.Mixed);
            for (int i = 0; i < t.Count; i++) for (int k = 0; k < 3; k++) side[Key(t[i][k], t[i][(k + 1) % 3])] = i;
            Queue<long> todo = new Queue<long>();
            foreach (KeyValuePair<long, int> e in side) if ((int)(e.Key >> 32) < (int)(e.Key & 0xFFFFFFFF)) todo.Enqueue(e.Key);
            int most = 1500 * t.Count + 4000, added = 0, room = 60 * t.Count + 6000;
            bool settled = false;
            for (int turn = 0; turn < most || !settled; turn++)
            {
                if (todo.Count == 0 || !settled && turn >= most)
                {
                    if (settled) break;
                    settled = true;
                    turn = 0;
                    most = 20 * room;
                    todo.Clear();
                    foreach (KeyValuePair<long, int> e in side) if ((int)(e.Key >> 32) < (int)(e.Key & 0xFFFFFFFF)) todo.Enqueue(e.Key);
                    if (todo.Count == 0) break;
                }
                long key = todo.Dequeue();
                int a = (int)(key >> 32), b = (int)(key & 0xFFFFFFFF), i, j;
                if (!side.TryGetValue(Key(a, b), out i) || !side.TryGetValue(Key(b, a), out j)) continue;
                int c = Third(t[i], a, b), d = Third(t[j], b, a);
                if (Flip(a, b, c, d, us, vs, su, sv))
                {
                    t[i] = new[] { c, a, d };
                    t[j] = new[] { c, d, b };
                    side.Remove(Key(a, b));
                    side.Remove(Key(b, a));
                    side[Key(c, a)] = i; side[Key(a, d)] = i; side[Key(d, c)] = i;
                    side[Key(c, d)] = j; side[Key(d, b)] = j; side[Key(b, c)] = j;
                    Push(todo, a, c); Push(todo, a, d); Push(todo, b, c); Push(todo, b, d); Push(todo, c, d);
                    continue;
                }
                if (!settled || added >= room) continue;
                Vec3 p = pts[id[a]], q = pts[id[b]];
                double u = (us[a] + us[b]) / 2, v = (vs[a] + vs[b]) / 2;
                Vec3 m = at(u, v);
                bool far = StepCurve.Off(m, p, q) > tol || wide > 0 && Math.Abs(us[a] - us[b]) > wide || tall > 0 && Math.Abs(vs[a] - vs[b]) > tall;
                if (!far && !exact) far = StepCurve.Off(at((us[a] + u) / 2, (vs[a] + v) / 2), p, q) > tol || StepCurve.Off(at((us[b] + u) / 2, (vs[b] + v) / 2), p, q) > tol;
                if (!far) continue;
                int n = id.Count;
                id.Add(pts.Count);
                pts.Add(m);
                us.Add(u);
                vs.Add(v);
                added++;
                int x = t.Count, y = x + 1;
                t[i] = new[] { a, n, c };
                t[j] = new[] { n, a, d };
                t.Add(new[] { n, b, c });
                t.Add(new[] { b, n, d });
                side.Remove(Key(a, b));
                side.Remove(Key(b, a));
                side[Key(a, n)] = i; side[Key(n, c)] = i; side[Key(c, a)] = i;
                side[Key(n, a)] = j; side[Key(a, d)] = j; side[Key(d, n)] = j;
                side[Key(n, b)] = x; side[Key(b, c)] = x; side[Key(c, n)] = x;
                side[Key(b, n)] = y; side[Key(n, d)] = y; side[Key(d, b)] = y;
                Push(todo, a, n); Push(todo, n, b); Push(todo, n, c); Push(todo, n, d); Push(todo, a, c); Push(todo, b, c); Push(todo, a, d); Push(todo, b, d);
            }
        }

        static void Push(Queue<long> q, int a, int b) { q.Enqueue(a < b ? Key(a, b) : Key(b, a)); }

        static int Third(int[] t, int a, int b) { return t[0] != a && t[0] != b ? t[0] : t[1] != a && t[1] != b ? t[1] : t[2]; }

        static bool Flip(int a, int b, int c, int d, List<double> us, List<double> vs, double su, double sv)
        {
            double ax = us[a] / su, ay = vs[a] / sv, bx = us[b] / su, by = vs[b] / sv, cx = us[c] / su, cy = vs[c] / sv, dx = us[d] / su, dy = vs[d] / sv;
            double o1 = (dx - cx) * (ay - cy) - (dy - cy) * (ax - cx), o2 = (bx - cx) * (dy - cy) - (by - cy) * (dx - cx);
            double size = (Math.Abs(ax - bx) + Math.Abs(ay - by)) * (Math.Abs(cx - dx) + Math.Abs(cy - dy));
            if (!(o1 < -1e-9 * size) && !(o1 > 1e-9 * size)) return false;
            double t1 = (ax - cx) * (dy - cy) - (ay - cy) * (dx - cx), t2 = (dx - cx) * (by - cy) - (dy - cy) * (bx - cx);
            if (!(t1 > 1e-9 * size) || !(t2 > 1e-9 * size)) return false;
            double x1 = ax - cx, y1 = ay - cy, x2 = bx - cx, y2 = by - cy, x3 = ax - dx, y3 = ay - dy, x4 = bx - dx, y4 = by - dy;
            double dot1 = x1 * x2 + y1 * y2, cross1 = Math.Abs(x1 * y2 - y1 * x2), dot2 = x3 * x4 + y3 * y4, cross2 = Math.Abs(x3 * y4 - y3 * x4);
            return dot1 * cross2 + cross1 * dot2 < -1e-9 * (Math.Abs(dot1 * cross2) + Math.Abs(cross1 * dot2) + 1e-30);
        }
    }
}
