using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MinGent.Workspace
{
    public struct Vec2
    {
        public double X, Y;

        public Vec2(double x, double y) { X = x; Y = y; }

        public static Vec2 operator +(Vec2 a, Vec2 b) { return new Vec2(a.X + b.X, a.Y + b.Y); }
        public static Vec2 operator -(Vec2 a, Vec2 b) { return new Vec2(a.X - b.X, a.Y - b.Y); }
        public static Vec2 operator *(Vec2 a, double s) { return new Vec2(a.X * s, a.Y * s); }
        public double Cross(Vec2 b) { return X * b.Y - Y * b.X; }
        public double Dot(Vec2 b) { return X * b.X + Y * b.Y; }
        public double Length { get { return Math.Sqrt(X * X + Y * Y); } }

        public override string ToString() { return "[" + Geo.Num(X) + ", " + Geo.Num(Y) + "]"; }
    }

    public sealed class Shape2D
    {
        internal readonly List<List<Vec2>> Rings;

        internal Shape2D(List<List<Vec2>> rings) { Rings = rings; }

        public static Shape2D Empty { get { return new Shape2D(new List<List<Vec2>>()); } }

        public bool IsEmpty { get { return Rings.Count == 0; } }

        public IList<List<Vec2>> Outline { get { return Rings; } }

        internal static double SignedArea(List<Vec2> r)
        {
            double a = 0;
            for (int i = 0; i < r.Count; i++)
            {
                Vec2 p = r[i], q = r[(i + 1) % r.Count];
                a += p.X * q.Y - q.X * p.Y;
            }
            return a / 2;
        }

        public double Area
        {
            get
            {
                double a = 0;
                foreach (List<Vec2> r in Rings) a += SignedArea(r);
                return a;
            }
        }

        public Vec2 Min
        {
            get
            {
                double x = double.MaxValue, y = double.MaxValue;
                foreach (List<Vec2> r in Rings) foreach (Vec2 p in r) { x = Math.Min(x, p.X); y = Math.Min(y, p.Y); }
                return Rings.Count == 0 ? new Vec2(0, 0) : new Vec2(x, y);
            }
        }

        public Vec2 Max
        {
            get
            {
                double x = double.MinValue, y = double.MinValue;
                foreach (List<Vec2> r in Rings) foreach (Vec2 p in r) { x = Math.Max(x, p.X); y = Math.Max(y, p.Y); }
                return Rings.Count == 0 ? new Vec2(0, 0) : new Vec2(x, y);
            }
        }

        public void Save(string path)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".svg") SaveSvg(path);
            else if (ext == ".dxf") SaveDxf(path);
            else throw new ArgumentException("a 2D shape saves as .svg or .dxf; extrude it with linear_extrude to make a solid for .stl or .3mf");
        }

        static string F(double v) { return Math.Round(v, 4).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture); }

        public void SaveSvg(string path)
        {
            Vec2 lo = Min, hi = Max;
            double w = Math.Max(hi.X - lo.X, 0.001), h = Math.Max(hi.Y - lo.Y, 0.001);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
            sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"").Append(F(w)).Append("mm\" height=\"").Append(F(h)).Append("mm\" viewBox=\"0 0 ").Append(F(w)).Append(' ').Append(F(h)).Append("\">\n");
            sb.Append("<path fill=\"#000000\" fill-rule=\"evenodd\" stroke=\"none\" d=\"");
            foreach (List<Vec2> r in Rings)
            {
                for (int i = 0; i < r.Count; i++)
                    sb.Append(i == 0 ? "M" : "L").Append(F(r[i].X - lo.X)).Append(',').Append(F(hi.Y - r[i].Y)).Append(' ');
                sb.Append("Z ");
            }
            sb.Append("\"/>\n</svg>\n");
            System.IO.File.WriteAllText(path, sb.ToString(), new System.Text.UTF8Encoding(false));
        }

        public void SaveDxf(string path)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            Action<int, string> g = delegate(int code, string value) { sb.Append(code).Append("\r\n").Append(value).Append("\r\n"); };
            g(0, "SECTION"); g(2, "HEADER"); g(9, "$ACADVER"); g(1, "AC1009"); g(9, "$INSUNITS"); g(70, "4"); g(0, "ENDSEC");
            g(0, "SECTION"); g(2, "ENTITIES");
            foreach (List<Vec2> r in Rings)
            {
                g(0, "POLYLINE"); g(8, "0"); g(66, "1"); g(10, "0"); g(20, "0"); g(30, "0"); g(70, "1");
                foreach (Vec2 v in r) { g(0, "VERTEX"); g(8, "0"); g(10, F(v.X)); g(20, F(v.Y)); g(30, "0"); }
                g(0, "SEQEND"); g(8, "0");
            }
            g(0, "ENDSEC"); g(0, "EOF");
            System.IO.File.WriteAllText(path, sb.ToString(), new System.Text.ASCIIEncoding());
        }

        static List<Vec2> Clean(List<Vec2> ring)
        {
            List<Vec2> r = new List<Vec2>(ring.Count);
            foreach (Vec2 p in ring)
                if (r.Count == 0 || (p - r[r.Count - 1]).Length > 1e-9) r.Add(p);
            while (r.Count > 1 && (r[0] - r[r.Count - 1]).Length <= 1e-9) r.RemoveAt(r.Count - 1);
            bool changed = true;
            while (changed && r.Count >= 3)
            {
                changed = false;
                for (int i = 0; i < r.Count && r.Count >= 3; i++)
                {
                    Vec2 a = r[(i + r.Count - 1) % r.Count], b = r[i], c = r[(i + 1) % r.Count];
                    double cr = (b - a).Cross(c - b);
                    double scale = Math.Max((b - a).Length * (c - b).Length, 1e-12);
                    if (Math.Abs(cr) <= 1e-10 * scale && (b - a).Dot(c - b) >= 0) { r.RemoveAt(i); changed = true; i--; }
                    else if ((a - c).Length <= 1e-9) { r.RemoveAt(i); changed = true; i--; }
                }
            }
            return r;
        }

        internal static bool Inside(List<Vec2> ring, Vec2 p)
        {
            bool inside = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                Vec2 a = ring[i], b = ring[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            }
            return inside;
        }

        static Vec2 InteriorPoint(List<Vec2> ring)
        {
            Vec2 a = ring[0], b = ring[1 % ring.Count];
            Vec2 mid = (a + b) * 0.5;
            Vec2 d = b - a;
            double l = d.Length;
            if (l == 0) return a;
            Vec2 n = new Vec2(-d.Y / l, d.X / l);
            double s = SignedArea(ring) >= 0 ? 1 : -1;
            return mid + n * (s * Math.Min(1e-6, l * 1e-3));
        }

        public static Shape2D FromRings(IList<List<Vec2>> rings)
        {
            List<List<Vec2>> clean = new List<List<Vec2>>();
            foreach (List<Vec2> r in rings)
            {
                List<Vec2> c = Clean(r);
                if (c.Count >= 3 && Math.Abs(SignedArea(c)) > 1e-12) clean.Add(c);
            }
            List<List<Vec2>> result = new List<List<Vec2>>();
            for (int i = 0; i < clean.Count; i++)
            {
                Vec2 p = InteriorPoint(clean[i]);
                int depth = 0;
                for (int j = 0; j < clean.Count; j++) if (j != i && Inside(clean[j], p)) depth++;
                List<Vec2> r = new List<Vec2>(clean[i]);
                bool ccw = SignedArea(r) > 0;
                if ((depth % 2 == 0) != ccw) r.Reverse();
                result.Add(r);
            }
            return new Shape2D(result);
        }

        public static Shape2D Square(double x, double y, bool center = false)
        {
            if (x <= 0 || y <= 0) return Empty;
            double x0 = center ? -x / 2 : 0, y0 = center ? -y / 2 : 0;
            return new Shape2D(new List<List<Vec2>> { new List<Vec2> { new Vec2(x0, y0), new Vec2(x0 + x, y0), new Vec2(x0 + x, y0 + y), new Vec2(x0, y0 + y) } });
        }

        public static Shape2D Circle(double r, int segments = 0)
        {
            if (r <= 0) return Empty;
            int n = segments > 0 ? Math.Max(segments, 3) : Geo.Fragments(r);
            return new Shape2D(new List<List<Vec2>> { CirclePoints(r, n) });
        }

        internal static List<Vec2> CirclePoints(double r, int n)
        {
            List<Vec2> l = new List<Vec2>(n);
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n;
                l.Add(new Vec2(r * Math.Cos(a), r * Math.Sin(a)));
            }
            return l;
        }

        public static Shape2D Polygon(IList<Vec2> points, IList<int[]> paths = null)
        {
            List<List<Vec2>> rings = new List<List<Vec2>>();
            if (paths == null || paths.Count == 0) rings.Add(new List<Vec2>(points));
            else
            {
                foreach (int[] path in paths)
                {
                    List<Vec2> r = new List<Vec2>();
                    foreach (int i in path)
                    {
                        if (i < 0 || i >= points.Count) throw new ArgumentException("polygon path uses point " + i + ", but there are only " + points.Count + " points");
                        r.Add(points[i]);
                    }
                    rings.Add(r);
                }
            }
            return FromRings(rings);
        }

        public Shape2D Transform(Mat4 m)
        {
            if (m.IsIdentity) return this;
            bool flip = m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0] < 0;
            List<List<Vec2>> rings = new List<List<Vec2>>();
            foreach (List<Vec2> r in Rings)
            {
                List<Vec2> n = new List<Vec2>(r.Count);
                foreach (Vec2 p in r)
                {
                    Vec3 q = m.Apply(new Vec3(p.X, p.Y, 0));
                    n.Add(new Vec2(q.X, q.Y));
                }
                if (flip) n.Reverse();
                rings.Add(n);
            }
            return FromRings(rings);
        }

        public Shape2D Translate(double x, double y) { return Transform(Mat4.Translate(x, y, 0)); }
        public Shape2D Rotate(double degrees) { return Transform(Mat4.RotateZ(degrees)); }
        public Shape2D Scale(double x, double y) { return Transform(Mat4.Scale(x, y, 1)); }

        internal List<List<List<Vec2>>> Groups()
        {
            List<List<Vec2>> outers = new List<List<Vec2>>(), holes = new List<List<Vec2>>();
            foreach (List<Vec2> r in Rings) (SignedArea(r) > 0 ? outers : holes).Add(r);
            List<List<List<Vec2>>> groups = new List<List<List<Vec2>>>();
            foreach (List<Vec2> o in outers) groups.Add(new List<List<Vec2>> { o });
            foreach (List<Vec2> h in holes)
            {
                Vec2 p = InteriorPoint(h);
                int best = -1;
                double bestArea = double.MaxValue;
                for (int i = 0; i < outers.Count; i++)
                {
                    if (!Inside(outers[i], p)) continue;
                    double a = SignedArea(outers[i]);
                    if (a < bestArea) { bestArea = a; best = i; }
                }
                if (best >= 0) groups[best].Add(h);
            }
            return groups;
        }

        internal static Solid Prism(List<Vec2> ring, double z0, double z1)
        {
            List<Vec2> r = new List<Vec2>(ring);
            if (SignedArea(r) < 0) r.Reverse();
            List<double[]> p2 = new List<double[]>();
            List<int> idx = new List<int>();
            for (int i = 0; i < r.Count; i++) { p2.Add(new[] { r[i].X, r[i].Y }); idx.Add(i); }
            List<int[]> tris = Ears.Triangulate2D(p2, idx);
            List<List<Vec3>> faces = new List<List<Vec3>>();
            foreach (int[] t in tris)
            {
                faces.Add(new List<Vec3> { V(r[t[0]], z1), V(r[t[1]], z1), V(r[t[2]], z1) });
                faces.Add(new List<Vec3> { V(r[t[2]], z0), V(r[t[1]], z0), V(r[t[0]], z0) });
            }
            for (int i = 0; i < r.Count; i++)
            {
                Vec2 a = r[i], b = r[(i + 1) % r.Count];
                faces.Add(new List<Vec3> { V(a, z0), V(b, z0), V(b, z1), V(a, z1) });
            }
            return Solid.FromFaces(faces, 0);
        }

        static Vec3 V(Vec2 p, double z) { return new Vec3(p.X, p.Y, z); }

        static Solid Hollow(List<List<Vec2>> group, double z0, double z1, double twist, int slices, double sx, double sy)
        {
            List<Vec2> pts;
            List<int[]> tris;
            if (!Ears.WithHoles(group, out pts, out tris)) return null;
            List<Vec3[]> layers = new List<Vec3[]>();
            for (int s = 0; s <= slices; s++)
            {
                double t = (double)s / slices, ang = -twist * t * Math.PI / 180, kx = 1 + (sx - 1) * t, ky = 1 + (sy - 1) * t, z = s == slices ? z1 : z0 + (z1 - z0) * t;
                double c = twist == 0 ? 1 : Math.Cos(ang), si = twist == 0 ? 0 : Math.Sin(ang);
                Vec3[] l = new Vec3[pts.Count];
                for (int i = 0; i < l.Length; i++) { double x = pts[i].X * kx, y = pts[i].Y * ky; l[i] = new Vec3(x * c - y * si, x * si + y * c, z); }
                layers.Add(l);
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            Vec3[] low = layers[0], high = layers[slices];
            foreach (int[] t in tris)
            {
                faces.Add(new List<Vec3> { low[t[2]], low[t[1]], low[t[0]] });
                faces.Add(new List<Vec3> { high[t[0]], high[t[1]], high[t[2]] });
            }
            int start = 0;
            for (int g = 0; g < group.Count; g++)
            {
                int n = group[g].Count;
                bool flip = (SignedArea(group[g]) > 0) != (g == 0);
                for (int s = 0; s < slices; s++)
                    for (int i = 0; i < n; i++)
                    {
                        int u = start + i, v = start + (i + 1) % n;
                        if (flip) { int w = u; u = v; v = w; }
                        Vec3 a = layers[s][u], b = layers[s][v], c = layers[s + 1][v], d = layers[s + 1][u];
                        if (twist == 0) { faces.Add(new List<Vec3> { a, b, c, d }); continue; }
                        if ((c - a).Length <= (d - b).Length) { faces.Add(new List<Vec3> { a, b, c }); faces.Add(new List<Vec3> { a, c, d }); }
                        else { faces.Add(new List<Vec3> { a, b, d }); faces.Add(new List<Vec3> { b, c, d }); }
                    }
                start += n;
            }
            return Solid.FromFaces(faces, 0);
        }

        internal Solid Slab(double z0, double z1)
        {
            List<Solid> pieces = new List<Solid>();
            foreach (List<List<Vec2>> g in Groups())
            {
                Solid s = g.Count > 1 ? Hollow(g, z0, z1, 0, 1, 1, 1) : Prism(g[0], z0, z1);
                if (s == null)
                {
                    s = Prism(g[0], z0, z1);
                    List<Solid> holes = new List<Solid>();
                    for (int i = 1; i < g.Count; i++) holes.Add(Prism(g[i], z0 - 1, z1 + 1));
                    s = s.Difference(Solid.UnionAll(holes));
                }
                pieces.Add(s);
            }
            return Solid.UnionAll(pieces);
        }

        internal static Shape2D FromSolidFace(Solid s, double z, bool up)
        {
            Mesh m = s.ToMesh();
            Dictionary<long, bool> edges = new Dictionary<long, bool>(LongKeys.Mixed);
            List<int[]> keep = new List<int[]>();
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                Vec3 n = m.Normal(i);
                if (up ? n.Z < 1 - 1e-9 : n.Z > -1 + 1e-9) continue;
                bool flat = true;
                foreach (int q in t) if (Math.Abs(m.Vertices[q].Z - z) > 1e-6) flat = false;
                if (!flat) continue;
                keep.Add(up ? t : new[] { t[0], t[2], t[1] });
            }
            foreach (int[] t in keep)
                for (int k = 0; k < 3; k++) edges[((long)t[k] << 32) | (uint)t[(k + 1) % 3]] = true;
            Dictionary<int, List<int>> next = new Dictionary<int, List<int>>();
            foreach (long e in edges.Keys)
            {
                int a = (int)(e >> 32), b = (int)(e & 0xffffffffL);
                if (edges.ContainsKey(((long)b << 32) | (uint)a)) continue;
                List<int> l;
                if (!next.TryGetValue(a, out l)) next[a] = l = new List<int>();
                l.Add(b);
            }
            List<List<Vec2>> rings = new List<List<Vec2>>();
            HashSet<long> used = new HashSet<long>(LongKeys.Mixed);
            foreach (KeyValuePair<int, List<int>> kv in next)
            {
                foreach (int first in kv.Value)
                {
                    long e0 = ((long)kv.Key << 32) | (uint)first;
                    if (used.Contains(e0)) continue;
                    List<Vec2> ring = new List<Vec2>();
                    int prev = kv.Key, cur = first;
                    used.Add(e0);
                    ring.Add(new Vec2(m.Vertices[prev].X, m.Vertices[prev].Y));
                    int guard = edges.Count + 2;
                    while (cur != kv.Key && guard-- > 0)
                    {
                        ring.Add(new Vec2(m.Vertices[cur].X, m.Vertices[cur].Y));
                        List<int> outs;
                        if (!next.TryGetValue(cur, out outs)) break;
                        int pick = -1;
                        double bestTurn = double.MaxValue;
                        Vec3 din = m.Vertices[cur] - m.Vertices[prev];
                        foreach (int o in outs)
                        {
                            if (used.Contains(((long)cur << 32) | (uint)o)) continue;
                            Vec3 dout = m.Vertices[o] - m.Vertices[cur];
                            double turn = Math.Atan2(din.X * dout.Y - din.Y * dout.X, din.X * dout.X + din.Y * dout.Y);
                            if (turn < bestTurn) { bestTurn = turn; pick = o; }
                        }
                        if (pick < 0) break;
                        used.Add(((long)cur << 32) | (uint)pick);
                        prev = cur;
                        cur = pick;
                    }
                    if (ring.Count >= 3) rings.Add(ring);
                }
            }
            List<List<Vec2>> clean = new List<List<Vec2>>();
            foreach (List<Vec2> r in rings)
            {
                List<Vec2> c = Clean(Stepless(r));
                if (c.Count >= 3 && Math.Abs(SignedArea(c)) > 1e-12) clean.Add(c);
            }
            return new Shape2D(clean);
        }

        static List<Vec2> Stepless(List<Vec2> r)
        {
            const double least = 0.004;
            int n = r.Count, from = -1;
            bool any = false;
            for (int i = 0; i < n; i++) if ((r[(i + 1) % n] - r[i]).Length < least) any = true; else if (from < 0) from = i + 1;
            if (!any || from < 0) return r;
            List<Vec2> done = new List<Vec2>(n);
            for (int i = 0; i < n; )
            {
                int k = i;
                while (k + 1 < n && (r[(from + k + 1) % n] - r[(from + k) % n]).Length < least) k++;
                Vec2 a = r[(from + i) % n], b = r[(from + k) % n];
                done.Add(k == i ? a : new Vec2((a.X + b.X) / 2, (a.Y + b.Y) / 2));
                i = k + 1;
            }
            return done.Count >= 3 ? done : r;
        }

        internal static Shape2D Strip(List<Vec2> path, double w, bool closed, bool butt, int around)
        {
            int n = path.Count, last = closed ? n : n - 1;
            double r = w / 2;
            Vec2[] side = new Vec2[last];
            for (int i = 0; i < last; i++) { Vec2 d = path[(i + 1) % n] - path[i]; double l = d.Length; side[i] = new Vec2(-d.Y / l * r, d.X / l * r); }
            double[] turn = new double[n];
            bool smooth = true;
            for (int i = 0; i < n; i++)
            {
                if (!closed && (i == 0 || i == n - 1)) continue;
                Vec2 a = side[(i + last - 1) % last], b = side[i % last];
                turn[i] = Math.Atan2(a.Cross(b), a.X * b.X + a.Y * b.Y);
                if (Math.Abs(turn[i]) > 0.7) smooth = false;
            }
            Func<int, int, Vec2> edge = delegate(int i, int seg)
            {
                bool end = !closed && (i == 0 || i == n - 1);
                if (end || Math.Abs(turn[i]) > 0.7) return side[seg];
                Vec2 a = side[(i + last - 1) % last], b = side[i % last], m = new Vec2(a.X + b.X, a.Y + b.Y);
                double k = r * r * 2 / (m.X * m.X + m.Y * m.Y);
                return new Vec2(m.X * k, m.Y * k);
            };
            Func<Vec2, Vec2, double, List<Vec2>> arc = delegate(Vec2 at, Vec2 from, double angle)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(angle) / (2 * Math.PI) * around - 1e-9));
                List<Vec2> l = new List<Vec2>();
                for (int k = 0; k <= steps; k++) { double q = angle * k / steps, c = Math.Cos(q), s = Math.Sin(q); l.Add(new Vec2(at.X + from.X * c - from.Y * s, at.Y + from.X * s + from.Y * c)); }
                return l;
            };
            if (smooth)
            {
                List<Vec2> left = new List<Vec2>(), right = new List<Vec2>();
                for (int i = 0; i < n; i++) { Vec2 e = edge(i, Math.Min(i, last - 1)); left.Add(new Vec2(path[i].X + e.X, path[i].Y + e.Y)); right.Add(new Vec2(path[i].X - e.X, path[i].Y - e.Y)); }
                List<List<Vec2>> rings = new List<List<Vec2>>();
                if (closed) { rings.Add(left); right.Reverse(); rings.Add(right); }
                else
                {
                    List<Vec2> ring = new List<Vec2>(right);
                    if (!butt) { ring.RemoveAt(ring.Count - 1); ring.AddRange(arc(path[n - 1], new Vec2(-side[last - 1].X, -side[last - 1].Y), Math.PI)); } else ring.Add(left[n - 1]);
                    for (int i = n - 2; i > 0; i--) ring.Add(left[i]);
                    if (!butt) { List<Vec2> cap = arc(path[0], side[0], Math.PI); cap.RemoveAt(cap.Count - 1); ring.AddRange(cap); } else ring.Add(left[0]);
                    rings.Add(ring);
                }
                if (!SelfCrossing(rings))
                {
                    if (rings.Count == 2 && Math.Abs(SignedArea(rings[0])) < Math.Abs(SignedArea(rings[1]))) rings.Reverse();
                    if (SignedArea(rings[0]) < 0) rings[0].Reverse();
                    if (rings.Count == 2 && SignedArea(rings[1]) > 0) rings[1].Reverse();
                    return new Shape2D(rings);
                }
            }
            List<Shape2D> bits = new List<Shape2D>();
            for (int i = 0; i < last; i++)
            {
                int j = (i + 1) % n;
                Vec2 p = path[i], q = path[j], a = edge(i, i), b = edge(j, i);
                bits.Add(Polygon(new List<Vec2> { new Vec2(p.X - a.X, p.Y - a.Y), new Vec2(q.X - b.X, q.Y - b.Y), new Vec2(q.X + b.X, q.Y + b.Y), new Vec2(p.X + a.X, p.Y + a.Y) }));
            }
            for (int i = 0; i < n; i++)
            {
                bool end = !closed && (i == 0 || i == n - 1);
                if (end && butt) continue;
                if (end) { bits.Add(Polygon(arc(path[i], i == 0 ? side[0] : new Vec2(-side[last - 1].X, -side[last - 1].Y), Math.PI))); continue; }
                if (Math.Abs(turn[i]) <= 0.7) continue;
                Vec2 a = side[(i + last - 1) % last];
                List<Vec2> fan = arc(path[i], turn[i] > 0 ? new Vec2(-a.X, -a.Y) : a, turn[i]);
                fan.Add(path[i]);
                bits.Add(Polygon(fan));
            }
            return UnionAll(bits);
        }

        Shape2D Boolean(Shape2D b, int op)
        {
            Solid sa = Slab(0, 1), sb = b.Slab(0, 1);
            Solid r = op == 0 ? sa.Union(sb) : op == 1 ? sa.Difference(sb) : sa.Intersection(sb);
            return FromSolidFace(r, 1, true);
        }

        public Shape2D Union(Shape2D b)
        {
            if (b == null || b.IsEmpty) return this;
            if (IsEmpty) return b;
            return Boolean(b, 0);
        }

        public Shape2D Difference(Shape2D b)
        {
            if (b == null || b.IsEmpty || IsEmpty) return this;
            return Boolean(b, 1);
        }

        public Shape2D Intersection(Shape2D b)
        {
            if (b == null || b.IsEmpty || IsEmpty) return Empty;
            return Boolean(b, 2);
        }

        public static Shape2D UnionAll(IList<Shape2D> parts)
        {
            List<Shape2D> real = new List<Shape2D>();
            foreach (Shape2D p in parts) if (p != null && !p.IsEmpty) real.Add(p);
            if (real.Count == 0) return Empty;
            if (real.Count == 1) return real[0];
            List<Solid> slabs = new List<Solid>();
            foreach (Shape2D p in real) slabs.Add(p.Slab(0, 1));
            return FromSolidFace(Solid.UnionAll(slabs), 1, true);
        }

        public bool IsConvex
        {
            get
            {
                if (Rings.Count != 1) return false;
                List<Vec2> r = Rings[0];
                for (int i = 0; i < r.Count; i++)
                {
                    Vec2 a = r[(i + r.Count - 1) % r.Count], b = r[i], c = r[(i + 1) % r.Count];
                    if ((b - a).Cross(c - b) < -1e-10) return false;
                }
                return true;
            }
        }

        public static Shape2D HullOf(IEnumerable<Vec2> points)
        {
            List<Vec2> p = new List<Vec2>(points);
            p.Sort(delegate(Vec2 a, Vec2 b) { int c = a.X.CompareTo(b.X); return c != 0 ? c : a.Y.CompareTo(b.Y); });
            if (p.Count < 3) return Empty;
            List<Vec2> h = new List<Vec2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                for (int k = 0; k < p.Count; k++)
                {
                    Vec2 q = pass == 0 ? p[k] : p[p.Count - 1 - k];
                    while (h.Count >= start + 2 && (h[h.Count - 1] - h[h.Count - 2]).Cross(q - h[h.Count - 2]) <= 1e-12) h.RemoveAt(h.Count - 1);
                    h.Add(q);
                }
                h.RemoveAt(h.Count - 1);
            }
            if (h.Count < 3) return Empty;
            return new Shape2D(new List<List<Vec2>> { h });
        }

        public Shape2D Hull()
        {
            List<Vec2> pts = new List<Vec2>();
            foreach (List<Vec2> r in Rings) if (SignedArea(r) > 0) pts.AddRange(r);
            return HullOf(pts);
        }

        public static Shape2D Hull(params Shape2D[] shapes)
        {
            List<Vec2> pts = new List<Vec2>();
            foreach (Shape2D s in shapes)
                if (s != null) foreach (List<Vec2> r in s.Rings) if (SignedArea(r) > 0) pts.AddRange(r);
            return HullOf(pts);
        }

        List<Shape2D> ConvexPieces()
        {
            if (IsConvex) return new List<Shape2D> { this };
            List<Shape2D> r = new List<Shape2D>();
            Mesh m = Slab(0, 1).ToMesh();
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                if (m.Normal(i).Z < 1 - 1e-9) continue;
                int[] t = m.Triangles[i];
                List<Vec2> tri = new List<Vec2>();
                foreach (int q in t) tri.Add(new Vec2(m.Vertices[q].X, m.Vertices[q].Y));
                r.Add(new Shape2D(new List<List<Vec2>> { tri }));
            }
            return r;
        }

        public Shape2D Minkowski(Shape2D b)
        {
            if (IsEmpty || b == null || b.IsEmpty) return IsEmpty ? b ?? Empty : this;
            Shape2D a = this;
            if (!b.IsConvex && a.IsConvex) { Shape2D t = a; a = b; b = t; }
            List<Shape2D> parts = new List<Shape2D>();
            foreach (Shape2D pb in b.ConvexPieces())
            {
                if (a.IsConvex)
                {
                    parts.Add(SumHull(a.Rings[0], pb.Rings[0]));
                    continue;
                }
                Vec2 c = pb.Rings[0][0];
                parts.Add(a.Translate(c.X, c.Y));
                foreach (List<Vec2> ring in a.Rings)
                    for (int i = 0; i < ring.Count; i++)
                        parts.Add(SumHull(new List<Vec2> { ring[i], ring[(i + 1) % ring.Count] }, pb.Rings[0]));
            }
            return UnionAll(parts);
        }

        static Shape2D SumHull(List<Vec2> a, List<Vec2> b)
        {
            List<Vec2> pts = new List<Vec2>(a.Count * b.Count);
            foreach (Vec2 p in a) foreach (Vec2 q in b) pts.Add(p + q);
            return HullOf(pts);
        }

        public Shape2D Offset(double r, int segments = 0)
        {
            if (IsEmpty || r == 0) return this;
            double ar = Math.Abs(r);
            int n = segments > 0 ? Math.Max(segments, 3) : Geo.Fragments(ar);
            Shape2D quick = QuickOffset(r, n) ?? Grown(r, 0, n);
            if (quick != null) return quick;
            List<Vec2> circle = CirclePoints(ar, n);
            if (r > 0 && IsConvex) return SumHull(Rings[0], circle);
            List<Shape2D> strips = new List<Shape2D>();
            foreach (List<Vec2> ring in Rings)
                for (int i = 0; i < ring.Count; i++)
                    strips.Add(SumHull(new List<Vec2> { ring[i], ring[(i + 1) % ring.Count] }, circle));
            Solid band = Solid.UnionAll(strips.ConvertAll(delegate(Shape2D s) { return s.Slab(r > 0 ? 0 : -1, r > 0 ? 1 : 2); }));
            Solid body = Slab(0, 1);
            return FromSolidFace(r > 0 ? body.Union(band) : body.Difference(band), 1, true);
        }

        Shape2D QuickOffset(double r, int n)
        {
            Shape2D src = FromRings(Rings);
            if (src.IsEmpty) return null;
            double ar = Math.Abs(r);
            List<List<Vec2>> rings = new List<List<Vec2>>();
            foreach (List<Vec2> ring in src.Rings)
            {
                int m = ring.Count;
                List<Vec2> o = new List<Vec2>();
                for (int i = 0; i < m; i++)
                {
                    Vec2 a = ring[(i + m - 1) % m], b = ring[i], c = ring[(i + 1) % m];
                    Vec2 n1 = EdgeNormal(a, b), n2 = EdgeNormal(b, c);
                    Vec2 d1 = b - a, d2 = c - b;
                    double turn = Math.Atan2(d1.Cross(d2), d1.Dot(d2));
                    if (Math.Abs(turn) < 1e-9) { o.Add(b + n1 * r); continue; }
                    if ((turn > 0) == (r > 0))
                    {
                        double start = Math.Atan2(n1.Y * r, n1.X * r);
                        int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(turn) / (2 * Math.PI) * n - 1e-9));
                        for (int k = 0; k <= steps; k++)
                        {
                            double t = start + turn * k / steps;
                            o.Add(new Vec2(b.X + ar * Math.Cos(t), b.Y + ar * Math.Sin(t)));
                        }
                        continue;
                    }
                    double d = 1 + n1.Dot(n2);
                    if (d < 1e-6) return null;
                    o.Add(b + (n1 + n2) * (r / d));
                }
                double before = SignedArea(ring), after = SignedArea(o);
                if (Math.Abs(after) < 1e-12 || (before > 0) != (after > 0)) return null;
                rings.Add(o);
            }
            if (SelfCrossing(rings) || TooClose(src.Rings, rings, ar)) return null;
            return FromRings(rings);
        }

        static bool SelfCrossing(List<List<Vec2>> rings)
        {
            List<Vec2[]> seg = new List<Vec2[]>();
            List<int> ringOf = new List<int>(), at = new List<int>(), size = new List<int>();
            for (int q = 0; q < rings.Count; q++)
            {
                List<Vec2> r = rings[q];
                for (int i = 0; i < r.Count; i++)
                {
                    seg.Add(new[] { r[i], r[(i + 1) % r.Count] });
                    ringOf.Add(q);
                    at.Add(i);
                    size.Add(r.Count);
                }
            }
            int count = seg.Count;
            int[] order = new int[count];
            double[] lo = new double[count];
            for (int i = 0; i < count; i++) { order[i] = i; lo[i] = Math.Min(seg[i][0].X, seg[i][1].X); }
            Array.Sort((double[])lo.Clone(), order);
            for (int u = 0; u < count; u++)
            {
                int i = order[u];
                Vec2 p1 = seg[i][0], p2 = seg[i][1];
                double hi = Math.Max(p1.X, p2.X), ylo = Math.Min(p1.Y, p2.Y), yhi = Math.Max(p1.Y, p2.Y);
                for (int v = u + 1; v < count; v++)
                {
                    int j = order[v];
                    if (lo[j] > hi) break;
                    Vec2 q1 = seg[j][0], q2 = seg[j][1];
                    if (Math.Max(q1.Y, q2.Y) < ylo || Math.Min(q1.Y, q2.Y) > yhi) continue;
                    if (ringOf[i] == ringOf[j])
                    {
                        int gap = Math.Abs(at[i] - at[j]);
                        if (gap == 1 || gap == size[i] - 1) continue;
                    }
                    if (Hit(p1, p2, q1, q2)) return true;
                }
            }
            return false;
        }

        static bool Hit(Vec2 p1, Vec2 p2, Vec2 q1, Vec2 q2)
        {
            double e = 1e-12 * Math.Max(1, Math.Max((p2 - p1).Length, (q2 - q1).Length));
            double d1 = (q2 - q1).Cross(p1 - q1), d2 = (q2 - q1).Cross(p2 - q1);
            double d3 = (p2 - p1).Cross(q1 - p1), d4 = (p2 - p1).Cross(q2 - p1);
            if (((d1 > e && d2 < -e) || (d1 < -e && d2 > e)) && ((d3 > e && d4 < -e) || (d3 < -e && d4 > e))) return true;
            return (Math.Abs(d1) <= e && OnSegment(q1, q2, p1)) || (Math.Abs(d2) <= e && OnSegment(q1, q2, p2))
                || (Math.Abs(d3) <= e && OnSegment(p1, p2, q1)) || (Math.Abs(d4) <= e && OnSegment(p1, p2, q2));
        }

        static bool OnSegment(Vec2 a, Vec2 b, Vec2 p)
        {
            return p.X >= Math.Min(a.X, b.X) - 1e-12 && p.X <= Math.Max(a.X, b.X) + 1e-12 && p.Y >= Math.Min(a.Y, b.Y) - 1e-12 && p.Y <= Math.Max(a.Y, b.Y) + 1e-12;
        }

        static bool TooClose(List<List<Vec2>> source, List<List<Vec2>> result, double r)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (List<Vec2> ring in source)
                foreach (Vec2 p in ring) { minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y); maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y); }
            double cell = Math.Max(r, Math.Max(maxX - minX, maxY - minY) / 200);
            Dictionary<long, List<Vec2[]>> grid = new Dictionary<long, List<Vec2[]>>(MinGent.Workspace.LongKeys.Mixed);
            foreach (List<Vec2> ring in source)
                for (int i = 0; i < ring.Count; i++)
                {
                    Vec2 a = ring[i], b = ring[(i + 1) % ring.Count];
                    int x0 = (int)Math.Floor((Math.Min(a.X, b.X) - minX) / cell), x1 = (int)Math.Floor((Math.Max(a.X, b.X) - minX) / cell);
                    int y0 = (int)Math.Floor((Math.Min(a.Y, b.Y) - minY) / cell), y1 = (int)Math.Floor((Math.Max(a.Y, b.Y) - minY) / cell);
                    for (int x = x0; x <= x1; x++)
                        for (int y = y0; y <= y1; y++)
                        {
                            long key = ((long)x << 32) ^ (uint)y;
                            List<Vec2[]> l;
                            if (!grid.TryGetValue(key, out l)) grid[key] = l = new List<Vec2[]>();
                            l.Add(new[] { a, b });
                        }
                }
            double limit = r - 1e-7 * Math.Max(1, r);
            limit *= limit;
            foreach (List<Vec2> ring in result)
                foreach (Vec2 p in ring)
                {
                    int x0 = (int)Math.Floor((p.X - r - minX) / cell), x1 = (int)Math.Floor((p.X + r - minX) / cell);
                    int y0 = (int)Math.Floor((p.Y - r - minY) / cell), y1 = (int)Math.Floor((p.Y + r - minY) / cell);
                    for (int x = x0; x <= x1; x++)
                        for (int y = y0; y <= y1; y++)
                        {
                            List<Vec2[]> l;
                            if (!grid.TryGetValue(((long)x << 32) ^ (uint)y, out l)) continue;
                            foreach (Vec2[] e in l)
                            {
                                Vec2 d = e[1] - e[0];
                                double ll = d.Dot(d);
                                double t = ll < 1e-24 ? 0 : Math.Max(0, Math.Min(1, (p - e[0]).Dot(d) / ll));
                                Vec2 f = e[0] + d * t - p;
                                if (f.Dot(f) < limit) return true;
                            }
                        }
                }
            return false;
        }

        public Shape2D OffsetDelta(double delta, bool chamfer = false)
        {
            if (IsEmpty || delta == 0) return this;
            return Grown(delta, chamfer ? 2 : 1, 0) ?? Offset(delta);
        }

        Shape2D Grown(double d, int corner, int around)
        {
            Shape2D src = FromRings(Rings);
            List<List<Vec2>> raw = new List<List<Vec2>>();
            foreach (List<Vec2> ring in src.Rings) raw.Add(Shifted(ring, d, corner, around));
            List<List<Vec2>> region = Outlines.Region(raw, 1);
            if (region == null) return null;
            List<List<Vec2>> rings = new List<List<Vec2>>();
            foreach (List<Vec2> r in region)
            {
                List<Vec2> c = Clean(r);
                double length = 0;
                for (int i = 0; i < c.Count; i++) length += (c[(i + 1) % c.Count] - c[i]).Length;
                if (c.Count >= 3 && Math.Abs(SignedArea(c)) > 1e-6 * length) rings.Add(c);
            }
            double before = src.Area, after = 0;
            foreach (List<Vec2> r in rings) after += SignedArea(r);
            if (d > 0 ? after < before : after > before || after < 0) return null;
            return new Shape2D(rings);
        }

        static List<Vec2> Shifted(List<Vec2> ring, double d, int corner, int around)
        {
            int m = ring.Count;
            Vec2[] n = new Vec2[m], meet = new Vec2[m];
            double[] turn = new double[m], open = new double[m];
            bool[] through = new bool[m];
            for (int i = 0; i < m; i++) n[i] = EdgeNormal(ring[i], ring[(i + 1) % m]);
            for (int i = 0; i < m; i++)
            {
                Vec2 a = n[(i + m - 1) % m], b = n[i];
                turn[i] = Math.Atan2(a.Cross(b), a.Dot(b));
                open[i] = 1 + a.Dot(b);
                meet[i] = open[i] > 1e-6 ? ring[i] + (a + b) * (d / open[i]) : ring[i];
                through[i] = open[i] <= 1e-6;
            }
            for (int i = 0; i < m; i++)
            {
                int j = (i + 1) % m;
                Vec2 was = ring[j] - ring[i];
                bool ci = turn[i] > 0 != d > 0, cj = turn[j] > 0 != d > 0;
                Vec2 s = ci && !through[i] ? meet[i] : ring[i] + n[i] * d, e = cj && !through[j] ? meet[j] : ring[j] + n[i] * d;
                if ((e - s).Dot(was) > 1e-9 * was.Dot(was)) continue;
                if (ci) through[i] = true;
                if (cj) through[j] = true;
            }
            List<Vec2> o = new List<Vec2>();
            for (int i = 0; i < m; i++)
            {
                Vec2 p = ring[i], a = p + n[(i + m - 1) % m] * d, b = p + n[i] * d;
                if (Math.Abs(turn[i]) < 1e-9) { o.Add(b); continue; }
                if (turn[i] > 0 != d > 0)
                {
                    if (!through[i]) { o.Add(meet[i]); continue; }
                    o.Add(a); o.Add(p); o.Add(b);
                    continue;
                }
                if (corner == 1 && open[i] > 1e-6) { o.Add(meet[i]); continue; }
                if (corner != 0) { o.Add(a); o.Add(b); continue; }
                double start = Math.Atan2(a.Y - p.Y, a.X - p.X), ar = Math.Abs(d);
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(turn[i]) / (2 * Math.PI) * around - 1e-9));
                for (int k = 0; k <= steps; k++)
                {
                    double q = start + turn[i] * k / steps;
                    o.Add(k == 0 ? a : k == steps ? b : new Vec2(p.X + ar * Math.Cos(q), p.Y + ar * Math.Sin(q)));
                }
            }
            return o;
        }

        static Vec2 EdgeNormal(Vec2 a, Vec2 b)
        {
            Vec2 d = b - a;
            double l = d.Length;
            if (l == 0) return new Vec2(0, 0);
            return new Vec2(d.Y / l, -d.X / l);
        }

        const double Speck = 0.03;

        Shape2D Pointed()
        {
            List<List<Vec2>> rings = null;
            for (int r = 0; r < Rings.Count; r++)
            {
                List<Vec2> p = Rings[r], made = null;
                int n = p.Count;
                if (n < 4) continue;
                int first = -1;
                for (int i = 0; i < n && first < 0; i++) if ((p[(i + 1) % n] - p[i]).Length > 10 * Speck) first = (i + 1) % n;
                if (first < 0) continue;
                for (int k = 0; k < n; )
                {
                    int i = (first + k) % n, many = 1;
                    double walk = 0;
                    while (many < n - 2)
                    {
                        double d = (p[(i + many) % n] - p[(i + many - 1) % n]).Length;
                        if (walk + d > 2 * Speck || (p[(i + many) % n] - p[i]).Length > Speck) break;
                        walk += d;
                        many++;
                    }
                    Vec2 before = p[(i + n - 1) % n], after = p[(i + many) % n], a = p[i], b = p[(i + many - 1) % n];
                    if (many > 1 && (a - before).Length > 10 * Speck && (after - b).Length > 10 * Speck)
                    {
                        if (made == null) { made = new List<Vec2>(); for (int q = 0; q < k; q++) made.Add(p[(first + q) % n]); }
                        Vec2 u = a - before, v = b - after, w = after - before, spot = (a + b) * 0.5;
                        double cross = u.X * v.Y - u.Y * v.X;
                        if (Math.Abs(cross) > 0.05 * u.Length * v.Length)
                        {
                            double t = (w.X * v.Y - w.Y * v.X) / cross;
                            Vec2 meet = before + u * t;
                            if ((meet - spot).Length < 4 * Speck) spot = meet;
                        }
                        made.Add(spot);
                    }
                    else for (int q = 0; q < many; q++) if (made != null) made.Add(p[(i + q) % n]);
                    k += many;
                }
                if (made == null || made.Count < 3) continue;
                if (rings == null) rings = new List<List<Vec2>>(Rings);
                rings[r] = made;
            }
            return rings == null ? this : new Shape2D(rings);
        }

        public Solid Extrude(double height, bool center = false, double twist = 0, int slices = 0, double scaleX = 1, double scaleY = 1)
        {
            if (IsEmpty || height <= 0) return Solid.Empty;
            Shape2D neat = Pointed();
            if (neat != this) return neat.Extrude(height, center, twist, slices, scaleX, scaleY);
            double z0 = center ? -height / 2 : 0, z1 = z0 + height;
            if (twist == 0 && scaleX == 1 && scaleY == 1) return Slab(z0, z1);
            if (slices <= 0)
            {
                double maxR = 0;
                foreach (List<Vec2> r in Rings) foreach (Vec2 p in r) maxR = Math.Max(maxR, p.Length);
                slices = twist != 0 ? Math.Max(1, (int)Math.Ceiling(Math.Abs(twist) / 360.0 * Geo.Fragments(maxR))) : 1;
            }
            List<Solid> pieces = new List<Solid>();
            foreach (List<List<Vec2>> g in Groups())
            {
                Solid s = g.Count > 1 && scaleX > 0 && scaleY > 0 ? Hollow(g, z0, z1, twist, slices, scaleX, scaleY) : null;
                if (s == null) s = Swept(g[0], z0, z1, twist, slices, scaleX, scaleY);
                else { pieces.Add(s); continue; }
                if (g.Count > 1)
                {
                    List<Solid> holes = new List<Solid>();
                    for (int i = 1; i < g.Count; i++)
                    {
                        List<Vec2> h = new List<Vec2>(g[i]);
                        holes.Add(Swept(h, z0, z1, twist, slices, scaleX, scaleY, 1e-3));
                    }
                    s = s.Difference(Solid.UnionAll(holes));
                }
                pieces.Add(s);
            }
            return Solid.UnionAll(pieces);
        }

        static Solid Swept(List<Vec2> ring, double z0, double z1, double twist, int slices, double sx, double sy, double extend = 0)
        {
            List<Vec2> r = new List<Vec2>(ring);
            if (SignedArea(r) < 0) r.Reverse();
            int n = r.Count;
            double za = z0 - extend, zb = z1 + extend;
            List<Vec3[]> layers = new List<Vec3[]>();
            for (int s = 0; s <= slices; s++)
            {
                double t = (double)s / slices;
                double ang = -twist * t * Math.PI / 180;
                double kx = 1 + (sx - 1) * t, ky = 1 + (sy - 1) * t;
                double z = s == 0 ? za : s == slices ? zb : z0 + (z1 - z0) * t;
                Vec3[] layer = new Vec3[n];
                double c = Math.Cos(ang), si = Math.Sin(ang);
                for (int i = 0; i < n; i++)
                {
                    double x = r[i].X * kx, y = r[i].Y * ky;
                    layer[i] = new Vec3(x * c - y * si, x * si + y * c, z);
                }
                layers.Add(layer);
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            List<double[]> p2 = new List<double[]>();
            List<int> idx = new List<int>();
            for (int i = 0; i < n; i++) { p2.Add(new[] { r[i].X, r[i].Y }); idx.Add(i); }
            List<int[]> tris = Ears.Triangulate2D(p2, idx);
            Vec3[] bottom = layers[0], top = layers[slices];
            bool topPoint = sx == 0 && sy == 0, bottomPoint = false;
            foreach (int[] t in tris)
            {
                if (!bottomPoint) faces.Add(new List<Vec3> { bottom[t[2]], bottom[t[1]], bottom[t[0]] });
                if (!topPoint) faces.Add(new List<Vec3> { top[t[0]], top[t[1]], top[t[2]] });
            }
            for (int s = 0; s < slices; s++)
            {
                Vec3[] a = layers[s], b = layers[s + 1];
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    if (s + 1 == slices && topPoint) { faces.Add(new List<Vec3> { a[i], a[j], b[0] }); continue; }
                    if (twist == 0)
                    {
                        faces.Add(new List<Vec3> { a[i], a[j], b[j], b[i] });
                        continue;
                    }
                    Vec3 mid = (a[i] + a[j] + b[j] + b[i]) * 0.25;
                    faces.Add(new List<Vec3> { a[i], a[j], mid });
                    faces.Add(new List<Vec3> { a[j], b[j], mid });
                    faces.Add(new List<Vec3> { b[j], b[i], mid });
                    faces.Add(new List<Vec3> { b[i], a[i], mid });
                }
            }
            return Solid.FromFaces(faces, 0);
        }

        public Solid Revolve(double angle = 360, int segments = 0)
        {
            if (IsEmpty) return Solid.Empty;
            double minX = double.MaxValue, maxX = 0;
            foreach (List<Vec2> r in Rings) foreach (Vec2 p in r) { minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); }
            if (minX < -1e-9) throw new ArgumentException("rotate_extrude needs the 2D shape on one side of the Y axis (all x >= 0); move it with translate first");
            if (angle == 0) return Solid.Empty;
            bool full = Math.Abs(angle) >= 360;
            if (Math.Abs(angle) > 360) angle = 360 * Math.Sign(angle);
            int frags = segments > 0 ? Math.Max(segments, 3) : Geo.Fragments(maxX);
            int steps = full ? frags : Math.Max(1, (int)Math.Ceiling(frags * Math.Abs(angle) / 360));
            List<Solid> pieces = new List<Solid>();
            foreach (List<List<Vec2>> g in Groups())
            {
                Solid s = Revolved(g[0], angle, steps, full);
                if (g.Count > 1)
                {
                    List<Solid> holes = new List<Solid>();
                    for (int i = 1; i < g.Count; i++) holes.Add(Revolved(g[i], angle, steps, full));
                    s = s.Difference(Solid.UnionAll(holes));
                }
                pieces.Add(s);
            }
            return Solid.UnionAll(pieces);
        }

        static Solid Revolved(List<Vec2> ring, double angle, int steps, bool full)
        {
            List<Vec2> r = new List<Vec2>(ring);
            if (SignedArea(r) < 0) r.Reverse();
            int n = r.Count;
            int count = full ? steps : steps + 1;
            List<Vec3[]> layers = new List<Vec3[]>();
            for (int s = 0; s < count; s++)
            {
                double a = angle * s / steps * Math.PI / 180;
                double c = Math.Cos(a), si = Math.Sin(a);
                Vec3[] l = new Vec3[n];
                for (int i = 0; i < n; i++) l[i] = new Vec3(r[i].X * c, r[i].X * si, r[i].Y);
                layers.Add(l);
            }
            bool ccw = angle > 0;
            List<List<Vec3>> faces = new List<List<Vec3>>();
            for (int s = 0; s < steps; s++)
            {
                Vec3[] a = layers[s], b = layers[(s + 1) % count];
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    List<Vec3> q = new List<Vec3>();
                    bool ai = r[i].X > 1e-12, aj = r[j].X > 1e-12;
                    q.Add(a[i]);
                    if (aj) { q.Add(a[j]); q.Add(b[j]); } else q.Add(a[j]);
                    if (ai) q.Add(b[i]);
                    if (q.Count < 3) continue;
                    if (ccw) q.Reverse();
                    faces.Add(q);
                }
            }
            if (!full)
            {
                List<double[]> p2 = new List<double[]>();
                List<int> idx = new List<int>();
                for (int i = 0; i < n; i++) { p2.Add(new[] { r[i].X, r[i].Y }); idx.Add(i); }
                Vec3[] first = layers[0], last = layers[count - 1];
                foreach (int[] t in Ears.Triangulate2D(p2, idx))
                {
                    List<Vec3> f0 = new List<Vec3> { first[t[0]], first[t[1]], first[t[2]] };
                    List<Vec3> f1 = new List<Vec3> { last[t[2]], last[t[1]], last[t[0]] };
                    if (!ccw) { f0.Reverse(); f1.Reverse(); }
                    faces.Add(f0);
                    faces.Add(f1);
                }
            }
            return Solid.FromFaces(faces, 0);
        }

        public static Shape2D Project(Solid s, bool cut)
        {
            if (s.IsEmpty) return Empty;
            Box3 b = s.Bounds;
            if (cut)
            {
                if (b.Min.Z > 1e-9 || b.Max.Z < -1e-9) return Empty;
                Vec3 lo = b.Min - new Vec3(1, 1, 1), hi = b.Max + new Vec3(1, 1, 1);
                Solid below = Solid.Cube(hi.X - lo.X, hi.Y - lo.Y, -lo.Z).Translate(lo.X, lo.Y, lo.Z);
                return FromSolidFace(s.Intersection(below), 0, true);
            }
            Mesh m = s.ToMesh();
            List<Solid> tris = new List<Solid>();
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                if (m.Normal(i).Z <= 1e-9) continue;
                int[] t = m.Triangles[i];
                List<Vec2> tri = new List<Vec2>();
                foreach (int q in t) tri.Add(new Vec2(m.Vertices[q].X, m.Vertices[q].Y));
                if (Math.Abs(SignedArea(tri)) < 1e-10) continue;
                tris.Add(Prism(tri, 0, 1));
            }
            return FromSolidFace(Solid.UnionAll(tris), 1, true);
        }

        public static Shape2D Text(string text, double size = 10, string font = null, string halign = "left", string valign = "baseline", double spacing = 1)
        {
            if (string.IsNullOrEmpty(text)) return Empty;
            string family = "Arial";
            FontStyle style = FontStyle.Regular;
            if (!string.IsNullOrEmpty(font))
            {
                string[] parts = font.Split(':');
                if (parts[0].Trim().Length > 0) family = parts[0].Trim();
                for (int i = 1; i < parts.Length; i++)
                {
                    string p = parts[i].ToLowerInvariant();
                    if (p.Contains("bold")) style |= FontStyle.Bold;
                    if (p.Contains("italic") || p.Contains("oblique")) style |= FontStyle.Italic;
                }
            }
            if (family.Equals("Liberation Sans", StringComparison.OrdinalIgnoreCase)) family = "Arial";
            else if (family.Equals("Liberation Serif", StringComparison.OrdinalIgnoreCase)) family = "Times New Roman";
            else if (family.Equals("Liberation Mono", StringComparison.OrdinalIgnoreCase)) family = "Courier New";
            FontFamily ff;
            try { ff = new FontFamily(family); }
            catch (ArgumentException) { ff = FontFamily.GenericSansSerif; }
            if (!ff.IsStyleAvailable(style)) style = FontStyle.Regular;
            double em = 1000;
            double ascent = ff.GetCellAscent(style) * em / ff.GetEmHeight(style);
            List<List<Vec2>> rings = new List<List<Vec2>>();
            double penX = 0;
            using (StringFormat fmt = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                foreach (char ch in text)
                {
                    using (GraphicsPath path = new GraphicsPath(FillMode.Alternate))
                    {
                        path.AddString(ch.ToString(), ff, (int)style, (float)em, new PointF((float)penX, 0), fmt);
                        path.Flatten(null, (float)(em * 0.002));
                        if (path.PointCount > 0)
                        {
                            PointF[] pts = path.PathPoints;
                            byte[] types = path.PathTypes;
                            List<Vec2> cur = null;
                            for (int i = 0; i < pts.Length; i++)
                            {
                                if ((types[i] & 0x7) == 0)
                                {
                                    if (cur != null && cur.Count >= 3) rings.Add(cur);
                                    cur = new List<Vec2>();
                                }
                                if (cur != null) cur.Add(new Vec2(pts[i].X, ascent - pts[i].Y));
                            }
                            if (cur != null && cur.Count >= 3) rings.Add(cur);
                        }
                    }
                    double adv;
                    using (Bitmap bmp = new Bitmap(1, 1))
                    using (Graphics g = Graphics.FromImage(bmp))
                    using (Font f = new Font(ff, (float)em, style, GraphicsUnit.Pixel))
                        adv = g.MeasureString(ch.ToString(), f, PointF.Empty, fmt).Width;
                    if (ch == ' ') adv = Math.Max(adv, em * 0.28);
                    penX += adv * spacing;
                }
            }
            Shape2D shape = FromRings(rings);
            if (shape.IsEmpty) return shape;
            double k = size / ascent;
            Vec2 lo = shape.Min, hi = shape.Max;
            double dx = 0, dy = 0;
            string ha = (halign ?? "left").ToLowerInvariant(), va = (valign ?? "baseline").ToLowerInvariant();
            if (ha == "center") dx = -penX / 2;
            else if (ha == "right") dx = -penX;
            if (va == "top") dy = -hi.Y;
            else if (va == "center") dy = -(lo.Y + hi.Y) / 2;
            else if (va == "bottom") dy = -lo.Y;
            return shape.Transform(Mat4.Scale(k, k, 1) * Mat4.Translate(dx, dy, 0));
        }
    }

    public static class Hull3D
    {
        public static Solid Of(IEnumerable<Vec3> input)
        {
            List<Vec3> all = input as List<Vec3> ?? new List<Vec3>(input);
            if (all.Count < 60) return Made(all);
            Mark key = Mark.Of(200);
            foreach (Vec3 p in all) key.Add(p);
            return ShapeShelf.Take(key, delegate { return Made(all); }, delegate(Solid s) { return s.PolygonCount; }).Bare();
        }

        static Solid Made(List<Vec3> input)
        {
            List<Vec3> pts = Dedupe(input);
            if (pts.Count < 4) return Solid.Empty;
            Vec3 lo = pts[0], hi = pts[0];
            foreach (Vec3 p in pts) { lo = Vec3.Min(lo, p); hi = Vec3.Max(hi, p); }
            double scale = Math.Max((hi - lo).Length, 1e-9);
            double eps = scale * 1e-10;
            int i0 = 0, i1 = 0;
            for (int i = 0; i < pts.Count; i++) { if (pts[i].X < pts[i0].X) i0 = i; if (pts[i].X > pts[i1].X) i1 = i; }
            if (i0 == i1) { for (int i = 0; i < pts.Count; i++) if ((pts[i] - pts[i0]).Length > (pts[i1] - pts[i0]).Length) i1 = i; }
            Vec3 a = pts[i0], b = pts[i1];
            int i2 = -1;
            double best = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                double d = (pts[i] - a).Cross(b - a).Length;
                if (d > best) { best = d; i2 = i; }
            }
            if (i2 < 0 || best <= eps * scale) return Solid.Empty;
            Vec3 n = (b - a).Cross(pts[i2] - a);
            int i3 = -1;
            best = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                double d = Math.Abs(n.Dot(pts[i] - a));
                if (d > best) { best = d; i3 = i; }
            }
            if (i3 < 0 || best <= eps * n.Length) return Solid.Empty;
            List<int[]> faces = new List<int[]>();
            if (n.Dot(pts[i3] - a) > 0)
            {
                faces.Add(new[] { i0, i2, i1 });
                faces.Add(new[] { i0, i1, i3 });
                faces.Add(new[] { i1, i2, i3 });
                faces.Add(new[] { i2, i0, i3 });
            }
            else
            {
                faces.Add(new[] { i0, i1, i2 });
                faces.Add(new[] { i0, i3, i1 });
                faces.Add(new[] { i1, i3, i2 });
                faces.Add(new[] { i2, i3, i0 });
            }
            List<bool> alive = new List<bool> { true, true, true, true };
            List<Vec3> fn = new List<Vec3>();
            List<double> fw = new List<double>();
            for (int f = 0; f < 4; f++) AddPlane(pts, faces[f], fn, fw);
            Dictionary<long, int> edgeFace = new Dictionary<long, int>(LongKeys.Mixed);
            for (int f = 0; f < 4; f++) MapEdges(faces[f], f, edgeFace);
            List<int>[] outside = new List<int>[4];
            for (int f = 0; f < 4; f++) outside[f] = new List<int>();
            List<List<int>> outs = new List<List<int>>(outside);
            for (int i = 0; i < pts.Count; i++)
            {
                if (i == i0 || i == i1 || i == i2 || i == i3) continue;
                double bestD = eps;
                int bf = -1;
                for (int f = 0; f < 4; f++)
                {
                    double d = fn[f].Dot(pts[i]) - fw[f];
                    if (d > bestD) { bestD = d; bf = f; }
                }
                if (bf >= 0) outs[bf].Add(i);
            }
            int guard = pts.Count * 8 + 100, next = 0;
            while (guard-- > 0)
            {
                while (next < faces.Count && (!alive[next] || outs[next].Count == 0)) next++;
                if (next >= faces.Count) break;
                int face = next;
                int eye = -1;
                double far = -1;
                foreach (int p in outs[face])
                {
                    double d = fn[face].Dot(pts[p]) - fw[face];
                    if (d > far) { far = d; eye = p; }
                }
                Vec3 e = pts[eye];
                List<int> visible = new List<int>();
                HashSet<int> vis = new HashSet<int>();
                Stack<int> st = new Stack<int>();
                st.Push(face);
                vis.Add(face);
                while (st.Count > 0)
                {
                    int f = st.Pop();
                    visible.Add(f);
                    int[] t = faces[f];
                    for (int k = 0; k < 3; k++)
                    {
                        int nb;
                        if (!edgeFace.TryGetValue(((long)t[(k + 1) % 3] << 32) | (uint)t[k], out nb)) continue;
                        if (vis.Contains(nb) || !alive[nb]) continue;
                        if (fn[nb].Dot(e) - fw[nb] > eps) { vis.Add(nb); st.Push(nb); }
                    }
                }
                List<int[]> horizon = new List<int[]>();
                foreach (int f in visible)
                {
                    int[] t = faces[f];
                    for (int k = 0; k < 3; k++)
                    {
                        int nb;
                        bool has = edgeFace.TryGetValue(((long)t[(k + 1) % 3] << 32) | (uint)t[k], out nb);
                        if (!has || !vis.Contains(nb)) horizon.Add(new[] { t[k], t[(k + 1) % 3] });
                    }
                }
                List<int> orphans = new List<int>();
                foreach (int f in visible)
                {
                    alive[f] = false;
                    int[] t = faces[f];
                    for (int k = 0; k < 3; k++)
                    {
                        long key = ((long)t[k] << 32) | (uint)t[(k + 1) % 3];
                        int owner;
                        if (edgeFace.TryGetValue(key, out owner) && owner == f) edgeFace.Remove(key);
                    }
                    foreach (int p in outs[f]) if (p != eye) orphans.Add(p);
                    outs[f] = new List<int>();
                }
                List<int> made = new List<int>();
                foreach (int[] h in horizon)
                {
                    int[] t = { h[0], h[1], eye };
                    int id = faces.Count;
                    faces.Add(t);
                    alive.Add(true);
                    outs.Add(new List<int>());
                    AddPlane(pts, t, fn, fw);
                    MapEdges(t, id, edgeFace);
                    made.Add(id);
                }
                foreach (int p in orphans)
                {
                    double bestD = eps;
                    int bf = -1;
                    foreach (int f in made)
                    {
                        double d = fn[f].Dot(pts[p]) - fw[f];
                        if (d > bestD) { bestD = d; bf = f; }
                    }
                    if (bf >= 0) outs[bf].Add(p);
                }
            }
            Mesh m = new Mesh();
            m.Vertices = pts;
            for (int f = 0; f < faces.Count; f++)
            {
                if (!alive[f]) continue;
                m.Triangles.Add(faces[f]);
                m.Colors.Add(0);
            }
            return Solid.FromMesh(m);
        }

        static void AddPlane(List<Vec3> pts, int[] t, List<Vec3> fn, List<double> fw)
        {
            Vec3 n = (pts[t[1]] - pts[t[0]]).Cross(pts[t[2]] - pts[t[0]]).Normalized;
            fn.Add(n);
            fw.Add(n.Dot(pts[t[0]]));
        }

        static void MapEdges(int[] t, int f, Dictionary<long, int> edgeFace)
        {
            for (int k = 0; k < 3; k++) edgeFace[((long)t[k] << 32) | (uint)t[(k + 1) % 3]] = f;
        }

        static List<Vec3> Dedupe(IEnumerable<Vec3> input)
        {
            List<Vec3> r = new List<Vec3>();
            HashSet<Mark> seen = new HashSet<Mark>();
            foreach (Vec3 p in input)
            {
                Mark k = Mark.Of(3);
                k.Add(Math.Round(p.X, 7));
                k.Add(Math.Round(p.Y, 7));
                k.Add(Math.Round(p.Z, 7));
                if (seen.Add(k)) r.Add(p);
            }
            return r;
        }

        public static Solid Of(params Solid[] solids)
        {
            List<Vec3> pts = new List<Vec3>();
            foreach (Solid s in solids) if (s != null) foreach (List<Vec3> f in s.Faces()) pts.AddRange(f);
            return Of(pts);
        }

        public static bool IsConvex(Solid s)
        {
            if (s.IsEmpty) return false;
            HashSet<string> seen = new HashSet<string>();
            List<Vec3> pts = new List<Vec3>();
            foreach (List<Vec3> f in s.Faces()) foreach (Vec3 p in f) if (seen.Add(Math.Round(p.X, 6) + "," + Math.Round(p.Y, 6) + "," + Math.Round(p.Z, 6))) pts.Add(p);
            foreach (CsgPolygon p in s.Polys)
                foreach (Vec3 v in pts)
                    if (p.P.N.Dot(v) - p.P.W > 1e-6) return false;
            return true;
        }

        static Solid SweepRound(Solid a, List<Vec3> round)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (List<Vec3> f in a.Faces()) foreach (Vec3 p in f) { lo = Math.Min(lo, p.Z); hi = Math.Max(hi, p.Z); }
            if (hi - lo < 1e-6) return null;
            List<Shape2D> tops = new List<Shape2D>();
            foreach (CsgPolygon p in a.Polys)
            {
                bool top = p.P.N.Z > 0.999999, flat = Math.Abs(p.P.N.Z) > 0.999999;
                if (!flat && Math.Abs(p.P.N.Z) > 1e-6) return null;
                List<Vec2> ring = new List<Vec2>();
                foreach (Vec3 v in p.V)
                {
                    if (Math.Abs(v.Z - lo) > 1e-6 && Math.Abs(v.Z - hi) > 1e-6) return null;
                    if (flat && Math.Abs(v.Z - (top ? hi : lo)) > 1e-6) return null;
                    ring.Add(new Vec2(v.X, v.Y));
                }
                if (top) tops.Add(Shape2D.Polygon(ring));
            }
            if (tops.Count == 0) return null;
            double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue;
            foreach (Vec3 v in round) { x0 = Math.Min(x0, v.X); x1 = Math.Max(x1, v.X); y0 = Math.Min(y0, v.Y); y1 = Math.Max(y1, v.Y); }
            double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
            SortedDictionary<double, List<double>> at = new SortedDictionary<double, List<double>>();
            foreach (Vec3 v in round)
            {
                double z = Math.Round(v.Z, 6);
                List<double> l;
                if (!at.TryGetValue(z, out l)) at[z] = l = new List<double>();
                l.Add(Math.Sqrt((v.X - cx) * (v.X - cx) + (v.Y - cy) * (v.Y - cy)));
            }
            List<double[]> rings = new List<double[]>();
            int most = 0;
            double wide = 0;
            foreach (KeyValuePair<double, List<double>> kv in at)
            {
                double least = double.MaxValue, far = 0;
                foreach (double r in kv.Value) { least = Math.Min(least, r); far = Math.Max(far, r); }
                if (far - least > 1e-3 * Math.Max(1, far) || (far > 1e-6 && kv.Value.Count < 8)) return null;
                rings.Add(new[] { kv.Key, far });
                most = Math.Max(most, kv.Value.Count);
                wide = Math.Max(wide, far);
            }
            if (wide < 1e-6) return null;
            int first = 0, last = rings.Count - 1;
            while (rings[first][1] < wide - 1e-6) first++;
            while (rings[last][1] < wide - 1e-6) last--;
            List<double[]> levels = new List<double[]>();
            for (int i = 0; i <= first; i++) levels.Add(new[] { lo + rings[i][0], -rings[i][1] });
            for (int i = last; i < rings.Count; i++) levels.Add(new[] { hi + rings[i][0], -rings[i][1] });
            Solid s = RoundShapes.Loft(Shape2D.UnionAll(tops), levels, most);
            return s == null ? null : s.Translate(new Vec3(cx, cy, 0));
        }

        public static Solid Minkowski(Solid a, Solid b)
        {
            if (a.IsEmpty) return b;
            if (b.IsEmpty) return a;
            bool ca = IsConvex(a), cb = IsConvex(b);
            if (!cb && ca) { Solid t = a; a = b; b = t; bool x = ca; ca = cb; cb = x; }
            if (!cb) throw new ArgumentException("minkowski needs at least one convex shape (like a sphere, cube or cylinder); for rounding a complex shape, use hull or offset on the 2D outline instead");
            List<Vec3> bv = new List<Vec3>();
            HashSet<string> seen = new HashSet<string>();
            foreach (List<Vec3> f in b.Faces()) foreach (Vec3 p in f) if (seen.Add(Math.Round(p.X, 7) + "," + Math.Round(p.Y, 7) + "," + Math.Round(p.Z, 7))) bv.Add(p);
            if (ca)
            {
                List<Vec3> sums = new List<Vec3>();
                seen.Clear();
                List<Vec3> av = new List<Vec3>();
                foreach (List<Vec3> f in a.Faces()) foreach (Vec3 p in f) if (seen.Add(Math.Round(p.X, 7) + "," + Math.Round(p.Y, 7) + "," + Math.Round(p.Z, 7))) av.Add(p);
                foreach (Vec3 p in av) foreach (Vec3 q in bv) sums.Add(p + q);
                return Of(sums);
            }
            Solid swept = SweepRound(a, bv);
            if (swept != null) return swept;
            Vec3 c = bv[0];
            List<Solid> parts = new List<Solid> { a.Translate(c) };
            foreach (List<Vec3> f in a.Faces())
            {
                List<Vec3> sums = new List<Vec3>(f.Count * bv.Count);
                foreach (Vec3 p in f) foreach (Vec3 q in bv) sums.Add(p + q);
                Solid h = Of(sums);
                if (!h.IsEmpty) parts.Add(h);
            }
            return Solid.UnionAll(parts);
        }
    }
}
