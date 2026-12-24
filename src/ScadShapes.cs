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

        public static Solid Cuboid(double sx, double sy, double sz, double e, bool round, bool[] edges, int frags)
        {
            double[] half = { sx / 2, sy / 2, sz / 2 };
            double lim = double.MaxValue;
            for (int b = 0; b < 3; b++)
            {
                bool[] used = new bool[2];
                for (int ax = 0; ax < 3; ax++)
                    for (int c = 0; c < 4; c++)
                    {
                        if (ax == b || !edges[ax * 4 + c]) continue;
                        int lower = ax == 0 ? 1 : 0;
                        used[b == lower ? c & 1 : c >> 1] = true;
                    }
                if (used[0] || used[1]) lim = Math.Min(lim, used[0] && used[1] ? half[b] : 2 * half[b]);
            }
            if (lim == double.MaxValue || e <= 0) return Solid.Cube(sx, sy, sz, true);
            e = Math.Min(e, lim - 1e-6);
            int q = Quarter(frags);
            List<Vec3> pts = new List<Vec3>();
            for (int k = 0; k < 8; k++)
            {
                int bx = k & 1, by = (k >> 1) & 1, bz = k >> 2;
                bool ex = edges[by + 2 * bz], ey = edges[4 + bx + 2 * bz], ez = edges[8 + bx + 2 * by];
                foreach (double[] v in CornerPoints(e, round, ex, ey, ez, q))
                    pts.Add(new Vec3((bx * 2 - 1) * (half[0] - v[0]), (by * 2 - 1) * (half[1] - v[1]), (bz * 2 - 1) * (half[2] - v[2])));
            }
            return Hull3D.Of(pts);
        }

        static List<double[]> CornerPoints(double e, bool round, bool ex, bool ey, bool ez, int q)
        {
            List<double[]> r = new List<double[]>();
            int n = (ex ? 1 : 0) + (ey ? 1 : 0) + (ez ? 1 : 0);
            if (n == 0) { r.Add(new double[3]); return r; }
            if (n == 3)
            {
                if (!round) { r.Add(new[] { e, e, 0.0 }); r.Add(new[] { e, 0.0, e }); r.Add(new[] { 0.0, e, e }); return r; }
                for (int i = 0; i <= q; i++)
                {
                    double t = Math.PI / 2 * i / q, z = e * (1 - Math.Sin(t)), rad = e * Math.Cos(t);
                    if (i == q) { r.Add(new[] { e, e, 0.0 }); break; }
                    for (int j = 0; j <= q; j++)
                    {
                        double u = Math.PI / 2 * j / q;
                        r.Add(new[] { e - rad * Math.Cos(u), e - rad * Math.Sin(u), z });
                    }
                }
                return r;
            }
            int steps = round ? q : 1;
            for (int i = 0; i <= steps; i++)
            {
                double t = Math.PI / 2 * i / steps;
                double a = e * (1 - Math.Cos(t)), b = e * (1 - Math.Sin(t));
                if (n == 1) r.Add(ex ? new[] { 0.0, a, b } : ey ? new[] { a, 0.0, b } : new[] { a, b, 0.0 });
                else r.Add(!ex ? new[] { a, b, b } : !ey ? new[] { b, a, b } : new[] { b, b, a });
            }
            return r;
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

        public static Solid OffsetSweep(Shape2D shape, double height, Edge bottom, Edge top, int frags, out bool stepped)
        {
            stepped = false;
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
                Solid one = Lofted(g, levels, frags);
                if (one == null) { stepped = true; return Staircase(shape, levels, frags); }
                parts.Add(one);
            }
            return Solid.UnionAll(parts);
        }

        public static Solid Loft(Shape2D shape, List<double[]> levels, int frags)
        {
            List<Solid> parts = new List<Solid>();
            foreach (List<List<Vec2>> g in shape.Groups())
            {
                Solid one = Lofted(g, levels, frags);
                if (one == null) return null;
                parts.Add(one);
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

        static List<Vec2> Clean(List<Vec2> ring)
        {
            List<Vec2> r = new List<Vec2>();
            foreach (Vec2 v in ring)
                if (r.Count == 0 || Len(r[r.Count - 1].X - v.X, r[r.Count - 1].Y - v.Y) > 1e-3) r.Add(v);
            while (r.Count > 1 && Len(r[0].X - r[r.Count - 1].X, r[0].Y - r[r.Count - 1].Y) <= 1e-3) r.RemoveAt(r.Count - 1);
            for (int i = 0; i < r.Count && r.Count > 3; i++)
            {
                Vec2 a = r[(i + r.Count - 1) % r.Count], b = r[i], c = r[(i + 1) % r.Count];
                double l = Len(c.X - a.X, c.Y - a.Y);
                double off = Math.Abs((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X));
                double along = (b.X - a.X) * (c.X - a.X) + (b.Y - a.Y) * (c.Y - a.Y);
                if (l > 1e-9 && off < 1e-5 * l && along > 0 && along < l * l) { r.RemoveAt(i); i = Math.Max(-1, i - 2); }
            }
            return r;
        }

        static double Sq(Vec2 a, Vec2 b) { return (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y); }

        static void Strip(List<List<Vec3>> faces, List<Vec2> a, double za, List<Vec2> b, double zb, bool flip)
        {
            int m = a.Count, n = b.Count;
            int i0 = 0, j0 = 0;
            double best = double.MaxValue;
            for (int i = 0; i < m; i++)
                for (int j = 0; j < n; j++)
                {
                    double d = Sq(a[i], b[j]);
                    if (d < best - 1e-12) { best = d; i0 = i; j0 = j; }
                }
            bool[] step = new bool[m + n];
            if ((long)m * n <= 6000000)
            {
                bool[] fromA = new bool[(m + 1) * (n + 1)];
                double[] prev = new double[n + 1], cur = new double[n + 1];
                for (int i = 0; i <= m; i++)
                {
                    Vec2 pa = a[(i0 + i) % m];
                    for (int j = 0; j <= n; j++)
                    {
                        if (i == 0 && j == 0) { cur[0] = 0; continue; }
                        double viaA = i > 0 ? prev[j] : double.MaxValue, viaB = j > 0 ? cur[j - 1] : double.MaxValue;
                        fromA[i * (n + 1) + j] = viaA <= viaB;
                        cur[j] = Math.Min(viaA, viaB) + Sq(pa, b[(j0 + j) % n]);
                    }
                    double[] t = prev; prev = cur; cur = t;
                }
                for (int k = m + n - 1, i = m, j = n; k >= 0; k--)
                {
                    step[k] = fromA[i * (n + 1) + j];
                    if (step[k]) i--; else j--;
                }
            }
            else
                for (int k = 0, i = 0, j = 0; k < m + n; k++)
                {
                    step[k] = j == n || (i < m && Sq(a[(i0 + i + 1) % m], b[(j0 + j) % n]) <= Sq(a[(i0 + i) % m], b[(j0 + j + 1) % n]));
                    if (step[k]) i++; else j++;
                }
            for (int k = 0, i = 0, j = 0; k < m + n; k++)
            {
                Vec2 pa = a[(i0 + i) % m], pb = b[(j0 + j) % n];
                Vec3 u = new Vec3(pa.X, pa.Y, za), w = new Vec3(pb.X, pb.Y, zb), v;
                if (step[k]) { i++; Vec2 q = a[(i0 + i) % m]; v = new Vec3(q.X, q.Y, za); }
                else { j++; Vec2 q = b[(j0 + j) % n]; v = new Vec3(q.X, q.Y, zb); }
                faces.Add(flip ? new List<Vec3> { v, u, w } : new List<Vec3> { u, v, w });
            }
        }

        static void Wall(List<List<Vec3>> faces, List<Vec2> a, double za, double zb, bool flip)
        {
            for (int i = 0; i < a.Count; i++)
            {
                Vec2 p = a[i], q = a[(i + 1) % a.Count];
                List<Vec3> f = new List<Vec3> { new Vec3(p.X, p.Y, za), new Vec3(q.X, q.Y, za), new Vec3(q.X, q.Y, zb), new Vec3(p.X, p.Y, zb) };
                if (flip) f.Reverse();
                faces.Add(f);
            }
        }

        static bool Caps(List<List<Vec3>> faces, List<List<Vec2>> rings, double z, bool up)
        {
            List<int[]> tris;
            List<Vec2> pts;
            if (!Ears.WithHoles(rings, out pts, out tris)) return false;
            foreach (int[] t in tris)
            {
                Vec3 a = new Vec3(pts[t[0]].X, pts[t[0]].Y, z), b = new Vec3(pts[t[1]].X, pts[t[1]].Y, z), c = new Vec3(pts[t[2]].X, pts[t[2]].Y, z);
                faces.Add(up ? new List<Vec3> { a, b, c } : new List<Vec3> { c, b, a });
            }
            return true;
        }

        static Solid Lofted(List<List<Vec2>> group, List<double[]> levels, int frags)
        {
            List<Shape2D> flat = new List<Shape2D>();
            for (int g = 0; g < group.Count; g++)
            {
                List<Vec2> r = new List<Vec2>(group[g]);
                if (Shape2D.SignedArea(r) < 0) r.Reverse();
                flat.Add(Shape2D.Polygon(r));
            }
            List<List<List<Vec2>>> rings = new List<List<List<Vec2>>>();
            for (int k = 0; k < levels.Count; k++)
            {
                List<List<Vec2>> at = new List<List<Vec2>>();
                Shape2D left = null;
                double area = 0;
                for (int g = 0; g < flat.Count; g++)
                {
                    double inset = g == 0 ? levels[k][1] : -levels[k][1];
                    Shape2D s = Math.Abs(inset) < 1e-6 ? flat[g] : flat[g].Offset(-inset, frags);
                    if (s.Rings.Count != 1) return null;
                    List<Vec2> r = new List<Vec2>(s.Rings[0]);
                    if (Shape2D.SignedArea(r) < 0) r.Reverse();
                    r = Clean(r);
                    if (r.Count < 3) return null;
                    at.Add(r);
                    if (flat.Count == 1) continue;
                    left = g == 0 ? s : left.Difference(s);
                    area += (g == 0 ? 1 : -1) * Shape2D.SignedArea(r);
                }
                if (left != null && Math.Abs(left.Area - area) > 1e-3 * Math.Max(1, area)) return null;
                rings.Add(at);
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            int last = levels.Count - 1;
            if (!Caps(faces, rings[0], levels[0][0], false) || !Caps(faces, rings[last], levels[last][0], true)) return null;
            for (int k = 0; k < last; k++)
                for (int g = 0; g < flat.Count; g++)
                {
                    if (Math.Abs(levels[k][1] - levels[k + 1][1]) < 1e-9 || (Math.Abs(levels[k][1]) < 1e-6 && Math.Abs(levels[k + 1][1]) < 1e-6)) Wall(faces, rings[k][g], levels[k][0], levels[k + 1][0], g > 0);
                    else Strip(faces, rings[k][g], levels[k][0], rings[k + 1][g], levels[k + 1][0], g > 0);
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
}
