using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    public sealed class Water
    {
        sealed class Span
        {
            public double Low, High, Level = double.MaxValue;
            public bool Wet;
            public int X, Y, Pool = -1;
        }

        public sealed class Puddle
        {
            public double Volume, Deep;
            public Vec3 At;
        }

        public readonly List<Puddle> Puddles = new List<Puddle>();
        public double Volume;

        static readonly Regex Wetted = new Regex(@"\b(?:soap|drain\w*|rain\w*|water\w*|rins\w+|puddles?|gutters?|planters?|drip\w*|shower|sink|outdoors?|bird ?bath|bird ?feeder)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool Matters(string text) { return Wetted.IsMatch(text ?? ""); }

        static readonly Regex Hangs = new Regex(@"\bwall[- ]?(?:mount\w*|screws?|plugs?|hung|box)\b|\b(?:on|to|against|onto|from) (?:the|a|an|your)(?: outside| outdoor| house| garage)? wall\b|\boutside wall\b|\bhangs?\b|\bhanging\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Told(Mesh m, string text)
        {
            int back = Hangs.IsMatch(text ?? "") ? ModelPhoto.Back(new List<PartBody> { new PartBody { Name = "model", Mesh = m } }) : 2;
            if (back != 5 && back != 4) return Of(m).Says("as it stands here", delegate(Vec3 p) { return p; });
            Mesh hung = ModelPhoto.Hung(m, back), wall;
            Box3 b = hung.Bounds;
            wall = Solid.Cube(b.Size.X + 20, 4, b.Size.Z + 20, true).ToMesh();
            Vec3 to = new Vec3(b.Center.X, b.Max.Y + 2, b.Center.Z) - wall.Bounds.Center;
            int from = hung.Vertices.Count;
            foreach (Vec3 v in wall.Vertices) hung.Vertices.Add(v + to);
            foreach (int[] t in wall.Triangles) hung.Triangles.Add(new[] { t[0] + from, t[1] + from, t[2] + from });
            return Of(hung).Says("hanging on the wall by its flat back at z=" + ModelCheck.Mm(back == 5 ? m.Bounds.Min.Z : m.Bounds.Max.Z) + ", +y up,", delegate(Vec3 p) { return back == 5 ? new Vec3(p.X, p.Z, -p.Y) : new Vec3(-p.X, p.Z, p.Y); });
        }

        public static Water Of(Mesh m)
        {
            Water w = new Water();
            Box3 b = m.Bounds;
            double wide = Math.Max(b.Size.X, b.Size.Y), step = Math.Max(0.4, Math.Min(3, wide / 220));
            int nx = (int)Math.Ceiling(b.Size.X / step) + 3, ny = (int)Math.Ceiling(b.Size.Y / step) + 3;
            double ox = b.Min.X - 1.37 * step, oy = b.Min.Y - 1.41 * step;
            List<KeyValuePair<double, int>>[] hits = new List<KeyValuePair<double, int>>[nx * ny];
            foreach (int[] t in m.Triangles)
            {
                Vec3 p = m.Vertices[t[0]], q = m.Vertices[t[1]], r = m.Vertices[t[2]];
                double area = (q.X - p.X) * (r.Y - p.Y) - (r.X - p.X) * (q.Y - p.Y);
                if (Math.Abs(area) < 1e-12) continue;
                int x0 = Math.Max(0, (int)Math.Ceiling((Math.Min(p.X, Math.Min(q.X, r.X)) - ox) / step)), x1 = Math.Min(nx - 1, (int)Math.Floor((Math.Max(p.X, Math.Max(q.X, r.X)) - ox) / step));
                int y0 = Math.Max(0, (int)Math.Ceiling((Math.Min(p.Y, Math.Min(q.Y, r.Y)) - oy) / step)), y1 = Math.Min(ny - 1, (int)Math.Floor((Math.Max(p.Y, Math.Max(q.Y, r.Y)) - oy) / step));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        double u = ox + x * step, v = oy + y * step;
                        double a = ((q.X - u) * (r.Y - v) - (r.X - u) * (q.Y - v)) / area, c = ((r.X - u) * (p.Y - v) - (p.X - u) * (r.Y - v)) / area, d = 1 - a - c;
                        if (a < 0 || c < 0 || d < 0) continue;
                        int k = y * nx + x;
                        if (hits[k] == null) hits[k] = new List<KeyValuePair<double, int>>(4);
                        hits[k].Add(new KeyValuePair<double, int>(a * p.Z + c * q.Z + d * r.Z, area > 0 ? -1 : 1));
                    }
            }
            List<Span>[] air = new List<Span>[nx * ny];
            for (int k = 0; k < air.Length; k++)
            {
                List<Span> l = air[k] = new List<Span>(2);
                double low = double.MinValue;
                int depth = 0;
                if (hits[k] != null)
                {
                    hits[k].Sort(delegate(KeyValuePair<double, int> p, KeyValuePair<double, int> q) { int c = p.Key.CompareTo(q.Key); return c != 0 ? c : q.Value.CompareTo(p.Value); });
                    foreach (KeyValuePair<double, int> h in hits[k])
                    {
                        int was = depth;
                        depth += h.Value;
                        if (was <= 0 && depth > 0) { if (h.Key - low > 0.05) l.Add(new Span { Low = low, High = h.Key, X = k % nx, Y = k / nx }); }
                        else if (was > 0 && depth <= 0) low = h.Key;
                    }
                }
                l.Add(new Span { Low = low, High = double.MaxValue, X = k % nx, Y = k / nx });
            }
            SortedDictionary<double, List<Span>> heap = new SortedDictionary<double, List<Span>>();
            Action<Span, double> reach = delegate(Span s, double level)
            {
                if (level >= s.Level) return;
                s.Level = level;
                List<Span> l;
                if (!heap.TryGetValue(level, out l)) heap[level] = l = new List<Span>();
                l.Add(s);
            };
            foreach (List<Span> l in air) foreach (Span s in l) if (s.Low == double.MinValue) reach(s, double.MinValue);
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            while (heap.Count > 0)
            {
                double level = 0;
                List<Span> now = null;
                foreach (KeyValuePair<double, List<Span>> kv in heap) { level = kv.Key; now = kv.Value; break; }
                heap.Remove(level);
                foreach (Span s in now)
                {
                    if (s.Level != level) continue;
                    for (int i = 0; i < 4; i++)
                    {
                        int x = s.X + dx[i], y = s.Y + dy[i];
                        if (x < 0 || y < 0 || x >= nx || y >= ny) continue;
                        foreach (Span o in air[y * nx + x])
                        {
                            double sill = Math.Max(s.Low, o.Low);
                            if (sill < Math.Min(s.High, o.High) - 0.05) reach(o, Math.Max(level, sill));
                        }
                    }
                }
            }
            Queue<Span> run = new Queue<Span>();
            foreach (List<Span> l in air) { Span s = l[l.Count - 1]; if (s.Level < double.MaxValue) { s.Wet = true; run.Enqueue(s); } }
            while (run.Count > 0)
            {
                Span s = run.Dequeue();
                double stand = Math.Max(s.Low, s.Level);
                for (int i = 0; i < 4; i++)
                {
                    int x = s.X + dx[i], y = s.Y + dy[i];
                    if (x < 0 || y < 0 || x >= nx || y >= ny) continue;
                    foreach (Span o in air[y * nx + x])
                    {
                        double sill = Math.Max(s.Low, o.Low);
                        if (o.Wet || o.Level == double.MaxValue || sill >= Math.Min(s.High, o.High) - 0.05 || sill > stand + 1e-6) continue;
                        o.Wet = true;
                        run.Enqueue(o);
                    }
                }
            }
            int pools = 0;
            foreach (List<Span> l in air)
                foreach (Span first in l)
                {
                    if (first.Pool >= 0 || Deep(first) < 0.3) continue;
                    Puddle p = new Puddle();
                    double sx = 0, sy = 0, floor = double.MaxValue;
                    first.Pool = pools;
                    run.Enqueue(first);
                    while (run.Count > 0)
                    {
                        Span s = run.Dequeue();
                        double deep = Deep(s), v = deep * step * step;
                        p.Volume += v;
                        if (deep > p.Deep) p.Deep = deep;
                        sx += v * (ox + s.X * step);
                        sy += v * (oy + s.Y * step);
                        floor = Math.Min(floor, s.Low);
                        for (int i = 0; i < 4; i++)
                        {
                            int x = s.X + dx[i], y = s.Y + dy[i];
                            if (x < 0 || y < 0 || x >= nx || y >= ny) continue;
                            foreach (Span o in air[y * nx + x]) if (o.Pool < 0 && Deep(o) >= 0.3 && Math.Max(s.Low, o.Low) < Math.Min(s.High, o.High)) { o.Pool = pools; run.Enqueue(o); }
                        }
                    }
                    pools++;
                    if (p.Volume < 150) continue;
                    p.At = new Vec3(sx / p.Volume, sy / p.Volume, floor);
                    w.Puddles.Add(p);
                    w.Volume += p.Volume;
                }
            w.Puddles.Sort(delegate(Puddle p, Puddle q) { return q.Volume.CompareTo(p.Volume); });
            return w;
        }

        static double Deep(Span s) { return !s.Wet || s.Level == double.MaxValue || s.Level <= s.Low ? 0 : Math.Min(s.High, s.Level) - s.Low; }

        static string Ml(double mm3) { double v = mm3 / 1000; return (v < 10 ? Math.Round(v, 1) : Math.Round(v)).ToString(CultureInfo.InvariantCulture) + " ml"; }

        public string Says(string how, Func<Vec3, Vec3> home)
        {
            int drops = Puddles.RemoveAll(delegate(Puddle p) { return p.Volume < 500; });
            if (Puddles.Count == 0) return "water poured over it " + how + (drops == 0 ? " all runs off, nothing stays" : " runs off, only drops stay");
            List<string> l = new List<string>();
            foreach (Puddle p in Puddles) if (l.Count < 4) l.Add(Ml(p.Volume) + ", up to " + ModelCheck.Mm(p.Deep) + " mm deep, around " + ModelCheck.P(home(p.At)));
            return "water poured over it " + how + " stays in " + (Puddles.Count == 1 ? "one place: " : Puddles.Count + " places: ") + string.Join("; ", l.ToArray()) + (Puddles.Count > l.Count ? "; and smaller ones" : "") + ". The rest runs off";
        }
    }
}
