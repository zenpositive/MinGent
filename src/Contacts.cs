using System;
using System.Collections.Generic;
using System.Globalization;

namespace MinGent.Workspace
{
    public sealed class Contact
    {
        public Vec3 At, Way;
        public double Size, Gap, Deep, Thick;
        public Box3 Box;
    }

    static class Contacts
    {
        const double Near = 0.12;

        public static List<Contact> Of(MeshIndex a, MeshIndex b)
        {
            Box3 zone = new Box3(Vec3.Max(a.Bounds.Min, b.Bounds.Min) - new Vec3(Near, Near, Near), Vec3.Min(a.Bounds.Max, b.Bounds.Max) + new Vec3(Near, Near, Near));
            List<int> l = new List<int>();
            double area = 0;
            for (int i = 0; i < a.A.Length; i++)
            {
                Vec3 p = a.A[i], q = p + a.E1[i], r = p + a.E2[i];
                if (a.Area[i] < 1e-7 || !new Box3(Vec3.Min(p, Vec3.Min(q, r)), Vec3.Max(p, Vec3.Max(q, r))).Overlaps(zone, 0)) continue;
                l.Add(i);
                area += a.Area[i];
            }
            double step = Math.Max(0.35, Math.Min(2, Math.Sqrt(area / 14000)));
            List<Vec3> at = new List<Vec3>(), way = new List<Vec3>();
            List<double> gap = new List<double>(), share = new List<double>();
            foreach (int i in l)
            {
                int n = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(2 * a.Area[i]) / step));
                double each = a.Area[i] / (n * n);
                for (int u = 0; u < n; u++)
                    for (int v = 0; v < 2 * (n - u) - 1; v++)
                    {
                        bool up = v % 2 == 0;
                        double s = (u + (up ? 1 / 3.0 : 2 / 3.0)) / n, t = (v / 2 + (up ? 1 / 3.0 : 2 / 3.0)) / n;
                        Vec3 p = a.A[i] + a.E1[i] * s + a.E2[i] * t, q;
                        if (!Inside(zone, p) || !b.Nearest(p, Near, out q)) continue;
                        at.Add(p); way.Add(a.N[i]); gap.Add((q - p).Length); share.Add(each);
                    }
            }
            return Grouped(at, way, gap, share, 2.2 * step);
        }

        static bool Inside(Box3 b, Vec3 p) { return p.X >= b.Min.X && p.Y >= b.Min.Y && p.Z >= b.Min.Z && p.X <= b.Max.X && p.Y <= b.Max.Y && p.Z <= b.Max.Z; }

        static List<Contact> Grouped(List<Vec3> at, List<Vec3> way, List<double> gap, List<double> share, double reach)
        {
            int[] root = new int[at.Count];
            Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>(LongKeys.Mixed);
            for (int i = 0; i < root.Length; i++)
            {
                root[i] = i;
                long x = (long)Math.Floor(at[i].X / reach), y = (long)Math.Floor(at[i].Y / reach), z = (long)Math.Floor(at[i].Z / reach);
                for (long k = x - 1; k <= x + 1; k++)
                    for (long j = y - 1; j <= y + 1; j++)
                        for (long h = z - 1; h <= z + 1; h++)
                        {
                            List<int> o;
                            if (!grid.TryGetValue(Key(k, j, h), out o)) continue;
                            foreach (int m in o)
                            {
                                if (way[m].Dot(way[i]) < 0.5 || (at[m] - at[i]).Length > reach) continue;
                                int p = Surface.Root(root, m), q = Surface.Root(root, i);
                                if (p != q) root[Math.Max(p, q)] = Math.Min(p, q);
                            }
                        }
                List<int> mine;
                long key = Key(x, y, z);
                if (!grid.TryGetValue(key, out mine)) grid[key] = mine = new List<int>();
                mine.Add(i);
            }
            Dictionary<int, Contact> by = new Dictionary<int, Contact>();
            for (int i = 0; i < root.Length; i++)
            {
                int r = Surface.Root(root, i);
                Contact c;
                if (!by.TryGetValue(r, out c)) by[r] = c = new Contact { Gap = double.MaxValue };
                c.At = c.At + at[i] * share[i];
                c.Way = c.Way + way[i] * share[i];
                c.Size += share[i];
                c.Gap = Math.Min(c.Gap, gap[i]);
            }
            List<Contact> all = new List<Contact>(by.Values);
            foreach (Contact c in all) c.At = c.At / c.Size;
            for (int i = 0; i < root.Length; i++)
            {
                Contact c = by[Surface.Root(root, i)];
                if (c.Deep == 0 || (at[i] - c.At).Length < c.Deep) { c.Deep = Math.Max(1e-9, (at[i] - c.At).Length); c.Box = new Box3(at[i], at[i]); }
            }
            foreach (Contact c in all) { c.At = c.Box.Min; c.Deep = 0; }
            all.Sort(delegate(Contact x, Contact y) { return y.Size.CompareTo(x.Size); });
            return all;
        }

        static long Key(long x, long y, long z) { return (x + 1000000) * 4000037L * 4000037L + (y + 1000000) * 4000037L + z + 1000000; }

        static string Side(Vec3 n)
        {
            double x = Math.Abs(n.X), y = Math.Abs(n.Y), z = Math.Abs(n.Z);
            return z >= x && z >= y ? (n.Z > 0 ? "above" : "below") : x >= y ? (n.X > 0 ? "to the right" : "to the left") : n.Y > 0 ? "behind" : "in front";
        }

        public static string Says(List<Contact> l, string other)
        {
            List<string> s = new List<string>();
            foreach (Contact c in l.GetRange(0, Math.Min(6, l.Count))) s.Add(ModelCheck.P(c.At) + " (" + ModelCheck.Sq(Math.Round(c.Size, c.Size < 10 ? 1 : 0)) + " mm2" + (c.Gap < 0.01 ? "" : ", " + ModelCheck.Mm(c.Gap) + " mm apart") + ", " + other + " " + Side(c.Way) + ")");
            return string.Join("; ", s.ToArray()) + (l.Count > 6 ? "; and " + (l.Count - 6) + " smaller" : "");
        }

        public static List<Contact> Pieces(Mesh both)
        {
            List<Contact> l = new List<Contact>();
            foreach (Mesh m in Stock.Split(both))
            {
                double v = Math.Abs(m.Volume);
                if (v < 1e-4) continue;
                Box3 box = m.Bounds;
                double deep = Math.Min(box.Size.X, Math.Min(box.Size.Y, box.Size.Z));
                double skin = 0;
                List<KeyValuePair<double, Vec3>> faces = new List<KeyValuePair<double, Vec3>>();
                foreach (int[] t in m.Triangles)
                {
                    Vec3 c = (m.Vertices[t[1]] - m.Vertices[t[0]]).Cross(m.Vertices[t[2]] - m.Vertices[t[0]]);
                    skin += c.Length;
                    if (c.Length > 1e-9) faces.Add(new KeyValuePair<double, Vec3>(c.Length, c.Normalized));
                }
                faces.Sort(delegate(KeyValuePair<double, Vec3> x, KeyValuePair<double, Vec3> y) { return y.Key.CompareTo(x.Key); });
                for (int i = 0; i < Math.Min(12, faces.Count); i++)
                {
                    double lo = double.MaxValue, hi = double.MinValue;
                    foreach (Vec3 p in m.Vertices) { double d = p.Dot(faces[i].Value); lo = Math.Min(lo, d); hi = Math.Max(hi, d); }
                    deep = Math.Min(deep, hi - lo);
                }
                l.Add(new Contact { At = box.Center, Size = v, Deep = deep, Thick = 4 * v / Math.Max(1e-12, skin), Box = box });
            }
            l.Sort(delegate(Contact x, Contact y) { return y.Size.CompareTo(x.Size); });
            return l;
        }

        public static string Places(List<Contact> l, int most)
        {
            List<string> s = l.GetRange(0, Math.Min(most, l.Count)).ConvertAll(delegate(Contact c) { return ModelCheck.P(c.At); });
            if (l.Count > most) s.Add((l.Count - most).ToString(CultureInfo.InvariantCulture) + " more");
            return s.Count < 2 ? string.Join("", s.ToArray()) : string.Join(", ", s.GetRange(0, s.Count - 1).ToArray()) + " and " + s[s.Count - 1];
        }
    }

    static class Squeeze
    {
        static double Far(MeshIndex hard, Vec3 p, Vec3 d)
        {
            List<double> at = new List<double>();
            hard.AllHits(p + new Vec3(0.000137, -0.000211, 0.000173), d, at, new List<int>());
            double far = 0;
            foreach (double x in at) far = Math.Max(far, x);
            return far;
        }

        static double End(MeshIndex soft, Vec3 p, Vec3 d)
        {
            List<double> at = new List<double>();
            List<int> way = new List<int>();
            p = p + new Vec3(0.000137, -0.000211, 0.000173);
            soft.AllHits(p, d, at, way);
            double[] t = at.ToArray();
            int[] w = way.ToArray();
            Array.Sort(t, w);
            double end = 0;
            bool within = t.Length > 0 && w[0] < 0;
            for (int i = 0; i < t.Length; i++)
            {
                if (w[i] < 0)
                {
                    if (!within) break;
                    within = false;
                    end = t[i];
                    continue;
                }
                if (within) continue;
                double gap = t[i] - end;
                if (gap < 0.01) { within = true; continue; }
                Vec3 mid = p + d * (end + gap / 2), u = (Math.Abs(d.X) < 0.8 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0)).Cross(d).Normalized, v = d.Cross(u);
                int tri;
                double[] far = new double[4];
                for (int k = 0; k < 4; k++)
                {
                    Vec3 r = u * Math.Cos(k * Math.PI / 4 + 0.1) + v * Math.Sin(k * Math.PI / 4 + 0.1);
                    double one, two;
                    far[k] = soft.Ray(mid, r, 1000, -1, out one, out tri) && soft.Ray(mid, -r, 1000, -1, out two, out tri) ? one + two : double.MaxValue;
                }
                Array.Sort(far);
                if (far[2] > 1e6 || far[2] > 6 * far[0]) break;
                within = true;
            }
            return end;
        }

        static List<List<KeyValuePair<Vec3, Vec3>>> Faces(Mesh both, MeshIndex soft, List<double> sizes)
        {
            int n = both.Triangles.Count;
            Vec3[] way = new Vec3[n];
            double[] size = new double[n];
            int[] root = new int[n];
            for (int i = 0; i < n; i++)
            {
                int[] t = both.Triangles[i];
                Vec3 a = both.Vertices[t[0]], b = both.Vertices[t[1]], c = both.Vertices[t[2]], x = (b - a).Cross(c - a), q;
                root[i] = i;
                if (x.Length < 1e-7 || soft.Nearest((a + b + c) / 3, 0.004, out q)) continue;
                size[i] = x.Length / 2;
                way[i] = x.Normalized;
            }
            Dictionary<long, int> edge = new Dictionary<long, int>(LongKeys.Mixed);
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3 && size[i] > 0; k++)
                {
                    long a = both.Triangles[i][k], b = both.Triangles[i][(k + 1) % 3], key = Math.Min(a, b) << 32 | Math.Max(a, b);
                    int o;
                    if (!edge.TryGetValue(key, out o)) { edge[key] = i; continue; }
                    if (way[o].Dot(way[i]) < 0.93) continue;
                    int p = Surface.Root(root, o), q = Surface.Root(root, i);
                    if (p != q) root[Math.Max(p, q)] = Math.Min(p, q);
                }
            Dictionary<int, double> area = new Dictionary<int, double>();
            for (int i = 0; i < n; i++)
            {
                if (size[i] == 0) continue;
                double had;
                area.TryGetValue(Surface.Root(root, i), out had);
                area[Surface.Root(root, i)] = had + size[i];
            }
            List<int> roots = new List<int>(area.Keys);
            roots.Sort(delegate(int x, int y) { return area[y].CompareTo(area[x]); });
            List<List<KeyValuePair<Vec3, Vec3>>> all = new List<List<KeyValuePair<Vec3, Vec3>>>();
            foreach (int r in roots.GetRange(0, Math.Min(8, roots.Count)))
            {
                List<KeyValuePair<Vec3, Vec3>> l = new List<KeyValuePair<Vec3, Vec3>>();
                double step = Math.Sqrt(area[r] / 300);
                for (int i = 0; i < n; i++)
                {
                    if (size[i] == 0 || Surface.Root(root, i) != r) continue;
                    Vec3 a = both.Vertices[both.Triangles[i][0]], e = both.Vertices[both.Triangles[i][1]] - a, g = both.Vertices[both.Triangles[i][2]] - a;
                    int cut = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(2 * size[i]) / step));
                    for (int u = 0; u < cut; u++)
                        for (int v = 0; v < 2 * (cut - u) - 1; v++)
                        {
                            double third = v % 2 == 0 ? 1 / 3.0 : 2 / 3.0;
                            l.Add(new KeyValuePair<Vec3, Vec3>(a + e * ((u + third) / cut) + g * ((v / 2 + third) / cut), way[i]));
                        }
                }
                all.Add(l);
                sizes.Add(area[r]);
            }
            return all;
        }

        static Vec3 Middle(MeshIndex soft, MeshIndex hard, Vec3 p, Vec3 n, ref double deep, ref double left)
        {
            Vec3 u = (Math.Abs(n.X) < 0.8 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0)).Cross(n).Normalized, v = n.Cross(u), q;
            for (double step = (deep + left) / 4; step > (deep + left) / 60; step /= 2)
                for (int turn = 0; turn < 12; turn++)
                {
                    double most = deep + left + 0.002;
                    Vec3 to = p;
                    for (int k = 0; k < 8; k++)
                    {
                        Vec3 c = p + (u * Math.Cos(k * Math.PI / 4) + v * Math.Sin(k * Math.PI / 4)) * step;
                        if (!hard.Nearest(c, 0.01, out q)) continue;
                        double a = End(soft, c, -n), b = End(soft, c, n);
                        if (a <= 0 || b <= 0 || a + b <= most) continue;
                        most = a + b;
                        deep = a;
                        left = b;
                        to = c;
                    }
                    if ((to - p).Length < 1e-9) break;
                    p = to;
                }
            return p;
        }

        public static bool Buried(PartBody soft, PartBody hard, double over) { return over > 0.98 * Math.Abs(soft.Mesh.Volume); }

        public static string Says(PartBody a, PartBody b, double over)
        {
            PartBody soft = b.Soft ? b : a, hard = b.Soft ? a : b;
            if (Buried(soft, hard, over)) return hard.Name + " leaves no room for " + soft.Name + ", which lies inside it";
            List<Mesh> bits = Stock.Split(a.Solid.Intersection(b.Solid).ToMesh());
            bits.RemoveAll(delegate(Mesh m) { return Math.Abs(m.Volume) < 0.02 * over; });
            if (bits.Count == 0) return null;
            double most = -1, rest = 0, wide = -1;
            Vec3 where = new Vec3(0, 0, 0), through = where;
            foreach (Mesh m in bits)
            {
                List<double> sizes = new List<double>();
                List<List<KeyValuePair<Vec3, Vec3>>> faces = Faces(m, soft.Index, sizes);
                for (int k = 0; k < faces.Count && sizes[k] > wide; k++)
                {
                    double[] deep = new double[faces[k].Count], left = new double[deep.Length];
                    double top = 0;
                    int past = 0;
                    for (int i = 0; i < deep.Length; i++)
                    {
                        KeyValuePair<Vec3, Vec3> p = faces[k][i];
                        deep[i] = End(soft.Index, p.Key, -p.Value);
                        if (deep[i] >= 0.3 && Far(hard.Index, p.Key, -p.Value) < deep[i] - 0.3) { past++; through = p.Key; deep[i] = 0; }
                        top = Math.Max(top, deep[i]);
                    }
                    if (past > 0.4 * deep.Length) continue;
                    int best = -1;
                    for (int i = 0; i < deep.Length; i++)
                    {
                        if (deep[i] < 0.9 * top) continue;
                        left[i] = End(soft.Index, faces[k][i].Key, faces[k][i].Value);
                        if (best < 0 || left[i] < left[best]) best = i;
                    }
                    if (best < 0) continue;
                    wide = sizes[k];
                    most = deep[best];
                    rest = left[best];
                    where = Middle(soft.Index, hard.Index, faces[k][best].Key, faces[k][best].Value, ref most, ref rest);
                    break;
                }
            }
            if (most < 0) return hard.Name + " runs through " + soft.Name + ", which has no hole for it, near " + ModelCheck.P(through);
            if (most < 0.02) return null;
            double whole = most + rest;
            string near = bits.Count > 1 ? " at the most, in " + bits.Count + " places, near " + ModelCheck.P(where) : ", near " + ModelCheck.P(where);
            return hard.Name + (rest < 0.02 * whole ? " goes right through " + soft.Name + near : " squeezes " + soft.Name + " by " + ModelCheck.Mm(most) + " mm, so " + ModelCheck.Mm(rest) + " of its " + ModelCheck.Mm(whole) + " mm stay" + near);
        }
    }
}
