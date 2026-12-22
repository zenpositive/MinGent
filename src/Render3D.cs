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
            int[] stack = new int[256];
            int sp = 0;
            stack[sp++] = 0;
            while (sp > 0)
            {
                int node = stack[--sp];
                int bx = node * 6;
                double dx = Math.Max(0, Math.Max(Box[bx] - p.X, p.X - Box[bx + 3]));
                double dy = Math.Max(0, Math.Max(Box[bx + 1] - p.Y, p.Y - Box[bx + 4]));
                double dz = Math.Max(0, Math.Max(Box[bx + 2] - p.Z, p.Z - Box[bx + 5]));
                if (dx * dx + dy * dy + dz * dz > bd) continue;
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
                if (sp + 2 > stack.Length) Array.Resize(ref stack, stack.Length * 2);
                stack[sp++] = Left[node];
                stack[sp++] = Right[node];
            }
            return found;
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

        public static double Min(MeshIndex ma, MeshIndex mb, out Vec3 pa, out Vec3 pb)
        {
            pa = new Vec3(0, 0, 0);
            pb = pa;
            if (ma.Ids.Length == 0 || mb.Ids.Length == 0) return double.NaN;
            double best = double.MaxValue;
            Stack<int[]> st = new Stack<int[]>();
            st.Push(new[] { 0, 0 });
            while (st.Count > 0)
            {
                int[] pr = st.Pop();
                int na = pr[0], nb = pr[1];
                if (BoxDist(ma, na, mb, nb) >= best) continue;
                bool la = ma.Left[na] < 0, lb = mb.Left[nb] < 0;
                if (la && lb)
                {
                    for (int i = ma.Start[na]; i < ma.Start[na] + ma.Count[na]; i++)
                        for (int j = mb.Start[nb]; j < mb.Start[nb] + mb.Count[nb]; j++)
                        {
                            Vec3 x, y;
                            double d = Between(ma, ma.Ids[i], mb, mb.Ids[j], out x, out y);
                            if (d < best) { best = d; pa = x; pb = y; if (best == 0) return 0; }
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
            return best;
        }
    }

    public sealed class ModelCheck
    {
        public Mesh Mesh, Reference;
        public double ThinLimit;
        public bool[] Thin;
        public double MinWall = double.NaN;
        public Vec3 MinWallAt;
        public double ThinArea;
        public double Clearance = double.NaN;
        public double OverlapVolume;
        public readonly List<string> Lines = new List<string>();
        public string Report { get { return string.Join("\n", Lines.ToArray()); } }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static string Mm(double v)
        {
            if (Math.Abs(v) < 0.005) v = 0;
            return v.ToString(Math.Abs(v) >= 100 ? "0.#" : "0.##", Inv);
        }

        internal static string Sq(double v) { return v >= 100 ? v.ToString("#,0", Inv) : v.ToString("0.#", Inv); }

        internal static string P(Vec3 p) { return "[" + Mm(p.X) + ", " + Mm(p.Y) + ", " + Mm(p.Z) + "]"; }

        public static ModelCheck Of(Mesh mesh, Mesh reference = null, double thinLimit = 0.8)
        {
            ModelCheck c = new ModelCheck { Mesh = mesh, Reference = reference, ThinLimit = thinLimit };
            c.Run();
            return c;
        }

        void Run()
        {
            if (Mesh.Triangles.Count == 0) { Lines.Add("the model is empty"); Thin = new bool[0]; return; }
            MeshIndex ix = new MeshIndex(Mesh);
            Box3 b = ix.Bounds;
            Vec3 s = b.Size;
            Lines.Add("size " + Mm(s.X) + " x " + Mm(s.Y) + " x " + Mm(s.Z) + " mm (x " + Mm(b.Min.X) + " to " + Mm(b.Max.X) + ", y " + Mm(b.Min.Y) + " to " + Mm(b.Max.Y) + ", z " + Mm(b.Min.Z) + " to " + Mm(b.Max.Z) + ")");
            int open, bad;
            bool tight = Mesh.IsWatertight(out open, out bad);
            int parts = Mesh.Parts;
            double vol = Mesh.Volume;
            Lines.Add("volume " + (vol / 1000).ToString("0.###", Inv) + " cm3, surface " + Sq(Mesh.Area) + " mm2, " + parts + (parts == 1 ? " part" : " separate parts") + ", " + Mesh.Triangles.Count.ToString("#,0", Inv) + " triangles");
            if (tight) Lines.Add("closed and watertight");
            else Lines.Add("NOT watertight: " + open + " open edges, " + bad + " edges shared by more than two faces; slicers may fill or drop parts");
            Walls(ix);
            Printing(ix);
            Material();
            if (Reference != null && Reference.Triangles.Count > 0) Against(ix, new MeshIndex(Reference));
        }

        public const double WallShell = 0.84, FlatShell = 0.8, Infill = 0.15;
        public double ShellVolume = double.NaN, Grams = double.NaN, FilamentMetres = double.NaN;
        double[] triMin;

        sealed class Region
        {
            public double Area, FlatDown, Min = double.MaxValue;
            public Vec3 NSum, Lo = new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), Hi = new Vec3(-double.MaxValue, -double.MaxValue, -double.MaxValue);
            public Box3 Box { get { return new Box3(Lo, Hi); } }
        }

        List<Region> Regions(MeshIndex ix, bool[] flag)
        {
            int n = Mesh.Triangles.Count;
            int[] parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            Func<int, int> find = null;
            find = delegate(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
            Dictionary<int, int> owner = new Dictionary<int, int>();
            for (int i = 0; i < n; i++)
            {
                if (!flag[i]) continue;
                foreach (int v in Mesh.Triangles[i])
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
                g.Area += ix.Area[i];
                g.NSum = g.NSum + ix.N[i] * ix.Area[i];
                if (ix.N[i].Z < -0.985) g.FlatDown += ix.Area[i];
                if (triMin != null && triMin[i] < g.Min) g.Min = triMin[i];
                foreach (int v in Mesh.Triangles[i]) { g.Lo = Vec3.Min(g.Lo, Mesh.Vertices[v]); g.Hi = Vec3.Max(g.Hi, Mesh.Vertices[v]); }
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
                            if (!list[a].Box.Overlaps(list[b].Box, 0.5)) continue;
                            Region x = list[a], y = list[b];
                            x.Area += y.Area;
                            x.FlatDown += y.FlatDown;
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

        void Walls(MeshIndex ix)
        {
            int n = Mesh.Triangles.Count;
            Thin = new bool[n];
            triMin = new double[n];
            double shell = 0;
            double total = 0;
            for (int i = 0; i < n; i++) total += ix.Area[i];
            double target = total / 30000;
            double diag = ix.Bounds.Size.Length;
            List<double> ts = new List<double>(), ws = new List<double>();
            double minT = double.MaxValue;
            Vec3 minAt = new Vec3(0, 0, 0);
            for (int i = 0; i < n; i++)
            {
                if (ix.Area[i] <= 0) continue;
                int k = Math.Max(1, Math.Min(25, (int)Math.Ceiling(ix.Area[i] / target)));
                Vec3 dir = -ix.N[i];
                double nearest = double.MaxValue;
                double nz = Math.Abs(ix.N[i].Z);
                double shellN = Math.Max(WallShell * Math.Sqrt(Math.Max(0, 1 - nz * nz)), FlatShell * nz);
                for (int j = 0; j < k; j++)
                {
                    double r1 = (j + 0.5) / k, r2 = Halton(j + 1);
                    if (r1 + r2 > 1) { r1 = 1 - r1; r2 = 1 - r2; }
                    Vec3 p = ix.A[i] + ix.E1[i] * r1 + ix.E2[i] * r2;
                    double t;
                    int hit;
                    if (!ix.Ray(p, dir, diag * 1.01 + 1, i, out t, out hit) || ix.N[hit].Dot(dir) <= 0) { shell += ix.Area[i] / k * shellN; continue; }
                    shell += ix.Area[i] / k * Math.Min(shellN, t / 2);
                    ts.Add(t);
                    ws.Add(ix.Area[i] / k);
                    if (ix.N[hit].Dot(dir) < 0.17) continue;
                    if (t < nearest) nearest = t;
                    if (t < minT) { minT = t; minAt = p + dir * (t / 2); }
                }
                triMin[i] = nearest;
                if (nearest < ThinLimit) Thin[i] = true;
            }
            ShellVolume = shell;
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
                if (ta[i] < ThinLimit) ThinArea += wa[i];
            }
            MinWall = minT;
            MinWallAt = minAt;
            string line = "walls: thinnest " + Mm(minT) + " mm near " + P(minAt) + "; 95% of the surface is on walls of at least " + Mm(p5) + " mm (median " + Mm(med) + " mm)";
            List<Region> thin = ThinArea > 0 ? Regions(ix, Thin) : new List<Region>();
            thin.RemoveAll(delegate(Region g) { return g.Area < 0.05; });
            if (thin.Count > 0)
            {
                double thinTotal = 0;
                foreach (Region g in thin) thinTotal += g.Area;
                line += "; walls thinner than " + Mm(ThinLimit) + " mm (red in the pictures) cover " + Sq(thinTotal) + " mm2 in " + (thin.Count == 1 ? "1 place: " : thin.Count + " places: ") + Places(thin, delegate(Region g) { return Sq(g.Area) + " mm2 at " + Where(g) + ", thinnest " + Mm(g.Min) + " mm"; });
                bool zero = false;
                foreach (Region g in thin) if (g.Min < 0.01) zero = true;
                if (zero) line += ". A 0 mm wall means two faces meet inside the part: parts that only touch face to face, or a cut that leaves a paper-thin skin. Overlap touching parts a little (0.01 mm is enough) so they fuse";
            }
            Lines.Add(line);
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

        static readonly Vec3[] Downs = { new Vec3(0, 0, -1), new Vec3(0, 0, 1), new Vec3(0, -1, 0), new Vec3(0, 1, 0), new Vec3(-1, 0, 0), new Vec3(1, 0, 0) };
        static readonly string[] DownNames = { "as modelled (-Z side down)", "upside down (+Z side down)", "-Y side down", "+Y side down", "-X side down", "+X side down" };

        void Printing(MeshIndex ix)
        {
            int n = Mesh.Triangles.Count;
            double[] bed = new double[6], over = new double[6];
            Vec3[] overAt = new Vec3[6];
            double cos45 = Math.Cos(Math.PI / 4);
            for (int o = 0; o < 6; o++)
            {
                Vec3 d = Downs[o];
                double ext = -double.MaxValue;
                foreach (Vec3 v in Mesh.Vertices) ext = Math.Max(ext, v.Dot(d));
                Vec3 acc = new Vec3(0, 0, 0);
                for (int i = 0; i < n; i++)
                {
                    double nd = ix.N[i].Dot(d);
                    if (nd < cos45) continue;
                    int[] t = Mesh.Triangles[i];
                    bool onBed = nd > 0.9998 && Mesh.Vertices[t[0]].Dot(d) > ext - 0.01 && Mesh.Vertices[t[1]].Dot(d) > ext - 0.01 && Mesh.Vertices[t[2]].Dot(d) > ext - 0.01;
                    if (onBed) bed[o] += ix.Area[i];
                    else
                    {
                        over[o] += ix.Area[i];
                        acc = acc + (ix.A[i] + (ix.E1[i] + ix.E2[i]) / 3) * ix.Area[i];
                    }
                }
                if (over[o] > 0) overAt[o] = acc / over[o];
            }
            string line = "printed " + DownNames[0] + ": bed contact " + Sq(bed[0]) + " mm2, overhangs past 45 degrees " + (over[0] < 0.05 ? "none" : Sq(over[0]) + " mm2");
            if (over[0] >= 0.05)
            {
                bool[] flag = new bool[n];
                Vec3 d0 = Downs[0];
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
                double ext0Floor = -ext0;
                line += " in " + (rs.Count == 1 ? "1 place: " : rs.Count + " places: ") + Places(rs, delegate(Region g)
                {
                    string s = Sq(g.Area) + " mm2 at " + Where(g);
                    if (g.Lo.Z < ext0Floor + 0.05) s += " (a rounded or sloped edge right at the bed: chamfer it at 45 degrees or keep it sharp, for example smooth(r, bottom=false) or cuboid(..., except=BOTTOM))";
                    else if (g.FlatDown >= 0.9 * g.Area) s += " (a flat ceiling " + Mm(Math.Min(g.Box.Size.X, g.Box.Size.Y)) + " mm across: it prints as a bridge if both ends rest on walls, fine up to about 20 mm)";
                    return s;
                });
            }
            Lines.Add(line);
            int best = 0;
            for (int o = 1; o < 6; o++)
            {
                if (bed[o] < 1) continue;
                bool better = over[o] < over[best] - Math.Max(1, over[best] * 0.1) || (Math.Abs(over[o] - over[best]) <= Math.Max(1, over[best] * 0.1) && bed[o] > bed[best] * 1.5);
                if (best == 0 && bed[0] < 1) better = true;
                if (better) best = o;
            }
            if (best != 0) Lines.Add("better print orientation: " + DownNames[best] + ", bed contact " + Sq(bed[best]) + " mm2, overhangs " + (over[best] < 0.05 ? "none" : Sq(over[best]) + " mm2"));
            if (bed[0] < 1 && best == 0) Lines.Add("no flat face lies on the bed in any axis direction; it needs supports or a flat side added");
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
        public bool[] Feature;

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
            Feature = new bool[Edges.Count];
            double cos = Math.Cos(28 * Math.PI / 180);
            for (int i = 0; i < Edges.Count; i++)
            {
                int[] e = Edges[i];
                Feature[i] = e[3] < 0 || e[4] != 0 || N[e[2]].Dot(N[e[3]]) < cos;
            }
        }
    }

    public static class Render3D
    {
        const int SS = 2;
        static bool Dark { get { return Environment.GetEnvironmentVariable("MINGENT_DARK") == "1"; } }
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
            double grow = Math.Max(s.X, Math.Max(s.Y, s.Z)) * 0.6 + 5;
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
            using (Graphics g = Graphics.FromImage(bmp))
            {
                for (int k = 0; k < 4; k++)
                    using (Bitmap panel = Panel(pw, ph, Std(order[k], xray), sm, sr, highlight, frame, k == 0 ? 0 : shared))
                        g.DrawImageUnscaled(panel, (k % 2) * pw, (k / 2) * ph);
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
            public bool Iso, XRay, Focus;
            public int Axis = -1;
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
                cam.Fit(look.Focus ? frame : gridBox, (pw - 40.0) * SS, (ph - 96.0) * SS, W / 2.0, (mT + (ph - 96.0) / 2 + 4) * SS);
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
            if (iso && !look.Focus)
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
                    g.DrawString(look.Title, title, ink, 14, 11);
                    Box3 mb = sm.M.Bounds;
                    Vec3 ms = mb.Size;
                    if (iso)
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
                else if (i < m.Colors.Count && m.Colors[i] != 0 && baseColor == ModelC) col = m.Colors[i] | unchecked((int)0xff000000);
                ra.Triangle(X[t[0]], Y[t[0]], D[t[0]], X[t[1]], Y[t[1]], D[t[1]], X[t[2]], Y[t[2]], D[t[2]], Shade(col, Math.Min(1.12, k)));
            }
        }

        static void DrawHidden(Raster ra, Cam c, SceneMesh s, int color, double width)
        {
            Mesh m = s.M;
            for (int i = 0; i < s.Edges.Count; i++)
                if (s.Feature[i]) Seg(ra, c, m.Vertices[s.Edges[i][0]], m.Vertices[s.Edges[i][1]], color, width, 0, false);
        }

        static void DrawEdges(Raster ra, Cam c, SceneMesh s, int color, double width, double bias)
        {
            Mesh m = s.M;
            for (int i = 0; i < s.Edges.Count; i++)
            {
                int[] e = s.Edges[i];
                bool draw = s.Feature[i];
                if (!draw && e[3] >= 0)
                {
                    double a = s.N[e[2]].Dot(c.F), b = s.N[e[3]].Dot(c.F);
                    draw = (a > 0) != (b > 0);
                }
                if (!draw) continue;
                Seg(ra, c, m.Vertices[e[0]], m.Vertices[e[1]], color, width, bias, true);
            }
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

        public static Bitmap Section(Mesh model, char axis, double at, Mesh reference, out string info, int width = 1200, int height = 900)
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
            return Plot2D(loops, refLoops, "Section at " + an + " = " + ModelCheck.Mm(at) + " mm (" + look + ")", hn, vn, fh0, fh1, fv0, fv1, loops.Count == 0 ? "The plane misses the model." : null, width, height);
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
            return Plot2D(loops, new List<List<double[]>>(), "2D shape (seen from +Z)", "x", "y", lo.X, hi.X, lo.Y, hi.Y, loops.Count == 0 ? "The shape is empty." : null, width, height);
        }

        static Bitmap Plot2D(List<List<double[]>> loops, List<List<double[]>> refLoops, string titleText, string hn, string vn, double fh0, double fh1, double fv0, double fv1, string empty, int width, int height)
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
                if (loops.Count > 0)
                    using (GraphicsPath mp = Path(loops, X, Y))
                    using (HatchBrush hb = new HatchBrush(HatchStyle.WideUpwardDiagonal, Color.FromArgb(ModelC), Color.FromArgb(Mix(ModelC, Bg, 0.55))))
                    using (Pen mpen = new Pen(Color.FromArgb(Dark ? Mix(ModelC, Argb(255, 255, 255), 0.45) : EdgeC), 1.6f))
                    {
                        g.FillPath(hb, mp);
                        g.DrawPath(mpen, mp);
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

        static List<List<double[]>> Slice(Mesh m, int ax, double at, int ha, int va)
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
