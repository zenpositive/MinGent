using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace MinGent.Workspace
{
    public sealed class MeshIndex
    {
        public readonly Mesh Mesh;
        public readonly Box3 Bounds;
        internal readonly Vec3[] A, E1, E2, N;
        internal readonly double[] Area;
        internal readonly double[] Box;
        internal readonly int[] Left, Right, Start, Count, Ids;
        internal readonly int Nodes;
        int touching;

        internal bool Touching
        {
            get
            {
                if (touching == 0)
                {
                    touching = 1;
                    int n = Mesh.Triangles.Count, step = Math.Max(1, n / 3000);
                    for (int i = 0; i < n && touching == 1; i += step)
                    {
                        double t;
                        int hit;
                        if (Area[i] < 1e-6) continue;
                        Vec3 mid = A[i] + (E1[i] + E2[i]) / 3;
                        if (Ray(mid + N[i] * 2e-4, -N[i], 4e-4, i, out t, out hit) && N[hit].Dot(N[i]) < -0.5) touching = 2;
                    }
                }
                return touching == 2;
            }
        }

        public MeshIndex(Mesh mesh)
        {
            Mesh = mesh;
            int n = mesh.Triangles.Count;
            A = new Vec3[n]; E1 = new Vec3[n]; E2 = new Vec3[n]; N = new Vec3[n]; Area = new double[n];
            double[] cen = new double[n * 3];
            double[] tb = new double[n * 6];
            Ids = new int[n];
            Vec3 lo = new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), hi = new Vec3(-double.MaxValue, -double.MaxValue, -double.MaxValue);
            for (int i = 0; i < n; i++)
            {
                int[] t = mesh.Triangles[i];
                Vec3 a = mesh.Vertices[t[0]], b = mesh.Vertices[t[1]], c = mesh.Vertices[t[2]];
                A[i] = a; E1[i] = b - a; E2[i] = c - a;
                Vec3 cr = E1[i].Cross(E2[i]);
                double len = cr.Length;
                Area[i] = len / 2;
                N[i] = len > 0 ? cr / len : new Vec3(0, 0, 0);
                Vec3 mn = Vec3.Min(a, Vec3.Min(b, c)), mx = Vec3.Max(a, Vec3.Max(b, c));
                tb[i * 6] = mn.X; tb[i * 6 + 1] = mn.Y; tb[i * 6 + 2] = mn.Z; tb[i * 6 + 3] = mx.X; tb[i * 6 + 4] = mx.Y; tb[i * 6 + 5] = mx.Z;
                cen[i * 3] = (mn.X + mx.X) / 2; cen[i * 3 + 1] = (mn.Y + mx.Y) / 2; cen[i * 3 + 2] = (mn.Z + mx.Z) / 2;
                lo = Vec3.Min(lo, mn); hi = Vec3.Max(hi, mx);
                Ids[i] = i;
            }
            Bounds = n == 0 ? new Box3(new Vec3(0, 0, 0), new Vec3(0, 0, 0)) : new Box3(lo, hi);
            List<double> box = new List<double>();
            List<int> left = new List<int>(), right = new List<int>(), start = new List<int>(), count = new List<int>();
            Func<int> newNode = delegate()
            {
                for (int k = 0; k < 6; k++) box.Add(0);
                left.Add(-1); right.Add(-1); start.Add(0); count.Add(0);
                return left.Count - 1;
            };
            newNode();
            Stack<int[]> work = new Stack<int[]>();
            work.Push(new[] { 0, 0, n });
            while (work.Count > 0)
            {
                int[] w = work.Pop();
                int node = w[0], s = w[1], e = w[2];
                double[] bb = { double.MaxValue, double.MaxValue, double.MaxValue, -double.MaxValue, -double.MaxValue, -double.MaxValue };
                double[] cb = { double.MaxValue, double.MaxValue, double.MaxValue, -double.MaxValue, -double.MaxValue, -double.MaxValue };
                for (int i = s; i < e; i++)
                {
                    int id = Ids[i];
                    for (int k = 0; k < 3; k++)
                    {
                        bb[k] = Math.Min(bb[k], tb[id * 6 + k]);
                        bb[k + 3] = Math.Max(bb[k + 3], tb[id * 6 + k + 3]);
                        cb[k] = Math.Min(cb[k], cen[id * 3 + k]);
                        cb[k + 3] = Math.Max(cb[k + 3], cen[id * 3 + k]);
                    }
                }
                for (int k = 0; k < 6; k++) box[node * 6 + k] = bb[k];
                int axis = 0;
                double ext = cb[3] - cb[0];
                if (cb[4] - cb[1] > ext) { axis = 1; ext = cb[4] - cb[1]; }
                if (cb[5] - cb[2] > ext) { axis = 2; ext = cb[5] - cb[2]; }
                if (e - s <= 4 || ext <= 0)
                {
                    start[node] = s;
                    count[node] = e - s;
                    continue;
                }
                double mid = (cb[axis] + cb[axis + 3]) / 2;
                int lo2 = s, hi2 = e - 1;
                while (lo2 <= hi2)
                {
                    if (cen[Ids[lo2] * 3 + axis] < mid) lo2++;
                    else { int x = Ids[lo2]; Ids[lo2] = Ids[hi2]; Ids[hi2] = x; hi2--; }
                }
                int m = lo2;
                if (m == s || m == e)
                {
                    double[] keys = new double[e - s];
                    int[] seg = new int[e - s];
                    for (int i = s; i < e; i++) { seg[i - s] = Ids[i]; keys[i - s] = cen[Ids[i] * 3 + axis]; }
                    Array.Sort(keys, seg);
                    Array.Copy(seg, 0, Ids, s, e - s);
                    m = (s + e) / 2;
                }
                int l = newNode(), r = newNode();
                left[node] = l; right[node] = r;
                work.Push(new[] { r, m, e });
                work.Push(new[] { l, s, m });
            }
            Box = box.ToArray();
            Left = left.ToArray(); Right = right.ToArray(); Start = start.ToArray(); Count = count.ToArray();
            Nodes = Left.Length;
        }

        internal MeshIndex(MeshIndex from, Mat4 m)
        {
            Mesh = from.Mesh;
            int n = from.A.Length;
            A = new Vec3[n]; E1 = new Vec3[n]; E2 = new Vec3[n]; N = new Vec3[n];
            Area = from.Area; Ids = from.Ids; Left = from.Left; Right = from.Right; Start = from.Start; Count = from.Count; Nodes = from.Nodes;
            Vec3 o = m.Apply(new Vec3(0, 0, 0));
            for (int i = 0; i < n; i++) { A[i] = m.Apply(from.A[i]); E1[i] = m.Apply(from.E1[i]) - o; E2[i] = m.Apply(from.E2[i]) - o; N[i] = m.Apply(from.N[i]) - o; }
            Box = new double[from.Box.Length];
            for (int k = Nodes - 1; k >= 0; k--)
            {
                int b = 6 * k;
                if (Left[k] >= 0)
                {
                    int l = 6 * Left[k], r = 6 * Right[k];
                    for (int d = 0; d < 3; d++) { Box[b + d] = Math.Min(Box[l + d], Box[r + d]); Box[b + d + 3] = Math.Max(Box[l + d + 3], Box[r + d + 3]); }
                    continue;
                }
                Vec3 lo = new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), hi = new Vec3(-double.MaxValue, -double.MaxValue, -double.MaxValue);
                for (int i = Start[k]; i < Start[k] + Count[k]; i++)
                {
                    Vec3 p = A[Ids[i]], q = p + E1[Ids[i]], s = p + E2[Ids[i]];
                    lo = Vec3.Min(lo, Vec3.Min(p, Vec3.Min(q, s))); hi = Vec3.Max(hi, Vec3.Max(p, Vec3.Max(q, s)));
                }
                Box[b] = lo.X; Box[b + 1] = lo.Y; Box[b + 2] = lo.Z; Box[b + 3] = hi.X; Box[b + 4] = hi.Y; Box[b + 5] = hi.Z;
            }
            Bounds = n == 0 ? from.Bounds : new Box3(new Vec3(Box[0], Box[1], Box[2]), new Vec3(Box[3], Box[4], Box[5]));
        }

        [ThreadStatic]
        static int[] walk;

        [ThreadStatic]
        static double[] gaps;

        internal bool Nearest(Vec3 p, double maxDist, out Vec3 best)
        {
            int tri;
            return Nearest(p, maxDist, out best, out tri);
        }

        internal bool Nearest(Vec3 p, double maxDist, out Vec3 best, out int bestTri)
        {
            best = p;
            bestTri = -1;
            double bd = maxDist * maxDist;
            bool found = false;
            if (Nodes == 0) return false;
            if (walk == null) { walk = new int[512]; gaps = new double[512]; }
            int[] stack = walk;
            double[] gap = gaps;
            int sp = 0;
            stack[sp] = 0;
            gap[sp++] = Gap(0, p);
            while (sp > 0)
            {
                int node = stack[--sp];
                if (gap[sp] > bd) continue;
                if (Left[node] < 0)
                {
                    for (int s = Start[node]; s < Start[node] + Count[node]; s++)
                    {
                        int t = Ids[s];
                        Vec3 q = TriDist.ClosestOnTriangle(p, A[t], A[t] + E1[t], A[t] + E2[t]);
                        double d2 = (q - p).Dot(q - p);
                        if (d2 < bd) { bd = d2; best = q; bestTri = t; found = true; }
                    }
                    continue;
                }
                int near = Left[node], far = Right[node];
                double dn = Gap(near, p), df = Gap(far, p);
                if (df < dn) { int n = near; near = far; far = n; double d = dn; dn = df; df = d; }
                if (sp + 2 > stack.Length)
                {
                    Array.Resize(ref walk, sp * 2);
                    Array.Resize(ref gaps, sp * 2);
                    stack = walk;
                    gap = gaps;
                }
                if (df <= bd) { stack[sp] = far; gap[sp++] = df; }
                if (dn <= bd) { stack[sp] = near; gap[sp++] = dn; }
            }
            return found;
        }

        double Gap(int node, Vec3 p)
        {
            int b = node * 6;
            double x = p.X < Box[b] ? Box[b] - p.X : p.X > Box[b + 3] ? p.X - Box[b + 3] : 0;
            double y = p.Y < Box[b + 1] ? Box[b + 1] - p.Y : p.Y > Box[b + 4] ? p.Y - Box[b + 4] : 0;
            double z = p.Z < Box[b + 2] ? Box[b + 2] - p.Z : p.Z > Box[b + 5] ? p.Z - Box[b + 5] : 0;
            return x * x + y * y + z * z;
        }

        internal double Hit(int tri, Vec3 o, Vec3 d)
        {
            Vec3 e1 = E1[tri], e2 = E2[tri];
            double px = d.Y * e2.Z - d.Z * e2.Y, py = d.Z * e2.X - d.X * e2.Z, pz = d.X * e2.Y - d.Y * e2.X;
            double det = e1.X * px + e1.Y * py + e1.Z * pz;
            double tol = 2e-7 * Area[tri] * Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z) + 1e-30;
            if (det > -tol && det < tol) return -1;
            double inv = 1 / det;
            double tx = o.X - A[tri].X, ty = o.Y - A[tri].Y, tz = o.Z - A[tri].Z;
            double u = (tx * px + ty * py + tz * pz) * inv;
            if (u < 0 || u > 1) return -1;
            double qx = ty * e1.Z - tz * e1.Y, qy = tz * e1.X - tx * e1.Z, qz = tx * e1.Y - ty * e1.X;
            double v = (d.X * qx + d.Y * qy + d.Z * qz) * inv;
            if (v < 0 || u + v > 1) return -1;
            return (e2.X * qx + e2.Y * qy + e2.Z * qz) * inv;
        }

        bool BoxHit(int node, Vec3 o, double ix, double iy, double iz, double tmax)
        {
            int b = node * 6;
            double t0 = 0, t1 = tmax;
            double a = (Box[b] - o.X) * ix, c = (Box[b + 3] - o.X) * ix;
            if (double.IsNaN(a) || double.IsNaN(c)) { if (o.X < Box[b] || o.X > Box[b + 3]) return false; }
            else { if (a > c) { double x = a; a = c; c = x; } t0 = Math.Max(t0, a); t1 = Math.Min(t1, c); if (t0 > t1) return false; }
            a = (Box[b + 1] - o.Y) * iy; c = (Box[b + 4] - o.Y) * iy;
            if (double.IsNaN(a) || double.IsNaN(c)) { if (o.Y < Box[b + 1] || o.Y > Box[b + 4]) return false; }
            else { if (a > c) { double x = a; a = c; c = x; } t0 = Math.Max(t0, a); t1 = Math.Min(t1, c); if (t0 > t1) return false; }
            a = (Box[b + 2] - o.Z) * iz; c = (Box[b + 5] - o.Z) * iz;
            if (double.IsNaN(a) || double.IsNaN(c)) { if (o.Z < Box[b + 2] || o.Z > Box[b + 5]) return false; }
            else { if (a > c) { double x = a; a = c; c = x; } t0 = Math.Max(t0, a); t1 = Math.Min(t1, c); if (t0 > t1) return false; }
            return true;
        }

        public bool Ray(Vec3 o, Vec3 d, double maxT, int skip, out double t, out int tri)
        {
            t = maxT;
            tri = -1;
            if (Ids.Length == 0) return false;
            double ix = 1 / d.X, iy = 1 / d.Y, iz = 1 / d.Z;
            int[] stack = new int[64];
            int sp = 0;
            stack[sp++] = 0;
            while (sp > 0)
            {
                int node = stack[--sp];
                if (!BoxHit(node, o, ix, iy, iz, t)) continue;
                if (Left[node] < 0)
                {
                    for (int i = Start[node], e = Start[node] + Count[node]; i < e; i++)
                    {
                        int id = Ids[i];
                        if (id == skip) continue;
                        double h = Hit(id, o, d);
                        if (h > 1e-9 && h < t) { t = h; tri = id; }
                    }
                    continue;
                }
                if (sp + 2 > stack.Length) Array.Resize(ref stack, stack.Length * 2);
                stack[sp++] = Right[node];
                stack[sp++] = Left[node];
            }
            return tri >= 0;
        }

        public void AllHits(Vec3 o, Vec3 d, List<double> ts, List<int> dirs)
        {
            if (Ids.Length == 0) return;
            double ix = 1 / d.X, iy = 1 / d.Y, iz = 1 / d.Z;
            int[] stack = new int[64];
            int sp = 0;
            stack[sp++] = 0;
            while (sp > 0)
            {
                int node = stack[--sp];
                if (!BoxHit(node, o, ix, iy, iz, double.MaxValue)) continue;
                if (Left[node] < 0)
                {
                    for (int i = Start[node], e = Start[node] + Count[node]; i < e; i++)
                    {
                        int id = Ids[i];
                        double h = Hit(id, o, d);
                        if (h > 0)
                        {
                            double s = N[id].Dot(d);
                            if (s == 0) continue;
                            ts.Add(h);
                            dirs.Add(s < 0 ? 1 : -1);
                        }
                    }
                    continue;
                }
                if (sp + 2 > stack.Length) Array.Resize(ref stack, stack.Length * 2);
                stack[sp++] = Right[node];
                stack[sp++] = Left[node];
            }
        }

        public List<double[]> Inside(Vec3 o, Vec3 d)
        {
            List<double> ts = new List<double>();
            List<int> dirs = new List<int>();
            AllHits(o, d, ts, dirs);
            double[] ta = ts.ToArray();
            int[] da = dirs.ToArray();
            Array.Sort(ta, da);
            List<double[]> r = new List<double[]>();
            int wind = 0;
            double startT = 0;
            for (int i = 0; i < ta.Length; i++)
            {
                int before = wind;
                wind += da[i];
                if (before <= 0 && wind > 0) startT = ta[i];
                else if (before > 0 && wind <= 0) r.Add(new[] { startT, ta[i] });
            }
            return r;
        }

        public bool Contains(Vec3 p)
        {
            Vec3 d = new Vec3(0.5773502691896258 + 1.3e-4, 0.5773502691896258 - 2.1e-4, 0.5773502691896258 + 0.7e-4).Normalized;
            List<double> ts = new List<double>();
            List<int> dirs = new List<int>();
            AllHits(p, d, ts, dirs);
            int w = 0;
            foreach (int x in dirs) w -= x;
            return w > 0;
        }
    }

    static class TriDist
    {
        internal static Vec3 ClosestOnTriangle(Vec3 p, Vec3 a, Vec3 b, Vec3 c)
        {
            Vec3 ab = b - a, ac = c - a, ap = p - a;
            double d1 = ab.Dot(ap), d2 = ac.Dot(ap);
            if (d1 <= 0 && d2 <= 0) return a;
            Vec3 bp = p - b;
            double d3 = ab.Dot(bp), d4 = ac.Dot(bp);
            if (d3 >= 0 && d4 <= d3) return b;
            double vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
            Vec3 cp = p - c;
            double d5 = ab.Dot(cp), d6 = ac.Dot(cp);
            if (d6 >= 0 && d5 <= d6) return c;
            double vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
            double va = d3 * d6 - d5 * d4;
            if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            double den = 1 / (va + vb + vc);
            return a + ab * (vb * den) + ac * (vc * den);
        }

        internal static double SegSeg(Vec3 p1, Vec3 q1, Vec3 p2, Vec3 q2, out Vec3 c1, out Vec3 c2)
        {
            Vec3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            double a = d1.Dot(d1), e = d2.Dot(d2), f = d2.Dot(r);
            double s, t;
            if (a <= 1e-24 && e <= 1e-24) { c1 = p1; c2 = p2; return (c1 - c2).Length; }
            if (a <= 1e-24) { s = 0; t = Clamp(f / e); }
            else
            {
                double c = d1.Dot(r);
                if (e <= 1e-24) { t = 0; s = Clamp(-c / a); }
                else
                {
                    double b = d1.Dot(d2), den = a * e - b * b;
                    s = den != 0 ? Clamp((b * f - c * e) / den) : 0;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Clamp(-c / a); }
                    else if (t > 1) { t = 1; s = Clamp((b - c) / a); }
                }
            }
            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
            return (c1 - c2).Length;
        }

        static double Clamp(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }

        static bool SegHits(MeshIndex m, int tri, Vec3 p, Vec3 q, out Vec3 at)
        {
            Vec3 d = q - p;
            double t = m.Hit(tri, p, d);
            if (t >= 0 && t <= 1) { at = p + d * t; return true; }
            at = p;
            return false;
        }

        internal static double Between(MeshIndex ma, int i, MeshIndex mb, int j, out Vec3 pa, out Vec3 pb)
        {
            Vec3[] a = { ma.A[i], ma.A[i] + ma.E1[i], ma.A[i] + ma.E2[i] };
            Vec3[] b = { mb.A[j], mb.A[j] + mb.E1[j], mb.A[j] + mb.E2[j] };
            Vec3 at;
            for (int k = 0; k < 3; k++)
            {
                if (SegHits(mb, j, a[k], a[(k + 1) % 3], out at)) { pa = pb = at; return 0; }
                if (SegHits(ma, i, b[k], b[(k + 1) % 3], out at)) { pa = pb = at; return 0; }
            }
            double best = double.MaxValue;
            pa = a[0]; pb = b[0];
            for (int k = 0; k < 3; k++)
            {
                Vec3 c = ClosestOnTriangle(a[k], b[0], b[1], b[2]);
                double d = (c - a[k]).Length;
                if (d < best) { best = d; pa = a[k]; pb = c; }
                c = ClosestOnTriangle(b[k], a[0], a[1], a[2]);
                d = (c - b[k]).Length;
                if (d < best) { best = d; pa = c; pb = b[k]; }
            }
            for (int k = 0; k < 3; k++)
                for (int l = 0; l < 3; l++)
                {
                    Vec3 c1, c2;
                    double d = SegSeg(a[k], a[(k + 1) % 3], b[l], b[(l + 1) % 3], out c1, out c2);
                    if (d < best) { best = d; pa = c1; pb = c2; }
                }
            return best;
        }

        static double BoxDist(MeshIndex ma, int na, MeshIndex mb, int nb)
        {
            double s = 0;
            for (int k = 0; k < 3; k++)
            {
                double g = Math.Max(ma.Box[na * 6 + k] - mb.Box[nb * 6 + k + 3], mb.Box[nb * 6 + k] - ma.Box[na * 6 + k + 3]);
                if (g > 0) s += g * g;
            }
            return Math.Sqrt(s);
        }

        static double Diag(MeshIndex m, int n)
        {
            double x = m.Box[n * 6 + 3] - m.Box[n * 6], y = m.Box[n * 6 + 4] - m.Box[n * 6 + 1], z = m.Box[n * 6 + 5] - m.Box[n * 6 + 2];
            return x * x + y * y + z * z;
        }

        static bool Cuts(Vec3 a, Vec3 e1, Vec3 e2, Vec3 p, Vec3 d)
        {
            double px = d.Y * e2.Z - d.Z * e2.Y, py = d.Z * e2.X - d.X * e2.Z, pz = d.X * e2.Y - d.Y * e2.X;
            double det = e1.X * px + e1.Y * py + e1.Z * pz;
            if (det > -1e-14 && det < 1e-14) return false;
            double inv = 1 / det, tx = p.X - a.X, ty = p.Y - a.Y, tz = p.Z - a.Z, u = (tx * px + ty * py + tz * pz) * inv;
            if (u < 0 || u > 1) return false;
            double qx = ty * e1.Z - tz * e1.Y, qy = tz * e1.X - tx * e1.Z, qz = tx * e1.Y - ty * e1.X, v = (d.X * qx + d.Y * qy + d.Z * qz) * inv;
            if (v < 0 || u + v > 1) return false;
            double t = (e2.X * qx + e2.Y * qy + e2.Z * qz) * inv;
            return t >= 0 && t <= 1;
        }

        static bool Beyond(Vec3 axis, double at, double within, Vec3 p, Vec3 q, Vec3 r)
        {
            return Math.Min(axis.X * p.X + axis.Y * p.Y + axis.Z * p.Z, Math.Min(axis.X * q.X + axis.Y * q.Y + axis.Z * q.Z, axis.X * r.X + axis.Y * r.Y + axis.Z * r.Z)) - at >= within;
        }

        static bool Split(Vec3 n, Vec3 a, Vec3 e1, Vec3 e2, double within, Vec3 p, Vec3 q, Vec3 r)
        {
            double at = n.Dot(a);
            if (Beyond(n, at, within, p, q, r) || Beyond(-n, -at, within, p, q, r)) return true;
            Vec3 x = e1.Cross(n);
            double l = x.Length;
            if (l > 1e-12) { x = x / l; if (Beyond(x, x.Dot(a), within, p, q, r)) return true; }
            x = n.Cross(e2);
            l = x.Length;
            if (l > 1e-12) { x = x / l; if (Beyond(x, x.Dot(a), within, p, q, r)) return true; }
            x = (e2 - e1).Cross(n);
            l = x.Length;
            if (l > 1e-12) { x = x / l; if (Beyond(x, x.Dot(a + e1), within, p, q, r)) return true; }
            return false;
        }

        static bool Close(Vec3 a, Vec3 a1, Vec3 a2, Vec3 na, Vec3 b, Vec3 b1, Vec3 b2, Vec3 nb, double within)
        {
            Vec3 p1 = a + a1, p2 = a + a2, q1 = b + b1, q2 = b + b2, c, d;
            if (Math.Min(a.X, Math.Min(p1.X, p2.X)) - within > Math.Max(b.X, Math.Max(q1.X, q2.X)) || Math.Min(b.X, Math.Min(q1.X, q2.X)) - within > Math.Max(a.X, Math.Max(p1.X, p2.X))) return false;
            if (Math.Min(a.Y, Math.Min(p1.Y, p2.Y)) - within > Math.Max(b.Y, Math.Max(q1.Y, q2.Y)) || Math.Min(b.Y, Math.Min(q1.Y, q2.Y)) - within > Math.Max(a.Y, Math.Max(p1.Y, p2.Y))) return false;
            if (Math.Min(a.Z, Math.Min(p1.Z, p2.Z)) - within > Math.Max(b.Z, Math.Max(q1.Z, q2.Z)) || Math.Min(b.Z, Math.Min(q1.Z, q2.Z)) - within > Math.Max(a.Z, Math.Max(p1.Z, p2.Z))) return false;
            if (Split(na, a, a1, a2, within, b, q1, q2) || Split(nb, b, b1, b2, within, a, p1, p2)) return false;
            if (Cuts(b, b1, b2, a, a1) || Cuts(b, b1, b2, a, a2) || Cuts(b, b1, b2, p1, a2 - a1) || Cuts(a, a1, a2, b, b1) || Cuts(a, a1, a2, b, b2) || Cuts(a, a1, a2, q1, b2 - b1)) return true;
            if ((ClosestOnTriangle(a, b, q1, q2) - a).Length < within || (ClosestOnTriangle(p1, b, q1, q2) - p1).Length < within || (ClosestOnTriangle(p2, b, q1, q2) - p2).Length < within) return true;
            if ((ClosestOnTriangle(b, a, p1, p2) - b).Length < within || (ClosestOnTriangle(q1, a, p1, p2) - q1).Length < within || (ClosestOnTriangle(q2, a, p1, p2) - q2).Length < within) return true;
            return SegSeg(a, p1, b, q1, out c, out d) < within || SegSeg(a, p1, q1, q2, out c, out d) < within || SegSeg(a, p1, q2, b, out c, out d) < within
                || SegSeg(p1, p2, b, q1, out c, out d) < within || SegSeg(p1, p2, q1, q2, out c, out d) < within || SegSeg(p1, p2, q2, b, out c, out d) < within
                || SegSeg(p2, a, b, q1, out c, out d) < within || SegSeg(p2, a, q1, q2, out c, out d) < within || SegSeg(p2, a, q2, b, out c, out d) < within;
        }

        static bool Far(MeshIndex ma, int na, MeshIndex mb, int nb, double[] r, double within)
        {
            double[] a = ma.Box, b = mb.Box;
            int i = na * 6, j = nb * 6;
            double hx = (b[j + 3] - b[j]) / 2, hy = (b[j + 4] - b[j + 1]) / 2, hz = (b[j + 5] - b[j + 2]) / 2, cx = b[j] + hx, cy = b[j + 1] + hy, cz = b[j + 2] + hz, s = 0;
            for (int k = 0; k < 3; k++)
            {
                double c = r[k * 4] * cx + r[k * 4 + 1] * cy + r[k * 4 + 2] * cz + r[k * 4 + 3], h = r[12 + k * 3] * hx + r[13 + k * 3] * hy + r[14 + k * 3] * hz;
                double g = Math.Max(a[i + k] - c - h, c - h - a[i + k + 3]);
                if (g > 0) s += g * g;
            }
            return s >= within * within;
        }

        static Vec3 Meet(Vec3 a, Vec3 a1, Vec3 a2, Vec3 b, Vec3 b1, Vec3 b2)
        {
            Vec3[] p = { a, a + a1, a + a2 }, q = { b, b + b1, b + b2 };
            Vec3 at = a, c, d;
            double best = double.MaxValue;
            for (int k = 0; k < 3; k++)
            {
                c = ClosestOnTriangle(p[k], q[0], q[1], q[2]);
                if ((c - p[k]).Length < best) { best = (c - p[k]).Length; at = (c + p[k]) * 0.5; }
                c = ClosestOnTriangle(q[k], p[0], p[1], p[2]);
                if ((c - q[k]).Length < best) { best = (c - q[k]).Length; at = (c + q[k]) * 0.5; }
                for (int l = 0; l < 3; l++) { double far = SegSeg(p[k], p[(k + 1) % 3], q[l], q[(l + 1) % 3], out c, out d); if (far < best) { best = far; at = (c + d) * 0.5; } }
            }
            return at;
        }

        internal static bool Near(MeshIndex ma, MeshIndex mb, Mat4 rel, double within, out Vec3 at)
        {
            at = new Vec3(0, 0, 0);
            if (ma.Ids.Length == 0 || mb.Ids.Length == 0) return false;
            double[] r = new double[21];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 4; j++) { r[i * 4 + j] = rel[i, j]; if (j < 3) r[12 + i * 3 + j] = Math.Abs(rel[i, j]); }
            if (Far(ma, 0, mb, 0, r, within)) return false;
            int[] st = new int[256];
            int sp = 0;
            st[sp++] = 0; st[sp++] = 0;
            Vec3[] ba = new Vec3[8], b1 = new Vec3[8], b2 = new Vec3[8], bn = new Vec3[8];
            while (sp > 0)
            {
                int nb = st[--sp], na = st[--sp];
                bool la = ma.Left[na] < 0, lb = mb.Left[nb] < 0;
                if (la && lb)
                {
                    int s = mb.Start[nb], n = mb.Count[nb];
                    if (n > ba.Length) { ba = new Vec3[n]; b1 = new Vec3[n]; b2 = new Vec3[n]; bn = new Vec3[n]; }
                    for (int j = 0; j < n; j++) { int id = mb.Ids[s + j]; ba[j] = rel.Apply(mb.A[id]); b1[j] = rel.ApplyVector(mb.E1[id]); b2[j] = rel.ApplyVector(mb.E2[id]); bn[j] = rel.ApplyVector(mb.N[id]); }
                    for (int i = ma.Start[na]; i < ma.Start[na] + ma.Count[na]; i++)
                    {
                        int id = ma.Ids[i];
                        for (int j = 0; j < n; j++) if (Close(ma.A[id], ma.E1[id], ma.E2[id], ma.N[id], ba[j], b1[j], b2[j], bn[j], within)) { at = Meet(ma.A[id], ma.E1[id], ma.E2[id], ba[j], b1[j], b2[j]); return true; }
                    }
                    continue;
                }
                if (sp + 4 > st.Length) Array.Resize(ref st, st.Length * 2);
                if (lb || !la && Diag(ma, na) >= Diag(mb, nb))
                {
                    if (!Far(ma, ma.Right[na], mb, nb, r, within)) { st[sp++] = ma.Right[na]; st[sp++] = nb; }
                    if (!Far(ma, ma.Left[na], mb, nb, r, within)) { st[sp++] = ma.Left[na]; st[sp++] = nb; }
                }
                else
                {
                    if (!Far(ma, na, mb, mb.Right[nb], r, within)) { st[sp++] = na; st[sp++] = mb.Right[nb]; }
                    if (!Far(ma, na, mb, mb.Left[nb], r, within)) { st[sp++] = na; st[sp++] = mb.Left[nb]; }
                }
            }
            return false;
        }

        static bool Clear(MeshIndex ma, int i, MeshIndex mb, int j, double within)
        {
            Vec3 a = ma.A[i], a1 = ma.E1[i], a2 = ma.E2[i], b = mb.A[j], b1 = mb.E1[j], b2 = mb.E2[j];
            double g, s = 0;
            g = Math.Max(a.X + Math.Min(0, Math.Min(a1.X, a2.X)) - b.X - Math.Max(0, Math.Max(b1.X, b2.X)), b.X + Math.Min(0, Math.Min(b1.X, b2.X)) - a.X - Math.Max(0, Math.Max(a1.X, a2.X)));
            if (g > 0) s += g * g;
            g = Math.Max(a.Y + Math.Min(0, Math.Min(a1.Y, a2.Y)) - b.Y - Math.Max(0, Math.Max(b1.Y, b2.Y)), b.Y + Math.Min(0, Math.Min(b1.Y, b2.Y)) - a.Y - Math.Max(0, Math.Max(a1.Y, a2.Y)));
            if (g > 0) s += g * g;
            g = Math.Max(a.Z + Math.Min(0, Math.Min(a1.Z, a2.Z)) - b.Z - Math.Max(0, Math.Max(b1.Z, b2.Z)), b.Z + Math.Min(0, Math.Min(b1.Z, b2.Z)) - a.Z - Math.Max(0, Math.Max(a1.Z, a2.Z)));
            if (g > 0) s += g * g;
            return s >= within * within || Split(ma.N[i], a, a1, a2, within, b, b + b1, b + b2) || Split(mb.N[j], b, b1, b2, within, a, a + a1, a + a2);
        }

        public static double Min(MeshIndex ma, MeshIndex mb, out Vec3 pa, out Vec3 pb)
        {
            int[] seed = null;
            return Min(ma, mb, double.MaxValue, 0, ref seed, out pa, out pb);
        }

        internal static double Min(MeshIndex ma, MeshIndex mb, double under, double tie, ref int[] seed, out Vec3 pa, out Vec3 pb)
        {
            pa = new Vec3(0, 0, 0);
            pb = pa;
            if (ma.Ids.Length == 0 || mb.Ids.Length == 0) return double.NaN;
            double best = under;
            int[] won = null;
            if (seed != null)
            {
                Vec3 sa, sb;
                double d = Between(ma, seed[0], mb, seed[1], out sa, out sb);
                if (d < best) { best = d; pa = sa; pb = sb; won = seed; if (best == 0) return 0; }
            }
            Stack<int[]> st = new Stack<int[]>();
            st.Push(new[] { 0, 0 });
            while (st.Count > 0)
            {
                int[] pr = st.Pop();
                int na = pr[0], nb = pr[1];
                if (BoxDist(ma, na, mb, nb) >= best - tie) continue;
                bool la = ma.Left[na] < 0, lb = mb.Left[nb] < 0;
                if (la && lb)
                {
                    for (int i = ma.Start[na]; i < ma.Start[na] + ma.Count[na]; i++)
                        for (int j = mb.Start[nb]; j < mb.Start[nb] + mb.Count[nb]; j++)
                        {
                            Vec3 x, y;
                            if (Clear(ma, ma.Ids[i], mb, mb.Ids[j], best - tie + 1e-9)) continue;
                            double d = Between(ma, ma.Ids[i], mb, mb.Ids[j], out x, out y);
                            if (d < best) { best = d; pa = x; pb = y; won = new[] { ma.Ids[i], mb.Ids[j] }; if (best == 0) { seed = won; return 0; } }
                        }
                    continue;
                }
                int[] c1, c2;
                if (lb || (!la && Diag(ma, na) >= Diag(mb, nb)))
                {
                    c1 = new[] { ma.Left[na], nb };
                    c2 = new[] { ma.Right[na], nb };
                }
                else
                {
                    c1 = new[] { na, mb.Left[nb] };
                    c2 = new[] { na, mb.Right[nb] };
                }
                double d1 = BoxDist(ma, c1[0], mb, c1[1]), d2 = BoxDist(ma, c2[0], mb, c2[1]);
                if (d1 <= d2) { st.Push(c2); st.Push(c1); }
                else { st.Push(c1); st.Push(c2); }
            }
            if (won != null) seed = won;
            return best;
        }
    }

    public sealed class ModelCheck
    {
        public Mesh Mesh, Reference;
        public double ThinLimit;
        public bool[] Thin;
        public Mesh Shown;
        public bool[] ShownThin;
        public double MinWall = double.NaN;
        public Vec3 MinWallAt;
        public double ThinArea;
        public double Clearance = double.NaN;
        public double OverlapVolume;
        bool apart, drawn;
        public readonly List<string> Lines = new List<string>(), Faults = new List<string>();
        public string Report { get { return string.Join("\n", Lines.ToArray()); } }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static string Mm(double v)
        {
            if (Math.Abs(v) < 0.005) v = 0;
            return v.ToString(Math.Abs(v) >= 100 ? "0.#" : "0.##", Inv);
        }

        internal static string Sq(double v) { return v >= 100 ? v.ToString("#,0", Inv) : v.ToString("0.#", Inv); }

        internal static string P(Vec3 p) { return "[" + Mm(p.X) + ", " + Mm(p.Y) + ", " + Mm(p.Z) + "]"; }

        Func<Vec3, string> who;
        Func<Vec3, double, string> whose;
        string In(Vec3 p, double near = 0.03) { string n = whose == null ? null : whose(p, near); return n == null ? "" : " in " + n; }
        public bool Support;

        public static ModelCheck Of(Mesh mesh, Mesh reference = null, double thinLimit = 0.8, bool apart = false, bool drawn = false, bool lay = false, Func<Vec3, string> who = null, int down = -1, Func<Vec3, double, string> whose = null)
        {
            ModelCheck c = new ModelCheck { Mesh = mesh, Reference = reference, ThinLimit = thinLimit, apart = apart, drawn = drawn, lay = lay, who = who, down = down, whose = whose };
            c.Run();
            return c;
        }

        public static ModelCheck Whole(Mesh mesh, Mesh reference, ModelCheck prints, Mesh fit = null)
        {
            ModelCheck c = new ModelCheck { Mesh = mesh, Reference = reference, Shown = mesh, Thin = new bool[mesh.Triangles.Count], ShownThin = new bool[mesh.Triangles.Count] };
            MeshIndex ix = new MeshIndex(mesh);
            Box3 b = ix.Bounds;
            c.Lines.Add("size " + Mm(b.Size.X) + " x " + Mm(b.Size.Y) + " x " + Mm(b.Size.Z) + " mm (x " + Mm(b.Min.X) + " to " + Mm(b.Max.X) + ", y " + Mm(b.Min.Y) + " to " + Mm(b.Max.Y) + ", z " + Mm(b.Min.Z) + " to " + Mm(b.Max.Z) + ")");
            string stands = Balance.Of(mesh).Says(b);
            if (stands != null) c.Lines.Add(stands);
            if (stands != null && stands.Contains("falls over")) c.Faults.Add(stands);
            if (reference != null && reference.Triangles.Count > 0)
            {
                c.Fits(fit == null ? ix : new MeshIndex(fit), reference);
                if (fit != null) c.Lines.Add("screws, nuts and bolts may go into the reference, so they are left out of that check");
            }
            if (prints != null)
            {
                foreach (string l in prints.Lines) if (!l.StartsWith("size ", StringComparison.Ordinal) && !l.StartsWith("closed and", StringComparison.Ordinal)) c.Lines.Add("printed parts: " + l);
                c.Faults.AddRange(prints.Faults);
                c.Support = prints.Support;
                c.Grams = prints.Grams;
            }
            return c;
        }

        static string Span(double seconds)
        {
            double m = seconds / 60;
            if (m < 55) return Math.Max(5, Math.Round(m / 5) * 5).ToString("0", Inv) + " min";
            double h = Math.Round(m / 60 * (m < 240 ? 2 : 1)) / (m < 240 ? 2 : 1);
            return h.ToString("0.#", Inv) + " h";
        }

        public static string Time(double grams, double tall)
        {
            if (double.IsNaN(grams) || grams <= 0) return null;
            double cubic = grams / 1.24 * 1000, layers = tall / 0.2;
            return "printing takes very roughly " + Span(480 + cubic / 9 + layers * 5) + " on a fast printer, " + Span(600 + cubic / 2.6 + layers * 9) + " on an older one; the slicer shows the real time";
        }

        void Run()
        {
            Shown = Mesh;
            if (Mesh.Triangles.Count == 0) { Lines.Add("the model is empty"); Thin = ShownThin = new bool[0]; return; }
            MeshIndex ix = new MeshIndex(Mesh);
            Box3 b = ix.Bounds;
            Vec3 s = b.Size;
            Lines.Add("size " + Mm(s.X) + " x " + Mm(s.Y) + " x " + Mm(s.Z) + " mm (x " + Mm(b.Min.X) + " to " + Mm(b.Max.X) + ", y " + Mm(b.Min.Y) + " to " + Mm(b.Max.Y) + ", z " + Mm(b.Min.Z) + " to " + Mm(b.Max.Z) + ")");
            int open, bad;
            bool tight = Mesh.IsWatertight(out open, out bad);
            int parts = Mesh.Parts;
            double vol = Mesh.Volume;
            Lines.Add("volume " + (vol / 1000).ToString("0.###", Inv) + " cm3, surface " + Sq(Mesh.Area) + " mm2, " + parts + (parts == 1 ? " part" : " separate parts") + ", " + Mesh.Triangles.Count.ToString("#,0", Inv) + " triangles");
            Vec3 spot = b.Min;
            double touch = tight || open > 0 ? 0 : Mesh.Touching(out spot);
            if (tight || (open == 0 && touch < 2)) Lines.Add("closed and watertight");
            else if (open == 0) Faults.Add("pieces of the model touch only along a line" + In(spot) + " near " + P(spot));
            else Faults.Add("the model is not watertight");
            if (tight || (open == 0 && touch < 2)) { }
            else if (open == 0) Lines.Add("closed, but surfaces only touch along " + Mm(touch) + " mm of edges, the longest" + In(spot) + " near " + P(spot) + ": parts that meet in a line break apart or get filled when printed; overlap them by 0.01 mm or more, or leave a gap");
            else Lines.Add("NOT watertight: " + open + " open edges, " + bad + " edges shared by more than two faces; slicers may fill or drop parts");
            Walls(ix);
            if (!apart) Printing(ix);
            Material();
            if (parts == 1 && open == 0) { string stands = Balance.Of(Mesh).Says(b); if (stands != null) Lines.Add(stands); if (stands != null && stands.Contains("falls over")) Faults.Add(stands); }
            if (Reference != null && Reference.Triangles.Count > 0) Fits(ix, Reference);
            string flats = drawn ? Flats(ix) : null;
            if (flats != null) Faults.Add(flats);
        }

        sealed class Bend
        {
            public int A, B;
            public double Length, Angle;
            public Vec3 At, Along;
        }

        string Flats(MeshIndex ix)
        {
            int n = Mesh.Triangles.Count;
            if (n > 300000) return null;
            int[] group = new int[n];
            for (int i = 0; i < n; i++) group[i] = i;
            Func<int, int> find = delegate(int x) { while (group[x] != x) { group[x] = group[group[x]]; x = group[x]; } return x; };
            Dictionary<long, int> first = new Dictionary<long, int>(n * 2, MinGent.Workspace.LongKeys.Mixed);
            List<int[]> bent = new List<int[]>();
            double flat = Math.Cos(0.3 * Math.PI / 180), least = Math.Cos(32 * Math.PI / 180), most = Math.Cos(3.5 * Math.PI / 180);
            for (int i = 0; i < n; i++)
            {
                int[] t = Mesh.Triangles[i];
                for (int k = 0; k < 3; k++)
                {
                    int a = t[k], b = t[(k + 1) % 3], other;
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (!first.TryGetValue(key, out other)) { first[key] = i; continue; }
                    double c = ix.N[i].Dot(ix.N[other]);
                    if (c > flat) { int x = find(i), y = find(other); if (x != y) group[x] = y; }
                    else if (c > least && c < most) bent.Add(new[] { i, other, a, b });
                }
            }
            double[] area = new double[n];
            for (int i = 0; i < n; i++) area[find(i)] += ix.Area[i];
            Dictionary<long, Bend> bends = new Dictionary<long, Bend>(MinGent.Workspace.LongKeys.Mixed);
            foreach (int[] e in bent)
            {
                int a = find(e[0]), b = find(e[1]);
                if (a == b) continue;
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                Bend d;
                Vec3 p = Mesh.Vertices[e[2]], q = Mesh.Vertices[e[3]];
                if (!bends.TryGetValue(key, out d)) bends[key] = d = new Bend { A = a, B = b, At = (p + q) / 2, Along = (q - p).Normalized, Angle = Math.Acos(ix.N[e[0]].Dot(ix.N[e[1]])) };
                d.Length += (q - p).Length;
            }
            List<Bend> seen = new List<Bend>();
            foreach (Bend d in bends.Values)
            {
                if (d.Length < 4) continue;
                double w = Math.Min(area[d.A], area[d.B]) / d.Length;
                if (w > 1.5 && w * d.Angle / 8 > 0.12) seen.Add(d);
            }
            Dictionary<int, List<Bend>> at = new Dictionary<int, List<Bend>>();
            foreach (Bend d in seen)
                foreach (int g in new[] { d.A, d.B })
                {
                    if (!at.ContainsKey(g)) at[g] = new List<Bend>();
                    at[g].Add(d);
                }
            Dictionary<int, bool> known = new Dictionary<int, bool>();
            Predicate<int> middle = delegate(int g)
            {
                bool yes;
                if (known.TryGetValue(g, out yes)) return yes;
                List<Bend> l = at[g];
                for (int i = 0; i < l.Count && !yes; i++)
                    for (int j = i + 1; j < l.Count && !yes; j++)
                        yes = Math.Abs(l[i].Along.Dot(l[j].Along)) > 0.8;
                known[g] = yes;
                return yes;
            };
            List<Bend> run = new List<Bend>();
            HashSet<int> flats = new HashSet<int>();
            foreach (Bend d in seen)
            {
                if (!middle(d.A) || !middle(d.B)) continue;
                run.Add(d);
                flats.Add(d.A);
                flats.Add(d.B);
            }
            if (run.Count == 0) return null;
            run.Sort(delegate(Bend x, Bend y) { return (Math.Min(area[y.A], area[y.B]) / y.Length * y.Angle).CompareTo(Math.Min(area[x.A], area[x.B]) / x.Length * x.Angle); });
            Bend worst = run[0];
            return "a curve near " + P(worst.At) + " is made of visible flats (" + flats.Count + ", up to " + Mm(Math.Round(Math.Min(area[worst.A], area[worst.B]) / worst.Length, 1)) + " mm wide, bending " + Mm(Math.Round(worst.Angle * 180 / Math.PI)) + " degrees each): draw it with arc, bezier_curve, smooth_path or round_corners instead of typed points, or raise $fn, unless flats are what you want";
        }

        public const double WallShell = 0.84, FlatShell = 0.8, Infill = 0.15;
        public int Side;
        bool lay;
        int down = -1;
        public double ShellVolume = double.NaN, Grams = double.NaN, FilamentMetres = double.NaN;
        double[] triMin;

        sealed class Region
        {
            public double Area, Paper, Min = double.MaxValue;
            public Vec3 NSum, Lo = new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), Hi = new Vec3(-double.MaxValue, -double.MaxValue, -double.MaxValue);
            public Box3 Box { get { return new Box3(Lo, Hi); } }
            public readonly List<int> Tris = new List<int>();
            public string Seen = "";
        }

        const string Red = " (red in the pictures where they can be seen)";

        static void Sights(MeshIndex ix, Mesh m, List<Region> places)
        {
            string[] names = { "", "", "", "", "the back", "the left", "below" };
            Vec3[] from = { new Vec3(1, -1.25, 0.95), new Vec3(0, -1, 0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), new Vec3(0, 1, 0), new Vec3(-1, 0, 0), new Vec3(0, 0, -1) };
            double step = m.Bounds.Size.Length * 1e-5;
            for (int i = 0; i < places.Count && i < 3; i++)
            {
                List<int> l = places[i].Tris;
                int every = Math.Max(1, l.Count / 40);
                places[i].Seen = ", hidden inside";
                for (int k = 0; k < from.Length; k++)
                {
                    int seen = 0, all = 0;
                    Vec3 back = from[k].Normalized;
                    for (int j = 0; j < l.Count; j += every, all++)
                    {
                        int[] t = m.Triangles[l[j]];
                        Vec3 mid = (m.Vertices[t[0]] + m.Vertices[t[1]] + m.Vertices[t[2]]) * (1 / 3.0);
                        double far;
                        int hit;
                        if (!ix.Ray(mid + back * step, back, 1e9, -1, out far, out hit)) seen++;
                    }
                    if (seen * 8 < all) continue;
                    places[i].Seen = names[k].Length == 0 ? "" : ", seen from " + names[k];
                    break;
                }
            }
        }

        public void Coloured()
        {
            ShownThin = new bool[Shown.Triangles.Count];
            for (int i = 0; i < Lines.Count; i++) Lines[i] = Lines[i].Replace(Red, "");
        }

        static double AreaOf(Mesh m, int i)
        {
            int[] t = m.Triangles[i];
            return (m.Vertices[t[1]] - m.Vertices[t[0]]).Cross(m.Vertices[t[2]] - m.Vertices[t[0]]).Length / 2;
        }

        List<Region> Regions(MeshIndex ix, bool[] flag) { return Regions(ix, Mesh, null, flag, triMin); }

        static List<Region> Regions(MeshIndex ix, Mesh mesh, int[] from, bool[] flag, double[] least, double near = 0.5)
        {
            int n = mesh.Triangles.Count;
            int[] parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            Func<int, int> find = null;
            find = delegate(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
            Dictionary<int, int> owner = new Dictionary<int, int>();
            for (int i = 0; i < n; i++)
            {
                if (!flag[i]) continue;
                foreach (int v in mesh.Triangles[i])
                {
                    int o;
                    if (owner.TryGetValue(v, out o)) { int a = find(i), b = find(o); if (a != b) parent[a] = b; }
                    else owner[v] = i;
                }
            }
            Dictionary<int, Region> byRoot = new Dictionary<int, Region>();
            for (int i = 0; i < n; i++)
            {
                if (!flag[i]) continue;
                int r = find(i);
                Region g;
                if (!byRoot.TryGetValue(r, out g)) { g = new Region(); byRoot[r] = g; }
                double area = from == null ? ix.Area[i] : AreaOf(mesh, i);
                Vec3 normal = ix.N[from == null ? i : from[i]];
                g.Area += area;
                g.Tris.Add(i);
                g.NSum = g.NSum + normal * area;
                if (least != null && least[i] < g.Min) g.Min = least[i];
                if (least != null && least[i] < 0.4) g.Paper += area;
                foreach (int v in mesh.Triangles[i]) { g.Lo = Vec3.Min(g.Lo, mesh.Vertices[v]); g.Hi = Vec3.Max(g.Hi, mesh.Vertices[v]); }
            }
            List<Region> list = new List<Region>(byRoot.Values);
            if (list.Count <= 400)
            {
                bool merged = true;
                while (merged)
                {
                    merged = false;
                    for (int a = 0; a < list.Count && !merged; a++)
                        for (int b = a + 1; b < list.Count && !merged; b++)
                        {
                            if (!list[a].Box.Overlaps(list[b].Box, near)) continue;
                            Region x = list[a], y = list[b];
                            x.Area += y.Area;
                            x.Paper += y.Paper;
                            x.Tris.AddRange(y.Tris);
                            x.NSum = x.NSum + y.NSum;
                            x.Min = Math.Min(x.Min, y.Min);
                            x.Lo = Vec3.Min(x.Lo, y.Lo);
                            x.Hi = Vec3.Max(x.Hi, y.Hi);
                            list.RemoveAt(b);
                            merged = true;
                        }
                }
            }
            list.Sort(delegate(Region p, Region q) { return q.Area.CompareTo(p.Area); });
            return list;
        }

        static string Where(Region g)
        {
            Box3 b = g.Box;
            return "x " + Mm(b.Min.X) + " to " + Mm(b.Max.X) + ", y " + Mm(b.Min.Y) + " to " + Mm(b.Max.Y) + ", z " + Mm(b.Min.Z) + " to " + Mm(b.Max.Z);
        }

        static string Places(List<Region> list, Func<Region, string> one)
        {
            List<string> parts = new List<string>();
            int shown = 0;
            foreach (Region g in list)
            {
                if (shown == 3) break;
                parts.Add(one(g));
                shown++;
            }
            string s = string.Join("; ", parts.ToArray());
            if (list.Count > shown) s += "; and " + (list.Count - shown) + " smaller " + (list.Count - shown == 1 ? "place" : "places");
            return s;
        }

        const double Facing = 0.85;

        static double Piece(MeshIndex ix) { return Math.Max(0.5, ix.Bounds.Size.Length / 200); }

        static bool Wall(MeshIndex ix, int tri, Vec3 p, double reach, out double t, out double facing)
        {
            int hit;
            facing = 0;
            Vec3 dir = -ix.N[tri];
            if (!ix.Ray(p, dir, reach, tri, out t, out hit)) return false;
            facing = ix.N[hit].Dot(dir);
            return facing > 0;
        }

        void Walls(MeshIndex ix)
        {
            int n = Mesh.Triangles.Count;
            Thin = new bool[n];
            triMin = new double[n];
            bool[] mixed = new bool[n];
            double shell = 0;
            double total = 0;
            for (int i = 0; i < n; i++) total += ix.Area[i];
            double target = total / 30000;
            double reach = ix.Bounds.Size.Length * 1.01 + 1, piece = Piece(ix);
            List<double> ts = new List<double>(), ws = new List<double>();
            double minT = double.MaxValue, sturdy = double.MaxValue;
            Vec3 minAt = new Vec3(0, 0, 0), sturdyAt = minAt;
            for (int i = 0; i < n; i++)
            {
                triMin[i] = double.MaxValue;
                if (ix.Area[i] <= 0) continue;
                double along = Math.Max(ix.E1[i].Length, Math.Max(ix.E2[i].Length, (ix.E1[i] - ix.E2[i]).Length));
                int k = Math.Max(1, Math.Min(25, (int)Math.Ceiling(Math.Max(ix.Area[i] / target, along / (2 * piece))))), thinHere = 0;
                double nearest = double.MaxValue;
                double nz = Math.Abs(ix.N[i].Z);
                double shellN = Math.Max(WallShell * Math.Sqrt(Math.Max(0, 1 - nz * nz)), FlatShell * nz);
                for (int j = 0; j < k; j++)
                {
                    double r1 = (j + 0.5) / k, r2 = Halton(j + 1);
                    if (r1 + r2 > 1) { r1 = 1 - r1; r2 = 1 - r2; }
                    Vec3 p = ix.A[i] + ix.E1[i] * r1 + ix.E2[i] * r2;
                    double t, facing;
                    if (!Wall(ix, i, p, reach, out t, out facing)) { shell += ix.Area[i] / k * shellN; continue; }
                    shell += ix.Area[i] / k * Math.Min(shellN, t / 2);
                    if (facing < Facing && t < 2 * ThinLimit) continue;
                    ts.Add(t);
                    ws.Add(ix.Area[i] / k);
                    if (facing < Facing) continue;
                    if (t < ThinLimit) thinHere++;
                    if (t < nearest) nearest = t;
                    if (t < minT) { minT = t; minAt = p - ix.N[i] * (t / 2); }
                    if (t >= ThinLimit && t < sturdy) { sturdy = t; sturdyAt = p - ix.N[i] * (t / 2); }
                }
                triMin[i] = nearest;
                if (nearest < ThinLimit) Thin[i] = true;
                mixed[i] = thinHere > 0 && thinHere < k;
            }
            ShellVolume = shell;
            ShownThin = Thin;
            if (ts.Count == 0) return;
            double[] ta = ts.ToArray(), wa = ws.ToArray();
            Array.Sort(ta, wa);
            double sum = 0;
            foreach (double w in wa) sum += w;
            double acc = 0, p5 = ta[ta.Length - 1], med = p5;
            bool got5 = false, gotMed = false;
            for (int i = 0; i < ta.Length; i++)
            {
                acc += wa[i];
                if (!got5 && acc >= sum * 0.05) { p5 = ta[i]; got5 = true; }
                if (!gotMed && acc >= sum * 0.5) { med = ta[i]; gotMed = true; }
            }
            int[] from = null;
            double[] least = triMin;
            if (Array.IndexOf(mixed, true) >= 0) from = Refine(ix, mixed, reach, out least);
            List<Region> thin = Array.IndexOf(ShownThin, true) >= 0 ? Regions(ix, Shown, from, ShownThin, least, ThinLimit + 0.05) : new List<Region>();
            double speck = Math.Max(0.05, Math.Min(1, 0.0003 * total));
            if (thin.RemoveAll(delegate(Region g) { return g.Area < speck; }) > 0)
            {
                ShownThin = (bool[])ShownThin.Clone();
                for (int i = 0; i < ShownThin.Length; i++)
                {
                    int[] t = Shown.Triangles[i];
                    Vec3 mid = (Shown.Vertices[t[0]] + Shown.Vertices[t[1]] + Shown.Vertices[t[2]]) / 3;
                    if (ShownThin[i] && !thin.Exists(delegate(Region g) { return g.Box.Overlaps(new Box3(mid, mid), 1e-6); })) ShownThin[i] = false;
                }
                if (thin.Count == 0) { minT = sturdy; minAt = sturdyAt; }
                else if (!thin.Exists(delegate(Region g) { return g.Box.Overlaps(new Box3(minAt, minAt), 0.5); }))
                {
                    Region least1 = thin[0];
                    foreach (Region g in thin) if (g.Min < least1.Min) least1 = g;
                    minT = least1.Min;
                    minAt = least1.Box.Center;
                }
            }
            MinWall = minT == double.MaxValue ? ta[0] : minT;
            MinWallAt = minAt;
            string line = "walls: " + (minT == double.MaxValue ? "" : "thinnest " + Mm(minT) + " mm" + In(minAt, minT / 2 + 0.05) + " near " + P(minAt) + "; ") + "95% of the surface is on walls of at least " + Mm(p5) + " mm (median " + Mm(med) + " mm)";
            if (thin.Count > 0)
            {
                foreach (Region g in thin) ThinArea += g.Area;
                Sights(ix, Shown, thin);
                line += "; walls thinner than " + Mm(ThinLimit) + " mm" + Red + " cover " + Sq(ThinArea) + " mm2 in " + (thin.Count == 1 ? "1 place: " : thin.Count + " places: ") + Places(thin, delegate(Region g) { return Sq(g.Area) + " mm2 at " + Where(g) + ", thinnest " + Mm(g.Min) + " mm" + g.Seen; });
                bool zero = false;
                foreach (Region g in thin) if (g.Min < 0.01) zero = true;
                if (zero) line += ". A 0 mm wall means two faces meet inside the part: parts that only touch face to face, or a cut that leaves a paper-thin skin. Overlap touching parts a little (0.01 mm is enough) so they fuse";
            }
            Lines.Add(line);
            List<Region> paper = thin.FindAll(delegate(Region g) { return g.Paper > 12; });
            if (paper.Count > 0)
                Faults.Add("a wall thinner than 0.4 mm is left at " + Where(paper[0]) + (paper.Count > 1 ? " and in " + (paper.Count - 1) + (paper.Count == 2 ? " more place" : " more places") : "") + ", too thin to print: let the cut run right through there or leave at least 1.2 mm");
        }

        int[] Refine(MeshIndex ix, bool[] mixed, double reach, out double[] least)
        {
            Mesh m = new Mesh();
            m.Vertices.AddRange(Mesh.Vertices);
            bool colors = Mesh.Colors != null && Mesh.Colors.Count == Mesh.Triangles.Count;
            List<int[]> tris = new List<int[]>(Mesh.Triangles);
            List<int> from = new List<int>();
            List<bool> open = new List<bool>(mixed), thin = new List<bool>(Thin);
            List<double> low = new List<double>(triMin);
            for (int i = 0; i < tris.Count; i++) from.Add(i);
            double limit = Piece(ix);
            for (int round = 0; round < 12 && tris.Count < 400000; round++)
            {
                Dictionary<long, int> mid = new Dictionary<long, int>(MinGent.Workspace.LongKeys.Mixed);
                Func<int, int, long> key = delegate(int a, int b) { return a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; };
                for (int i = 0; i < tris.Count; i++)
                {
                    if (!open[i]) continue;
                    int[] t = tris[i];
                    for (int e = 0; e < 3; e++)
                    {
                        int a = t[e], b = t[(e + 1) % 3];
                        if ((m.Vertices[a] - m.Vertices[b]).Length <= limit || mid.ContainsKey(key(a, b))) continue;
                        mid[key(a, b)] = m.Vertices.Count;
                        m.Vertices.Add((m.Vertices[a] + m.Vertices[b]) / 2);
                    }
                }
                if (mid.Count == 0) break;
                List<int[]> nt = new List<int[]>();
                List<int> nf = new List<int>();
                List<bool> no = new List<bool>(), nth = new List<bool>();
                List<double> nl = new List<double>();
                for (int i = 0; i < tris.Count; i++)
                {
                    int[] t = tris[i], s = new int[3];
                    int cut = 0;
                    for (int e = 0; e < 3; e++) { if (mid.TryGetValue(key(t[e], t[(e + 1) % 3]), out s[e])) cut++; else s[e] = -1; }
                    if (cut == 0) { nt.Add(t); nf.Add(from[i]); no.Add(open[i]); nth.Add(thin[i]); nl.Add(low[i]); continue; }
                    List<int[]> kids = new List<int[]>();
                    if (cut == 3) { kids.Add(new[] { t[0], s[0], s[2] }); kids.Add(new[] { s[0], t[1], s[1] }); kids.Add(new[] { s[2], s[1], t[2] }); kids.Add(new[] { s[0], s[1], s[2] }); }
                    else if (cut == 1)
                    {
                        int e = s[0] >= 0 ? 0 : s[1] >= 0 ? 1 : 2;
                        kids.Add(new[] { t[e], s[e], t[(e + 2) % 3] });
                        kids.Add(new[] { s[e], t[(e + 1) % 3], t[(e + 2) % 3] });
                    }
                    else
                    {
                        int e = s[0] < 0 ? 0 : s[1] < 0 ? 1 : 2, a = t[e], b = t[(e + 1) % 3], c = t[(e + 2) % 3], bc = s[(e + 1) % 3], ca = s[(e + 2) % 3];
                        kids.Add(new[] { ca, bc, c });
                        if ((m.Vertices[a] - m.Vertices[bc]).Length <= (m.Vertices[b] - m.Vertices[ca]).Length) { kids.Add(new[] { a, b, bc }); kids.Add(new[] { a, bc, ca }); }
                        else { kids.Add(new[] { a, b, ca }); kids.Add(new[] { b, bc, ca }); }
                    }
                    foreach (int[] q in kids)
                    {
                        bool isThin = thin[i], isOpen = false;
                        double best = low[i];
                        if (open[i])
                        {
                            Vec3 a = m.Vertices[q[0]], b = m.Vertices[q[1]], c = m.Vertices[q[2]];
                            int hits = 0;
                            best = double.MaxValue;
                            for (int j = 0; j < 4; j++)
                            {
                                double u = j == 0 ? 1.0 / 3 : j == 1 ? 0.8 : 0.1, v = j == 0 ? 1.0 / 3 : j == 2 ? 0.8 : 0.1, wall, facing;
                                if (Wall(ix, from[i], a * (1 - u - v) + b * u + c * v, reach, out wall, out facing) && facing >= Facing && wall < ThinLimit) { hits++; best = Math.Min(best, wall); }
                            }
                            isThin = hits >= 2;
                            isOpen = hits > 0 && hits < 4;
                        }
                        nt.Add(q); nf.Add(from[i]); no.Add(isOpen); nth.Add(isThin); nl.Add(best);
                    }
                }
                tris = nt; from = nf; open = no; thin = nth; low = nl;
            }
            m.Triangles.AddRange(tris);
            if (colors) foreach (int o in from) m.Colors.Add(Mesh.Colors[o]);
            Shown = m;
            ShownThin = thin.ToArray();
            least = low.ToArray();
            return from.ToArray();
        }

        void Material()
        {
            if (double.IsNaN(ShellVolume)) return;
            double vol = Math.Max(0, Mesh.Volume);
            if (vol <= 0) return;
            double sh = Math.Min(ShellVolume, vol);
            double mat = sh + (vol - sh) * Infill;
            Grams = mat / 1000 * 1.24;
            FilamentMetres = mat / (Math.PI * 0.875 * 0.875) / 1000;
            Lines.Add("filament with 2 walls, " + Mm(FlatShell) + " mm top and bottom and " + (Infill * 100).ToString("0", Inv) + "% infill: about " + (Grams < 10 ? Grams.ToString("0.#", Inv) : Grams.ToString("#,0", Inv)) + " g of PLA or PETG (" + (FilamentMetres < 10 ? FilamentMetres.ToString("0.#", Inv) : FilamentMetres.ToString("#,0", Inv)) + " m of 1.75 mm filament)");
        }

        static double Halton(int i)
        {
            double f = 1, r = 0;
            while (i > 0) { f /= 2; r += f * (i % 2); i /= 2; }
            return r;
        }

        internal static readonly double Leans = Math.Cos(Math.PI / 180 * 44);

        static readonly Vec3[] Downs = { new Vec3(0, 0, -1), new Vec3(0, 0, 1), new Vec3(0, -1, 0), new Vec3(0, 1, 0), new Vec3(-1, 0, 0), new Vec3(1, 0, 0) };
        static readonly string[] DownNames = { "as modelled (-Z side down)", "upside down (+Z side down)", "-Y side down", "+Y side down", "-X side down", "+X side down" };

        internal static Vec3 Down(int o) { return Downs[o]; }

        internal static int BestDown(MeshIndex ix, out double[] bed, out double[] over)
        {
            Mesh Mesh = ix.Mesh;
            int n = Mesh.Triangles.Count;
            bed = new double[6];
            over = new double[6];
            double cos45 = Leans, volume = Math.Abs(Mesh.Volume);
            double[] cost = new double[6];
            Vec3 size = ix.Bounds.Size;
            for (int o = 0; o < 6; o++)
            {
                Vec3 d = Downs[o], lo = new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), hi = new Vec3(-double.MaxValue, -double.MaxValue, -double.MaxValue);
                double ext = -double.MaxValue;
                foreach (Vec3 v in Mesh.Vertices) ext = Math.Max(ext, v.Dot(d));
                for (int i = 0; i < n; i++)
                {
                    double nd = ix.N[i].Dot(d);
                    if (nd < cos45) continue;
                    int[] t = Mesh.Triangles[i];
                    Vec3 a = Mesh.Vertices[t[0]], b = Mesh.Vertices[t[1]], c = Mesh.Vertices[t[2]];
                    double ha = ext - a.Dot(d), hb = ext - b.Dot(d), hc = ext - c.Dot(d);
                    if (nd > 0.9998 && ha < 0.01 && hb < 0.01 && hc < 0.01)
                    {
                        bed[o] += ix.Area[i];
                        lo = Vec3.Min(lo, Vec3.Min(a, Vec3.Min(b, c)));
                        hi = Vec3.Max(hi, Vec3.Max(a, Vec3.Max(b, c)));
                        continue;
                    }
                    over[o] += ix.Area[i];
                    double high = (ha + hb + hc) / 3;
                    cost[o] += ix.Area[i] * nd * (high + 2) * (nd < 0.985 && Math.Min(ha, Math.Min(hb, hc)) < 4 ? 6 : 1);
                }
                if (bed[o] < 1) { cost[o] += volume * 1.8; continue; }
                Vec3 foot = hi - lo;
                double tall = Math.Abs(size.Dot(d)), narrow = Math.Min(Math.Abs(d.X) > 0.5 ? double.MaxValue : foot.X, Math.Min(Math.Abs(d.Y) > 0.5 ? double.MaxValue : foot.Y, Math.Abs(d.Z) > 0.5 ? double.MaxValue : foot.Z));
                double flat = size.X * size.Y * size.Z / Math.Max(1e-6, tall);
                cost[o] += volume * 0.3 * Math.Max(0, tall / Math.Max(0.1, narrow) - 3) + volume * 0.3 * Math.Max(0, 1 - bed[o] / flat / 0.05);
            }
            int best = 0;
            if (Array.Exists(bed, delegate(double x) { return x >= 1; })) for (int o = 0; o < 6; o++) if (bed[o] < 1) cost[o] = double.MaxValue / 4;
            for (int o = 1; o < 6; o++) if (cost[o] < cost[best]) best = o;
            return best != 0 && cost[0] < double.MaxValue && (cost[best] > 0.6 * cost[0] || cost[0] < 300) ? 0 : best;
        }

        internal sealed class Hang
        {
            public double Area, High;
            public Vec3 At;
            public bool Flat;
        }

        internal static string Spots(MeshIndex ix, int side)
        {
            Mesh m = ix.Mesh;
            Vec3 d = Downs[side];
            double ext = -double.MaxValue;
            foreach (Vec3 v in m.Vertices) ext = Math.Max(ext, v.Dot(d));
            bool[] flag = new bool[m.Triangles.Count];
            for (int i = 0; i < flag.Length; i++)
            {
                double nd = ix.N[i].Dot(d);
                if (nd < Leans) continue;
                int[] t = m.Triangles[i];
                flag[i] = nd < 0.9998 || Math.Min(m.Vertices[t[0]].Dot(d), Math.Min(m.Vertices[t[1]].Dot(d), m.Vertices[t[2]].Dot(d))) < ext - 0.01;
            }
            List<Region> rs = Regions(ix, m, null, flag, null);
            rs.RemoveAll(delegate(Region g) { return g.Area < 12; });
            if (rs.Count == 0) return null;
            Dictionary<long, int> rim = new Dictionary<long, int>(LongKeys.Mixed);
            for (int i = 0; i < flag.Length; i++)
            {
                if (!flag[i]) continue;
                int[] t = m.Triangles[i];
                for (int k = 0; k < 3; k++) { int a = t[k], b = t[(k + 1) % 3]; long key = (long)Math.Min(a, b) << 32 | (uint)Math.Max(a, b); int n; rim.TryGetValue(key, out n); rim[key] = n + 1; }
            }
            Dictionary<Region, double> round = new Dictionary<Region, double>();
            foreach (KeyValuePair<long, int> e in rim)
            {
                if (e.Value != 1) continue;
                Vec3 a = m.Vertices[(int)(e.Key >> 32)], b = m.Vertices[(int)(e.Key & 0xffffffff)], mid = (a + b) * 0.5;
                Region at = rs.Find(delegate(Region g) { return g.Box.Overlaps(new Box3(mid, mid), 0.01); });
                double sum;
                if (at == null) continue;
                round.TryGetValue(at, out sum);
                round[at] = sum + (a - b).Length;
            }
            return Places(rs.Count > 2 ? rs.GetRange(0, 2) : rs, delegate(Region g)
            {
                Vec3 box = g.Box.Size;
                double sum, lean = Math.Min(1, g.NSum.Dot(d) / g.Area), across = Math.Min(d.X != 0 ? double.MaxValue : box.X, Math.Min(d.Y != 0 ? double.MaxValue : box.Y, d.Z != 0 ? double.MaxValue : box.Z));
                if (round.TryGetValue(g, out sum) && sum > 0) across = Math.Min(across, 4 * g.Area / sum);
                return Sq(g.Area) + " mm2 " + (lean >= 0.98 ? "of flat ceiling" : "leaning about " + Math.Round(Math.Asin(lean) * 180 / Math.PI) + " degrees") + ", " + Mm(across) + " mm across, near " + P(g.Box.Center);
            });
        }

        internal static string Hangs(MeshIndex ix, int side)
        {
            Hang h = HangOf(ix, side, 0);
            return h == null ? null : Sq(h.Area) + " mm2 near " + P(h.At) + (h.Flat ? " are a flat ceiling" : " are too flat") + " with nothing under them";
        }

        static double Level(MeshIndex ix, int side, out double on)
        {
            Vec3 d = Downs[side];
            double ext = -double.MaxValue, most = 0;
            foreach (Vec3 v in ix.Mesh.Vertices) ext = Math.Max(ext, v.Dot(d));
            double[] at = new double[53];
            for (int i = 0; i < ix.Mesh.Triangles.Count; i++)
            {
                if (ix.N[i].Dot(d) < 0.999) continue;
                int k = (int)Math.Round((ext - ix.Mesh.Vertices[ix.Mesh.Triangles[i][0]].Dot(d)) * 20);
                if (k < at.Length) at[k] += ix.Area[i];
            }
            int top = 0;
            for (int k = 5; k < at.Length; k++) if (at[k] > most) { most = at[k]; top = k; }
            on = at[0];
            if (most < 150 || most < 3 * on) return 0;
            on = most;
            return top / 20.0;
        }

        internal static string Instead(MeshIndex ix, int side, bool many, out int free)
        {
            Vec3 size = ix.Bounds.Size;
            double best = double.MaxValue;
            string way = null;
            int slim = -1;
            free = -1;
            for (int o = 0; o < 6; o++)
            {
                if (o == side) continue;
                double tall = Math.Abs(size.Dot(Downs[o])), narrow = Math.Min(o > 3 ? double.MaxValue : size.X, Math.Min(o == 2 || o == 3 ? double.MaxValue : size.Y, o < 2 ? double.MaxValue : size.Z));
                if (tall > (narrow > 8 ? 13 : 6) * narrow) continue;
                double on, from = Level(ix, o, out on);
                if (on < Math.Max(100, 0.3 * size.X * size.Y * size.Z / Math.Max(1e-6, Math.Abs(size.Dot(Downs[o]))))) continue;
                Hang h = HangOf(ix, o, from);
                List<Start> starts = Aloft(ix, o).FindAll(delegate(Start s) { return s.Low > from + 0.3; });
                if (h == null && starts.Count == 0 && from == 0)
                {
                    if (tall <= 6 * narrow) { free = o; return null; }
                    if (slim < 0) slim = o;
                }
                if (tall > 6 * narrow) continue;
                double score = (h == null ? 0 : h.Area) + 150 * starts.Count + (from > 0 ? 20 : 0);
                if (score >= best) continue;
                best = score;
                List<string> bar = new List<string>();
                if (from > 0) bar.Add("the raised details there (" + Mm(from) + " mm high, like letters) were cut in instead");
                if (h != null) bar.Add(Sq(h.Area) + " mm2 near " + P(h.At) + ", " + Mm(h.High) + " mm above that side, came level with it or rose from it at 45 degrees");
                if (starts.Count > 0) bar.Add((starts.Count == 1 ? "the spot that would start" : "the " + starts.Count + " spots that would start") + " in mid-air there, near " + P(starts[0].At) + (starts.Count == 1 ? "" : " and so on") + ", grew out of something");
                way = " could lie on " + (many ? "their " : "its ") + Plate.Sides[o] + " instead, where " + Sq(on) + " mm2 are flat, if " + string.Join(" and if ", bar.ToArray());
            }
            if (slim < 0) return way;
            free = slim;
            return null;
        }

        static Hang HangOf(MeshIndex ix, int side, double from)
        {
            Box3 box = ix.Bounds;
            Vec3 d = Downs[side], up = -d, u = Math.Abs(d.X) > 0.5 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0), w = Math.Abs(d.Z) > 0.5 ? new Vec3(0, 1, 0) : new Vec3(0, 0, 1);
            Vec3 size = box.Size;
            double wide = Math.Abs(size.Dot(u)), deep = Math.Abs(size.Dot(w)), tall = Math.Abs(size.Dot(up));
            double cell = Math.Max(0.6, Math.Min(2.5, Math.Max(wide, Math.Max(deep, tall)) / 200)), step = cell * 0.75;
            int nu = (int)Math.Ceiling(wide / cell), nw = (int)Math.Ceiling(deep / cell), nk = (int)Math.Ceiling(tall / step);
            if (nu < 3 || nw < 3 || nk < 2) return null;
            Vec3 corner = u * box.Min.Dot(u) + w * box.Min.Dot(w) + up * Math.Min(box.Min.Dot(up), box.Max.Dot(up));
            bool[][] at = new bool[nk][];
            for (int k = 0; k < nk; k++) at[k] = new bool[nu * nw];
            List<double> ts = new List<double>();
            List<int> dirs = new List<int>();
            for (int j = 0; j < nw; j++)
                for (int i = 0; i < nu; i++)
                {
                    ts.Clear();
                    dirs.Clear();
                    ix.AllHits(corner + u * ((i + 0.5) * cell + 1.7e-4) + w * ((j + 0.5) * cell + 2.3e-4) - up, up, ts, dirs);
                    if (ts.Count < 2) continue;
                    double[] t = ts.ToArray();
                    int[] s = dirs.ToArray();
                    Array.Sort(t, s);
                    int inside = 0;
                    for (int h = 0; h + 1 < t.Length; h++)
                    {
                        inside += s[h];
                        if (inside <= 0) continue;
                        int low = Math.Max(0, (int)Math.Ceiling((t[h] - 1) / step - 0.5)), to = Math.Min(nk - 1, (int)Math.Floor((t[h + 1] - 1) / step - 0.5));
                        for (int k = low; k <= to; k++) at[k][j * nu + i] = true;
                    }
                }
            int span = (int)(40 / cell);
            Dictionary<long, int> loose = new Dictionary<long, int>(MinGent.Workspace.LongKeys.Mixed);
            List<long> cells = new List<long>();
            List<double> reach = new List<double>();
            bool[] held = new bool[nu * nw];
            int[] seen = new int[nu * nw];
            for (int k = 1 + (int)Math.Ceiling(from / step - 1e-6); k < nk; k++)
            {
                bool[] now = at[k], below = at[k - 1];
                bool any = false;
                for (int j = 0; j < nw; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int c = j * nu + i;
                        held[c] = false;
                        if (!now[c]) continue;
                        for (int y = Math.Max(0, j - 1); y <= Math.Min(nw - 1, j + 1) && !held[c]; y++) for (int x = Math.Max(0, i - 1); x <= Math.Min(nu - 1, i + 1); x++) if (below[y * nu + x]) { held[c] = true; break; }
                        if (!held[c]) any = true;
                    }
                if (!any) continue;
                Array.Clear(seen, 0, seen.Length);
                List<List<int>> grow = new List<List<int>> { new List<int>() };
                for (int c = 0; c < held.Length; c++) if (held[c]) { seen[c] = 1; grow[0].Add(c); }
                for (int far1 = 0; far1 < grow.Count; far1++)
                    for (int q = 0; q < grow[far1].Count; q++)
                    {
                        int c = grow[far1][q], i = c % nu, j = c / nu;
                        if (seen[c] != far1 + 1) continue;
                        for (int dj = -1; dj <= 1; dj++)
                            for (int di = -1; di <= 1; di++)
                            {
                                int x = i + di, y = j + dj, o = y * nu + x, to = far1 + (di != 0 && dj != 0 ? 7 : 5);
                                if (x < 0 || y < 0 || x >= nu || y >= nw || !now[o] || held[o] || seen[o] != 0 && seen[o] <= to + 1) continue;
                                seen[o] = to + 1;
                                while (grow.Count <= to) grow.Add(new List<int>());
                                grow[to].Add(o);
                            }
                    }
                for (int j = 0; j < nw; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int c = j * nu + i;
                        if (!now[c] || held[c] || seen[c] == 0) continue;
                        if (Rests(now, held, c, 1, i, nu, span) || Rests(now, held, c, nu, j, nw, span)) continue;
                        long id = (long)k * nu * nw + c;
                        loose[id] = cells.Count;
                        cells.Add(id);
                        reach.Add((seen[c] - 1) * cell / 5);
                    }
            }
            if (cells.Count * cell * cell < 60) return null;
            int[] tie = new int[cells.Count];
            for (int i = 0; i < tie.Length; i++) tie[i] = i;
            long layer = (long)nu * nw;
            foreach (KeyValuePair<long, int> c in loose)
                for (int dk = 0; dk <= 2; dk++)
                    for (int dj = -2; dj <= 2; dj++)
                        for (int di = -2; di <= 2; di++)
                        {
                            int i = (int)(c.Key % nu) + di, o;
                            if (dk == 0 && (dj * nu + di <= 0 || Math.Abs(di) > 1 || dj > 1) || i < 0 || i >= nu) continue;
                            if (loose.TryGetValue(c.Key + dk * layer + dj * nu + di, out o)) tie[Root(tie, o)] = Root(tie, c.Value);
                        }
            Dictionary<int, List<long>> groups = new Dictionary<int, List<long>>();
            Dictionary<int, double> far = new Dictionary<int, double>();
            for (int i = 0; i < cells.Count; i++)
            {
                List<long> g;
                int r = Root(tie, i);
                if (!groups.TryGetValue(r, out g)) { groups[r] = g = new List<long>(); far[r] = 0; }
                g.Add(cells[i]);
                far[r] = Math.Max(far[r], reach[i]);
            }
            List<long> worst = null;
            foreach (KeyValuePair<int, List<long>> g in groups)
            {
                double area = g.Value.Count * cell * cell;
                if (area >= (far[g.Key] >= 6 ? 60 : 150) && far[g.Key] >= 4 && (worst == null || g.Value.Count > worst.Count)) worst = g.Value;
            }
            if (worst == null) return null;
            double su = 0, sw = 0, sk = 0, least = double.MaxValue, most = 0;
            foreach (long c in worst)
            {
                double k = c / layer;
                su += c % nu;
                sw += c % layer / nu;
                sk += k;
                least = Math.Min(least, k);
                most = Math.Max(most, k);
            }
            int n = worst.Count;
            long core = worst[0];
            double closest = double.MaxValue;
            foreach (long c in worst)
            {
                double a = (c % nu - su / n) * cell, b = (c % layer / nu - sw / n) * cell, e = (c / layer - sk / n) * step, far1 = a * a + b * b + e * e;
                if (far1 < closest) { closest = far1; core = c; }
            }
            Vec3 mid = corner + u * ((core % nu + 0.5) * cell) + w * ((core % layer / nu + 0.5) * cell) + up * ((core / layer + 0.5) * step);
            return new Hang { Area = n * cell * cell, At = mid, High = Math.Max(0, (sk / n + 0.5) * step - from), Flat = most - least < 2 };
        }

        static bool Rests(bool[] now, bool[] held, int c, int by, int i, int n, int span)
        {
            int a = 1, b = 1;
            while (i - a >= 0 && now[c - a * by] && !held[c - a * by] && a <= span) a++;
            if (i - a < 0 || a > span || !held[c - a * by]) return false;
            while (i + b < n && now[c + b * by] && !held[c + b * by] && a + b <= span) b++;
            return i + b < n && a + b <= span && held[c + b * by];
        }

        internal sealed class Start
        {
            public Vec3 At;
            public double Low, Rise;
        }

        internal static List<Start> Aloft(MeshIndex ix, int side)
        {
            Mesh m = ix.Mesh;
            Vec3 d = Downs[side];
            int n = m.Vertices.Count;
            double ext = -double.MaxValue;
            double[] h = new double[n], key = new double[n];
            int[] order = new int[n], rank = new int[n], first = new int[n + 1];
            for (int i = 0; i < n; i++) { h[i] = -m.Vertices[i].Dot(d); ext = Math.Max(ext, -h[i]); order[i] = i; }
            for (int i = 0; i < n; i++) key[i] = h[i] += ext;
            Array.Sort(key, order);
            for (int i = 0; i < n; i++) rank[order[i]] = i;
            foreach (int[] t in m.Triangles) for (int k = 0; k < 3; k++) first[Math.Max(rank[t[k]], rank[t[(k + 1) % 3]]) + 1]++;
            for (int i = 0; i < n; i++) first[i + 1] += first[i];
            int[] fill = (int[])first.Clone(), lower = new int[first[n]];
            foreach (int[] t in m.Triangles)
                for (int k = 0; k < 3; k++)
                {
                    int a = rank[t[k]], b = rank[t[(k + 1) % 3]];
                    lower[fill[Math.Max(a, b)]++] = Math.Min(a, b);
                }
            int[] up = new int[n];
            Dictionary<int, double> born = new Dictionary<int, double>();
            for (int v = 0; v < n; v++)
            {
                up[v] = v;
                for (int e = first[v]; e < first[v + 1]; e++)
                {
                    int a = Root(up, v), b = Root(up, lower[e]);
                    if (a == b) continue;
                    int young = Math.Max(a, b), old = Math.Min(a, b);
                    if (young != v && key[v] - key[young] >= Least && key[young] > 0.3) born[young] = key[v] - key[young];
                    up[young] = old;
                }
            }
            for (int v = 0; v < n; v++) if (up[v] == v && first[v + 1] - first[v] == 0 && key[v] > 0.3) born[v] = double.MaxValue;
            List<Start> l = new List<Start>();
            if (born.Count == 0) return l;
            Dictionary<int, double> faces = new Dictionary<int, double>();
            int[] flat = new int[n];
            for (int i = 0; i < n; i++) flat[i] = i;
            List<int> level = new List<int>();
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                double nd = ix.N[i].Dot(d);
                for (int k = 0; k < 3; k++)
                {
                    int r = rank[t[k]];
                    if (!born.ContainsKey(r)) continue;
                    double was;
                    faces.TryGetValue(r, out was);
                    faces[r] = was + nd * ix.Area[i];
                }
                if (nd < 0.999) continue;
                level.Add(i);
                int a = Root(flat, rank[t[0]]);
                flat[Root(flat, rank[t[1]])] = a;
                flat[Root(flat, rank[t[2]])] = Root(flat, a);
            }
            Dictionary<int, List<Vec3>> under = new Dictionary<int, List<Vec3>>();
            Dictionary<int, int> of = new Dictionary<int, int>();
            foreach (int r in born.Keys) of[Root(flat, r)] = r;
            foreach (int i in level)
            {
                int[] t = m.Triangles[i];
                int r;
                if (!of.TryGetValue(Root(flat, rank[t[0]]), out r)) continue;
                List<Vec3> at;
                if (!under.TryGetValue(r, out at)) under[r] = at = new List<Vec3>();
                if (at.Count < 40) at.Add((m.Vertices[t[0]] + m.Vertices[t[1]] + m.Vertices[t[2]]) * (1 / 3.0));
            }
            foreach (KeyValuePair<int, double> b in born)
            {
                double down;
                if (!faces.TryGetValue(b.Key, out down) || down <= 0) continue;
                Vec3 p = m.Vertices[order[b.Key]];
                List<Vec3> at;
                if (!under.TryGetValue(b.Key, out at)) at = new List<Vec3> { p };
                int held = 0;
                foreach (Vec3 q in at)
                {
                    List<double> ts = new List<double>();
                    List<int> dirs = new List<int>();
                    ix.AllHits(q - d * 0.02 + new Vec3(1.3e-4, 0.7e-4, 1.1e-4), d, ts, dirs);
                    for (int i = 0; i < ts.Count; i++) if (dirs[i] > 0 && ts[i] < 0.85) { held++; break; }
                }
                if (held * 5 >= at.Count * 2) continue;
                l.Add(new Start { At = p, Low = key[b.Key], Rise = b.Value });
            }
            l.Sort(delegate(Start a, Start b) { return a.Low != b.Low ? a.Low.CompareTo(b.Low) : a.At.X.CompareTo(b.At.X); });
            return l;
        }

        const double Least = 2;

        static int Root(int[] up, int x)
        {
            while (up[x] != x) { up[x] = up[up[x]]; x = up[x]; }
            return x;
        }

        internal static string Floats(List<Start> l)
        {
            if (l.Count == 0) return null;
            List<string> spots = l.ConvertAll(delegate(Start s) { return Mm(s.Low) + " mm above the bed near " + P(s.At); });
            int more = spots.Count - 3;
            if (more > 0) spots.RemoveRange(3, more);
            return (l.Count == 1 ? "" : "in " + l.Count + " places: ") + string.Join(", ", spots.ToArray()) + (more > 0 ? " and " + more + " more" : "") + ", with nothing under " + (l.Count == 1 ? "it" : "them");
        }

        internal const string Grounded = ": let it grow out of the part below at 45 degrees, turn the part around or split it there";

        internal const string Steeper = ": make it rise at 45 degrees or steeper, or change the shape so that this side lies on the bed";

        string Foot(int side)
        {
            Vec3 s = Mesh.Bounds.Size;
            double[] all = { s.X, s.Y, s.Z };
            int up = side < 2 ? 2 : side < 4 ? 1 : 0;
            double tall = all[up], narrow = Math.Min(all[(up + 1) % 3], all[(up + 2) % 3]);
            return tall > 6 * narrow && tall > 40 ? " (tall on a narrow foot, so tell the user to print it with a brim)" : "";
        }

        void Printing(MeshIndex ix)
        {
            int n = Mesh.Triangles.Count;
            double cos45 = Leans;
            double[] bed, over;
            int best = BestDown(ix, out bed, out over);
            if (lay) Side = down >= 0 ? down : best;
            List<Start> aloft = Aloft(ix, Side);
            string hangs = Hangs(ix, Side), floats = Floats(aloft), way = null;
            int free = -1;
            if (who == null && (hangs != null || floats != null))
            {
                way = Instead(ix, Side, false, out free);
                if (free >= 0 && lay && down < 0) { Side = best = free; hangs = floats = null; aloft.Clear(); }
            }
            string line = (lay && down >= 0 ? "printed with its " + Plate.Sides[Side] + " down, as you said with bed" + (Side != 0 ? ", and saved lying that way (all positions here are as you modelled it)" : "") : Side != 0 ? "prints best with its " + Plate.Sides[Side] + " down, so the file is saved lying that way (all positions here are as you modelled it; part(\"name\", bed=BOTTOM) keeps another side down)" : "printed " + DownNames[0]) + Foot(Side) + ": bed contact " + Sq(bed[Side]) + " mm2, overhangs past 45 degrees " + (over[Side] < 0.05 ? "none" : Sq(over[Side]) + " mm2");
            if (over[Side] >= 0.05)
            {
                bool[] flag = new bool[n];
                Vec3 d0 = Downs[Side];
                double ext0 = -double.MaxValue;
                foreach (Vec3 v in Mesh.Vertices) ext0 = Math.Max(ext0, v.Dot(d0));
                for (int i = 0; i < n; i++)
                {
                    double nd = ix.N[i].Dot(d0);
                    if (nd < cos45) continue;
                    int[] t = Mesh.Triangles[i];
                    bool onBed = nd > 0.9998 && Mesh.Vertices[t[0]].Dot(d0) > ext0 - 0.01 && Mesh.Vertices[t[1]].Dot(d0) > ext0 - 0.01 && Mesh.Vertices[t[2]].Dot(d0) > ext0 - 0.01;
                    if (!onBed) flag[i] = true;
                }
                List<Region> rs = Regions(ix, flag);
                bool told = false;
                int small = rs.RemoveAll(delegate(Region g) { return g.Area < Math.Min(100, 0.03 * over[Side]); });
                if (rs.Count == 0) line += ", all in " + small + (small == 1 ? " small spot" : " small spots");
                else line += " in " + (rs.Count == 1 ? "1 place: " : rs.Count + " places: ") + Places(rs, delegate(Region g)
                {
                    string s = Sq(g.Area) + " mm2 at " + Where(g);
                    Vec3 box = g.Box.Size;
                    double low = ext0 - (d0.X * (d0.X > 0 ? g.Hi.X : g.Lo.X) + d0.Y * (d0.Y > 0 ? g.Hi.Y : g.Lo.Y) + d0.Z * (d0.Z > 0 ? g.Hi.Z : g.Lo.Z));
                    if (low < 0.05)
                    {
                        s += told ? " (at the bed too)" : " (a rounded or sloped edge right at the bed: chamfer it at 45 degrees or keep it sharp, for example smooth(r, bottom=false) or cuboid(..., except=BOTTOM))";
                        told = true;
                    }
                    else if (g.NSum.Dot(d0) >= 0.98 * g.Area) s += " (a flat ceiling " + Mm(Math.Min(d0.X != 0 ? double.MaxValue : box.X, Math.Min(d0.Y != 0 ? double.MaxValue : box.Y, d0.Z != 0 ? double.MaxValue : box.Z))) + " mm across: it prints as a bridge if both ends rest on walls, fine up to about 20 mm)";
                    return s;
                });
                if (small > 0 && rs.Count > 0) line += "; and " + small + " small " + (small == 1 ? "one that prints" : "ones that print") + " fine";
            }
            Lines.Add(line);
            if (floats != null && who != null)
            {
                List<string> names = new List<string>();
                foreach (Start s in aloft) { string name = who(s.At); if (name != null && !names.Contains(name)) names.Add(name); }
                if (names.Count > 0)
                {
                    string all = names.Count == 1 ? names[0] : string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
                    Faults.Insert(0, all + (names.Count == 1 ? " starts" : " start") + " in mid-air " + floats + ": a printer can't begin there. Leave out print_in_place, so that every part is saved as its own file lying flat, or give each one something to start on");
                    floats = null;
                }
            }
            if (floats != null) Faults.Add("it starts in mid-air " + floats + Grounded);
            if (hangs != null) Faults.Add("it needs support to print, " + hangs + Steeper);
            if (way != null) Faults.Add("it" + way);
            if (free >= 0 && Side != free) Lines.Add("lying on its " + Plate.Sides[free] + " it prints without support");
            Support = floats != null || hangs != null;
            if (best != 0 && Side == 0 && down < 0) Lines.Add("better print orientation: " + DownNames[best] + ", bed contact " + Sq(bed[best]) + " mm2, overhangs " + (over[best] < 0.05 ? "none" : Sq(over[best]) + " mm2"));
            if (bed[0] < 1 && best == 0) Lines.Add("no flat face lies on the bed in any axis direction; it needs supports or a flat side added");
        }

        void Fits(MeshIndex ix, Mesh reference)
        {
            if (!reference.Gives) Against(ix, new MeshIndex(reference));
            else if (reference.Firm != null && reference.Firm.Triangles.Count > 0) Against(ix, new MeshIndex(reference.Firm));
        }

        void Against(MeshIndex ix, MeshIndex rx)
        {
            Box3 rb = rx.Bounds;
            Vec3 rs = rb.Size;
            Lines.Add("reference: size " + Mm(rs.X) + " x " + Mm(rs.Y) + " x " + Mm(rs.Z) + " mm (x " + Mm(rb.Min.X) + " to " + Mm(rb.Max.X) + ", y " + Mm(rb.Min.Y) + " to " + Mm(rb.Max.Y) + ", z " + Mm(rb.Min.Z) + " to " + Mm(rb.Max.Z) + ")");
            Vec3 pa, pb;
            double d = TriDist.Min(ix, rx, out pa, out pb);
            Clearance = d;
            bool overlapBoxes = ix.Bounds.Overlaps(rb, 1e-6);
            bool inside = overlapBoxes && d > 0 && (rx.Contains(Mesh.Vertices[Mesh.Triangles[0][0]]) || ix.Contains(Reference.Vertices[Reference.Triangles[0][0]]));
            if (d > 0.001 && !inside)
            {
                Lines.Add("clearance to the reference: " + Mm(d) + " mm, closest at " + P(pa) + " on the model and " + P(pb) + " on the reference");
                return;
            }
            Vec3 at;
            double ov = Overlap(ix, rx, out at);
            OverlapVolume = ov;
            if (ov > 0.5) Faults.Add("the model overlaps the reference near " + P(at) + (Reference != null && Reference.Drawn ? " (something soft that is meant to be squeezed there gets soft=true in its part())" : ""));
            if (ov > 0.5) Lines.Add("OVERLAPS the reference by " + (ov >= 1000 ? (ov / 1000).ToString("0.##", Inv) + " cm3" : Sq(ov) + " mm3") + ", centred near " + P(at));
            else Lines.Add("touches the reference near " + P(pa) + " without overlapping it");
        }

        static double Overlap(MeshIndex a, MeshIndex b, out Vec3 at)
        {
            Vec3 lo = Vec3.Max(a.Bounds.Min, b.Bounds.Min), hi = Vec3.Min(a.Bounds.Max, b.Bounds.Max);
            at = (lo + hi) * 0.5;
            if (lo.X >= hi.X || lo.Y >= hi.Y || lo.Z >= hi.Z) return 0;
            double L = Math.Max(hi.X - lo.X, hi.Y - lo.Y);
            double cell = L / 200;
            int nx = Math.Max(1, (int)Math.Ceiling((hi.X - lo.X) / cell)), ny = Math.Max(1, (int)Math.Ceiling((hi.Y - lo.Y) / cell));
            double cx = (hi.X - lo.X) / nx, cy = (hi.Y - lo.Y) / ny;
            double z0 = Math.Min(a.Bounds.Min.Z, b.Bounds.Min.Z) - 1;
            Vec3 up = new Vec3(0, 0, 1);
            double vol = 0;
            Vec3 acc = new Vec3(0, 0, 0);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    Vec3 o = new Vec3(lo.X + (i + 0.5137) * cx, lo.Y + (j + 0.4729) * cy, z0);
                    List<double[]> ia = a.Inside(o, up), ib = b.Inside(o, up);
                    foreach (double[] p in ia)
                        foreach (double[] q in ib)
                        {
                            double s = Math.Max(p[0], q[0]), e = Math.Min(p[1], q[1]);
                            if (e <= s) continue;
                            double v = (e - s) * cx * cy;
                            vol += v;
                            acc = acc + new Vec3(o.X, o.Y, z0 + (s + e) / 2) * v;
                        }
                }
            if (vol > 0) at = acc / vol;
            return vol;
        }
    }

    sealed class Raster
    {
        public readonly int W, H;
        public readonly float[] Z;
        public readonly int[] C;

        public Raster(int w, int h, int bg)
        {
            W = w; H = h;
            Z = new float[w * h];
            C = new int[w * h];
            for (int i = 0; i < Z.Length; i++) { Z[i] = float.PositiveInfinity; C[i] = bg; }
        }

        public void Triangle(double x0, double y0, double z0, double x1, double y1, double z1, double x2, double y2, double z2, int color)
        {
            double area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
            if (Math.Abs(area) < 1e-12) return;
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2)))), maxX = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2))));
            int minY = Math.Max(0, (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2)))), maxY = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2))));
            double inv = 1 / area;
            for (int y = minY; y <= maxY; y++)
            {
                double py = y + 0.5;
                int row = y * W;
                for (int x = minX; x <= maxX; x++)
                {
                    double px = x + 0.5;
                    double w0 = ((x1 - px) * (y2 - py) - (x2 - px) * (y1 - py)) * inv;
                    if (w0 < -1e-9) continue;
                    double w1 = ((x2 - px) * (y0 - py) - (x0 - px) * (y2 - py)) * inv;
                    if (w1 < -1e-9) continue;
                    double w2 = 1 - w0 - w1;
                    if (w2 < -1e-9) continue;
                    float z = (float)(w0 * z0 + w1 * z1 + w2 * z2);
                    int i = row + x;
                    if (z < Z[i]) { Z[i] = z; C[i] = color; }
                }
            }
        }

        public void Line(double x0, double y0, double z0, double x1, double y1, double z1, int color, double width, double bias, bool depth)
        {
            double len = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            int steps = Math.Max(1, (int)Math.Ceiling(len / 0.5));
            double r = width / 2, r2 = r * r;
            int prevX = int.MinValue, prevY = int.MinValue;
            for (int s = 0; s <= steps; s++)
            {
                double t = (double)s / steps;
                double cx = x0 + (x1 - x0) * t, cy = y0 + (y1 - y0) * t, cz = z0 + (z1 - z0) * t;
                int ix = (int)Math.Floor(cx), iy = (int)Math.Floor(cy);
                if (ix == prevX && iy == prevY) continue;
                prevX = ix; prevY = iy;
                int ri = (int)Math.Ceiling(r);
                for (int y = iy - ri; y <= iy + ri; y++)
                {
                    if (y < 0 || y >= H) continue;
                    for (int x = ix - ri; x <= ix + ri; x++)
                    {
                        if (x < 0 || x >= W) continue;
                        double dx = x + 0.5 - cx, dy = y + 0.5 - cy;
                        if (dx * dx + dy * dy > r2) continue;
                        int i = y * W + x;
                        if (depth && cz - bias > Z[i]) continue;
                        C[i] = color;
                    }
                }
            }
        }
    }

    sealed class Cam
    {
        public Vec3 R, U, F;
        public double S, Cx, Cy, Ox, Oy;

        public static Cam Looking(Vec3 from)
        {
            Cam c = new Cam();
            c.F = (-from).Normalized;
            Vec3 r = c.F.Cross(new Vec3(0, 0, 1));
            c.R = r.Length < 1e-9 ? (c.F.Z < 0 ? new Vec3(1, 0, 0) : new Vec3(1, 0, 0)) : r.Normalized;
            c.U = c.R.Cross(c.F).Normalized;
            return c;
        }

        public double X(Vec3 p) { return Ox + (p.Dot(R) - Cx) * S; }
        public double Y(Vec3 p) { return Oy - (p.Dot(U) - Cy) * S; }
        public double D(Vec3 p) { return p.Dot(F); }

        public void Fit(Box3 b, double w, double h, double ox, double oy)
        {
            double minR = double.MaxValue, maxR = -double.MaxValue, minU = double.MaxValue, maxU = -double.MaxValue;
            for (int k = 0; k < 8; k++)
            {
                Vec3 p = new Vec3((k & 1) == 0 ? b.Min.X : b.Max.X, (k & 2) == 0 ? b.Min.Y : b.Max.Y, (k & 4) == 0 ? b.Min.Z : b.Max.Z);
                minR = Math.Min(minR, p.Dot(R)); maxR = Math.Max(maxR, p.Dot(R));
                minU = Math.Min(minU, p.Dot(U)); maxU = Math.Max(maxU, p.Dot(U));
            }
            Cx = (minR + maxR) / 2;
            Cy = (minU + maxU) / 2;
            S = Math.Min(w / Math.Max(maxR - minR, 1e-6), h / Math.Max(maxU - minU, 1e-6));
            Ox = ox;
            Oy = oy;
        }

        public void Extent(Box3 b, out double wr, out double hu)
        {
            double minR = double.MaxValue, maxR = -double.MaxValue, minU = double.MaxValue, maxU = -double.MaxValue;
            for (int k = 0; k < 8; k++)
            {
                Vec3 p = new Vec3((k & 1) == 0 ? b.Min.X : b.Max.X, (k & 2) == 0 ? b.Min.Y : b.Max.Y, (k & 4) == 0 ? b.Min.Z : b.Max.Z);
                minR = Math.Min(minR, p.Dot(R)); maxR = Math.Max(maxR, p.Dot(R));
                minU = Math.Min(minU, p.Dot(U)); maxU = Math.Max(maxU, p.Dot(U));
            }
            wr = maxR - minR;
            hu = maxU - minU;
        }
    }

    sealed class SceneMesh
    {
        public Mesh M;
        public Vec3[] N;
        public List<int[]> Edges = new List<int[]>();
        public bool[] Feature, Step;

        public SceneMesh(Mesh m)
        {
            M = m;
            N = new Vec3[m.Triangles.Count];
            for (int i = 0; i < N.Length; i++) N[i] = m.Normal(i);
            Dictionary<long, int> at = new Dictionary<long, int>(LongKeys.Mixed);
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                for (int k = 0; k < 3; k++)
                {
                    int a = t[k], b = t[(k + 1) % 3];
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int e;
                    if (at.TryGetValue(key, out e))
                    {
                        int[] ed = Edges[e];
                        if (ed[3] < 0) ed[3] = i; else ed[4] = 1;
                    }
                    else
                    {
                        at[key] = Edges.Count;
                        Edges.Add(new[] { Math.Min(a, b), Math.Max(a, b), i, -1, 0 });
                    }
                }
            }
            Straighten();
            Feature = new bool[Edges.Count];
            double cos = Math.Cos(28 * Math.PI / 180);
            for (int i = 0; i < Edges.Count; i++)
            {
                int[] e = Edges[i];
                Feature[i] = e[3] < 0 || e[4] != 0 || N[e[2]].Dot(N[e[3]]) < cos;
            }
            HideTinySteps(at, cos);
        }

        void HideTinySteps(Dictionary<long, int> at, double cos)
        {
            Box3 box = M.Bounds;
            double most = Math.Max(0.03, 0.0003 * (box.Max - box.Min).Length);
            List<int> hide = new List<int>();
            for (int i = 0; i < Edges.Count; i++)
            {
                int[] e = Edges[i];
                if (!Feature[i] || e[3] < 0 || e[4] != 0) continue;
                if (Tiny(e[2], most) && Continues(e[3], e[2], i, at, most, cos) || Tiny(e[3], most) && Continues(e[2], e[3], i, at, most, cos)) hide.Add(i);
            }
            Step = new bool[Edges.Count];
            foreach (int i in hide) { Feature[i] = false; Step[i] = true; }
        }

        bool Tiny(int tri, double most)
        {
            int[] t = M.Triangles[tri];
            Vec3 a = M.Vertices[t[0]], b = M.Vertices[t[1]], c = M.Vertices[t[2]];
            double longest = Math.Max((b - a).Length, Math.Max((c - b).Length, (a - c).Length));
            return longest < 1e-12 || (b - a).Cross(c - a).Length / longest < most;
        }

        bool Continues(int from, int through, int edge, Dictionary<long, int> at, double most, double cos)
        {
            Vec3 mid = (M.Vertices[Edges[edge][0]] + M.Vertices[Edges[edge][1]]) * 0.5;
            List<int> seen = new List<int> { from, through };
            for (int k = 1; k < seen.Count && seen.Count < 24; k++)
            {
                int[] t = M.Triangles[seen[k]];
                for (int j = 0; j < 3; j++)
                {
                    int a = t[j], b = t[(j + 1) % 3], e;
                    if (!at.TryGetValue(a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a, out e)) continue;
                    int[] ed = Edges[e];
                    int next = ed[2] == seen[k] ? ed[3] : ed[2];
                    if (next < 0 || ed[4] != 0 || seen.Contains(next)) continue;
                    if (Apart(mid, M.Vertices[a], M.Vertices[b]) > 2 * most) continue;
                    if (N[next].Dot(N[from]) >= cos) return true;
                    if (Tiny(next, most)) seen.Add(next);
                }
            }
            return false;
        }

        static double Apart(Vec3 p, Vec3 a, Vec3 b)
        {
            Vec3 d = b - a;
            double l = d.Dot(d), t = l < 1e-18 ? 0 : Math.Max(0, Math.Min(1, (p - a).Dot(d) / l));
            return (p - (a + d * t)).Length;
        }

        void Straighten()
        {
            int n = M.Triangles.Count;
            double[] reach = new double[n];
            int[] across = new int[n];
            bool[] thin = new bool[n];
            bool any = false;
            for (int i = 0; i < n; i++) across[i] = -1;
            foreach (int[] e in Edges)
            {
                if (e[3] < 0 || e[4] != 0) continue;
                double l = (M.Vertices[e[0]] - M.Vertices[e[1]]).Length;
                if (l > reach[e[2]]) { reach[e[2]] = l; across[e[2]] = e[3]; }
                if (l > reach[e[3]]) { reach[e[3]] = l; across[e[3]] = e[2]; }
            }
            for (int i = 0; i < n; i++)
            {
                int[] t = M.Triangles[i];
                double twice = (M.Vertices[t[1]] - M.Vertices[t[0]]).Cross(M.Vertices[t[2]] - M.Vertices[t[0]]).Length;
                if (reach[i] > 0 && twice / reach[i] < Math.Max(0.004, 0.0002 * reach[i])) thin[i] = any = true;
            }
            for (int pass = 0; pass < 4 && any; pass++)
            {
                any = false;
                for (int i = 0; i < n; i++)
                    if (thin[i] && across[i] >= 0)
                    {
                        if (thin[across[i]]) { any = true; continue; }
                        N[i] = N[across[i]];
                        thin[i] = false;
                    }
            }
        }
    }

    public static class Render3D
    {
        const int SS = 2;
        [ThreadStatic] static bool paper;
        static bool Dark { get { return !paper && Environment.GetEnvironmentVariable("MINGENT_DARK") == "1"; } }

        static T OnPaper<T>(Func<T> draw)
        {
            bool was = paper;
            paper = true;
            try { return draw(); }
            finally { paper = was; }
        }

        static int Bg { get { return Dark ? Argb(30, 30, 30) : Argb(255, 255, 255); } }
        static int GridC { get { return Dark ? Argb(46, 47, 50) : Argb(223, 228, 235); } }
        static int GridMajor { get { return Dark ? Argb(66, 68, 73) : Argb(196, 204, 215); } }
        static int RuleC { get { return Dark ? Argb(56, 57, 61) : Argb(214, 219, 226); } }
        static int ModelC { get { return ModelShot.Tone(ThemeAccent()).ToArgb(); } }
        static int EdgeC { get { return Mix(ModelC, Argb(12, 16, 20), 0.80); } }
        static int ThinC { get { return Dark ? Argb(232, 88, 74) : Argb(214, 72, 59); } }
        static int RefC { get { return Dark ? Argb(138, 146, 158) : Argb(150, 158, 170); } }
        static int RefEdgeC { get { return Dark ? Argb(188, 195, 206) : Argb(92, 100, 114); } }
        static int HiddenC { get { return Mix(ModelC, Dark ? Argb(200, 206, 214) : Argb(90, 98, 110), 0.35); } }

        static Color ThemeAccent()
        {
            try
            {
                string s = Environment.GetEnvironmentVariable(Dark ? "MINGENT_ACCENT_DARK" : "MINGENT_ACCENT");
                if (!string.IsNullOrEmpty(s)) return ColorTranslator.FromHtml(s);
            }
            catch (Exception) { }
            return Theme.Brand(Dark);
        }
        static Color Ink { get { return Dark ? Color.FromArgb(222, 225, 230) : Color.FromArgb(38, 46, 58); } }
        static Color Muted { get { return Dark ? Color.FromArgb(150, 155, 163) : Color.FromArgb(110, 118, 130); } }
        static Color SizeC { get { return Dark ? Color.FromArgb(246, 134, 104) : Color.FromArgb(200, 70, 40); } }

        static int Argb(int r, int g, int b) { return unchecked((int)0xff000000) | (r << 16) | (g << 8) | b; }

        static int Shade(int c, double k)
        {
            int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
            Func<int, int> f = delegate(int x) { return Math.Max(0, Math.Min(255, (int)Math.Round(x * k))); };
            return Argb(f(r), f(g), f(b));
        }

        static int Mix(int a, int b, double t)
        {
            int r = (int)Math.Round(((a >> 16) & 255) * (1 - t) + ((b >> 16) & 255) * t);
            int g = (int)Math.Round(((a >> 8) & 255) * (1 - t) + ((b >> 8) & 255) * t);
            int bl = (int)Math.Round((a & 255) * (1 - t) + (b & 255) * t);
            return Argb(r, g, bl);
        }

        static readonly string[] ViewNames = { "3d", "front", "back", "left", "right", "top", "bottom" };
        static readonly Vec3[] ViewFrom = { new Vec3(1, -1.25, 0.95), new Vec3(0, -1, 0), new Vec3(0, 1, 0), new Vec3(-1, 0, 0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), new Vec3(0, 0, -1) };
        static readonly string[] ViewTitles = { "3D view", "Front (from -Y)", "Back (from +Y)", "Left (from -X)", "Right (from +X)", "Top (from +Z)", "Bottom (from -Z)" };

        public static string[] Names { get { return (string[])ViewNames.Clone(); } }

        static int ViewIndex(string name)
        {
            string n = (name ?? "3d").Trim().ToLowerInvariant();
            if (n == "iso" || n == "3d view" || n == "perspective") n = "3d";
            int i = Array.IndexOf(ViewNames, n);
            if (i < 0) throw new ArgumentException("unknown view " + name + "; use " + string.Join(", ", ViewNames));
            return i;
        }

        static Box3 Frame(Mesh model, Mesh reference)
        {
            Box3 b = model.Bounds;
            if (reference == null || reference.Triangles.Count == 0) return b;
            Box3 r = reference.Bounds;
            Vec3 s = b.Size;
            double grow = Math.Max(s.X, Math.Max(s.Y, s.Z)) * 0.3 + 5;
            Vec3 lo = Vec3.Max(r.Min, b.Min - new Vec3(grow, grow, grow)), hi = Vec3.Min(r.Max, b.Max + new Vec3(grow, grow, grow));
            if (lo.X > hi.X || lo.Y > hi.Y || lo.Z > hi.Z) return b;
            return new Box3(Vec3.Min(lo, b.Min), Vec3.Max(hi, b.Max));
        }

        static double GridStep(double L)
        {
            if (L / 10 >= 2 && L / 10 <= 40) return 10;
            double[] c = { 0.1, 0.2, 0.5, 1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000 };
            foreach (double s in c) if (L / s <= 25) return s;
            return 10000;
        }

        public static Bitmap Views(Mesh model, Mesh reference = null, bool[] highlight = null, int width = 1600, int height = 1200, bool xray = false)
        {
            Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            bmp.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(bmp)) g.Clear(Color.FromArgb(Bg));
            SceneMesh sm = new SceneMesh(model), sr = reference != null && reference.Triangles.Count > 0 ? new SceneMesh(reference) : null;
            Box3 frame = Frame(model, reference);
            int pw = width / 2, ph = height / 2;
            int[] order = { 0, 1, 4, 5 };
            double shared = double.MaxValue;
            for (int k = 1; k < 4; k++)
            {
                Cam c = Cam.Looking(ViewFrom[order[k]]);
                double wr, hu;
                c.Extent(frame, out wr, out hu);
                shared = Math.Min(shared, Math.Min((pw - 64 - 22 - 90.0) / Math.Max(wr, 1e-6), (ph - 40 - 44 - 70.0) / Math.Max(hu, 1e-6)));
            }
            Bitmap[] sides = Beside(4, delegate(int k) { return k == 0 ? Panel(pw, ph, Std(0, xray), sm, null, highlight, model.Bounds, 0) : Panel(pw, ph, Std(order[k], xray), sm, sr, highlight, frame, shared); });
            using (Graphics g = Graphics.FromImage(bmp))
            {
                for (int k = 0; k < 4; k++) using (Bitmap panel = sides[k]) g.DrawImageUnscaled(panel, (k % 2) * pw, (k / 2) * ph);
                using (Pen p = new Pen(Color.FromArgb(RuleC), 1))
                {
                    g.DrawLine(p, pw, 0, pw, height);
                    g.DrawLine(p, 0, ph, width, ph);
                }
            }
            return bmp;
        }

        public static Bitmap View(Mesh model, string view, Mesh reference = null, bool[] highlight = null, int width = 1200, int height = 900, bool xray = false)
        {
            int v = ViewIndex(view);
            SceneMesh sm = new SceneMesh(model), sr = reference != null && reference.Triangles.Count > 0 ? new SceneMesh(reference) : null;
            return Panel(width, height, Std(v, xray), sm, sr, highlight, Frame(model, reference), 0);
        }

        public static Bitmap Plate(Mesh parts)
        {
            LookAt look = Std(0, false);
            look.Title = "The parts as they print";
            return Panel(1200, 900, look, new SceneMesh(parts), null, null, Frame(parts, null), 0);
        }

        public static Bitmap Look(Mesh model, Vec3 from, Vec3? at, double size, bool xray, Mesh reference = null, bool[] highlight = null, int width = 1200, int height = 900)
        {
            if (at.HasValue)
            {
                double h = Math.Max(size, 0.5) * 0.75;
                Box3 keep = new Box3(at.Value - new Vec3(h, h, h), at.Value + new Vec3(h, h, h));
                model = Cutaway(model, keep, ref highlight, true);
                bool[] none = null;
                if (reference != null) reference = Cutaway(reference, keep, ref none, false);
            }
            SceneMesh sm = new SceneMesh(model), sr = reference != null && reference.Triangles.Count > 0 ? new SceneMesh(reference) : null;
            if (from.Length < 1e-9) from = ViewFrom[0];
            LookAt look = new LookAt { From = from, Iso = true, XRay = xray, Title = "View from " + Dir(from) };
            Box3 frame = Frame(model, reference);
            if (at.HasValue)
            {
                Vec3 c = at.Value;
                double h = Math.Max(size, 0.5) / 2;
                frame = new Box3(c - new Vec3(h, h, h), c + new Vec3(h, h, h));
                look.Focus = true;
                look.Title = "Close-up at " + ModelCheck.Mm(c.X) + ", " + ModelCheck.Mm(c.Y) + ", " + ModelCheck.Mm(c.Z) + " from " + Dir(from);
                look.Note = ModelCheck.Mm(2 * h) + " mm across, cut faces yellow";
            }
            if (xray) look.Title += ", see-through";
            return Panel(width, height, look, sm, sr, highlight, frame, 0);
        }

        static Vec3 Facing(MeshIndex ix, Vec3 at, double off)
        {
            Vec3 best = ViewFrom[0];
            double most = double.MinValue;
            for (int i = 0; i < 16; i++)
            {
                int turn = i % 8;
                double a = -0.896 + turn * Math.PI / 4;
                Vec3 d = new Vec3(Math.Cos(a) * 1.6, Math.Sin(a) * 1.6, i < 8 ? 0.95 : -0.75), n = d.Normalized, q;
                int tri;
                double facing = ix.Nearest(at, 4 * off, out q, out tri) ? ix.N[tri].Dot(n) : 0, t;
                double score = (i < 8 ? 0.6 : 0) - 0.05 * Math.Min(turn, 8 - turn) + Math.Min(0.5, facing);
                int hit;
                if (ix.Ray(at + n * off, n, 1e9, -1, out t, out hit)) score -= 2;
                if (score > most) { most = score; best = d; }
            }
            return best;
        }

        static Bitmap[] Beside(int count, Func<int, Bitmap> draw)
        {
            Bitmap[] got = new Bitmap[count];
            bool sheet = paper;
            System.Threading.Tasks.Parallel.For(0, count, delegate(int i)
            {
                bool was = paper;
                paper = sheet;
                try { got[i] = draw(i); }
                finally { paper = was; }
            });
            return got;
        }

        public static Bitmap Tiled(int count, Func<int, Bitmap> draw)
        {
            if (count == 1) return draw(0);
            Bitmap[] each = Beside(count, draw);
            const int w = 1000, h = 750;
            int across = 2, rows = (count + 1) / 2;
            Bitmap all = new Bitmap(w * across, h * rows, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(all))
            {
                g.Clear(Color.FromArgb(Bg));
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                for (int i = 0; i < count; i++) using (Bitmap b = each[i]) g.DrawImage(b, new Rectangle(i % across * w, i / across * h, w, h));
                using (Pen p = new Pen(Color.FromArgb(RuleC), 1)) { g.DrawLine(p, w, 0, w, all.Height); for (int y = 1; y < rows; y++) g.DrawLine(p, 0, y * h, all.Width, y * h); }
            }
            return all;
        }

        public static Bitmap Strength(Strength s, int width = 1200, int height = 900)
        {
            Mesh m = s.Shown;
            Vec3 from = Facing(new MeshIndex(m), s.SafetyShown, 0.004 * m.Bounds.Size.Length + 0.05);
            LookAt look = new LookAt { From = from, Iso = true, Title = "Stress in " + s.Material.Name + ", view from " + Dir(from), Note = s.Magnified <= 1 ? "bends " + ModelCheck.Mm(s.Bend) + " mm, drawn as it is" : "bends " + ModelCheck.Mm(s.Bend) + " mm, drawn " + ModelCheck.Mm(s.Magnified) + " times as large" };
            look.Extra = delegate(Graphics g, Func<Vec3, PointF> at)
            {
                using (Font f = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel))
                using (Font bold = new Font("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush ink = new SolidBrush(Ink))
                using (SolidBrush muted = new SolidBrush(Muted))
                {
                    int x = width - 150, y = 52, h = 200;
                    for (int i = 0; i < h; i++) using (Pen p = new Pen(Color.FromArgb(MinGent.Workspace.Strength.Tone(1 - i / (double)(h - 1))))) g.DrawLine(p, x, y + i, x + 18, y + i);
                    g.DrawString(ModelCheck.Mm(s.Stress) + " MPa", bold, ink, x + 26, y - 8);
                    g.DrawString(ModelCheck.Mm(s.Stress / 2), f, muted, x + 26, y + h / 2 - 9);
                    g.DrawString("0", f, muted, x + 26, y + h - 11);
                    g.DrawString("breaks at about " + ModelCheck.Mm(s.Material.Holds) + (s.Material.Printed ? "\nalong the layers,\n" + ModelCheck.Mm(s.Material.Across) + " between them" : ""), f, muted, x - 6, y + h + 12);
                    foreach (Vec3 p in s.Pins) Tag(g, at(p), "held", f, Muted);
                    foreach (Vec3 p in s.Leans) Tag(g, at(p), "leans", f, Muted);
                    double far = 0.16 * m.Bounds.Size.Length;
                    foreach (KeyValuePair<Vec3, Vec3> a in s.Arrows)
                    {
                        PointF tip = at(a.Key), tail = at(a.Key - a.Value * far);
                        using (Pen p = new Pen(Ink, 4)) { p.CustomEndCap = new AdjustableArrowCap(4, 5); g.DrawLine(p, tail, tip); }
                    }
                    PointF w = at(s.SafetyShown);
                    using (Pen p = new Pen(Color.FromArgb(Bg), 5)) g.DrawEllipse(p, w.X - 11, w.Y - 11, 22, 22);
                    using (Pen p = new Pen(Ink, 2.4f)) g.DrawEllipse(p, w.X - 11, w.Y - 11, 22, 22);
                    Tag(g, new PointF(w.X, w.Y - 24), "weakest spot", bold, Ink);
                }
            };
            return Panel(width, height, look, new SceneMesh(m), null, null, Frame(m, null), 0);
        }

        const int MovesC = unchecked((int)0xffe0a24a), MovesToo = unchecked((int)0xff5b8def);

        public static Bitmap Moves(MoveCheck c, Vec3? from, int width = 1600, int height = 1200)
        {
            List<double> stages = c.Stages();
            Vec3 lo = new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), hi = new Vec3(-double.MaxValue, -double.MaxValue, -double.MaxValue);
            List<Mesh> scenes = new List<Mesh>();
            foreach (double t in stages)
            {
                Mesh m = new Mesh();
                m.Vertices.AddRange(c.Still.Vertices);
                m.Triangles.AddRange(c.Still.Triangles);
                m.Colors.AddRange(c.Still.Colors);
                foreach (KeyValuePair<Mesh, MoveAsk> part in c.Moving)
                {
                    Mat4 at = part.Value.At(t);
                    int first = m.Vertices.Count, tint = part.Value == c.Ask ? MovesC : MovesToo;
                    foreach (Vec3 v in part.Key.Vertices) m.Vertices.Add(at.Apply(v));
                    foreach (int[] x in part.Key.Triangles) { m.Triangles.Add(new[] { x[0] + first, x[1] + first, x[2] + first }); m.Colors.Add(tint); }
                }
                Box3 b = m.Bounds;
                lo = Vec3.Min(lo, b.Min); hi = Vec3.Max(hi, b.Max);
                scenes.Add(m);
            }
            bool one = scenes.Count == 1;
            int pw = one ? width : width / 2, ph = one ? height : height / 2;
            Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            bmp.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(Bg));
                Bitmap[] panels = Beside(scenes.Count, delegate(int k)
                {
                    bool hit = !c.Free && Math.Abs(stages[k] - c.HitAt) < 1e-9, over = !c.Free && stages[k] > c.HitAt + 1e-9;
                    LookAt look = new LookAt { From = from ?? ViewFrom[0], Iso = true, Title = (stages[k] <= 0 ? "Start" : c.Ask.Stage(stages[k])) + (!c.Starts ? ": overlaps " + c.Hits : hit ? ": hits " + c.Hits : over ? ": inside " + c.Hits : ""), Note = string.Join(" and ", c.Ask.Parts.ToArray()) + " in orange" + (c.Ask.With.Count == 0 ? "" : ", what moves with it in blue") };
                    if (hit)
                        look.Extra = delegate(Graphics gg, Func<Vec3, PointF> at)
                        {
                            PointF w = at(c.HitPoint);
                            using (Pen p = new Pen(Color.FromArgb(Bg), 6)) gg.DrawEllipse(p, w.X - 14, w.Y - 14, 28, 28);
                            using (Pen p = new Pen(SizeC, 3)) gg.DrawEllipse(p, w.X - 14, w.Y - 14, 28, 28);
                        };
                    return Panel(pw, ph, look, new SceneMesh(scenes[k]), null, null, new Box3(lo, hi), 0);
                });
                for (int k = 0; k < panels.Length; k++) using (Bitmap panel = panels[k]) g.DrawImageUnscaled(panel, k % 2 * pw, k / 2 * ph);
                if (!one) using (Pen p = new Pen(Color.FromArgb(RuleC), 1)) { g.DrawLine(p, pw, 0, pw, height); g.DrawLine(p, 0, ph, width, ph); }
            }
            return bmp;
        }

        const int Pale = unchecked((int)0xffd3d8de);

        static void Put(Mesh all, Together.Piece p, Vec3 by, int tint)
        {
            int first = all.Vertices.Count;
            Mesh m = p.Dyed != null && tint != Pale ? p.Dyed : p.Mesh;
            foreach (Vec3 v in m.Vertices) all.Vertices.Add(v + by);
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                all.Triangles.Add(new[] { t[0] + first, t[1] + first, t[2] + first });
                all.Colors.Add(m == p.Dyed && i < m.Colors.Count && m.Colors[i] != 0 ? m.Colors[i] : tint);
            }
        }

        static int Paint(Together.Piece p, Together.Piece first) { return Paint(p.Own ? p : first); }

        static int Paint(Together.Piece p) { return (p.Tint == 0 ? PartBody.Tints[0] : p.Tint) | unchecked((int)0xff000000); }

        public static Bitmap Apart(Together t) { return OnPaper(delegate() { return Apart(t, 1400, 1050); }); }

        public static List<Bitmap> Steps(Together t, int count, Vec3? from = null) { return OnPaper(delegate() { return Steps(t, 1200, 900, false, count, from); }); }

        public static Bitmap Finished(Together t)
        {
            return OnPaper(delegate()
            {
                Mesh all = new Mesh();
                foreach (Together.Stage s in t.Stages) foreach (Together.Piece p in s.Pieces) Put(all, p, new Vec3(0, 0, 0), Paint(p, s.Pieces[0]));
                return Panel(1400, 1050, new LookAt { From = ViewFrom[0], Iso = true, Plain = true, Title = "" }, new SceneMesh(all), null, null, all.Bounds, 0);
            });
        }

        static Bitmap Apart(Together t, int width, int height)
        {
            const float letters = 25, gap = 24;
            Mesh all = new Mesh();
            List<int> owner = new List<int>();
            List<Together.Piece> pieces = new List<Together.Piece>();
            double[] reach = { double.MaxValue, -double.MaxValue, double.MaxValue, -double.MaxValue };
            Cam cam = Cam.Looking(ViewFrom[0]);
            foreach (Together.Stage s in t.Stages)
                foreach (Together.Piece p in s.Pieces)
                {
                    Put(all, p, p.Out, Paint(p, s.Pieces[0]));
                    Spanned(cam, p, p.Out, reach);
                    while (owner.Count < all.Triangles.Count) owner.Add(pieces.Count);
                    pieces.Add(p);
                }
            List<NameTags.Call> calls = new List<NameTags.Call>();
            float wide = 0;
            using (Bitmap one = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(one))
            using (Font f = new Font("Segoe UI Semibold", letters, FontStyle.Regular, GraphicsUnit.Pixel))
                foreach (Together.Stage s in t.Stages)
                    foreach (List<Together.Piece> set in Together.Sets(s.Pieces))
                    {
                        string text = Together.Named(set).Replace('_', ' ');
                        SizeF z = g.MeasureString(text, f, PointF.Empty, StringFormat.GenericTypographic);
                        calls.Add(new NameTags.Call { Text = text, Size = new SizeF(z.Width + 2, letters * 1.25f), Pieces = set.ConvertAll(delegate(Together.Piece p) { return pieces.IndexOf(p); }) });
                        wide = Math.Max(wide, z.Width);
                    }
            double dx = Math.Max(reach[1] - reach[0], 1e-6), dy = Math.Max(reach[3] - reach[2], 1e-6), sideX = Math.Min(width * 0.2, wide + 3 * gap), sideY = letters * 1.25 + 2 * gap;
            double scale = Math.Min((width - 48 - 2 * sideX) / dx, (height - 76 - 2 * sideY) / dy);
            int w = (int)Math.Min(width, dx * scale + 2 * (wide + 3 * gap) + 48), h = (int)Math.Min(height, dy * scale + 2 * sideY + 76);
            RectangleF drawn = RectangleF.Empty;
            double mx = (reach[0] + reach[1]) / 2, my = (reach[2] + reach[3]) / 2, hx = (w - 48) / scale / 2, hy = (h - 76) / scale / 2;
            LookAt look = new LookAt { From = ViewFrom[0], Iso = true, Plain = true, Title = "", Reach = new[] { mx - hx, mx + hx, my - hy, my + hy } };
            look.Extra = delegate(Graphics g, Func<Vec3, PointF> at)
            {
                Vec3 back = ViewFrom[0].Normalized;
                PointF[] on = all.Vertices.ConvertAll(delegate(Vec3 v) { return at(v); }).ToArray();
                NameTags.Ground ground = new NameTags.Ground(w, h, 4);
                for (int i = 0; i < all.Triangles.Count; i++)
                {
                    int[] q = all.Triangles[i];
                    ground.Fill(on[q[0]], on[q[1]], on[q[2]], all.Vertices[q[0]].Dot(back), all.Vertices[q[1]].Dot(back), all.Vertices[q[2]].Dot(back), owner[i]);
                }
                double slack = all.Bounds.Size.Length * 0.002;
                using (Pen dash = new Pen(Muted, 1.8f) { DashPattern = new[] { 5f, 4f } })
                    foreach (Together.Piece p in t.Pieces)
                    {
                        if (p.Out.Length <= 1e-6) continue;
                        Vec3 a = p.Box.Center + p.Out, b = p.Box.Center;
                        PointF pa = at(a), pb = at(b);
                        int n = Math.Max(2, (int)(Math.Sqrt((pa.X - pb.X) * (pa.X - pb.X) + (pa.Y - pb.Y) * (pa.Y - pb.Y)) / 3));
                        PointF start = pa, last = pa;
                        bool open = false;
                        for (int i = 0; i <= n; i++)
                        {
                            Vec3 v = a + (b - a) * ((double)i / n);
                            PointF s = at(v);
                            bool free = ground.Free(s.X, s.Y, v.Dot(back), slack);
                            if (free && !open) { start = s; open = true; }
                            if (open && (!free || i == n)) { if (Math.Abs(last.X - start.X) + Math.Abs(last.Y - start.Y) > 8) { g.DrawLine(dash, start, last); ground.Dash(start, last); } open = false; }
                            last = s;
                        }
                    }
                NameTags.Beside(calls, ground, new RectangleF(10, 10, w - 20, h - 20), gap, null);
                drawn = ground.Drawn();
                foreach (NameTags.Call c in calls) if (c.Shown) drawn = RectangleF.Union(drawn, c.Box);
                using (Font f = new Font("Segoe UI Semibold", letters, FontStyle.Regular, GraphicsUnit.Pixel)) NameTags.Put(g, calls, ground, f, Ink, Color.FromArgb(Bg), 255, 1);
            };
            Bitmap whole = Panel(w, h, look, new SceneMesh(all), null, null, all.Bounds, 0);
            Rectangle tight = Rectangle.Intersect(new Rectangle(0, 0, w, h), Rectangle.Round(RectangleF.Inflate(drawn, 1.7f * gap, 1.7f * gap)));
            if (drawn.IsEmpty || tight.Width >= w - 8 && tight.Height >= h - 8) return whole;
            using (whole) { Bitmap cut = whole.Clone(tight, whole.PixelFormat); cut.SetResolution(96, 96); return cut; }
        }

        static Vec3 Lifted(Together t, int k, Together.Piece p)
        {
            int way = t.Stages[k].WayOf(p);
            if (way < 0) return new Vec3(0, 0, 0);
            List<Together.Piece> there = t.There(k), unit = t.Stages[k].Units.Find(delegate(List<Together.Piece> u) { return u.Contains(p); }) ?? new List<Together.Piece> { p };
            Box3 whole = t.Joins ? Around(there, unit) : t.Whole;
            int axis = way / 2, ua = (axis + 1) % 3, va = (axis + 2) % 3;
            double L = Math.Max(whole.Size.X, Math.Max(whole.Size.Y, whole.Size.Z)), go = 0;
            foreach (Together.Piece q in unit)
                foreach (Together.Piece o in there)
                {
                    if (Math.Min(q.Box.Max[ua], o.Box.Max[ua]) - Math.Max(q.Box.Min[ua], o.Box.Min[ua]) < 0.02 * q.Box.Size[ua] || Math.Min(q.Box.Max[va], o.Box.Max[va]) - Math.Max(q.Box.Min[va], o.Box.Min[va]) < 0.02 * q.Box.Size[va]) continue;
                    go = Math.Max(go, way % 2 == 0 ? o.Box.Max[axis] - q.Box.Min[axis] : q.Box.Max[axis] - o.Box.Min[axis]);
                }
            return Together.Dir(way) * Math.Min(0.75 * L, go + 0.1 * L);
        }

        static Box3 Around(List<Together.Piece> a, List<Together.Piece> b)
        {
            Box3 r = (a.Count > 0 ? a[0] : b[0]).Box;
            foreach (List<Together.Piece> l in new[] { a, b }) foreach (Together.Piece p in l) r = new Box3(Vec3.Min(r.Min, p.Box.Min), Vec3.Max(r.Max, p.Box.Max));
            return r;
        }

        static Box3 Frame(Together t, int k)
        {
            Box3 r = Around(t.There(k), t.Stages[k].Pieces);
            foreach (Together.Piece p in t.Stages[k].Pieces) { Vec3 by = Lifted(t, k, p); r = new Box3(Vec3.Min(r.Min, p.Box.Min + by), Vec3.Max(r.Max, p.Box.Max + by)); }
            return r;
        }

        static void Spanned(Cam c, Together.Piece p, Vec3 by, double[] reach)
        {
            foreach (Vec3 v in p.Mesh.Vertices)
            {
                Vec3 q = v + by;
                double x = q.Dot(c.R), y = q.Dot(c.U);
                reach[0] = Math.Min(reach[0], x); reach[1] = Math.Max(reach[1], x);
                reach[2] = Math.Min(reach[2], y); reach[3] = Math.Max(reach[3], y);
            }
        }

        static double[] Reached(Together t, int k, Vec3 from, double[] with)
        {
            double[] reach = with ?? new[] { double.MaxValue, -double.MaxValue, double.MaxValue, -double.MaxValue };
            Cam c = Cam.Looking(from);
            foreach (Together.Piece p in t.There(k)) if (!t.Stages[k].Pieces.Contains(p)) Spanned(c, p, new Vec3(0, 0, 0), reach);
            foreach (Together.Piece p in t.Stages[k].Pieces) Spanned(c, p, Lifted(t, k, p), reach);
            return reach;
        }

        static List<Bitmap> Steps(Together t, int width, int height, bool words, int most, Vec3? from)
        {
            Box3 frame = t.Whole;
            double[] common = null;
            for (int k = 0; k < t.Stages.Count && !t.Joins; k++) common = Reached(t, k, from ?? ViewFrom[0], common);
            for (int k = 1; k < t.Stages.Count && !t.Joins; k++) { Box3 f = Frame(t, k); frame = new Box3(Vec3.Min(frame.Min, f.Min), Vec3.Max(frame.Max, f.Max)); }
            List<Bitmap> l = new List<Bitmap>();
            for (int k = 0; k < t.Stages.Count && k < most; k++)
            {
                Mesh m = new Mesh();
                foreach (Together.Piece p in t.There(k)) if (!t.Stages[k].Pieces.Contains(p)) Put(m, p, new Vec3(0, 0, 0), Pale);
                foreach (Together.Piece p in t.Stages[k].Pieces) Put(m, p, Lifted(t, k, p), Paint(p, t.Told ? p : t.Stages[k].Pieces[0]));
                string coming = Together.Coming(t.Stages[k]);
                int now = k;
                LookAt look = new LookAt { From = from ?? ViewFrom[0], Iso = true, Plain = true, Reach = common ?? Reached(t, k, from ?? ViewFrom[0], null), Title = words ? (k + 1) + "   " + (t.Stages[k].Pieces.Count == 0 ? "" : Together.Named(t.Stages[k].Pieces).Replace('_', ' ')) + (coming.Length > 0 ? ", " + coming : "") : "" };
                look.Extra = delegate(Graphics g, Func<Vec3, PointF> at)
                {
                    List<List<Together.Piece>> units = t.Stages[now].Units.Count > 0 ? t.Stages[now].Units : t.Stages[now].Pieces.ConvertAll(delegate(Together.Piece p) { return new List<Together.Piece> { p }; });
                    foreach (List<Together.Piece> u in units)
                    {
                        Vec3 by = Lifted(t, now, u[0]), mid = Around(u, u).Center;
                        if (by.Length < 1e-6) continue;
                        PointF a = at(mid + by), b = at(mid);
                        float dx = b.X - a.X, dy = b.Y - a.Y, long0 = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (long0 < 12) continue;
                        float bold = Math.Max(1, width / 640f);
                        using (Pen halo = new Pen(Color.FromArgb(220, Color.FromArgb(Bg)), 7 * bold) { EndCap = LineCap.Round, StartCap = LineCap.Round }) g.DrawLine(halo, a, b);
                        using (AdjustableArrowCap cap = new AdjustableArrowCap(4.2f, 4.2f, true))
                        using (Pen line = new Pen(SizeC, 2.6f * bold) { CustomEndCap = cap }) g.DrawLine(line, a, b);
                    }
                };
                l.Add(Panel(width, height, look, new SceneMesh(m), null, null, t.Joins ? Frame(t, k) : frame, 0));
            }
            return l;
        }

        public static Bitmap Sheet(Together t, Vec3? from = null) { return OnPaper(delegate() { return Laid(t, from); }); }

        static Bitmap Laid(Together t, Vec3? from)
        {
            int n = Math.Min(12, t.Stages.Count), cols = n <= 1 ? 1 : n <= 4 ? 2 : n <= 9 ? 3 : 4, rows = (n + cols - 1) / cols, w = n <= 4 ? 760 : n <= 9 ? 540 : 440, h = w * 3 / 4;
            List<Bitmap> l = Steps(t, w, h, true, n, from);
            Bitmap b = new Bitmap(cols * w, rows * h, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.FromArgb(Bg));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                for (int i = 0; i < n; i++) using (l[i]) g.DrawImageUnscaled(l[i], i % cols * w, i / cols * h);
                using (Pen p = new Pen(Color.FromArgb(RuleC), 1))
                {
                    for (int i = 1; i < cols; i++) g.DrawLine(p, i * w, 0, i * w, rows * h);
                    for (int i = 1; i < rows; i++) g.DrawLine(p, 0, i * h, cols * w, i * h);
                }
            }
            return b;
        }

        static void Tag(Graphics g, PointF at, string text, Font f, Color c)
        {
            SizeF s = g.MeasureString(text, f);
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(215, Color.FromArgb(Bg)))) g.FillRectangle(halo, at.X - s.Width / 2 - 3, at.Y - s.Height / 2, s.Width + 6, s.Height);
            using (SolidBrush b = new SolidBrush(c)) g.DrawString(text, f, b, at.X - s.Width / 2, at.Y - s.Height / 2);
        }

        public static Bitmap SideBySide(string photoPath, Bitmap render)
        {
            using (Image photo = Image.FromFile(photoPath))
            {
                int h = render.Height;
                int w = Math.Max(1, (int)Math.Round((double)photo.Width * (h - 40) / Math.Max(1, photo.Height)));
                w = Math.Min(w, render.Width * 2);
                Bitmap bmp = new Bitmap(w + 24 + render.Width, h, PixelFormat.Format32bppArgb);
                bmp.SetResolution(96, 96);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.FromArgb(Bg));
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    double k = Math.Min((double)w / photo.Width, (double)(h - 40) / photo.Height);
                    int pw = (int)(photo.Width * k), ph = (int)(photo.Height * k);
                    g.DrawImage(photo, (w - pw) / 2, 40 + (h - 40 - ph) / 2, pw, ph);
                    g.DrawImageUnscaled(render, w + 24, 0);
                    using (Pen p = new Pen(Color.FromArgb(RuleC), 1)) g.DrawLine(p, w + 12, 0, w + 12, h);
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (Font title = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (SolidBrush ink = new SolidBrush(Ink))
                        g.DrawString("Picture: " + System.IO.Path.GetFileName(photoPath), title, ink, 14, 11);
                }
                return bmp;
            }
        }

        public const int CutColor = 0xE3B04B;

        static List<Vec3> ClipPoly(List<Vec3> poly, int ax, double at, bool keepBelow)
        {
            List<Vec3> o = new List<Vec3>(poly.Count + 2);
            for (int i = 0; i < poly.Count; i++)
            {
                Vec3 a = poly[i], b = poly[(i + 1) % poly.Count];
                double da = keepBelow ? at - a[ax] : a[ax] - at, db = keepBelow ? at - b[ax] : b[ax] - at;
                if (da >= 0) o.Add(a);
                if ((da >= 0) != (db >= 0))
                {
                    double t = da / (da - db);
                    o.Add(a + (b - a) * t);
                }
            }
            return o;
        }

        internal static Mesh Cutaway(Mesh m, Box3 keep, ref bool[] highlight, bool caps)
        {
            List<Vec3[]> tris = new List<Vec3[]>();
            List<int> colors = new List<int>();
            List<bool> hl = new List<bool>();
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                Vec3 a = m.Vertices[t[0]], b = m.Vertices[t[1]], c = m.Vertices[t[2]];
                Vec3 lo = Vec3.Min(a, Vec3.Min(b, c)), hi = Vec3.Max(a, Vec3.Max(b, c));
                if (hi.X < keep.Min.X || lo.X > keep.Max.X || hi.Y < keep.Min.Y || lo.Y > keep.Max.Y || hi.Z < keep.Min.Z || lo.Z > keep.Max.Z) continue;
                List<Vec3> poly = new List<Vec3> { a, b, c };
                for (int ax = 0; ax < 3 && poly.Count >= 3; ax++)
                {
                    if (lo[ax] < keep.Min[ax]) poly = ClipPoly(poly, ax, keep.Min[ax], false);
                    if (poly.Count >= 3 && hi[ax] > keep.Max[ax]) poly = ClipPoly(poly, ax, keep.Max[ax], true);
                }
                int col = i < m.Colors.Count ? m.Colors[i] : 0;
                bool h = highlight != null && i < highlight.Length && highlight[i];
                for (int k = 1; k + 1 < poly.Count; k++)
                {
                    tris.Add(new[] { poly[0], poly[k], poly[k + 1] });
                    colors.Add(col);
                    hl.Add(h);
                }
            }
            if (caps)
            {
                Box3 mb = m.Bounds;
                for (int ax = 0; ax < 3; ax++)
                {
                    int ha = ax == 0 ? 1 : 0, va = ax == 2 ? 1 : 2;
                    double sgnCcw = ax == 1 ? -1 : 1;
                    for (int side = 0; side < 2; side++)
                    {
                        double at = side == 0 ? keep.Min[ax] : keep.Max[ax];
                        if (at <= mb.Min[ax] + 1e-6 || at >= mb.Max[ax] - 1e-6) continue;
                        List<List<double[]>> loops = Slice(m, ax, at, ha, va);
                        if (loops.Count == 0) continue;
                        List<List<Vec2>> rings = new List<List<Vec2>>();
                        foreach (List<double[]> l in loops)
                        {
                            List<Vec2> r = new List<Vec2>(l.Count);
                            foreach (double[] p in l) r.Add(new Vec2(p[0], p[1]));
                            rings.Add(r);
                        }
                        Shape2D cut;
                        try
                        {
                            cut = Shape2D.FromRings(rings).Intersection(Shape2D.Polygon(new List<Vec2> { new Vec2(keep.Min[ha], keep.Min[va]), new Vec2(keep.Max[ha], keep.Min[va]), new Vec2(keep.Max[ha], keep.Max[va]), new Vec2(keep.Min[ha], keep.Max[va]) }));
                        }
                        catch (Exception) { continue; }
                        if (cut.IsEmpty) continue;
                        Mesh slab = cut.Slab(0, 1).ToMesh();
                        double want = side == 0 ? -1 : 1;
                        for (int i = 0; i < slab.Triangles.Count; i++)
                        {
                            if (slab.Normal(i).Z < 0.999) continue;
                            int[] t = slab.Triangles[i];
                            Vec3[] f = new Vec3[3];
                            for (int k = 0; k < 3; k++)
                            {
                                Vec3 q = slab.Vertices[t[k]];
                                double[] w = new double[3];
                                w[ax] = at; w[ha] = q.X; w[va] = q.Y;
                                f[k] = new Vec3(w[0], w[1], w[2]);
                            }
                            if (sgnCcw != want) { Vec3 x = f[1]; f[1] = f[2]; f[2] = x; }
                            tris.Add(f);
                            colors.Add(CutColor);
                            hl.Add(false);
                        }
                    }
                }
            }
            List<int> kept = new List<int>();
            Mesh res = Mesh.FromTriangles(tris, colors, kept);
            if (highlight != null)
            {
                bool[] h2 = new bool[kept.Count];
                for (int i = 0; i < kept.Count; i++) h2[i] = hl[kept[i]];
                highlight = h2;
            }
            return res;
        }

        static Mesh Near(Mesh m, Box3 keep, ref bool[] highlight)
        {
            Mesh r = new Mesh();
            r.Vertices = m.Vertices;
            List<bool> hl = highlight != null ? new List<bool>() : null;
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                Vec3 a = m.Vertices[t[0]], b = m.Vertices[t[1]], c = m.Vertices[t[2]];
                Vec3 lo = Vec3.Min(a, Vec3.Min(b, c)), hi = Vec3.Max(a, Vec3.Max(b, c));
                if (hi.X < keep.Min.X || lo.X > keep.Max.X || hi.Y < keep.Min.Y || lo.Y > keep.Max.Y || hi.Z < keep.Min.Z || lo.Z > keep.Max.Z) continue;
                r.Triangles.Add(t);
                if (i < m.Colors.Count) r.Colors.Add(m.Colors[i]);
                if (hl != null) hl.Add(i < highlight.Length && highlight[i]);
            }
            if (hl != null) highlight = hl.ToArray();
            return r;
        }

        static string Dir(Vec3 v)
        {
            Vec3 n = v.Normalized;
            return "[" + ModelCheck.Mm(Math.Round(n.X, 2)) + ", " + ModelCheck.Mm(Math.Round(n.Y, 2)) + ", " + ModelCheck.Mm(Math.Round(n.Z, 2)) + "]";
        }

        sealed class LookAt
        {
            public Vec3 From;
            public string Title, Note;
            public bool Iso, XRay, Focus, Plain;
            public double[] Reach;
            public int Axis = -1;
            public Action<Graphics, Func<Vec3, PointF>> Extra;
        }

        static LookAt Std(int view, bool xray)
        {
            return new LookAt { From = ViewFrom[view], Title = ViewTitles[view] + (xray ? ", see-through" : ""), Iso = view == 0, XRay = xray, Axis = view };
        }

        static Bitmap Panel(int pw, int ph, LookAt look, SceneMesh sm, SceneMesh sr, bool[] highlight, Box3 frame, double sharedScale)
        {
            bool iso = look.Iso;
            int W = pw * SS, H = ph * SS;
            Cam cam = Cam.Looking(look.From);
            const int mL = 64, mR = 22, mT = 40, mB = 44;
            Vec3 fs = frame.Size;
            double L = Math.Max(fs.X, Math.Max(fs.Y, fs.Z));
            double step = GridStep(L);
            Box3 gridBox = frame;
            if (iso)
            {
                double gx0 = Math.Floor((frame.Min.X - L * 0.08) / step) * step, gx1 = Math.Ceiling((frame.Max.X + L * 0.08) / step) * step;
                double gy0 = Math.Floor((frame.Min.Y - L * 0.08) / step) * step, gy1 = Math.Ceiling((frame.Max.Y + L * 0.08) / step) * step;
                gridBox = new Box3(new Vec3(gx0, gy0, frame.Min.Z), new Vec3(gx1, gy1, frame.Max.Z));
                cam.Fit(look.Focus || look.Plain ? frame : gridBox, (pw - 40.0) * SS, (ph - 96.0) * SS, W / 2.0, (mT + (ph - 96.0) / 2 + 4) * SS);
                if (look.Reach != null)
                {
                    cam.Cx = (look.Reach[0] + look.Reach[1]) / 2;
                    cam.Cy = (look.Reach[2] + look.Reach[3]) / 2;
                    cam.S = Math.Min((pw - 48.0) * SS / Math.Max(look.Reach[1] - look.Reach[0], 1e-6), (ph - 76.0) * SS / Math.Max(look.Reach[3] - look.Reach[2], 1e-6));
                    cam.Oy = (mT + (ph - 76.0) / 2 + 8) * SS;
                }
            }
            else
            {
                double wr, hu;
                cam.Extent(frame, out wr, out hu);
                double s = sharedScale > 0 ? sharedScale : Math.Min((pw - mL - mR - 90.0) / Math.Max(wr, 1e-6), (ph - mT - mB - 70.0) / Math.Max(hu, 1e-6));
                cam.Fit(frame, 1, 1, (mL + (pw - mL - mR) / 2.0) * SS, (mT + (ph - mT - mB) / 2.0) * SS);
                cam.S = s * SS;
            }
            Raster ra = new Raster(W, H, Bg);
            if (!iso) OrthoGrid(ra, cam, step, mL * SS, mT * SS, W - mR * SS, H - mB * SS);
            double depthRange = fs.Length + 1;
            double bias = 2.2 / cam.S + depthRange * 1e-4;
            DrawMesh(ra, cam, sm, highlight, ModelC);
            if (look.XRay)
            {
                int bg = Bg;
                for (int i = 0; i < ra.C.Length; i++) if (!float.IsPositiveInfinity(ra.Z[i])) ra.C[i] = Mix(ra.C[i], bg, 0.6);
                DrawHidden(ra, cam, sm, HiddenC, 1.1 * SS);
            }
            if (iso && !look.Focus && !look.Plain)
            {
                double z = frame.Min.Z;
                double lw = 1.5 * SS / 2;
                int lines = 0;
                for (double x = gridBox.Min.X; x <= gridBox.Max.X + 1e-9 && lines < 400; x += step, lines++)
                {
                    bool major = Math.Abs(Math.IEEERemainder(x, step * 5)) < 1e-6;
                    Seg(ra, cam, new Vec3(x, gridBox.Min.Y, z), new Vec3(x, gridBox.Max.Y, z), major ? GridMajor : GridC, lw * (major ? 1.4 : 1), bias, true);
                }
                lines = 0;
                for (double y = gridBox.Min.Y; y <= gridBox.Max.Y + 1e-9 && lines < 400; y += step, lines++)
                {
                    bool major = Math.Abs(Math.IEEERemainder(y, step * 5)) < 1e-6;
                    Seg(ra, cam, new Vec3(gridBox.Min.X, y, z), new Vec3(gridBox.Max.X, y, z), major ? GridMajor : GridC, lw * (major ? 1.4 : 1), bias, true);
                }
            }
            DrawEdges(ra, cam, sm, EdgeC, 1.25 * SS, bias);
            if (sr != null)
            {
                Raster rr = new Raster(W, H, 0);
                DrawMesh(rr, cam, sr, null, RefC);
                DrawEdges(rr, cam, sr, RefEdgeC, 1.0 * SS, bias);
                for (int i = 0; i < ra.C.Length; i++)
                    if (rr.Z[i] < ra.Z[i] - bias * 0.5 || (float.IsPositiveInfinity(ra.Z[i]) && rr.C[i] != 0))
                        ra.C[i] = Mix(ra.C[i], rr.C[i], float.IsPositiveInfinity(ra.Z[i]) ? 0.55 : 0.42);
            }
            Bitmap bmp = Downsample(ra, pw, ph);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (Font title = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font small = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (Font dim = new Font("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush ink = new SolidBrush(Ink))
                using (SolidBrush muted = new SolidBrush(Muted))
                {
                    string head = look.Title ?? "";
                    while (head.Length > 8 && g.MeasureString(head, title).Width > pw - 26) head = head.TrimEnd('\u2026').Substring(0, Math.Max(1, head.TrimEnd('\u2026').Length - 2)).TrimEnd(' ', ',') + "\u2026";
                    g.DrawString(head, title, ink, 14, 11);
                    Box3 mb = sm.M.Bounds;
                    Vec3 ms = mb.Size;
                    if (look.Plain) { }
                    else if (iso)
                    {
                        string sz = look.Note ?? ("Size " + ModelCheck.Mm(ms.X) + " x " + ModelCheck.Mm(ms.Y) + " x " + ModelCheck.Mm(ms.Z) + " mm   grid " + ModelCheck.Mm(step) + " mm");
                        SizeF tsz = g.MeasureString(sz, small);
                        g.DrawString(sz, small, muted, pw - tsz.Width - 14, ph - 26);
                        Triad(g, cam, 46, ph - 46, small);
                    }
                    else
                    {
                        AxisLabels(g, cam, look.Axis, step, mL, mT, pw - mR, ph - mB, small, muted);
                        Dimensions(g, cam, mb, dim, mL, mT, pw - mR, ph - mB);
                    }
                    if (look.Extra != null) look.Extra(g, delegate(Vec3 p) { return new PointF((float)(cam.X(p) / SS), (float)(cam.Y(p) / SS)); });
                }
            }
            return bmp;
        }

        static void Seg(Raster ra, Cam c, Vec3 a, Vec3 b, int color, double width, double bias, bool depth)
        {
            ra.Line(c.X(a), c.Y(a), c.D(a), c.X(b), c.Y(b), c.D(b), color, width, bias, depth);
        }

        static void OrthoGrid(Raster ra, Cam c, double step, int x0, int y0, int x1, int y1)
        {
            double r0 = c.Cx + (x0 - c.Ox) / c.S, r1 = c.Cx + (x1 - c.Ox) / c.S;
            double u1 = c.Cy + (c.Oy - y0) / c.S, u0 = c.Cy + (c.Oy - y1) / c.S;
            int lines = 0;
            for (double v = Math.Ceiling(r0 / step) * step; v <= r1 && lines < 600; v += step, lines++)
            {
                int x = (int)Math.Round(c.Ox + (v - c.Cx) * c.S);
                bool major = Math.Abs(Math.IEEERemainder(v, step * 5)) < 1e-6;
                ra.Line(x, y0, 0, x, y1, 0, major ? GridMajor : GridC, major ? 2.2 * SS / 2 : 1.5 * SS / 2, 0, false);
            }
            lines = 0;
            for (double v = Math.Ceiling(u0 / step) * step; v <= u1 && lines < 600; v += step, lines++)
            {
                int y = (int)Math.Round(c.Oy - (v - c.Cy) * c.S);
                bool major = Math.Abs(Math.IEEERemainder(v, step * 5)) < 1e-6;
                ra.Line(x0, y, 0, x1, y, 0, major ? GridMajor : GridC, major ? 2.2 * SS / 2 : 1.5 * SS / 2, 0, false);
            }
        }

        [ThreadStatic] static int clearOf, clearIs, clearAt;

        static int Clear(int col) { return Lit(col, Dark ? 0.5 : 0.3); }

        internal static int Lit(int col, double least)
        {
            col &= 0xffffff;
            if (col == clearOf && clearIs != 0 && clearAt == (int)(least * 1000)) return clearIs;
            int first = col;
            double r = Lin((col >> 16) & 255), g = Lin((col >> 8) & 255), b = Lin(col & 255);
            double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0), m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0), s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
            double light = 0.2104542553 * l + 0.793617785 * m - 0.0040720468 * s, up = Math.Max(light, least + 0.25 * light) - light;
            if (up > 0.004)
            {
                l += up; m += up; s += up;
                l = l * l * l; m = m * m * m; s = s * s * s;
                col = Gam(4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s) << 16 | Gam(-1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s) << 8 | Gam(-0.0041960863 * l - 0.7034186147 * m + 1.707614701 * s);
            }
            clearOf = first;
            clearAt = (int)(least * 1000);
            return clearIs = col;
        }

        static double Lin(int c) { double v = c / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }

        static int Gam(double v) { v = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055; return (int)Math.Max(0, Math.Min(255, Math.Round(v * 255))); }

        static void DrawMesh(Raster ra, Cam c, SceneMesh s, bool[] highlight, int baseColor)
        {
            Mesh m = s.M;
            int nv = m.Vertices.Count;
            double[] X = new double[nv], Y = new double[nv], D = new double[nv];
            for (int i = 0; i < nv; i++) { Vec3 p = m.Vertices[i]; X[i] = c.X(p); Y[i] = c.Y(p); D[i] = c.D(p); }
            Vec3 l1 = (-c.F * 0.7 + c.U * 0.6 - c.R * 0.5).Normalized, l2 = (-c.F * 0.5 + c.R * 0.7).Normalized;
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                Vec3 n = s.N[i];
                bool back = n.Dot(c.F) > 0;
                if (back) n = -n;
                double k = 0.55 + 0.45 * Math.Max(0, n.Dot(l1)) + 0.1 * Math.Max(0, n.Dot(l2));
                if (back) k *= 0.7;
                int col = baseColor;
                if (highlight != null && i < highlight.Length && highlight[i]) col = ThinC;
                else if (i < m.Colors.Count && m.Colors[i] != 0 && baseColor == ModelC) col = Clear(m.Colors[i]) | unchecked((int)0xff000000);
                ra.Triangle(X[t[0]], Y[t[0]], D[t[0]], X[t[1]], Y[t[1]], D[t[1]], X[t[2]], Y[t[2]], D[t[2]], Shade(col, Math.Min(1.12, k)));
            }
        }

        static void DrawHidden(Raster ra, Cam c, SceneMesh s, int color, double width)
        {
            Mesh m = s.M;
            for (int i = 0; i < s.Edges.Count; i++)
                if (s.Feature[i]) Seg(ra, c, m.Vertices[s.Edges[i][0]], m.Vertices[s.Edges[i][1]], color, width, 0, false);
        }

        static HashSet<int> Crowded(Raster ra, Cam c, SceneMesh s, double bias)
        {
            HashSet<int> drop = new HashSet<int>();
            if (s.Edges.Count < 20000) return drop;
            const int cell = 9 * SS;
            int w = ra.W / cell + 1, h = ra.C.Length / Math.Max(1, ra.W) / cell + 1;
            float[] sum = new float[w * h];
            List<int[]> small = new List<int[]>();
            for (int i = 0; i < s.Edges.Count; i++)
            {
                int[] e = s.Edges[i];
                if (!s.Feature[i] || e[3] < 0 || s.N[e[2]].Dot(c.F) > 0 || s.N[e[3]].Dot(c.F) > 0) continue;
                Vec3 a = s.M.Vertices[e[0]], b = s.M.Vertices[e[1]];
                double ax = c.X(a), ay = c.Y(a), bx = c.X(b), by = c.Y(b), length = Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
                int x = (int)((ax + bx) / 2 / cell), y = (int)((ay + by) / 2 / cell);
                if (x < 0 || y < 0 || x >= w || y >= h || length > 2.5 * cell) continue;
                int px = (int)((ax + bx) / 2), py = (int)((ay + by) / 2);
                if (px < 0 || py < 0 || px >= ra.W || (long)py * ra.W + px >= ra.Z.Length || ra.Z[py * ra.W + px] < (c.D(a) + c.D(b)) / 2 - 2 * bias) continue;
                sum[y * w + x] += (float)length;
                small.Add(new[] { i, y * w + x });
            }
            foreach (int[] q in small) if (sum[q[1]] > 4.5 * cell) drop.Add(q[0]);
            return drop;
        }

        static void DrawEdges(Raster ra, Cam c, SceneMesh s, int color, double width, double bias)
        {
            Mesh m = s.M;
            List<int> turned = new List<int>();
            HashSet<int> crowd = Crowded(ra, c, s, bias);
            for (int i = 0; i < s.Edges.Count; i++)
            {
                int[] e = s.Edges[i];
                if (crowd.Contains(i)) continue;
                if (Hard(s, i)) Seg(ra, c, m.Vertices[e[0]], m.Vertices[e[1]], color, width, bias, true);
                else if (s.Feature[i] || e[3] >= 0 && !s.Step[i] && s.N[e[2]].Dot(c.F) > 0 != s.N[e[3]].Dot(c.F) > 0) turned.Add(i);
            }
            HashSet<int> stray = Strays(c, s, turned, 22 * SS);
            foreach (int i in turned) if (!stray.Contains(i)) Seg(ra, c, m.Vertices[s.Edges[i][0]], m.Vertices[s.Edges[i][1]], color, width, bias, true);
        }

        static bool Hard(SceneMesh s, int i)
        {
            int[] e = s.Edges[i];
            return s.Feature[i] && (e[3] < 0 || e[4] != 0 || s.N[e[2]].Dot(s.N[e[3]]) < 0.74);
        }

        static HashSet<int> Strays(Cam c, SceneMesh s, List<int> turned, double least)
        {
            HashSet<int> stray = new HashSet<int>(), firm = new HashSet<int>();
            for (int i = 0; i < s.Edges.Count; i++) if (Hard(s, i)) { firm.Add(s.Edges[i][0]); firm.Add(s.Edges[i][1]); }
            Dictionary<int, List<int>> at = new Dictionary<int, List<int>>();
            foreach (int i in turned)
                for (int k = 0; k < 2; k++)
                {
                    List<int> l;
                    if (!at.TryGetValue(s.Edges[i][k], out l)) at[s.Edges[i][k]] = l = new List<int>(2);
                    l.Add(i);
                }
            HashSet<int> seen = new HashSet<int>();
            foreach (int first in turned)
            {
                if (!seen.Add(first)) continue;
                List<int> group = new List<int> { first };
                double length = 0;
                bool loose = false;
                for (int g = 0; g < group.Count; g++)
                {
                    int[] e = s.Edges[group[g]];
                    Vec3 a = s.M.Vertices[e[0]], b = s.M.Vertices[e[1]];
                    double x = c.X(a) - c.X(b), y = c.Y(a) - c.Y(b);
                    length += Math.Sqrt(x * x + y * y);
                    for (int k = 0; k < 2; k++)
                    {
                        List<int> l = at[e[k]];
                        if (l.Count == 1 && !firm.Contains(e[k])) loose = true;
                        foreach (int o in l) if (seen.Add(o)) group.Add(o);
                    }
                }
                if (loose && length < least) stray.UnionWith(group);
            }
            return stray;
        }

        static Bitmap Downsample(Raster ra, int pw, int ph)
        {
            Bitmap bmp = new Bitmap(pw, ph, PixelFormat.Format32bppArgb);
            bmp.SetResolution(96, 96);
            Rectangle rect = new Rectangle(0, 0, pw, ph);
            BitmapData bd = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            int[] row = new int[pw];
            for (int y = 0; y < ph; y++)
            {
                for (int x = 0; x < pw; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int dy = 0; dy < SS; dy++)
                        for (int dx = 0; dx < SS; dx++)
                        {
                            int c = ra.C[(y * SS + dy) * ra.W + x * SS + dx];
                            r += (c >> 16) & 255; g += (c >> 8) & 255; b += c & 255;
                        }
                    int n = SS * SS;
                    row[x] = Argb(r / n, g / n, b / n);
                }
                Marshal.Copy(row, 0, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), pw);
            }
            bmp.UnlockBits(bd);
            return bmp;
        }

        static void Triad(Graphics g, Cam c, float cx, float cy, Font f)
        {
            Vec3[] ax = { new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, 1) };
            Color[] col = Dark ? new[] { Color.FromArgb(240, 104, 94), Color.FromArgb(84, 200, 120), Color.FromArgb(104, 156, 250) } : new[] { Color.FromArgb(206, 64, 56), Color.FromArgb(52, 150, 80), Color.FromArgb(48, 104, 200) };
            string[] nm = { "X", "Y", "Z" };
            for (int i = 0; i < 3; i++)
            {
                float ex = cx + (float)(ax[i].Dot(c.R) * 28), ey = cy - (float)(ax[i].Dot(c.U) * 28);
                using (Pen p = new Pen(col[i], 2.4f))
                {
                    p.EndCap = LineCap.Round;
                    g.DrawLine(p, cx, cy, ex, ey);
                }
                using (SolidBrush b = new SolidBrush(col[i]))
                {
                    float lx = cx + (float)(ax[i].Dot(c.R) * 38), ly = cy - (float)(ax[i].Dot(c.U) * 38);
                    g.DrawString(nm[i], f, b, lx - 4, ly - 8);
                }
            }
        }

        static void AxisLabels(Graphics g, Cam c, int view, double step, int x0, int y0, int x1, int y1, Font f, Brush b)
        {
            string hName = view == 1 || view == 2 || view == 5 || view == 6 ? "x" : "y";
            string vName = view == 5 || view == 6 ? "y" : "z";
            double r0 = c.Cx + (x0 * SS - c.Ox) / c.S, r1 = c.Cx + (x1 * SS - c.Ox) / c.S;
            double u1 = c.Cy + (c.Oy - y0 * SS) / c.S, u0 = c.Cy + (c.Oy - y1 * SS) / c.S;
            double hs = LabelStep(step, r1 - r0), vs = LabelStep(step, u1 - u0);
            bool hFlip = c.R.X < -0.5 || c.R.Y < -0.5;
            bool vFlip = c.U.Y < -0.5 || c.U.Z < -0.5;
            for (double v = Math.Ceiling(r0 / hs) * hs; v <= r1; v += hs)
            {
                float x = (float)((c.Ox + (v - c.Cx) * c.S) / SS);
                if (x > x1 - 56) continue;
                string t = ModelCheck.Mm(hFlip ? -v : v);
                SizeF sz = g.MeasureString(t, f);
                g.DrawString(t, f, b, x - sz.Width / 2, y1 + 4);
            }
            for (double v = Math.Ceiling(u0 / vs) * vs; v <= u1; v += vs)
            {
                float y = (float)((c.Oy - (v - c.Cy) * c.S) / SS);
                if (y < y0 + 14) continue;
                string t = ModelCheck.Mm(vFlip ? -v : v);
                SizeF sz = g.MeasureString(t, f);
                g.DrawString(t, f, b, x0 - sz.Width - 5, y - sz.Height / 2);
            }
            SizeF hn = g.MeasureString(hName + " (mm)", f);
            g.DrawString(hName + " (mm)", f, b, x1 - hn.Width, y1 + 20);
            g.DrawString(vName + " (mm)", f, b, 6, y0 - 4);
        }

        static double LabelStep(double step, double span)
        {
            foreach (int k in new[] { 1, 2, 5, 10, 20, 50, 100 })
                if (span / (step * k) <= 9) return step * k;
            return step * 200;
        }

        static void Dimensions(Graphics g, Cam c, Box3 mb, Font f, int x0, int y0, int x1, int y1)
        {
            double minX = double.MaxValue, maxX = -double.MaxValue, minY = double.MaxValue, maxY = -double.MaxValue;
            for (int k = 0; k < 8; k++)
            {
                Vec3 p = new Vec3((k & 1) == 0 ? mb.Min.X : mb.Max.X, (k & 2) == 0 ? mb.Min.Y : mb.Max.Y, (k & 4) == 0 ? mb.Min.Z : mb.Max.Z);
                double x = c.X(p) / SS, y = c.Y(p) / SS;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
            }
            double wMm = (maxX - minX) * SS / c.S, hMm = (maxY - minY) * SS / c.S;
            Color dc = SizeC;
            using (Pen p = new Pen(dc, 1.3f))
            using (SolidBrush br = new SolidBrush(dc))
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(225, Color.FromArgb(Bg))))
            {
                float yLine = (float)Math.Min(maxY + 16, y1 - 6);
                g.DrawLine(p, (float)minX, yLine, (float)maxX, yLine);
                g.DrawLine(p, (float)minX, yLine - 5, (float)minX, yLine + 5);
                g.DrawLine(p, (float)maxX, yLine - 5, (float)maxX, yLine + 5);
                string ht = ModelCheck.Mm(wMm) + " mm";
                SizeF hs = g.MeasureString(ht, f);
                float hx = (float)((minX + maxX) / 2 - hs.Width / 2), hy = yLine - hs.Height / 2;
                g.FillRectangle(halo, hx - 2, hy, hs.Width + 4, hs.Height);
                g.DrawString(ht, f, br, hx, hy);
                float xLine = (float)Math.Max(minX - 16, x0 + 6);
                g.DrawLine(p, xLine, (float)minY, xLine, (float)maxY);
                g.DrawLine(p, xLine - 5, (float)minY, xLine + 5, (float)minY);
                g.DrawLine(p, xLine - 5, (float)maxY, xLine + 5, (float)maxY);
                string vt = ModelCheck.Mm(hMm) + " mm";
                SizeF vs = g.MeasureString(vt, f);
                float vx = xLine - vs.Width / 2, vy = (float)((minY + maxY) / 2 - vs.Height / 2);
                if (vx < x0 - 50) vx = x0 - 50;
                g.FillRectangle(halo, vx - 2, vy, vs.Width + 4, vs.Height);
                g.DrawString(vt, f, br, vx, vy);
            }
        }

        public static Bitmap Section(Mesh model, char axis, double at, Mesh reference, out string info, int width = 1200, int height = 900, List<PartBody> bodies = null)
        {
            int ax = char.ToLowerInvariant(axis) - 'x';
            if (ax < 0 || ax > 2) throw new ArgumentException("the section axis is x, y or z");
            int ha = ax == 0 ? 1 : 0, va = ax == 2 ? 1 : 2;
            List<List<double[]>> loops = Slice(model, ax, at, ha, va);
            List<List<double[]>> refLoops = reference != null && reference.Triangles.Count > 0 ? Slice(reference, ax, at, ha, va) : new List<List<double[]>>();
            double area = 0;
            double minH = double.MaxValue, maxH = -double.MaxValue, minV = double.MaxValue, maxV = -double.MaxValue;
            foreach (List<double[]> l in loops)
            {
                double a = 0;
                for (int i = 0; i < l.Count; i++)
                {
                    double[] p = l[i], q = l[(i + 1) % l.Count];
                    a += p[0] * q[1] - q[0] * p[1];
                    minH = Math.Min(minH, p[0]); maxH = Math.Max(maxH, p[0]); minV = Math.Min(minV, p[1]); maxV = Math.Max(maxV, p[1]);
                }
                area += a / 2;
            }
            string an = "xyz"[ax].ToString(), hn = "xyz"[ha].ToString(), vn = "xyz"[va].ToString();
            if (loops.Count == 0) info = "section at " + an + " = " + ModelCheck.Mm(at) + " mm: the plane misses the model";
            else info = "section at " + an + " = " + ModelCheck.Mm(at) + " mm: " + ModelCheck.Mm(maxH - minH) + " x " + ModelCheck.Mm(maxV - minV) + " mm (" + hn + " " + ModelCheck.Mm(minH) + " to " + ModelCheck.Mm(maxH) + ", " + vn + " " + ModelCheck.Mm(minV) + " to " + ModelCheck.Mm(maxV) + "), area " + ModelCheck.Sq(Math.Abs(area)) + " mm2, " + loops.Count + (loops.Count == 1 ? " outline" : " outlines");
            Box3 mb = model.Bounds;
            double fh0 = mb.Min[ha], fh1 = mb.Max[ha], fv0 = mb.Min[va], fv1 = mb.Max[va];
            if (refLoops.Count > 0)
            {
                Box3 fr = Frame(model, reference);
                fh0 = Math.Min(fh0, fr.Min[ha]); fh1 = Math.Max(fh1, fr.Max[ha]); fv0 = Math.Min(fv0, fr.Min[va]); fv1 = Math.Max(fv1, fr.Max[va]);
            }
            string look = ax == 0 ? "seen from +X" : ax == 1 ? "seen from -Y" : "seen from +Z";
            List<KeyValuePair<int, List<List<double[]>>>> groups = new List<KeyValuePair<int, List<List<double[]>>>>();
            if (bodies != null) foreach (PartBody b in bodies) if (!b.Ghost) groups.Add(new KeyValuePair<int, List<List<double[]>>>(b.Tint == 0 ? ModelC : b.Tint, Slice(b.Mesh, ax, at, ha, va)));
            if (groups.Count < 2) { groups.Clear(); groups.Add(new KeyValuePair<int, List<List<double[]>>>(ModelC, loops)); }
            return Plot2D(groups, refLoops, "Section at " + an + " = " + ModelCheck.Mm(at) + " mm (" + look + ")", hn, vn, fh0, fh1, fv0, fv1, loops.Count == 0 ? "The plane misses the model." : null, width, height);
        }

        public static Bitmap Shape(Shape2D shape, out string info, int width = 1200, int height = 900)
        {
            List<List<double[]>> loops = new List<List<double[]>>();
            foreach (List<Vec2> r in shape.Outline)
            {
                List<double[]> l = new List<double[]>(r.Count);
                foreach (Vec2 p in r) l.Add(new[] { p.X, p.Y });
                loops.Add(l);
            }
            Vec2 lo = shape.Min, hi = shape.Max;
            info = "2D shape: " + ModelCheck.Mm(hi.X - lo.X) + " x " + ModelCheck.Mm(hi.Y - lo.Y) + " mm (x " + ModelCheck.Mm(lo.X) + " to " + ModelCheck.Mm(hi.X) + ", y " + ModelCheck.Mm(lo.Y) + " to " + ModelCheck.Mm(hi.Y) + "), area " + ModelCheck.Sq(Math.Abs(shape.Area)) + " mm2, " + loops.Count + (loops.Count == 1 ? " outline" : " outlines");
            return Plot2D(new List<KeyValuePair<int, List<List<double[]>>>> { new KeyValuePair<int, List<List<double[]>>>(ModelC, loops) }, new List<List<double[]>>(), "2D shape (seen from +Z)", "x", "y", lo.X, hi.X, lo.Y, hi.Y, loops.Count == 0 ? "The shape is empty." : null, width, height);
        }

        static Bitmap Plot2D(List<KeyValuePair<int, List<List<double[]>>>> groups, List<List<double[]>> refLoops, string titleText, string hn, string vn, double fh0, double fh1, double fv0, double fv1, string empty, int width, int height)
        {
            const int mL = 64, mR = 22, mT = 40, mB = 44;
            double s = Math.Min((width - mL - mR - 30.0) / Math.Max(fh1 - fh0, 1e-6), (height - mT - mB - 30.0) / Math.Max(fv1 - fv0, 1e-6));
            double ox = mL + (width - mL - mR) / 2.0, oy = mT + (height - mT - mB) / 2.0, ch = (fh0 + fh1) / 2, cv = (fv0 + fv1) / 2;
            Func<double, float> X = delegate(double h) { return (float)(ox + (h - ch) * s); };
            Func<double, float> Y = delegate(double v) { return (float)(oy - (v - cv) * s); };
            double step = GridStep(Math.Max(fh1 - fh0, fv1 - fv0));
            Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            bmp.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(Bg));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                double h0 = ch + (mL - ox) / s, h1 = ch + (width - mR - ox) / s, v0 = cv - (height - mB - oy) / s, v1 = cv - (mT - oy) / s;
                using (Pen gp = new Pen(Dark ? Color.FromArgb(GridC) : Color.FromArgb(228, 232, 238), 1))
                using (Pen gm = new Pen(Dark ? Color.FromArgb(GridMajor) : Color.FromArgb(206, 213, 222), 1.4f))
                {
                    int n = 0;
                    for (double h = Math.Ceiling(h0 / step) * step; h <= h1 && n < 600; h += step, n++)
                        g.DrawLine(Math.Abs(Math.IEEERemainder(h, step * 5)) < 1e-6 ? gm : gp, X(h), mT, X(h), height - mB);
                    n = 0;
                    for (double v = Math.Ceiling(v0 / step) * step; v <= v1 && n < 600; v += step, n++)
                        g.DrawLine(Math.Abs(Math.IEEERemainder(v, step * 5)) < 1e-6 ? gm : gp, mL, Y(v), width - mR, Y(v));
                }
                if (refLoops.Count > 0)
                    using (GraphicsPath rp = Path(refLoops, X, Y))
                    using (SolidBrush rb = new SolidBrush(Color.FromArgb(110, Color.FromArgb(RefC))))
                    using (Pen rpen = new Pen(Color.FromArgb(RefEdgeC), 1.2f))
                    {
                        g.FillPath(rb, rp);
                        g.DrawPath(rpen, rp);
                    }
                for (int i = 0; i < groups.Count; i++)
                {
                    int c = groups[i].Key;
                    if (groups[i].Value.Count == 0) continue;
                    using (GraphicsPath mp = Path(groups[i].Value, X, Y))
                    using (HatchBrush hb = new HatchBrush(i % 2 == 0 ? HatchStyle.WideUpwardDiagonal : HatchStyle.WideDownwardDiagonal, Color.FromArgb(c), Color.FromArgb(Mix(c, Bg, 0.55))))
                    using (Pen mpen = new Pen(Color.FromArgb(Dark ? Mix(c, Argb(255, 255, 255), 0.45) : Mix(c, Argb(12, 16, 20), 0.80)), 1.6f))
                    {
                        g.FillPath(hb, mp);
                        g.DrawPath(mpen, mp);
                    }
                }
                using (Font title = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font small = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush ink = new SolidBrush(Ink))
                using (SolidBrush muted = new SolidBrush(Muted))
                {
                    g.DrawString(titleText, title, ink, 14, 11);
                    double hsStep = LabelStep(step, h1 - h0), vsStep = LabelStep(step, v1 - v0);
                    for (double h = Math.Ceiling(h0 / hsStep) * hsStep; h <= h1; h += hsStep)
                    {
                        if (X(h) > width - mR - 56) continue;
                        string t = ModelCheck.Mm(h);
                        SizeF sz = g.MeasureString(t, small);
                        g.DrawString(t, small, muted, X(h) - sz.Width / 2, height - mB + 4);
                    }
                    for (double v = Math.Ceiling(v0 / vsStep) * vsStep; v <= v1; v += vsStep)
                    {
                        if (Y(v) < mT + 14) continue;
                        string t = ModelCheck.Mm(v);
                        SizeF sz = g.MeasureString(t, small);
                        g.DrawString(t, small, muted, mL - sz.Width - 5, Y(v) - sz.Height / 2);
                    }
                    SizeF hsz = g.MeasureString(hn + " (mm)", small);
                    g.DrawString(hn + " (mm)", small, muted, width - mR - hsz.Width, height - mB + 20);
                    g.DrawString(vn + " (mm)", small, muted, 6, mT - 4);
                    if (empty != null) g.DrawString(empty, title, muted, mL + 20, mT + 20);
                }
            }
            return bmp;
        }

        static GraphicsPath Path(List<List<double[]>> loops, Func<double, float> X, Func<double, float> Y)
        {
            GraphicsPath p = new GraphicsPath(FillMode.Alternate);
            foreach (List<double[]> l in loops)
            {
                if (l.Count < 3) continue;
                PointF[] pts = new PointF[l.Count];
                for (int i = 0; i < l.Count; i++) pts[i] = new PointF(X(l[i][0]), Y(l[i][1]));
                p.AddPolygon(pts);
            }
            return p;
        }

        internal static List<List<double[]>> Slice(Mesh m, int ax, double at, int ha, int va)
        {
            double plane = at;
            foreach (Vec3 v in m.Vertices)
                if (Math.Abs(v[ax] - at) < 1e-7) { plane = at + 1.37e-6; break; }
            Vec3 axisN = ax == 0 ? new Vec3(1, 0, 0) : ax == 1 ? new Vec3(0, 1, 0) : new Vec3(0, 0, 1);
            List<double[]> segs = new List<double[]>();
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                Vec3[] p = { m.Vertices[t[0]], m.Vertices[t[1]], m.Vertices[t[2]] };
                double[] d = { p[0][ax] - plane, p[1][ax] - plane, p[2][ax] - plane };
                List<Vec3> pts = new List<Vec3>(2);
                for (int k = 0; k < 3; k++)
                {
                    int k1 = (k + 1) % 3;
                    if ((d[k] < 0) == (d[k1] < 0)) continue;
                    int lo = t[k] < t[k1] ? k : k1, hi = lo == k ? k1 : k;
                    pts.Add(Vec3.Lerp(p[lo], p[hi], d[lo] / (d[lo] - d[hi])));
                }
                if (pts.Count != 2) continue;
                Vec3 dir = axisN.Cross(m.Normal(i));
                Vec3 a0 = pts[0], a1 = pts[1];
                if ((a1 - a0).Dot(dir) < 0) { Vec3 x = a0; a0 = a1; a1 = x; }
                segs.Add(new[] { a0[ha], a0[va], a1[ha], a1[va] });
            }
            Dictionary<string, List<int>> byStart = new Dictionary<string, List<int>>();
            Func<double, double, string> key = delegate(double h, double v) { return Math.Round(h * 1e5).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(v * 1e5).ToString(CultureInfo.InvariantCulture); };
            for (int i = 0; i < segs.Count; i++)
            {
                string k = key(segs[i][0], segs[i][1]);
                List<int> l;
                if (!byStart.TryGetValue(k, out l)) byStart[k] = l = new List<int>();
                l.Add(i);
            }
            bool[] used = new bool[segs.Count];
            List<List<double[]>> loops = new List<List<double[]>>();
            for (int i = 0; i < segs.Count; i++)
            {
                if (used[i]) continue;
                List<double[]> loop = new List<double[]>();
                int cur = i;
                string first = key(segs[i][0], segs[i][1]);
                while (cur >= 0 && !used[cur])
                {
                    used[cur] = true;
                    loop.Add(new[] { segs[cur][0], segs[cur][1] });
                    string endKey = key(segs[cur][2], segs[cur][3]);
                    if (endKey == first) break;
                    int next = -1;
                    List<int> cand;
                    if (byStart.TryGetValue(endKey, out cand)) foreach (int c in cand) if (!used[c]) { next = c; break; }
                    cur = next;
                }
                if (loop.Count >= 3) loops.Add(loop);
            }
            return loops;
        }

        public static void Save(Bitmap bmp, string path)
        {
            bmp.Save(path, ImageFormat.Png);
        }
    }
}
