using System;
using System.Collections.Generic;
using System.Globalization;

namespace MinGent.Workspace
{
    sealed class EdgeStep
    {
        public double Size;
        public bool Chamfer;
        public string Edges;
        public List<Vec3> Points;
        public Box3 Inside;
        public Func<double, int> Frags;
        public Action Forget;
        public Action<string> Say;
        public string Verb { get { return Chamfer ? "chamfer_edges" : "round_edges"; } }
    }

    sealed class EdgeWork
    {
        const double Crease = 0.848;

        sealed class Seg
        {
            public int U, V, Left, Right;
            public bool Convex;
            public Vec3 Way;
            public double Length;
        }

        sealed class Chain
        {
            public readonly List<int> Segs = new List<int>();
            public readonly List<int> Points = new List<int>();
            public bool Closed, Convex, Line, Circle;
            public double Length;
            public Vec3 Lo, Hi;
            public Vec3 Middle { get { return (Lo + Hi) / 2; } }
            public Wing[] Wings;
        }

        sealed class Wing
        {
            public readonly Dictionary<int, int> Tris = new Dictionary<int, int>();
            public MeshIndex Skin;
        }

        sealed class Profile
        {
            public Vec3 Center, Way, Edge;
            public Vec3[] P;
            public bool Fits = true;
        }

        readonly Surface s;
        readonly Vec3[] V;
        readonly int[] T;
        readonly List<Seg> segs = new List<Seg>();
        readonly List<Chain> chains = new List<Chain>();
        readonly Dictionary<int, List<int>> at = new Dictionary<int, List<int>>();
        readonly int[] beside;
        readonly double size;
        int[] chainOf;
        bool[] along;
        readonly Dictionary<MeshIndex, HashSet<long>> rims = new Dictionary<MeshIndex, HashSet<long>>();

        Vec3 Normal(int tri) { return s.F[s.G[tri]].N; }

        EdgeWork(Surface surface, double radius)
        {
            s = surface;
            size = radius;
            V = s.V;
            T = s.T;
            int n = s.Count;
            beside = new int[3 * n];
            for (int i = 0; i < beside.Length; i++) beside[i] = -1;
            Dictionary<long, List<int>> open = new Dictionary<long, List<int>>(3 * n, LongKeys.Mixed);
            for (int i = 0; i < 3 * n; i++)
            {
                long k = Surface.Key(T[i], T[i % 3 == 2 ? i - 2 : i + 1]);
                List<int> l;
                if (!open.TryGetValue(k, out l)) open[k] = l = new List<int>(1);
                l.Add(i);
            }
            foreach (KeyValuePair<long, List<int>> e in open)
            {
                int u = (int)(e.Key >> 32), v = (int)(e.Key & 0xffffffffL);
                if (u > v) continue;
                List<int> back;
                if (!open.TryGetValue(Surface.Key(v, u), out back)) continue;
                for (int i = 0; i < e.Value.Count && i < back.Count; i++)
                {
                    int l = e.Value[i] / 3, r = back[i] / 3;
                    if (Normal(l).Dot(Normal(r)) > Crease) { beside[e.Value[i]] = r; beside[back[i]] = l; continue; }
                    Vec3 way = V[v] - V[u];
                    double far = 0;
                    for (int k = 0; k < 3; k++) { double d = Normal(l).Dot(V[T[3 * r + k]] - V[u]); if (Math.Abs(d) > Math.Abs(far)) far = d; }
                    int id = segs.Count;
                    segs.Add(new Seg { U = u, V = v, Left = l, Right = r, Convex = far < 0, Way = way.Normalized, Length = way.Length });
                    Hook(u, id);
                    Hook(v, id);
                }
            }
            Link();
        }

        void Hook(int v, int seg)
        {
            List<int> l;
            if (!at.TryGetValue(v, out l)) at[v] = l = new List<int>(2);
            l.Add(seg);
        }

        int Next(int seg, int v)
        {
            List<int> l = at[v];
            Seg a = segs[seg];
            Vec3 go = a.V == v ? a.Way : -a.Way;
            int left = a.V == v ? a.Left : a.Right, right = a.V == v ? a.Right : a.Left, best = -1;
            foreach (int o in l)
            {
                if (o == seg) continue;
                Seg b = segs[o];
                if (b.Convex != a.Convex) continue;
                Vec3 on = b.U == v ? b.Way : -b.Way;
                int bl = b.U == v ? b.Left : b.Right, br = b.U == v ? b.Right : b.Left;
                double limit = l.Count > 2 ? 0.9994 : Crease;
                if (go.Dot(on) < limit || Normal(left).Dot(Normal(bl)) < limit || Normal(right).Dot(Normal(br)) < limit) continue;
                if (best >= 0) return -1;
                best = o;
            }
            return best;
        }

        void Link()
        {
            bool[] used = new bool[segs.Count];
            chainOf = new int[segs.Count];
            along = new bool[segs.Count];
            for (int i = 0; i < segs.Count; i++)
            {
                if (used[i]) continue;
                Chain c = new Chain { Convex = segs[i].Convex };
                int first = i, home = segs[i].U;
                while (true)
                {
                    int back = Next(first, home);
                    if (back < 0 || Next(back, home) != first) break;
                    if (back == i) { c.Closed = true; break; }
                    first = back;
                    home = segs[back].U == home ? segs[back].V : segs[back].U;
                }
                if (c.Closed) { first = i; home = segs[i].U; }
                int seg = first, v = home;
                c.Points.Add(v);
                while (true)
                {
                    used[seg] = true;
                    chainOf[seg] = chains.Count;
                    along[seg] = segs[seg].U == v;
                    c.Segs.Add(seg);
                    c.Length += segs[seg].Length;
                    v = segs[seg].U == v ? segs[seg].V : segs[seg].U;
                    int next = Next(seg, v);
                    if (next < 0 || used[next] || Next(next, v) != seg) { if (!c.Closed) c.Points.Add(v); break; }
                    c.Points.Add(v);
                    seg = next;
                }
                c.Lo = c.Hi = V[c.Points[0]];
                foreach (int p in c.Points) { c.Lo = Vec3.Min(c.Lo, V[p]); c.Hi = Vec3.Max(c.Hi, V[p]); }
                c.Line = !c.Closed;
                Vec3 way = segs[c.Segs[0]].Way;
                foreach (int q in c.Segs) if (Math.Abs(segs[q].Way.Dot(way)) < 1 - 1e-6) c.Line = false;
                c.Circle = !c.Line && Round(c);
                chains.Add(c);
            }
        }

        bool Round(Chain c)
        {
            if (c.Points.Count < 6) return false;
            Vec3 a = V[c.Points[0]], b = V[c.Points[c.Points.Count / 3]], d = V[c.Points[2 * c.Points.Count / 3]], u = b - a, v = d - a, w = u.Cross(v);
            double ww = w.Dot(w);
            if (ww < 1e-12) return false;
            Vec3 center = a + (w.Cross(u) * v.Dot(v) + v.Cross(w) * u.Dot(u)) / (2 * ww);
            double r = (a - center).Length;
            foreach (int p in c.Points) if (Math.Abs((V[p] - center).Length - r) > 0.01 * r + 1e-3) return false;
            return true;
        }

        static double Coord(Vec3 v, char axis) { return axis == 'X' ? v.X : axis == 'Y' ? v.Y : v.Z; }

        HashSet<int> Pick(string text)
        {
            List<string> words = new List<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"[()]|[|#<>%+\-]\s*[A-Za-z]+|[A-Za-z]+")) words.Add(m.Value.Replace(" ", ""));
            int i = 0;
            HashSet<int> r = Any(words, ref i);
            if (i < words.Count) throw new ArgumentException("can't read edges=\"" + text + "\" at \"" + words[i] + "\"");
            return r;
        }

        HashSet<int> Any(List<string> w, ref int i)
        {
            HashSet<int> r = Both(w, ref i);
            while (i < w.Count && w[i].ToLowerInvariant() == "or") { i++; r.UnionWith(Both(w, ref i)); }
            return r;
        }

        HashSet<int> Both(List<string> w, ref int i)
        {
            HashSet<int> r = One(w, ref i);
            while (i < w.Count)
            {
                string op = w[i].ToLowerInvariant();
                if (op == "and") { i++; r.IntersectWith(One(w, ref i)); }
                else if (op == "exc" || op == "except") { i++; r.ExceptWith(One(w, ref i)); }
                else break;
            }
            return r;
        }

        HashSet<int> One(List<string> w, ref int i)
        {
            if (i >= w.Count) throw new ArgumentException("edges=\"...\" ends too early");
            string t = w[i++], low = t.ToLowerInvariant();
            HashSet<int> all = new HashSet<int>();
            for (int k = 0; k < chains.Count; k++) all.Add(k);
            if (t == "(")
            {
                HashSet<int> r = Any(w, ref i);
                if (i < w.Count && w[i] == ")") i++;
                return r;
            }
            if (low == "not") { all.ExceptWith(One(w, ref i)); return all; }
            switch (low)
            {
                case "all": return all;
                case "top": t = ">Z"; break;
                case "bottom": t = "<Z"; break;
                case "left": t = "<X"; break;
                case "right": t = ">X"; break;
                case "front": t = "<Y"; break;
                case "back": t = ">Y"; break;
                case "vertical": t = "|Z"; break;
                case "horizontal": case "flat": t = "#Z"; break;
                case "x": case "y": case "z": t = "|" + t; break;
                case "convex": case "outer": case "outside": all.RemoveWhere(delegate(int k) { return !chains[k].Convex; }); return all;
                case "concave": case "inner": case "inside": all.RemoveWhere(delegate(int k) { return chains[k].Convex; }); return all;
                case "%circle": case "circle": case "circles": case "round": all.RemoveWhere(delegate(int k) { return !chains[k].Circle; }); return all;
                case "%line": case "line": case "lines": case "straight": all.RemoveWhere(delegate(int k) { return !chains[k].Line; }); return all;
            }
            char axis = char.ToUpperInvariant(t[t.Length - 1]);
            if (t.Length != 2 || "XYZ".IndexOf(axis) < 0 || "|#<>+-".IndexOf(t[0]) < 0) throw new ArgumentException("edges=\"" + t + "\" isn't known; use all, top, bottom, left, right, front, back, vertical, |X |Y |Z (parallel), #Z (level), >Z or <Z (farthest that way), convex, concave, circle, line, joined with and, or, not");
            if (t[0] == '|') { all.RemoveWhere(delegate(int k) { return !Along(chains[k], axis); }); return all; }
            if (t[0] == '#') { all.RemoveWhere(delegate(int k) { return Coord(chains[k].Hi, axis) - Coord(chains[k].Lo, axis) > 1e-4; }); return all; }
            bool most = t[0] == '>' || t[0] == '+';
            double best = most ? -double.MaxValue : double.MaxValue;
            foreach (Chain c in chains) best = most ? Math.Max(best, Coord(c.Middle, axis)) : Math.Min(best, Coord(c.Middle, axis));
            all.RemoveWhere(delegate(int k) { return Math.Abs(Coord(chains[k].Middle, axis) - best) > 1e-3; });
            foreach (int k in new List<int>(all)) Around(k, axis, most, all);
            return all;
        }

        void Around(int first, char axis, bool most, HashSet<int> all)
        {
            Seg q = segs[chains[first].Segs[0]];
            Vec3 on = V[q.U];
            double end = most ? double.MaxValue : -double.MaxValue;
            foreach (Chain c in chains) end = most ? Math.Min(end, Coord(c.Lo, axis)) : Math.Max(end, Coord(c.Hi, axis));
            for (int side = 0; side < 2; side++)
            {
                Vec3 n = Normal(side == 0 ? q.Left : q.Right);
                double faces = Coord(n, axis) * (most ? 1 : -1);
                if (faces < 0.8 || faces > 1 - 1e-7 || !Lies(chains[first], n, on)) continue;
                for (int k = 0; k < chains.Count; k++)
                {
                    Seg o = segs[chains[k].Segs[0]];
                    if (all.Contains(k) || Normal(o.Left).Dot(n) < 0.99999 && Normal(o.Right).Dot(n) < 0.99999 || !Lies(chains[k], n, on)) continue;
                    if (Math.Abs((most ? Coord(chains[k].Hi, axis) : Coord(chains[k].Lo, axis)) - end) > 1e-3) all.Add(k);
                }
            }
        }

        bool Lies(Chain c, Vec3 n, Vec3 on)
        {
            foreach (int p in c.Points) if (Math.Abs((V[p] - on).Dot(n)) > 0.02) return false;
            return true;
        }

        bool Along(Chain c, char axis)
        {
            if (c.Circle) return false;
            double with = 0;
            foreach (int q in c.Segs) if (Math.Abs(Coord(segs[q].Way, axis)) > 1 - 1e-6 && (c.Line || segs[q].Length > 2.5 * c.Length / c.Segs.Count)) with += segs[q].Length;
            return with > 0.2 * c.Length;
        }

        double Distance(Chain c, Vec3 p)
        {
            double best = double.MaxValue;
            foreach (int q in c.Segs) best = Math.Min(best, Distance(q, p));
            return best;
        }

        double Distance(int seg, Vec3 p)
        {
            Vec3 a = V[segs[seg].U], d = V[segs[seg].V] - a;
            double l = d.Dot(d), t = l > 0 ? Math.Max(0, Math.Min(1, (p - a).Dot(d) / l)) : 0;
            return (a + d * t - p).Length;
        }

        MeshIndex Skin(int seg, bool left)
        {
            Chain c = chains[chainOf[seg]];
            if (c.Wings == null) Spread(c);
            Wing w = c.Wings[left == along[seg] ? 0 : 1];
            return w.Skin ?? (w.Skin = Index(w.Tris.Keys));
        }

        MeshIndex Index(IEnumerable<int> tris)
        {
            Mesh m = new Mesh();
            Dictionary<int, int> to = new Dictionary<int, int>();
            foreach (int i in tris)
            {
                int[] t = new int[3];
                for (int k = 0; k < 3; k++)
                {
                    int v = T[3 * i + k];
                    if (!to.TryGetValue(v, out t[k])) { to[v] = t[k] = m.Vertices.Count; m.Vertices.Add(V[v]); }
                }
                m.Triangles.Add(t);
            }
            return new MeshIndex(m);
        }

        int Facet(int seg, int side) { return (side == 0) == along[seg] ? segs[seg].Left : segs[seg].Right; }

        void Spread(Chain c)
        {
            c.Wings = new[] { new Wing(), new Wing() };
            double turn = 1;
            foreach (int q in c.Segs) turn = Math.Min(turn, Normal(segs[q].Left).Dot(Normal(segs[q].Right)));
            double reach = 1.5 * size * Math.Sqrt((1 - turn) / Math.Max(0.02, 1 + turn)) + 0.6 * size + 0.5;
            for (int side = 0; side < 2; side++)
                foreach (int q in c.Segs)
                {
                    int t = Facet(q, side);
                    if (!c.Wings[side].Tris.ContainsKey(t)) c.Wings[side].Tris[t] = q;
                }
            for (int side = 0; side < 2; side++)
            {
                Dictionary<int, int> mine = c.Wings[side].Tris;
                HashSet<int> stop = new HashSet<int>();
                foreach (int q in c.Segs) stop.Add(Facet(q, 1 - side));
                Queue<int> go = new Queue<int>(mine.Keys);
                while (go.Count > 0)
                {
                    int t = go.Dequeue(), q = mine[t];
                    for (int k = 0; k < 3; k++)
                    {
                        int o = beside[3 * t + k];
                        if (o < 0 || mine.ContainsKey(o) || stop.Contains(o) || Away(o, q) > reach) continue;
                        mine[o] = q;
                        go.Enqueue(o);
                    }
                }
            }
            List<int> both = new List<int>();
            foreach (int t in c.Wings[0].Tris.Keys) if (c.Wings[1].Tris.ContainsKey(t)) both.Add(t);
            foreach (int t in both)
            {
                double lean = Normal(t).Dot(Normal(Facet(c.Wings[0].Tris[t], 0)) - Normal(Facet(c.Wings[1].Tris[t], 1)));
                c.Wings[lean < 0 ? 0 : 1].Tris.Remove(t);
            }
        }

        double Away(int tri, int seg)
        {
            Vec3 a = V[T[3 * tri]], b = V[T[3 * tri + 1]], c = V[T[3 * tri + 2]], lo = Vec3.Min(a, Vec3.Min(b, c)), hi = Vec3.Max(a, Vec3.Max(b, c));
            Seg g = segs[seg];
            Vec3 u = V[g.U], p = u + g.Way * Math.Max(0, Math.Min(g.Length, ((lo + hi) / 2 - u).Dot(g.Way)));
            return (Vec3.Max(lo, Vec3.Min(hi, p)) - p).Length;
        }

        readonly Dictionary<int, Dictionary<int, int>> sectors = new Dictionary<int, Dictionary<int, int>>();

        int Sector(int v, int tri)
        {
            Dictionary<int, int> d;
            if (!sectors.TryGetValue(v, out d))
            {
                sectors[v] = d = new Dictionary<int, int>();
                foreach (int i in Around(v))
                {
                    if (d.ContainsKey(i)) continue;
                    Stack<int> go = new Stack<int>();
                    d[i] = i;
                    go.Push(i);
                    while (go.Count > 0)
                    {
                        int t = go.Pop();
                        for (int k = 0; k < 3; k++)
                        {
                            int o = beside[3 * t + k];
                            if (o < 0 || d.ContainsKey(o) || (T[3 * t + k] != v && T[k == 2 ? 3 * t : 3 * t + k + 1] != v)) continue;
                            d[o] = i;
                            go.Push(o);
                        }
                    }
                }
            }
            int r;
            return d.TryGetValue(tri, out r) ? r : -1 - tri;
        }

        bool Touch(MeshIndex skin, Vec3 c, double r, double side, out Vec3 q)
        {
            int tri;
            if (!skin.Nearest(c, 3 * r + 1, out q, out tri)) return false;
            Vec3 d = (q - c) * side;
            if (d.Length < 1e-9) return true;
            double straight = skin.Mesh.Normal(tri).Dot(d.Normalized);
            return straight > 0.99999 || (straight > 0.95 && !AtRim(skin, tri, q));
        }

        bool AtRim(MeshIndex skin, int tri, Vec3 q)
        {
            HashSet<long> rim;
            List<int[]> t = skin.Mesh.Triangles;
            if (!rims.TryGetValue(skin, out rim))
            {
                HashSet<long> have = new HashSet<long>(LongKeys.Mixed);
                foreach (int[] x in t) for (int k = 0; k < 3; k++) have.Add(Surface.Key(x[k], x[(k + 1) % 3]));
                rims[skin] = rim = new HashSet<long>(LongKeys.Mixed);
                foreach (int[] x in t)
                    for (int k = 0; k < 3; k++)
                    {
                        int i = x[k], j = x[(k + 1) % 3];
                        if (have.Contains(Surface.Key(j, i))) continue;
                        rim.Add(Surface.Key(i, j));
                        rim.Add(Surface.Key(i, i));
                        rim.Add(Surface.Key(j, j));
                    }
            }
            for (int k = 0; k < 3; k++)
            {
                int i = t[tri][k], j = t[tri][(k + 1) % 3];
                Vec3 a = skin.Mesh.Vertices[i], b = skin.Mesh.Vertices[j];
                if ((q - a).Length < 1e-7 && rim.Contains(Surface.Key(i, i))) return true;
                if (rim.Contains(Surface.Key(i, j)) && (a - q).Cross(b - q).Length < 1e-7 * (b - a).Length) return true;
            }
            return false;
        }

        static Vec3 Swing(Vec3 a, Vec3 b, double f)
        {
            double c = Math.Max(-1, Math.Min(1, a.Dot(b))), w = Math.Acos(c);
            if (w < 1e-6) return a;
            return (a * Math.Sin((1 - f) * w) + b * Math.Sin(f * w)) / Math.Sin(w);
        }

        Profile Cut(int seg, bool forward, double r, bool chamfer, int steps, Vec3? center) { return Cut(seg, forward, r, chamfer, steps, center, null, null); }

        Profile Cut(int seg, bool forward, double r, bool chamfer, int steps, Vec3? center, Vec3? at, Vec3? along)
        {
            Seg g = segs[seg];
            int left = forward ? g.Left : g.Right, right = forward ? g.Right : g.Left;
            Vec3 a = Normal(left), b = Normal(right), way = along ?? (forward ? g.Way : -g.Way), mid = at ?? (V[g.U] + V[g.V]) / 2;
            double side = g.Convex ? 1 : -1;
            Vec3 sum = (a + b) / (1 + a.Dot(b));
            Profile p = new Profile { Way = way };
            Vec3 pa, pb, c = mid;
            if (chamfer)
            {
                Vec3 ia = a.Cross(way).Normalized, ib = way.Cross(b).Normalized;
                if (ia.Dot(b) * side > 0) ia = -ia;
                if (ib.Dot(a) * side > 0) ib = -ib;
                pa = mid + ia * r;
                pb = mid + ib * r;
                Vec3 q;
                int tri;
                MeshIndex sa = Skin(seg, forward), sb = Skin(seg, !forward);
                if (sa.Nearest(pa, r + 1, out q, out tri)) { if ((q - pa).Length > 0.35 * r + 1e-3) p.Fits = false; pa = q; }
                if (sb.Nearest(pb, r + 1, out q, out tri)) { if ((q - pb).Length > 0.35 * r + 1e-3) p.Fits = false; pb = q; }
                c = mid;
            }
            else
            {
                c = center ?? mid - sum * (side * r);
                MeshIndex sa = Skin(seg, forward), sb = Skin(seg, !forward);
                bool ta = Touch(sa, c, r, side, out pa), tb = Touch(sb, c, r, side, out pb);
                for (int i = 0; i < 12 && center == null; i++)
                {
                    double da = r - (pa - c).Length, db = r - (pb - c).Length;
                    if (Math.Abs(da) < 1e-7 && Math.Abs(db) < 1e-7) break;
                    Vec3 ga = (c - pa).Normalized, gb = (c - pb).Normalized;
                    ga = ga - way * ga.Dot(way); gb = gb - way * gb.Dot(way);
                    double aa = ga.Dot(ga), ab = ga.Dot(gb), bb = gb.Dot(gb), det = aa * bb - ab * ab;
                    if (det < 1e-6) break;
                    Vec3 move = ga * ((da * bb - db * ab) / det) + gb * ((db * aa - da * ab) / det);
                    if (move.Length > r) move = move * (r / move.Length);
                    c = c + move;
                    ta = Touch(sa, c, r, side, out pa);
                    tb = Touch(sb, c, r, side, out pb);
                }
                if (!ta || !tb || Math.Abs((pa - c).Length - r) > 0.02 * r + 1e-3 || Math.Abs((pb - c).Length - r) > 0.02 * r + 1e-3) p.Fits = false;
                double half = (at.HasValue ? 0 : g.Length / 2) + 1e-6;
                if (Math.Abs((pa - mid).Dot(way)) > half + r || Math.Abs((pb - mid).Dot(way)) > half + r) p.Fits = false;
            }
            double wide = 1.5 * r + 2.5 * r * Math.Sqrt(Math.Max(0, 1 - a.Dot(b)) / Math.Max(0.02, 1 + a.Dot(b)));
            if ((pa - mid).Length > wide || (pb - mid).Length > wide) p.Fits = false;
            p.Center = c;
            p.Edge = mid;
            Vec3 na = chamfer ? a : (pa - c).Normalized * side, nb = chamfer ? b : (pb - c).Normalized * side;
            double more = 0.02 + 2 * Math.Max(Bulge(Skin(seg, forward), pa, mid), Bulge(Skin(seg, !forward), pb, mid));
            p.P = new Vec3[steps + 4];
            for (int i = 0; i <= steps; i++)
            {
                double f = (double)i / steps;
                p.P[i] = i == 0 ? pa : i == steps ? pb : chamfer ? pa + (pb - pa) * f : c + Swing((pa - c).Normalized, (pb - c).Normalized, f) * r;
            }
            p.P[steps + 1] = pb + nb * (side * more);
            p.P[steps + 2] = mid + sum * (side * more);
            p.P[steps + 3] = pa + na * (side * more);
            return p;
        }

        static double Bulge(MeshIndex skin, Vec3 p, Vec3 q)
        {
            double worst = 0;
            for (int i = 1; i < 4; i++)
            {
                Vec3 m = p + (q - p) * (i / 4.0), n;
                int tri;
                if (skin.Nearest(m, (q - p).Length, out n, out tri)) worst = Math.Max(worst, (n - m).Length);
            }
            return worst < 1e-6 ? 0 : worst;
        }

        sealed class Run
        {
            public readonly List<int> Segs = new List<int>();
            public readonly List<bool> Forward = new List<bool>();
            public readonly List<int> Points = new List<int>();
            public bool Closed, Convex;
            public Vec3? First, Last;
            public Vec3[] Head, Tail;
        }

        Vec3 Heading(Run run, int i, double reach)
        {
            Vec3[] end = new Vec3[2];
            int n = run.Points.Count;
            for (int side = 0; side < 2; side++)
            {
                Vec3 p = V[run.Points[i % n]];
                double left = reach;
                for (int k = 1; k <= n && left > 0; k++)
                {
                    int o = side == 0 ? i - k : i + k;
                    if (!run.Closed && (o < 0 || o >= n)) break;
                    Vec3 q = V[run.Points[(o % n + n) % n]];
                    double d = (q - p).Length;
                    if (d > left) q = p + (q - p) * (left / d);
                    left -= d;
                    p = q;
                }
                end[side] = p;
            }
            return (end[1] - end[0]).Normalized;
        }

        static List<Vec3> Follow(MeshIndex skin, Vec3[] from, Vec3[] to, int k, bool holdFrom, bool holdTo)
        {
            List<Vec3> l = new List<Vec3>();
            Vec3 a = from[k], b = to[k], qa, qb;
            int ta, tb;
            if ((b - a).Length < 2e-3 || !skin.Nearest(a, 0.01, out qa, out ta) || !skin.Nearest(b, 0.01, out qb, out tb) || (qa - a).Length > 1e-4 || (qb - b).Length > 1e-4) return l;
            Walk(skin, a, ta, b, tb, l, 0);
            for (int i = l.Count - 1; i >= 0; i--)
            {
                Vec3 p = i > 0 ? l[i - 1] : a;
                if ((l[i] - b).Length < 2e-3) { if (!holdTo) to[k] = b = l[i]; l.RemoveAt(i); }
                else if ((l[i] - p).Length < 2e-3) { if (i == 0 && !holdFrom) from[k] = l[0]; l.RemoveAt(i); }
            }
            return l;
        }

        static void Walk(MeshIndex skin, Vec3 a, int ta, Vec3 b, int tb, List<Vec3> l, int depth)
        {
            if (depth > 24 || !((b - a).Length < 1e6)) return;
            Vec3 na = skin.Mesh.Normal(ta), nb = skin.Mesh.Normal(tb), pa = skin.Mesh.Vertices[skin.Mesh.Triangles[ta][0]], pb = skin.Mesh.Vertices[skin.Mesh.Triangles[tb][0]], m = (a + b) / 2;
            if (Math.Abs(nb.Dot(a - pb)) < 1e-6 && Math.Abs(na.Dot(b - pa)) < 1e-6) return;
            if ((b - a).Length < 1e-3)
            {
                double da = na.Dot(pa - m), db = nb.Dot(pb - m), c = na.Dot(nb), det = 1 - c * c;
                if (det < 1e-12) return;
                Vec3 x = m + na * ((da - c * db) / det) + nb * ((db - c * da) / det);
                l.Add((x - m).Length < 5e-3 ? x : m);
                return;
            }
            Vec3 q;
            int t;
            if (!skin.Nearest(m, (b - a).Length + 1, out q, out t)) return;
            Walk(skin, a, ta, q, t, l, depth + 1);
            Walk(skin, q, t, b, tb, l, depth + 1);
        }

        static void Ribbon(List<List<Vec3>> faces, Vec3 a, List<Vec3> between, Vec3 b, Vec3 c, List<Vec3> other, Vec3 d)
        {
            List<Vec3> l = new List<Vec3> { a }, r = new List<Vec3> { c };
            if (between != null) l.AddRange(between);
            if (other != null) r.AddRange(other);
            l.Add(b);
            r.Add(d);
            for (int i = 0, j = 0; i < l.Count - 1 || j < r.Count - 1; )
            {
                bool right = i == l.Count - 1 || (j < r.Count - 1 && (r[j + 1] - l[i]).Length <= (l[i + 1] - r[j]).Length);
                faces.Add(right ? new List<Vec3> { l[i], r[j], r[j + 1] } : new List<Vec3> { l[i], r[j], l[i + 1] });
                if (right) j++; else i++;
            }
        }

        static Solid Tube(List<Vec3[]> rings, bool closed, int steps, List<MeshIndex> left, List<MeshIndex> right)
        {
            List<List<Vec3>> faces = new List<List<Vec3>>();
            int m = rings[0].Length, last = closed ? rings.Count : rings.Count - 1;
            for (int i = closed ? 0 : 1; i < last; i++)
                foreach (int k in new[] { 0, steps })
                {
                    Vec3 q;
                    int tri;
                    if ((k == 0 ? left : right)[i].Nearest(rings[i][k], 0.02, out q, out tri)) rings[i][k] = q;
                }
            List<Vec3>[] near = new List<Vec3>[last], far = new List<Vec3>[last];
            for (int i = 0; i < last; i++)
            {
                bool first = !closed && i == 0, end = !closed && i == last - 1;
                near[i] = Follow(left[i], rings[i], rings[(i + 1) % rings.Count], 0, first, end);
                far[i] = Follow(right[i], rings[i], rings[(i + 1) % rings.Count], steps, first, end);
            }
            for (int i = 0; i < last; i++)
            {
                Vec3[] a = rings[i], b = rings[(i + 1) % rings.Count];
                for (int k = 0; k < m; k++)
                {
                    int j = (k + 1) % m;
                    Ribbon(faces, a[k], k == 0 ? near[i] : k == steps ? far[i] : null, b[k], a[j], j == 0 ? near[i] : j == steps ? far[i] : null, b[j]);
                }
            }
            if (!closed)
            {
                foreach (List<Vec3> f in Fan(rings[0])) { f.Reverse(); faces.Add(f); }
                foreach (List<Vec3> f in Fan(rings[rings.Count - 1])) faces.Add(f);
            }
            return Forms.Shut(faces);
        }

        static List<List<Vec3>> Fan(Vec3[] ring)
        {
            List<List<Vec3>> r = new List<List<Vec3>>();
            int k = ring.Length - 4;
            Vec3 v = ring[k + 2];
            for (int i = 0; i < k; i++) r.Add(new List<Vec3> { ring[i], ring[i + 1], v });
            r.Add(new List<Vec3> { ring[k], ring[k + 1], v });
            r.Add(new List<Vec3> { ring[k + 3], ring[0], v });
            return r;
        }

        List<Vec3> EndPlanes(int v, int seg)
        {
            List<Vec3> l = new List<Vec3>();
            int a = Sector(v, segs[seg].Left), b = Sector(v, segs[seg].Right);
            foreach (int i in Around(v))
            {
                if (Sector(v, i) == a || Sector(v, i) == b) continue;
                Vec3 n = Normal(i);
                bool have = false;
                foreach (Vec3 o in l) if (o.Dot(n) > 1 - 1e-6) have = true;
                if (!have) l.Add(n);
            }
            if (l.Count > 0 || at[v].Count > 2) return l;
            Vec3 out1 = segs[seg].V == v ? segs[seg].Way : -segs[seg].Way, na = Normal(segs[seg].Left), nb = Normal(segs[seg].Right);
            double most = 0.05;
            foreach (int i in Around(v))
            {
                Vec3 n = Normal(i);
                double lean = n.Dot(out1) * (segs[seg].Convex ? -1 : 1);
                if (lean <= most || Math.Max(n.Dot(na), n.Dot(nb)) > 0.985) continue;
                most = lean;
                l.Clear();
                l.Add(n);
            }
            return l;
        }

        Dictionary<int, List<int>> around;

        List<int> Around(int v)
        {
            if (around == null)
            {
                around = new Dictionary<int, List<int>>();
                for (int i = 0; i < T.Length; i++)
                {
                    if (!at.ContainsKey(T[i])) continue;
                    List<int> l;
                    if (!around.TryGetValue(T[i], out l)) around[T[i]] = l = new List<int>();
                    l.Add(i / 3);
                }
            }
            List<int> r;
            return around.TryGetValue(v, out r) ? r : new List<int>();
        }

        Vec3[] End(Profile p, Vec3 v, Vec3 outward, List<Vec3> planes, bool convex)
        {
            Vec3[] r = new Vec3[p.P.Length];
            bool stops = false;
            foreach (Vec3 n in planes) if (n.Dot(outward) < -0.05) stops = true;
            for (int k = 0; k < r.Length; k++)
            {
                double go = double.NaN;
                foreach (Vec3 n in planes)
                {
                    double d = n.Dot(outward);
                    if (stops ? d >= -0.05 : d <= 0.05) continue;
                    double t = (v - p.P[k]).Dot(n) / d;
                    if (double.IsNaN(go)) go = t;
                    else go = stops == convex ? Math.Min(go, t) : Math.Max(go, t);
                }
                if (double.IsNaN(go)) go = (v - p.P[k]).Dot(outward);
                if (stops != convex) go += 0.05;
                r[k] = p.P[k] + outward * go;
            }
            return r;
        }

        List<Solid> Build(Run run, double r, bool chamfer, int steps, out bool fits)
        {
            fits = true;
            List<Solid> made = new List<Solid>();
            int n = run.Segs.Count;
            Profile[] p = new Profile[n];
            Track track = new Track { Closed = run.Closed };
            List<int> keep = new List<int>();
            for (int i = 0; i < n; i++)
            {
                Seg q = segs[run.Segs[i]];
                p[i] = Cut(run.Segs[i], run.Forward[i], At(run.Segs[i], r), chamfer, steps, null);
                track.Add(p[i].Fits, track.Total, q.Length, Normal(run.Forward[i] ? q.Left : q.Right), Normal(run.Forward[i] ? q.Right : q.Left));
                track.Total += q.Length;
                if (p[i].Fits) keep.Add(i);
            }
            bool stub = !track.Bridged(r);
            if (stub && lax && keep.Count == 0) return made;
            if (stub && !lax) { fits = false; return made; }
            if (!run.Closed && !stub)
            {
                int from = keep[0], to = keep[keep.Count - 1];
                for (int i = from - 1; i >= 0 && !run.First.HasValue && Carried(run, p, from, i); i--) keep.Insert(0, i);
                for (int i = to + 1; i < n && !run.Last.HasValue && Carried(run, p, to, i); i++) keep.Add(i);
            }
            if (run.First.HasValue) while (keep.Count > 1 && (V[run.Points[keep[0] + 1]] - run.First.Value).Dot(p[keep[0]].Way) <= 1e-6) keep.RemoveAt(0);
            if (run.Last.HasValue) while (keep.Count > 1 && (run.Last.Value - V[run.Points[keep[keep.Count - 1]]]).Dot(p[keep[keep.Count - 1]].Way) <= 1e-6) keep.RemoveAt(keep.Count - 1);
            if (keep.Count == 1 && run.First.HasValue && run.Last.HasValue && (run.Last.Value - run.First.Value).Length < 1e-4)
            {
                run.Head = run.Tail = Tip(run, p, keep[0], 0, run.First, At(run.Segs[keep[0]], r), chamfer, steps, null);
                return made;
            }
            double usual = 0;
            foreach (int q in run.Segs) usual += segs[q].Length / n;
            Dictionary<long, Vec3[]> known = new Dictionary<long, Vec3[]>(MinGent.Workspace.LongKeys.Mixed);
            List<Vec3[]> rings = new List<Vec3[]>();
            List<Trim> trims = new List<Trim>();
            while (true)
            {
                rings.Clear();
                trims.Clear();
                int count = keep.Count;
                for (int i = run.Closed ? 0 : 1; i < count; i++)
                {
                    int a = keep[(i - 1 + count) % count], b = keep[i];
                    long key = Surface.Key(a, b);
                    Vec3[] ring;
                    if (!known.TryGetValue(key, out ring)) known[key] = ring = Joint(run, p, a, b, (At(run.Segs[a], r) + At(run.Segs[b], r)) / 2, chamfer, steps, usual);
                    rings.Add(ring);
                }
                if (!run.Closed)
                {
                    rings.Insert(0, stub && !p[0].Fits ? Stub(p[keep[0]], V[run.Points[keep[0]]]) : Tip(run, p, keep[0], 0, run.First, At(run.Segs[keep[0]], r), chamfer, steps, trims));
                    rings.Add(stub && !p[n - 1].Fits ? Stub(p[keep[count - 1]], V[run.Points[keep[count - 1] + 1]]) : Tip(run, p, keep[count - 1], n, run.Last, At(run.Segs[keep[count - 1]], r), chamfer, steps, trims));
                }
                int drop = -1;
                double least = 2;
                for (int i = 0; i < count; i++)
                {
                    Vec3[] a = rings[i], b = rings[(i + 1) % rings.Count];
                    Vec3 way = p[keep[i]].Way;
                    double go = double.MaxValue, length = (b[steps + 2] - a[steps + 2]).Dot(way);
                    for (int k = 0; k <= steps; k++) go = Math.Min(go, (b[k] - a[k]).Dot(way));
                    if (go >= 1e-6) continue;
                    double lasts = length <= 0 ? 0 : length / (length - go);
                    if (lasts < least) { least = lasts; drop = i; }
                }
                if (drop < 0) break;
                if (count <= (run.Closed ? 3 : 1)) { fits = false; return made; }
                keep.RemoveAt(drop);
            }
            run.Head = rings[0];
            run.Tail = rings[rings.Count - 1];
            for (int i = keep.Count - 1; i >= 0; i--)
            {
                Profile o = p[keep[i]];
                if (part != null && Slanted(run, i, keep)) continue;
                Vec3[] a = rings[i], b = rings[(i + 1) % rings.Count];
                double from = double.MinValue, to = double.MaxValue, bendA = 0, bendB = 0, room = 1.5 * Width(run.Segs[keep[i]], r, chamfer);
                for (int k = 0; k <= steps; k++)
                {
                    from = Math.Max(from, (a[k] - o.P[k]).Dot(o.Way));
                    to = Math.Min(to, (b[k] - o.P[k]).Dot(o.Way));
                    bendA = Math.Max(bendA, (a[k] - o.P[k]).Cross(o.Way).Length);
                    bendB = Math.Max(bendB, (b[k] - o.P[k]).Cross(o.Way).Length);
                }
                if (to - from < 4 * room) continue;
                foreach (double go in new[] { bendB > 0.004 * r ? to - room : double.NaN, bendA > 0.004 * r ? from + room : double.NaN })
                {
                    if (double.IsNaN(go)) continue;
                    rings.Insert(i + 1, Array.ConvertAll(o.P, delegate(Vec3 q) { return q + o.Way * go; }));
                    keep.Insert(i + 1, keep[i]);
                }
            }
            Solid tube = Tube(rings, run.Closed, steps, keep.ConvertAll(delegate(int k) { return Skin(run.Segs[k], run.Forward[k]); }), keep.ConvertAll(delegate(int k) { return Skin(run.Segs[k], !run.Forward[k]); }));
            foreach (Trim t in trims) tube = t.On(tube);
            made.Add(tube);
            return made;
        }

        bool Slanted(Run run, int i, List<int> keep)
        {
            double mine = part[run.Segs[keep[i]]];
            int n = keep.Count;
            return (run.Closed || i > 0) && Math.Abs(part[run.Segs[keep[(i - 1 + n) % n]]] - mine) > 0.004 || (run.Closed || i < n - 1) && Math.Abs(part[run.Segs[keep[(i + 1) % n]]] - mine) > 0.004;
        }

        bool Carried(Run run, Profile[] p, int from, int to)
        {
            Seg g = segs[run.Segs[from]], h = segs[run.Segs[to]];
            bool f = run.Forward[from], t = run.Forward[to];
            Vec3 a = Normal(f ? g.Left : g.Right), b = Normal(f ? g.Right : g.Left), c = Normal(t ? h.Left : h.Right), d = Normal(t ? h.Right : h.Left), way = t ? h.Way : -h.Way, mid = (V[h.U] + V[h.V]) / 2;
            double dot = a.Dot(b), det = 1 - dot * dot;
            if (det < 0.02 || Math.Abs(dot - c.Dot(d)) > 0.1) return false;
            Func<Vec3, Vec3> move = delegate(Vec3 q)
            {
                Vec3 o = q - p[from].Edge;
                double x = o.Dot(a), y = o.Dot(b);
                return mid + c * ((x - dot * y) / det) + d * ((y - dot * x) / det) + way * o.Dot(p[from].Way);
            };
            p[to] = new Profile { Way = way, Edge = mid, Center = move(p[from].Center), P = Array.ConvertAll(p[from].P, delegate(Vec3 q) { return move(q); }) };
            return true;
        }

        static Vec3[] Stub(Profile p, Vec3 at) { return Array.ConvertAll(p.P, delegate(Vec3 q) { return q + p.Way * (at - q).Dot(p.Way); }); }

        Vec3[] Tip(Run run, Profile[] p, int i, int point, Vec3? ball, double r, bool chamfer, int steps, List<Trim> trims)
        {
            if (ball.HasValue)
            {
                Vec3[] ring = Cut(run.Segs[i], run.Forward[i], r, chamfer, steps, ball).P;
                Level(ring, ball.Value, p[i], steps);
                return ring;
            }
            int id = run.Points[point], seg = run.Segs[point == 0 ? 0 : run.Segs.Count - 1];
            Vec3 v = V[id], outward = point == 0 ? -p[i].Way : p[i].Way;
            if (fades != null && fades.Contains(Surface.Key(seg, id))) return Array.ConvertAll(p[i].P, delegate(Vec3 q) { return v + (q - p[i].Edge) * 0.001 - outward * 2e-4; });
            if (at[id].Count == 1) return Array.ConvertAll(p[i].P, delegate(Vec3 q) { return v + (q - p[i].Edge) * 0.01; });
            List<Vec3> planes = EndPlanes(id, seg);
            Vec3[] end = End(p[i], v, outward, planes, run.Convex);
            bool stops = planes.Exists(delegate(Vec3 n) { return n.Dot(outward) < -0.05; });
            int a = Sector(id, segs[seg].Left), b = Sector(id, segs[seg].Right), other = -1;
            foreach (int t in Around(id))
            {
                int q = Sector(id, t);
                if (q == a || q == b || q == other) continue;
                if (other >= 0) return end;
                other = q;
            }
            if (other < 0) return end;
            MeshIndex wall = Wall(id, other);
            {
                Trim trim = new Trim { Stops = stops };
                double[] go = new double[end.Length];
                double most = double.MinValue, bend = 0, far = 0.1;
                foreach (Vec3 q in end) far = Math.Max(far, 1.2 * (q - v).Length + 0.1);
                bool plain = trim.Fan(wall.Mesh, v, far);
                for (int k = 0; k < end.Length; k++)
                {
                    if (plain)
                    {
                        Vec3 from = end[k] - outward * (stops != run.Convex ? 0.05 : 0);
                        go[k] = trim.Reach(from, outward);
                        bend = Math.Max(bend, Math.Abs(go[k]));
                        trim.Hits.Add(from + outward * go[k]);
                        most = Math.Max(most, (from - v).Dot(outward) + go[k]);
                        continue;
                    }
                    Vec3 q = end[k] - outward * (stops != run.Convex ? 0.05 : 0), hit;
                    for (int round = 0; round < 4; round++)
                    {
                        int tri;
                        if (!wall.Nearest(q + outward * go[k], 3 * r + 1, out hit, out tri)) break;
                        Vec3 n = wall.Mesh.Normal(tri), on = wall.Mesh.Vertices[wall.Mesh.Triangles[tri][0]];
                        double lean = n.Dot(outward);
                        if (stops ? lean > -0.05 : lean < 0.05) break;
                        double t = (on - q).Dot(n) / lean;
                        if (Math.Abs(t) > 2 * r + 1) break;
                        trim.Add(n, on);
                        if (Math.Abs(t - go[k]) < 1e-9) break;
                        go[k] = t;
                    }
                    bend = Math.Max(bend, Math.Abs(go[k]));
                    trim.Hits.Add(q + outward * go[k]);
                    most = Math.Max(most, (q - v).Dot(outward) + go[k]);
                }
                if (bend < 1e-4 || !plain && !trim.Settle()) return end;
                bool flush = stops == run.Convex;
                for (int k = 0; k < end.Length; k++) end[k] = end[k] + outward * (flush ? most + 0.1 + 0.1 * r - (end[k] - v).Dot(outward) : go[k] + 0.05 * r);
                trim.Hits.AddRange(end);
                if (flush && trims != null) trims.Add(trim);
            }
            return end;
        }

        MeshIndex Wall(int v, int sector)
        {
            HashSet<int> have = new HashSet<int>();
            Queue<int> go = new Queue<int>();
            foreach (int t in Around(v)) if (Sector(v, t) == sector && have.Add(t)) go.Enqueue(t);
            while (go.Count > 0)
            {
                int t = go.Dequeue();
                for (int k = 0; k < 3; k++)
                {
                    int o = beside[3 * t + k];
                    if (o < 0 || have.Contains(o)) continue;
                    Vec3 a = V[T[3 * o]], b = V[T[3 * o + 1]], c = V[T[3 * o + 2]], near = Vec3.Max(Vec3.Min(a, Vec3.Min(b, c)), Vec3.Min(Vec3.Max(a, Vec3.Max(b, c)), V[v]));
                    if ((near - V[v]).Length > 4 * size + 2) continue;
                    have.Add(o);
                    go.Enqueue(o);
                }
            }
            return Index(have);
        }

        sealed class Trim
        {
            public bool Stops;
            public readonly List<Vec3> Hits = new List<Vec3>();
            readonly List<Vec3> n = new List<Vec3>(), on = new List<Vec3>();
            bool bulges;

            public void Add(Vec3 normal, Vec3 point)
            {
                for (int i = 0; i < n.Count; i++) if (n[i].Dot(normal) > 1 - 1e-9 && Math.Abs(normal.Dot(on[i] - point)) < 1e-6) return;
                n.Add(normal);
                on.Add(point);
            }

            public bool Fan(Mesh wall, Vec3 v, double far)
            {
                List<Vec3> near = new List<Vec3>();
                for (int i = 0; i < wall.Triangles.Count; i++)
                {
                    int[] t = wall.Triangles[i];
                    Vec3 a = wall.Vertices[t[0]], b = wall.Vertices[t[1]], c = wall.Vertices[t[2]], w = (b - a).Cross(c - a);
                    if (w.Length < 1e-9 || Apart(v, a, b, c) > far) continue;
                    Add(wall.Normal(i), a);
                    near.Add(a);
                    near.Add(b);
                    near.Add(c);
                }
                bool under = true, over = true;
                for (int i = 0; i < n.Count; i++)
                    foreach (Vec3 p in near)
                    {
                        double d = n[i].Dot(p - on[i]);
                        if (d > 1e-4) under = false;
                        if (d < -1e-4) over = false;
                    }
                bulges = under;
                if (under || over) return true;
                n.Clear();
                on.Clear();
                return false;
            }

            static double Apart(Vec3 p, Vec3 a, Vec3 b, Vec3 c)
            {
                Vec3 lo = Vec3.Min(a, Vec3.Min(b, c)), hi = Vec3.Max(a, Vec3.Max(b, c));
                return (Vec3.Max(lo, Vec3.Min(hi, p)) - p).Length;
            }

            public double Reach(Vec3 from, Vec3 way)
            {
                bool last = Stops == bulges;
                double go = double.NaN, back = double.NaN;
                for (int i = 0; i < n.Count; i++)
                {
                    double lean = n[i].Dot(way), t = (on[i] - from).Dot(n[i]) / lean;
                    if (Math.Abs(lean) < 0.02) continue;
                    if (Stops ? lean < 0 : lean > 0) go = double.IsNaN(go) ? t : last ? Math.Max(go, t) : Math.Min(go, t);
                    else back = double.IsNaN(back) ? t : last ? Math.Min(back, t) : Math.Max(back, t);
                }
                if (double.IsNaN(go)) return 0;
                return last && back < go ? (go + back) / 2 : go;
            }

            public bool Settle()
            {
                bool under = true, over = true;
                for (int i = 0; i < n.Count; i++)
                    foreach (Vec3 h in Hits)
                    {
                        double d = n[i].Dot(h - on[i]);
                        if (d > 1e-3) under = false;
                        if (d < -1e-3) over = false;
                    }
                bulges = under;
                return under || over;
            }

            public Solid On(Solid tube)
            {
                Vec3 lo = Hits[0], hi = lo;
                foreach (Vec3 h in Hits) { lo = Vec3.Min(lo, h); hi = Vec3.Max(hi, h); }
                Vec3 m = new Vec3(0.05, 0.05, 0.05) + (hi - lo) * 0.05;
                lo = lo - m;
                hi = hi + m;
                Vec3[] c = new Vec3[8];
                for (int i = 0; i < 8; i++) c[i] = new Vec3((i & 1) == 0 ? lo.X : hi.X, (i & 2) == 0 ? lo.Y : hi.Y, (i & 4) == 0 ? lo.Z : hi.Z);
                List<List<Vec3>> faces = new List<List<Vec3>>();
                foreach (int[] f in new[] { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 6, 7, 3 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 } }) faces.Add(new List<Vec3> { c[f[0]], c[f[1]], c[f[2]], c[f[3]] });
                Solid room = Forms.Shut(faces);
                for (int i = 0; i < n.Count; i++) faces = Clip(faces, bulges ? n[i] : -n[i], on[i]);
                if (faces.Count < 4) return tube;
                Solid block = Forms.Shut(faces);
                return tube.Difference(bulges == Stops ? block : room.Difference(block));
            }

            static List<List<Vec3>> Clip(List<List<Vec3>> faces, Vec3 n, Vec3 on)
            {
                List<List<Vec3>> r = new List<List<Vec3>>();
                List<Vec3> rim = new List<Vec3>();
                foreach (List<Vec3> f in faces)
                {
                    List<Vec3> g = new List<Vec3>();
                    for (int i = 0; i < f.Count; i++)
                    {
                        Vec3 a = f[i], b = f[(i + 1) % f.Count];
                        double da = n.Dot(a - on), db = n.Dot(b - on);
                        if (Math.Abs(da) < 1e-9) da = 0;
                        if (Math.Abs(db) < 1e-9) db = 0;
                        if (da <= 0) g.Add(a);
                        if (da == 0) rim.Add(a);
                        if (da * db >= 0) continue;
                        Vec3 x = da < db ? a + (b - a) * (da / (da - db)) : b + (a - b) * (db / (db - da));
                        g.Add(x);
                        rim.Add(x);
                    }
                    if (g.Count > 2) r.Add(g);
                }
                List<Vec3> ring = new List<Vec3>();
                foreach (Vec3 p in rim) if (!ring.Exists(delegate(Vec3 o) { return (o - p).Length < 1e-7; })) ring.Add(p);
                if (ring.Count < 3 || r.Count == faces.Count && ring.Count == 0) return r;
                Vec3 m = new Vec3(0, 0, 0), u = Math.Abs(n.X) < 0.6 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0);
                foreach (Vec3 p in ring) m = m + p / ring.Count;
                u = n.Cross(u).Normalized;
                Vec3 w = n.Cross(u);
                ring.Sort(delegate(Vec3 p, Vec3 q) { return Math.Atan2((p - m).Dot(w), (p - m).Dot(u)).CompareTo(Math.Atan2((q - m).Dot(w), (q - m).Dot(u))); });
                r.Add(ring);
                return r;
            }
        }

        Vec3[] Joint(Run run, Profile[] p, int ia, int ib, double r, bool chamfer, int steps, double usual)
        {
            Profile a = p[ia], b = p[ib];
            int n = p.Length, m = a.P.Length;
            Vec3 v = V[run.Points[ib]], cross = (a.Way + b.Way).Normalized;
            if ((ia + 1) % n != ib)
            {
                Vec3 e = V[run.Points[(ia + 1) % run.Points.Count]], w = v - e;
                double c = a.Way.Dot(b.Way), det = 1 - c * c;
                if (det > 0.007)
                {
                    double x = (w.Dot(a.Way) - c * w.Dot(b.Way)) / det, y = (c * w.Dot(a.Way) - w.Dot(b.Way)) / det;
                    v = (e + a.Way * x + v + b.Way * y) / 2;
                }
                else v = (e + v) / 2;
            }
            Vec3[] ring = new Vec3[m];
            double da = a.Way.Dot(cross), db = b.Way.Dot(cross), apart = 0;
            for (int k = 0; k < m; k++)
            {
                Vec3 x = a.P[k] + a.Way * ((v - a.P[k]).Dot(cross) / da), y = b.P[k] + b.Way * ((v - b.P[k]).Dot(cross) / db);
                ring[k] = (x + y) / 2;
                if (k <= steps) apart = Math.Max(apart, (x - y).Length);
            }
            if (apart <= 0.002 * r + 1e-4 || a.Way.Dot(b.Way) < 0.94) return ring;
            Profile q = Cut(run.Segs[ib], run.Forward[ib], r, chamfer, steps, null, v, Heading(run, ib, Math.Max(0.5 * r, 1.5 * usual)));
            return q.Fits ? q.P : ring;
        }

        static void Level(Vec3[] ring, Vec3 center, Profile p, int steps)
        {
            for (int k = steps + 1; k < ring.Length; k++) ring[k] = ring[k] + p.Way * (center - ring[k]).Dot(p.Way);
        }

        bool Corner(int v, List<int> ids, double r, bool convex, out Vec3 center)
        {
            center = V[v];
            List<int> faces = new List<int>();
            List<MeshIndex> skin = new List<MeshIndex>();
            foreach (int id in ids)
                for (int k = 0; k < 2; k++)
                {
                    int t = k == 0 ? segs[id].Left : segs[id].Right;
                    if (faces.Exists(delegate(int o) { return Sector(v, o) == Sector(v, t); })) continue;
                    faces.Add(t);
                    skin.Add(Skin(id, k == 0));
                }
            if (faces.Count != 3) return false;
            Vec3 a = Normal(faces[0]), b = Normal(faces[1]), c = Normal(faces[2]);
            double det = a.Dot(b.Cross(c)), side = convex ? 1 : -1;
            if (Math.Abs(det) < 0.05) return false;
            center = V[v] - (b.Cross(c) + c.Cross(a) + a.Cross(b)) * (side * r / det);
            for (int i = 0; i < 12; i++)
            {
                Vec3[] q = new Vec3[3], g = new Vec3[3];
                double[] off = new double[3];
                double worst = 0;
                bool all = true;
                for (int k = 0; k < 3; k++)
                {
                    if (!Touch(skin[k], center, r, side, out q[k])) all = false;
                    off[k] = r - (q[k] - center).Length;
                    g[k] = (center - q[k]).Normalized;
                    worst = Math.Max(worst, Math.Abs(off[k]));
                }
                if (worst < 1e-7) return all;
                double d = g[0].Dot(g[1].Cross(g[2]));
                if (Math.Abs(d) < 0.02) return false;
                Vec3 move = (g[1].Cross(g[2]) * off[0] + g[2].Cross(g[0]) * off[1] + g[0].Cross(g[1]) * off[2]) / d;
                if (move.Length > r) return false;
                center = center + move;
                if (i == 11) return all && worst < 0.01 * r;
            }
            return true;
        }

        Solid Ball(int v, Vec3 c, double r, bool convex, List<Vec3[]> ends, int steps)
        {
            List<Vec3> touch = new List<Vec3>();
            foreach (Vec3[] e in ends) foreach (Vec3 p in new[] { e[0], e[steps] }) { bool have = false; foreach (Vec3 o in touch) if ((o - p).Length < 1e-4 * r + 1e-6) have = true; if (!have) touch.Add(p); }
            if (touch.Count != 3) return null;
            Vec3 u1 = (touch[0] - c).Normalized, u2 = (touch[1] - c).Normalized, u3 = (touch[2] - c).Normalized;
            List<List<Vec3>> faces = Cap(c, r, u1, u2, u3, steps);
            Vec3 tip = V[v] + (V[v] - c).Normalized * 0.05;
            double more = 0.02;
            foreach (Vec3[] e in ends) more = Math.Max(more, Math.Max((e[steps + 1] - e[steps]).Length, (e[steps + 3] - e[0]).Length));
            tip = V[v] + (V[v] - c) * (more / r);
            Vec3[] lid = new Vec3[3];
            for (int k = 0; k < 3; k++) lid[k] = touch[k] + (touch[k] - c).Normalized * more;
            foreach (Vec3[] e in ends)
            {
                int a = Which(touch, e[0]), b = Which(touch, e[steps]);
                Vec3[] ring = (Vec3[])e.Clone();
                ring[0] = touch[a];
                ring[steps] = touch[b];
                for (int k = 1; k < steps; k++) ring[k] = c + Swing((touch[a] - c).Normalized, (touch[b] - c).Normalized, (double)k / steps) * r;
                ring[steps + 1] = lid[b];
                ring[steps + 3] = lid[a];
                foreach (List<Vec3> f in Fan(ring)) faces.Add(f);
                faces.Add(new List<Vec3> { lid[a], ring[steps + 2], tip });
                faces.Add(new List<Vec3> { lid[b], ring[steps + 2], tip });
            }
            return Forms.Shut(Forms.Aligned(faces));
        }

        static List<List<Vec3>> Cap(Vec3 c, double r, Vec3 u1, Vec3 u2, Vec3 u3, int steps)
        {
            double d1 = u2.Dot(u3), d2 = u3.Dot(u1), d3 = u1.Dot(u2);
            if (d2 < d1 && d2 <= d3) { Vec3 t = u1; u1 = u2; u2 = u3; u3 = t; }
            else if (d3 < d1 && d3 < d2) { Vec3 t = u1; u1 = u3; u3 = u2; u2 = t; }
            List<Vec3> u = new List<Vec3>();
            List<int[]> tris = new List<int[]>();
            for (int j = 0; j <= steps; j++)
            {
                Vec3 a = Swing(u1, u2, (double)j / steps), b = Swing(u1, u3, (double)j / steps);
                for (int i = 0; i <= j; i++) u.Add(j == 0 ? u1 : Swing(a, b, (double)i / j));
            }
            for (int j = 0; j < steps; j++)
                for (int i = 0; i <= j; i++)
                {
                    int at = j * (j + 1) / 2 + i, down = at + j + 1;
                    tris.Add(new[] { at, down, down + 1 });
                    if (i < j) tris.Add(new[] { at, down + 1, at + 1 });
                }
            Vec3 mid = u1 + u2 + u3;
            if ((u2 - u1).Cross(u3 - u1).Dot(mid) < 0) foreach (int[] t in tris) { int x = t[1]; t[1] = t[2]; t[2] = x; }
            bool moved = true;
            for (int round = 0; round < 4 * steps && moved; round++)
            {
                moved = false;
                Dictionary<long, int> by = new Dictionary<long, int>(MinGent.Workspace.LongKeys.Mixed);
                for (int i = 0; i < tris.Count; i++) for (int k = 0; k < 3; k++) by[Surface.Key(tris[i][k], tris[i][(k + 1) % 3])] = i;
                bool[] busy = new bool[tris.Count];
                for (int i = 0; i < tris.Count; i++)
                    for (int k = 0; k < 3 && !busy[i]; k++)
                    {
                        int a = tris[i][k], b = tris[i][(k + 1) % 3], p = tris[i][(k + 2) % 3], o;
                        if (!by.TryGetValue(Surface.Key(b, a), out o) || busy[o] || o == i) continue;
                        int q = tris[o][0] != a && tris[o][0] != b ? tris[o][0] : tris[o][1] != a && tris[o][1] != b ? tris[o][1] : tris[o][2];
                        if ((u[b] - u[a]).Cross(u[p] - u[a]).Dot(u[q] - u[a]) <= 1e-12) continue;
                        tris[i] = new[] { p, q, b };
                        tris[o] = new[] { q, p, a };
                        busy[i] = busy[o] = moved = true;
                    }
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            foreach (int[] t in tris) faces.Add(new List<Vec3> { c + u[t[0]] * r, c + u[t[1]] * r, c + u[t[2]] * r });
            return faces;
        }

        static int Which(List<Vec3> l, Vec3 p)
        {
            int best = 0;
            for (int i = 1; i < l.Count; i++) if ((l[i] - p).Length < (l[best] - p).Length) best = i;
            return best;
        }

        sealed class Stop
        {
            public Chain C;
            public bool AtEnd;
        }

        List<List<Chain>> Clusters(List<Chain> list, List<Chain[]> clash)
        {
            Dictionary<int, int> by = new Dictionary<int, int>();
            int[] p = new int[list.Count];
            for (int i = 0; i < p.Length; i++) p[i] = i;
            for (int i = 0; i < p.Length; i++)
                foreach (int v in list[i].Points)
                {
                    int o;
                    if (by.TryGetValue(v, out o)) { int a = Surface.Root(p, i), b = Surface.Root(p, o); if (a != b) p[a] = b; }
                    else by[v] = i;
                }
            foreach (Chain[] c in clash) { int a = Surface.Root(p, list.IndexOf(c[0])), b = Surface.Root(p, list.IndexOf(c[1])); if (a != b) p[a] = b; }
            Dictionary<int, List<Chain>> r = new Dictionary<int, List<Chain>>();
            for (int i = 0; i < p.Length; i++)
            {
                List<Chain> l;
                int q = Surface.Root(p, i);
                if (!r.TryGetValue(q, out l)) r[q] = l = new List<Chain>();
                l.Add(list[i]);
            }
            return new List<List<Chain>>(r.Values);
        }

        sealed class Band
        {
            public Chain C;
            public readonly List<int> Segs = new List<int>();
            public readonly List<double> Wide = new List<double>(), Own = new List<double>();
            public readonly List<Vec3> Marks = new List<Vec3>(), Spots = new List<Vec3>(), Walls = new List<Vec3>(), Backs = new List<Vec3>();
        }

        sealed class Track
        {
            public bool Closed;
            public double Total;
            readonly List<bool> fits = new List<bool>();
            readonly List<double> from = new List<double>(), to = new List<double>();
            readonly List<Vec3> a = new List<Vec3>(), b = new List<Vec3>();

            public void Add(bool ok, double start, double length, Vec3 left, Vec3 right)
            {
                fits.Add(ok);
                from.Add(start);
                to.Add(start + length);
                a.Add(left);
                b.Add(right);
            }

            public bool Bridged(double r)
            {
                int n = fits.Count, first = fits.IndexOf(true), last = fits.LastIndexOf(true);
                if (first < 0) return false;
                if (!Closed && (first > 0 && from[first] > 2.5 * r || last < n - 1 && Total - to[last] > 2.5 * r)) return false;
                for (int i = first; i < (Closed ? first + n : last); i++)
                {
                    if (!fits[i % n] || fits[(i + 1) % n]) continue;
                    int j = i + 1;
                    while (!fits[j % n]) j++;
                    double gap = from[j % n] - to[i % n];
                    if (gap < -1e-6 || j % n == i % n) gap += Total;
                    if (gap > 5 * r || a[i % n].Dot(a[j % n]) < -0.9 || b[i % n].Dot(b[j % n]) < -0.9) return false;
                }
                return true;
            }
        }

        double Eaten(int seg, int other, int v, int w, double r, bool chamfer)
        {
            Seg g = segs[seg], h = segs[other];
            Vec3 a = g.U == v ? g.Way : -g.Way, b = h.U == w ? h.Way : -h.Way;
            if (v != w && sheet == null) Sheets();
            int m = v != w ? sheet[h.Left] : Sector(v, h.Left), n = v != w ? sheet[h.Right] : Sector(v, h.Right);
            double worst = 0;
            for (int k = 0; k < 2; k++)
            {
                int face = k == 0 ? g.Left : g.Right;
                int own = v != w ? sheet[face] : Sector(v, face);
                if (own != m && own != n) continue;
                Vec3 up = Normal(face), over = Normal(k == 0 ? g.Right : g.Left);
                double dot = up.Dot(over), cos = a.Dot(b);
                Vec3 inward = (over - up * dot) * (g.Convex ? -1 : 1);
                if (inward.Dot(b) <= 1e-9) continue;
                double sin = Math.Sqrt(Math.Max(1e-9, 1 - cos * cos));
                worst = Math.Max(worst, (Width(other, r, chamfer) + Width(seg, r, chamfer) * cos) / sin);
            }
            return worst;
        }

        double[] part;
        bool shrunk;
        double At(int seg, double r) { return part == null ? r : r * part[seg]; }

        double Width(int seg, double r, bool chamfer)
        {
            double dot = Normal(segs[seg].Left).Dot(Normal(segs[seg].Right));
            return chamfer ? r : r * Math.Sqrt(Math.Max(0, 1 - dot) / Math.Max(1e-9, 1 + dot));
        }

        static IEnumerable<int> EndsOf(Chain c)
        {
            if (c.Closed) yield break;
            yield return 0;
            yield return c.Points.Count - 1;
        }

        int SegAt(Chain c, int end) { return c.Segs[end == 0 ? 0 : c.Segs.Count - 1]; }

        bool lax;
        double asked, detail = 5;
        HashSet<int> tips;

        bool AtCorner(Vec3 p, double r)
        {
            if (tips == null)
            {
                tips = new HashSet<int>();
                foreach (Chain c in chains) foreach (int e in EndsOf(c)) tips.Add(c.Points[e]);
            }
            foreach (int v in tips) if ((V[v] - p).Length < 4 * r) return true;
            return false;
        }

        List<Chain> Misfits(List<Chain> group, double wish, bool chamfer, List<Vec3> odd = null, List<Chain> only = null, Dictionary<Chain, double> own = null, List<Chain[]> clash = null)
        {
            HashSet<Chain> bad = new HashSet<Chain>();
            List<Band> bands = new List<Band>();
            Dictionary<long, double> links = new Dictionary<long, double>(LongKeys.Mixed);
            foreach (Chain c in group)
            {
                if (c.Closed || c.Length > 0.5 * wish) continue;
                int u = c.Points[0], v = c.Points[c.Points.Count - 1];
                links[Surface.Key(u, v)] = links[Surface.Key(v, u)] = c.Length;
            }
            foreach (Chain c in group)
            {
                Band[] both = { new Band { C = c }, new Band { C = c } };
                double r = own != null && own.ContainsKey(c) ? own[c] : wish;
                if (c.Wings == null) Spread(c);
                int hop = Math.Max(1, c.Segs.Count / 24);
                Track track = new Track { Closed = c.Closed, Total = c.Length };
                double walked = 0;
                for (int i = 0; i < c.Segs.Count; i++)
                {
                    Seg g = segs[c.Segs[i]];
                    Profile p = i % hop == 0 || g.Length > 1.5 * c.Length / c.Segs.Count ? Cut(c.Segs[i], true, r, chamfer, 1, null) : null;
                    bool local = p != null && !p.Fits && odd != null && AtCorner(V[g.U], r) && AtCorner(V[g.V], r);
                    if (local && only.Contains(c)) { odd.Add(V[g.U]); odd.Add(V[g.V]); }
                    if (p != null) track.Add(p.Fits || local, walked, g.Length, Normal(g.Left), Normal(g.Right));
                    walked += g.Length;
                    if (p != null && !p.Fits) p = null;
                    for (int k = 0; k < 2; k++)
                    {
                        Band b = both[(k == 0) == along[c.Segs[i]] ? 0 : 1];
                        b.Segs.Add(c.Segs[i]);
                        double wide = p != null ? Gap(c.Segs[i], p.P[k]) : b.Wide.Count > 0 ? b.Wide[b.Wide.Count - 1] : 0;
                        b.Wide.Add(wide);
                        b.Walls.Add(Normal(k == 0 ? g.Right : g.Left));
                        if (p == null) continue;
                        b.Backs.Add(b.Walls[b.Walls.Count - 1]);
                        b.Own.Add(wide);
                        b.Marks.Add(p.P[k]);
                        b.Spots.Add(p.Edge);
                    }
                }
                if (!track.Bridged(r)) { bad.Add(c); if (clash != null) clash.Add(new[] { c, c }); }
                bands.AddRange(both);
            }
            List<List<Band>> meet = new List<List<Band>>();
            Dictionary<int, List<int>> on = new Dictionary<int, List<int>>();
            for (int i = 0; i < bands.Count; i++)
            {
                meet.Add(new List<Band> { bands[i] });
                foreach (int t in bands[i].C.Wings[i % 2].Tris.Keys)
                {
                    List<int> l;
                    if (!on.TryGetValue(t, out l)) on[t] = l = new List<int>(2);
                    l.Add(i);
                }
            }
            HashSet<long> pairs = new HashSet<long>(LongKeys.Mixed);
            foreach (List<int> l in on.Values)
                foreach (int i in l)
                    foreach (int j in l)
                        if (i != j && pairs.Add(Surface.Key(i, j))) meet[i].Add(bands[j]);
            foreach (List<Band> l in meet)
            {
                Band b = l[0];
                {
                    if (clash == null && bad.Contains(b.C)) continue;
                    double mine = own != null && own.ContainsKey(b.C) ? own[b.C] : wish;
                    foreach (Band o in l)
                    {
                        double r = Math.Max(mine, own != null && own.ContainsKey(o.C) ? own[o.C] : wish);
                        List<KeyValuePair<Vec3, double>> skip = new List<KeyValuePair<Vec3, double>>();
                        if (o != b)
                            foreach (int e in EndsOf(b.C))
                                foreach (int q in EndsOf(o.C))
                                {
                                    int u = b.C.Points[e], v = o.C.Points[q];
                                    double gap = 0;
                                    if (u != v && !links.TryGetValue(Surface.Key(u, v), out gap)) continue;
                                    skip.Add(new KeyValuePair<Vec3, double>(V[u], 1.1 * (Eaten(SegAt(b.C, e), SegAt(o.C, q), u, v, r, chamfer) + gap) + 0.02 * r));
                                    if (u != v) skip.Add(new KeyValuePair<Vec3, double>(V[v], gap));
                                }
                        for (int m = 0; m < b.Marks.Count; m++)
                        {
                            bool met = false;
                            foreach (KeyValuePair<Vec3, double> s in skip) if ((b.Spots[m] - s.Key).Length < s.Value) met = true;
                            if (met || !Near(o, b.Marks[m], o == b ? b.Own[m] * 0.97 : double.MaxValue, b.Spots[m], b.Backs[m], skip)) continue;
                            if (odd != null && AtCorner(b.Spots[m], r)) { odd.Add(b.Spots[m]); odd.Add(b.Marks[m]); continue; }
                            bad.Add(b.C);
                            bad.Add(o.C);
                            if (clash != null) clash.Add(new[] { b.C, o.C });
                            break;
                        }
                    }
                }
            }
            return new List<Chain>(bad);
        }

        bool Near(Band band, Vec3 p, double most, Vec3 spot, Vec3 wall, List<KeyValuePair<Vec3, double>> corners)
        {
            for (int i = 0; i < band.Segs.Count; i++)
            {
                double limit = Math.Min(most, band.Wide[i] * 0.999 - 1e-6);
                if (limit <= 0) continue;
                Seg g = segs[band.Segs[i]];
                Vec3 a = spot - V[g.U];
                if (most < double.MaxValue && band.Walls[i].Dot(wall) > -0.5 && (a - g.Way * Math.Max(0, Math.Min(g.Length, a.Dot(g.Way)))).Length < 4 * limit) continue;
                a = p - V[g.U];
                double t = Math.Max(0, Math.Min(g.Length, a.Dot(g.Way)));
                Vec3 d = a - g.Way * t;
                if (d.Dot(d) >= limit * limit) continue;
                Vec3 at = V[g.U] + g.Way * t;
                if (!corners.Exists(delegate(KeyValuePair<Vec3, double> c) { return (c.Key - at).Length < 1e-6; })) return true;
            }
            return false;
        }

        double Gap(int seg, Vec3 p)
        {
            Vec3 a = V[segs[seg].U], d = segs[seg].Way;
            Vec3 q = p - a;
            return (q - d * q.Dot(d)).Length;
        }

        Dictionary<Chain, double> Sizes(List<Chain> list, double r, bool chamfer, List<string> notes, List<Vec3> odd)
        {
            Dictionary<Chain, double> size = new Dictionary<Chain, double>();
            int stay = 0, small = 0;
            double least = r, most = 0, worst = 0.97;
            Vec3 first = new Vec3(0, 0, 0);
            Chain tight = null;
            List<Chain[]> meet = new List<Chain[]>();
            if (Misfits(list, r, chamfer, null, null, null, meet).Count == 0)
            {
                double use = Misfits(list, 1.003 * r, chamfer).Count > 0 ? 0.998 * r : r;
                foreach (Chain c in list) size[c] = use;
                return size;
            }
            foreach (List<Chain> g in Clusters(list, meet))
            {
                List<Chain> left = g, bad = Misfits(left, r, chamfer);
                if (lax && bad.Count > 0)
                {
                    List<Vec3> spots = new List<Vec3>();
                    if (Misfits(left, r, chamfer, spots, bad).Count == 0) { odd.AddRange(spots); bad.Clear(); }
                }
                if (bad.Count == 0) { foreach (Chain c in left) size[c] = r; continue; }
                Dictionary<Chain, double> own = new Dictionary<Chain, double>();
                shrunk = true;
                foreach (Chain c in g) own[c] = r;
                List<Chain> all = new List<Chain>(g), sharp = new List<Chain>();
                for (int round = 0; round < 6; round++)
                {
                    List<Chain[]> clash = new List<Chain[]>();
                    if (Misfits(all, r, chamfer, null, null, own, clash).Count == 0) break;
                    foreach (List<Chain> weak in Yielding(clash))
                    {
                        List<Chain> near = all.FindAll(delegate(Chain o) { return weak.Contains(o) || weak.Exists(delegate(Chain c) { return new Box3(c.Lo, c.Hi).Overlaps(new Box3(o.Lo, o.Hi), 2.5 * r); }); });
                        double lo = 0, hi = own[weak[0]];
                        for (int i = 0; i < 7; i++)
                        {
                            double mid = (lo + hi) / 2;
                            foreach (Chain c in weak) own[c] = mid;
                            clash.Clear();
                            Misfits(near, r, chamfer, null, null, own, clash);
                            if (clash.Exists(delegate(Chain[] c) { return weak.Contains(c[0]) || weak.Contains(c[1]); })) hi = mid; else lo = mid;
                        }
                        double fits = Math.Floor(lo * (weak.TrueForAll(delegate(Chain c) { return c.Line; }) ? 99.8 : 97)) / 100;
                        foreach (Chain c in weak) if (round < 5 && fits >= 0.1) own[c] = fits; else { own.Remove(c); all.Remove(c); sharp.Add(c); }
                    }
                }
                double low = r;
                foreach (double s in own.Values) low = Math.Min(low, s);
                if (sharp.Count == 0 && low >= (chamfer ? 0.7 : 0.4) * r && Misfits(all, low, chamfer).Count == 0) foreach (Chain c in all) own[c] = low;
                foreach (Chain c in g)
                {
                    double part = own.ContainsKey(c) ? own[c] / r : 0;
                    if (part >= worst) continue;
                    worst = part;
                    tight = c;
                    first = V[c.Points[c.Points.Count / 2]];
                }
                stay += sharp.Count;
                foreach (double s in own.Values) if (s < 0.97 * r) { small++; least = Math.Min(least, s); most = Math.Max(most, s); }
                foreach (KeyValuePair<Chain, double> k in own) size[k.Key] = k.Value;
            }
            if (stay + small == 0) return size;
            double slim = tight == null ? 0 : Beside(tight, r, chamfer);
            string got = ModelCheck.Mm(least) + (most > least + 0.005 ? " to " + ModelCheck.Mm(most) : "") + " mm, the most that fits";
            notes.Add((chamfer ? "a chamfer of " : "a radius of ") + ModelCheck.Mm(r) + " mm doesn't fit " + (stay + small == 1 ? "the edge near " : (stay + small) + " edges, the first near ") + ModelCheck.P(first) + (slim > 0 ? ", where the face beside it is only " + ModelCheck.Mm(slim) + " mm wide" : "") + (small > 0 ? "; " + (stay + small == 1 ? "it got " : stay == 0 ? "they got " : small + " got ") + got : "") + (stay == 0 ? "" : small > 0 ? ", " + stay + (stay == 1 ? " stays" : " stay") + " sharp" : stay == 1 ? ", so it stays as it is" : ", so they stay as they are"));
            return size;
        }

        double Beside(Chain c, double r, bool chamfer)
        {
            double best = double.MaxValue, walked = 0;
            int hop = Math.Max(1, c.Segs.Count / 24);
            for (int i = 0; i < c.Segs.Count; i++)
            {
                Seg g = segs[c.Segs[i]];
                double at = walked + g.Length / 2, need = 2.1 * Width(c.Segs[i], r, chamfer);
                walked += g.Length;
                if (i % hop != 0 || !c.Closed && Math.Min(at, c.Length - at) < Math.Min(0.25 * c.Length, need)) continue;
                for (int k = 0; k < 2; k++)
                {
                    Vec3 n = Normal(k == 0 ? g.Left : g.Right), o = Normal(k == 0 ? g.Right : g.Left), mid = (V[g.U] + V[g.V]) / 2, way = n.Cross(g.Way).Normalized, q;
                    if (way.Dot(o) * (g.Convex ? 1 : -1) > 0) way = -way;
                    MeshIndex skin = Skin(c.Segs[i], k == 0);
                    int tri;
                    for (double w = 0.04 * need; w < need; w *= 1.25)
                    {
                        if (skin.Nearest(mid + way * w, 0.2 * w, out q, out tri)) continue;
                        if (skin.Nearest(mid + way * w, w + r, out q, out tri)) best = Math.Min(best, (q - mid).Dot(way));
                        break;
                    }
                }
            }
            return best == double.MaxValue || best < 0.005 ? 0 : best;
        }

        static List<List<Chain>> Yielding(List<Chain[]> clash)
        {
            HashSet<Chain> weak = new HashSet<Chain>();
            foreach (Chain[] c in clash) if (c[0] == c[1]) weak.Add(c[0]);
            Dictionary<Chain, List<Chain>> of = new Dictionary<Chain, List<Chain>>();
            foreach (Chain c in weak) of[c] = new List<Chain> { c };
            foreach (Chain[] c in clash)
            {
                if (c[0] == c[1] || weak.Contains(c[0]) || weak.Contains(c[1])) continue;
                bool alike = Math.Min(c[0].Length, c[1].Length) > 0.7 * Math.Max(c[0].Length, c[1].Length);
                Chain less = c[0].Length <= c[1].Length ? c[0] : c[1];
                foreach (Chain k in alike ? c : new[] { less }) if (!of.ContainsKey(k)) of[k] = new List<Chain> { k };
                if (!alike || of[c[0]] == of[c[1]]) continue;
                List<Chain> into = of[c[0]], from = of[c[1]];
                into.AddRange(from);
                foreach (Chain k in from) of[k] = into;
            }
            List<List<Chain>> r = new List<List<Chain>>();
            foreach (List<Chain> l in of.Values) if (!r.Contains(l)) r.Add(l);
            return r;
        }

        sealed class Tool
        {
            public Solid S;
            public readonly List<Vec3> Where = new List<Vec3>();
            public readonly List<Vec3[]> Ends = new List<Vec3[]>();
            public double Span;
            public bool Loop;

            public bool Clip(double r, List<Vec3> spots)
            {
                bool cut = false;
                if (S == null || S.Shell == null) return false;
                foreach (Vec3[] e in Ends)
                {
                    double limit = Span + 0.8 * r, far = 0, wide = 0;
                    foreach (Vec3 p in S.Shell.V)
                    {
                        double go = (p - e[0]).Dot(e[1]);
                        if (go <= limit || Off(p, limit) <= limit) continue;
                        far = Math.Max(far, go);
                        wide = Math.Max(wide, (p - e[0] - e[1] * go).Length);
                    }
                    if (far == 0) continue;
                    Vec3 u = e[1].Cross(Math.Abs(e[1].X) < 0.6 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0)).Normalized, w = e[1].Cross(u), at = e[0] + e[1] * limit;
                    double side = 2 * (wide + r);
                    Mat4 m = new Mat4(new[] { u.X, w.X, e[1].X, at.X, u.Y, w.Y, e[1].Y, at.Y, u.Z, w.Z, e[1].Z, at.Z });
                    S = S.Difference(Solid.Cube(side, side, far - limit + r).Translate(-side / 2, -side / 2, 0).Transform(m));
                    spots.Add(e[0]);
                    cut = true;
                }
                return cut;
            }

            double Off(Vec3 p, double enough)
            {
                double near = (p - Where[0]).Length;
                for (int i = 0; i < (Loop ? Where.Count : Where.Count - 1) && near > enough; i++)
                {
                    Vec3 a = Where[i], d = Where[(i + 1) % Where.Count] - a;
                    near = Math.Min(near, (p - a - d * Math.Max(0, Math.Min(1, (p - a).Dot(d) / Math.Max(1e-18, d.Dot(d))))).Length);
                }
                return near;
            }

            public bool Sound(double r, bool cuts, Func<MeshIndex> body)
            {
                if (S == null || S.Shell == null) return false;
                double v = S.Volume;
                if (double.IsNaN(v) || v <= 0) return false;
                double most = Span + 1.6 * r + 0.05;
                Surface m = S.Shell;
                bool[] far = new bool[m.V.Length];
                bool any = false;
                for (int i = 0; i < far.Length; i++) if (Off(m.V[i], most) > most) far[i] = any = true;
                if (!any) return true;
                MeshIndex solid = body();
                for (int i = 0; i < m.T.Length; i += 3)
                {
                    if (!far[m.T[i]] && !far[m.T[i + 1]] && !far[m.T[i + 2]]) continue;
                    Vec3 a = m.V[m.T[i]], b = m.V[m.T[i + 1]], c = m.V[m.T[i + 2]], mid = (a + b + c) / 3, q;
                    foreach (Vec3 p in new[] { mid, a * 0.96 + mid * 0.04, b * 0.96 + mid * 0.04, c * 0.96 + mid * 0.04, (a + b) / 2, (b + c) / 2, (c + a) / 2 })
                        if (Off(p, most) > most && !solid.Nearest(p, 0.03, out q) && solid.Contains(p) == cuts) return false;
                }
                return true;
            }
        }

        List<Tool> Work(List<Chain> list, double r, bool chamfer, int steps, List<string> notes, List<Vec3> odd)
        {
            Dictionary<int, List<Stop>> stops = new Dictionary<int, List<Stop>>();
            foreach (Chain c in list)
            {
                if (c.Closed) continue;
                for (int e = 0; e < 2; e++)
                {
                    int v = c.Points[e == 0 ? 0 : c.Points.Count - 1];
                    List<Stop> l;
                    if (!stops.TryGetValue(v, out l)) stops[v] = l = new List<Stop>();
                    l.Add(new Stop { C = c, AtEnd = e == 1 });
                }
            }
            Dictionary<Chain, Chain[]> next = new Dictionary<Chain, Chain[]>();
            foreach (Chain c in list) next[c] = new Chain[2];
            Dictionary<int, Vec3> balls = new Dictionary<int, Vec3>();
            List<int[]> turns = new List<int[]>();
            foreach (KeyValuePair<int, List<Stop>> k in stops)
            {
                List<Stop> l = k.Value;
                bool same = true;
                foreach (Stop p in l) if (p.C.Convex != l[0].C.Convex) same = false;
                if (!same) continue;
                if (l.Count == 2 && (l[0].C != l[1].C || l[0].AtEnd != l[1].AtEnd && l[0].C.Segs.Count > 2) && Shared(EndSeg(l[0]), EndSeg(l[1]), k.Key))
                {
                    double near = Math.Min(At(EndSeg(l[0]), r), At(EndSeg(l[1]), r));
                    if (Math.Max(At(EndSeg(l[0]), r), At(EndSeg(l[1]), r)) > 1.04 * near) continue;
                    double eaten = Eaten(EndSeg(l[0]), EndSeg(l[1]), k.Key, k.Key, near, chamfer);
                    if (eaten > 0.9 * Math.Min(segs[EndSeg(l[0])].Length, segs[EndSeg(l[1])].Length)) continue;
                    if (!Meets(EndSeg(l[0]), EndSeg(l[1]), k.Key, near, chamfer))
                    {
                        if (eaten == 0) turns.Add(new[] { EndSeg(l[0]), EndSeg(l[1]), k.Key });
                        continue;
                    }
                    next[l[0].C][l[0].AtEnd ? 1 : 0] = l[1].C;
                    next[l[1].C][l[1].AtEnd ? 1 : 0] = l[0].C;
                }
                else if (l.Count == 3 && at[k.Key].Count == 3 && !chamfer)
                {
                    Vec3 center;
                    List<int> ids = new List<int>();
                    foreach (Stop p in l) ids.Add(EndSeg(p));
                    double near = double.MaxValue, most = 0;
                    foreach (int q in ids) { near = Math.Min(near, At(q, r)); most = Math.Max(most, At(q, r)); }
                    if (most > 1.04 * near) continue;
                    if (part != null) foreach (int q in ids) part[q] = near / r;
                    if (Corner(k.Key, ids, near, l[0].C.Convex, out center)) balls[k.Key] = center;
                }
            }
            List<Tool> made = new List<Tool>();
            HashSet<Chain> done = new HashSet<Chain>();
            Dictionary<int, List<Vec3[]>> ends = new Dictionary<int, List<Vec3[]>>();
            Dictionary<int, bool> kind = new Dictionary<int, bool>();
            foreach (Chain start in list)
            {
                if (done.Contains(start)) continue;
                Chain c = start;
                bool ahead = true;
                if (!c.Closed)
                {
                    HashSet<Chain> seen = new HashSet<Chain> { c };
                    Chain prev = null;
                    bool back = true;
                    while (true)
                    {
                        Chain o = next[c][back ? 0 : 1];
                        if (o == null || !seen.Add(o)) break;
                        prev = c;
                        back = !(next[o][0] == prev && Ends(o, 0, c, back ? 0 : 1));
                        c = o;
                    }
                    ahead = back;
                }
                Run run = new Run { Convex = c.Convex };
                Chain cur = c;
                bool fwd = ahead;
                while (cur != null && done.Add(cur))
                {
                    int n = cur.Segs.Count;
                    for (int i = 0; i < n; i++)
                    {
                        int id = cur.Segs[fwd ? i : n - 1 - i], from = fwd ? cur.Points[i] : cur.Points[(n - i) % cur.Points.Count];
                        run.Segs.Add(id);
                        run.Forward.Add(segs[id].U == from);
                        run.Points.Add(from);
                    }
                    if (cur.Closed) { run.Closed = true; break; }
                    int tail = cur.Points[fwd ? n : 0];
                    Chain o = next[cur][fwd ? 1 : 0];
                    if (o == null) { run.Points.Add(tail); break; }
                    if (done.Contains(o)) { if (o == c) run.Closed = true; else run.Points.Add(tail); break; }
                    fwd = Ends(o, 0, cur, fwd ? 1 : 0) && next[o][0] == cur;
                    cur = o;
                }
                Vec3 b;
                int v0 = run.Points[0], v1 = run.Points[run.Points.Count - 1];
                if (!run.Closed && balls.TryGetValue(v0, out b)) run.First = b;
                if (!run.Closed && balls.TryGetValue(v1, out b)) run.Last = b;
                bool fits;
                List<Solid> got = Build(run, r, chamfer, steps, out fits);
                if (!fits)
                {
                    double use = r;
                    for (int t = 0; t < 14 && !fits; t++)
                    {
                        use *= 0.82;
                        run.First = run.Last = null;
                        got = Build(run, use, chamfer, steps, out fits);
                    }
                    balls.Remove(v0);
                    balls.Remove(v1);
                    string where = ModelCheck.P(V[run.Points[run.Points.Count / 2]]);
                    if (!fits) { notes.Add((chamfer ? "a chamfer of " : "a radius of ") + ModelCheck.Mm(r) + " mm doesn't fit the edge near " + where + ", so that edge stays as it is"); continue; }
                    notes.Add((chamfer ? "a chamfer of " : "a radius of ") + ModelCheck.Mm(r) + " mm doesn't fit the edge near " + where + "; it got " + ModelCheck.Mm(use) + " mm");
                }
                else if (run.Head == null)
                {
                    balls.Remove(v0);
                    balls.Remove(v1);
                    foreach (int p in run.Points) odd.Add(V[p]);
                }
                else
                {
                    if (run.First.HasValue) Keep(ends, kind, v0, run.Head, run.Convex);
                    if (run.Last.HasValue) Keep(ends, kind, v1, run.Tail, run.Convex);
                }
                Facet look = s.F[s.G[segs[run.Segs[0]].Left]];
                foreach (Solid g in got)
                {
                    Tool t = new Tool { S = Dressed(g, look), Loop = run.Closed };
                    foreach (int p in run.Points) t.Where.Add(V[p]);
                    if (!run.Closed)
                    {
                        int z = run.Segs.Count - 1;
                        t.Ends.Add(new[] { V[run.Points[0]], segs[run.Segs[0]].Way * (run.Forward[0] ? -1 : 1) });
                        t.Ends.Add(new[] { V[run.Points[z + 1]], segs[run.Segs[z]].Way * (run.Forward[z] ? 1 : -1) });
                    }
                    foreach (int q in run.Segs) t.Span = Math.Max(t.Span, 1.3 * Width(q, r, chamfer));
                    made.Add(t);
                }
            }
            foreach (int[] t in turns)
            {
                Solid a = Reach(t[0], t[2], At(t[0], r), chamfer, steps), b = Reach(t[1], t[2], At(t[1], r), chamfer, steps);
                if (a == null || b == null) continue;
                Tool k = new Tool { S = Dressed(a.Intersection(b), s.F[s.G[segs[t[0]].Left]]) };
                k.Where.Add(V[t[2]]);
                k.Span = 1.8 * Math.Max(Width(t[0], r, chamfer), Width(t[1], r, chamfer));
                if (!k.S.IsEmpty) made.Add(k);
            }
            foreach (KeyValuePair<int, List<Vec3[]>> e in ends)
            {
                if (e.Value.Count != 3 || !balls.ContainsKey(e.Key)) continue;
                Solid b = Ball(e.Key, balls[e.Key], At(at[e.Key][0], r), kind[e.Key], e.Value, steps);
                if (b == null) continue;
                Tool k = new Tool { S = Dressed(b, s.F[s.G[Around(e.Key)[0]]]) };
                k.Where.Add(V[e.Key]);
                foreach (int q in at[e.Key]) k.Span = Math.Max(k.Span, 1.8 * Width(q, r, chamfer));
                made.Add(k);
            }
            return made;
        }

        Profile Facing(int seg, int v, double r, bool chamfer, int steps) { return Cut(seg, segs[seg].V == v, r, chamfer, steps, null); }

        bool Meets(int a, int b, int v, double r, bool chamfer)
        {
            Profile p = Facing(a, v, r, chamfer, 4), q = Facing(b, v, r, chamfer, 4);
            if (!p.Fits || !q.Fits) return p.Way.Dot(q.Way) < -0.94;
            Vec3 cross = (p.Way - q.Way).Normalized;
            double dp = p.Way.Dot(cross), dq = q.Way.Dot(cross);
            if (Math.Abs(dp) < 0.05 || Math.Abs(dq) < 0.05) return true;
            for (int k = 0; k <= 4; k++)
            {
                Vec3 x = p.P[k] + p.Way * ((V[v] - p.P[k]).Dot(cross) / dp), y = q.P[4 - k] + q.Way * ((V[v] - q.P[4 - k]).Dot(cross) / dq);
                if ((x - y).Length > 0.02 * r + 1e-3) return false;
            }
            return true;
        }

        Solid Reach(int seg, int v, double r, bool chamfer, int steps)
        {
            Profile p = Facing(seg, v, r, chamfer, steps);
            if (!p.Fits) return null;
            double far = 0;
            foreach (Vec3 q in p.P) far = Math.Max(far, (q - p.Edge).Length);
            Vec3[] from = new Vec3[p.P.Length], to = new Vec3[p.P.Length];
            for (int k = 0; k < from.Length; k++)
            {
                double go = (V[v] - p.P[k]).Dot(p.Way);
                from[k] = p.P[k] + p.Way * (go - 3 * far);
                to[k] = p.P[k] + p.Way * (go + 3 * far);
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            for (int k = 0; k < from.Length; k++) { int j = (k + 1) % from.Length; faces.Add(new List<Vec3> { from[k], from[j], to[j], to[k] }); }
            foreach (List<Vec3> f in Fan(from)) { f.Reverse(); faces.Add(f); }
            foreach (List<Vec3> f in Fan(to)) faces.Add(f);
            return Forms.Shut(faces);
        }

        static Solid Dressed(Solid g, Facet look) { return look.Part == 0 && look.Color == 0 ? g : g.Color(look.Color).Tagged(look.Part); }

        static void Keep(Dictionary<int, List<Vec3[]>> ends, Dictionary<int, bool> kind, int v, Vec3[] ring, bool convex)
        {
            List<Vec3[]> l;
            if (!ends.TryGetValue(v, out l)) ends[v] = l = new List<Vec3[]>();
            l.Add(ring);
            kind[v] = convex;
        }

        int EndSeg(Stop p) { return p.C.Segs[p.AtEnd ? p.C.Segs.Count - 1 : 0]; }

        static bool Ends(Chain a, int endA, Chain b, int endB)
        {
            return a.Points[endA == 0 ? 0 : a.Points.Count - 1] == b.Points[endB == 0 ? 0 : b.Points.Count - 1];
        }

        bool Shared(int a, int b, int v)
        {
            int l = Sector(v, segs[a].Left), r = Sector(v, segs[a].Right), m = Sector(v, segs[b].Left), n = Sector(v, segs[b].Right);
            return l == m || l == n || r == m || r == n;
        }

        public static Solid Add(Solid solid, EdgeStep step, List<string> notes, bool later)
        {
            List<EdgeStep> all = new List<EdgeStep>();
            Solid from = solid, done;
            if (solid.Raw != null) { all.AddRange(solid.Steps); from = solid.Raw; }
            if (later && from.Shell != null) done = new Solid(from.Shell);
            else
            {
                later = false;
                done = all.Count > 0 ? Planned(from, all, step, notes) : null;
                if (done == null)
                {
                    if (solid.Waiting)
                    {
                        solid = from;
                        foreach (EdgeStep o in all)
                        {
                            List<string> said = new List<string>();
                            solid = Apply(solid, o, null, said);
                            foreach (string s in said) o.Say(s);
                        }
                    }
                    done = Apply(solid, step, null, notes);
                    if (done == solid && done != from && done.Raw == null || done == from) { if (done != from) { done.Raw = from; done.Steps = all; } return done; }
                }
                if (done == solid) return solid;
            }
            all.Add(step);
            done.Raw = from;
            done.Steps = all;
            done.Waiting = later;
            return done;
        }

        static Solid Planned(Solid from, List<EdgeStep> earlier, EdgeStep last, List<string> notes)
        {
            if (from.Shell == null) return null;
            List<EdgeStep> steps = new List<EdgeStep>(earlier) { last };
            double most = 0;
            foreach (EdgeStep o in steps) most = Math.Max(most, o.Size);
            EdgeWork w = new EdgeWork(from.Shell, most);
            List<string> said = new List<string>();
            int n = w.chains.Count;
            int[] owner = new int[n], group = new int[n];
            for (int k = 0; k < n; k++) { owner[k] = -1; group[k] = k; }
            for (int i = 0; i < steps.Count; i++) foreach (int k in w.Choose(steps[i], said)) if (owner[k] < 0) owner[k] = i;
            Dictionary<int, List<int>> meet = new Dictionary<int, List<int>>();
            for (int k = 0; k < n; k++)
            {
                if (owner[k] < 0) continue;
                foreach (int e in EndsOf(w.chains[k]))
                {
                    List<int> l;
                    if (!meet.TryGetValue(w.chains[k].Points[e], out l)) meet[w.chains[k].Points[e]] = l = new List<int>();
                    l.Add(k);
                }
            }
            List<int[]> before = new List<int[]>();
            foreach (List<int> l in meet.Values)
            {
                int up = 0;
                foreach (int k in l) if (w.chains[k].Convex) up++;
                foreach (int a in l)
                    foreach (int b in l)
                    {
                        if (owner[a] == owner[b])
                        {
                            if (w.chains[a].Convex == w.chains[b].Convex) { int x = Surface.Root(group, a), y = Surface.Root(group, b); if (x != y) group[x] = y; }
                        }
                        else if (w.chains[a].Convex == w.chains[b].Convex ? steps[owner[a]].Size > steps[owner[b]].Size + 1e-9 : l.Count == 3 && w.chains[a].Convex == (up == 1)) before.Add(new int[] { a, b });
                    }
            }
            if (!earlier.Exists(delegate(EdgeStep o) { return o.Size < last.Size - 1e-9; }) && !before.Exists(delegate(int[] p) { return owner[p[0]] == steps.Count - 1; })) return null;
            foreach (EdgeStep o in earlier) if (o.Forget != null) o.Forget();
            notes.AddRange(said);
            HashSet<int> open = new HashSet<int>();
            for (int k = 0; k < n; k++) if (owner[k] >= 0) open.Add(Surface.Root(group, k));
            while (open.Count > 0)
            {
                HashSet<int> wait = new HashSet<int>();
                foreach (int[] p in before) if (open.Contains(Surface.Root(group, p[0]))) wait.Add(Surface.Root(group, p[1]));
                int next = -1;
                foreach (int g in open) if ((wait.Count >= open.Count || !wait.Contains(g)) && (next < 0 || steps[owner[g]].Size > steps[next].Size + 1e-9 || Math.Abs(steps[owner[g]].Size - steps[next].Size) <= 1e-9 && owner[g] < next)) next = owner[g];
                List<Vec3> marks = new List<Vec3>();
                HashSet<int> now = new HashSet<int>();
                foreach (int g in open) if (owner[g] == next && (wait.Count >= open.Count || !wait.Contains(g))) now.Add(g);
                for (int k = 0; k < n; k++) if (owner[k] == next && now.Contains(Surface.Root(group, k))) foreach (int q in w.chains[k].Segs) w.Mark(q, steps[next].Size, marks);
                open.ExceptWith(now);
                from = Apply(from, steps[next], marks, notes);
            }
            return from;
        }

        void Mark(int seg, double r, List<Vec3> marks)
        {
            Vec3 a = V[segs[seg].U], d = V[segs[seg].V] - a;
            int n = segs[seg].Length > 4 * r ? 5 : 1;
            for (int i = 0; i < n; i++) marks.Add(a + d * ((i + 0.5) / n));
        }

        string Reaching(Box3 box)
        {
            List<KeyValuePair<double, Vec3>> l = new List<KeyValuePair<double, Vec3>>();
            foreach (Chain c in chains)
            {
                if (!new Box3(c.Lo, c.Hi).Overlaps(box, 1e-6)) continue;
                double length = 0, least = double.MaxValue;
                Vec3 mid = new Vec3((box.Min.X + box.Max.X) / 2, (box.Min.Y + box.Max.Y) / 2, (box.Min.Z + box.Max.Z) / 2), on = mid;
                foreach (int q in c.Segs)
                {
                    length += segs[q].Length;
                    for (int i = 0; i <= 8; i++)
                    {
                        Vec3 p = V[segs[q].U] + (V[segs[q].V] - V[segs[q].U]) * (i / 8.0);
                        if (!new Box3(p, p).Overlaps(box, 1e-6) || (p - mid).Length >= least) continue;
                        least = (p - mid).Length;
                        on = p;
                    }
                }
                if (least < double.MaxValue) l.Add(new KeyValuePair<double, Vec3>(length, on));
            }
            if (l.Count == 0) return "; no edge comes near it either";
            l.Sort(delegate(KeyValuePair<double, Vec3> a, KeyValuePair<double, Vec3> b) { return b.Key.CompareTo(a.Key); });
            List<string> say = new List<string>();
            for (int i = 0; i < l.Count && i < 5; i++) say.Add(ModelCheck.P(l[i].Value) + " (" + ModelCheck.Mm(l[i].Key) + " mm long)");
            return ". " + (l.Count == 1 ? "One runs" : l.Count + " run") + " through it, at " + string.Join(", ", say.ToArray()) + (l.Count > 5 ? " and more" : "") + ": pick with points on them, like at=[" + ModelCheck.P(l[0].Value) + "]";
        }

        HashSet<int> Choose(EdgeStep step, List<string> notes)
        {
            HashSet<int> set = Pick(string.IsNullOrEmpty(step.Edges) ? "all" : step.Edges);
            Box3 inside = step.Inside;
            if (inside != null)
                set.RemoveWhere(delegate(int k)
                {
                    Chain c = chains[k];
                    return c.Lo.X < inside.Min.X - 1e-6 || c.Lo.Y < inside.Min.Y - 1e-6 || c.Lo.Z < inside.Min.Z - 1e-6 || c.Hi.X > inside.Max.X + 1e-6 || c.Hi.Y > inside.Max.Y + 1e-6 || c.Hi.Z > inside.Max.Z + 1e-6;
                });
            if (step.Points == null || step.Points.Count == 0) return set;
            HashSet<int> near = new HashSet<int>();
            foreach (Vec3 p in step.Points)
            {
                int best = -1;
                double least = double.MaxValue;
                foreach (int k in set) { double d = Distance(chains[k], p); if (d < least) { least = d; best = k; } }
                if (best >= 0) near.Add(best);
                if (best >= 0 && least > 2) notes.Add(step.Verb + ": the edge nearest to " + ModelCheck.P(p) + " is " + ModelCheck.Mm(least) + " mm away; check that it is the one you mean");
            }
            return near;
        }

        sealed class Edged { public Solid Done; public List<string> Notes; }

        static Solid Apply(Solid solid, EdgeStep step, List<Vec3> marks, List<string> notes)
        {
            if (solid.Shell == null || solid.Shell.Count < 60) return Work(solid, step, marks, notes);
            MinGent.Workspace.Mark key = MinGent.Workspace.Mark.Of(300);
            key.Add(solid.Shell.Sign);
            key.Add(step.Size);
            key.Add(step.Chamfer);
            key.Add(step.Edges);
            key.Add(step.Frags(step.Size));
            foreach (List<Vec3> l in new[] { step.Points, marks, step.Inside == null ? null : new List<Vec3> { step.Inside.Min, step.Inside.Max } })
            {
                key.Add(l == null ? -1 : l.Count);
                if (l != null) foreach (Vec3 p in l) key.Add(p);
            }
            Edged e = ShapeShelf.Take<Edged>(key, delegate
            {
                List<string> said = new List<string>();
                Solid got = Work(solid, step, marks, said);
                return new Edged { Done = ReferenceEquals(got, solid) ? null : got, Notes = said };
            }, delegate(Edged x) { return x.Done == null ? 1 : x.Done.PolygonCount; });
            notes.AddRange(e.Notes);
            return e.Done == null ? solid : e.Done.Bare();
        }

        static Solid Work(Solid solid, EdgeStep step, List<Vec3> marks, List<string> notes)
        {
            Surface shell = solid.Shell;
            string verb = step.Verb;
            double r = step.Size;
            bool chamfer = step.Chamfer;
            if (shell == null) { notes.Add(verb + " needs a closed shape"); return solid; }
            if (r <= 0) return solid;
            EdgeWork w = new EdgeWork(shell, r);
            HashSet<int> set = marks == null ? w.Choose(step, notes) : new HashSet<int>();
            if (marks != null) for (int k = 0; k < w.chains.Count; k++) if (marks.Exists(delegate(Vec3 m) { return new Box3(w.chains[k].Lo, w.chains[k].Hi).Overlaps(new Box3(m, m), 1e-3) && w.Distance(w.chains[k], m) < 1e-3; })) set.Add(k);
            if (set.Count == 0)
            {
                string named = string.IsNullOrEmpty(step.Edges) || step.Edges == "all" ? "" : " that matches edges=\"" + step.Edges + "\"";
                notes.Add(verb + ": " + (step.Inside == null ? "there is no edge" + named + "; the shape has " + w.chains.Count + " edges" : "no whole edge" + named + " lies inside that box, and inside= takes whole edges only" + w.Reaching(step.Inside)));
                return solid;
            }
            List<Chain> list = new List<Chain>();
            foreach (int k in set) list.Add(w.chains[k]);
            double turn = 1;
            foreach (Chain c in list) foreach (int q in c.Segs) turn = Math.Min(turn, w.Normal(w.segs[q].Left).Dot(w.Normal(w.segs[q].Right)));
            double round = Math.Min(step.Frags(r), Math.PI / Math.Acos(Math.Max(0, 1 - 0.004 / r)));
            w.asked = round / 8.0;
            int steps = chamfer ? 1 : Math.Max(4, (int)Math.Ceiling(round * Math.Acos(Math.Max(-1, turn)) / (2 * Math.PI) - 1e-6));
            List<Chain> kept = new List<Chain>();
            bool tried = false;
            Func<Solid> narrowed = delegate
            {
                if (tried) return null;
                tried = true;
                List<string> told = new List<string>();
                Solid fine = w.Tapered(solid, list, r, chamfer, steps, told);
                if (fine == null) return null;
                notes.AddRange(told);
                return Swept(shell, fine, r);
            };
            for (int turns = chamfer ? 1 : 0; turns < 5 && list.Count > 0; turns++)
            {
                List<string> said = new List<string>();
                bool good = false;
                Solid got = null;
                w.lax = turns == 0;
                w.shrunk = false;
                try { got = w.Finished(solid, list, r, chamfer, steps, said, out good); }
                catch (IndexOutOfRangeException) { got = null; }
                catch (ArgumentException) { got = null; }
                catch (NullReferenceException) { got = null; }
                catch (AggregateException) { got = null; }
                if (w.whole == null) w.whole = new MeshIndex(solid.ToMesh());
                List<Chain> off = got == null || !good && w.lax ? null : w.Broken(got, w.final, chamfer);
                bool poor = off == null || off.Count > 0 || w.shrunk;
                double rough = poor || chamfer || tried ? 0 : w.Rough(got, list, r);
                if (poor || rough > 0.2 + 0.4 * r)
                {
                    List<string> before = new List<string>(notes);
                    Solid fine = narrowed();
                    if (fine != null && (poor || w.Rough(fine, list, r) < 0.6 * rough)) return fine;
                    notes.Clear();
                    notes.AddRange(before);
                }
                if (off == null) { if (w.lax) continue; break; }
                if (off.Count > 0)
                {
                    if (w.lax) continue;
                    kept.AddRange(off);
                    list.RemoveAll(off.Contains);
                    continue;
                }
                notes.AddRange(said);
                if (kept.Count > 0) notes.Add((chamfer ? "a chamfer of " : "a radius of ") + ModelCheck.Mm(r) + " mm can't follow " + (kept.Count == 1 ? "the edge near " : kept.Count + " edges, the first near ") + ModelCheck.P(w.V[kept[0].Points[kept[0].Points.Count / 2]]) + ", so " + (kept.Count == 1 ? "it stays as it is" : "they stay as they are"));
                return Swept(shell, got, r);
            }
            notes.Add(verb + " could not work on these edges, so they stay as they are; pick fewer edges or another size");
            return solid;
        }

        static Solid Swept(Surface before, Solid made, double r)
        {
            if (made.Shell == null) return made;
            int[] root, was;
            double[] now = made.Shell.Volumes(out root), old = before.Volumes(out was);
            double least = 0.5 * r * r * r, most = 0;
            foreach (double v in now) most = Math.Max(most, v);
            foreach (double v in old) if (v > 0) least = Math.Min(least, 0.5 * v);
            Dictionary<int, bool> crumb = new Dictionary<int, bool>();
            for (int i = 0; i < now.Length; i++) if (now[i] > 0 && now[i] < Math.Min(least, 0.001 * most)) crumb[i] = true;
            return crumb.Count == 0 ? made : new Solid(made.Shell.Without(delegate(int v) { return crumb.ContainsKey(Surface.Root(root, v)); }));
        }

        Solid Finished(Solid sharp, List<Chain> list, double r, bool chamfer, int steps, List<string> notes, out bool good)
        {
            List<Vec3> odd = new List<Vec3>();
            Dictionary<Chain, double> size = Sizes(list, r, chamfer, notes, odd), wanted = size;
            final = size;
            EdgeWork w = this;
            Solid solid = sharp;
            good = true;
            for (int pass = 0; pass < 8; pass++)
            {
                HashSet<Chain> early = w.Leading(new List<Chain>(size.Keys));
                if (early.Count == size.Count) break;
                Dictionary<Chain, double> first = new Dictionary<Chain, double>();
                List<KeyValuePair<Vec3, double>> marks = new List<KeyValuePair<Vec3, double>>();
                foreach (KeyValuePair<Chain, double> k in size)
                    if (early.Contains(k.Key)) first[k.Key] = k.Value;
                    else foreach (int q in k.Key.Segs) marks.Add(new KeyValuePair<Vec3, double>((w.V[w.segs[q].U] + w.V[w.segs[q].V]) / 2, k.Value));
                solid = w.Done(solid, first, chamfer, steps, notes, odd);
                Surface shell = solid.Shell;
                if (shell == null) return solid;
                EdgeWork before = w;
                w = new EdgeWork(shell, r) { lax = lax };
                size = new Dictionary<Chain, double>();
                foreach (Chain c in w.chains) foreach (KeyValuePair<Vec3, double> m in marks) if (w.Distance(c, m.Key) < 1e-3) { size[c] = m.Value; break; }
                if (chamfer) w.Bridge(before, size);
            }
            solid = w.Done(solid, size, chamfer, steps, notes, odd);
            return chamfer ? solid : Mended(sharp, solid, wanted, odd, notes, out good);
        }

        sealed class Sample
        {
            public int Seg;
            public double T, S, Long, Most;
            public bool Free;
        }

        Dictionary<Chain, List<double[]>> course;
        HashSet<long> fades;

        static double Along(List<double[]> way, double s)
        {
            if (s <= way[0][0]) return way[0][1];
            for (int i = 1; i < way.Count; i++)
                if (s <= way[i][0]) return way[i - 1][1] + (way[i][1] - way[i - 1][1]) * (s - way[i - 1][0]) / Math.Max(1e-9, way[i][0] - way[i - 1][0]);
            return way[way.Count - 1][1];
        }

        double Free(int seg, Vec3 p, bool left, double need, out Vec3 end)
        {
            Seg g = segs[seg];
            Vec3 n = Normal(left ? g.Left : g.Right), o = Normal(left ? g.Right : g.Left), way = n.Cross(g.Way).Normalized;
            if (way.Dot(o) * (g.Convex ? 1 : -1) > 0) way = -way;
            MeshIndex skin = Skin(seg, left);
            Func<double, bool> on = delegate(double w)
            {
                Vec3 q;
                int tri;
                if (!skin.Nearest(p + way * w, 0.5 * w + 1e-3, out q, out tri) || skin.Mesh.Normal(tri).Dot(n) < 0.6) return false;
                return w - (q - p).Dot(way) < 0.04 * w + 1e-3 || !AtRim(skin, tri, q);
            };
            double was = 0;
            for (double w = Math.Min(need, 0.03 * need + 2e-3); ; w = Math.Min(need, 1.3 * w))
            {
                if (on(w)) { was = w; if (w >= need) { end = p; return double.MaxValue; } continue; }
                double far = w;
                for (int i = 0; i < 14; i++) { double m = (was + far) / 2; if (on(m)) was = m; else far = m; }
                int tri;
                if (skin.Nearest(p + way * far, 0.5 * far + 1e-3, out end, out tri) && AtRim(skin, tri, end)) return Math.Max(1e-6, Math.Min(was, (end - p).Dot(way)));
                end = p + way * was;
                return was;
            }
        }

        Dictionary<long, List<double>> Limit(List<Chain> list, double r, bool chamfer, bool plan)
        {
            part = new double[segs.Count];
            for (int i = 0; i < part.Length; i++) part[i] = 1;
            course = new Dictionary<Chain, List<double[]>>();
            fades = new HashSet<long>(LongKeys.Mixed);
            Dictionary<int, List<KeyValuePair<Chain, int>>> meet = new Dictionary<int, List<KeyValuePair<Chain, int>>>();
            List<int> all = new List<int>();
            foreach (Chain c in list)
            {
                if (c.Wings == null) Spread(c);
                all.AddRange(c.Segs);
                foreach (int e in EndsOf(c))
                {
                    List<KeyValuePair<Chain, int>> l;
                    if (!meet.TryGetValue(c.Points[e], out l)) meet[c.Points[e]] = l = new List<KeyValuePair<Chain, int>>();
                    l.Add(new KeyValuePair<Chain, int>(c, e));
                }
            }
            double slope = 0.45 / r;
            Dictionary<Chain, List<Sample>> rows = new Dictionary<Chain, List<Sample>>();
            foreach (Chain c in list)
            {
                List<Sample> row = rows[c] = new List<Sample>();
                double[] zone = new double[2];
                foreach (int e in EndsOf(c))
                    foreach (KeyValuePair<Chain, int> o in meet[c.Points[e]])
                        if ((o.Key != c || o.Value != e) && o.Key.Convex == c.Convex && !Tip(c, e, o.Key, o.Value))
                            zone[e == 0 ? 0 : 1] = Math.Max(zone[e == 0 ? 0 : 1], Math.Min(6 * r, 1.1 * Eaten(SegAt(c, e), SegAt(o.Key, o.Value), c.Points[e], c.Points[e], r, chamfer) + 0.02 * r));
                double walked = 0;
                int hop = plan ? Math.Max(1, c.Segs.Count / 400) : 1;
                for (int i = 0; i < c.Segs.Count; i++)
                {
                    int id = c.Segs[i];
                    Seg g = segs[id];
                    int n = plan ? Math.Max(1, Math.Min(60, (int)Math.Ceiling(g.Length / (0.4 * r)))) : 1;
                    for (int k = 0; k < n; k++)
                    {
                        double t = (k + 0.5) / n;
                        Sample x = new Sample { Seg = id, T = along[id] ? t : 1 - t, S = walked + t * g.Length, Long = g.Length / n, Most = 1 };
                        x.Free = x.S > zone[0] && c.Length - x.S > zone[1];
                        row.Add(x);
                        if (!x.Free || i % hop != 0) continue;
                        Vec3 p = V[g.U] + g.Way * (x.T * g.Length), end;
                        double mine = Width(id, r, chamfer);
                        for (int side = 0; side < 2; side++)
                        {
                            double turn = 1;
                            foreach (int q in c.Segs) turn = Math.Min(turn, Normal(segs[q].Left).Dot(Normal(segs[q].Right)));
                            double reach = 1.5 * size * Math.Sqrt((1 - turn) / Math.Max(0.02, 1 + turn)) + 0.6 * size + 0.4, room = Free(id, p, side == 0, Math.Min(reach, 1.02 * mine + 1.6 * r), out end);
                            if (room == double.MaxValue) continue;
                            double other = 0;
                            foreach (int q in all) if (q != id && Distance(q, end) < 0.03 * room + 5e-3) other = Math.Max(other, Width(q, r, chamfer));
                            x.Most = Math.Min(x.Most, Math.Max(0.01, 0.997 * room / (mine + other)));
                        }
                        for (int turns = 0; turns < 16 && x.Most > 0.02 && !Cut(id, true, r * x.Most, chamfer, 1, null, p, null).Fits; turns++) x.Most *= 0.85;
                    }
                    walked += g.Length;
                }
                if (hop > 1) for (int i = 1; i < row.Count; i++) if (row[i].Free && row[i].Most == 1 && row[i - 1].Most < 1) row[i].Most = Math.Min(1, row[i - 1].Most + slope * (row[i].S - row[i - 1].S));
                foreach (int e in EndsOf(c))
                {
                    Sample x = row[e == 0 ? 0 : row.Count - 1];
                    double d = e == 0 ? x.S : c.Length - x.S;
                    if (x.Free && x.Most < 0.6 && x.Most * Width(x.Seg, r, chamfer) < 2.5 * d) fades.Add(Surface.Key(x.Seg, c.Points[e]));
                }
                double low = 0, sum = 0;
                foreach (Sample x in row) if (x.Free) { sum += x.Long; if (x.Most < 0.97) low += x.Long; }
                if (low > 0.4 * sum)
                {
                    List<Sample> by = row.FindAll(delegate(Sample x) { return x.Free; });
                    by.Sort(delegate(Sample a, Sample b) { return a.Most.CompareTo(b.Most); });
                    double past = 0, cap = 1;
                    foreach (Sample x in by) { past += x.Long; if (past >= 0.4 * sum) { cap = x.Most; break; } }
                    foreach (Sample x in row) x.Most = Math.Min(x.Most, cap);
                }
            }
            Dictionary<int, double> corner = new Dictionary<int, double>();
            foreach (KeyValuePair<int, List<KeyValuePair<Chain, int>>> k in meet) if (k.Value.Count > 1) corner[k.Key] = 1;
            for (int round = 0; round < 8; round++)
            {
                bool moved = false;
                foreach (Chain c in list)
                {
                    List<Sample> row = rows[c];
                    int n = row.Count;
                    for (int back = 0; back < 2; back++)
                        for (int i = c.Closed ? 0 : 1; i < (c.Closed ? 2 * n : n); i++)
                        {
                            Sample a = row[back == 0 ? (i + n - 1) % n : (2 * n - i) % n], b = row[back == 0 ? i % n : (2 * n - 1 - i) % n];
                            double gap = Math.Abs(a.S - b.S);
                            if (c.Closed) gap = Math.Min(gap, c.Length - gap);
                            if (a.Most + slope * gap < b.Most - 1e-9) b.Most = a.Most + slope * gap;
                        }
                    foreach (int e in EndsOf(c))
                    {
                        double at;
                        if (!corner.TryGetValue(c.Points[e], out at)) continue;
                        bool same = false;
                        foreach (KeyValuePair<Chain, int> o in meet[c.Points[e]]) if ((o.Key != c || o.Value != e) && o.Key.Convex == c.Convex) same = true;
                        if (!same) continue;
                        foreach (Sample x in row) at = Math.Min(at, x.Most + slope * Math.Abs(x.S - (e == 0 ? 0 : c.Length)));
                        if (at < corner[c.Points[e]] - 1e-6) { corner[c.Points[e]] = at; moved = true; }
                        foreach (Sample x in row)
                        {
                            double d = Math.Abs(x.S - (e == 0 ? 0 : c.Length)), z = d < 1.2 * r ? at : at + slope * (d - 1.2 * r);
                            if (z < x.Most - 1e-6) { x.Most = z; moved = true; }
                        }
                    }
                }
                if (!moved) break;
            }
            Dictionary<long, List<double>> cuts = new Dictionary<long, List<double>>(LongKeys.Mixed);
            foreach (Chain c in list)
            {
                List<Sample> row = rows[c];
                if (row.Exists(delegate(Sample x) { return x.Most < 0.97; })) course[c] = row.ConvertAll(delegate(Sample x) { return new[] { x.S, x.Most }; });
                foreach (Sample x in row) part[x.Seg] = Math.Min(part[x.Seg], x.Most);
                for (int i = 1; i < row.Count; i++)
                {
                    Sample a = row[i - 1], b = row[i];
                    if (a.Seg != b.Seg || Math.Abs(a.Most - b.Most) < 0.004) continue;
                    Seg g = segs[a.Seg];
                    long key = g.U < g.V ? Surface.Key(g.U, g.V) : Surface.Key(g.V, g.U);
                    List<double> l;
                    if (!cuts.TryGetValue(key, out l)) cuts[key] = l = new List<double>();
                    double t = (a.T + b.T) / 2;
                    l.Add(g.U < g.V ? t : 1 - t);
                }
            }
            foreach (List<double> l in cuts.Values) l.Sort();
            return cuts;
        }

        Vec3 Leaving(Chain c, int end)
        {
            int q = SegAt(c, end);
            return segs[q].U == c.Points[end] ? segs[q].Way : segs[q].Way * -1;
        }

        bool Tip(Chain a, int ea, Chain b, int eb)
        {
            if (Leaving(a, ea).Dot(Leaving(b, eb)) < 0.77) return false;
            Seg p = segs[SegAt(a, ea)], q = segs[SegAt(b, eb)];
            foreach (Vec3 n in new[] { Normal(p.Left), Normal(p.Right) }) foreach (Vec3 m in new[] { Normal(q.Left), Normal(q.Right) }) if (n.Dot(m) > 0.9) return true;
            return false;
        }

        EdgeWork Fine(Dictionary<Chain, double> sized, double r, bool chamfer, out Dictionary<Chain, double> now)
        {
            now = sized;
            Dictionary<long, List<double>> cuts = Limit(new List<Chain>(sized.Keys), r, chamfer, true);
            if (cuts.Count == 0) return this;
            EdgeWork f = new EdgeWork(s.Split(cuts), size) { asked = asked };
            now = new Dictionary<Chain, double>();
            foreach (Chain c in f.chains)
            {
                Seg g = f.segs[c.Segs[c.Segs.Count / 2]];
                Vec3 mid = (f.V[g.U] + f.V[g.V]) / 2;
                foreach (KeyValuePair<Chain, double> k in sized) if (k.Key.Convex == c.Convex && new Box3(k.Key.Lo, k.Key.Hi).Overlaps(new Box3(mid, mid), 1e-3) && Distance(k.Key, mid) < 1e-6) { now[c] = k.Value; break; }
            }
            f.Limit(new List<Chain>(now.Keys), r, chamfer, false);
            return f;
        }

        Solid Tapered(Solid sharp, List<Chain> list, double r, bool chamfer, int steps, List<string> notes)
        {
            List<Vec3> odd = new List<Vec3>();
            Dictionary<Chain, double> size = new Dictionary<Chain, double>();
            foreach (Chain c in list) size[c] = r;
            bool was = lax;
            lax = false;
            try
            {
                Limit(list, r, chamfer, true);
                if (course.Count == 0) return null;
                if (whole == null) whole = new MeshIndex(sharp.ToMesh());
                Dictionary<Chain, List<double[]>> mine = course;
                double[] parts = part;
                EdgeWork w = this;
                Solid solid = sharp;
                for (int pass = 0; pass < 9; pass++)
                {
                    HashSet<Chain> early = w.Leading(new List<Chain>(size.Keys));
                    bool last = early.Count == size.Count || pass == 8;
                    Dictionary<Chain, double> first = new Dictionary<Chain, double>(), now;
                    List<Vec3> marks = new List<Vec3>();
                    foreach (KeyValuePair<Chain, double> k in size)
                        if (last || early.Contains(k.Key)) first[k.Key] = k.Value;
                        else foreach (int q in k.Key.Segs) w.Mark(q, r, marks);
                    EdgeWork f = w.Fine(first, r, chamfer, out now);
                    if (f != w) solid = new Solid(f.s);
                    solid = f.Done(solid, now, chamfer, steps, notes, odd);
                    if (notes.Count > 0 || solid.Shell == null) return null;
                    if (last) break;
                    EdgeWork before = w;
                    w = new EdgeWork(solid.Shell, r) { asked = asked };
                    size = new Dictionary<Chain, double>();
                    foreach (Chain c in w.chains) if (marks.Exists(delegate(Vec3 m) { return new Box3(c.Lo, c.Hi).Overlaps(new Box3(m, m), 1e-3) && w.Distance(c, m) < 1e-3; })) size[c] = r;
                    if (chamfer) w.Bridge(before, size);
                }
                course = mine;
                part = parts;
                Dictionary<Chain, double> wanted = new Dictionary<Chain, double>();
                foreach (Chain c in list) wanted[c] = r;
                final = wanted;
                bool good;
                if (!chamfer) { solid = Mended(sharp, solid, wanted, odd, notes, out good); if (!good) return null; }
                if (Broken(solid, wanted, chamfer).Count > 0) return null;
                Say(list, r, chamfer, notes);
                return solid;
            }
            catch (IndexOutOfRangeException) { return null; }
            catch (ArgumentException) { return null; }
            catch (NullReferenceException) { return null; }
            catch (AggregateException) { return null; }
            finally { course = null; part = null; fades = null; lax = was; }
        }

        double Rough(Solid made, List<Chain> list, double r)
        {
            if (made.Shell == null) return double.MaxValue;
            Dictionary<Chain, double> size = new Dictionary<Chain, double>();
            foreach (Chain c in list) size[c] = r;
            stops = Finishes(size);
            double sum = 0;
            foreach (Flaw f in Flaws(made, chains.FindAll(delegate(Chain c) { return !size.ContainsKey(c); }))) sum += f.Length;
            return sum;
        }

        void Say(List<Chain> list, double r, bool chamfer, List<string> notes)
        {
            int n = 0;
            double least = 1;
            Vec3 where = new Vec3(0, 0, 0);
            foreach (Chain c in list)
            {
                List<double[]> way;
                if (!course.TryGetValue(c, out way)) continue;
                n++;
                foreach (double[] x in way)
                {
                    if (x[1] >= least) continue;
                    least = x[1];
                    double left = x[0];
                    foreach (int q in c.Segs) { if (left > segs[q].Length) { left -= segs[q].Length; continue; } where = along[q] ? V[segs[q].U] + segs[q].Way * left : V[segs[q].V] - segs[q].Way * left; break; }
                }
            }
            if (n > 0 && least * r < 0.15) notes.Add((chamfer ? "a chamfer of " : "a radius of ") + ModelCheck.Mm(r) + " mm tapers off on " + (n == 1 ? "one edge " : n + " edges ") + "where the face beside it runs out to a point, near " + ModelCheck.P(where) + "; everywhere else it has its full size");
            else if (n > 0) notes.Add((chamfer ? "a chamfer of " : "a radius of ") + ModelCheck.Mm(r) + " mm doesn't fit everywhere on " + (n == 1 ? "one edge, " : n + " edges, the first ") + "near " + ModelCheck.P(where) + ", where the face runs out; there it narrows to " + ModelCheck.Mm(Math.Max(0.01, least * r)) + " mm");
        }

        void Bridge(EdgeWork before, Dictionary<Chain, double> size)
        {
            Dictionary<int, double>[] ends = { new Dictionary<int, double>(), new Dictionary<int, double>() };
            foreach (KeyValuePair<Chain, double> k in size) foreach (int e in EndsOf(k.Key)) ends[k.Key.Convex ? 0 : 1][k.Key.Points[e]] = k.Value;
            foreach (Chain c in chains)
            {
                if (size.ContainsKey(c)) continue;
                double least = double.MaxValue;
                int met = 0;
                foreach (int e in EndsOf(c)) { double h; if (ends[c.Convex ? 0 : 1].TryGetValue(c.Points[e], out h)) { met++; least = Math.Min(least, h); } }
                if (met < 2) continue;
                Vec3 mid = (V[segs[c.Segs[c.Segs.Count / 2]].U] + V[segs[c.Segs[c.Segs.Count / 2]].V]) / 2;
                if (!before.chains.Exists(delegate(Chain o) { return before.Distance(o, mid) < 1e-3; })) size[c] = least;
            }
        }

        List<Chain> Broken(Solid made, Dictionary<Chain, double> size, bool chamfer)
        {
            List<Chain> bad = new List<Chain>();
            if (made.Shell == null) return new List<Chain>(size.Keys);
            MeshIndex ix = new MeshIndex(made.ToMesh());
            foreach (KeyValuePair<Chain, double> e in size)
            {
                double r = e.Value;
                for (int i = 0; i < 12 && r > 0 && Astray(ix, e.Key, r, size, chamfer); i++) r = i == 11 ? 0 : r * 0.82;
                if (r == 0) bad.Add(e.Key);
            }
            return bad;
        }

        bool Astray(MeshIndex made, Chain c, double r, Dictionary<Chain, double> size, bool chamfer)
        {
            double walked = 0;
            int hop = Math.Max(1, c.Segs.Count / 24), seen = 0, off = 0;
            for (int i = 0; i < c.Segs.Count; i++)
            {
                Seg g = segs[c.Segs[i]];
                double from = walked, wide = 1.3 * Width(c.Segs[i], r, chamfer) + 0.2 * r;
                walked += g.Length;
                if (i % hop != 0 && g.Length < 2 * r) continue;
                if (!c.Closed && (walked < wide || c.Length - from < wide)) continue;
                List<double[]> way;
                bool bent = course != null && course.TryGetValue(c, out way);
                Profile p = Cut(c.Segs[i], true, r, chamfer, 4, null);
                if (!p.Fits && !bent) continue;
                int n = 1 + Math.Min(12, (int)(g.Length / (2 * r)));
                for (int j = 0; j < n; j++)
                {
                    double go = (j + 0.5) / n * g.Length;
                    if (!c.Closed && (from + go < wide || c.Length - from - go < wide)) continue;
                    bool miss = false, test = false;
                    if (bent)
                    {
                        double here = Along(course[c], from + go);
                        if (here < 0.1) continue;
                        p = Cut(c.Segs[i], true, r * here, chamfer, 4, null);
                        if (!p.Fits) continue;
                    }
                    for (int k = 1; k < 4; k++)
                    {
                        Vec3 x = p.P[k] + g.Way * (go - g.Length / 2), q;
                        int tri;
                        if (!whole.Nearest(x, 2 * r, out q, out tri)) continue;
                        double deep = (q - x).Dot(whole.N[tri]) * (c.Convex ? 1 : -1);
                        if (deep < 0.03 * r + 1e-3 || deep < 0.9 * (q - x).Length) continue;
                        test = true;
                        if (!made.Nearest(x, 0.2 * r + 0.01, out q)) miss = true;
                    }
                    if (!test) continue;
                    seen++;
                    if (!miss) continue;
                    Vec3 spot = V[g.U] + g.Way * go;
                    bool other = false;
                    foreach (KeyValuePair<Chain, double> o in size)
                        if (o.Key != c && new Box3(o.Key.Lo, o.Key.Hi).Overlaps(new Box3(spot, spot), 2.5 * wide) && Distance(o.Key, spot) < wide + 1.3 * Width(o.Key.Segs[0], o.Value, chamfer) + 0.2 * o.Value) other = true;
                    if (other) seen--; else off++;
                }
            }
            return off > 0.1 * seen;
        }

        sealed class Flaw
        {
            public Vec3 Lo, Hi;
            public double Length;
            public bool Must, Split;
            public Vec3 Middle { get { return (Lo + Hi) / 2; } }
        }

        sealed class Finish
        {
            public Vec3 At, Way;
            public double Reach;
            public bool Convex;
            public int Face;
        }

        List<Finish> stops = new List<Finish>();
        readonly Dictionary<int, MeshIndex> faces = new Dictionary<int, MeshIndex>();

        List<Finish> Finishes(Dictionary<Chain, double> size)
        {
            List<Finish> list = new List<Finish>();
            if (sheet == null) Sheets();
            foreach (KeyValuePair<Chain, double> k in size)
                foreach (int e in EndsOf(k.Key))
                {
                    int v = k.Key.Points[e], seg = SegAt(k.Key, e);
                    HashSet<int> seen = new HashSet<int> { Sector(v, segs[seg].Left), Sector(v, segs[seg].Right) };
                    foreach (int t in Around(v))
                    {
                        int face = Sector(v, t);
                        if (!seen.Add(face)) continue;
                        if (at[v].Exists(delegate(int o) { return o != seg && size.ContainsKey(chains[chainOf[o]]) && (Sector(v, segs[o].Left) == face || Sector(v, segs[o].Right) == face); })) continue;
                        list.Add(new Finish { At = V[v], Way = segs[seg].V == v ? segs[seg].Way : -segs[seg].Way, Reach = 3 * k.Value + 2 * Width(seg, k.Value, false), Convex = k.Key.Convex, Face = sheet[t] });
                    }
                }
            return list;
        }

        bool AtFinish(Vec3 p, Vec3 a, Vec3 b)
        {
            foreach (Finish o in stops)
            {
                if ((o.At - p).Length > o.Reach) continue;
                MeshIndex face;
                if (!faces.TryGetValue(o.Face, out face))
                {
                    List<int> tris = new List<int>();
                    for (int i = 0; i < sheet.Length; i++) if (sheet[i] == o.Face) tris.Add(i);
                    faces[o.Face] = face = Index(tris);
                }
                Vec3 q;
                int tri;
                if (!face.Nearest(p, o.Reach, out q, out tri)) continue;
                Vec3 up = face.N[tri], off = p - q;
                if (Math.Abs(off.Dot(up)) < 2e-3 + 0.05 * off.Length && Math.Max(up.Dot(a), up.Dot(b)) > 0.98) return true;
            }
            return false;
        }

        List<Flaw> Flaws(Solid made, List<Chain> left, Box3 near = null)
        {
            List<Flaw> r = new List<Flaw>();
            Mesh m = made.ToMesh();
            if (near != null)
            {
                Mesh all = m;
                m = new Mesh();
                Dictionary<int, int> to = new Dictionary<int, int>();
                foreach (int[] t in all.Triangles)
                {
                    Vec3 a = all.Vertices[t[0]], b = all.Vertices[t[1]], c = all.Vertices[t[2]];
                    if (!near.Overlaps(new Box3(Vec3.Min(a, Vec3.Min(b, c)), Vec3.Max(a, Vec3.Max(b, c))), 0.1)) continue;
                    int[] n = new int[3];
                    for (int k = 0; k < 3; k++) if (!to.TryGetValue(t[k], out n[k])) { to[t[k]] = n[k] = m.Vertices.Count; m.Vertices.Add(all.Vertices[t[k]]); }
                    m.Triangles.Add(n);
                }
            }
            SceneMesh s = new SceneMesh(m);
            for (int i = 0; i < s.Edges.Count; i++)
            {
                int[] e = s.Edges[i];
                if (e[3] < 0 || e[4] == 0 && (s.Step[i] || s.N[e[2]].Dot(s.N[e[3]]) > 0.8)) continue;
                Vec3 a = m.Vertices[e[0]], b = m.Vertices[e[1]];
                Flaw f = new Flaw { Lo = Vec3.Min(a, b), Hi = Vec3.Max(a, b), Length = (a - b).Length, Split = e[4] != 0 };
                if (f.Length < 1e-3 || left.Exists(delegate(Chain c) { return Distance(c, f.Middle) < 0.02; }) || AtFinish(f.Middle, s.N[e[2]], s.N[e[3]])) continue;
                r.Add(f);
            }
            return r;
        }

        bool OnEdge(Dictionary<Chain, double> size, Vec3 p)
        {
            foreach (Chain c in size.Keys) if (Distance(c, p) < 0.02) return true;
            return false;
        }

        static double Within(List<Flaw> flaws, Box3 room)
        {
            double sum = 0;
            foreach (Flaw f in flaws) if (Inside(room, f.Middle)) sum += f.Length;
            return sum;
        }

        static bool Inside(Box3 b, Vec3 p) { return p.X > b.Min.X && p.Y > b.Min.Y && p.Z > b.Min.Z && p.X < b.Max.X && p.Y < b.Max.Y && p.Z < b.Max.Z; }

        bool Crosses(Chain c, Box3 b)
        {
            foreach (int q in c.Segs)
            {
                Vec3 p = V[segs[q].U], d = V[segs[q].V] - p;
                double from = 0, to = 1;
                for (int k = 0; k < 3; k++)
                {
                    char x = "XYZ"[k];
                    double o = Coord(p, x), go = Coord(d, x), lo = Coord(b.Min, x), hi = Coord(b.Max, x);
                    if (Math.Abs(go) < 1e-12) { if (o < lo || o > hi) to = -1; continue; }
                    double s = (lo - o) / go, t = (hi - o) / go;
                    from = Math.Max(from, Math.Min(s, t));
                    to = Math.Min(to, Math.Max(s, t));
                }
                if (from <= to) return true;
            }
            return false;
        }

        Solid Mended(Solid sharp, Solid made, Dictionary<Chain, double> size, List<Vec3> odd, List<string> notes, out bool good)
        {
            good = true;
            List<Chain> left = chains.FindAll(delegate(Chain c) { return !size.ContainsKey(c); });
            stops = Finishes(size);
            List<Flaw> flaws = Flaws(made, left);
            foreach (Vec3 p in odd) flaws.Add(new Flaw { Lo = p, Hi = p, Must = true });
            if (flaws.Count == 0) return made;
            double r = 0;
            foreach (double d in size.Values) r = Math.Max(r, d);
            if (r <= 0) return made;
            int[] group = new int[flaws.Count];
            for (int i = 0; i < group.Length; i++) group[i] = i;
            Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>(LongKeys.Mixed);
            for (int i = 0; i < flaws.Count; i++)
            {
                Vec3 p = flaws[i].Middle;
                int x = (int)Math.Floor(p.X / (1.5 * r)), y = (int)Math.Floor(p.Y / (1.5 * r)), z = (int)Math.Floor(p.Z / (1.5 * r));
                for (int k = 0; k < 27; k++)
                {
                    List<int> l;
                    if (!grid.TryGetValue(Cell(x + k % 3 - 1, y + k / 3 % 3 - 1, z + k / 9 - 1), out l)) continue;
                    foreach (int j in l) if ((flaws[j].Middle - p).Length < 1.5 * r) { int a = Surface.Root(group, i), b = Surface.Root(group, j); if (a != b) group[a] = b; }
                }
                List<int> mine;
                if (!grid.TryGetValue(Cell(x, y, z), out mine)) grid[Cell(x, y, z)] = mine = new List<int>();
                mine.Add(i);
            }
            Dictionary<int, Box3> spots = new Dictionary<int, Box3>();
            Dictionary<int, double> sums = new Dictionary<int, double>();
            HashSet<int> must = new HashSet<int>();
            for (int i = 0; i < flaws.Count; i++)
            {
                Box3 b;
                int g = Surface.Root(group, i);
                if (!spots.TryGetValue(g, out b)) spots[g] = b = new Box3(flaws[i].Lo, flaws[i].Hi);
                b.Min = Vec3.Min(b.Min, flaws[i].Lo);
                b.Max = Vec3.Max(b.Max, flaws[i].Hi);
                double sum;
                sums.TryGetValue(g, out sum);
                sums[g] = sum + flaws[i].Length;
                if (flaws[i].Must) must.Add(g);
            }
            List<int> keys = new List<int>(spots.Keys);
            for (int i = 0; i < keys.Count; i++)
                for (int j = 0; j < keys.Count; j++)
                {
                    if (i == j) continue;
                    Box3 a = spots[keys[i]], b = spots[keys[j]];
                    if (!a.Overlaps(b, 2.2 * r)) continue;
                    Vec3 lo = Vec3.Min(a.Min, b.Min), hi = Vec3.Max(a.Max, b.Max);
                    if (Math.Max(hi.X - lo.X, Math.Max(hi.Y - lo.Y, hi.Z - lo.Z)) > 11 * r) continue;
                    spots[keys[i]] = new Box3(lo, hi);
                    sums[keys[i]] += sums[keys[j]];
                    if (must.Contains(keys[j])) must.Add(keys[i]);
                    spots.Remove(keys[j]);
                    keys.RemoveAt(j);
                    if (j < i) i--;
                    j = -1;
                }
            int rough = 0;
            string where = null;
            keys.RemoveAll(delegate(int k) { return !must.Contains(k) && sums[k] < 0.1 + 0.2 * r; });
            if (keys.Count == 0) return made;
            detail = Math.Max(4, Math.Min(asked, 5.5 * Math.Max(1, Math.Min(1.6, Math.Pow(8.0 / keys.Count, 1.0 / 3)))));
            Patch[] ready = new Patch[keys.Count];
            if (sheet == null) Sheets();
            Action<int> cut = delegate(int i) { ready[i] = Cut(sharp, size, left, Grown(spots[keys[i]], 1.83 * r)); };
            if (keys.Count > 1) System.Threading.Tasks.Parallel.For(0, keys.Count, cut); else cut(0);
            if (whole == null) whole = new MeshIndex(sharp.ToMesh());
            Solid tubes = made;
            Func<Patch, Patch> sane = delegate(Patch p) { if (p.S != null && Strays(tubes, p) < 0) { p.S = null; p.Possible = false; } return p; };
            foreach (Patch p in ready) sane(p);
            for (int i = 0; i < keys.Count; i++) if (lax && must.Contains(keys[i]) && !ready[i].Possible) { good = false; return made; }
            List<int> open = new List<int>(), all = new List<int>();
            for (int i = 0; i < keys.Count; i++) { open.Add(i); if (ready[i].S != null) all.Add(i); }
            for (int turn = 0; turn < 3 && all.Count > 1; turn++)
            {
                List<Patch> set = all.ConvertAll(delegate(int i) { return ready[i]; });
                Solid better = Replaced(made, set);
                if (better == null) break;
                List<int> bad = all.FindAll(delegate(int i) { return Verdict(better, flaws, left, ready[i], must.Contains(keys[i])) != 0; });
                if (bad.Count == 0) { made = better; open.RemoveAll(all.Contains); break; }
                all.RemoveAll(bad.Contains);
            }
            foreach (int at in open)
            {
                bool needed = must.Contains(keys[at]);
                Box3 spot = spots[keys[at]];
                bool possible = true, done = false, refused = false;
                for (int turn = 0; turn < 2 && possible && !done; turn++)
                {
                    Patch patch = turn == 0 ? ready[at] : sane(Cut(sharp, size, left, Grown(spot, 2.71 * r)));
                    possible = patch.Possible;
                    refused = !possible && !patch.Open;
                    Solid better = Replaced(made, new List<Patch> { patch });
                    if (better == null) continue;
                    int verdict = Verdict(better, flaws, left, patch, needed);
                    if (verdict == 0 || verdict == 1 && Strays(made, patch) > 0) { made = better; done = true; }
                    if (verdict == 1) possible = false;
                }
                if (needed && !done) { good = false; if (lax) return made; }
                if (done || !possible && !needed && !refused) continue;
                double raw = 0;
                foreach (Flaw f in flaws) if (Inside(Grown(spot, 0.1), f.Middle) && (refused || f.Split || OnEdge(size, f.Middle))) raw += f.Length;
                if (raw < (refused ? 3 : 0.5) * r) continue;
                rough++;
                where = where ?? ModelCheck.P(spot.Center);
            }
            if (rough > 0) notes.Add("round_edges left sharp spots in " + (rough == 1 ? "one place, near " : rough + " places, the first near ") + where + "; look there with close_up, and pick fewer edges or another size if it shows");
            return made;
        }

        int Strays(Solid made, Patch patch)
        {
            Box3 core = Grown(patch.Room, -0.25 * patch.R);
            MeshIndex ix = new MeshIndex(patch.S.ToMesh());
            Surface m = made.Shell;
            double far = 0.05 * patch.R;
            int off = 0;
            for (int i = 0; i < m.T.Length; i += 3)
            {
                Vec3 a = m.V[m.T[i]], b = m.V[m.T[i + 1]], c = m.V[m.T[i + 2]], q;
                Box3 box = new Box3(Vec3.Min(a, Vec3.Min(b, c)), Vec3.Max(a, Vec3.Max(b, c)));
                if (!core.Overlaps(box, 0)) continue;
                int n = Math.Min(24, 1 + (int)(Math.Max((b - a).Length, Math.Max((c - b).Length, (a - c).Length)) / (0.5 * patch.R)));
                for (int u = 0; u <= n; u++)
                    for (int v = 0; v <= n - u; v++)
                    {
                        Vec3 p = a + (b - a) * (u / (double)n) + (c - a) * (v / (double)n);
                        if (!Inside(core, p) || ix.Nearest(p, far, out q)) continue;
                        if (!whole.Nearest(p, 0.02 * patch.R, out q)) off++;
                        else if (!ix.Nearest(p, patch.R, out q) && !ix.Nearest(p, Reach(p, patch.R), out q)) return -1;
                    }
            }
            return off;
        }

        double Reach(Vec3 p, double r)
        {
            double most = r;
            foreach (Chain c in final.Keys)
            {
                if (!new Box3(c.Lo, c.Hi).Overlaps(new Box3(p, p), 8 * r)) continue;
                foreach (int k in c.Segs)
                {
                    double cos = Math.Sqrt(Math.Max(0.015, (1 + Normal(segs[k].Left).Dot(Normal(segs[k].Right))) / 2)), deep = 1.1 * r * (1 / cos - 1);
                    if (deep > most && Distance(k, p) < 1.1 * r * Math.Sqrt(1 - cos * cos) / cos) most = deep;
                }
            }
            return most;
        }

        static Box3 Grown(Box3 b, double by) { Vec3 m = new Vec3(by, by, by); return new Box3(b.Min - m, b.Max + m); }

        static long Cell(long x, long y, long z) { return (x * 73856093L) ^ (y * 19349663L) ^ (z * 83492791L); }

        int Verdict(Solid better, List<Flaw> flaws, List<Chain> left, Patch patch, bool needed)
        {
            Box3 look = Grown(patch.Room, 0.1 * patch.R), core = Grown(patch.Room, -0.25 * patch.R);
            List<Flaw> still = Flaws(better, left, look);
            double before = Within(flaws, look), after = Within(still, look), inner = Within(still, core);
            if (after <= 0.3 * before + (needed ? 0.1 * patch.R : 0) || needed && after - inner < 0.2 * patch.R) return 0;
            return inner > 0.3 * before ? 1 : 2;
        }

        sealed class Patch
        {
            public Box3 Room;
            public bool Possible, Open;
            public double R;
            public Solid S;
        }

        int[] sheet;
        MeshIndex whole;
        Dictionary<Chain, double> final;

        void Sheets()
        {
            int[] p = new int[s.Count];
            for (int i = 0; i < p.Length; i++) p[i] = i;
            for (int i = 0; i < beside.Length; i++) if (beside[i] >= 0) { int a = Surface.Root(p, i / 3), b = Surface.Root(p, beside[i]); if (a != b) p[a] = b; }
            for (int i = 0; i < p.Length; i++) p[i] = Surface.Root(p, i);
            sheet = p;
        }

        bool Keeps(Mesh skin, Box3 room, double r)
        {
            MeshIndex ix = new MeshIndex(skin);
            Dictionary<int, int[]> seen = new Dictionary<int, int[]>();
            Box3 inner = Grown(room, -0.3 * r);
            for (int i = 0; i < s.Count; i++)
            {
                Vec3 a = V[T[3 * i]], b = V[T[3 * i + 1]], c = V[T[3 * i + 2]];
                Vec3 lo = Vec3.Min(a, Vec3.Min(b, c)), hi = Vec3.Max(a, Vec3.Max(b, c));
                if (!inner.Overlaps(new Box3(lo, hi), 0)) continue;
                int id = sheet[i], n = Math.Min(40, 1 + (int)(Math.Max((b - a).Length, Math.Max((c - b).Length, (a - c).Length)) / (0.25 * r)));
                int[] tally;
                if (!seen.TryGetValue(id, out tally)) seen[id] = tally = new int[2];
                for (int u = 0; u < n; u++)
                    for (int v = 0; v < n - u; v++)
                    {
                        Vec3 p = a + (b - a) * ((u + 1.0 / 3) / n) + (c - a) * ((v + 1.0 / 3) / n), q;
                        if (!Inside(inner, p)) continue;
                        int tri;
                        tally[0]++;
                        if (tally[1] == 0 && ix.Nearest(p, 0.02 * r, out q, out tri) && ix.N[tri].Dot(Normal(i)) > 0.9) tally[1]++;
                    }
            }
            foreach (int[] t in seen.Values) if (t[0] > 3 && t[1] == 0) return false;
            return true;
        }

        Patch Cut(Solid sharp, Dictionary<Chain, double> size, List<Chain> left, Box3 room)
        {
            Patch p = new Patch { Room = room };
            bool convex = false, concave = false;
            Chain any = null;
            foreach (KeyValuePair<Chain, double> k in size)
            {
                if (!Crosses(k.Key, room)) continue;
                if (p.R > 0 && Math.Abs(k.Value - p.R) > 1e-3 * p.R) { p.Open = true; return p; }
                p.R = k.Value;
                any = k.Key;
                if (k.Key.Convex) convex = true; else concave = true;
            }
            double r = p.R;
            if (any == null || Math.Max(room.Size.X, Math.Max(room.Size.Y, room.Size.Z)) > 40 * r || room.Size.X * room.Size.Y * room.Size.Z > 4096 * r * r * r) return p;
            foreach (Chain c in left) if ((c.Convex ? convex : concave) && Crosses(c, room)) { p.Open = true; return p; }
            if (course != null && Narrow(size, room)) { p.Open = true; return p; }
            if (stops.Exists(delegate(Finish o) { return Inside(room, o.At); })) return p;
            p.Possible = true;
            Mesh low, high;
            if (!RollingBall.Round(sharp, Grown(room, 0.35 * r), r, r / detail, Math.Max(0.003, 0.005 * r), convex, concave, out low, out high) || !Keeps(low ?? high, room, r)) return p;
            Facet look = s.F[s.G[segs[any.Segs[0]].Left]];
            Solid here = sharp.Intersection(Block(room));
            if (low != null) here = here.Union(Dressed(Solid.FromMesh(low).Intersection(Block(room)), look));
            if (high != null) here = here.Intersection(Dressed(Solid.FromMesh(high), look));
            if (here.Shell != null && !here.IsEmpty) p.S = here;
            return p;
        }

        bool Narrow(Dictionary<Chain, double> size, Box3 room)
        {
            foreach (KeyValuePair<Chain, List<double[]>> k in course)
            {
                if (!size.ContainsKey(k.Key) || !Crosses(k.Key, room)) continue;
                double from = 0;
                foreach (int q in k.Key.Segs)
                {
                    Vec3 a = along[q] ? V[segs[q].U] : V[segs[q].V], b = along[q] ? V[segs[q].V] : V[segs[q].U];
                    int n = 1 + (int)(segs[q].Length / 0.5);
                    for (int i = 0; i <= n; i++) if (Inside(room, a + (b - a) * ((double)i / n)) && Along(k.Value, from + segs[q].Length * i / n) < 0.97) return true;
                    from += segs[q].Length;
                }
            }
            return false;
        }

        static Solid Block(Box3 room) { return Solid.Cube(room.Size.X, room.Size.Y, room.Size.Z).Translate(room.Min.X, room.Min.Y, room.Min.Z); }

        static Solid Replaced(Solid made, List<Patch> patches)
        {
            double most = 0;
            foreach (Patch p in patches)
            {
                if (p.S == null || p.S.Shell == null) return null;
                most += 8 * p.R * p.R * p.R + 0.1 * p.Room.Size.X * p.Room.Size.Y * p.Room.Size.Z;
            }
            Solid holes = Solid.UnionAll(patches.ConvertAll(delegate(Patch p) { return Block(p.Room); })), parts = Solid.UnionAll(patches.ConvertAll(delegate(Patch p) { return p.S; }));
            Solid better = made.Difference(holes).Union(parts);
            return better.Shell != null && Math.Abs(better.Volume - made.Volume) < most ? better : null;
        }

        HashSet<Chain> Leading(List<Chain> list)
        {
            Dictionary<int, List<int>> meet = new Dictionary<int, List<int>>();
            int[] group = new int[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                group[i] = i;
                foreach (int e in EndsOf(list[i]))
                {
                    List<int> l;
                    if (!meet.TryGetValue(list[i].Points[e], out l)) meet[list[i].Points[e]] = l = new List<int>();
                    l.Add(i);
                }
            }
            foreach (List<int> l in meet.Values)
                foreach (int i in l)
                    foreach (int j in l)
                        if (list[i].Convex == list[j].Convex) { int a = Surface.Root(group, i), b = Surface.Root(group, j); if (a != b) group[a] = b; }
            HashSet<int> wait = new HashSet<int>();
            foreach (List<int> l in meet.Values)
            {
                if (l.Count != 3) continue;
                int up = 0;
                foreach (int i in l) if (list[i].Convex) up++;
                if (up == 0 || up == 3) continue;
                foreach (int i in l) if (list[i].Convex != (up == 1)) wait.Add(Surface.Root(group, i));
            }
            HashSet<Chain> r = new HashSet<Chain>();
            for (int i = 0; i < list.Count; i++) if (!wait.Contains(Surface.Root(group, i))) r.Add(list[i]);
            return r.Count > 0 ? r : new HashSet<Chain>(list.FindAll(delegate(Chain c) { return c.Convex; }));
        }

        Solid Done(Solid solid, Dictionary<Chain, double> size, bool chamfer, int steps, List<string> notes, List<Vec3> odd)
        {
            List<Tool>[] tools = { new List<Tool>(), new List<Tool>() };
            double room = 1;
            MeshIndex all = null;
            Func<MeshIndex> body = delegate { return all ?? (all = new MeshIndex(solid.ToMesh())); };
            for (int side = 0; side < 2; side++)
            {
                Dictionary<double, List<Chain>> by = new Dictionary<double, List<Chain>>();
                foreach (KeyValuePair<Chain, double> c in size)
                {
                    List<Chain> l;
                    if (c.Key.Convex != (side == 0)) continue;
                    if (!by.TryGetValue(c.Value, out l)) by[c.Value] = l = new List<Chain>();
                    l.Add(c.Key);
                    room += 4 * c.Value * c.Value * (c.Key.Length + c.Value);
                }
                foreach (KeyValuePair<double, List<Chain>> k in by)
                    foreach (Tool t in Work(k.Value, k.Key, chamfer, steps, notes, odd))
                        if (t.Sound(k.Key, side == 0, body) || t.Clip(k.Key, odd) && t.Sound(k.Key, side == 0, body)) tools[side].Add(t); else odd.AddRange(t.Where);
            }
            Solid made = solid;
            for (int side = 1; side >= 0; side--)
                if (tools[side].Count > 0) made = Worked(made, Solid.UnionAll(tools[side].ConvertAll(delegate(Tool t) { return t.S; })), side);
            if (made.Shell != null && Math.Abs(made.Volume - solid.Volume) < room) return made;
            made = solid;
            for (int side = 1; side >= 0; side--)
                foreach (Tool t in tools[side])
                {
                    Solid next = Worked(made, t.S, side);
                    double change = next.Volume - made.Volume;
                    if (next.Shell != null && Math.Abs(change) <= 1.01 * t.S.Volume + 1e-6 && (side == 0 ? change < 1e-6 : change > -1e-6)) made = next;
                    else odd.AddRange(t.Where);
                }
            return made;
        }

        static Solid Worked(Solid solid, Solid tool, int side) { return side == 0 ? solid.Difference(tool) : solid.Union(tool); }
    }
}
