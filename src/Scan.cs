using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    static class Scan
    {
        static double[] Solve(double[,] m)
        {
            const int n = 8;
            for (int c = 0; c < n; c++)
            {
                int p = c;
                for (int r = c + 1; r < n; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[p, c])) p = r;
                if (Math.Abs(m[p, c]) < 1e-12) return null;
                if (p != c) for (int k = 0; k <= n; k++) { double t = m[c, k]; m[c, k] = m[p, k]; m[p, k] = t; }
                for (int r = 0; r < n; r++)
                {
                    if (r == c) continue;
                    double f = m[r, c] / m[c, c];
                    if (f != 0) for (int k = c; k <= n; k++) m[r, k] -= f * m[c, k];
                }
            }
            double[] x = new double[9];
            for (int i = 0; i < n; i++) x[i] = m[i, n] / m[i, i];
            x[8] = 1;
            return x;
        }

        public static double[] Map(double[] from, double[] to)
        {
            double[,] m = new double[8, 9];
            for (int i = 0; i < 4; i++)
            {
                double x = from[i * 2], y = from[i * 2 + 1], u = to[i * 2], v = to[i * 2 + 1];
                m[i * 2, 0] = x; m[i * 2, 1] = y; m[i * 2, 2] = 1; m[i * 2, 6] = -u * x; m[i * 2, 7] = -u * y; m[i * 2, 8] = u;
                m[i * 2 + 1, 3] = x; m[i * 2 + 1, 4] = y; m[i * 2 + 1, 5] = 1; m[i * 2 + 1, 6] = -v * x; m[i * 2 + 1, 7] = -v * y; m[i * 2 + 1, 8] = v;
            }
            return Solve(m);
        }

        static double Long(double[] c, int a, int b) { double x = c[a * 2] - c[b * 2], y = c[a * 2 + 1] - c[b * 2 + 1]; return Math.Sqrt(x * x + y * y); }

        static double[] Cross(double[] a, double[] b) { return new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] }; }
        static double Dot(double[] a, double[] b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }

        static double Ratio(double[] c, int W, int H)
        {
            double plain = (Long(c, 0, 1) + Long(c, 3, 2)) / Math.Max(1, Long(c, 0, 3) + Long(c, 1, 2)), size = Math.Max(W, H), u0 = W / 2.0, v0 = H / 2.0;
            Func<int, double[]> at = delegate(int i) { return new[] { (c[i * 2] - u0) / size, (c[i * 2 + 1] - v0) / size, 1.0 }; };
            double[] m1 = at(0), m2 = at(1), m4 = at(2), m3 = at(3), d = Cross(m1, m4);
            double k2 = Dot(d, m3) / Dot(Cross(m2, m4), m3), k3 = Dot(d, m2) / Dot(Cross(m3, m4), m2);
            double[] n2 = new double[3], n3 = new double[3];
            for (int i = 0; i < 3; i++) { n2[i] = k2 * m2[i] - m1[i]; n3[i] = k3 * m3[i] - m1[i]; }
            double found = 0;
            if (Math.Abs(n2[2]) > 0.02 && Math.Abs(n3[2]) > 0.02)
            {
                double f2 = -(n2[0] * n3[0] + n2[1] * n3[1]) / (n2[2] * n3[2]);
                if (f2 > 0.25 && f2 < 9) found = Math.Sqrt(((n2[0] * n2[0] + n2[1] * n2[1]) / f2 + n2[2] * n2[2]) / ((n3[0] * n3[0] + n3[1] * n3[1]) / f2 + n3[2] * n3[2]));
            }
            if (found <= 0)
            {
                const double f2 = 0.72;
                found = Math.Sqrt(((n2[0] * n2[0] + n2[1] * n2[1]) / f2 + n2[2] * n2[2]) / ((n3[0] * n3[0] + n3[1] * n3[1]) / f2 + n3[2] * n3[2]));
            }
            if (double.IsNaN(found) || found < plain * 0.6 || found > plain * 1.7) found = plain;
            foreach (double r in new[] { 1 / Math.Sqrt(2), Math.Sqrt(2), 8.5 / 11, 11 / 8.5, 85.6 / 53.98, 53.98 / 85.6, 1 }) if (Math.Abs(found / r - 1) < 0.035) return r;
            return found;
        }

        public static Photo Flat(Photo p, double[] c, int w, int h)
        {
            if (w < 1 || h < 1)
            {
                double wide = Math.Max(Long(c, 0, 1), Long(c, 3, 2)), high = Math.Max(Long(c, 0, 3), Long(c, 1, 2)), r = Ratio(c, p.W, p.H);
                if (wide / Math.Max(1, high) > r) high = wide / r; else wide = high * r;
                double most = Math.Sqrt(40e6 / Math.Max(1, wide * high));
                if (most < 1) { wide *= most; high *= most; }
                w = Math.Max(8, (int)Math.Round(wide));
                h = Math.Max(8, (int)Math.Round(high));
            }
            double[] m = Map(new double[] { 0, 0, w, 0, w, h, 0, h }, c);
            if (m == null) throw new StudioProblem("those four corners lie on one line");
            return p.Warp(w, h, delegate(double x, double y) { double z = m[6] * x + m[7] * y + 1; return new[] { (m[0] * x + m[1] * y + m[2]) / z, (m[3] * x + m[4] * y + m[5]) / z }; }, false);
        }

        static double Turn(double[] o, double[] a, double[] b) { return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]); }

        static List<double[]> Hull(List<double[]> pts)
        {
            pts.Sort(delegate(double[] a, double[] b) { int k = a[0].CompareTo(b[0]); return k != 0 ? k : a[1].CompareTo(b[1]); });
            List<double[]> h = new List<double[]>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                foreach (double[] p in pts)
                {
                    while (h.Count >= start + 2 && Turn(h[h.Count - 2], h[h.Count - 1], p) <= 0) h.RemoveAt(h.Count - 1);
                    h.Add(p);
                }
                h.RemoveAt(h.Count - 1);
                pts.Reverse();
            }
            return h;
        }

        static double[] Meet(double[] a, double[] b, double[] c, double[] d)
        {
            double x1 = b[0] - a[0], y1 = b[1] - a[1], x2 = d[0] - c[0], y2 = d[1] - c[1], det = x1 * y2 - y1 * x2;
            if (Math.Abs(det) < 1e-9) return null;
            double t = ((c[0] - a[0]) * y2 - (c[1] - a[1]) * x2) / det;
            return new[] { a[0] + x1 * t, a[1] + y1 * t };
        }

        static List<double[]> Four(List<double[]> h)
        {
            List<double[]> q = new List<double[]>(h);
            while (q.Count > 4)
            {
                double least = double.MaxValue;
                int at = -1;
                double[] put = null;
                for (int i = 0; i < q.Count; i++)
                {
                    double[] a = q[(i + q.Count - 1) % q.Count], b = q[i], c = q[(i + 1) % q.Count], d = q[(i + 2) % q.Count], x = Meet(a, b, d, c);
                    if (x == null) continue;
                    double ahead = (x[0] - b[0]) * (b[0] - a[0]) + (x[1] - b[1]) * (b[1] - a[1]), back = (x[0] - c[0]) * (c[0] - d[0]) + (x[1] - c[1]) * (c[1] - d[1]);
                    if (ahead < 0 || back < 0) continue;
                    double area = Math.Abs(Turn(b, c, x)) / 2;
                    if (area < least) { least = area; at = i; put = x; }
                }
                if (at < 0) return null;
                int next = (at + 1) % q.Count;
                q[at] = put;
                q.RemoveAt(next);
            }
            return q.Count == 4 ? q : null;
        }

        public static double[] Corners(Photo p, float[] mask)
        {
            Photo s = p.Within(560);
            int w = s.W, h = s.H, n = w * h;
            float[] m = null;
            if (mask != null) { m = Plane.Size(mask, p.W, p.H, w, h); double[] first = Find(m, p, s); if (first != null) return first; }
            float[] l = s.Light(), t = new float[n];
            for (int i = 0; i < n; i++)
            {
                float a = Photo.Code(l[i]) / 255, big = Math.Max(s.R[i], Math.Max(s.G[i], s.B[i])), low = Math.Min(s.R[i], Math.Min(s.G[i], s.B[i]));
                t[i] = a - 0.35f * (Photo.Code(big) - Photo.Code(low)) / 255;
            }
            t = Plane.Soft(t, w, h, 2);
            int[] bins = new int[256];
            foreach (float v in t) bins[(int)Math.Max(0, Math.Min(255, v * 255))]++;
            double all = 0, sum = 0, best = 0, line = 0.5;
            for (int i = 0; i < 256; i++) sum += i * (double)bins[i];
            double left = 0, part = 0;
            for (int i = 0; i < 256; i++)
            {
                all += bins[i];
                left = all;
                part += i * (double)bins[i];
                if (left < 1 || n - left < 1) continue;
                double a = part / left, b = (sum - part) / (n - left), v = left * (n - left) * (a - b) * (a - b);
                if (v > best) { best = v; line = i / 255.0; }
            }
            m = new float[n];
            for (int i = 0; i < n; i++) m[i] = t[i] > line ? 1 : 0;
            return Find(m, p, s);
        }

        static double[] Find(float[] m, Photo p, Photo s)
        {
            int w = s.W, h = s.H, n = w * h;
            List<Matte.Piece> found = new List<Matte.Piece>();
            int[] name = Matte.Pieces(m, w, h, 0.5f, found);
            Matte.Piece big = null;
            foreach (Matte.Piece q in found) if (big == null || q.Count > big.Count) big = q;
            if (big == null || big.Count < n * 0.06) return null;
            List<double[]> rim = new List<double[]>();
            int edge = 0;
            for (int y = 0; y < h; y++)
            {
                int x0 = -1, x1 = -1;
                for (int x = 0; x < w; x++) if (name[y * w + x] == big.Id) { if (x0 < 0) x0 = x; x1 = x; }
                if (x0 < 0) continue;
                rim.Add(new double[] { x0, y }); rim.Add(new double[] { x1 + 1, y }); rim.Add(new double[] { x0, y + 1 }); rim.Add(new double[] { x1 + 1, y + 1 });
                if (x0 <= 1) edge++;
                if (x1 >= w - 2) edge++;
            }
            if (edge > h * 1.5) return null;
            List<double[]> four = Four(Hull(rim));
            if (four == null) return null;
            double area = 0;
            for (int i = 0; i < 4; i++) { double[] a = four[i], b = four[(i + 1) % 4]; area += a[0] * b[1] - a[1] * b[0]; }
            area = Math.Abs(area) / 2;
            if (big.Count < area * 0.8 || area > n * 0.985) return null;
            double cx = 0, cy = 0;
            foreach (double[] q in four) { cx += q[0] / 4; cy += q[1] / 4; }
            four.Sort(delegate(double[] a, double[] b) { return Math.Atan2(a[1] - cy, a[0] - cx).CompareTo(Math.Atan2(b[1] - cy, b[0] - cx)); });
            int start = 0;
            double least = double.MaxValue;
            for (int i = 0; i < 4; i++) { double v = four[i][0] / w + four[i][1] / h; if (v < least) { least = v; start = i; } }
            double k = (double)p.W / w, kk = (double)p.H / h;
            double[][] c = new double[4][];
            for (int i = 0; i < 4; i++) c[i] = new[] { four[(start + i) % 4][0] * k, four[(start + i) % 4][1] * kk };
            float[] l = p.Light();
            Photo.Rows(p.H, delegate(int y0, int y1) { for (int i = y0 * p.W; i < y1 * p.W; i++) l[i] = Photo.Code(l[i]); });
            for (int round = 0; round < 2; round++)
            {
                double reach = Math.Max(p.W, p.H) * (round == 0 ? 0.014 : 0.005);
                double[][] a = new double[4][], b = new double[4][];
                for (int i = 0; i < 4; i++) Line(l, p.W, p.H, c[i], c[(i + 1) % 4], reach, out a[i], out b[i]);
                double[][] made = new double[4][];
                bool good = true;
                for (int i = 0; i < 4; i++)
                {
                    int before = (i + 3) % 4;
                    made[i] = Meet(a[before], b[before], a[i], b[i]);
                    if (made[i] == null || Math.Abs(made[i][0] - c[i][0]) > reach * 4 || Math.Abs(made[i][1] - c[i][1]) > reach * 4) good = false;
                }
                if (good) c = made;
            }
            double[] r = new double[8];
            for (int i = 0; i < 4; i++) { r[i * 2] = Math.Max(0, Math.Min(p.W, c[i][0])); r[i * 2 + 1] = Math.Max(0, Math.Min(p.H, c[i][1])); }
            return r;
        }

        static void Line(float[] l, int w, int h, double[] a, double[] b, double reach, out double[] u, out double[] v)
        {
            double dx = b[0] - a[0], dy = b[1] - a[1], len = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), nx = -dy / len, ny = dx / len;
            List<double[]> hit = new List<double[]>();
            int steps = 60, side = (int)Math.Max(4, Math.Min(60, reach));
            double unit = reach / side;
            for (int i = 0; i < steps; i++)
            {
                double t = 0.08 + 0.84 * i / (steps - 1), x = a[0] + dx * t, y = a[1] + dy * t, best = 9, at = 0;
                for (int j = -side; j <= side; j++)
                {
                    double o = j * unit, x0 = x + nx * (o - 1.5), y0 = y + ny * (o - 1.5), x1 = x + nx * (o + 1.5), y1 = y + ny * (o + 1.5);
                    if (x0 < 1 || y0 < 1 || x1 < 1 || y1 < 1 || x0 > w - 2 || y0 > h - 2 || x1 > w - 2 || y1 > h - 2) continue;
                    double d = Math.Abs(Plane.At(l, w, h, x1, y1) - Plane.At(l, w, h, x0, y0)) * (1 - 0.35 * Math.Abs(j) / side);
                    if (d > best) { best = d; at = o; }
                }
                if (best > 9) hit.Add(new[] { t * len, at });
            }
            double slope = 0, shift = 0;
            if (hit.Count >= 12)
            {
                List<double[]> use = hit;
                for (int round = 0; round < 4; round++)
                {
                    double n = 0, sx = 0, sy = 0, xx = 0, xy = 0;
                    foreach (double[] q in use) { n++; sx += q[0]; sy += q[1]; xx += q[0] * q[0]; xy += q[0] * q[1]; }
                    double det = n * xx - sx * sx;
                    if (Math.Abs(det) < 1e-9) break;
                    slope = (n * xy - sx * sy) / det;
                    shift = (sy - slope * sx) / n;
                    List<double> off = new List<double>();
                    foreach (double[] q in hit) off.Add(Math.Abs(q[1] - slope * q[0] - shift));
                    off.Sort();
                    double line = Math.Max(1.2, off[off.Count / 2] * 2);
                    double s = slope, z = shift;
                    use = hit.FindAll(delegate(double[] q) { return Math.Abs(q[1] - s * q[0] - z) <= line; });
                    if (use.Count < 8) break;
                }
            }
            u = new[] { a[0] + nx * shift, a[1] + ny * shift };
            v = new[] { b[0] + nx * (shift + slope * len), b[1] + ny * (shift + slope * len) };
        }

        static float[] Ends(float[] p, int w, int h, int r, bool top)
        {
            float[] a = new float[w * h], b = new float[w * h];
            float sign = top ? 1 : -1;
            Photo.Rows(h, delegate(int y0, int y1) { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { float m = float.MinValue; for (int i = Math.Max(0, x - r); i <= Math.Min(w - 1, x + r); i++) m = Math.Max(m, sign * p[y * w + i]); a[y * w + x] = m; } });
            Photo.Rows(h, delegate(int y0, int y1) { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { float m = float.MinValue; for (int i = Math.Max(0, y - r); i <= Math.Min(h - 1, y + r); i++) m = Math.Max(m, a[i * w + x]); b[y * w + x] = sign * m; } });
            return b;
        }

        static float[] Lit(float[] page, int w, int h)
        {
            float[] sorted = (float[])page.Clone();
            Array.Sort(sorted);
            float paper = sorted[(int)(sorted.Length * 0.9)];
            bool[] own = new bool[w * h];
            Queue<int> q = new Queue<int>();
            for (int i = 0; i < page.Length; i++) if (page[i] >= paper * 0.8f) { own[i] = true; q.Enqueue(i); }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w, y = i / w;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int o = ny * w + nx;
                    if (own[o] || page[o] < paper * 0.07f || page[o] < page[i] * 0.90f) continue;
                    own[o] = true;
                    q.Enqueue(o);
                }
            }
            float[] hole = new float[w * h];
            for (int i = 0; i < hole.Length; i++) hole[i] = own[i] ? 0 : 1;
            float[] r = Fill.Membrane(page, hole, w, h);
            return r;
        }

        public static Photo Clean(Photo p, string mode)
        {
            double sure, tilt = Judge.Tilt(p, out sure);
            if (sure > 0.1 && Math.Abs(tilt) > 0.12 && Math.Abs(tilt) < 4)
            {
                double t = tilt * Math.PI / 180, c = Math.Cos(t), si = Math.Sin(t), cx = p.W / 2.0, cy = p.H / 2.0;
                p = p.Warp(p.W, p.H, delegate(double x, double y) { double u = x - cx, v = y - cy; return new[] { Math.Max(0.5, Math.Min(p.W - 0.5, cx + u * c - v * si)), Math.Max(0.5, Math.Min(p.H - 0.5, cy + u * si + v * c)) }; }, false);
            }
            Photo s = p.Within(420);
            int w = s.W, h = s.H, r = Math.Max(3, Math.Max(w, h) / 26);
            float[][] from = { s.R, s.G, s.B }, air = new float[3][];
            for (int c = 0; c < 3; c++)
            {
                float[] q = Ends(Plane.Soft(from[c], w, h, 0.8), w, h, r, true);
                q = Ends(q, w, h, r, false);
                air[c] = q;
            }
            float[] page = new float[w * h];
            for (int i = 0; i < page.Length; i++) page[i] = Math.Max(1e-4f, 0.2126f * air[0][i] + 0.7152f * air[1][i] + 0.0722f * air[2][i]);
            float[] lit = Lit(page, w, h);
            Photo tiny = Photo.Of(w, h, from[0], from[1], from[2], null);
            float[] grey = tiny.Light(), shown = new float[w * h];
            for (int i = 0; i < grey.Length; i++) { float t = Photo.Code(grey[i] / Math.Max(1e-4f, lit[i])) / 255; shown[i] = t > 0.1f && t < 0.88f ? 1 : 0; }
            shown = Plane.Box(shown, w, h, Math.Max(2, r / 2));
            for (int i = 0; i < shown.Length; i++) shown[i] = shown[i] > 0.62f ? 1 : 0;
            shown = Plane.Box(shown, w, h, Math.Max(2, r / 2));
            for (int i = 0; i < shown.Length; i++) shown[i] = shown[i] > 0.12f ? 1 : 0;
            shown = Plane.Soft(shown, w, h, 1.2);
            for (int c = 0; c < 3; c++)
            {
                for (int i = 0; i < page.Length; i++) air[c][i] = Math.Max(air[c][i], air[c][i] / page[i] * lit[i]);
                air[c] = Plane.Soft(air[c], w, h, r * 0.45);
            }
            Photo o = new Photo(p.W, p.H);
            float[][] a = { p.R, p.G, p.B }, b = { o.R, o.G, o.B };
            Photo.Rows(p.H, delegate(int y0, int y1)
            {
                for (int c = 0; c < 3; c++)
                    for (int y = y0; y < y1; y++)
                        for (int x = 0; x < p.W; x++)
                        {
                            int i = y * p.W + x;
                            b[c][i] = a[c][i] / Math.Max(0.004f, Plane.At(air[c], w, h, (x + 0.5) * w / p.W - 0.5, (y + 0.5) * h / p.H - 0.5));
                        }
            });
            float[] l = o.Light();
            List<float> tones = new List<float>();
            int step = Math.Max(1, l.Length / 200000);
            for (int i = 0; i < l.Length; i += step) tones.Add(Photo.Code(l[i]) / 255);
            tones.Sort();
            float ink = Math.Min(0.42f, tones[(int)(tones.Count * 0.006)]), black = ink * 0.9f, white = Math.Max(0.86f, Math.Min(0.955f, tones[(int)(tones.Count * 0.55)] - 0.035f));
            Photo.Rows(p.H, delegate(int y0, int y1)
            {
                for (int i = y0 * p.W; i < y1 * p.W; i++)
                {
                    float was = Math.Max(1e-4f, l[i]), code = Photo.Code(was) / 255, t = Math.Max(0, Math.Min(1, (code - black) / (white - black)));
                    float photo = mode == "bw" ? 0 : Math.Max(0, Math.Min(1, Plane.At(shown, w, h, (i % p.W + 0.5) * w / p.W - 0.5, (i / p.W + 0.5) * h / p.H - 0.5)));
                    if (mode == "bw") t = t < 0.42f ? 0 : t > 0.72f ? 1 : (t - 0.42f) / 0.3f;
                    else t = t + 0.32f * (t - 0.5f) * t * (1 - t) * 4;
                    t += (Math.Min(code, 1.15f) * 0.93f - t) * photo;
                    t = Math.Max(0, Math.Min(1, t));
                    float now = (float)Photo.Lin(t), k = now / was;
                    if (mode != "color" && mode != "colour") { b[0][i] = b[1][i] = b[2][i] = now; continue; }
                    float u, v, z;
                    Develop.Lab(b[0][i] * k, b[1][i] * k, b[2][i] * k, out u, out v, out z);
                    float chroma = (float)Math.Sqrt(v * v + z * z), keep = Math.Max(photo, chroma < 0.02f ? 0 : Math.Min(1, (chroma - 0.02f) / 0.03f) * 1.1f);
                    float e, f, g;
                    Develop.Fitted(Math.Max(0, Math.Min(1, u)), v * keep, z * keep, out e, out f, out g);
                    b[0][i] = e; b[1][i] = f; b[2][i] = g;
                }
            });
            return o;
        }
    }
}
