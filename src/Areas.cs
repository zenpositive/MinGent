using System;
using System.Collections.Generic;
using System.Drawing;

namespace MinGent.Workspace
{
    static class Areas
    {
        public static float[] Coarse(Photo p, double[] box, out string problem)
        {
            float[] a = Once(p, box, out problem);
            if (a == null || box != null) return a;
            int w = p.W, x0 = w, y0 = p.H, x1 = 0, y1 = 0;
            for (int y = 0; y < p.H; y++) for (int x = 0; x < w; x++) if (a[y * w + x] > 0.5f) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            if (x1 <= x0 || y1 <= y0) return a;
            int mx = (x1 - x0) * 9 / 100 + 4, my = (y1 - y0) * 9 / 100 + 4;
            x0 = Math.Max(0, x0 - mx); y0 = Math.Max(0, y0 - my); x1 = Math.Min(w, x1 + 1 + mx); y1 = Math.Min(p.H, y1 + 1 + my);
            int cw = x1 - x0, ch = y1 - y0;
            if ((long)cw * ch > (long)w * p.H * 82 / 100 || cw < 24 || ch < 24) return a;
            string bad;
            float[] b = Once(p.Part(x0, y0, cw, ch), null, out bad);
            if (b == null) return a;
            float[] was = Plane.Part(a, w, p.H, x0, y0, cw, ch), lost = new float[cw * ch];
            double both = 0, any = 0;
            for (int i = 0; i < b.Length; i++) { if (b[i] > 0.5f && was[i] > 0.5f) both++; if (b[i] > 0.5f || was[i] > 0.5f) any++; lost[i] = Math.Max(0, was[i] - b[i]); }
            if (both < any * 0.6) return a;
            float[] wide = Plane.Box(lost, cw, ch, Math.Max(2, Math.Max(cw, ch) / 130));
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                {
                    int i = y * cw + x;
                    float k = Math.Max(0, Math.Min(1, (wide[i] - 0.22f) / 0.25f));
                    a[(y0 + y) * w + x0 + x] = Math.Min(1, b[i] + lost[i] * k);
                }
            return a;
        }

        static float[] Once(Photo p, double[] box, out string problem)
        {
            problem = null;
            const int S = 1024;
            int x0 = 0, y0 = 0, x1 = p.W, y1 = p.H;
            if (box != null)
            {
                double pad = Math.Max(3, Math.Min(12, Math.Max(box[2], box[3]) * 0.18));
                x0 = (int)Math.Max(0, (box[0] - pad) * p.W / 100); y0 = (int)Math.Max(0, (box[1] - pad) * p.H / 100);
                x1 = (int)Math.Min(p.W, (box[0] + box[2] + pad) * p.W / 100); y1 = (int)Math.Min(p.H, (box[1] + box[3] + pad) * p.H / 100);
                if (x1 - x0 < 8 || y1 - y0 < 8) { problem = "that box is too small"; return null; }
            }
            Photo part = x1 - x0 == p.W && y1 - y0 == p.H ? p : p.Part(x0, y0, x1 - x0, y1 - y0);
            Photo s = part.Size(S, S);
            float[] x = new float[3 * S * S];
            for (int i = 0; i < S * S; i++) { x[i] = Photo.Code(s.R[i]) / 255 - 0.5f; x[S * S + i] = Photo.Code(s.G[i]) / 255 - 0.5f; x[2 * S * S + i] = Photo.Code(s.B[i]) / 255 - 0.5f; }
            float[] m = Nets.Run(Nets.Subject, x, 1, 3, S, S);
            float lo = float.MaxValue, hi = 0;
            foreach (float v in m) { if (v < lo) lo = v; if (v > hi) hi = v; }
            if (hi < 0.35f) { problem = "nothing stands out clearly enough to cut it out"; return null; }
            for (int i = 0; i < m.Length; i++) m[i] = (m[i] - lo) / (hi - lo);
            m = Plane.Size(m, S, S, x1 - x0, y1 - y0);
            for (int i = 0; i < m.Length; i++) m[i] = Math.Max(0, Math.Min(1, m[i]));
            if (part == p) return m;
            float[] r = new float[p.W * p.H];
            double bx0 = box[0] * p.W / 100, by0 = box[1] * p.H / 100, bx1 = (box[0] + box[2]) * p.W / 100, by1 = (box[1] + box[3]) * p.H / 100, soft = Math.Max(2, Math.Min(p.W, p.H) * 0.012);
            for (int y = y0; y < y1; y++)
                for (int xx = x0; xx < x1; xx++)
                {
                    double off = Math.Max(Math.Max(bx0 - xx, xx - bx1), Math.Max(by0 - y, y - by1)), k = off <= 0 ? 1 : Math.Max(0, 1 - off / soft);
                    r[y * p.W + xx] = (float)(m[(y - y0) * (x1 - x0) + xx - x0] * k);
                }
            return r;
        }

        public static float[] Clean(float[] m, int w, int h, double[] at, int only, List<double[]> boxes)
        {
            int s = Math.Max(1, Math.Max(w, h) / 700), W, H;
            float[] less = Plane.Less(m, w, h, s, out W, out H);
            List<Matte.Piece> found = new List<Matte.Piece>();
            int[] name = Matte.Pieces(less, W, H, 0.4f, found);
            int most = 0;
            foreach (Matte.Piece q in found) most = Math.Max(most, q.Count);
            List<Matte.Piece> keep = found.FindAll(delegate(Matte.Piece q) { return q.Count * 22 >= most && q.Count > 6; });
            keep.Sort(delegate(Matte.Piece a, Matte.Piece b) { return b.Count.CompareTo(a.Count); });
            if (boxes != null) foreach (Matte.Piece q in keep) if (boxes.Count < 9) boxes.Add(new[] { q.X0 * 100.0 / W, q.Y0 * 100.0 / H, (q.X1 - q.X0 + 1) * 100.0 / W, (q.Y1 - q.Y0 + 1) * 100.0 / H });
            if (at != null)
            {
                int ax = (int)Math.Max(0, Math.Min(W - 1, at[0] * W / 100)), ay = (int)Math.Max(0, Math.Min(H - 1, at[1] * H / 100)), id = name[ay * W + ax];
                if (id == 0) { double best = double.MaxValue; foreach (Matte.Piece q in keep) { double dx = Math.Max(0, Math.Max(q.X0 - ax, ax - q.X1)), dy = Math.Max(0, Math.Max(q.Y0 - ay, ay - q.Y1)), d = dx * dx + dy * dy; if (d < best) { best = d; id = q.Id; } } }
                keep = keep.FindAll(delegate(Matte.Piece q) { return q.Id == id; });
            }
            else if (only > 0 && only <= keep.Count) keep = new List<Matte.Piece> { keep[only - 1] };
            HashSet<int> ids = new HashSet<int>();
            foreach (Matte.Piece q in keep) ids.Add(q.Id);
            float[] own = new float[W * H];
            for (int i = 0; i < own.Length; i++) own[i] = ids.Contains(name[i]) ? 1 : 0;
            own = Plane.Box(own, W, H, Math.Max(2, Math.Max(W, H) / 110));
            float[] r = new float[m.Length];
            Photo.Rows(h, delegate(int y0, int y1) { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) r[y * w + x] = m[y * w + x] * Math.Min(1, 4 * Plane.At(own, W, H, (x + 0.5) / s - 0.5, (y + 0.5) / s - 0.5)); });
            return r;
        }

        public static float[] Box(int w, int h, double[] b, bool round, double feather)
        {
            float[] m = new float[w * h];
            double x0 = b[0] * w / 100, y0 = b[1] * h / 100, x1 = (b[0] + b[2]) * w / 100, y1 = (b[1] + b[3]) * h / 100, soft = Math.Max(0.7, feather * Math.Min(w, h) / 100), cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, rx = Math.Max(1, (x1 - x0) / 2), ry = Math.Max(1, (y1 - y0) / 2);
            Photo.Rows(h, delegate(int a, int z)
            {
                for (int y = a; y < z; y++)
                    for (int x = 0; x < w; x++)
                    {
                        double u = x + 0.5, v = y + 0.5, off;
                        if (round) { double q = Math.Sqrt((u - cx) * (u - cx) / (rx * rx) + (v - cy) * (v - cy) / (ry * ry)); off = (q - 1) * Math.Min(rx, ry); }
                        else off = Math.Max(Math.Max(x0 - u, u - x1), Math.Max(y0 - v, v - y1));
                        double t = Math.Max(0, Math.Min(1, 0.5 - off / soft));
                        m[y * w + x] = (float)(t * t * (3 - 2 * t));
                    }
            });
            return m;
        }

        public static float[] Stroke(int w, int h, double x0, double y0, double x1, double y1, double r)
        {
            float[] m = new float[w * h];
            double dx = x1 - x0, dy = y1 - y0, len = Math.Max(1e-6, dx * dx + dy * dy);
            for (int y = (int)Math.Max(0, Math.Min(y0, y1) - r - 1); y <= Math.Min(h - 1, Math.Max(y0, y1) + r + 1); y++)
                for (int x = (int)Math.Max(0, Math.Min(x0, x1) - r - 1); x <= Math.Min(w - 1, Math.Max(x0, x1) + r + 1); x++)
                {
                    double t = Math.Max(0, Math.Min(1, ((x + 0.5 - x0) * dx + (y + 0.5 - y0) * dy) / len)), u = x + 0.5 - x0 - dx * t, v = y + 0.5 - y0 - dy * t;
                    if (u * u + v * v <= r * r) m[y * w + x] = 1;
                }
            return m;
        }

        public static float[] ShadowOf(Photo p, float[] m, int x0, int y0, int x1, int y1)
        {
            float[] r = new float[p.W * p.H];
            int px = Math.Max(4, (x1 - x0) / 4), py = Math.Max(4, (y1 - y0) / 4), ax = Math.Max(0, x0 - px), ay = Math.Max(0, y0 - py), bx = Math.Min(p.W, x1 + px), by = Math.Min(p.H, y1 + py);
            Photo part = p.Part(ax, ay, bx - ax, by - ay), s = part.Within(420);
            int w = s.W, h = s.H;
            double k = (double)w / part.W;
            float[] mask = Plane.Size(Plane.Part(m, p.W, p.H, ax, ay, bx - ax, by - ay), part.W, part.H, w, h), l = s.Light(), hole = new float[w * h];
            for (int i = 0; i < l.Length; i++) l[i] = Photo.Code(l[i]) / 255;
            l = Plane.Soft(l, w, h, 1.6);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { double u = x / k + ax, v = y / k + ay; hole[y * w + x] = u >= x0 && u < x1 && v >= y0 && v < y1 ? 1 : 0; }
            float[] would = Plane.Soft(Fill.Membrane(l, hole, w, h), w, h, 3), dark = new float[w * h], near = Plane.Box(mask, w, h, 4);
            for (int i = 0; i < l.Length; i++) dark[i] = hole[i] > 0 && mask[i] < 0.5f && l[i] < would[i] * 0.82f - 0.01f ? 1 : 0;
            List<Matte.Piece> found = new List<Matte.Piece>();
            int[] name = Matte.Pieces(dark, w, h, 0.5f, found);
            Dictionary<int, int> touch = new Dictionary<int, int>();
            for (int i = 0; i < name.Length; i++) if (name[i] > 0 && near[i] > 0.02f) { int c; touch.TryGetValue(name[i], out c); touch[name[i]] = c + 1; }
            HashSet<int> keep = new HashSet<int>();
            foreach (Matte.Piece q in found) if (q.Count > 12 && touch.ContainsKey(q.Id) && touch[q.Id] >= Math.Min(6, q.Count / 12.0)) keep.Add(q.Id);
            float[] own = new float[w * h];
            for (int i = 0; i < own.Length; i++) own[i] = keep.Contains(name[i]) ? 1 : 0;
            own = Plane.Box(own, w, h, 2);
            for (int y = ay; y < by; y++) for (int x = ax; x < bx; x++) if (Plane.At(own, w, h, (x - ax + 0.5) * k - 0.5, (y - ay + 0.5) * k - 0.5) > 0.15f) r[y * p.W + x] = 1;
            return r;
        }

        public static float[] Side(int w, int h, string side, double share)
        {
            float[] m = new float[w * h];
            double s = Math.Max(0.02, Math.Min(1, share / 100));
            Photo.Rows(h, delegate(int a, int z)
            {
                for (int y = a; y < z; y++)
                    for (int x = 0; x < w; x++)
                    {
                        double d = side == "top" ? (y + 0.5) / h : side == "bottom" ? 1 - (y + 0.5) / h : side == "left" ? (x + 0.5) / w : 1 - (x + 0.5) / w, t = Math.Max(0, Math.Min(1, 1 - d / s));
                        m[y * w + x] = (float)(t * t * (3 - 2 * t));
                    }
            });
            return m;
        }

        public static float[] Tones(Photo p, bool dark)
        {
            float[] l = p.Light(), m = new float[l.Length];
            for (int i = 0; i < l.Length; i++) { float t = Photo.Code(l[i]) / 255, q = dark ? (0.5f - t) / 0.35f : (t - 0.5f) / 0.35f; q = Math.Max(0, Math.Min(1, q)); m[i] = q * q * (3 - 2 * q); }
            return Plane.Soft(m, p.W, p.H, Math.Max(1, Math.Max(p.W, p.H) / 400.0));
        }

        public static float[] Faces(Photo p, List<double[]> faces)
        {
            float[] m = new float[p.W * p.H];
            foreach (double[] f in faces)
            {
                float[] one = Box(p.W, p.H, new[] { f[0] - f[2] * 0.12, f[1] - f[3] * 0.28, f[2] * 1.24, f[3] * 1.45 }, true, Math.Min(f[2] * p.W, f[3] * p.H) / Math.Min(p.W, p.H) * 0.5);
                for (int i = 0; i < m.Length; i++) m[i] = Math.Max(m[i], one[i]);
            }
            return m;
        }

        public static float[] Sky(Photo p)
        {
            Photo s = p.Within(360);
            int w = s.W, h = s.H, n = w * h;
            float[] l = new float[n], a = new float[n], b = new float[n];
            for (int i = 0; i < n; i++) { float x, y, z; Develop.Lab(s.R[i], s.G[i], s.B[i], out x, out y, out z); l[i] = x; a[i] = y; b[i] = z; }
            float[] sl = Plane.Soft(l, w, h, 1.2), rough = new float[n];
            for (int i = 0; i < n; i++) rough[i] = Math.Abs(l[i] - sl[i]);
            rough = Plane.Box(rough, w, h, 2);
            bool[] sky = new bool[n];
            Queue<int> q = new Queue<int>();
            Func<int, bool> could = delegate(int i) { double c = Math.Sqrt(a[i] * a[i] + b[i] * b[i]); bool blue = b[i] < 0.012 && a[i] < 0.045, pale = c < 0.05 && l[i] > 0.62, warm = l[i] > 0.6 && b[i] > 0 && i / w < h * 0.7; return rough[i] < 0.02f && l[i] > 0.34f && (blue || pale || warm); };
            for (int x = 0; x < w; x++) for (int y = 0; y < Math.Max(2, h / 40); y++) if (could(y * w + x)) { sky[y * w + x] = true; q.Enqueue(y * w + x); }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w, y = i / w;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int o = ny * w + nx;
                    if (sky[o] || !could(o)) continue;
                    double d = Math.Abs(sl[o] - sl[i]) + 1.5 * (Math.Abs(a[o] - a[i]) + Math.Abs(b[o] - b[i]));
                    if (d > 0.035) continue;
                    sky[o] = true;
                    q.Enqueue(o);
                }
            }
            float[] m = new float[n];
            int count = 0;
            for (int i = 0; i < n; i++) if (sky[i]) { m[i] = 1; count++; }
            if (count < n / 40) return null;
            m = Plane.Box(m, w, h, 2);
            for (int i = 0; i < n; i++) m[i] = m[i] > 0.42f ? 1 : 0;
            m = Plane.Size(Plane.Soft(m, w, h, 0.7), w, h, p.W, p.H);
            float[] g = p.B;
            float[] guide = new float[p.W * p.H];
            for (int i = 0; i < guide.Length; i++) guide[i] = Photo.Code(g[i]) / 255;
            m = Plane.Follow(guide, m, p.W, p.H, Math.Max(3, Math.Max(p.W, p.H) / 90), 0.0012);
            for (int i = 0; i < m.Length; i++) m[i] = Math.Max(0, Math.Min(1, (m[i] - 0.12f) / 0.76f));
            return m;
        }
    }
}
