using System;
using System.Collections.Generic;
using System.Globalization;

namespace MinGent.Workspace
{
    static class RoundThings
    {
        sealed class Soft { public int A, B; public Vec3 P, Q, Dir; public double Turn; public bool Hole; }

        sealed class Found
        {
            public bool Hole, Hex, Part;
            public double Wide, Long, From, To, Open;
            public int Axis;
            public Vec3 Mid, Dir;
        }

        const double Most = 61.5 * Math.PI / 180, Least = 0.6 * Math.PI / 180;

        internal sealed class Bore { public double Wide, From, To; public Vec3 Mid, Dir; public bool Part; public double Core { get { return Wide * (Part ? 0.4 : 0.36); } } }

        internal static List<Bore> Axes(Mesh m)
        {
            List<Bore> l = new List<Bore>();
            foreach (Found f in Find(m)) if (!f.Hex && f.Long == 0) l.Add(new Bore { Wide = f.Hole ? f.Wide : -f.Wide, From = f.From, To = f.To, Mid = f.Mid + f.Dir * ((f.From + f.To) / 2 - f.Mid.Dot(f.Dir)), Dir = f.Dir });
            return l;
        }

        internal static List<Bore> Bores(Mesh m, bool arcs = false)
        {
            List<Bore> l = new List<Bore>();
            foreach (Found f in Find(m, arcs)) if (f.Hole && !f.Hex && f.Long == 0) l.Add(new Bore { Part = f.Part, Wide = f.Wide, From = f.From, To = f.To, Mid = f.Mid + f.Dir * ((f.From + f.To) / 2 - f.Mid.Dot(f.Dir)), Dir = f.Dir });
            return l;
        }

        static List<Found> Find(Mesh m, bool arcs = false)
        {
            List<Found> all = new List<Found>();
            int n = m.Triangles.Count;
            if (n == 0 || n > 600000) return all;
            Vec3[] normal = new Vec3[n];
            int[] up = new int[n];
            for (int i = 0; i < n; i++)
            {
                int[] t = m.Triangles[i];
                normal[i] = (m.Vertices[t[1]] - m.Vertices[t[0]]).Cross(m.Vertices[t[2]] - m.Vertices[t[0]]).Normalized;
                up[i] = i;
            }
            Func<int, int> root = delegate(int x) { while (up[x] != x) { up[x] = up[up[x]]; x = up[x]; } return x; };
            Dictionary<long, int> half = new Dictionary<long, int>(3 * n, LongKeys.Mixed);
            for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) half[((long)m.Triangles[i][k] << 32) | (uint)m.Triangles[i][(k + 1) % 3]] = i;
            List<Soft> soft = new List<Soft>();
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3; k++)
                {
                    int a = m.Triangles[i][k], b = m.Triangles[i][(k + 1) % 3], j;
                    if (a > b || !half.TryGetValue(((long)b << 32) | (uint)a, out j) || j == i || normal[i].Length < 0.5 || normal[j].Length < 0.5) continue;
                    double turn = Math.Atan2(normal[i].Cross(normal[j]).Length, normal[i].Dot(normal[j]));
                    if (turn < Least) { up[root(i)] = root(j); continue; }
                    if (turn > Most) continue;
                    Vec3 p = m.Vertices[a], q = m.Vertices[b], dir = (q - p).Normalized;
                    soft.Add(new Soft { A = i, B = j, P = p, Q = q, Dir = dir, Turn = turn, Hole = normal[i].Cross(normal[j]).Dot(dir) < 0 });
                }
            if (soft.Count > 400000) return all;
            Dictionary<long, List<Soft>> ways = new Dictionary<long, List<Soft>>(LongKeys.Mixed);
            foreach (Soft s in soft)
            {
                s.A = root(s.A);
                s.B = root(s.B);
                Vec3 d = s.Dir;
                if (Math.Abs(d.X) > 1e-3 ? d.X < 0 : Math.Abs(d.Y) > 1e-3 ? d.Y < 0 : d.Z < 0) d = -d;
                long key = (((long)Math.Round(d.X * 40) + 64) << 32) | (((long)Math.Round(d.Y * 40) + 64) << 16) | ((long)Math.Round(d.Z * 40) + 64);
                if (!s.Hole) key = -key;
                List<Soft> l;
                if (!ways.TryGetValue(key, out l)) ways[key] = l = new List<Soft>();
                l.Add(s);
            }
            MeshIndex ix = null;
            foreach (List<Soft> way in ways.Values)
            {
                if (way.Count < 6) continue;
                Dictionary<int, List<Soft>> at = new Dictionary<int, List<Soft>>();
                foreach (Soft s in way)
                    foreach (int f in new[] { s.A, s.B })
                    {
                        List<Soft> l;
                        if (!at.TryGetValue(f, out l)) at[f] = l = new List<Soft>();
                        l.Add(s);
                    }
                HashSet<Soft> done = new HashSet<Soft>();
                HashSet<int> seen = new HashSet<int>();
                foreach (Soft first in way)
                {
                    if (!done.Add(first)) continue;
                    List<Soft> own = new List<Soft> { first };
                    Queue<int> todo = new Queue<int>();
                    if (seen.Add(first.A)) todo.Enqueue(first.A);
                    if (seen.Add(first.B)) todo.Enqueue(first.B);
                    while (todo.Count > 0)
                        foreach (Soft s in at[todo.Dequeue()])
                        {
                            if (!done.Add(s)) continue;
                            own.Add(s);
                            if (seen.Add(s.A)) todo.Enqueue(s.A);
                            if (seen.Add(s.B)) todo.Enqueue(s.B);
                        }
                    if (own.Count < 6) continue;
                    foreach (Found f1 in Shapes(own, arcs))
                    {
                        if (!f1.Hole && (f1.Long > 0 || f1.To - f1.From < 1)) continue;
                        if (f1.Hole)
                        {
                            if (ix == null) ix = new MeshIndex(m);
                            double t;
                            int hit;
                            Vec3 mid = f1.Mid + f1.Dir * ((f1.From + f1.To) / 2 - f1.Mid.Dot(f1.Dir));
                            double reach = (f1.To - f1.From) / 2 + 0.6;
                            bool up1 = !ix.Ray(mid, f1.Dir, reach, -1, out t, out hit), down = !ix.Ray(mid, -f1.Dir, reach, -1, out t, out hit);
                            f1.Open = up1 && down ? 2 : up1 ? 1 : down ? -1 : 0;
                        }
                        all.Add(f1);
                    }
                }
            }
            return all;
        }

        static List<Found> Shapes(List<Soft> own, bool arcs)
        {
            List<Found> l = new List<Found>();
            Found whole = Shape(own, arcs);
            if (whole != null) { l.Add(whole); return l; }
            Vec3 d = own[0].Dir;
            Dictionary<string, List<Soft>> level = new Dictionary<string, List<Soft>>();
            foreach (Soft s in own)
            {
                double p = s.P.Dot(d), q = s.Q.Dot(d);
                string key = Math.Round(Math.Min(p, q), 2).ToString(CultureInfo.InvariantCulture) + ":" + Math.Round(Math.Max(p, q), 2).ToString(CultureInfo.InvariantCulture);
                List<Soft> at;
                if (!level.TryGetValue(key, out at)) level[key] = at = new List<Soft>();
                at.Add(s);
            }
            if (level.Count < 2) return l;
            foreach (List<Soft> part in level.Values)
            {
                Found f = part.Count < 6 ? null : Shape(part, arcs);
                if (f == null) continue;
                Found next = l.Find(delegate(Found o) { return o.Hex == f.Hex && Math.Abs(o.Wide - f.Wide) < 0.02 && Math.Abs(o.Long - f.Long) < 0.02 && (o.Mid - f.Mid - f.Dir * (o.Mid - f.Mid).Dot(f.Dir)).Length < 0.02 && (Math.Abs(o.To - f.From) < 0.02 || Math.Abs(f.To - o.From) < 0.02); });
                if (next == null) { l.Add(f); continue; }
                next.From = Math.Min(next.From, f.From);
                next.To = Math.Max(next.To, f.To);
                next.Mid = next.Mid + next.Dir * ((next.From + next.To) / 2 - next.Mid.Dot(next.Dir));
            }
            return l;
        }

        static Found Shape(List<Soft> own, bool arcs)
        {
            double turned = 0, lo = double.MaxValue, hi = -double.MaxValue;
            Vec3 d = own[0].Dir;
            if (Math.Abs(d.X) > Math.Abs(d.Y) && Math.Abs(d.X) > Math.Abs(d.Z) ? d.X < 0 : Math.Abs(d.Y) > Math.Abs(d.Z) ? d.Y < 0 : d.Z < 0) d = -d;
            Vec3 u = (Math.Abs(d.X) < 0.8 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0)).Cross(d).Normalized, v = d.Cross(u);
            List<double[]> dots = new List<double[]>();
            foreach (Soft s in own)
            {
                double x = s.P.Dot(u), y = s.P.Dot(v), a = Math.Min(s.P.Dot(d), s.Q.Dot(d)), b = Math.Max(s.P.Dot(d), s.Q.Dot(d));
                lo = Math.Min(lo, a);
                hi = Math.Max(hi, b);
                if (dots.Count < 2000 && dots.Exists(delegate(double[] p) { return Math.Abs(p[0] - x) < 0.005 && Math.Abs(p[1] - y) < 0.005; })) continue;
                turned += s.Turn;
                dots.Add(new[] { x, y });
            }
            if (dots.Count < 6 || hi - lo < 0.2) return null;
            if (Math.Abs(turned - 2 * Math.PI) > 0.12) return arcs && turned > 3.4 && turned < 2 * Math.PI ? Arc(own, dots, d, u, v, lo, hi) : null;
            double cx = 0, cy = 0, far = 0, ex = 1, ey = 0;
            for (int i = 0; i < dots.Count; i++)
                for (int j = i + 1; j < dots.Count; j++)
                {
                    double x = dots[j][0] - dots[i][0], y = dots[j][1] - dots[i][1], l = Math.Sqrt(x * x + y * y);
                    if (l > far + 1e-6) { far = l; ex = x / l; ey = y / l; }
                }
            double a0 = double.MaxValue, a1 = -double.MaxValue, b0 = double.MaxValue, b1 = -double.MaxValue;
            foreach (double[] p in dots)
            {
                double a = p[0] * ex + p[1] * ey, b = p[1] * ex - p[0] * ey;
                a0 = Math.Min(a0, a); a1 = Math.Max(a1, a); b0 = Math.Min(b0, b); b1 = Math.Max(b1, b);
            }
            double am = (a0 + a1) / 2, bm = (b0 + b1) / 2, wide = Math.Min(a1 - a0, b1 - b0), length = a1 - a0;
            cx = am * ex - bm * ey;
            cy = am * ey + bm * ex;
            bool ring = true;
            double r = 0, close = 0.012 * far + 0.02;
            foreach (double[] p in dots) r += Math.Sqrt((p[0] - cx) * (p[0] - cx) + (p[1] - cy) * (p[1] - cy)) / dots.Count;
            foreach (double[] p in dots) ring &= Math.Abs(Math.Sqrt((p[0] - cx) * (p[0] - cx) + (p[1] - cy) * (p[1] - cy)) - r) < close;
            Found f = new Found { Hole = own[0].Hole, From = lo, To = hi, Dir = d, Mid = u * cx + v * cy + d * ((lo + hi) / 2) };
            f.Axis = Math.Abs(d.X) > 0.9999 ? 0 : Math.Abs(d.Y) > 0.9999 ? 1 : Math.Abs(d.Z) > 0.9999 ? 2 : -1;
            if (ring)
            {
                List<double> round = dots.ConvertAll(delegate(double[] p) { return Math.Atan2(p[1] - cy, p[0] - cx); });
                round.Sort();
                for (int i = 0; i < round.Count; i++) if ((i + 1 < round.Count ? round[i + 1] : round[0] + 2 * Math.PI) - round[i] > Most + 0.02) return arcs ? Arc(own, dots, d, u, v, lo, hi) : null;
                f.Hex = dots.Count == 6;
                f.Wide = f.Hex ? 2 * r * Math.Cos(Math.PI / 6) : 2 * r;
                return f;
            }
            double h = wide / 2, s1 = (length - wide) / 2;
            if (dots.Count < 8 || s1 <= 0) return null;
            foreach (double[] p in dots)
            {
                double a = p[0] * ex + p[1] * ey - am, b = p[1] * ex - p[0] * ey - bm, off = Math.Max(0, Math.Abs(a) - s1);
                if (Math.Abs(Math.Sqrt(off * off + b * b) - h) > close) return null;
            }
            f.Wide = wide;
            f.Long = length;
            return f;
        }

        static Found Arc(List<Soft> own, List<double[]> dots, Vec3 d, Vec3 u, Vec3 v, double lo, double hi)
        {
            int n = dots.Count;
            double mx = 0, my = 0, xx = 0, yy = 0, xy = 0, xz = 0, yz = 0;
            foreach (double[] p in dots) { mx += p[0] / n; my += p[1] / n; }
            foreach (double[] p in dots)
            {
                double x = p[0] - mx, y = p[1] - my, z = x * x + y * y;
                xx += x * x; yy += y * y; xy += x * y; xz += x * z; yz += y * z;
            }
            double det = xx * yy - xy * xy;
            if (Math.Abs(det) < 1e-12) return null;
            double cx = mx + (xz * yy - yz * xy) / (2 * det), cy = my + (yz * xx - xz * xy) / (2 * det), r = 0;
            foreach (double[] p in dots) r += Math.Sqrt((p[0] - cx) * (p[0] - cx) + (p[1] - cy) * (p[1] - cy)) / n;
            List<double> round = new List<double>();
            foreach (double[] p in dots)
            {
                if (Math.Abs(Math.Sqrt((p[0] - cx) * (p[0] - cx) + (p[1] - cy) * (p[1] - cy)) - r) > 0.024 * r + 0.02) return null;
                round.Add(Math.Atan2(p[1] - cy, p[0] - cx));
            }
            round.Sort();
            double gap = 0, next = 0;
            for (int i = 0; i < n; i++)
            {
                double g = (i + 1 < n ? round[i + 1] : round[0] + 2 * Math.PI) - round[i];
                if (g > gap) { next = gap; gap = g; } else next = Math.Max(next, g);
            }
            if (gap > 2.8 || next > 0.6) return null;
            return new Found { Part = true, Hole = own[0].Hole, From = lo, To = hi, Dir = d, Wide = 2 * r, Axis = Math.Abs(d.X) > 0.9999 ? 0 : Math.Abs(d.Y) > 0.9999 ? 1 : Math.Abs(d.Z) > 0.9999 ? 2 : -1, Mid = u * cx + v * cy + d * ((lo + hi) / 2) };
        }

        static string Where(Found f)
        {
            if (f.Axis < 0) return ModelCheck.P(f.Mid);
            string[] c = { ModelCheck.Mm(f.Mid.X), ModelCheck.Mm(f.Mid.Y), ModelCheck.Mm(f.Mid.Z) };
            c[f.Axis] = ModelCheck.Mm(f.From) + " to " + ModelCheck.Mm(f.To);
            return "[" + string.Join(", ", c) + "]";
        }

        static string Say(List<Found> l, bool holes)
        {
            List<string> kinds = new List<string>();
            Dictionary<string, List<string>> by = new Dictionary<string, List<string>>();
            foreach (Found f in l)
            {
                string s = f.Long > 0 ? "slot " + ModelCheck.Mm(f.Wide) + " x " + ModelCheck.Mm(f.Long) : f.Hex ? "hexagon " + ModelCheck.Mm(f.Wide) + " across flats" : ModelCheck.Mm(f.Wide);
                s += " mm along " + (f.Axis < 0 ? ModelCheck.P(f.Dir) : "xyz"[f.Axis].ToString());
                if (holes) s += f.Open == 2 ? ", through" : f.Open == 0 ? ", closed inside" : ", open towards " + (f.Axis < 0 ? (f.Open > 0 ? "that side" : "the other side") : (f.Open > 0 ? "+" : "-") + "xyz"[f.Axis]);
                List<string> at;
                if (!by.TryGetValue(s, out at)) { by[s] = at = new List<string>(); kinds.Add(s); }
                at.Add(Where(f));
            }
            List<string> said = new List<string>();
            foreach (string k in kinds)
            {
                if (said.Count == 10) { said.Add("and " + (kinds.Count - 10) + " more kinds"); break; }
                List<string> at = by[k];
                said.Add((at.Count > 1 ? at.Count + " x " : "") + k + ", at " + string.Join(" ", at.GetRange(0, Math.Min(8, at.Count)).ToArray()) + (at.Count > 8 ? " and " + (at.Count - 8) + " more" : ""));
            }
            return string.Join("; ", said.ToArray());
        }

        public static List<string> Of(Mesh m)
        {
            List<string> r = new List<string>();
            List<Found> all = Find(m), holes = all.FindAll(delegate(Found f) { return f.Hole; }), pins = all.FindAll(delegate(Found f) { return !f.Hole; });
            foreach (List<Found> l in new[] { holes, pins }) l.Sort(delegate(Found a, Found b) { int c = b.Wide.CompareTo(a.Wide); return Math.Abs(a.Wide - b.Wide) > 0.01 ? c : a.Mid.X != b.Mid.X ? a.Mid.X.CompareTo(b.Mid.X) : a.Mid.Y != b.Mid.Y ? a.Mid.Y.CompareTo(b.Mid.Y) : a.Mid.Z.CompareTo(b.Mid.Z); });
            if (holes.Count > 0) r.Add("round holes, width first: " + Say(holes, true));
            if (pins.Count > 0) r.Add("round pins and discs: " + Say(pins, false));
            return r;
        }
    }
}
