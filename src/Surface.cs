using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MinGent.Workspace
{
    sealed class Facet
    {
        public readonly Vec3 N;
        public readonly double W;
        public readonly int Color, Part;

        public Facet(Vec3 n, double w, int color, int part) { N = n; W = w; Color = color; Part = part; }

        public Facet Flipped() { return new Facet(-N, -W, Color, Part); }
    }

    sealed class Surface
    {
        public Vec3[] V;
        public int[] T, G;
        public Facet[] F;
        Box3 bounds;

        public int Count { get { return G.Length; } }

        Mark sign;
        bool signed;

        public Mark Sign
        {
            get
            {
                if (signed) return sign;
                Mark m = Mark.Of(V.Length);
                foreach (Vec3 v in V) m.Add(v);
                m.Add(T.Length);
                for (int i = 0; i + 1 < T.Length; i += 2) m.Add((ulong)(uint)T[i] << 32 | (uint)T[i + 1]);
                if (T.Length % 2 == 1) m.Add(T[T.Length - 1]);
                foreach (int g in G) m.Add(g);
                foreach (Facet f in F) { m.Add(f.N); m.Add(f.W); m.Add(f.Color); m.Add(f.Part); }
                sign = m;
                signed = true;
                return m;
            }
        }

        public Box3 Bounds
        {
            get
            {
                if (bounds != null) return bounds;
                if (V.Length == 0) return bounds = new Box3(new Vec3(0, 0, 0), new Vec3(0, 0, 0));
                Vec3 lo = V[0], hi = lo;
                for (int i = 1; i < V.Length; i++) { lo = Vec3.Min(lo, V[i]); hi = Vec3.Max(hi, V[i]); }
                return bounds = new Box3(lo, hi);
            }
        }

        public static long Key(int a, int b) { return ((long)a << 32) | (uint)b; }

        public static Surface From(List<CsgPolygon> polys)
        {
            Dictionary<Spot, int> seen = new Dictionary<Spot, int>(polys.Count, Spot.Same);
            List<Vec3> verts = new List<Vec3>();
            List<int> tris = new List<int>(), from = new List<int>();
            for (int i = 0; i < polys.Count; i++)
            {
                List<Vec3> v = polys[i].V;
                int first = Spot.Add(v[0], seen, verts), before = Spot.Add(v[1], seen, verts);
                for (int k = 2; k < v.Count; k++)
                {
                    int here = Spot.Add(v[k], seen, verts);
                    if (first != before && before != here && here != first) { tris.Add(first); tris.Add(before); tris.Add(here); from.Add(i); }
                    before = here;
                }
            }
            int[] t = tris.ToArray();
            if (t.Length == 0) return null;
            if (Balanced(t))
            {
                Facet[] f = new Facet[polys.Count];
                for (int i = 0; i < f.Length; i++) f[i] = new Facet(polys[i].P.N, polys[i].P.W, polys[i].Color, polys[i].Part);
                return Grouped(verts.ToArray(), t, from.ToArray(), f);
            }
            foreach (CsgPolygon p in polys) if (p.Part != 0) return null;
            return From(Mesh.FromPolygons(polys));
        }

        public static Surface From(Mesh m)
        {
            int n = m.Triangles.Count;
            if (n == 0) return null;
            int[] t = new int[3 * n], g = new int[n];
            for (int i = 0; i < n; i++) { int[] q = m.Triangles[i]; t[3 * i] = q[0]; t[3 * i + 1] = q[1]; t[3 * i + 2] = q[2]; g[i] = i; }
            if (!Balanced(t)) return null;
            Vec3[] v = m.Vertices.ToArray();
            Facet[] f = new Facet[n];
            for (int i = 0; i < n; i++)
            {
                Vec3 a = v[t[3 * i]], nn = (v[t[3 * i + 1]] - a).Cross(v[t[3 * i + 2]] - a).Normalized;
                f[i] = new Facet(nn, nn.Dot(a), m.Colors != null && i < m.Colors.Count ? m.Colors[i] : 0, 0);
            }
            return Grouped(v, t, g, f);
        }

        public static bool Balanced(int[] t)
        {
            Dictionary<long, int> net = new Dictionary<long, int>(t.Length, LongKeys.Mixed);
            for (int i = 0; i < t.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = t[i + k], b = t[i + (k + 1) % 3], c;
                    long key = a < b ? Key(a, b) : Key(b, a);
                    net.TryGetValue(key, out c);
                    c += a < b ? 1 : -1;
                    if (c == 0) net.Remove(key); else net[key] = c;
                }
            return net.Count == 0;
        }

        static Surface Grouped(Vec3[] v, int[] t, int[] g, Facet[] f)
        {
            int n = g.Length;
            int[] parent = new int[f.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            double[] size = new double[f.Length];
            for (int i = 0; i < n; i++) size[g[i]] = Math.Max(size[g[i]], (v[t[3 * i + 1]] - v[t[3 * i]]).Cross(v[t[3 * i + 2]] - v[t[3 * i]]).Length);
            Dictionary<long, int> owner = new Dictionary<long, int>(3 * n, LongKeys.Mixed);
            for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) owner[Key(t[3 * i + k], t[3 * i + (k + 1) % 3])] = i;
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3; k++)
                {
                    int j;
                    if (!owner.TryGetValue(Key(t[3 * i + (k + 1) % 3], t[3 * i + k]), out j) || j <= i) continue;
                    int a = Root(parent, g[i]), b = Root(parent, g[j]);
                    if (a == b) continue;
                    Facet p = f[a], q = f[b];
                    if (p.Color != q.Color || p.Part != q.Part) continue;
                    bool flat = p.N.Dot(q.N) > 1 - 1e-9;
                    int big = size[a] >= size[b] ? a : b, small = big == a ? b : a, tri = big == a ? j : i;
                    for (int s = 0; s < 3 && flat; s++) if (Math.Abs(f[big].N.Dot(v[t[3 * tri + s]]) - f[big].W) > 2e-6) flat = false;
                    if (flat) parent[small] = big;
                }
            return Packed(v, t, Array.ConvertAll(g, delegate(int x) { return Root(parent, x); }), f);
        }

        public static int Root(int[] p, int x)
        {
            while (p[x] != x) { p[x] = p[p[x]]; x = p[x]; }
            return x;
        }

        public double[] Volumes(out int[] root)
        {
            root = new int[V.Length];
            for (int i = 0; i < root.Length; i++) root[i] = i;
            for (int i = 0; i < T.Length; i += 3)
                for (int k = 1; k < 3; k++) { int a = Root(root, T[i]), b = Root(root, T[i + k]); if (a != b) root[b] = a; }
            double[] r = new double[V.Length];
            for (int i = 0; i < T.Length; i += 3) r[Root(root, T[i])] += V[T[i]].Dot(V[T[i + 1]].Cross(V[T[i + 2]])) / 6;
            return r;
        }

        public Surface Without(Predicate<int> corner)
        {
            int[] to = new int[V.Length];
            List<Vec3> v = new List<Vec3>(V.Length);
            for (int i = 0; i < to.Length; i++) { if (corner(i)) continue; to[i] = v.Count; v.Add(V[i]); }
            List<int> t = new List<int>(T.Length), g = new List<int>(G.Length);
            for (int i = 0; i < T.Length; i += 3) if (!corner(T[i])) { t.Add(to[T[i]]); t.Add(to[T[i + 1]]); t.Add(to[T[i + 2]]); g.Add(G[i / 3]); }
            return Packed(v.ToArray(), t.ToArray(), g.ToArray(), F);
        }

        public Surface Split(Dictionary<long, List<double>> cuts)
        {
            List<Vec3> v = new List<Vec3>(V);
            Dictionary<long, List<int>> on = new Dictionary<long, List<int>>(LongKeys.Mixed);
            foreach (KeyValuePair<long, List<double>> c in cuts)
            {
                Vec3 a = V[(int)(c.Key >> 32)], d = V[(int)(c.Key & 0xffffffffL)] - a;
                List<int> l = new List<int>();
                foreach (double at in c.Value) { l.Add(v.Count); v.Add(a + d * at); }
                on[c.Key] = l;
            }
            List<int> t = new List<int>(T.Length), g = new List<int>(G.Length);
            for (int i = 0; i < G.Length; i++) Divide(T[3 * i], T[3 * i + 1], T[3 * i + 2], G[i], on, t, g);
            return Packed(v.ToArray(), t.ToArray(), g.ToArray(), F);
        }

        static void Divide(int a, int b, int c, int own, Dictionary<long, List<int>> on, List<int> t, List<int> g)
        {
            for (int k = 0; k < 3; k++)
            {
                List<int> l;
                if (on.TryGetValue(a < b ? Key(a, b) : Key(b, a), out l))
                {
                    int from = a;
                    for (int i = 0; i <= l.Count; i++)
                    {
                        int to = i == l.Count ? b : l[a < b ? i : l.Count - 1 - i];
                        Divide(from, to, c, own, on, t, g);
                        from = to;
                    }
                    return;
                }
                int q = a;
                a = b;
                b = c;
                c = q;
            }
            t.Add(a);
            t.Add(b);
            t.Add(c);
            g.Add(own);
        }

        static Surface Packed(Vec3[] v, int[] t, int[] g, Facet[] f)
        {
            int[] to = new int[f.Length];
            List<Facet> kept = new List<Facet>();
            for (int i = 0; i < g.Length; i++)
            {
                if (to[g[i]] == 0) { kept.Add(f[g[i]]); to[g[i]] = kept.Count; }
                g[i] = to[g[i]] - 1;
            }
            return new Surface { V = v, T = t, G = g, F = kept.ToArray() };
        }

        public Surface Moved(Mat4 m)
        {
            bool flip = m.Determinant < 0;
            Vec3[] v = new Vec3[V.Length];
            for (int i = 0; i < v.Length; i++) v[i] = m.Apply(V[i]);
            int[] t = T;
            if (flip)
            {
                t = new int[T.Length];
                for (int i = 0; i < t.Length; i += 3) { t[i] = T[i]; t[i + 1] = T[i + 2]; t[i + 2] = T[i + 1]; }
            }
            Vec3 x = m.ApplyVector(new Vec3(1, 0, 0)), y = m.ApplyVector(new Vec3(0, 1, 0)), z = m.ApplyVector(new Vec3(0, 0, 1));
            Vec3 cx = y.Cross(z), cy = z.Cross(x), cz = x.Cross(y);
            Facet[] f = new Facet[F.Length];
            for (int i = 0; i < f.Length; i++)
            {
                Facet p = F[i];
                Vec3 n = (cx * p.N.X + cy * p.N.Y + cz * p.N.Z).Normalized;
                f[i] = new Facet(n, n.Dot(m.Apply(p.N * p.W)), p.Color, p.Part);
            }
            return new Surface { V = v, T = t, G = G, F = f };
        }

        public Surface Painted(int color, int part)
        {
            Facet[] f = new Facet[F.Length];
            for (int i = 0; i < f.Length; i++) f[i] = new Facet(F[i].N, F[i].W, color == int.MinValue ? F[i].Color : color, part == int.MinValue ? F[i].Part : part);
            return new Surface { V = V, T = T, G = G, F = f };
        }

        public Surface Marked(int part)
        {
            Facet[] f = new Facet[F.Length];
            for (int i = 0; i < f.Length; i++) f[i] = new Facet(F[i].N, F[i].W, F[i].Color, F[i].Part == 0 ? part : F[i].Part);
            return new Surface { V = V, T = T, G = G, F = f };
        }

        public static Surface Join(Surface a, Surface b)
        {
            Vec3[] v = new Vec3[a.V.Length + b.V.Length];
            a.V.CopyTo(v, 0);
            b.V.CopyTo(v, a.V.Length);
            int[] t = new int[a.T.Length + b.T.Length], g = new int[a.G.Length + b.G.Length];
            a.T.CopyTo(t, 0);
            a.G.CopyTo(g, 0);
            for (int i = 0; i < b.T.Length; i++) t[a.T.Length + i] = b.T[i] + a.V.Length;
            for (int i = 0; i < b.G.Length; i++) g[a.G.Length + i] = b.G[i] + a.F.Length;
            Facet[] f = new Facet[a.F.Length + b.F.Length];
            a.F.CopyTo(f, 0);
            b.F.CopyTo(f, a.F.Length);
            return new Surface { V = v, T = t, G = g, F = f };
        }

        public List<CsgPolygon> Polygons()
        {
            List<CsgPolygon> r = new List<CsgPolygon>(Count);
            CsgPlane[] planes = Array.ConvertAll(F, delegate(Facet f) { return new CsgPlane(f.N, f.W); });
            for (int i = 0; i < G.Length; i++)
                r.Add(new CsgPolygon(new List<Vec3> { V[T[3 * i]], V[T[3 * i + 1]], V[T[3 * i + 2]] }, planes[G[i]], F[G[i]].Color) { Part = F[G[i]].Part });
            return r;
        }

        public List<int> Painted(Func<int, int> paint)
        {
            List<int> r = new List<int>(G.Length);
            foreach (int g in G) r.Add(F[g].Color != 0 ? F[g].Color : paint(F[g].Part));
            return r;
        }

        public Mesh ToMesh()
        {
            Mesh m = new Mesh();
            m.Vertices.AddRange(V);
            for (int i = 0; i < G.Length; i++)
            {
                m.Triangles.Add(new[] { T[3 * i], T[3 * i + 1], T[3 * i + 2] });
                m.Colors.Add(F[G[i]].Color);
            }
            return m;
        }

        struct Spot
        {
            readonly long x, y, z;

            Spot(long x, long y, long z) { this.x = x; this.y = y; this.z = z; }

            const double Grid = 1 << 23;

            public static int Add(Vec3 v, Dictionary<Spot, int> seen, List<Vec3> verts)
            {
                Spot s = new Spot((long)Math.Round(v.X * Grid), (long)Math.Round(v.Y * Grid), (long)Math.Round(v.Z * Grid));
                int i;
                if (seen.TryGetValue(s, out i)) return i;
                seen[s] = i = verts.Count;
                verts.Add(v);
                return i;
            }

            public static readonly IEqualityComparer<Spot> Same = new Compare();

            sealed class Compare : IEqualityComparer<Spot>
            {
                public bool Equals(Spot a, Spot b) { return a.x == b.x && a.y == b.y && a.z == b.z; }

                public int GetHashCode(Spot s)
                {
                    unchecked
                    {
                        ulong h = (ulong)s.x * 0x9E3779B97F4A7C15UL ^ (ulong)s.y * 0xC2B2AE3D27D4EB4FUL ^ (ulong)s.z * 0x165667B19E3779F9UL;
                        return (int)(h ^ (h >> 32));
                    }
                }
            }
        }
    }

    sealed class Boxes
    {
        readonly double[] box;
        readonly int[] left, right, order;
        readonly int nodes;

        public Boxes(double[] b)
        {
            int n = b.Length / 6;
            order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            box = new double[Math.Max(1, 2 * n) * 6];
            left = new int[Math.Max(1, 2 * n)];
            right = new int[Math.Max(1, 2 * n)];
            if (n == 0) return;
            double[] mid = new double[n];
            Stack<int[]> work = new Stack<int[]>();
            work.Push(new[] { 0, n, nodes++ });
            while (work.Count > 0)
            {
                int[] w = work.Pop();
                int s = w[0], e = w[1], at = w[2] * 6;
                for (int k = 0; k < 3; k++) { box[at + k] = double.MaxValue; box[at + k + 3] = -double.MaxValue; }
                double[] lo = { double.MaxValue, double.MaxValue, double.MaxValue }, hi = { -double.MaxValue, -double.MaxValue, -double.MaxValue };
                for (int i = s; i < e; i++)
                {
                    int q = order[i] * 6;
                    for (int k = 0; k < 3; k++)
                    {
                        if (b[q + k] < box[at + k]) box[at + k] = b[q + k];
                        if (b[q + k + 3] > box[at + k + 3]) box[at + k + 3] = b[q + k + 3];
                        double c = b[q + k] + b[q + k + 3];
                        if (c < lo[k]) lo[k] = c;
                        if (c > hi[k]) hi[k] = c;
                    }
                }
                if (e - s == 1) { left[w[2]] = -1 - order[s]; continue; }
                int axis = hi[0] - lo[0] >= hi[1] - lo[1] && hi[0] - lo[0] >= hi[2] - lo[2] ? 0 : hi[1] - lo[1] >= hi[2] - lo[2] ? 1 : 2, m = (s + e) / 2;
                for (int i = s; i < e; i++) mid[i] = b[order[i] * 6 + axis] + b[order[i] * 6 + axis + 3];
                Select(mid, order, s, e - 1, m);
                left[w[2]] = nodes++;
                right[w[2]] = nodes++;
                work.Push(new[] { s, m, left[w[2]] });
                work.Push(new[] { m, e, right[w[2]] });
            }
        }

        static void Select(double[] key, int[] val, int lo, int hi, int k)
        {
            while (hi > lo)
            {
                double pivot = key[(lo + hi) >> 1];
                int i = lo, j = hi;
                while (i <= j)
                {
                    while (key[i] < pivot) i++;
                    while (key[j] > pivot) j--;
                    if (i <= j)
                    {
                        double t = key[i]; key[i] = key[j]; key[j] = t;
                        int v = val[i]; val[i] = val[j]; val[j] = v;
                        i++; j--;
                    }
                }
                if (k <= j) hi = j; else if (k >= i) lo = i; else return;
            }
        }

        public void Find(double x0, double y0, double z0, double x1, double y1, double z1, int[] stack, List<int> found)
        {
            if (nodes == 0) return;
            int top = 0;
            stack[top++] = 0;
            while (top > 0)
            {
                int n = stack[--top], q = n * 6;
                if (box[q] > x1 || box[q + 3] < x0 || box[q + 1] > y1 || box[q + 4] < y0 || box[q + 2] > z1 || box[q + 5] < z0) continue;
                if (left[n] < 0) { found.Add(-1 - left[n]); continue; }
                stack[top++] = left[n];
                stack[top++] = right[n];
            }
        }
    }

    sealed class Weave
    {
        const double Tie = 5e-6, Merge = 3e-5, Level = 2e-5;

        sealed class Side
        {
            public Surface S;
            public Vec3[] V, N, W;
            public int[] Es, Ee, El, Er, Fe;
            public bool[] Fd;
            public Boxes Tree;

            public Side(Surface s, bool normals)
            {
                S = s;
                V = s.V;
                int n = s.Count, m = 0;
                int[] t = s.T;
                Es = new int[3 * n]; Ee = new int[3 * n]; El = new int[3 * n]; Er = new int[3 * n];
                Fe = new int[3 * n];
                Fd = new bool[3 * n];
                Dictionary<long, int> open = new Dictionary<long, int>(3 * n, LongKeys.Mixed);
                Dictionary<long, Queue<int>> more = null;
                for (int i = 0; i < 3 * n; i++)
                {
                    int a = t[i], b = t[i % 3 == 2 ? i - 2 : i + 1], e;
                    long back = Surface.Key(b, a), here = Surface.Key(a, b);
                    if (open.TryGetValue(back, out e))
                    {
                        Queue<int> q;
                        if (more != null && more.TryGetValue(back, out q) && q.Count > 0) open[back] = q.Dequeue(); else open.Remove(back);
                        Er[e] = i / 3;
                        Fe[i] = e;
                        continue;
                    }
                    e = m++;
                    Es[e] = a; Ee[e] = b; El[e] = i / 3; Er[e] = -1;
                    Fe[i] = e;
                    Fd[i] = true;
                    if (open.ContainsKey(here))
                    {
                        if (more == null) more = new Dictionary<long, Queue<int>>(LongKeys.Mixed);
                        Queue<int> q;
                        if (!more.TryGetValue(here, out q)) more[here] = q = new Queue<int>();
                        q.Enqueue(e);
                    }
                    else open[here] = e;
                }
                Array.Resize(ref Es, m); Array.Resize(ref Ee, m); Array.Resize(ref El, m); Array.Resize(ref Er, m);
                if (!normals) return;
                N = new Vec3[V.Length];
                double[] q6 = new double[6 * V.Length];
                for (int i = 0; i < n; i++)
                {
                    Vec3 u = s.F[s.G[i]].N;
                    for (int k = 0; k < 3; k++)
                    {
                        int c = t[3 * i + k], at = 6 * c;
                        Vec3 v = (V[t[3 * i + (k + 1) % 3]] - V[c]).Normalized, w = (V[t[3 * i + (k + 2) % 3]] - V[c]).Normalized;
                        double g = Math.Acos(Math.Max(-1, Math.Min(1, v.Dot(w))));
                        N[c] = N[c] + u * g;
                        q6[at] += g * u.X * u.X; q6[at + 1] += g * u.X * u.Y; q6[at + 2] += g * u.X * u.Z;
                        q6[at + 3] += g * u.Y * u.Y; q6[at + 4] += g * u.Y * u.Z; q6[at + 5] += g * u.Z * u.Z;
                    }
                }
                for (int i = 0; i < N.Length; i++) N[i] = Outward(q6, 6 * i, N[i]);
                W = new Vec3[m];
                for (int e = 0; e < m; e++)
                {
                    Vec3 u = s.F[s.G[El[e]]].N, v = s.F[s.G[Er[e]]].N, w = u + v;
                    double l = w.Length;
                    W[e] = l < 1e-9 ? (Ee[e] < 0 ? u : (V[Ee[e]] - V[Es[e]]).Cross(u)) : w / l;
                }
            }

            static Vec3 Outward(double[] q, int at, Vec3 r)
            {
                double soft = 1e-7 * (q[at] + q[at + 3] + q[at + 5]);
                double a = q[at] + soft, b = q[at + 1], c = q[at + 2], d = q[at + 3] + soft, e = q[at + 4], f = q[at + 5] + soft;
                double x = d * f - e * e, y = c * e - b * f, z = b * e - c * d, det = a * x + b * y + c * z;
                if (!(Math.Abs(det) > 1e-300)) return r;
                Vec3 v = new Vec3(x * r.X + y * r.Y + z * r.Z, y * r.X + (a * f - c * c) * r.Y + (b * c - a * e) * r.Z, z * r.X + (b * c - a * e) * r.Y + (a * d - b * b) * r.Z) / det;
                double far = Math.Max(Math.Abs(v.X), Math.Max(Math.Abs(v.Y), Math.Abs(v.Z)));
                if (!(far > 0) || double.IsInfinity(far)) return r;
                v = v / far;
                return new Vec3(Math.Abs(v.X) < 1e-6 ? 0 : v.X, Math.Abs(v.Y) < 1e-6 ? 0 : v.Y, Math.Abs(v.Z) < 1e-6 ? 0 : v.Z);
            }

            public void Index()
            {
                int n = S.Count;
                double[] b = new double[6 * n];
                for (int i = 0; i < n; i++)
                {
                    Vec3 p = V[S.T[3 * i]], q = V[S.T[3 * i + 1]], r = V[S.T[3 * i + 2]];
                    b[6 * i] = Math.Min(p.X, Math.Min(q.X, r.X)) - 2 * Tie; b[6 * i + 3] = Math.Max(p.X, Math.Max(q.X, r.X)) + 2 * Tie;
                    b[6 * i + 1] = Math.Min(p.Y, Math.Min(q.Y, r.Y)) - 2 * Tie; b[6 * i + 4] = Math.Max(p.Y, Math.Max(q.Y, r.Y)) + 2 * Tie;
                    b[6 * i + 2] = Math.Min(p.Z, Math.Min(q.Z, r.Z)) - 2 * Tie; b[6 * i + 5] = Math.Max(p.Z, Math.Max(q.Z, r.Z)) + 2 * Tie;
                }
                Tree = new Boxes(b);
            }
        }

        struct Hit
        {
            public int Edge, Face, X;
            public Vec3 At;
        }

        readonly Side P, Q;
        readonly double grow;

        Weave(Surface p, Surface q, int op)
        {
            grow = op == 0 ? 1 : -1;
            P = new Side(p, true);
            Q = new Side(q, false);
        }

        static bool Below(double p, double q, double dir)
        {
            double d = p - q;
            return d > Tie ? false : d < -Tie || dir < -1e-9;
        }

        double Lift(Vec3 s, Vec3 t, Vec3 way)
        {
            double dx = t.X - s.X, dy = t.Y - s.Y, l = Math.Sqrt(dx * dx + dy * dy);
            if (l <= 0) return grow * way.Y;
            return (dx < 0 ? -grow : grow) * (dx * way.Y - dy * way.X) / l;
        }

        static void Along(Vec3 l, Vec3 r, double x, out double y, out double z)
        {
            double dx = r.X - l.X, dl = x - l.X, dr = x - r.X;
            if (Math.Abs(dl) < Math.Abs(dr))
            {
                double t = dl / dx;
                if (!(t > 0)) t = 0; else if (t > 1) t = 1;
                y = l.Y + (r.Y - l.Y) * t; z = l.Z + (r.Z - l.Z) * t;
            }
            else
            {
                double t = dr / dx;
                if (!(t < 0)) t = 0; else if (t < -1) t = -1;
                y = r.Y + (r.Y - l.Y) * t; z = r.Z + (r.Z - l.Z) * t;
            }
        }

        static void Cross(Vec3 pl, Vec3 pr, Vec3 ql, Vec3 qr, out double x, out double y, out double z, out double w)
        {
            double dl = ql.Y - pl.Y, dr = qr.Y - pr.Y;
            bool useL = Math.Abs(dl) < Math.Abs(dr);
            double t = (useL ? dl : dr) / (dl - dr);
            if (useL) { if (!(t > 0)) t = 0; else if (t > 1) t = 1; }
            else { if (!(t < 0)) t = 0; else if (t < -1) t = -1; }
            double py = pr.Y - pl.Y, qy = qr.Y - ql.Y;
            bool useP = Math.Abs(py) < Math.Abs(qy);
            x = t * (pr.X - pl.X) + (useL ? pl.X : pr.X);
            y = t * (useP ? py : qy) + (useL ? (useP ? pl.Y : ql.Y) : (useP ? pr.Y : qr.Y));
            z = t * (pr.Z - pl.Z) + (useL ? pl.Z : pr.Z);
            w = t * (qr.Z - ql.Z) + (useL ? ql.Z : qr.Z);
        }

        int PointEdge(int p, int e, out bool over, out double y, out double z)
        {
            Vec3 a = P.V[p], s = Q.V[Q.Es[e]], t = Q.V[Q.Ee[e]];
            double dir = grow * P.N[p].X;
            int r = (Below(a.X, t.X, dir) ? 1 : 0) - (Below(a.X, s.X, dir) ? 1 : 0);
            over = r != 0;
            y = z = 0;
            if (r == 0) return 0;
            Along(s, t, a.X, out y, out z);
            return Below(a.Y, y, Lift(s, t, P.N[p])) ? r : 0;
        }

        int EdgePoint(int q, int e, out bool over, out double y, out double z)
        {
            int i = P.Es[e], j = P.Ee[e];
            Vec3 a = Q.V[q], s = P.V[i], t = P.V[j];
            int r = (Below(s.X, a.X, grow * P.N[i].X) ? 1 : 0) - (Below(t.X, a.X, grow * P.N[j].X) ? 1 : 0);
            over = r != 0;
            y = z = 0;
            if (r == 0) return 0;
            Along(s, t, a.X, out y, out z);
            return Below(y, a.Y, Lift(s, t, P.W[e])) ? r : 0;
        }

        int EdgeEdge(int p, int q, out bool met, out Vec3 at, out double w)
        {
            int s = 0, k = 0;
            met = false;
            bool side = false;
            Vec3 pl = new Vec3(), pr = pl, ql = pl, qr = pl;
            at = pl;
            w = 0;
            for (int i = 0; i < 2; i++)
            {
                int v = i == 0 ? P.Es[p] : P.Ee[p];
                bool over;
                double y, z;
                int r = PointEdge(v, q, out over, out y, out z);
                if (!over) continue;
                s += i == 0 ? -r : r;
                if (k < 2 && (k == 0 || (r != 0) != side))
                {
                    side = r != 0;
                    Vec3 a = P.V[v], b = new Vec3(a.X, y, z);
                    if (k++ == 0) { pl = a; ql = b; } else { pr = a; qr = b; }
                }
            }
            for (int i = 0; i < 2; i++)
            {
                int v = i == 0 ? Q.Es[q] : Q.Ee[q];
                bool over;
                double y, z;
                int r = EdgePoint(v, p, out over, out y, out z);
                if (!over) continue;
                s += i == 0 ? -r : r;
                if (k < 2 && (k == 0 || (r != 0) != side))
                {
                    side = r != 0;
                    Vec3 b = Q.V[v], a = new Vec3(b.X, y, z);
                    if (k++ == 0) { pl = a; ql = b; } else { pr = a; qr = b; }
                }
            }
            if (s == 0) return 0;
            if (k < 2) { pr = pl; qr = ql; }
            met = true;
            double cx, cy, cz;
            Cross(pl, pr, ql, qr, out cx, out cy, out cz, out w);
            at = new Vec3(cx, cy, cz);
            Vec3 c = (P.V[P.Ee[p]] - P.V[P.Es[p]]).Cross(Q.V[Q.Ee[q]] - Q.V[Q.Es[q]]);
            double l = c.Length;
            return Below(cz, w, l > 0 ? (c.Z > 0 ? grow : -grow) * c.Dot(P.W[p]) / l : 0) ? s : 0;
        }

        int PointFace(int p, int f, out bool over, out double z)
        {
            int s = 0, k = 0;
            bool side = false;
            Vec3 l = new Vec3(), r = l;
            for (int i = 0; i < 3; i++)
            {
                bool o;
                double y, h;
                int e = Q.Fe[3 * f + i], q = PointEdge(p, e, out o, out y, out h);
                if (!o) continue;
                s += Q.Fd[3 * f + i] ? -q : q;
                if (k < 2 && (k == 0 || (q != 0) != side)) { side = q != 0; if (k++ == 0) l = new Vec3(y, h, 0); else r = new Vec3(y, h, 0); }
            }
            z = 0;
            over = s != 0;
            if (!over) return 0;
            if (k < 2) r = l;
            double none;
            Vec3 a = P.V[p];
            Along(l, r, a.Y, out z, out none);
            Vec3 m = Q.S.F[Q.S.G[f]].N;
            return Below(a.Z, z, (m.Z > 0 ? grow : -grow) * m.Dot(P.N[p])) ? s : 0;
        }

        int FacePoint(int q, int f, out bool over, out double z)
        {
            int s = 0, k = 0;
            bool side = false;
            Vec3 l = new Vec3(), r = l, a = Q.V[q];
            for (int i = 0; i < 3; i++)
            {
                int e = P.Fe[3 * f + i];
                bool o;
                double y, h;
                int c = EdgePoint(q, e, out o, out y, out h);
                if (!o) continue;
                s += P.Fd[3 * f + i] ? c : -c;
                if (k < 2 && (k == 0 || (c != 0) != side)) { side = c != 0; if (k++ == 0) l = new Vec3(y, h, 0); else r = new Vec3(y, h, 0); }
            }
            z = 0;
            over = s != 0;
            if (!over) return 0;
            if (k < 2) r = l;
            double none;
            Along(l, r, a.Y, out z, out none);
            return Below(z, a.Z, P.S.F[P.S.G[f]].N.Z > 0 ? grow : -grow) ? s : 0;
        }

        int EdgeFace(bool forward, int e, int f, out Vec3 at)
        {
            Side a = forward ? P : Q, b = forward ? Q : P;
            int x = 0, k = 0;
            bool side = false;
            Vec3 l0 = new Vec3(), l1 = l0, r0 = l0, r1 = l0;
            at = l0;
            for (int i = 0; i < 2; i++)
            {
                int v = i == 0 ? a.Es[e] : a.Ee[e];
                bool over;
                double z;
                int s = forward ? PointFace(v, f, out over, out z) : FacePoint(v, f, out over, out z);
                if (!over) continue;
                x += (i == 0) == forward ? s : -s;
                if (k < 2 && (k == 0 || (s != 0) != side))
                {
                    side = s != 0;
                    Vec3 c = a.V[v], u = new Vec3(c.X, c.Z, c.Y), w = new Vec3(c.X, z, c.Y);
                    if (k++ == 0) { l0 = u; l1 = w; } else { r0 = u; r1 = w; }
                }
            }
            for (int i = 0; i < 3; i++)
            {
                int g = b.Fe[3 * f + i];
                Vec3 c;
                double w;
                bool over;
                int s = forward ? EdgeEdge(e, g, out over, out c, out w) : EdgeEdge(g, e, out over, out c, out w);
                if (!over) continue;
                x -= b.Fd[3 * f + i] ? s : -s;
                if (k < 2 && (k == 0 || (s != 0) != side))
                {
                    side = s != 0;
                    Vec3 u = new Vec3(c.X, forward ? c.Z : w, c.Y), v = new Vec3(c.X, forward ? w : c.Z, c.Y);
                    if (k++ == 0) { l0 = u; l1 = v; } else { r0 = u; r1 = v; }
                }
            }
            if (x == 0) return 0;
            if (k < 2) { r0 = l0; r1 = l1; }
            double px, py, pz, none;
            Cross(l0, r0, l1, r1, out px, out py, out pz, out none);
            at = new Vec3(px, pz, py);
            return x;
        }

        int[] join, code;

        List<Hit> Hits(bool forward)
        {
            Side a = forward ? P : Q, b = forward ? Q : P;
            Box3 reach = b.S.Bounds;
            Vec3 lo = reach.Min - new Vec3(2 * Tie, 2 * Tie, 2 * Tie), hi = reach.Max + new Vec3(2 * Tie, 2 * Tie, 2 * Tie);
            int edges = a.Es.Length, offA = forward ? 0 : P.S.F.Length, offB = forward ? P.S.F.Length : 0;
            int parts = edges < 4000 ? 1 : Math.Max(1, Math.Min(32, Environment.ProcessorCount * 4));
            List<Hit>[] got = new List<Hit>[parts];
            List<long>[] same = new List<long>[parts];
            Action<int> work = delegate(int part)
            {
                List<Hit> mine = new List<Hit>();
                List<long> twins = new List<long>();
                List<int> near = new List<int>();
                int[] stack = new int[256];
                int from = (int)((long)edges * part / parts), to = (int)((long)edges * (part + 1) / parts);
                for (int e = from; e < to; e++)
                {
                    Vec3 s = a.V[a.Es[e]], t = a.V[a.Ee[e]];
                    double x0 = Math.Min(s.X, t.X), x1 = Math.Max(s.X, t.X), y0 = Math.Min(s.Y, t.Y), y1 = Math.Max(s.Y, t.Y), z0 = Math.Min(s.Z, t.Z), z1 = Math.Max(s.Z, t.Z);
                    if (x0 > hi.X || x1 < lo.X || y0 > hi.Y || y1 < lo.Y || z0 > hi.Z || z1 < lo.Z) continue;
                    near.Clear();
                    b.Tree.Find(x0, y0, z0, x1, y1, z1, stack, near);
                    if (near.Count == 0) continue;
                    near.Sort();
                    int gl = a.S.G[a.El[e]], gr = a.S.G[a.Er[e]];
                    foreach (int f in near)
                    {
                        Vec3 at;
                        int x = EdgeFace(forward, e, f, out at);
                        if (x != 0) mine.Add(new Hit { Edge = e, Face = f, X = x, At = at });
                        int gf = b.S.G[f];
                        if (Twin(a.S.F[gl], b.S.F[gf], s, t, b, f)) twins.Add(Surface.Key(offA + gl, offB + gf));
                        if (gr != gl && Twin(a.S.F[gr], b.S.F[gf], s, t, b, f)) twins.Add(Surface.Key(offA + gr, offB + gf));
                    }
                }
                got[part] = mine;
                same[part] = twins;
            };
            if (parts == 1) work(0); else Parallel.For(0, parts, work);
            List<Hit> all = got[0];
            for (int i = 1; i < parts; i++) all.AddRange(got[i]);
            foreach (List<long> l in same)
                foreach (long k in l)
                {
                    int u = Surface.Root(join, (int)(k >> 32)), v = Surface.Root(join, (int)(k & 0xffffffffL));
                    if (u != v) { if (u < v) join[v] = u; else join[u] = v; }
                }
            return all;
        }

        static bool Twin(Facet a, Facet b, Vec3 s, Vec3 t, Side side, int f)
        {
            if (Math.Abs(a.N.Dot(b.N)) < 1 - 1e-9 || a.Color != b.Color || a.Part != b.Part) return false;
            if (Math.Abs(b.N.Dot(s) - b.W) > Level || Math.Abs(b.N.Dot(t) - b.W) > Level) return false;
            for (int k = 0; k < 3; k++) if (Math.Abs(a.N.Dot(side.V[side.S.T[3 * f + k]]) - a.W) > Level) return false;
            return true;
        }

        int[] Winding(bool forward, List<Hit> hits)
        {
            Side a = forward ? P : Q, b = forward ? Q : P;
            int n = a.V.Length, m = a.Es.Length;
            int[] drop = new int[m], start = new int[n + 1], adj = new int[2 * m], w = new int[n];
            foreach (Hit h in hits) drop[h.Edge] += h.X;
            for (int e = 0; e < m; e++) { start[a.Es[e] + 1]++; start[a.Ee[e] + 1]++; }
            for (int i = 0; i < n; i++) start[i + 1] += start[i];
            int[] fill = new int[n];
            for (int e = 0; e < m; e++) { int s = a.Es[e], t = a.Ee[e]; adj[start[s] + fill[s]++] = e; adj[start[t] + fill[t]++] = e; }
            bool[] done = new bool[n];
            int[] stack = new int[n];
            List<int> near = new List<int>();
            int[] walk = new int[256];
            for (int seed = 0; seed < n; seed++)
            {
                if (done[seed] || start[seed + 1] == start[seed]) continue;
                Vec3 p = a.V[seed];
                near.Clear();
                b.Tree.Find(p.X, p.Y, -double.MaxValue, p.X, p.Y, double.MaxValue, walk, near);
                int sum = 0;
                foreach (int f in near)
                {
                    bool over;
                    double z;
                    sum += forward ? PointFace(seed, f, out over, out z) : -FacePoint(seed, f, out over, out z);
                }
                w[seed] = sum;
                done[seed] = true;
                int top = 0;
                stack[top++] = seed;
                while (top > 0)
                {
                    int v = stack[--top];
                    for (int i = start[v]; i < start[v + 1]; i++)
                    {
                        int e = adj[i], o = a.Es[e] == v ? a.Ee[e] : a.Es[e];
                        if (done[o]) continue;
                        w[o] = a.Es[e] == v ? w[v] - drop[e] : w[v] + drop[e];
                        done[o] = true;
                        stack[top++] = o;
                    }
                }
            }
            return w;
        }

        struct End
        {
            public double T;
            public int V, Order;
            public bool Start;
        }

        readonly List<Vec3> verts = new List<Vec3>();
        readonly List<int> owner = new List<int>(), first = new List<int>(), second = new List<int>();
        bool[] touched;
        readonly HashSet<int> joined = new HashSet<int>();

        void Emit(int group, int a, int b) { owner.Add(group); first.Add(a); second.Add(b); }

        static int ByPlace(End a, End b) { int c = a.T.CompareTo(b.T); return c != 0 ? c : a.Order.CompareTo(b.Order); }

        void Pair(List<End> ends, int left, int right)
        {
            if (left == right) return;
            List<End> s = new List<End>(), e = new List<End>();
            foreach (End x in ends) (x.Start ? s : e).Add(x);
            if (s.Count > 1) { s.Sort(ByPlace); e.Sort(ByPlace); }
            for (int i = 0; i < s.Count && i < e.Count; i++) { Emit(left, s[i].V, e[i].V); Emit(right, e[i].V, s[i].V); }
            touched[left] = touched[right] = true;
        }

        Vec3 Exact(Vec3 v, Facet f)
        {
            if (Math.Abs(f.N.X) > 1 - 1e-15) v.X = f.N.X > 0 ? f.W : -f.W;
            else if (Math.Abs(f.N.Y) > 1 - 1e-15) v.Y = f.N.Y > 0 ? f.W : -f.W;
            else if (Math.Abs(f.N.Z) > 1 - 1e-15) v.Z = f.N.Z > 0 ? f.W : -f.W;
            return v;
        }

        int[] Place(Side a, Side b, List<Hit> hits, int c3)
        {
            int[] ids = new int[hits.Count];
            for (int i = 0; i < ids.Length; i++)
            {
                Hit h = hits[i];
                ids[i] = verts.Count;
                Vec3 v = Exact(Exact(Exact(h.At, b.S.F[b.S.G[h.Face]]), a.S.F[a.S.G[a.El[h.Edge]]]), a.S.F[a.S.G[a.Er[h.Edge]]]);
                if ((v - h.At).Length > Level) v = h.At;
                for (int k = Math.Abs(c3 * h.X); k > 0; k--) verts.Add(v);
            }
            return ids;
        }

        int[] Carry(Side a, int[] keep)
        {
            int[] to = new int[keep.Length];
            for (int i = 0; i < keep.Length; i++) { to[i] = verts.Count; for (int k = Math.Abs(keep[i]); k > 0; k--) verts.Add(a.V[i]); }
            return to;
        }

        void OldEdges(Side a, List<Hit> hits, int[] ids, int[] keep, int[] to, int c3, int off)
        {
            int at = 0;
            List<End> ends = new List<End>();
            for (int e = 0; e < a.Es.Length; e++)
            {
                int s = a.Es[e], t = a.Ee[e], left = code[off + a.S.G[a.El[e]]], right = code[off + a.S.G[a.Er[e]]];
                if (at >= hits.Count || hits[at].Edge != e)
                {
                    int i = keep[s];
                    if (i == 0 || left == right) continue;
                    for (int k = Math.Abs(i) - 1; k >= 0; k--)
                    {
                        int u = to[s] + k, v = to[t] + k;
                        if (i > 0) { Emit(left, u, v); Emit(right, v, u); } else { Emit(left, v, u); Emit(right, u, v); }
                    }
                    continue;
                }
                ends.Clear();
                Vec3 way = a.V[t] - a.V[s];
                for (; at < hits.Count && hits[at].Edge == e; at++)
                {
                    int i = c3 * hits[at].X;
                    for (int k = Math.Abs(i) - 1; k >= 0; k--) ends.Add(new End { V = ids[at] + k, Start = i < 0, T = verts[ids[at]].Dot(way), Order = at });
                }
                for (int k = Math.Abs(keep[s]) - 1; k >= 0; k--) ends.Add(new End { V = to[s] + k, Start = keep[s] > 0, T = a.V[s].Dot(way), Order = int.MaxValue });
                for (int k = Math.Abs(keep[t]) - 1; k >= 0; k--) ends.Add(new End { V = to[t] + k, Start = keep[t] < 0, T = a.V[t].Dot(way), Order = int.MaxValue });
                Pair(ends, left, right);
            }
        }

        static void Meet(Dictionary<long, List<End>> seams, long key, int vert, int copies, bool start, int order)
        {
            List<End> l;
            if (!seams.TryGetValue(key, out l)) seams[key] = l = new List<End>(2);
            for (int k = 0; k < copies; k++) l.Add(new End { V = vert + k, Start = start, Order = order });
        }

        Surface Build(int op)
        {
            int np = P.S.F.Length, nq = Q.S.F.Length;
            join = new int[np + nq];
            for (int i = 0; i < join.Length; i++) join[i] = i;
            touched = new bool[2 * (np + nq)];
            P.Index();
            Q.Index();
            List<Hit> pq = Hits(true), qp = Hits(false);
            int[] wp = Winding(true, pq), wq = Winding(false, qp);
            int c1 = op == 2 ? 0 : 1, c2 = op == 0 ? 1 : 0, c3 = op == 2 ? 1 : -1;
            for (int i = 0; i < wp.Length; i++) wp[i] = c1 + c3 * wp[i];
            for (int i = 0; i < wq.Length; i++) wq[i] = c2 + c3 * wq[i];
            int[] tp = Carry(P, wp), tq = Carry(Q, wq);
            int old = verts.Count;
            int[] ip = Place(P, Q, pq, c3), iq = Place(Q, P, qp, c3);
            code = new int[join.Length];
            for (int i = 0; i < join.Length; i++)
            {
                int r = Surface.Root(join, i);
                bool flip = (i < np ? P.S.F[i] : Q.S.F[i - np]).N.Dot((r < np ? P.S.F[r] : Q.S.F[r - np]).N) < 0;
                if (op == 1 && i >= np) flip = !flip;
                code[i] = 2 * r + (flip ? 1 : 0);
                if (r != i) joined.Add(r);
            }
            foreach (int r in joined) touched[2 * r] = touched[2 * r + 1] = true;
            OldEdges(P, pq, ip, wp, tp, c3, 0);
            OldEdges(Q, qp, iq, wq, tq, c3, np);
            Dictionary<long, List<End>> seams = new Dictionary<long, List<End>>(LongKeys.Mixed);
            for (int i = 0; i < pq.Count; i++)
            {
                Hit h = pq[i];
                bool d = c3 * h.X < 0;
                Meet(seams, Surface.Key(P.Er[h.Edge], h.Face), ip[i], Math.Abs(h.X), d, i);
                Meet(seams, Surface.Key(P.El[h.Edge], h.Face), ip[i], Math.Abs(h.X), !d, i);
            }
            for (int i = 0; i < qp.Count; i++)
            {
                Hit h = qp[i];
                bool d = c3 * h.X < 0;
                Meet(seams, Surface.Key(h.Face, Q.Er[h.Edge]), iq[i], Math.Abs(h.X), !d, pq.Count + i);
                Meet(seams, Surface.Key(h.Face, Q.El[h.Edge]), iq[i], Math.Abs(h.X), d, pq.Count + i);
            }
            foreach (KeyValuePair<long, List<End>> s in seams)
            {
                List<End> l = s.Value;
                if (l.Count > 2)
                {
                    Vec3 lo = verts[l[0].V], hi = lo;
                    foreach (End e in l) { lo = Vec3.Min(lo, verts[e.V]); hi = Vec3.Max(hi, verts[e.V]); }
                    Vec3 z = hi - lo;
                    int axis = z.X > z.Y && z.X > z.Z ? 0 : z.Y > z.Z ? 1 : 2;
                    for (int i = 0; i < l.Count; i++) { End e = l[i]; Vec3 v = verts[e.V]; e.T = axis == 0 ? v.X : axis == 1 ? v.Y : v.Z; l[i] = e; }
                }
                Pair(l, code[P.S.G[(int)(s.Key >> 32)]], code[np + Q.S.G[(int)(s.Key & 0xffffffffL)]]);
            }
            return Finish(old, wp, tp, wq, tq);
        }

        Surface Finish(int old, int[] wp, int[] tp, int[] wq, int[] tq)
        {
            int np = P.S.F.Length, groups = touched.Length, n = verts.Count;
            int[] same = new int[n];
            for (int i = 0; i < n; i++) same[i] = i;
            bool[] moved = new bool[n];
            for (int i = 0; i < owner.Count; i++)
            {
                int a = Surface.Root(same, first[i]), b = Surface.Root(same, second[i]);
                if (a == b) continue;
                Vec3 d = verts[a] - verts[b];
                if (d.Dot(d) > Merge * Merge) continue;
                if (a < b) same[b] = a; else same[a] = b;
            }
            Weld(same);
            for (int i = 0; i < n; i++) { int r = Surface.Root(same, i); if (r != i) moved[i] = moved[r] = true; }
            bool[] shifted = new bool[groups];
            for (int i = 0; i < owner.Count; i++) if (moved[first[i]] || moved[second[i]]) shifted[owner[i]] = true;
            int[] start = new int[groups + 1];
            for (int i = 0; i < owner.Count; i++) start[owner[i] + 1]++;
            for (int i = 0; i < groups; i++) start[i + 1] += start[i];
            int[] fill = new int[groups], ea = new int[owner.Count], eb = new int[owner.Count], size = new int[groups];
            for (int i = 0; i < owner.Count; i++)
            {
                int g = owner[i], at = start[g] + fill[g]++;
                ea[at] = Surface.Root(same, first[i]);
                eb[at] = Surface.Root(same, second[i]);
            }
            for (int g = 0; g < groups; g++) size[g] = Net(ea, eb, start[g], start[g + 1]);
            Region region = new Region(verts);
            foreach (int r in joined)
            {
                int u = 2 * r, d = u + 1;
                if (size[u] == 0 || size[d] == 0 || !region.Covers((r < np ? P.S.F[r] : Q.S.F[r - np]).N, ea, eb, start[u], size[u], start[d], size[d])) continue;
                int m = size[u];
                for (int i = 0; i < size[d]; i++) { ea[start[u] + m] = ea[start[d] + i]; eb[start[u] + m] = eb[start[d] + i]; m++; }
                size[u] = Net(ea, eb, start[u], start[u] + m);
                size[d] = 0;
            }
            for (int round = 0; round < 6 && Split(ref ea, ref eb, start, size); round++) { }
            int[] n1 = new int[n], n2 = new int[n];
            for (int i = 0; i < n; i++) n1[i] = n2[i] = -1;
            for (int g = 0; g < groups; g++)
                for (int i = start[g]; i < start[g] + size[g]; i++) { Next(n1, n2, ea[i], eb[i]); Next(n1, n2, eb[i], ea[i]); }
            bool[] gone = Straight(n1, n2);
            List<int> tris = new List<int>(), kinds = new List<int>();
            List<Facet> facets = new List<Facet>();
            List<int> up = new List<int>(), down = new List<int>();
            bool[] again = new bool[groups];
            for (int g = 0; g < groups; g++)
            {
                bool redo = touched[g] || shifted[g];
                int s = start[g], m = size[g];
                for (int i = s; i < s + m && !redo; i++) if (gone[ea[i]] || moved[ea[i]]) redo = true;
                again[g] = redo;
                if (!redo) continue;
                m = Skip(ea, eb, s, m, gone, n1, n2);
                if (m < 3) continue;
                up.Clear();
                down.Clear();
                Facet f = g / 2 < np ? P.S.F[g / 2] : Q.S.F[g / 2 - np];
                region.Fill(f.N, ea, eb, s, s + m, up, down);
                if (up.Count + down.Count > 6 && (region.Rough || (up.Count > 0 && down.Count > 0))) Cancel(up, down);
                if (up.Count > 0) { foreach (int v in up) tris.Add(v); for (int i = 0; i < up.Count; i += 3) kinds.Add(facets.Count); facets.Add(f); }
                if (down.Count > 0) { foreach (int v in down) tris.Add(v); for (int i = 0; i < down.Count; i += 3) kinds.Add(facets.Count); facets.Add(f.Flipped()); }
            }
            Plain(P, wp, tp, code, 0, again, tris, kinds, facets);
            Plain(Q, wq, tq, code, np, again, tris, kinds, facets);
            int[] to = new int[n];
            List<Vec3> v2 = new List<Vec3>();
            int[] t2 = tris.ToArray();
            for (int i = 0; i < t2.Length; i++)
            {
                int v = t2[i];
                if (to[v] == 0) { v2.Add(verts[v]); to[v] = v2.Count; }
                t2[i] = to[v] - 1;
            }
            return new Surface { V = v2.ToArray(), T = t2, G = kinds.ToArray(), F = facets.ToArray() };
        }

        void Weld(int[] same)
        {
            int n = verts.Count;
            bool[] near = new bool[n];
            for (int i = 0; i < owner.Count; i++) if (touched[owner[i]]) near[Surface.Root(same, first[i])] = near[Surface.Root(same, second[i])] = true;
            const double cell = 2 * Merge;
            Dictionary<long, int> head = new Dictionary<long, int>(LongKeys.Mixed);
            int[] next = new int[n];
            for (int v = 0; v < n; v++)
            {
                if (!near[v]) continue;
                Vec3 p = verts[v];
                double fx = p.X / cell, fy = p.Y / cell, fz = p.Z / cell;
                long cx = (long)Math.Floor(fx), cy = (long)Math.Floor(fy), cz = (long)Math.Floor(fz);
                int dx = fx - cx < 0.5 ? -1 : 1, dy = fy - cy < 0.5 ? -1 : 1, dz = fz - cz < 0.5 ? -1 : 1, o;
                for (int k = 0; k < 8; k++)
                    if (head.TryGetValue(Cell(cx + ((k & 1) != 0 ? dx : 0), cy + ((k & 2) != 0 ? dy : 0), cz + ((k & 4) != 0 ? dz : 0)), out o))
                        for (o--; o >= 0; o = next[o] - 1)
                        {
                            Vec3 d = verts[o] - p;
                            if (d.Dot(d) > Merge * Merge) continue;
                            int a = Surface.Root(same, o), b = Surface.Root(same, v);
                            if (a < b) same[b] = a; else if (b < a) same[a] = b;
                        }
                long here = Cell(cx, cy, cz);
                next[v] = head.TryGetValue(here, out o) ? o : 0;
                head[here] = v + 1;
            }
        }

        static long Cell(long x, long y, long z) { return (x * 73856093L) ^ (y * 19349663L) ^ (z * 83492791L); }

        bool Split(ref int[] ea, ref int[] eb, int[] start, int[] size)
        {
            Dictionary<long, List<int>> cuts = null;
            List<int> here = new List<int>();
            Dictionary<int, int> seen = new Dictionary<int, int>();
            for (int g = 0; g < size.Length; g++)
            {
                int s = start[g], m = size[g];
                if (!touched[g] || m < 3) continue;
                here.Clear();
                seen.Clear();
                for (int i = s; i < s + m; i++) { if (!seen.ContainsKey(ea[i])) { seen[ea[i]] = 1; here.Add(ea[i]); } }
                if (m <= 48)
                {
                    for (int i = s; i < s + m; i++) foreach (int v in here) On(ea[i], eb[i], v, ref cuts);
                    continue;
                }
                Vec3 lo = verts[here[0]], hi = lo;
                foreach (int v in here) { lo = Vec3.Min(lo, verts[v]); hi = Vec3.Max(hi, verts[v]); }
                Vec3 z = hi - lo;
                int thin = z.X <= z.Y && z.X <= z.Z ? 0 : z.Y <= z.Z ? 1 : 2, a1 = thin == 0 ? 1 : 0, a2 = thin == 2 ? 1 : 2;
                int cells = Math.Max(1, Math.Min(512, (int)Math.Sqrt(here.Count)));
                double u0 = Part(lo, a1), v0 = Part(lo, a2), su = cells / Math.Max(1e-9, Part(z, a1)) * 0.999999, sv = cells / Math.Max(1e-9, Part(z, a2)) * 0.999999;
                List<int>[] grid = new List<int>[cells * cells];
                foreach (int v in here)
                {
                    int c = (int)((Part(verts[v], a2) - v0) * sv) * cells + (int)((Part(verts[v], a1) - u0) * su);
                    if (grid[c] == null) grid[c] = new List<int>();
                    grid[c].Add(v);
                }
                for (int i = s; i < s + m; i++)
                {
                    double pu = (Part(verts[ea[i]], a1) - u0) * su, pv = (Part(verts[ea[i]], a2) - v0) * sv, qu = (Part(verts[eb[i]], a1) - u0) * su, qv = (Part(verts[eb[i]], a2) - v0) * sv;
                    int r0 = Math.Max(0, (int)Math.Floor(Math.Min(pv, qv) - 0.01)), r1 = Math.Min(cells - 1, (int)Math.Floor(Math.Max(pv, qv) + 0.01));
                    for (int r = r0; r <= r1; r++)
                    {
                        double lu = pu, hu = qu;
                        if (Math.Abs(qv - pv) > 1e-9)
                        {
                            double t0 = Math.Max(0, Math.Min(1, (r - 0.01 - pv) / (qv - pv))), t1 = Math.Max(0, Math.Min(1, (r + 1.01 - pv) / (qv - pv)));
                            lu = pu + (qu - pu) * t0; hu = pu + (qu - pu) * t1;
                        }
                        int c0 = Math.Max(0, (int)Math.Floor(Math.Min(lu, hu) - 0.01)), c1 = Math.Min(cells - 1, (int)Math.Floor(Math.Max(lu, hu) + 0.01));
                        for (int c = c0; c <= c1; c++) if (grid[r * cells + c] != null) foreach (int v in grid[r * cells + c]) On(ea[i], eb[i], v, ref cuts);
                    }
                }
            }
            if (cuts == null) return false;
            List<int> na = new List<int>(ea.Length + 64), nb = new List<int>(ea.Length + 64);
            for (int g = 0; g < size.Length; g++)
            {
                int at = na.Count;
                bool hit = false;
                for (int i = start[g]; i < start[g] + size[g]; i++)
                {
                    int a = ea[i], b = eb[i];
                    List<int> l;
                    if (!cuts.TryGetValue(a < b ? Surface.Key(a, b) : Surface.Key(b, a), out l)) { na.Add(a); nb.Add(b); continue; }
                    hit = true;
                    Vec3 d = verts[b] - verts[a], o = verts[a];
                    List<int> order = new List<int>(l);
                    order.Sort(delegate(int p, int q) { return (verts[p] - o).Dot(d).CompareTo((verts[q] - o).Dot(d)); });
                    int prev = a;
                    foreach (int v in order) { na.Add(prev); nb.Add(v); prev = v; }
                    na.Add(prev); nb.Add(b);
                }
                start[g] = at;
                size[g] = na.Count - at;
                if (hit) touched[g] = true;
            }
            start[size.Length] = na.Count;
            ea = na.ToArray();
            eb = nb.ToArray();
            for (int g = 0; g < size.Length; g++) if (touched[g]) size[g] = Net(ea, eb, start[g], start[g] + size[g]);
            return true;
        }

        static double Part(Vec3 v, int axis) { return axis == 0 ? v.X : axis == 1 ? v.Y : v.Z; }

        void On(int a, int b, int v, ref Dictionary<long, List<int>> cuts)
        {
            if (v == a || v == b) return;
            Vec3 p = verts[a], d = verts[b] - p, q = verts[v] - p;
            double l = d.Dot(d), t = q.Dot(d);
            if (t <= 0 || t >= l) return;
            Vec3 off = q - d * (t / l);
            if (off.Dot(off) > 1e-10) return;
            if (cuts == null) cuts = new Dictionary<long, List<int>>(LongKeys.Mixed);
            long key = a < b ? Surface.Key(a, b) : Surface.Key(b, a);
            List<int> list;
            if (!cuts.TryGetValue(key, out list)) cuts[key] = list = new List<int>();
            if (!list.Contains(v)) list.Add(v);
        }

        static void Cancel(List<int> up, List<int> down)
        {
            Dictionary<string, List<int[]>> seen = new Dictionary<string, List<int[]>>();
            foreach (List<int> l in new[] { up, down })
                for (int i = 0; i < l.Count; i += 3)
                {
                    int a = l[i], b = l[i + 1], c = l[i + 2], lo = Math.Min(a, Math.Min(b, c)), hi = Math.Max(a, Math.Max(b, c)), mid = a + b + c - lo - hi;
                    int way = (a == lo && b == mid) || (b == lo && c == mid) || (c == lo && a == mid) ? 1 : -1;
                    string key = lo + "," + mid + "," + hi;
                    List<int[]> had;
                    if (!seen.TryGetValue(key, out had)) seen[key] = had = new List<int[]>();
                    int twin = had.FindIndex(delegate(int[] o) { return o[0] == -way; });
                    if (twin < 0) { had.Add(new[] { way, l == up ? 0 : 1, i }); continue; }
                    int[] t = had[twin];
                    had.RemoveAt(twin);
                    (t[1] == 0 ? up : down)[t[2]] = -1;
                    l[i] = -1;
                }
            foreach (List<int> l in new[] { up, down }) for (int i = l.Count - 3; i >= 0; i -= 3) if (l[i] < 0) l.RemoveRange(i, 3);
        }

        static void Plain(Side a, int[] keep, int[] to, int[] code, int off, bool[] again, List<int> tris, List<int> kinds, List<Facet> facets)
        {
            int[] up = new int[a.S.F.Length], down = new int[a.S.F.Length];
            for (int i = 0; i < a.S.Count; i++)
            {
                int g = a.S.G[i];
                if (again[code[off + g]]) continue;
                int x = a.S.T[3 * i], y = a.S.T[3 * i + 1], z = a.S.T[3 * i + 2], w = keep[x];
                if (w == 0) continue;
                int[] which = w > 0 ? up : down;
                if (which[g] == 0) { facets.Add(w > 0 ? a.S.F[g] : a.S.F[g].Flipped()); which[g] = facets.Count; }
                for (int k = Math.Abs(w) - 1; k >= 0; k--)
                {
                    tris.Add(to[x] + k);
                    tris.Add((w > 0 ? to[y] : to[z]) + k);
                    tris.Add((w > 0 ? to[z] : to[y]) + k);
                    kinds.Add(which[g] - 1);
                }
            }
        }

        static void Next(int[] n1, int[] n2, int v, int o)
        {
            if (n1[v] == -2 || n1[v] == o || n2[v] == o) return;
            if (n1[v] == -1) n1[v] = o;
            else if (n2[v] == -1) n2[v] = o;
            else n1[v] = -2;
        }

        static int Net(int[] a, int[] b, int s, int e)
        {
            int m = e - s;
            if (m <= 24)
            {
                int n = 0;
                for (int i = s; i < e; i++)
                {
                    int u = a[i], v = b[i];
                    if (u == v) continue;
                    int twin = -1;
                    for (int j = s; j < s + n; j++) if (a[j] == v && b[j] == u) { twin = j; break; }
                    if (twin < 0) { a[s + n] = u; b[s + n] = v; n++; }
                    else { n--; a[twin] = a[s + n]; b[twin] = b[s + n]; }
                }
                return n;
            }
            Dictionary<long, int> net = new Dictionary<long, int>(m, LongKeys.Mixed);
            for (int i = s; i < e; i++)
            {
                if (a[i] == b[i]) continue;
                int c;
                long back = Surface.Key(b[i], a[i]), here = Surface.Key(a[i], b[i]);
                if (net.TryGetValue(back, out c) && c > 0) { net[back] = c - 1; continue; }
                net.TryGetValue(here, out c);
                net[here] = c + 1;
            }
            int at = s;
            for (int i = s; i < e; i++)
            {
                int c;
                long here = Surface.Key(a[i], b[i]);
                if (a[i] == b[i] || !net.TryGetValue(here, out c) || c <= 0) continue;
                net[here] = c - 1;
                a[at] = (int)(here >> 32);
                b[at++] = (int)(here & 0xffffffffL);
            }
            return at - s;
        }

        double Off(int v, int a, int b)
        {
            Vec3 d = verts[b] - verts[a], q = verts[v] - verts[a];
            double l = d.Dot(d);
            if (l <= 0) return q.Length;
            double t = q.Dot(d) / l;
            return t <= 0 || t >= 1 ? double.MaxValue : (q - d * t).Length;
        }

        bool[] Straight(int[] n1, int[] n2)
        {
            int n = n1.Length;
            const double near = 1e-6;
            bool[] gone = new bool[n];
            for (int v = 0; v < n; v++) gone[v] = n1[v] >= 0 && n2[v] >= 0 && Off(v, n1[v], n2[v]) < near;
            List<int> chain = new List<int>();
            for (int pass = 0; pass < 64; pass++)
            {
                bool clean = true;
                bool[] seen = new bool[n];
                for (int v = 0; v < n; v++)
                {
                    if (!gone[v] || seen[v]) continue;
                    chain.Clear();
                    int a = Walk(v, n1[v], n1, n2, gone, chain), b;
                    chain.Reverse();
                    chain.Add(v);
                    if (a == v) { gone[v] = false; clean = false; continue; }
                    b = Walk(v, n2[v], n1, n2, gone, chain);
                    double worst = near;
                    int bad = -1;
                    foreach (int c in chain)
                    {
                        seen[c] = true;
                        double d = a == b ? double.MaxValue : Off(c, a, b);
                        if (d > worst) { worst = d; bad = c; }
                    }
                    if (bad >= 0) { gone[bad] = false; clean = false; }
                }
                if (clean) return gone;
            }
            return new bool[n];
        }

        static int Walk(int from, int to, int[] n1, int[] n2, bool[] gone, List<int> chain)
        {
            int prev = from, at = to;
            while (gone[at])
            {
                if (at == from) return from;
                chain.Add(at);
                int next = n1[at] == prev ? n2[at] : n1[at];
                prev = at;
                at = next;
            }
            return at;
        }

        static int Skip(int[] a, int[] b, int s, int m, bool[] gone, int[] n1, int[] n2)
        {
            int k = 0;
            for (int i = s; i < s + m; i++)
            {
                if (gone[a[i]]) continue;
                int prev = a[i], at = b[i];
                while (gone[at]) { int next = n1[at] == prev ? n2[at] : n1[at]; prev = at; at = next; }
                a[s + k] = a[i];
                b[s + k] = at;
                k++;
            }
            return k;
        }

        public static Surface Run(Surface a, Surface b, int op)
        {
            if (a.Count + b.Count < 300) return Made(a, b, op);
            Mark key = Mark.Of(100 + op);
            key.Add(a.Sign);
            key.Add(b.Sign);
            return ShapeShelf.Take(key, delegate { return Made(a, b, op); }, delegate(Surface s) { return s.Count; });
        }

        static Surface Made(Surface a, Surface b, int op)
        {
            Surface best = new Weave(a, b, op).Build(op);
            if (Surface.Balanced(best.T)) return best;
            Mat4 turn = new Mat4(new double[] { 0, 1, 0, 0, 0, 0, 1, 0, 1, 0, 0, 0 });
            for (int k = 1; k < 3; k++)
            {
                a = a.Moved(turn);
                b = b.Moved(turn);
                Surface r = new Weave(a, b, op).Build(op);
                if (!Surface.Balanced(r.T)) continue;
                for (; k < 3; k++) r = r.Moved(turn);
                return r;
            }
            return Surface.From(Mesh.FromPolygons(best.Polygons())) ?? best;
        }
    }

    sealed class Region
    {
        readonly List<Vec3> verts;
        readonly List<int> id = new List<int>();
        readonly List<double> x = new List<double>(), y = new List<double>();
        double eps;
        public bool Rough;

        public Region(List<Vec3> verts) { this.verts = verts; }

        public void Fill(Vec3 n, int[] a, int[] b, int s, int e, List<int> up, List<int> down)
        {
            id.Clear(); x.Clear(); y.Clear();
            Rough = false;
            Dictionary<int, int> node = new Dictionary<int, int>();
            Vec3 u, v;
            Axes(n, out u, out v);
            int m = e - s;
            int[] from = new int[m], to = new int[m];
            for (int i = 0; i < m; i++) { from[i] = Node(a[s + i], u, v, node); to[i] = Node(b[s + i], u, v, node); }
            double x0 = double.MaxValue, x1 = -double.MaxValue, y0 = double.MaxValue, y1 = -double.MaxValue;
            for (int i = 0; i < id.Count; i++) { x0 = Math.Min(x0, x[i]); x1 = Math.Max(x1, x[i]); y0 = Math.Min(y0, y[i]); y1 = Math.Max(y1, y[i]); }
            double span = Math.Max(x1 - x0, y1 - y0);
            eps = Math.Max(span * span * 1e-13, 1e-14);
            List<List<int>> loops = Loops(from, to);
            if (loops.Count == 1) { Paint(loops[0], null, Area(loops[0]) >= 0 ? 1 : -1, up, down); return; }
            loops.Sort(delegate(List<int> p, List<int> q) { return Math.Abs(Area(q)).CompareTo(Math.Abs(Area(p))); });
            int k = loops.Count;
            int[] turns = new int[k], up1 = new int[k];
            double[][] box = new double[k][];
            for (int i = 0; i < k; i++)
            {
                double[] q = { double.MaxValue, double.MaxValue, -double.MaxValue, -double.MaxValue };
                foreach (int p in loops[i]) { q[0] = Math.Min(q[0], x[p]); q[1] = Math.Min(q[1], y[p]); q[2] = Math.Max(q[2], x[p]); q[3] = Math.Max(q[3], y[p]); }
                box[i] = q;
                up1[i] = -1;
                double cx, cy;
                Inner(loops[i], out cx, out cy);
                for (int j = i - 1; j >= 0; j--)
                    if (cx >= box[j][0] && cx <= box[j][2] && cy >= box[j][1] && cy <= box[j][3] && Inside(loops[j], cx, cy)) { up1[i] = j; break; }
                turns[i] = (Area(loops[i]) >= 0 ? 1 : -1) + (up1[i] < 0 ? 0 : turns[up1[i]]);
            }
            List<List<int>>[] holes = new List<List<int>>[k];
            for (int i = 0; i < k; i++) if (up1[i] >= 0) { if (holes[up1[i]] == null) holes[up1[i]] = new List<List<int>>(); holes[up1[i]].Add(loops[i]); }
            for (int i = 0; i < k; i++) if (turns[i] != 0) Paint(loops[i], holes[i], turns[i], up, down);
        }

        public bool Covers(Vec3 n, int[] a, int[] b, int s1, int m1, int s2, int m2)
        {
            id.Clear(); x.Clear(); y.Clear();
            Dictionary<int, int> node = new Dictionary<int, int>();
            Vec3 u, v;
            Axes(n, out u, out v);
            int[][] from = new int[2][], to = new int[2][];
            for (int k = 0; k < 2; k++)
            {
                int s = k == 0 ? s1 : s2, m = k == 0 ? m1 : m2;
                from[k] = new int[m];
                to[k] = new int[m];
                for (int i = 0; i < m; i++) { from[k][i] = Node(a[s + i], u, v, node); to[k][i] = Node(b[s + i], u, v, node); }
            }
            for (int k = 0; k < 2; k++)
                foreach (List<int> l in Loops(from[k], to[k]))
                {
                    if (Math.Abs(Area(l)) < 1e-9) continue;
                    double cx, cy;
                    Inner(l, out cx, out cy);
                    int wind = 0, own = 0;
                    for (int q = 0; q < 2; q++)
                        for (int i = 0; i < from[q].Length; i++)
                        {
                            double ay = y[from[q][i]], by = y[to[q][i]];
                            if ((ay > cy) == (by > cy)) continue;
                            double ax = x[from[q][i]], bx = x[to[q][i]];
                            if (cx < (bx - ax) * (cy - ay) / (by - ay) + ax) { if (q == k) own += by > ay ? 1 : -1; else wind += by > ay ? 1 : -1; }
                        }
                    if (wind != 0 && own != 0) return true;
                }
            return false;
        }

        static void Axes(Vec3 n, out Vec3 u, out Vec3 v)
        {
            double ax = Math.Abs(n.X), ay = Math.Abs(n.Y), az = Math.Abs(n.Z);
            if (az > 1 - 1e-12) { u = new Vec3(n.Z > 0 ? 1 : -1, 0, 0); v = new Vec3(0, 1, 0); return; }
            if (ay > 1 - 1e-12) { u = new Vec3(0, 0, n.Y > 0 ? 1 : -1); v = new Vec3(1, 0, 0); return; }
            if (ax > 1 - 1e-12) { u = new Vec3(0, n.X > 0 ? 1 : -1, 0); v = new Vec3(0, 0, 1); return; }
            u = (ax <= ay && ax <= az ? new Vec3(1, 0, 0) : ay <= az ? new Vec3(0, 1, 0) : new Vec3(0, 0, 1)).Cross(n).Normalized;
            v = n.Cross(u);
        }

        int Node(int vert, Vec3 u, Vec3 v, Dictionary<int, int> node)
        {
            int i;
            if (node.TryGetValue(vert, out i)) return i;
            node[vert] = i = id.Count;
            Vec3 p = verts[vert];
            id.Add(vert);
            x.Add(p.Dot(u));
            y.Add(p.Dot(v));
            return i;
        }

        double Turn(int a, int b, int c) { return (x[b] - x[a]) * (y[c] - y[a]) - (y[b] - y[a]) * (x[c] - x[a]); }

        double Area(List<int> l)
        {
            double s = 0, ox = x[l[0]], oy = y[l[0]];
            for (int i = 1; i + 1 < l.Count; i++) s += (x[l[i]] - ox) * (y[l[i + 1]] - oy) - (y[l[i]] - oy) * (x[l[i + 1]] - ox);
            return s / 2;
        }

        List<List<int>> Loops(int[] from, int[] to)
        {
            int m = from.Length, n = id.Count;
            int[] start = new int[n + 1], at = new int[m], fill = new int[n];
            for (int i = 0; i < m; i++) start[from[i] + 1]++;
            for (int i = 0; i < n; i++) start[i + 1] += start[i];
            for (int i = 0; i < m; i++) at[start[from[i]] + fill[from[i]]++] = i;
            double net = 0;
            for (int i = 0; i < m; i++) net += (x[from[i]] - x[0]) * (y[to[i]] - y[0]) - (y[from[i]] - y[0]) * (x[to[i]] - x[0]);
            int[] next = new int[m];
            bool many = false;
            for (int v = 0; v < n; v++) if (start[v + 1] - start[v] > 1) { many = true; break; }
            List<int>[] into = null;
            if (many)
            {
                into = new List<int>[n];
                for (int i = 0; i < m; i++) if (start[to[i] + 1] - start[to[i]] > 1) { if (into[to[i]] == null) into[to[i]] = new List<int>(); into[to[i]].Add(i); }
            }
            for (int i = 0; i < m; i++) if (start[to[i] + 1] - start[to[i]] == 1) next[i] = at[start[to[i]]];
            if (many) for (int v = 0; v < n; v++) if (into[v] != null) Match(v, into[v], at, start[v], start[v + 1], from, to, next, net < 0);
            bool[] used = new bool[m];
            List<List<int>> loops = new List<List<int>>();
            for (int i = 0; i < m; i++)
            {
                if (used[i]) continue;
                List<int> loop = new List<int>();
                for (int e = i; !used[e]; e = next[e]) { used[e] = true; loop.Add(from[e]); }
                if (loop.Count >= 3) loops.Add(loop);
            }
            return loops;
        }

        void Match(int v, List<int> into, int[] at, int s, int e, int[] from, int[] to, int[] next, bool back)
        {
            List<KeyValuePair<double, int>> all = new List<KeyValuePair<double, int>>();
            double way = back ? -1 : 1;
            foreach (int i in into) all.Add(new KeyValuePair<double, int>(way * Math.Atan2(y[from[i]] - y[v], x[from[i]] - x[v]), -1 - i));
            for (int k = s; k < e; k++) all.Add(new KeyValuePair<double, int>(way * Math.Atan2(y[to[at[k]]] - y[v], x[to[at[k]]] - x[v]), at[k]));
            all.Sort(delegate(KeyValuePair<double, int> p, KeyValuePair<double, int> q) { int c = q.Key.CompareTo(p.Key); return c != 0 ? c : p.Value.CompareTo(q.Value); });
            Stack<int> open = new Stack<int>();
            HashSet<int> done = new HashSet<int>();
            for (int turn = 0; turn < 2; turn++)
                foreach (KeyValuePair<double, int> a in all)
                {
                    if (done.Contains(a.Value)) continue;
                    if (a.Value < 0) { if (turn == 0) open.Push(a.Value); continue; }
                    if (open.Count == 0) continue;
                    int i = open.Pop();
                    next[-1 - i] = a.Value;
                    done.Add(i);
                    done.Add(a.Value);
                }
        }

        bool Inside(List<int> l, double px, double py)
        {
            bool r = false;
            for (int i = 0, j = l.Count - 1; i < l.Count; j = i++)
            {
                double yi = y[l[i]], yj = y[l[j]];
                if ((yi > py) != (yj > py) && px < (x[l[j]] - x[l[i]]) * (py - yi) / (yj - yi) + x[l[i]]) r = !r;
            }
            return r;
        }

        void Inner(List<int> l, out double cx, out double cy)
        {
            int k = 0, n = l.Count;
            for (int i = 1; i < n; i++) if (y[l[i]] < y[l[k]] || (y[l[i]] == y[l[k]] && x[l[i]] < x[l[k]])) k = i;
            int b = l[k], a = l[(k + n - 1) % n], c = l[(k + 1) % n];
            double way = Turn(a, b, c) >= 0 ? 1 : -1, far = 0;
            int inner = -1;
            for (int i = 0; i < n; i++)
            {
                int q = l[i];
                if (q == a || q == b || q == c || way * Turn(a, b, q) < 0 || way * Turn(b, c, q) < 0 || way * Turn(c, a, q) < 0) continue;
                double d = way * Turn(c, a, q);
                if (inner < 0 || d > far) { far = d; inner = q; }
            }
            if (inner >= 0) { cx = (x[b] + x[inner]) / 2; cy = (y[b] + y[inner]) / 2; }
            else { cx = (x[a] + x[b] + x[c]) / 3; cy = (y[a] + y[b] + y[c]) / 3; }
        }

        void Paint(List<int> outer, List<List<int>> holes, int turns, List<int> up, List<int> down)
        {
            double area = Area(outer);
            List<int> ring = new List<int>(outer);
            if (area < 0) ring.Reverse();
            area = Math.Abs(area);
            List<List<int>> inner = new List<List<int>>();
            if (holes != null)
                foreach (List<int> h in holes)
                {
                    List<int> c = new List<int>(h);
                    double q = Area(h);
                    if (q >= 0) c.Reverse();
                    area -= Math.Abs(q);
                    inner.Add(c);
                }
            List<int> tris = null;
            double least = double.MaxValue;
            for (int turn = 0; turn < 3; turn++)
            {
                List<int> got = Cut(inner.Count == 0 ? ring : Bridged(ring, inner, turn), turn);
                double sum = 0;
                for (int i = 0; i < got.Count; i += 3) sum += Math.Abs(Turn(got[i], got[i + 1], got[i + 2])) / 2;
                double off = Math.Abs(sum - area);
                if (off < least) { least = off; tris = got; }
                if (off <= 1e-9 * Math.Max(1, area) + 100 * eps) break;
            }
            if (least > 1e-9 * Math.Max(1, area) + 100 * eps) Rough = true;
            for (int i = tris.Count - 3; i >= 0; i -= 3)
                if (id[tris[i]] == id[tris[i + 1]] || id[tris[i + 1]] == id[tris[i + 2]] || id[tris[i]] == id[tris[i + 2]]) tris.RemoveRange(i, 3);
            Flip(tris);
            List<int> into = turns > 0 ? up : down;
            for (int k = Math.Abs(turns); k > 0; k--)
                for (int i = 0; i < tris.Count; i += 3)
                {
                    into.Add(id[tris[i]]);
                    into.Add(id[tris[turns > 0 ? i + 1 : i + 2]]);
                    into.Add(id[tris[turns > 0 ? i + 2 : i + 1]]);
                }
        }

        List<int> Bridged(List<int> ring, List<List<int>> holes, int turn)
        {
            double c = Math.Cos(turn * 1.1), s = Math.Sin(turn * 1.1);
            Func<int, double> px = delegate(int i) { return turn == 0 ? x[i] : x[i] * c - y[i] * s; }, py = delegate(int i) { return turn == 0 ? y[i] : x[i] * s + y[i] * c; };
            List<List<int>> order = new List<List<int>>();
            foreach (List<int> h in holes)
            {
                int k = 0;
                for (int i = 1; i < h.Count; i++) if (px(h[i]) > px(h[k])) k = i;
                List<int> r = h.GetRange(k, h.Count - k);
                r.AddRange(h.GetRange(0, k));
                order.Add(r);
            }
            order.Sort(delegate(List<int> a, List<int> b) { return px(b[0]).CompareTo(px(a[0])); });
            List<int> outer = new List<int>(ring);
            foreach (List<int> h in order)
            {
                double mx = px(h[0]), my = py(h[0]), hit = double.MaxValue;
                int n = outer.Count, at = -1;
                for (int i = 0; i < n; i++)
                {
                    int a = outer[i], b = outer[i + 1 == n ? 0 : i + 1];
                    double ay = py(a), by = py(b);
                    if (ay > my || by < my || ay == by) continue;
                    double ax = px(a), bx = px(b), at0 = ax + (bx - ax) * (my - ay) / (by - ay);
                    if (at0 < mx - 1e-12 || at0 >= hit) continue;
                    hit = at0;
                    at = ax > bx ? i : i + 1 == n ? 0 : i + 1;
                }
                int bridge = at;
                if (at < 0)
                {
                    double best = double.MaxValue;
                    for (int i = 0; i < n; i++) { double dx = px(outer[i]) - mx, dy = py(outer[i]) - my, d = dx * dx + dy * dy; if (d < best) { best = d; bridge = i; } }
                }
                else
                {
                    double ex = px(outer[at]), ey = py(outer[at]), tan0 = double.MaxValue, dist0 = double.MaxValue;
                    double x1 = mx, y1 = my, x2 = ey < my ? ex : hit, y2 = ey < my ? ey : my, x3 = ey < my ? hit : ex, y3 = ey < my ? my : ey;
                    for (int i = 0; i < n; i++)
                    {
                        double qx = px(outer[i]), qy = py(outer[i]);
                        if (qx < mx) continue;
                        if ((x2 - x1) * (qy - y1) - (y2 - y1) * (qx - x1) < 0 || (x3 - x2) * (qy - y2) - (y3 - y2) * (qx - x2) < 0 || (x1 - x3) * (qy - y3) - (y1 - y3) * (qx - x3) < 0) continue;
                        int before = outer[(i + n - 1) % n], after = outer[(i + 1) % n];
                        double bx = px(before), by = py(before), ax = px(after), ay = py(after);
                        bool convex = (qx - bx) * (ay - by) - (qy - by) * (ax - bx) > 0;
                        bool in1 = (qx - bx) * (my - by) - (qy - by) * (mx - bx) >= 0, in2 = (ax - qx) * (my - qy) - (ay - qy) * (mx - qx) >= 0;
                        if (convex ? !(in1 && in2) : !(in1 || in2)) continue;
                        double dx = qx - mx, tan = dx < 1e-12 ? (qy == my ? 0 : double.MaxValue) : Math.Abs(qy - my) / dx;
                        if (tan < tan0 - 1e-12 || (tan < tan0 + 1e-12 && dx < dist0)) { tan0 = tan; dist0 = dx; bridge = i; }
                    }
                }
                List<int> joined = new List<int>(n + h.Count + 2);
                for (int i = 0; i <= bridge; i++) joined.Add(outer[i]);
                joined.AddRange(h);
                joined.Add(h[0]);
                for (int i = bridge; i < n; i++) joined.Add(outer[i]);
                outer = joined;
            }
            return outer;
        }

        List<int> Cut(List<int> ring, int turn)
        {
            List<int> r = new List<int>(3 * ring.Count);
            int n = ring.Count;
            if (n < 3) return r;
            if (n == 3) { r.AddRange(ring); return r; }
            int[] p = ring.ToArray(), prev = new int[n], next = new int[n];
            for (int i = 0; i < n; i++) { prev[i] = (i + n - 1) % n; next[i] = (i + 1) % n; }
            bool[] block = new bool[n], filed = new bool[n];
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = -double.MaxValue, y1 = -double.MaxValue;
            int blockers = 0;
            for (int i = 0; i < n; i++)
            {
                x0 = Math.Min(x0, x[p[i]]); x1 = Math.Max(x1, x[p[i]]); y0 = Math.Min(y0, y[p[i]]); y1 = Math.Max(y1, y[p[i]]);
                if (Turn(p[prev[i]], p[i], p[next[i]]) <= eps) { block[i] = true; blockers++; }
            }
            int cells = Math.Max(1, Math.Min(256, (int)Math.Sqrt(blockers / 2.0)));
            double sx = cells / Math.Max(1e-12, x1 - x0) * 0.999999, sy = cells / Math.Max(1e-12, y1 - y0) * 0.999999;
            List<int>[] grid = new List<int>[cells * cells];
            Action<int> file = delegate(int i)
            {
                if (filed[i]) return;
                filed[i] = true;
                int c = (int)((y[p[i]] - y0) * sy) * cells + (int)((x[p[i]] - x0) * sx);
                if (grid[c] == null) grid[c] = new List<int>();
                grid[c].Add(i);
            };
            for (int i = 0; i < n; i++) if (block[i]) file(i);
            Func<int, bool, bool> ear = delegate(int i, bool strict)
            {
                int ia = prev[i], ic = next[i], a = p[ia], b = p[i], c = p[ic];
                if (Turn(a, b, c) <= eps) return false;
                double ax = x[a], ay = y[a], bx = x[b], by = y[b], cx = x[c], cy = y[c];
                double lx = Math.Min(ax, Math.Min(bx, cx)), hx = Math.Max(ax, Math.Max(bx, cx)), ly = Math.Min(ay, Math.Min(by, cy)), hy = Math.Max(ay, Math.Max(by, cy));
                double slack = strict ? 1e-8 : -1e-8;
                double ab = -slack * Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)), bc = -slack * Math.Sqrt((cx - bx) * (cx - bx) + (cy - by) * (cy - by)), ca = -slack * Math.Sqrt((ax - cx) * (ax - cx) + (ay - cy) * (ay - cy));
                int gx0 = Math.Max(0, (int)((lx - 1e-7 - x0) * sx)), gx1 = Math.Min(cells - 1, (int)((hx + 1e-7 - x0) * sx)), gy0 = Math.Max(0, (int)((ly - 1e-7 - y0) * sy)), gy1 = Math.Min(cells - 1, (int)((hy + 1e-7 - y0) * sy));
                for (int gy = gy0; gy <= gy1; gy++)
                    for (int gx = gx0; gx <= gx1; gx++)
                    {
                        List<int> l = grid[gy * cells + gx];
                        if (l == null) continue;
                        foreach (int q in l)
                        {
                            if (!block[q] || q == i || q == ia || q == ic) continue;
                            double qx = x[p[q]], qy = y[p[q]];
                            if ((qx == ax && qy == ay) || (qx == bx && qy == by) || (qx == cx && qy == cy)) continue;
                            if ((bx - ax) * (qy - ay) - (by - ay) * (qx - ax) >= ab && (cx - bx) * (qy - by) - (cy - by) * (qx - bx) >= bc && (ax - cx) * (qy - cy) - (ay - cy) * (qx - cx) >= ca) return false;
                        }
                    }
                return true;
            };
            int left = n, at = turn % n, stall = 0;
            bool exact = true;
            while (left > 3)
            {
                bool take = ear(at, exact);
                if (!take)
                {
                    at = next[at];
                    if (++stall < left) continue;
                    stall = 0;
                    if (exact) { exact = false; continue; }
                    int best = at;
                    double least = double.MaxValue;
                    for (int k = 0, i = at; k < left; k++, i = next[i]) { double t = Math.Abs(Turn(p[prev[i]], p[i], p[next[i]])); if (t < least) { least = t; best = i; } }
                    at = best;
                }
                int u = prev[at], w = next[at];
                r.Add(p[u]); r.Add(p[at]); r.Add(p[w]);
                next[u] = w;
                prev[w] = u;
                block[at] = false;
                left--;
                stall = 0;
                exact = true;
                foreach (int i in new[] { u, w })
                {
                    bool b = Turn(p[prev[i]], p[i], p[next[i]]) <= eps;
                    if (b) file(i);
                    block[i] = b;
                }
                at = next[w];
            }
            r.Add(p[prev[at]]); r.Add(p[at]); r.Add(p[next[at]]);
            return r;
        }

        void Flip(List<int> t)
        {
            int n = t.Count / 3;
            if (n < 2) return;
            Dictionary<long, int> side = new Dictionary<long, int>(3 * n, LongKeys.Mixed);
            for (int i = 0; i < t.Count; i++) side[Surface.Key(t[i], t[i % 3 == 2 ? i - 2 : i + 1])] = i;
            Stack<long> todo = new Stack<long>();
            foreach (long k in side.Keys) { int a = (int)(k >> 32), b = (int)(k & 0xffffffffL); if (a < b) todo.Push(k); }
            int budget = 20 * n + 100;
            while (todo.Count > 0 && budget-- > 0)
            {
                long k = todo.Pop();
                int a = (int)(k >> 32), b = (int)(k & 0xffffffffL), i, j;
                if (!side.TryGetValue(k, out i) || !side.TryGetValue(Surface.Key(b, a), out j) || i / 3 == j / 3) continue;
                int c = t[3 * (i / 3) + (i % 3 + 2) % 3], d = t[3 * (j / 3) + (j % 3 + 2) % 3];
                if (c == d) continue;
                double t1 = Turn(d, b, c), t2 = Turn(a, d, c);
                if (t1 <= eps || t2 <= eps) continue;
                double cs1 = Turn(a, b, c), cs2 = Turn(b, a, d);
                if (cs1 > eps && cs2 > eps)
                {
                    double d1 = (x[a] - x[c]) * (x[b] - x[c]) + (y[a] - y[c]) * (y[b] - y[c]), d2 = (x[a] - x[d]) * (x[b] - x[d]) + (y[a] - y[d]) * (y[b] - y[d]);
                    if (d1 * cs2 + d2 * cs1 >= -1e-9 * (cs1 * cs1 + cs2 * cs2 + Math.Abs(d1 * cs2) + Math.Abs(d2 * cs1))) continue;
                }
                if (side.ContainsKey(Surface.Key(c, d)) || side.ContainsKey(Surface.Key(d, c))) continue;
                side.Remove(k);
                side.Remove(Surface.Key(b, a));
                int p = 3 * (i / 3), q = 3 * (j / 3);
                t[p] = a; t[p + 1] = d; t[p + 2] = c;
                t[q] = d; t[q + 1] = b; t[q + 2] = c;
                for (int s = 0; s < 3; s++) { side[Surface.Key(t[p + s], t[p + (s + 1) % 3])] = p + s; side[Surface.Key(t[q + s], t[q + (s + 1) % 3])] = q + s; }
                Edge(todo, a, d); Edge(todo, d, b); Edge(todo, b, c); Edge(todo, c, a);
            }
        }

        static void Edge(Stack<long> todo, int a, int b) { todo.Push(a < b ? Surface.Key(a, b) : Surface.Key(b, a)); }
    }
}
