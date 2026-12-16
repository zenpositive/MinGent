using System;
using System.Collections.Generic;
using System.Text;

namespace MinGent.Workspace
{
    static class RoundShapes
    {
        public static int Quarter(int frags) { return Math.Max(2, (frags + 3) / 4); }

        static Vec2 P(double x, double y) { return new Vec2(x, y); }

        public static List<Vec2> Rect(double hx, double hy, double[] corner, bool chamfer, int quarter)
        {
            List<Vec2> p = new List<Vec2>();
            double[][] cs = { new double[] { 1, 1, 0 }, new double[] { -1, 1, 90 }, new double[] { -1, -1, 180 }, new double[] { 1, -1, 270 } };
            for (int k = 0; k < 4; k++)
            {
                double r = Math.Max(0, Math.Min(corner[k], Math.Min(hx, hy)));
                double[] c = cs[k];
                if (r <= 1e-9) { p.Add(P(c[0] * hx, c[1] * hy)); continue; }
                double cx = c[0] * (hx - r), cy = c[1] * (hy - r);
                int n = chamfer ? 1 : quarter;
                for (int i = 0; i <= n; i++)
                {
                    double a = (c[2] + 90.0 * i / n) * Math.PI / 180;
                    p.Add(P(cx + r * Math.Cos(a), cy + r * Math.Sin(a)));
                }
            }
            return p;
        }

        static List<Vec2> Rect(double hx, double hy, double corner, bool chamfer, int quarter)
        {
            return Rect(hx, hy, new[] { corner, corner, corner, corner }, chamfer, quarter);
        }

        public static Solid Cuboid(double sx, double sy, double sz, double rounding, double chamfer, bool top, bool bottom, bool vertical, int frags)
        {
            double hx = sx / 2, hy = sy / 2, hz = sz / 2;
            double lim = Math.Min(Math.Min(hx, hy), hz) - 1e-6;
            bool round = rounding > 0;
            double e = Math.Max(0, Math.Min(round ? rounding : chamfer, lim));
            if (e <= 0 || !(top || bottom || vertical)) return Solid.Cube(sx, sy, sz, true);
            int q = Quarter(frags);
            List<double[]> levels = new List<double[]>();
            if (bottom)
            {
                if (round) for (int i = q; i >= 0; i--) { double t = Math.PI / 2 * i / q; levels.Add(new[] { -hz + e - e * Math.Sin(t), e * (1 - Math.Cos(t)) }); }
                else { levels.Add(new[] { -hz, e }); levels.Add(new[] { -hz + e, 0.0 }); }
            }
            else levels.Add(new[] { -hz, 0.0 });
            if (top)
            {
                if (round) for (int i = 0; i <= q; i++) { double t = Math.PI / 2 * i / q; levels.Add(new[] { hz - e + e * Math.Sin(t), e * (1 - Math.Cos(t)) }); }
                else { levels.Add(new[] { hz - e, 0.0 }); levels.Add(new[] { hz, e }); }
            }
            else levels.Add(new[] { hz, 0.0 });
            List<Vec3> pts = new List<Vec3>();
            foreach (double[] l in levels)
            {
                double inset = l[1];
                double corner = vertical ? Math.Max(0, e - inset) : 0;
                foreach (Vec2 v in Rect(hx - inset, hy - inset, corner, !round, q)) pts.Add(new Vec3(v.X, v.Y, l[0]));
            }
            return Hull3D.Of(pts);
        }

        public static Solid Prismoid(double x1, double y1, double x2, double y2, double h, double sx, double sy, double rounding, bool chamfer, int frags)
        {
            int q = Quarter(frags);
            List<Vec3> pts = new List<Vec3>();
            foreach (Vec2 v in Rect(x1 / 2, y1 / 2, rounding, chamfer, q)) pts.Add(new Vec3(v.X, v.Y, -h / 2));
            if (x2 <= 1e-9 && y2 <= 1e-9) pts.Add(new Vec3(sx, sy, h / 2));
            else foreach (Vec2 v in Rect(Math.Max(x2, 1e-6) / 2, Math.Max(y2, 1e-6) / 2, Math.Min(rounding, Math.Min(x2, y2) / 2), chamfer, q)) pts.Add(new Vec3(v.X + sx, v.Y + sy, h / 2));
            return Hull3D.Of(pts);
        }

        public static Solid Cyl(double h, double r1, double r2, double round1, double round2, double ch1, double ch2, int frags)
        {
            int q = Quarter(frags);
            Vec2 b0 = P(0, -h / 2), b1 = P(r1, -h / 2), t1 = P(r2, h / 2), t0 = P(0, h / 2);
            List<Vec2> prof = new List<Vec2>();
            prof.Add(b0);
            if (r1 > 1e-9) prof.AddRange(Corner(b0, b1, t1, round1, ch1, q)); else prof.Add(b1);
            if (r2 > 1e-9) prof.AddRange(Corner(b1, t1, t0, round2, ch2, q)); else prof.Add(t1);
            prof.Add(t0);
            List<Vec2> clean = new List<Vec2>();
            foreach (Vec2 v in prof)
                if (clean.Count == 0 || Math.Abs(clean[clean.Count - 1].X - v.X) + Math.Abs(clean[clean.Count - 1].Y - v.Y) > 1e-9) clean.Add(v);
            return Shape2D.Polygon(clean).Revolve(360, frags);
        }

        static double Len(double x, double y) { return Math.Sqrt(x * x + y * y); }

        public static List<Vec2> Corner(Vec2 a, Vec2 p, Vec2 b, double r, double c, int q)
        {
            List<Vec2> res = new List<Vec2>();
            double la = Len(a.X - p.X, a.Y - p.Y), lb = Len(b.X - p.X, b.Y - p.Y);
            if (la < 1e-12 || lb < 1e-12) { res.Add(p); return res; }
            double ux = (a.X - p.X) / la, uy = (a.Y - p.Y) / la, wx = (b.X - p.X) / lb, wy = (b.Y - p.Y) / lb;
            double ang = Math.Acos(Math.Max(-1, Math.Min(1, ux * wx + uy * wy)));
            if (r > 0 && ang > 1e-3 && ang < Math.PI - 1e-3)
            {
                double t = Math.Min(r / Math.Tan(ang / 2), Math.Min(la, lb) * 0.999);
                double rr = t * Math.Tan(ang / 2);
                double bx = ux + wx, by = uy + wy, bl = Len(bx, by);
                bx /= bl; by /= bl;
                double d = rr / Math.Sin(ang / 2);
                double cx = p.X + bx * d, cy = p.Y + by * d;
                double pax = p.X + ux * t, pay = p.Y + uy * t, pbx = p.X + wx * t, pby = p.Y + wy * t;
                double a0 = Math.Atan2(pay - cy, pax - cx), a1 = Math.Atan2(pby - cy, pbx - cx);
                double sweep = a1 - a0;
                while (sweep > Math.PI) sweep -= 2 * Math.PI;
                while (sweep < -Math.PI) sweep += 2 * Math.PI;
                int n = Math.Max(2, (int)Math.Ceiling(q * Math.Abs(sweep) / (Math.PI / 2)));
                for (int i = 0; i <= n; i++)
                {
                    double an = a0 + sweep * i / n;
                    res.Add(P(cx + rr * Math.Cos(an), cy + rr * Math.Sin(an)));
                }
                return res;
            }
            if (c > 0)
            {
                double t = Math.Min(c, Math.Min(la, lb) * 0.999);
                res.Add(P(p.X + ux * t, p.Y + uy * t));
                res.Add(P(p.X + wx * t, p.Y + wy * t));
                return res;
            }
            res.Add(p);
            return res;
        }

        public static List<Vec2> RoundPath(List<Vec2> path, double r, double c, int q)
        {
            List<Vec2> res = new List<Vec2>();
            int n = path.Count;
            for (int i = 0; i < n; i++) res.AddRange(Corner(path[(i + n - 1) % n], path[i], path[(i + 1) % n], r, c, q));
            return res;
        }

        public static Shape2D Round2D(Shape2D s, double outer, double inner, int frags)
        {
            if (outer > 0) s = s.OffsetDelta(-outer).Offset(outer, frags);
            if (inner > 0) s = s.OffsetDelta(inner).Offset(-inner, frags);
            return s;
        }

        public sealed class Edge
        {
            public string Kind = "";
            public double Size, Width;
            public static Edge None { get { return new Edge(); } }
        }

        static List<double[]> Profile(Edge e, int frags)
        {
            List<double[]> p = new List<double[]>();
            if (e == null || e.Kind == "" || e.Size == 0) return p;
            if (e.Kind == "chamfer")
            {
                double hgt = Math.Abs(e.Size), w = e.Width == 0 ? e.Size : e.Width;
                p.Add(new[] { hgt, 0.0 });
                p.Add(new[] { 0.0, w });
                return p;
            }
            double r = e.Size;
            int q = Quarter(Geo.Fragments(Math.Abs(r)) > frags && frags > 0 ? frags : Geo.Fragments(Math.Abs(r)));
            for (int i = 0; i <= q; i++)
            {
                double t = Math.PI / 2 * i / q;
                p.Add(new[] { Math.Abs(r) * (1 - Math.Sin(t)), r * (1 - Math.Cos(t)) });
            }
            return p;
        }

        public static Solid OffsetSweep(Shape2D shape, double height, Edge bottom, Edge top, int frags)
        {
            if (shape == null || shape.IsEmpty || height <= 0) return Solid.Empty;
            List<double[]> lb = Profile(bottom, frags), lt = Profile(top, frags);
            double hb = lb.Count > 0 ? lb[0][0] : 0, ht = lt.Count > 0 ? lt[0][0] : 0;
            if (hb + ht > height)
            {
                double k = height / (hb + ht) * 0.999;
                foreach (double[] l in lb) { l[0] *= k; l[1] *= k; }
                foreach (double[] l in lt) { l[0] *= k; l[1] *= k; }
            }
            List<double[]> levels = new List<double[]>();
            if (lb.Count == 0) levels.Add(new[] { 0.0, 0.0 });
            else for (int i = lb.Count - 1; i >= 0; i--) levels.Add(new[] { lb[i][0], lb[i][1] });
            if (lt.Count == 0) levels.Add(new[] { height, 0.0 });
            else foreach (double[] l in lt) levels.Add(new[] { height - l[0], l[1] });
            for (int i = levels.Count - 1; i > 0; i--)
                if (Math.Abs(levels[i][0] - levels[i - 1][0]) < 1e-9 && Math.Abs(levels[i][1] - levels[i - 1][1]) < 1e-9) levels.RemoveAt(i);
            List<Solid> parts = new List<Solid>();
            foreach (List<List<Vec2>> g in shape.Groups())
            {
                Solid outer = Lofted(g[0], levels, false, frags);
                if (outer == null) return Staircase(shape, levels, frags);
                if (g.Count > 1)
                {
                    List<Solid> holes = new List<Solid>();
                    for (int i = 1; i < g.Count; i++)
                    {
                        Solid h = Lofted(g[i], levels, true, frags);
                        if (h == null) return Staircase(shape, levels, frags);
                        holes.Add(h);
                    }
                    outer = outer.Difference(Solid.UnionAll(holes));
                }
                parts.Add(outer);
            }
            return Solid.UnionAll(parts);
        }

        static Solid Staircase(Shape2D shape, List<double[]> levels, int frags)
        {
            List<Solid> slabs = new List<Solid>();
            for (int i = 0; i + 1 < levels.Count; i++)
            {
                double inset = Math.Max(levels[i][1], levels[i + 1][1]);
                if (levels[i + 1][1] < 0 || levels[i][1] < 0) inset = Math.Min(levels[i][1], levels[i + 1][1]);
                Shape2D s = Math.Abs(inset) < 1e-9 ? shape : shape.Offset(-inset, frags);
                if (s.IsEmpty) continue;
                double z0 = levels[i][0], z1 = levels[i + 1][0];
                if (z1 - z0 < 1e-6) continue;
                slabs.Add(s.Extrude(z1 - z0).Translate(0, 0, z0));
            }
            return Solid.UnionAll(slabs);
        }

        static double Perimeter(List<Vec2> r)
        {
            double p = 0;
            for (int i = 0; i < r.Count; i++) { Vec2 a = r[i], b = r[(i + 1) % r.Count]; p += Len(b.X - a.X, b.Y - a.Y); }
            return p;
        }

        static List<Vec2> Subdivide(List<Vec2> ring, double step)
        {
            List<Vec2> res = new List<Vec2>();
            for (int i = 0; i < ring.Count; i++)
            {
                Vec2 a = ring[i], b = ring[(i + 1) % ring.Count];
                int k = Math.Max(1, (int)Math.Ceiling(Len(b.X - a.X, b.Y - a.Y) / step));
                for (int j = 0; j < k; j++) res.Add(P(a.X + (b.X - a.X) * j / k, a.Y + (b.Y - a.Y) * j / k));
            }
            return res;
        }

        static List<Vec2> Resample(List<Vec2> ring, int n, double cx, double cy, double dir)
        {
            double per = Perimeter(ring);
            List<Vec2> res = new List<Vec2>(n);
            int seg = 0;
            double segStart = 0;
            for (int k = 0; k < n; k++)
            {
                double at = per * k / n;
                while (true)
                {
                    Vec2 a = ring[seg % ring.Count], b = ring[(seg + 1) % ring.Count];
                    double l = Len(b.X - a.X, b.Y - a.Y);
                    if (segStart + l >= at || seg >= ring.Count - 1)
                    {
                        double t = l < 1e-12 ? 0 : Math.Max(0, Math.Min(1, (at - segStart) / l));
                        res.Add(P(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
                        break;
                    }
                    segStart += l;
                    seg++;
                }
            }
            int best = 0;
            double bestD = double.MaxValue;
            for (int k = 0; k < n; k++)
            {
                double ang = Math.Atan2(res[k].Y - cy, res[k].X - cx);
                double d = Math.Abs(Math.IEEERemainder(ang - dir, 2 * Math.PI));
                if (d < bestD) { bestD = d; best = k; }
            }
            List<Vec2> rot = new List<Vec2>(n);
            for (int k = 0; k < n; k++) rot.Add(res[(k + best) % n]);
            return rot;
        }

        static List<Vec2> Project(List<Vec2> from, List<Vec2> onto)
        {
            int m = onto.Count;
            double[] pos = new double[from.Count];
            for (int i = 0; i < from.Count; i++)
            {
                Vec2 p = from[i];
                double best = double.MaxValue, at = 0;
                for (int k = 0; k < m; k++)
                {
                    Vec2 a = onto[k], b = onto[(k + 1) % m];
                    double dx = b.X - a.X, dy = b.Y - a.Y, ll = dx * dx + dy * dy;
                    double t = ll < 1e-18 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / ll));
                    double qx = a.X + dx * t, qy = a.Y + dy * t;
                    double d = (qx - p.X) * (qx - p.X) + (qy - p.Y) * (qy - p.Y);
                    if (d < best) { best = d; at = k + t; }
                }
                pos[i] = at;
            }
            for (int i = 1; i < pos.Length; i++)
            {
                while (pos[i] < pos[i - 1] - m / 2.0) pos[i] += m;
                if (pos[i] < pos[i - 1]) pos[i] = pos[i - 1];
            }
            double limit = pos[0] + m;
            List<Vec2> res = new List<Vec2>(from.Count);
            for (int i = 0; i < pos.Length; i++)
            {
                double q = Math.Min(pos[i], limit - 1e-9);
                double w = q % m;
                if (w < 0) w += m;
                int k = (int)Math.Floor(w);
                double t = w - k;
                Vec2 a = onto[k % m], b = onto[(k + 1) % m];
                res.Add(P(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
            }
            return res;
        }

        static bool Same(Vec3 a, Vec3 b) { return Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9 && Math.Abs(a.Z - b.Z) < 1e-9; }

        static void Cap(List<List<Vec3>> faces, List<Vec2> ring, double z, bool up)
        {
            List<Vec2> pts = new List<Vec2>();
            foreach (Vec2 v in ring)
                if (pts.Count == 0 || Math.Abs(pts[pts.Count - 1].X - v.X) + Math.Abs(pts[pts.Count - 1].Y - v.Y) > 1e-9) pts.Add(v);
            while (pts.Count > 1 && Math.Abs(pts[0].X - pts[pts.Count - 1].X) + Math.Abs(pts[0].Y - pts[pts.Count - 1].Y) <= 1e-9) pts.RemoveAt(pts.Count - 1);
            List<double[]> p2 = new List<double[]>();
            List<int> idx = new List<int>();
            for (int i = 0; i < pts.Count; i++) { p2.Add(new[] { pts[i].X, pts[i].Y }); idx.Add(i); }
            foreach (int[] t in Ears.Triangulate2D(p2, idx))
            {
                Vec3 a = new Vec3(pts[t[0]].X, pts[t[0]].Y, z), b = new Vec3(pts[t[1]].X, pts[t[1]].Y, z), c = new Vec3(pts[t[2]].X, pts[t[2]].Y, z);
                faces.Add(up ? new List<Vec3> { a, b, c } : new List<Vec3> { c, b, a });
            }
        }

        static Solid Lofted(List<Vec2> ring, List<double[]> levels, bool hole, int frags)
        {
            List<Vec2> baseRing = new List<Vec2>(ring);
            if (Shape2D.SignedArea(baseRing) < 0) baseRing.Reverse();
            Shape2D one = Shape2D.Polygon(baseRing);
            double cx = 0, cy = 0;
            foreach (Vec2 v in baseRing) { cx += v.X; cy += v.Y; }
            cx /= baseRing.Count;
            cy /= baseRing.Count;
            double dir = Math.Atan2(baseRing[0].Y - cy, baseRing[0].X - cx);
            List<Vec2> samples = Subdivide(baseRing, Math.Max(0.6, Perimeter(baseRing) / 1500));
            int n = samples.Count;
            List<List<Vec2>> rings = new List<List<Vec2>>();
            foreach (double[] l in levels)
            {
                double inset = hole ? -l[1] : l[1];
                if (Math.Abs(inset) < 1e-9) { rings.Add(samples); continue; }
                Shape2D s = one.Offset(-inset, frags);
                if (s.Rings.Count != 1) return null;
                List<Vec2> r = new List<Vec2>(s.Rings[0]);
                if (Shape2D.SignedArea(r) < 0) r.Reverse();
                rings.Add(Project(samples, r));
            }
            double grow = hole ? 1e-3 : 0;
            List<List<Vec3>> faces = new List<List<Vec3>>();
            List<double[]> p2 = new List<double[]>();
            List<int> idx = new List<int>();
            List<Vec2> first = rings[0], last = rings[rings.Count - 1];
            double z0 = levels[0][0] - grow, z1 = levels[levels.Count - 1][0] + grow;
            Cap(faces, first, z0, false);
            Cap(faces, last, z1, true);
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                double za = k == 0 ? z0 : levels[k][0], zb = k + 1 == rings.Count - 1 ? z1 : levels[k + 1][0];
                List<Vec2> a = rings[k], b = rings[k + 1];
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Vec3 a0 = new Vec3(a[i].X, a[i].Y, za), a1 = new Vec3(a[j].X, a[j].Y, za), b0 = new Vec3(b[i].X, b[i].Y, zb), b1 = new Vec3(b[j].X, b[j].Y, zb);
                    if (!Same(a0, a1) && !Same(a1, b1)) faces.Add(new List<Vec3> { a0, a1, b1 });
                    if (!Same(a0, b0) && !Same(b0, b1)) faces.Add(new List<Vec3> { a0, b1, b0 });
                }
            }
            return Solid.FromFaces(faces, 0);
        }
    }

    static class Masks
    {
        static Vec2 P(double x, double y) { return new Vec2(x, y); }

        public static Solid Edge(double l, double r1, double r2, double excess, int frags)
        {
            if (l <= 0 || r1 <= 0) return Solid.Empty;
            int q = RoundShapes.Quarter(frags);
            List<Vec2> p = new List<Vec2> { P(-excess, -excess), P(r1, -excess) };
            for (int i = 0; i <= q; i++)
            {
                double t = 1.5 * Math.PI - 0.5 * Math.PI * i / q;
                p.Add(P(r1 + r1 * Math.Cos(t), r1 + r1 * Math.Sin(t)));
            }
            p.Add(P(-excess, r1));
            double k = r2 > 0 ? r2 / r1 : 1;
            return Shape2D.Polygon(p).Extrude(l, true, 0, 1, k, k);
        }

        public static Solid ChamferEdge(double l, double c)
        {
            if (l <= 0 || c <= 0) return Solid.Empty;
            return Shape2D.Polygon(new List<Vec2> { P(c, 0), P(0, c), P(-c, 0), P(0, -c) }).Extrude(l, true);
        }

        public static Solid Corner(double r, double excess, int frags)
        {
            if (r <= 0) return Solid.Empty;
            Solid box = Solid.Cube(r + excess, r + excess, r + excess).Translate(-excess, -excess, -excess);
            return box.Difference(Solid.Sphere(r, frags).Translate(r, r, r));
        }

        public static Solid ChamferCorner(double c)
        {
            if (c <= 0) return Solid.Empty;
            return Hull3D.Of(new List<Vec3> { new Vec3(c, 0, 0), new Vec3(-c, 0, 0), new Vec3(0, c, 0), new Vec3(0, -c, 0), new Vec3(0, 0, c), new Vec3(0, 0, -c) });
        }

        public static Solid CylinderEnd(double r, double rounding, double excess, bool hole, int frags)
        {
            if (r <= 0 || rounding <= 0) return Solid.Empty;
            int q = RoundShapes.Quarter(frags);
            List<Vec2> p = new List<Vec2>();
            if (!hole)
            {
                double cx = r - rounding, cy = -rounding;
                p.Add(P(r + excess, -rounding));
                p.Add(P(r + excess, excess));
                p.Add(P(Math.Max(0, cx), excess));
                for (int i = 0; i <= q; i++)
                {
                    double t = 0.5 * Math.PI - 0.5 * Math.PI * i / q;
                    p.Add(P(cx + rounding * Math.Cos(t), cy + rounding * Math.Sin(t)));
                }
            }
            else
            {
                double cx = r + rounding, cy = -rounding;
                p.Add(P(Math.Max(0, r - excess), -rounding));
                for (int i = 0; i <= q; i++)
                {
                    double t = Math.PI - 0.5 * Math.PI * i / q;
                    p.Add(P(cx + rounding * Math.Cos(t), cy + rounding * Math.Sin(t)));
                }
                p.Add(P(cx, excess));
                p.Add(P(Math.Max(0, r - excess), excess));
            }
            return Shape2D.Polygon(p).Revolve(360, frags);
        }
    }

    static class PartReport
    {
        sealed class Piece
        {
            public string Name;
            public List<Vec3> Points = new List<Vec3>();
            public List<Vec3[]> Tris = new List<Vec3[]>();
            public Vec3 Min = new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), Max = new Vec3(double.MinValue, double.MinValue, double.MinValue);
        }

        public static string Of(Solid solid, List<string> names)
        {
            if (solid == null || names == null || names.Count == 0) return null;
            Piece[] pieces = new Piece[names.Count];
            foreach (CsgPolygon p in solid.Polys)
            {
                if (p.Part <= 0 || p.Part > names.Count) continue;
                Piece pc = pieces[p.Part - 1];
                if (pc == null) pieces[p.Part - 1] = pc = new Piece { Name = names[p.Part - 1] };
                foreach (Vec3 v in p.V)
                {
                    pc.Points.Add(v);
                    pc.Min = Vec3.Min(pc.Min, v);
                    pc.Max = Vec3.Max(pc.Max, v);
                }
                for (int i = 1; i + 1 < p.V.Count; i++) pc.Tris.Add(new[] { p.V[0], p.V[i], p.V[i + 1] });
            }
            StringBuilder sb = new StringBuilder("Parts (what is left of each in the finished model):\n");
            List<Piece> found = new List<Piece>();
            for (int i = 0; i < pieces.Length; i++)
            {
                Piece pc = pieces[i];
                if (pc == null) { sb.Append("- ").Append(names[i]).Append(": nothing left of it in the model (cut away or hidden inside another part)\n"); continue; }
                found.Add(pc);
                Vec3 sz = pc.Max - pc.Min;
                sb.Append("- ").Append(pc.Name).Append(": ").Append(ModelCheck.Mm(sz.X)).Append(" x ").Append(ModelCheck.Mm(sz.Y)).Append(" x ").Append(ModelCheck.Mm(sz.Z))
                  .Append(" mm, x ").Append(ModelCheck.Mm(pc.Min.X)).Append(" to ").Append(ModelCheck.Mm(pc.Max.X))
                  .Append(", y ").Append(ModelCheck.Mm(pc.Min.Y)).Append(" to ").Append(ModelCheck.Mm(pc.Max.Y))
                  .Append(", z ").Append(ModelCheck.Mm(pc.Min.Z)).Append(" to ").Append(ModelCheck.Mm(pc.Max.Z)).Append("\n");
            }
            List<KeyValuePair<double, string>> gaps = new List<KeyValuePair<double, string>>();
            const double far = 10;
            for (int i = 0; i < found.Count; i++)
                for (int j = i + 1; j < found.Count; j++)
                {
                    Piece a = found[i], b = found[j];
                    if (BoxGap(a, b) > far) continue;
                    double d = Math.Min(Dist(a, b, far), Dist(b, a, far));
                    if (d > far) continue;
                    string text = d < 0.01 ? a.Name + " and " + b.Name + " touch or are joined" : a.Name + " and " + b.Name + " are " + ModelCheck.Mm(d) + " mm apart";
                    gaps.Add(new KeyValuePair<double, string>(d, text));
                }
            if (gaps.Count > 0)
            {
                gaps.Sort(delegate(KeyValuePair<double, string> x, KeyValuePair<double, string> y) { return x.Key.CompareTo(y.Key); });
                sb.Append("Gaps (closest points, parts within 10 mm):\n");
                for (int i = 0; i < gaps.Count && i < 12; i++) sb.Append("- ").Append(gaps[i].Value).Append("\n");
            }
            return sb.ToString().TrimEnd();
        }

        static double BoxGap(Piece a, Piece b)
        {
            double dx = Math.Max(0, Math.Max(a.Min.X - b.Max.X, b.Min.X - a.Max.X));
            double dy = Math.Max(0, Math.Max(a.Min.Y - b.Max.Y, b.Min.Y - a.Max.Y));
            double dz = Math.Max(0, Math.Max(a.Min.Z - b.Max.Z, b.Min.Z - a.Max.Z));
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        static double Dist(Piece from, Piece to, double limit)
        {
            double best = limit + 1;
            List<Vec3> pts = from.Points;
            int stride = Math.Max(1, (int)((long)pts.Count * to.Tris.Count / 40000000L));
            Vec3 lo = to.Min - new Vec3(limit, limit, limit), hi = to.Max + new Vec3(limit, limit, limit);
            int n = to.Tris.Count;
            Vec3[] tmin = new Vec3[n], tmax = new Vec3[n];
            for (int i = 0; i < n; i++)
            {
                Vec3[] t = to.Tris[i];
                tmin[i] = Vec3.Min(t[0], Vec3.Min(t[1], t[2]));
                tmax[i] = Vec3.Max(t[0], Vec3.Max(t[1], t[2]));
            }
            for (int k = 0; k < pts.Count; k += stride)
            {
                Vec3 p = pts[k];
                if (p.X < lo.X || p.Y < lo.Y || p.Z < lo.Z || p.X > hi.X || p.Y > hi.Y || p.Z > hi.Z) continue;
                for (int i = 0; i < n; i++)
                {
                    double dx = Math.Max(0, Math.Max(tmin[i].X - p.X, p.X - tmax[i].X));
                    double dy = Math.Max(0, Math.Max(tmin[i].Y - p.Y, p.Y - tmax[i].Y));
                    double dz = Math.Max(0, Math.Max(tmin[i].Z - p.Z, p.Z - tmax[i].Z));
                    if (dx * dx + dy * dy + dz * dz >= best * best) continue;
                    Vec3[] t = to.Tris[i];
                    double d = (Smooth3D.ClosestPoint(p, t[0], t[1], t[2]) - p).Length;
                    if (d < best) best = d;
                }
            }
            return best;
        }
    }
}
