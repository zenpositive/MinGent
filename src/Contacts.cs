using System;
using System.Collections.Generic;
using System.Globalization;

namespace MinGent.Workspace
{
    public sealed class Contact
    {
        public Vec3 At, Way;
        public double Size, Gap, Deep;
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
                List<KeyValuePair<double, Vec3>> faces = new List<KeyValuePair<double, Vec3>>();
                foreach (int[] t in m.Triangles)
                {
                    Vec3 c = (m.Vertices[t[1]] - m.Vertices[t[0]]).Cross(m.Vertices[t[2]] - m.Vertices[t[0]]);
                    if (c.Length > 1e-9) faces.Add(new KeyValuePair<double, Vec3>(c.Length, c.Normalized));
                }
                faces.Sort(delegate(KeyValuePair<double, Vec3> x, KeyValuePair<double, Vec3> y) { return y.Key.CompareTo(x.Key); });
                for (int i = 0; i < Math.Min(12, faces.Count); i++)
                {
                    double lo = double.MaxValue, hi = double.MinValue;
                    foreach (Vec3 p in m.Vertices) { double d = p.Dot(faces[i].Value); lo = Math.Min(lo, d); hi = Math.Max(hi, d); }
                    deep = Math.Min(deep, hi - lo);
                }
                l.Add(new Contact { At = box.Center, Size = v, Deep = deep, Box = box });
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
}
