using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    static class Forms
    {
        const double Rad = Math.PI / 180;

        static int Seam(List<Vec3[]> rings, SweepSpec o, List<Vec3> path)
        {
            if (!o.Closed || Math.Abs(o.Twist % 360) < 1e-9) return 0;
            Vec3[] first = rings[0];
            int m = first.Length, best = 0;
            Vec3 way = (path[1] - path[0]).Normalized + (path[0] - path[path.Count - 1]).Normalized;
            double least = double.MaxValue;
            Vec3 axis = way.Normalized;
            for (int s = 0; s < m; s++)
            {
                double worst = 0;
                for (int k = 0; k < m && worst < least; k++) worst = Math.Max(worst, (path[0] + Turn(first[k] - path[0], axis, -o.Twist * Rad) - first[(k + s) % m]).Length);
                if (worst < least) { least = worst; best = s; }
            }
            if (least > 0.02) o.Slip = Math.Max(o.Slip, least);
            return best;
        }

        static List<List<Vec3>> Quads(List<Vec3[]> rings, bool closed, int seam = 0)
        {
            List<List<Vec3>> faces = new List<List<Vec3>>();
            int n = rings[0].Length, last = closed ? rings.Count : rings.Count - 1;
            for (int s = 0; s < last; s++)
            {
                Vec3[] a = rings[s], b = rings[(s + 1) % rings.Count];
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n, turn = closed && s == last - 1 ? seam : 0;
                    Quad(faces, a[i], a[j], b[(j + turn) % n], b[(i + turn) % n]);
                }
            }
            return faces;
        }

        static bool Near(Vec3 a, Vec3 b) { return (a - b).Length < 2e-5; }

        static void Quad(List<List<Vec3>> faces, Vec3 a, Vec3 b, Vec3 c, Vec3 d)
        {
            bool ab = Near(a, b), bc = Near(b, c), cd = Near(c, d), da = Near(d, a);
            if ((ab && cd) || (bc && da)) return;
            if (ab || bc) { if (!Near(a, c) && !Near(c, d) && !Near(d, a)) faces.Add(new List<Vec3> { a, c, d }); return; }
            if (cd || da) { if (!Near(a, b) && !Near(b, c) && !Near(c, a)) faces.Add(new List<Vec3> { a, b, c }); return; }
            Vec3 n = (c - a).Cross(d - b);
            double l = n.Length;
            if (l > 1e-12 && Math.Abs((b - a).Dot(n) / l) < 1e-7 && Convex(a, b, c, d, n)) { faces.Add(new List<Vec3> { a, b, c, d }); return; }
            if ((c - a).Length <= (d - b).Length)
            {
                faces.Add(new List<Vec3> { a, b, c });
                faces.Add(new List<Vec3> { a, c, d });
            }
            else
            {
                faces.Add(new List<Vec3> { a, b, d });
                faces.Add(new List<Vec3> { b, c, d });
            }
        }

        static bool Convex(Vec3 a, Vec3 b, Vec3 c, Vec3 d, Vec3 n)
        {
            return (b - a).Cross(c - b).Dot(n) > 0 && (c - b).Cross(d - c).Dot(n) > 0 && (d - c).Cross(a - d).Dot(n) > 0 && (a - d).Cross(b - a).Dot(n) > 0;
        }

        internal static Solid Shut(List<List<Vec3>> faces) { return Closed(faces); }

        internal static List<List<Vec3>> Aligned(List<List<Vec3>> faces)
        {
            Dictionary<string, int> ids = new Dictionary<string, int>();
            Func<Vec3, int> id = delegate(Vec3 v)
            {
                string k = Math.Round(v.X, 6) + "," + Math.Round(v.Y, 6) + "," + Math.Round(v.Z, 6);
                int i;
                if (!ids.TryGetValue(k, out i)) ids[k] = i = ids.Count;
                return i;
            };
            int n = faces.Count;
            Dictionary<long, List<int>> by = new Dictionary<long, List<int>>(LongKeys.Mixed);
            int[][] f = new int[n][];
            for (int i = 0; i < n; i++)
            {
                f[i] = faces[i].ConvertAll(delegate(Vec3 v) { return id(v); }).ToArray();
                for (int k = 0; k < f[i].Length; k++)
                {
                    int a = f[i][k], b = f[i][(k + 1) % f[i].Length];
                    long key = a < b ? Surface.Key(a, b) : Surface.Key(b, a);
                    List<int> l;
                    if (!by.TryGetValue(key, out l)) by[key] = l = new List<int>(2);
                    l.Add(i);
                }
            }
            bool[] seen = new bool[n];
            for (int s = 0; s < n; s++)
            {
                if (seen[s]) continue;
                Stack<int> todo = new Stack<int>();
                todo.Push(s);
                seen[s] = true;
                while (todo.Count > 0)
                {
                    int i = todo.Pop();
                    for (int k = 0; k < f[i].Length; k++)
                    {
                        int a = f[i][k], b = f[i][(k + 1) % f[i].Length];
                        foreach (int j in by[a < b ? Surface.Key(a, b) : Surface.Key(b, a)])
                        {
                            if (seen[j]) continue;
                            seen[j] = true;
                            for (int q = 0; q < f[j].Length; q++)
                                if (f[j][q] == a && f[j][(q + 1) % f[j].Length] == b) { Array.Reverse(f[j]); faces[j].Reverse(); break; }
                            todo.Push(j);
                        }
                    }
                }
            }
            return faces;
        }

        static Solid Closed(List<List<Vec3>> faces)
        {
            double v = 0;
            foreach (List<Vec3> f in faces) for (int i = 1; i + 1 < f.Count; i++) v += f[0].Dot(f[i].Cross(f[i + 1]));
            if (v < 0) foreach (List<Vec3> f in faces) f.Reverse();
            return Solid.FromFaces(faces, 0);
        }

        static List<int[]> Cap(List<Vec2> ring)
        {
            List<double[]> p = new List<double[]>();
            List<int> idx = new List<int>();
            for (int i = 0; i < ring.Count; i++) { p.Add(new[] { ring[i].X, ring[i].Y }); idx.Add(i); }
            return Ears.Triangulate2D(p, idx);
        }

        static Vec3 Turn(Vec3 v, Vec3 axis, double angle)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            return v * c + axis.Cross(v) * s + axis * (axis.Dot(v) * (1 - c));
        }

        static Vec3 Carry(Vec3 v, Vec3 from, Vec3 to)
        {
            Vec3 ax = from.Cross(to);
            double s = ax.Length, c = from.Dot(to);
            if (s < 1e-12) return v;
            return Turn(v, ax / s, Math.Atan2(s, c));
        }

        public sealed class SweepSpec
        {
            public bool Closed, Upright;
            public Vec3 Normal;
            public bool HasNormal;
            public double Twist, ScaleX = 1, ScaleY = 1, Slip;
            public Func<double, double> Size;
        }

        public static List<Vec3> Tidy(List<Vec3> path, bool closed)
        {
            List<Vec3> p = new List<Vec3>();
            foreach (Vec3 v in path) if (p.Count == 0 || (v - p[p.Count - 1]).Length > 1e-7) p.Add(v);
            while (closed && p.Count > 1 && (p[0] - p[p.Count - 1]).Length <= 1e-7) p.RemoveAt(p.Count - 1);
            return p;
        }

        public static Solid Sweep(Shape2D shape, List<Vec3> raw, SweepSpec o, out bool folds)
        {
            folds = false;
            List<Vec3> path = Tidy(raw, o.Closed);
            if (path.Count < 2) throw new ArgumentException("the path needs at least two different points");
            if (o.Closed && path.Count < 3) throw new ArgumentException("a closed path needs at least three different points");
            List<Solid> pieces = new List<Solid>();
            foreach (List<List<Vec2>> g in shape.Groups())
            {
                List<Vec2> pts;
                List<int[]> cap;
                if (Ears.WithHoles(g, out pts, out cap))
                {
                    List<Vec3[]> rings = Frames(pts, path, o, 0, ref folds);
                    List<List<Vec3>> faces = new List<List<Vec3>>();
                    int start = 0;
                    for (int q = 0; q < g.Count; q++)
                    {
                        int count = g[q].Count;
                        bool flip = (Shape2D.SignedArea(g[q]) > 0) != (q == 0);
                        List<Vec3[]> own = new List<Vec3[]>();
                        foreach (Vec3[] r in rings)
                        {
                            Vec3[] part = new Vec3[count];
                            for (int i = 0; i < count; i++) part[i] = r[start + (flip ? count - 1 - i : i)];
                            own.Add(part);
                        }
                        faces.AddRange(Quads(own, o.Closed, Seam(own, o, path)));
                        start += count;
                    }
                    if (!o.Closed)
                    {
                        Vec3[] first = rings[0], end = rings[rings.Count - 1];
                        foreach (int[] v in cap)
                        {
                            faces.Add(new List<Vec3> { first[v[2]], first[v[1]], first[v[0]] });
                            faces.Add(new List<Vec3> { end[v[0]], end[v[1]], end[v[2]] });
                        }
                    }
                    pieces.Add(Closed(faces));
                    continue;
                }
                Solid s = SweepRing(g[0], path, o, 0, ref folds);
                if (g.Count > 1)
                {
                    List<Solid> holes = new List<Solid>();
                    bool ignore = false;
                    for (int i = 1; i < g.Count; i++) holes.Add(SweepRing(g[i], path, o, o.Closed ? 0 : 1e-3, ref ignore));
                    s = s.Difference(Solid.UnionAll(holes));
                }
                pieces.Add(s);
            }
            return Solid.UnionAll(pieces);
        }

        static Solid SweepRing(List<Vec2> source, List<Vec3> path, SweepSpec o, double extend, ref bool folds)
        {
            List<Vec2> ring = new List<Vec2>(source);
            if (Shape2D.SignedArea(ring) < 0) ring.Reverse();
            List<Vec3[]> rings = Frames(ring, path, o, extend, ref folds);
            List<List<Vec3>> faces = Quads(rings, o.Closed, Seam(rings, o, path));
            if (!o.Closed)
            {
                Vec3[] first = rings[0], end = rings[rings.Count - 1];
                foreach (int[] t in Cap(ring))
                {
                    faces.Add(new List<Vec3> { first[t[2]], first[t[1]], first[t[0]] });
                    faces.Add(new List<Vec3> { end[t[0]], end[t[1]], end[t[2]] });
                }
            }
            return Closed(faces);
        }

        static Vec3 EndWay(Vec3 a, Vec3 b, Vec3 c, Vec3 d)
        {
            Vec3 u = b - a, v = c - b, w = d - c;
            double lu = u.Length, lv = v.Length, lw = w.Length;
            if (lu < 1e-9 || lv < 1e-9 || lw < 1e-9 || lu > 2 * lv || lv > 2 * lu) return u;
            u = u / lu; v = v / lv; w = w / lw;
            double p = Math.Acos(Math.Max(-1, Math.Min(1, u.Dot(v)))), q = Math.Acos(Math.Max(-1, Math.Min(1, v.Dot(w))));
            if (p > 0.35 || p < 1e-5 || q > p * 1.8 || q < p / 1.8 || u.Cross(v).Dot(v.Cross(w)) <= 0) return u;
            return u * ((2 * lu + lv) / (lu + lv)) - v * (lu / (lu + lv));
        }

        static List<Vec3[]> Frames(List<Vec2> ring, List<Vec3> path, SweepSpec o, double extend, ref bool folds)
        {
            int n = path.Count, segs = o.Closed ? n : n - 1, m = ring.Count;
            Vec3[] dir = new Vec3[segs];
            double[] at = new double[n];
            double length = 0;
            for (int i = 0; i < segs; i++)
            {
                Vec3 d = path[(i + 1) % n] - path[i];
                dir[i] = d.Normalized;
                length += d.Length;
                if (i + 1 < n) at[i + 1] = length;
            }
            Vec3 up = o.HasNormal ? o.Normal.Normalized : Math.Abs(dir[0].Z) > 0.999 ? new Vec3(0, 1, 0) : new Vec3(0, 0, 1);
            Vec3[] ys = new Vec3[segs];
            Vec3 y = up - dir[0] * up.Dot(dir[0]);
            if (y.Length < 1e-9) { y = Math.Abs(dir[0].X) < 0.9 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0); y = y - dir[0] * y.Dot(dir[0]); }
            ys[0] = y.Normalized;
            for (int i = 1; i < segs; i++)
            {
                Vec3 next = Carry(ys[i - 1], dir[i - 1], dir[i]);
                if (o.Upright)
                {
                    Vec3 u = up - dir[i] * up.Dot(dir[i]);
                    if (u.Length > 1e-6) next = u;
                }
                ys[i] = (next - dir[i] * next.Dot(dir[i])).Normalized;
            }
            double slip = 0;
            if (o.Closed && !o.Upright)
            {
                Vec3 back = Carry(ys[segs - 1], dir[segs - 1], dir[0]);
                slip = Math.Atan2(back.Cross(ys[0]).Dot(dir[0]), back.Dot(ys[0]));
            }
            List<Vec3[]> rings = new List<Vec3[]>();
            for (int i = 0; i < n; i++)
            {
                int into = i == 0 ? (o.Closed ? segs - 1 : 0) : i - 1, outof = i < segs ? i : segs - 1;
                Vec3 din = dir[into], dout = dir[outof], bis = din + dout;
                Vec3 yi = i == 0 && o.Closed ? Carry(ys[0], dir[0], din) : ys[into];
                bis = bis.Length < 1e-6 ? din : bis.Normalized;
                if (!o.Closed && n > 3 && i == 0) bis = EndWay(path[0], path[1], path[2], path[3]).Normalized;
                if (!o.Closed && n > 3 && i == n - 1) bis = (EndWay(path[n - 1], path[n - 2], path[n - 3], path[n - 4]) * -1).Normalized;
                Vec3 xi = yi.Cross(din);
                double f = length > 0 ? at[i] / length : 0, turn = (slip * f - o.Twist * Rad * f), c = Math.Cos(turn), s = Math.Sin(turn);
                double size = o.Size != null ? o.Size(f) : 1, kx = (1 + (o.ScaleX - 1) * f) * size, ky = (1 + (o.ScaleY - 1) * f) * size;
                double lean = Math.Max(0.12, din.Dot(bis));
                Vec3 origin = path[i];
                if (extend > 0 && i == 0) origin = origin - din * extend;
                if (extend > 0 && i == n - 1) origin = origin + din * extend;
                Vec3[] r = new Vec3[m];
                for (int k = 0; k < m; k++)
                {
                    double px = ring[k].X * kx, py = ring[k].Y * ky;
                    Vec3 v = xi * (px * c - py * s) + yi * (px * s + py * c);
                    r[k] = origin + v - din * (v.Dot(bis) / lean);
                }
                rings.Add(r);
            }
            for (int i = 0; i < segs && !folds; i++)
            {
                Vec3[] a = rings[i], b = rings[(i + 1) % n];
                for (int k = 0; k < m; k++) if ((b[k] - a[k]).Dot(dir[i]) < -1e-6) { folds = true; break; }
            }
            return rings;
        }

        public static Solid Coil(List<List<Vec3>> sections)
        {
            List<Vec3[]> rings = new List<Vec3[]>();
            foreach (List<Vec3> s in sections) rings.Add(s.ToArray());
            List<List<Vec3>> faces = Quads(rings, false);
            foreach (List<Vec3> f in Solid.Triangulate3D(new List<Vec3>(sections[sections.Count - 1]))) faces.Add(f);
            List<Vec3> first = new List<Vec3>(sections[0]);
            first.Reverse();
            foreach (List<Vec3> f in Solid.Triangulate3D(first)) faces.Add(f);
            return Closed(faces);
        }

        public static Solid Field(double[,] z, double sx, double sy, double floor)
        {
            int nx = z.GetLength(0), ny = z.GetLength(1);
            Func<int, int, bool, Vec3> at = delegate(int i, int j, bool top) { return new Vec3(sx * ((double)i / (nx - 1) - 0.5), sy * ((double)j / (ny - 1) - 0.5), top ? z[i, j] : floor); };
            List<List<Vec3>> faces = new List<List<Vec3>>();
            for (int i = 0; i + 1 < nx; i++)
                for (int j = 0; j + 1 < ny; j++)
                {
                    Quad(faces, at(i, j, true), at(i + 1, j, true), at(i + 1, j + 1, true), at(i, j + 1, true));
                    Quad(faces, at(i, j, false), at(i, j + 1, false), at(i + 1, j + 1, false), at(i + 1, j, false));
                }
            for (int i = 0; i + 1 < nx; i++)
            {
                Quad(faces, at(i, 0, false), at(i + 1, 0, false), at(i + 1, 0, true), at(i, 0, true));
                Quad(faces, at(i + 1, ny - 1, false), at(i, ny - 1, false), at(i, ny - 1, true), at(i + 1, ny - 1, true));
            }
            for (int j = 0; j + 1 < ny; j++)
            {
                Quad(faces, at(0, j + 1, false), at(0, j, false), at(0, j, true), at(0, j + 1, true));
                Quad(faces, at(nx - 1, j, false), at(nx - 1, j + 1, false), at(nx - 1, j + 1, true), at(nx - 1, j, true));
            }
            return Closed(faces);
        }

        static Vec3 Newell(IList<Vec3> p)
        {
            Vec3 n = new Vec3(0, 0, 0);
            for (int i = 0; i < p.Count; i++) n = n + p[i].Cross(p[(i + 1) % p.Count]);
            return n;
        }

        static Vec3 Mean(IList<Vec3> p)
        {
            Vec3 c = new Vec3(0, 0, 0);
            foreach (Vec3 v in p) c = c + v;
            return c / p.Count;
        }

        static double[] Turns(List<Vec3> p, Vec3 u, Vec3 v, out int start)
        {
            int n = p.Count;
            double[] raw = new double[n], r = new double[n];
            start = 0;
            for (int i = 0; i < n; i++)
            {
                Vec3 d = p[(i + 1) % n] - p[i];
                raw[i] = Math.Atan2(d.Dot(v), d.Dot(u));
                if (raw[i] < -1e-7) raw[i] += 2 * Math.PI;
            }
            for (int i = 0; i < n; i++) if (raw[i] < raw[(i + n - 1) % n] - 1e-7) start = i;
            for (int i = 0; i < n; i++) { r[i] = raw[(start + i) % n]; if (i > 0 && r[i] < r[i - 1] - 1e-4) return null; }
            return r;
        }

        static List<int[]> Tangent(List<Vec3> a, List<Vec3> b)
        {
            Vec3 na = Newell(a).Normalized, nb = Newell(b).Normalized;
            if (na.Dot(nb) < 0.7) return null;
            Vec3 axis = (na + nb).Normalized, u = axis.Cross(Math.Abs(axis.X) < 0.6 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0)).Normalized, v = axis.Cross(u);
            int i0, j0, n = a.Count, m = b.Count;
            double[] s = Turns(a, u, v, out i0), t = Turns(b, u, v, out j0);
            if (s == null || t == null) return null;
            List<int[]> r = new List<int[]> { new[] { i0, j0 } };
            for (int x = 0, y = 0; x < n || y < m; )
            {
                double p = x < n ? s[x] : double.MaxValue, q = y < m ? t[y] : double.MaxValue;
                if (Math.Abs(p - q) < 1e-6) { x++; y++; } else if (p < q) x++; else y++;
                r.Add(new[] { (i0 + x) % n, (j0 + y) % m });
            }
            r.RemoveAt(r.Count - 1);
            return r;
        }

        static List<int[]> Match(List<Vec3> a, List<Vec3> b)
        {
            Vec3 shift = Mean(a) - Mean(b);
            int n = a.Count, m = b.Count;
            double[,] d = new double[n, m];
            for (int i = 0; i < n; i++) for (int j = 0; j < m; j++) { Vec3 v = a[i] - b[j] - shift; d[i, j] = v.Dot(v); }
            List<int> starts = new List<int>();
            int near = 0;
            for (int j = 1; j < m; j++) if (d[0, j] < d[0, near]) near = j;
            int reach = Math.Min(m / 2, 6);
            for (int k = -reach; k <= reach; k++) { int j = ((near + k) % m + m) % m; if (!starts.Contains(j)) starts.Add(j); }
            List<int[]> best = null;
            double least = double.MaxValue;
            foreach (int s in starts)
            {
                double[,] cost = new double[n + 1, m + 1];
                byte[,] from = new byte[n + 1, m + 1];
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= m; j++)
                    {
                        double here = d[i % n, (j + s) % m];
                        if (i == 0 && j == 0) { cost[0, 0] = here; continue; }
                        double di = i > 0 && j > 0 ? cost[i - 1, j - 1] : double.MaxValue, up = i > 0 ? cost[i - 1, j] : double.MaxValue, le = j > 0 ? cost[i, j - 1] : double.MaxValue;
                        if (di <= up && di <= le) { cost[i, j] = di + here; from[i, j] = 1; }
                        else if (up <= le) { cost[i, j] = up + here; from[i, j] = 2; }
                        else { cost[i, j] = le + here; from[i, j] = 3; }
                    }
                if (cost[n, m] >= least) continue;
                least = cost[n, m];
                best = new List<int[]>();
                int x = n, y = m;
                while (x > 0 || y > 0)
                {
                    byte step = from[x, y];
                    if (step == 1) { x--; y--; } else if (step == 2) x--; else y--;
                    best.Add(new[] { x % n, (y + s) % m });
                }
                best.Reverse();
            }
            return best;
        }

        public static Solid Skin(List<List<Vec3>> profiles, bool match, bool smooth, bool closed, int slices)
        {
            List<List<Vec3>> p = new List<List<Vec3>>();
            foreach (List<Vec3> q in profiles)
            {
                List<Vec3> t = Tidy(q, true);
                if (t.Count < 3) throw new ArgumentException("every profile of a skin needs at least three different points");
                p.Add(t);
            }
            if (p.Count < 2) throw new ArgumentException("skin needs at least two profiles");
            Vec3 along = Mean(p[1]) - Mean(p[0]);
            for (int i = 0; i < p.Count; i++)
            {
                if (i > 0 && i + 1 < p.Count) along = Mean(p[i + 1]) - Mean(p[i - 1]);
                else if (i > 0) along = Mean(p[i]) - Mean(p[i - 1]);
                if (Newell(p[i]).Dot(along) < 0) p[i].Reverse();
            }
            if (match && p.Count > 2 && (Alike(p) || smooth && Even(p))) match = false;
            if (match)
            {
                int most = 0;
                foreach (List<Vec3> q in p) most = Math.Max(most, q.Count);
                if (most >= 24) for (int i = 0; i < p.Count; i++) p[i] = Dense(p[i], Math.Min(most, 240));
            }
            List<int[]> tracks = new List<int[]>();
            for (int i = 0; i < p[0].Count; i++) tracks.Add(new[] { i });
            int joins = closed ? p.Count : p.Count - 1;
            for (int k = 0; k + 1 < p.Count; k++)
            {
                List<Vec3> a = p[k], b = p[k + 1];
                List<int[]> pairs;
                if (!match && a.Count == b.Count) { pairs = new List<int[]>(); for (int i = 0; i < a.Count; i++) pairs.Add(new[] { i, i }); }
                else pairs = Tangent(a, b) ?? Match(a, b);
                Dictionary<int, List<int>> to = new Dictionary<int, List<int>>();
                int tail = pairs.Count;
                while (tail > 1 && pairs[tail - 1][0] == pairs[0][0]) tail--;
                if (tail < pairs.Count && tail > 1) { List<int[]> end = pairs.GetRange(tail, pairs.Count - tail); pairs.RemoveRange(tail, pairs.Count - tail); pairs.InsertRange(0, end); }
                int turn = 0;
                while (turn < tracks.Count && tracks[tracks.Count - 1][k] == tracks[0][k]) { int[] end = tracks[tracks.Count - 1]; tracks.RemoveAt(tracks.Count - 1); tracks.Insert(0, end); turn++; }
                foreach (int[] pr in pairs)
                {
                    List<int> l;
                    if (!to.TryGetValue(pr[0], out l)) to[pr[0]] = l = new List<int>();
                    if (l.Count == 0 || l[l.Count - 1] != pr[1]) l.Add(pr[1]);
                }
                List<int[]> next = new List<int[]>();
                for (int t = 0; t < tracks.Count; t++)
                {
                    int here = tracks[t][k];
                    int run = 1, place = 0;
                    for (int u = t - 1; u >= 0 && tracks[u][k] == here; u--) { run++; place++; }
                    for (int u = t + 1; u < tracks.Count && tracks[u][k] == here; u++) run++;
                    List<int> l = to[here];
                    int lo = run >= l.Count ? Math.Min(l.Count - 1, place * l.Count / run) : place * l.Count / run, hi = run >= l.Count ? lo : (place + 1) * l.Count / run - 1;
                    for (int q = lo; q <= hi; q++)
                    {
                        int[] row = new int[k + 2];
                        Array.Copy(tracks[t], row, k + 1);
                        row[k + 1] = l[q];
                        next.Add(row);
                    }
                }
                tracks = next;
            }
            if (closed && p[0].Count != p[p.Count - 1].Count) throw new ArgumentException("a closed skin needs the same number of points in the first and the last profile");
            int m = tracks.Count;
            List<Vec3[]> key = new List<Vec3[]>();
            for (int k = 0; k < p.Count; k++)
            {
                Vec3[] r = new Vec3[m];
                for (int t = 0; t < m; t++) r[t] = p[k][tracks[t][k]];
                key.Add(r);
            }
            List<Vec3[]> rings = new List<Vec3[]>();
            double[] w = new double[p.Count + 1];
            for (int k = 0; k < joins; k++)
            {
                double s = 0;
                Vec3[] a = key[k], b = key[(k + 1) % p.Count];
                for (int t = 0; t < m; t++) s += (b[t] - a[t]).Length;
                w[k + 1] = w[k] + Math.Max(1e-6, s / m);
            }
            bool curve = smooth && p.Count > 2;
            if (slices <= 0) slices = curve ? Steps(key, w, joins, closed) : 1;
            for (int k = 0; k < joins; k++)
            {
                Vec3[] a = key[k], b = key[(k + 1) % p.Count];
                for (int s = 0; s < slices; s++)
                {
                    double f = (double)s / slices;
                    Vec3[] r = new Vec3[m];
                    for (int t = 0; t < m; t++) r[t] = !curve || s == 0 ? a[t] + (b[t] - a[t]) * f : Hermite(key, w, k, t, f, closed);
                    rings.Add(r);
                }
            }
            if (!closed) rings.Add(key[key.Count - 1]);
            List<List<Vec3>> faces = Quads(rings, closed);
            if (!closed)
            {
                foreach (List<Vec3> f in Solid.Triangulate3D(new List<Vec3>(p[p.Count - 1]))) faces.Add(f);
                List<Vec3> bottom = new List<Vec3>(p[0]);
                bottom.Reverse();
                foreach (List<Vec3> f in Solid.Triangulate3D(bottom)) faces.Add(f);
            }
            return Closed(faces);
        }

        public static double Creased(List<List<Vec3>> p)
        {
            if (p.Count < 4) return 0;
            int bent = 0, all = 0;
            double most = 0;
            for (int k = 1; k + 1 < p.Count; k++)
            {
                if (p[k].Count != p[k - 1].Count || p[k].Count != p[k + 1].Count) return 0;
                int hop = Math.Max(1, p[k].Count / 24);
                double worst = 0;
                for (int i = 0; i < p[k].Count; i += hop)
                {
                    Vec3 a = p[k][i] - p[k - 1][i], b = p[k + 1][i] - p[k][i];
                    if (a.Length < 1e-6 || b.Length < 1e-6) continue;
                    worst = Math.Max(worst, Math.Acos(Math.Max(-1, Math.Min(1, a.Normalized.Dot(b.Normalized)))) * 180 / Math.PI);
                }
                all++;
                if (worst > 2.5 && worst < 40) { bent++; most = Math.Max(most, worst); }
            }
            return bent * 2 > all ? most : 0;
        }

        static int Steps(List<Vec3[]> key, double[] w, int joins, bool closed)
        {
            int[] tries = { 4, 6, 8, 12, 16, 24, 32, 48, 64 };
            int m = key[0].Length, hop = Math.Max(1, m / 24), need = 4;
            for (int k = 0; k < joins; k++)
                for (int t = 0; t < m; t += hop)
                    for (; need < 64; need = tries[Array.IndexOf(tries, need) + 1])
                    {
                        double worst = 0;
                        for (int s = 0; s < need; s++)
                        {
                            Vec3 a = Hermite(key, w, k, t, (double)s / need, closed), b = Hermite(key, w, k, t, (s + 1.0) / need, closed), c = Hermite(key, w, k, t, (s + 0.5) / need, closed);
                            worst = Math.Max(worst, (c - (a + b) / 2).Length);
                        }
                        if (worst < 0.02) break;
                    }
            return need;
        }

        static Vec3 Hermite(List<Vec3[]> key, double[] w, int k, int t, double f, bool closed)
        {
            int n = key.Count;
            double dt = w[k + 1] - w[k];
            Vec3 a = key[k][t], b = key[(k + 1) % n][t];
            Vec3 ma = Slope(key, w, k, t, closed), mb = Slope(key, w, (k + 1) % n, t, closed);
            double f2 = f * f, f3 = f2 * f;
            return a * (2 * f3 - 3 * f2 + 1) + ma * (dt * (f3 - 2 * f2 + f)) + b * (3 * f2 - 2 * f3) + mb * (dt * (f3 - f2));
        }

        static Vec3 Slope(List<Vec3[]> key, double[] w, int k, int t, bool closed)
        {
            int n = key.Count;
            bool first = k == 0 && !closed, last = k == n - 1 && !closed;
            if (first || last)
            {
                int o = first ? 1 : n - 2;
                double h = Math.Abs(w[o] - w[k]);
                Vec3 chord = first ? (key[1][t] - key[0][t]) / h : (key[n - 1][t] - key[n - 2][t]) / h;
                if (n < 3) return chord;
                Vec3 inner = Slope(key, w, o, t, closed);
                return new Vec3(Tail(chord.X, inner.X), Tail(chord.Y, inner.Y), Tail(chord.Z, inner.Z));
            }
            double ha = w[k == 0 ? n : k] - w[k == 0 ? n - 1 : k - 1], hb = w[k + 1] - w[k];
            Vec3 da = (key[k][t] - key[(k - 1 + n) % n][t]) / ha, db = (key[(k + 1) % n][t] - key[k][t]) / hb;
            return new Vec3(Ease(da.X, db.X, ha, hb), Ease(da.Y, db.Y, ha, hb), Ease(da.Z, db.Z, ha, hb));
        }

        static double Ease(double a, double b, double ha, double hb)
        {
            if (a * b <= 0) return 0;
            double u = 2 * hb + ha, v = hb + 2 * ha;
            return (u + v) / (u / a + v / b);
        }

        static double Tail(double chord, double inner)
        {
            double d = 1.5 * chord - 0.5 * inner;
            return d * chord <= 0 ? 0 : Math.Abs(d) > 3 * Math.Abs(chord) ? 3 * chord : d;
        }

        static void Turn(List<Vec3> p, int by)
        {
            if (by <= 0) return;
            List<Vec3> head = p.GetRange(0, by);
            p.RemoveRange(0, by);
            p.AddRange(head);
        }

        static bool Alike(List<List<Vec3>> p)
        {
            int n = p[0].Count;
            foreach (List<Vec3> q in p) if (q.Count != n) return false;
            if (n < 12) return false;
            int[] by = new int[p.Count];
            for (int k = 1; k < p.Count; k++)
            {
                List<Vec3> a = p[k - 1], b = p[k];
                Vec3 shift = Mean(a) - Mean(b);
                double least = double.MaxValue, plain = 0;
                int best = 0, hop = Math.Max(1, n / 60);
                for (int o = 0; o < n; o++)
                {
                    double s = 0;
                    for (int i = 0; i < n && s < least; i += hop) { Vec3 v = a[(i + by[k - 1]) % n] - b[(i + o) % n] - shift; s += v.Dot(v); }
                    if (o == 0) plain = s;
                    if (s < least) { least = s; best = o; }
                }
                if (by[k - 1] == 0 && plain < 1.3 * least + 1e-9) best = 0;
                by[k] = best;
                int off = 0;
                for (int i = 0; i < n; i++)
                {
                    Vec3 u = a[(i + by[k - 1] + 1) % n] - a[(i + by[k - 1]) % n], w = b[(i + best + 1) % n] - b[(i + best) % n];
                    if (u.Dot(w) < 0.5 * u.Length * w.Length) off++;
                }
                if (off > n / 30) return false;
            }
            for (int k = 1; k < p.Count; k++) Turn(p[k], by[k]);
            return true;
        }

        static bool Even(List<List<Vec3>> p)
        {
            const int coarse = 90;
            int most = 0;
            foreach (List<Vec3> q in p) most = Math.Max(most, q.Count);
            List<double[]> way = p.ConvertAll<double[]>(Way);
            foreach (double[] w in way) if (!(w[w.Length - 1] > 1e-6)) return false;
            double[] from = new double[p.Count];
            for (int k = 1; k < p.Count; k++)
            {
                Vec3 shift = Mean(p[k - 1]) - Mean(p[k]);
                double least = double.MaxValue;
                for (int o = 0; o < 2 * coarse; o++)
                {
                    double s = 0, start = o / (2.0 * coarse);
                    for (int i = 0; i < coarse && s < least; i++) { Vec3 v = On(p[k - 1], way[k - 1], from[k - 1] + (double)i / coarse) - On(p[k], way[k], start + (double)i / coarse) - shift; s += v.Dot(v); }
                    if (s < least - 1e-9) { least = s; from[k] = start; }
                }
            }
            int count = Math.Max(72, Math.Min(160, most));
            List<double> at = new List<double>();
            for (int i = 0; i < count; i++) at.Add((double)i / count);
            for (int k = 0; k < p.Count; k++)
            {
                int n = p[k].Count;
                for (int i = 0; i < n; i++)
                {
                    Vec3 a = (p[k][i] - p[k][(i + n - 1) % n]).Normalized, b = (p[k][(i + 1) % n] - p[k][i]).Normalized;
                    if (a.Dot(b) > 0.94) continue;
                    double u = way[k][i] / way[k][n] - from[k];
                    u -= Math.Floor(u);
                    int near = at.FindIndex(delegate(double v) { return Math.Abs(v - u) < 0.3 / count; });
                    if (near < 0) at.Add(u); else at[near] = u;
                }
            }
            at.Sort();
            for (int k = 0; k < p.Count; k++)
            {
                List<Vec3> q = p[k];
                p[k] = at.ConvertAll(delegate(double u) { return On(q, way[k], from[k] + u); });
            }
            return true;
        }

        static double[] Way(List<Vec3> p)
        {
            double[] w = new double[p.Count + 1];
            for (int i = 0; i < p.Count; i++) w[i + 1] = w[i] + (p[(i + 1) % p.Count] - p[i]).Length;
            return w;
        }

        static Vec3 On(List<Vec3> p, double[] way, double u)
        {
            u = (u - Math.Floor(u)) * way[p.Count];
            int i = Array.BinarySearch(way, u);
            if (i < 0) i = ~i - 1;
            if (i >= p.Count) i = p.Count - 1;
            double l = way[i + 1] - way[i];
            return l < 1e-12 ? p[i] : p[i] + (p[(i + 1) % p.Count] - p[i]) * ((u - way[i]) / l);
        }

        static List<Vec3> Dense(List<Vec3> p, int count)
        {
            double around = 0;
            for (int i = 0; i < p.Count; i++) around += (p[(i + 1) % p.Count] - p[i]).Length;
            double step = 1.5 * around / count;
            List<Vec3> r = new List<Vec3>();
            for (int i = 0; i < p.Count; i++)
            {
                Vec3 a = p[i], d = p[(i + 1) % p.Count] - a;
                int k = Math.Max(1, (int)Math.Ceiling(d.Length / step));
                for (int s = 0; s < k; s++) r.Add(a + d * ((double)s / k));
            }
            return r;
        }

        static double Ends(double z, double length, double r, double b1, double b2, bool mask)
        {
            if (mask) return Math.Max(b1 > 0 ? r + b1 - z : 0, b2 > 0 ? r + b2 - (length - z) : 0);
            return Math.Min(b1 > 0 ? r - b1 + z : double.MaxValue, b2 > 0 ? r - b2 + (length - z) : double.MaxValue);
        }

        static List<double[]> Column(List<double[]> profile, double pitch, double shift, double length, double r, double b1, double b2, bool mask)
        {
            int pp = profile.Count;
            List<double[]> raw = new List<double[]>();
            int first = (int)Math.Floor(-shift / pitch) - 2, last = (int)Math.Ceiling((length - shift) / pitch) + 2;
            for (int k = first; k <= last; k++) foreach (double[] q in profile) raw.Add(new[] { pitch * (k + q[0]) + shift, q[1] });
            List<double> at = new List<double> { 0, length };
            if (b1 > 0) { at.Add(Math.Min(length, b1)); if (mask) at.Add(Math.Min(length, b1 + r)); }
            if (b2 > 0) { at.Add(Math.Max(0, length - b2)); if (mask) at.Add(Math.Max(0, length - b2 - r)); }
            foreach (double[] q in raw) if (q[0] > 1e-7 && q[0] < length - 1e-7) at.Add(q[0]);
            at.Sort();
            int seg = 0;
            Func<double, double> level = delegate(double z)
            {
                seg = 0;
                while (seg + 2 < raw.Count && raw[seg + 1][0] <= z) seg++;
                double[] p = raw[seg], q = raw[seg + 1];
                return q[0] - p[0] < 1e-12 ? q[1] : p[1] + (q[1] - p[1]) * Math.Max(0, Math.Min(1, (z - p[0]) / (q[0] - p[0])));
            };
            List<double[]> done = new List<double[]>();
            double before = 0, rb = 0, gb = 0;
            foreach (double z in at)
            {
                if (done.Count > 0 && z - before < 1e-6) continue;
                double v = level(z), g = Ends(z, length, r, b1, b2, mask);
                if (g == double.MaxValue || (mask && g <= 0)) g = mask ? -1e9 : 1e9;
                if (done.Count > 0 && Math.Abs(g) < 1e8 && Math.Abs(gb) < 1e8 && (rb - gb) * (v - g) < 0)
                {
                    double f = (rb - gb) / ((rb - gb) - (v - g)), zi = before + (z - before) * f;
                    if (zi - before > 1e-6 && z - zi > 1e-6) done.Add(new[] { zi, rb + (v - rb) * f });
                }
                done.Add(new[] { z, mask ? Math.Max(v, g) : Math.Min(v, g) });
                before = z; rb = v; gb = g;
            }
            return done;
        }

        public static Solid Thread(double length, double pitch, int starts, bool left, List<double[]> profile, double r, double bevel1, double bevel2, bool mask, int seg, double phase = 0)
        {
            starts = Math.Max(1, starts);
            if (!mask) { bevel1 = Math.Min(bevel1, r * 0.95); bevel2 = Math.Min(bevel2, r * 0.95); }
            List<Vec3[]> cols = new List<Vec3[]>();
            for (int i = 0; i < seg; i++)
            {
                double a = 2 * Math.PI * i / seg, c = Math.Cos(a), s = Math.Sin(a);
                List<double[]> q = Column(profile, pitch, phase + pitch * starts * i / seg, length, r, bevel1, bevel2, mask);
                Vec3[] v = new Vec3[q.Count];
                for (int k = 0; k < v.Length; k++) v[k] = new Vec3(q[k][1] * c, q[k][1] * s, q[k][0] - length / 2);
                cols.Add(v);
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            Vec3 low = new Vec3(0, 0, -length / 2), high = new Vec3(0, 0, length / 2);
            for (int i = 0; i < seg; i++)
            {
                Vec3[] a = cols[i], b = cols[(i + 1) % seg];
                int x = 0, y = 0;
                while (x + 1 < a.Length || y + 1 < b.Length)
                {
                    bool up = y + 1 >= b.Length || (x + 1 < a.Length && (a[x + 1] - b[y]).Length <= (b[y + 1] - a[x]).Length);
                    Vec3 third = up ? a[x + 1] : b[y + 1];
                    faces.Add(new List<Vec3> { a[x], b[y], third });
                    if (up) x++; else y++;
                }
                faces.Add(new List<Vec3> { low, b[0], a[0] });
                faces.Add(new List<Vec3> { high, a[a.Length - 1], b[b.Length - 1] });
            }
            Solid body = Closed(faces);
            return left ? body.Mirror(0, 1, 0) : body;
        }

        public static List<double[]> ThreadProfile(double r, double pitch, double depth, double crest, double flank, double slop)
        {
            double tan = Math.Tan(flank * Rad), cos = Math.Cos(flank * Rad);
            double half = crest / 2, foot = half + depth * tan;
            if (slop > 0) { double grow = slop * (1 / cos - tan); half += grow; foot += grow; r += slop; }
            double most = pitch / 2 - 1e-3 * pitch;
            if (foot > most) { double over = foot - most; foot = most; half = Math.Max(1e-3 * pitch, Math.Min(half, foot - 1e-3 * pitch)); if (over > 0 && tan > 0) depth = Math.Min(depth, (foot - half) / tan); }
            return new List<double[]> { new[] { 0.5 - half / pitch, r }, new[] { 0.5 + half / pitch, r }, new[] { 0.5 + foot / pitch, r - depth }, new[] { 1.5 - foot / pitch, r - depth } };
        }

        static double Inv(double a) { return Math.Tan(a) - a; }

        sealed class Tooth
        {
            public double Rp, Rb, Tip, Root, Pitch;
            double half, invPa;
            List<double[]> cut;

            public Tooth(double mod, double teeth, double pa, double shift, double clearance, double backlash, bool inside)
            {
                double a = pa * Rad;
                Rp = mod * teeth / 2;
                Rb = Rp * Math.Cos(a);
                Pitch = Math.PI / teeth;
                double add = mod * (1 + shift), ded = mod * (1 - shift) + clearance;
                Tip = Rp + (inside ? add + clearance : add);
                Root = Math.Max(Rp * 0.05, Rp - (inside ? mod * (1 - shift) : ded));
                if (inside) Root = Math.Max(Root, Rb);
                double s = mod * (Math.PI / 2 + 2 * shift * Math.Tan(a)) + (inside ? backlash : -backlash) / 2;
                half = s / 2 / Rp;
                invPa = Inv(a);
                if (inside) return;
                cut = new List<double[]>();
                double wt = (Math.PI * mod - s) / 2 - ded * Math.Tan(a), low = Rp - ded;
                if (wt < 0) wt = 0;
                for (int i = 0; i <= 240; i++)
                {
                    double phi = (-1.2 + 1.2 * i / 240) * Math.Min(1, 14 / teeth) - wt / Rp;
                    double x = Rp * phi + wt, rho = Math.Sqrt(x * x + low * low);
                    if (rho > Rp) continue;
                    cut.Add(new[] { rho, Pitch - (Math.Atan2(x, low) - phi) });
                }
            }

            public double Half(double r)
            {
                double h = half + invPa - (r > Rb ? Inv(Math.Acos(Math.Min(1, Rb / r))) : 0);
                if (cut != null && r < Rp)
                    for (int i = 0; i + 1 < cut.Count; i++)
                    {
                        double a = cut[i][0], b = cut[i + 1][0];
                        if ((r - a) * (r - b) > 0 || a == b) continue;
                        h = Math.Min(h, cut[i][1] + (cut[i + 1][1] - cut[i][1]) * (r - a) / (b - a));
                    }
                return Math.Max(0, Math.Min(h, Pitch * 0.995));
            }
        }

        static List<double[]> Flank(Tooth t, double mod)
        {
            double tip = t.Tip;
            while (t.Half(tip) <= 1e-4 && tip > t.Rp) tip -= mod * 0.01;
            const int fine = 64;
            List<Vec2> p = new List<Vec2>();
            List<double[]> all = new List<double[]>();
            for (int i = 0; i <= fine; i++)
            {
                double r = t.Root + (tip - t.Root) * i / fine, h = t.Half(r);
                all.Add(new[] { r, h });
                p.Add(new Vec2(r * Math.Cos(h), r * Math.Sin(h)));
            }
            bool[] keep = new bool[p.Count];
            keep[0] = keep[fine] = true;
            Stack<int[]> work = new Stack<int[]>();
            work.Push(new[] { 0, fine });
            double tol = Math.Max(0.002, mod * 0.0025);
            while (work.Count > 0)
            {
                int[] w = work.Pop();
                Vec2 u = p[w[0]], d = p[w[1]] - u;
                double len = d.Length, worst = 0;
                int at = -1;
                for (int i = w[0] + 1; i < w[1]; i++)
                {
                    Vec2 q = p[i] - u;
                    double off = len > 0 ? Math.Abs(d.X * q.Y - d.Y * q.X) / len : q.Length;
                    if (off > worst) { worst = off; at = i; }
                }
                if (worst <= tol) continue;
                keep[at] = true;
                work.Push(new[] { w[0], at });
                work.Push(new[] { at, w[1] });
            }
            List<double[]> r2 = new List<double[]>();
            for (int i = 0; i <= fine; i++) if (keep[i]) r2.Add(all[i]);
            return r2;
        }

        public static List<Vec2> Gear(double mod, int teeth, double pa, double shift, double clearance, double backlash, bool inside, int planet = 0)
        {
            Tooth t = new Tooth(mod, teeth, pa, shift, clearance, backlash, inside);
            if (inside && planet > 0 && planet < teeth)
            {
                double reach = mod * (teeth - planet) / 2 * Math.Sin(pa * Rad);
                t.Root = Math.Min(t.Rp - 0.4 * mod, Math.Max(t.Root, Math.Sqrt(t.Rb * t.Rb + reach * reach) + 0.02 * mod));
            }
            List<double[]> flank = Flank(t, mod);
            double[] top = flank[flank.Count - 1];
            List<Vec2> p = new List<Vec2>();
            int crown = Math.Max(1, (int)Math.Ceiling(top[1] / Math.Acos(1 - Math.Min(0.5, 0.004 * mod / top[0])))), land = Math.Max(1, (int)Math.Ceiling((t.Pitch / 2 - flank[0][1]) / Math.Acos(1 - Math.Min(0.5, 0.004 * mod / t.Root))));
            for (int k = 0; k < teeth; k++)
            {
                double c = 2 * Math.PI * k / teeth;
                for (int i = 0; i < flank.Count; i++) p.Add(new Vec2(flank[i][0] * Math.Cos(c - flank[i][1]), flank[i][0] * Math.Sin(c - flank[i][1])));
                for (int i = 1; i < crown; i++) { double a = c - top[1] + 2 * top[1] * i / crown; p.Add(new Vec2(top[0] * Math.Cos(a), top[0] * Math.Sin(a))); }
                for (int i = flank.Count - 1; i >= 0; i--) p.Add(new Vec2(flank[i][0] * Math.Cos(c + flank[i][1]), flank[i][0] * Math.Sin(c + flank[i][1])));
                double from = c + flank[0][1], gap = t.Pitch - 2 * flank[0][1];
                if (gap > t.Pitch * 0.03) for (int i = 1; i < land; i++) { double a = from + gap * i / land; p.Add(new Vec2(t.Root * Math.Cos(a), t.Root * Math.Sin(a))); }
            }
            return p;
        }

        public static double BevelTip(double mod, int teeth, double cone, double pa, double clearance, double backlash, double backing)
        {
            double c = Math.Cos(cone * Rad), s = Math.Sin(cone * Rad), rp = mod * teeth / 2;
            Tooth t = new Tooth(mod, teeth / c, pa, 0, clearance, backlash, false);
            double ded = t.Rp - t.Root;
            return rp / Math.Tan(cone * Rad) + (ded + Math.Max(0.2, Math.Min(backing, (rp - ded * c) / c * 0.8))) * s;
        }

        public static Solid Bevel(double mod, int teeth, double cone, double face, double pa, double clearance, double backlash, double bore, double backing)
        {
            double c = Math.Cos(cone * Rad), s = Math.Sin(cone * Rad);
            Tooth t = new Tooth(mod, teeth / c, pa, 0, clearance, backlash, false);
            double rp = mod * teeth / 2, apex = rp / Math.Tan(cone * Rad), dist = rp / s;
            if (face >= dist * 0.95) face = dist * 0.95;
            double shrink = (dist - face) / dist, ded = t.Rp - t.Root;
            List<double[]> flank = Flank(t, mod);
            int m = flank.Count;
            Vec3 peak = new Vec3(0, 0, apex);
            Vec3[,] big = new Vec3[teeth, 2 * m], small = new Vec3[teeth, 2 * m];
            Vec3[,] back = new Vec3[teeth, 2];
            backing = Math.Max(0.2, Math.Min(backing, (rp - ded * c) / c * 0.8));
            for (int k = 0; k < teeth; k++)
            {
                double a = 2 * Math.PI * k / teeth;
                for (int i = 0; i < 2 * m; i++)
                {
                    double[] q = flank[i < m ? i : 2 * m - 1 - i];
                    double off = q[0] - t.Rp, r = rp + off * c, ang = a + (i < m ? -1 : 1) * q[1] * q[0] / r;
                    big[k, i] = new Vec3(r * Math.Cos(ang), r * Math.Sin(ang), off * s);
                    small[k, i] = peak + (big[k, i] - peak) * shrink;
                    if (i == 0 || i == 2 * m - 1)
                    {
                        double rb = r - backing * c;
                        back[k, i == 0 ? 0 : 1] = new Vec3(rb * Math.Cos(ang), rb * Math.Sin(ang), -(ded + backing) * s);
                    }
                }
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            int last = 2 * m - 1;
            Vec3 low = new Vec3(0, 0, back[0, 0].Z), high = new Vec3(0, 0, small[0, 0].Z);
            for (int k = 0; k < teeth; k++)
            {
                int n = (k + 1) % teeth;
                for (int i = 0; i < last; i++) Quad(faces, big[k, i], big[k, i + 1], small[k, i + 1], small[k, i]);
                Quad(faces, big[k, last], big[n, 0], small[n, 0], small[k, last]);
                for (int i = 0; i + 1 < m; i++)
                {
                    Quad(faces, big[k, i], big[k, last - i], big[k, last - i - 1], big[k, i + 1]);
                    Quad(faces, small[k, last - i], small[k, i], small[k, i + 1], small[k, last - i - 1]);
                }
                Quad(faces, back[k, 0], back[k, 1], big[k, last], big[k, 0]);
                Quad(faces, back[k, 1], back[n, 0], big[n, 0], big[k, last]);
                faces.Add(new List<Vec3> { low, back[k, 1], back[k, 0] });
                faces.Add(new List<Vec3> { low, back[n, 0], back[k, 1] });
                faces.Add(new List<Vec3> { high, small[k, 0], small[k, last] });
                faces.Add(new List<Vec3> { high, small[k, last], small[n, 0] });
            }
            Solid body = Closed(faces);
            if (bore > 0) body = body.Difference(Solid.Cylinder(high.Z - low.Z + 2 * mod + 2, bore / 2, bore / 2, false, 48).Translate(0, 0, low.Z - 1));
            return body.Translate(0, 0, -low.Z);
        }

        public static double WormFace(double mod, double d) { return 2 * mod * (0.5 + Math.Sqrt(d / mod + 1)); }

        public static Solid WormGear(double mod, int teeth, double d, double thick, int starts, bool left, double pa, double clearance, double backlash, double bore)
        {
            double p = Math.PI * mod, turn = mod * Math.Max(1, starts) / 2 * (left ? -1 : 1), rp = mod * teeth / 2, c = rp + d / 2, hob = d / 2 + mod + clearance, tan = Math.Tan(pa * Rad), tip = rp + mod;
            double edge = d / 2 - mod / 2, half = Math.Min(thick / 2, Math.Sqrt(hob * hob - edge * edge));
            const int flank = 9, floor = 2, crown = 3;
            int slices = Math.Max(8, Math.Min(28, (int)Math.Ceiling(half * 2 / Math.Max(0.35, mod * 0.4)))), side = flank + 1;
            List<List<Vec3>> rings = new List<List<Vec3>>();
            for (int k = 0; k <= slices; k++)
            {
                double z = -half + 2 * half * k / slices, reach = Math.Sqrt(hob * hob - z * z), root = c - reach, top = tip;
                double[] g = new double[2];
                for (int cut = 0; cut < 60; cut++)
                {
                    Gap(root, top, c, z, turn, p, d, tan, backlash, rp, g);
                    if ((2 * Math.PI / teeth - g[1] + g[0]) * top >= 0.2 * mod || top - root < mod * 0.3) break;
                    top -= mod * 0.04;
                }
                double[][] walls = new double[side][];
                for (int j = 0; j < side; j++)
                {
                    double u = (double)j / flank, r = root + (top - root) * (0.35 * u + 0.65 * u * u);
                    Gap(root, r, c, z, turn, p, d, tan, backlash, rp, g);
                    walls[j] = new[] { r, g[0], g[1] };
                }
                List<Vec3> ring = new List<Vec3>();
                for (int i = 0; i < teeth; i++)
                {
                    double at = 2 * Math.PI * i / teeth - Math.PI / 2, next = at + 2 * Math.PI / teeth;
                    for (int j = side - 1; j >= 0; j--) ring.Add(Round(walls[j][0], at + walls[j][1], z));
                    for (int j = 1; j <= floor; j++) ring.Add(Round(root, at + walls[0][1] + (walls[0][2] - walls[0][1]) * j / (floor + 1), z));
                    for (int j = 0; j < side; j++) ring.Add(Round(walls[j][0], at + walls[j][2], z));
                    for (int j = 1; j <= crown; j++) ring.Add(Round(top, at + walls[flank][2] + (next + walls[flank][1] - at - walls[flank][2]) * j / (crown + 1), z));
                }
                rings.Add(ring);
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            int all = rings[0].Count, each = all / teeth;
            for (int k = 0; k < slices; k++)
                for (int i = 0; i < all; i++)
                {
                    Vec3 a = rings[k][i], b = rings[k][(i + 1) % all], e = rings[k + 1][(i + 1) % all], f = rings[k + 1][i];
                    if ((a - e).Length <= (b - f).Length) { faces.Add(new List<Vec3> { a, b, e }); faces.Add(new List<Vec3> { a, e, f }); }
                    else { faces.Add(new List<Vec3> { a, b, f }); faces.Add(new List<Vec3> { b, e, f }); }
                }
            for (int over = 0; over < 2; over++)
            {
                List<Vec3> ring = rings[over == 0 ? 0 : slices];
                Vec3 mid = new Vec3(0, 0, ring[0].Z);
                Action<Vec3, Vec3, Vec3> put = delegate(Vec3 a, Vec3 b, Vec3 e) { faces.Add(over == 1 ? new List<Vec3> { a, b, e } : new List<Vec3> { e, b, a }); };
                for (int i = 0; i < teeth; i++)
                {
                    int s = i * each, low = s + side - 1, right = low + floor + 1, n = s + each;
                    for (int j = 0; j <= floor; j++) put(mid, ring[low + j], ring[low + j + 1]);
                    put(mid, ring[right], ring[(n + side - 1) % all]);
                    for (int j = 0; j < flank; j++)
                    {
                        Vec3 a = ring[right + j], b = ring[right + j + 1], e = ring[(n + side - 2 - j) % all], f = ring[(n + side - 1 - j) % all];
                        put(a, b, e);
                        put(a, e, f);
                    }
                    Vec3 from = ring[right + flank];
                    for (int j = 1; j <= crown; j++) put(from, ring[right + flank + j], ring[(right + flank + j + 1) % all]);
                }
            }
            Solid body = Closed(faces);
            if (thick / 2 > half + 0.01)
            {
                double rim = c - Math.Sqrt(hob * hob - half * half) - 0.02;
                List<Solid> whole = new List<Solid> { body };
                foreach (int up in new[] { -1, 1 }) whole.Add(Solid.Cylinder(thick / 2 - half + 0.2, rim, rim, false, Math.Max(64, teeth * 3)).Translate(0, 0, up > 0 ? half - 0.2 : -thick / 2));
                body = Solid.UnionAll(whole);
            }
            if (bore > 0) body = body.Difference(Solid.Cylinder(thick + 2, bore / 2, bore / 2, true, 64));
            return body;
        }

        static Vec3 Round(double r, double at, double z) { return new Vec3(r * Math.Cos(at), r * Math.Sin(at), z); }

        static void Gap(double root, double r, double c, double z, double turn, double p, double d, double tan, double backlash, double rp, double[] g)
        {
            double most = r <= root ? 0 : Math.Acos(root / r), lo = double.MaxValue, hi = double.MinValue;
            int steps = most == 0 ? 0 : 40;
            for (int i = 0; i <= steps; i++)
            {
                double t = steps == 0 ? 0 : most * (2.0 * i / steps - 1), y = c - r * Math.Cos(t), far = Math.Sqrt(z * z + y * y);
                double wide = p / 4 + (d / 2 - far) * tan + backlash / 2, at = t - (r * Math.Sin(t) - turn * Math.Atan2(y, -z)) / rp;
                lo = Math.Min(lo, at - wide / rp);
                hi = Math.Max(hi, at + wide / rp);
            }
            g[0] = lo;
            g[1] = hi;
        }

        static double Tent(double u) { return 1 - Math.Abs(2 * u - 1); }

        static double Ramp(double x, double lo, double hi) { double t = Math.Max(0, Math.Min(1, (x - lo) / (hi - lo))); return t; }

        public static readonly string[] Textures = { "ribs", "trunc_ribs", "wave_ribs", "diamonds", "trunc_diamonds", "pyramids", "trunc_pyramids", "cones", "dots", "dimples", "hills", "checkers", "bricks", "hex_grid", "rough" };

        public static double Texture(string name, double u, double v, int iu, int iv, int nu, int nv)
        {
            double a = Math.Abs(2 * u - 1), b = Math.Abs(2 * v - 1), rho = Math.Sqrt(a * a + b * b);
            switch (name)
            {
                case "ribs": return Tent(u);
                case "trunc_ribs": return Ramp(Tent(u), 0.25, 0.6);
                case "wave_ribs": return 0.5 - 0.5 * Math.Cos(2 * Math.PI * u);
                case "diamonds": return Math.Abs(1 - a - b);
                case "trunc_diamonds": return Ramp(Math.Abs(1 - a - b), 0.08, 0.5);
                case "pyramids": return 1 - Math.Max(a, b);
                case "trunc_pyramids": return Ramp(1 - Math.Max(a, b), 0.08, 0.45);
                case "cones": return Math.Max(0, 1 - rho / 0.92);
                case "dots": return rho >= 0.85 ? 0 : Math.Sqrt(1 - rho * rho / 0.7225);
                case "dimples": return rho >= 0.85 ? 1 : 1 - Math.Sqrt(1 - rho * rho / 0.7225);
                case "hills": return (0.5 - 0.5 * Math.Cos(2 * Math.PI * u)) * (0.5 - 0.5 * Math.Cos(2 * Math.PI * v));
                case "checkers": { double x = Math.Sin(2 * Math.PI * u) * Math.Sin(2 * Math.PI * v); return Ramp(x, -0.12, 0.12); }
                case "bricks":
                    {
                        double row = v < 0.5 ? v * 2 : v * 2 - 1, col = v < 0.5 ? u : (u + 0.5) % 1;
                        return Math.Min(Ramp(1 - Math.Abs(2 * row - 1), 0.1, 0.24), Ramp(1 - Math.Abs(2 * col - 1), 0.05, 0.12));
                    }
                case "hex_grid":
                    {
                        double best = double.MaxValue, next = double.MaxValue;
                        double[] cx = { 0, 1, 0, 1, 0.5 }, cy = { 0, 0, 1, 1, 0.5 };
                        for (int k = 0; k < 5; k++)
                        {
                            double dx = u - cx[k], dy = (v - cy[k]) * 1.7320508, d = Math.Sqrt(dx * dx + dy * dy);
                            if (d < best) { next = best; best = d; } else if (d < next) next = d;
                        }
                        return 1 - Ramp((next - best) / 2, 0.05, 0.12);
                    }
                case "rough":
                    {
                        Func<int, int, double> h = delegate(int x, int y) { unchecked { uint k = (uint)(((x % nu + nu) % nu) * 374761393 + y * 668265263); k = (k ^ (k >> 13)) * 1274126177u; return ((k ^ (k >> 16)) & 0xffff) / 65535.0; } };
                        double p = h(iu, iv), q = h(iu + 1, iv), r = h(iu, iv + 1), s = h(iu + 1, iv + 1), fu = u * u * (3 - 2 * u), fv = v * v * (3 - 2 * v);
                        return (p * (1 - fu) + q * fu) * (1 - fv) + (r * (1 - fu) + s * fu) * fv;
                    }
            }
            throw new ArgumentException("texture \"" + name + "\" isn't known; use one of " + string.Join(", ", Textures));
        }

        static int Samples(string name)
        {
            switch (name)
            {
                case "ribs": case "pyramids": case "cones": return 8;
                case "diamonds": return 8;
                case "rough": return 4;
                case "hills": case "wave_ribs": return 12;
                default: return 16;
            }
        }

        public static Solid Textured(List<Vec2> outline, double height, Func<double, double> grow, string name, double sizeU, double sizeV, double depth, double taper, double twist, Func<double, double> most, List<double> stops)
        {
            if (Shape2D.SignedArea(outline) < 0) { outline = new List<Vec2>(outline); outline.Reverse(); }
            int n = outline.Count;
            double[] at = new double[n + 1];
            for (int i = 0; i < n; i++) at[i + 1] = at[i] + (outline[(i + 1) % n] - outline[i]).Length;
            double around = at[n];
            int nu = Math.Max(1, (int)Math.Round(around / sizeU)), nv = Math.Max(1, (int)Math.Round(height / sizeV)), s = Samples(name);
            bool rows = name != "ribs" && name != "trunc_ribs" && name != "wave_ribs";
            while (s > 4 && (long)nu * s * nv * s > 260000) s = Math.Max(4, s / 2);
            if ((long)nu * s * nv * s > 900000) throw new ArgumentException("the texture has too many cells; use a larger tex_size");
            int U = nu * s, V = rows ? nv * s : Math.Max(1, Math.Max(taper > 0 ? 24 : 1, (int)Math.Ceiling(Math.Abs(twist) / 5)));
            List<double> zs = new List<double>();
            for (int j = 0; j <= V; j++) zs.Add(height * j / V);
            if (stops != null) foreach (double q in stops) if (q > 0 && q < height) zs.Add(q);
            zs.Sort();
            Vec2[] pos = new Vec2[U], nor = new Vec2[U];
            int seg = 0;
            for (int i = 0; i < U; i++)
            {
                double d = around * i / U;
                while (seg + 1 < n && at[seg + 1] <= d) seg++;
                Vec2 a = outline[seg], b = outline[(seg + 1) % n];
                double len = at[seg + 1] - at[seg], f = len > 0 ? (d - at[seg]) / len : 0;
                pos[i] = new Vec2(a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f);
                Vec2 e = b - a, p = a - outline[(seg - 1 + n) % n], q = outline[(seg + 2) % n] - b;
                Vec2 ne = Side(e), np = Side(p), nq = Side(q);
                Vec2 na = Sharp(np, ne) ? ne : Unit(np + ne), nb = Sharp(ne, nq) ? ne : Unit(ne + nq);
                nor[i] = Unit(new Vec2(na.X + (nb.X - na.X) * f, na.Y + (nb.Y - na.Y) * f));
            }
            List<Vec3[]> rings = new List<Vec3[]>();
            double prior = -1;
            foreach (double z in zs)
            {
                if (z - prior < 1e-5) continue;
                prior = z;
                double zf = z / height, k = grow == null ? 1 : grow(zf), cap = most == null ? double.MaxValue : most(z), fade = taper <= 0 ? 1 : Math.Min(1, Math.Min(zf, 1 - zf) / taper);
                double ang = -twist * zf * Rad, c = Math.Cos(ang), si = Math.Sin(ang);
                Vec3[] r = new Vec3[U];
                for (int i = 0; i < U; i++)
                {
                    double v = rows ? Math.Min(nv - 1e-9, zf * nv) : 0.5;
                    int iv = Math.Min(nv - 1, (int)Math.Floor(v));
                    double h = depth * fade * Texture(name, (double)(i % s) / s, rows ? v - iv : 0.5, i / s, iv, nu, nv);
                    if (h > cap) h = cap;
                    double x = pos[i].X * k + nor[i].X * h, y = pos[i].Y * k + nor[i].Y * h;
                    r[i] = new Vec3(x * c - y * si, x * si + y * c, z);
                }
                rings.Add(r);
            }
            List<List<Vec3>> faces = Quads(rings, false);
            Vec3[] low = rings[0], high = rings[rings.Count - 1];
            List<Vec2> lr = new List<Vec2>(), hr = new List<Vec2>();
            foreach (Vec3 v in low) lr.Add(new Vec2(v.X, v.Y));
            foreach (Vec3 v in high) hr.Add(new Vec2(v.X, v.Y));
            foreach (int[] t in Cap(lr)) faces.Add(new List<Vec3> { low[t[2]], low[t[1]], low[t[0]] });
            foreach (int[] t in Cap(hr)) faces.Add(new List<Vec3> { high[t[0]], high[t[1]], high[t[2]] });
            return Closed(faces);
        }

        static Vec2 Side(Vec2 e) { double l = e.Length; return l > 0 ? new Vec2(e.Y / l, -e.X / l) : new Vec2(0, 0); }
        static Vec2 Unit(Vec2 e) { double l = e.Length; return l > 1e-12 ? new Vec2(e.X / l, e.Y / l) : e; }
        static bool Sharp(Vec2 a, Vec2 b) { return a.Dot(b) < 0.9; }

        public static Solid Revolved(List<Vec2> line, string name, double sizeU, double sizeV, double depth, double taper, int frags)
        {
            List<Vec2> p = new List<Vec2>();
            foreach (Vec2 q in line) if (p.Count == 0 || (q - p[p.Count - 1]).Length > 1e-7) p.Add(q);
            if (p.Count < 2) throw new ArgumentException("rotate_sweep needs a path with at least two points");
            if (name != null)
            {
                int from = 0, to = p.Count - 1;
                while (from < to && p[from].X < 1e-7 + p[from + 1].X && Math.Abs(p[from].Y - p[0].Y) < 1e-6 && Math.Abs(p[from + 1].Y - p[0].Y) < 1e-6 && p[0].X < 1e-7) from++;
                while (to > from && p[to].X < 1e-7 + p[to - 1].X && Math.Abs(p[to].Y - p[p.Count - 1].Y) < 1e-6 && Math.Abs(p[to - 1].Y - p[p.Count - 1].Y) < 1e-6 && p[p.Count - 1].X < 1e-7) to--;
                if (to > from) p = p.GetRange(from, to - from + 1);
            }
            double[] at = new double[p.Count];
            double widest = 0;
            for (int i = 1; i < p.Count; i++) at[i] = at[i - 1] + (p[i] - p[i - 1]).Length;
            foreach (Vec2 q in p) widest = Math.Max(widest, q.X);
            double tall = at[p.Count - 1];
            bool plain = name == null;
            int nu = plain ? 1 : Math.Max(1, (int)Math.Round(2 * Math.PI * widest / sizeU)), nv = plain ? 1 : Math.Max(1, (int)Math.Round(tall / sizeV)), s = plain ? 1 : Samples(name);
            while (s > 4 && (long)nu * s * nv * s > 260000) s = Math.Max(4, s / 2);
            if ((long)nu * s * nv * s > 900000) throw new ArgumentException("the texture has too many cells; use a larger tex_size");
            int U = plain ? frags : nu * s;
            List<double> stops = new List<double>(at);
            if (!plain) for (int j = 0; j <= nv * s; j++) stops.Add(tall * j / (nv * s));
            stops.Sort();
            List<Vec3[]> rings = new List<Vec3[]>();
            double lastStop = -1;
            int seg = 0;
            foreach (double d in stops)
            {
                if (d - lastStop < 1e-4 * Math.Max(1, tall / 100)) continue;
                lastStop = d;
                while (seg + 2 < p.Count && at[seg + 1] <= d) seg++;
                double f = Math.Max(0, Math.Min(1, (d - at[seg]) / (at[seg + 1] - at[seg]))), fade = taper <= 0 ? 1 : Math.Min(1, Math.Min(d, tall - d) / (tall * taper));
                Vec2 a = p[seg], b = p[seg + 1], m = new Vec2(a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f), n = Side(b - a);
                if (seg > 0 && f < 1e-6) { Vec2 q = Side(a - p[seg - 1]); if (!Sharp(q, n)) n = Unit(q + n); }
                if (!plain)
                {
                    double level = double.MaxValue, reach = 1.5 * Math.Abs(n.Y * depth);
                    if (p[0].X > 1e-7) level = Math.Abs(m.Y - p[0].Y);
                    if (p[p.Count - 1].X > 1e-7) level = Math.Min(level, Math.Abs(m.Y - p[p.Count - 1].Y));
                    if (level < reach && n.X > 0.3) { double w = level / reach; n = new Vec2(n.X + n.Y * n.Y / n.X * (1 - w), n.Y * w); }
                    fade *= Math.Min(1, 3 * m.X / widest);
                }
                double v = plain ? 0 : Math.Min(nv - 1e-9, d / tall * nv);
                int iv = (int)Math.Floor(v);
                Vec3[] r = new Vec3[U];
                for (int i = 0; i < U; i++)
                {
                    double ang = 2 * Math.PI * i / U, h = plain ? 0 : depth * fade * Texture(name, (double)(i % s) / s, v - iv, i / s, iv, nu, nv);
                    double x = Math.Max(0, m.X + n.X * h);
                    r[i] = new Vec3(x * Math.Cos(ang), x * Math.Sin(ang), m.Y + n.Y * h);
                }
                rings.Add(r);
            }
            List<List<Vec3>> faces = Quads(rings, false);
            foreach (int end in new[] { 0, rings.Count - 1 })
            {
                Vec3[] r = rings[end];
                double z = 0;
                foreach (Vec3 v in r) z += v.Z / U;
                Vec3 c = new Vec3(0, 0, z);
                for (int i = 0; i < U; i++)
                {
                    Vec3 a = r[i], b = r[(i + 1) % U];
                    if (Near(a, b) || Near(a, c) || Near(b, c)) continue;
                    faces.Add(end == 0 ? new List<Vec3> { c, b, a } : new List<Vec3> { c, a, b });
                }
            }
            return Closed(faces);
        }

        public static Solid Wrapped(Shape2D shape, double inner, double outer, double step)
        {
            double mid = outer;
            Mesh flat = shape.Extrude(outer - inner).ToMesh();
            List<Vec3[]> tris = new List<Vec3[]>();
            foreach (int[] t in flat.Triangles) tris.Add(new[] { flat.Vertices[t[0]], flat.Vertices[t[1]], flat.Vertices[t[2]] });
            double lo = shape.Min.X, hi = shape.Max.X, width = Math.Max(1e-6, step * Rad * mid);
            if (hi - lo > 2 * Math.PI * mid + 1e-6) throw new ArgumentException("the 2D shape is wider than the way around the cylinder");
            for (double x = Math.Ceiling(lo / width) * width; x < hi; x += width)
            {
                List<Vec3[]> next = new List<Vec3[]>();
                foreach (Vec3[] t in tris) CutAt(t, x, next);
                tris = next;
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            foreach (Vec3[] t in tris)
            {
                List<Vec3> f = new List<Vec3>();
                foreach (Vec3 v in t)
                {
                    double a = v.X / mid - Math.PI / 2, r = inner + v.Z;
                    f.Add(new Vec3(r * Math.Cos(a), r * Math.Sin(a), v.Y));
                }
                if (Near(f[0], f[1]) || Near(f[1], f[2]) || Near(f[2], f[0])) continue;
                faces.Add(f);
            }
            return Closed(faces);
        }

        static void CutAt(Vec3[] t, double x, List<Vec3[]> into)
        {
            const double eps = 1e-7;
            double a = t[0].X - x, b = t[1].X - x, c = t[2].X - x;
            if ((a <= eps && b <= eps && c <= eps) || (a >= -eps && b >= -eps && c >= -eps)) { into.Add(t); return; }
            for (int part = 0; part < 2; part++)
            {
                double sign = part == 0 ? 1 : -1;
                List<Vec3> poly = new List<Vec3>();
                for (int i = 0; i < 3; i++)
                {
                    Vec3 p = t[i], q = t[(i + 1) % 3];
                    double dp = (p.X - x) * sign, dq = (q.X - x) * sign;
                    if (dp >= -eps) poly.Add(p);
                    if ((dp > eps && dq < -eps) || (dp < -eps && dq > eps))
                    {
                        Vec3 u = p.X < q.X ? p : q, w = p.X < q.X ? q : p;
                        double f = (x - u.X) / (w.X - u.X);
                        poly.Add(new Vec3(x, u.Y + (w.Y - u.Y) * f, u.Z + (w.Z - u.Z) * f));
                    }
                }
                for (int i = 1; i + 1 < poly.Count; i++) into.Add(new[] { poly[0], poly[i], poly[i + 1] });
            }
        }
    }
}
