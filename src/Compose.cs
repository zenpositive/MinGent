using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    static class Compose
    {
        public static double[] Bounds(Photo p)
        {
            if (p.A == null) return new double[] { 0, 0, p.W, p.H };
            int x0 = p.W, y0 = p.H, x1 = -1, y1 = -1;
            for (int y = 0; y < p.H; y++) for (int x = 0; x < p.W; x++) if (p.A[y * p.W + x] > 0.25f) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            return x1 < 0 ? null : new double[] { x0, y0, x1 + 1, y1 + 1 };
        }

        public static Photo Frame(Photo p, double[] b, int w, int h, double fill, string where)
        {
            if (b == null) return null;
            double bw = b[2] - b[0], bh = b[3] - b[1], s = Math.Min(w * fill / bw, h * fill / bh);
            Photo q = p.Size(Math.Max(1, (int)Math.Round(p.W * s)), Math.Max(1, (int)Math.Round(p.H * s)));
            double kx = (double)q.W / p.W, ky = (double)q.H / p.H, left = (w - bw * kx) / 2, top = where == "bottom" ? h * (1 - (1 - fill) / 2) - bh * ky : (h - bh * ky) / 2;
            Photo r = q.Part((int)Math.Round(b[0] * kx - left), (int)Math.Round(b[1] * ky - top), w, h);
            if (r.A == null) { r.A = new float[w * h]; for (int i = 0; i < r.A.Length; i++) r.A[i] = 1; }
            return r;
        }

        public static void Over(Photo ground, Photo p, float[] shade)
        {
            int w = ground.W;
            Photo.Rows(ground.H, delegate(int y0, int y1)
            {
                for (int i = y0 * w; i < y1 * w; i++)
                {
                    float a = p.A == null ? 1 : p.A[i], k = shade == null ? 1 : 1 - shade[i];
                    ground.R[i] = ground.R[i] * k * (1 - a) + p.R[i] * a;
                    ground.G[i] = ground.G[i] * k * (1 - a) + p.G[i] * a;
                    ground.B[i] = ground.B[i] * k * (1 - a) + p.B[i] * a;
                    if (ground.A != null) ground.A[i] = Math.Min(1, ground.A[i] + a * (1 - ground.A[i]));
                }
            });
        }

        public static float[] Standing(Photo p, double much)
        {
            int w = p.W, h = p.H;
            double[] b = Bounds(p);
            float[] shade = new float[w * h];
            if (b == null || p.A == null) return shade;
            double bw = b[2] - b[0], bh = b[3] - b[1], size = Math.Sqrt(bw * bh);
            int left = (int)b[0], right = (int)b[2], low = (int)b[3], from = -1, upto = -1;
            double[] foot = new double[w], string0 = new double[w];
            double line = low - 1 - bh * 0.2;
            for (int x = left; x < right; x++)
            {
                int y = low - 1;
                while (y > line && p.A[y * w + x] < 0.5f) y--;
                foot[x] = y > line ? y : -1;
                if (foot[x] >= 0) { if (from < 0) from = x; upto = x; }
            }
            if (from < 0) return shade;
            List<int> hull = new List<int>();
            for (int x = from; x <= upto; x++)
            {
                if (foot[x] < 0) continue;
                while (hull.Count > 1)
                {
                    int i = hull[hull.Count - 2], j = hull[hull.Count - 1];
                    if ((foot[j] - foot[i]) * (x - i) >= (foot[x] - foot[i]) * (j - i)) break;
                    hull.RemoveAt(hull.Count - 1);
                }
                hull.Add(x);
            }
            for (int k = 0; k + 1 < hull.Count; k++) for (int x = hull[k]; x <= hull[k + 1]; x++) string0[x] = foot[hull[k]] + (foot[hull[k + 1]] - foot[hull[k]]) * (x - hull[k]) / Math.Max(1, hull[k + 1] - hull[k]);
            if (hull.Count == 1) string0[hull[0]] = foot[hull[0]];
            float[] wide = new float[w * h], close = new float[w * h];
            double span = Math.Max(1, upto - from), depth = Math.Min(size * 0.13, span * 0.17);
            for (int x = from; x <= upto; x++)
            {
                double t = 2 * (x - from) / span - 1, round = Math.Pow(Math.Max(0, 1 - t * t), 0.35), gap = foot[x] < 0 ? size : string0[x] - foot[x], touch = Math.Exp(-gap / (size * 0.014));
                for (int y = (int)Math.Max(0, string0[x] - depth * round); y <= Math.Min(h - 1, string0[x] + depth * 0.16 * round); y++) wide[y * w + x] = (float)(0.72 + 0.28 * touch);
                if (touch > 0.05) for (int y = (int)Math.Max(0, foot[x] - size * 0.012); y <= Math.Min(h - 1, foot[x] + size * 0.007); y++) close[y * w + x] = (float)touch;
            }
            close = Plane.Soft(close, w, h, Math.Max(0.8, size * 0.005));
            float[] mid = Plane.Soft(wide, w, h, Math.Max(1, size * 0.011)), far = Plane.Soft(wide, w, h, Math.Max(2, size * 0.045));
            for (int i = 0; i < shade.Length; i++) shade[i] = (float)Math.Min(0.9, much * (0.7 * close[i] + 0.62 * mid[i] + 0.4 * far[i]));
            return shade;
        }

        public static float[] Lying(Photo p, double much, double angle)
        {
            int w = p.W, h = p.H;
            double[] b = Bounds(p);
            if (b == null || p.A == null) return new float[w * h];
            double size = Math.Sqrt((b[2] - b[0]) * (b[3] - b[1])), t = angle * Math.PI / 180;
            float[] a = Shift(p.A, w, h, Math.Cos(t) * size * 0.014, Math.Sin(t) * size * 0.014), c = Shift(p.A, w, h, Math.Cos(t) * size * 0.05, Math.Sin(t) * size * 0.05);
            a = Plane.Soft(a, w, h, Math.Max(0.8, size * 0.009));
            c = Plane.Soft(c, w, h, Math.Max(2, size * 0.035));
            for (int i = 0; i < a.Length; i++) a[i] = (float)Math.Min(0.85, much * (0.62 * a[i] + 0.5 * c[i]));
            return a;
        }

        public static float[] Thrown(Photo p, double much, double angle, double length)
        {
            int w = p.W, h = p.H;
            double[] b = Bounds(p);
            float[] m = new float[w * h];
            if (b == null || p.A == null) return m;
            double foot = b[3] - 1, tall = b[3] - b[1], t = angle * Math.PI / 180, dx = Math.Cos(t) * length, dy = -Math.Sin(t) * length * 0.55;
            if (Math.Abs(dy) < 0.12) dy = dy < 0 ? -0.12 : 0.12;
            float[] far = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double k = (y - foot) / dy;
                    if (k < 0 || k > tall * 1.02) continue;
                    double sx = x - dx * k, sy = foot - k;
                    float v = Plane.At(p.A, w, h, sx, sy);
                    if (sx < 0 || sx > w - 1 || sy < 0) v = 0;
                    m[y * w + x] = v;
                    far[y * w + x] = (float)(k / tall);
                }
            double size = Math.Sqrt((b[2] - b[0]) * tall);
            float[] s1 = Plane.Soft(m, w, h, Math.Max(0.8, size * 0.006)), s2 = Plane.Soft(m, w, h, Math.Max(2, size * 0.035)), close = Standing(p, 0.8);
            for (int i = 0; i < m.Length; i++) { float f = Math.Min(1, far[i]); m[i] = (float)Math.Min(0.85, Math.Max(close[i] * much, much * (0.62 * (s1[i] * (1 - f) + s2[i] * f) * (1 - 0.45f * f)))); }
            return m;
        }

        static float[] Shift(float[] a, int w, int h, double dx, double dy)
        {
            float[] r = new float[w * h];
            Photo.Rows(h, delegate(int y0, int y1) { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { double u = x - dx, v = y - dy; if (u >= 0 && v >= 0 && u <= w - 1 && v <= h - 1) r[y * w + x] = Plane.At(a, w, h, u, v); } });
            return r;
        }

        public static float[] Own(Photo whole, float[] alpha)
        {
            Photo s = whole.Within(900);
            int w = s.W, h = s.H, n = w * h;
            float[] a = Plane.Size(alpha, whole.W, whole.H, w, h), l = s.Light(), near = Plane.Box(a, w, h, Math.Max(4, Math.Max(w, h) / 16)), hole = new float[n];
            List<float> free = new List<float>();
            for (int i = 0; i < n; i++) if (near[i] < 0.002f) free.Add(l[i]);
            if (free.Count < n / 25) return null;
            for (int i = 0; i < n; i++) hole[i] = near[i] >= 0.002f ? 1 : 0;
            float[] base0 = Plane.Soft(Fill.Membrane(l, hole, w, h), w, h, Math.Max(w, h) / 60.0), k = new float[n];
            for (int i = 0; i < n; i++) k[i] = Math.Max(0, Math.Min(0.9f, 1 - l[i] / Math.Max(0.02f, base0[i])));
            for (int i = 0; i < n; i++) if (a[i] > 0.02f) k[i] = -1;
            float[] gap = new float[n], v = new float[n];
            for (int i = 0; i < n; i++) { gap[i] = k[i] < 0 ? 1 : 0; v[i] = Math.Max(0, k[i]); }
            v = Plane.Soft(Fill.Membrane(v, gap, w, h), w, h, 1.4);
            int count = 0, busy = 0;
            double x0 = w, y0 = h, x1 = 0, y1 = 0;
            for (int i = 0; i < n; i++) if (a[i] > 0.5f) { x0 = Math.Min(x0, i % w); x1 = Math.Max(x1, i % w); y0 = Math.Min(y0, i / w); y1 = Math.Max(y1, i / w); }
            double reach = Math.Max(6, 0.55 * Math.Sqrt(Math.Max(1, (x1 - x0) * (y1 - y0))));
            for (int i = 0; i < n; i++)
            {
                double dx = Math.Max(0, Math.Max(x0 - i % w, i % w - x1)), dy = Math.Max(0, Math.Max(y0 - i / w, i / w - y1)), d = Math.Sqrt(dx * dx + dy * dy) / reach;
                if (near[i] < 0.002f) { count++; if (Math.Abs(1 - l[i] / Math.Max(0.02f, base0[i])) > 0.09f) busy++; }
                v[i] = Math.Max(0, v[i] - 0.03f) / 0.97f * (float)Math.Max(0, Math.Min(1, 1.6 - 1.6 * d));
            }
            if (busy > count * 0.12) return null;
            return Plane.Size(v, w, h, whole.W, whole.H);
        }

        public static Photo Lens(Photo p, double radius) { return Lens(p, radius, null); }

        public static Photo Depth(Photo p, Photo pure, float[] a, double radius, bool even)
        {
            int w = p.W, h = p.H;
            float[] wide = Plane.Box(a, w, h, Math.Max(2, Math.Max(w, h) / 500)), free = new float[w * h];
            for (int i = 0; i < free.Length; i++) free[i] = wide[i] > 0.02f ? 0.0004f : 1;
            double[] b = Bounds(Photo.Of(w, h, p.R, p.G, p.B, a));
            bool stands = !even && b != null && b[3] < h * 0.985 && b[1] < b[3] - h * 0.12;
            Photo far = Lens(p, radius, free), mid = stands ? Lens(p, radius * 0.38, free) : null, near = stands ? Lens(p, 1.2, free) : null, r = new Photo(w, h);
            float[][] f = { far.R, far.G, far.B }, m = stands ? new[] { mid.R, mid.G, mid.B } : f, n = stands ? new[] { near.R, near.G, near.B } : f, own = { p.R, p.G, p.B }, top = { pure.R, pure.G, pure.B }, o = { r.R, r.G, r.B };
            double foot = b == null ? h : b[3] - h * 0.01;
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                {
                    double up = (foot - y) / (h * 0.34), t = !stands ? 1 : up >= 0 ? Math.Min(1, up) : Math.Min(0.6, -up * 1.6);
                    t = t * t * (3 - 2 * t);
                    float k1 = (float)Math.Min(1, t / 0.4), k2 = (float)Math.Max(0, (t - 0.4) / 0.6);
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        float q = a[i];
                        for (int c = 0; c < 3; c++)
                        {
                            float v = free[i] < 0.5f ? n[c][i] : own[c][i];
                            v = v + (m[c][i] - v) * k1;
                            v = v + (f[c][i] - v) * k2;
                            o[c][i] = v * (1 - q) + top[c][i] * q;
                        }
                    }
                }
            });
            return r;
        }

        public static Photo Lens(Photo p, double radius, float[] free)
        {
            if (radius < 0.6) return p.Copy();
            int r = (int)Math.Ceiling(radius);
            if (r > 11)
            {
                int s = (int)Math.Ceiling(r / 11.0), lw = Math.Max(1, p.W / s), lh = Math.Max(1, p.H / s);
                if (free == null) return Lens(p.Size(lw, lh), radius / s, null).Size(p.W, p.H);
                Photo held = Photo.Of(p.W, p.H, p.R, p.G, p.B, free), less = held.Size(lw, lh);
                float[] weight = less.A;
                less.A = null;
                for (int i = 0; i < weight.Length; i++) weight[i] = Math.Max(1e-5f, weight[i]);
                return Lens(less, radius / s, weight).Size(p.W, p.H);
            }
            List<int> dx = new List<int>(), dy = new List<int>();
            List<float> k = new List<float>();
            for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++) { double d = Math.Sqrt(x * x + y * y); float v = (float)Math.Max(0, Math.Min(1, radius + 0.5 - d)); if (v > 0) { dx.Add(x); dy.Add(y); k.Add(v); } }
            int n = k.Count, w = p.W, h = p.H;
            Photo q = new Photo(w, h);
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float a = 0, b = 0, c = 0, t = 0;
                        for (int i = 0; i < n; i++)
                        {
                            int o = Math.Max(0, Math.Min(h - 1, y + dy[i])) * w + Math.Max(0, Math.Min(w - 1, x + dx[i]));
                            float u = p.R[o], v = p.G[o], z = p.B[o], g = k[i] * (free == null ? 1 : free[o]) * (1 + 3 * Math.Max(0, Math.Min(u, Math.Min(v, z)) - 0.75f));
                            a += u * g; b += v * g; c += z * g; t += g;
                        }
                        int e = y * w + x;
                        q.R[e] = a / t; q.G[e] = b / t; q.B[e] = c / t;
                    }
            });
            return q;
        }

        public static void Match(Photo p, Photo ground, double much)
        {
            double[] a = Tone(p, p.A), b = Tone(ground, null);
            Develop d = new Develop();
            float[] g = new float[3];
            for (int i = 0; i < 3; i++) g[i] = (float)Math.Pow(Math.Max(0.6, Math.Min(1.6, (b[i + 2] / b[3]) / Math.Max(1e-3, a[i + 2] / a[3]))), 0.35 * much);
            d.Gains = g;
            d.Exposure = Math.Max(-1.2, Math.Min(1.2, (b[0] - a[0]) * 0.45 * much));
            d.Contrast = Math.Max(-0.5, Math.Min(0.4, (b[1] - a[1]) * 0.6 * much));
            float[] alpha = p.A;
            Photo q = d.Run(p);
            p.R = q.R; p.G = q.G; p.B = q.B; p.A = alpha;
        }

        static double[] Tone(Photo p, float[] mask)
        {
            List<float> l = new List<float>();
            double r = 0, g = 0, b = 0, n = 0;
            int step = Math.Max(1, p.W * p.H / 60000);
            for (int i = 0; i < p.W * p.H; i += step)
            {
                if (mask != null && mask[i] < 0.9f) continue;
                float y = 0.2126f * p.R[i] + 0.7152f * p.G[i] + 0.0722f * p.B[i];
                l.Add((float)(Math.Log(Math.Max(1e-4, y)) / Math.Log(2)));
                if (y > 0.02 && y < 0.95) { r += p.R[i]; g += p.G[i]; b += p.B[i]; n++; }
            }
            if (l.Count == 0) return new double[] { 0, 1, 1, 1, 1 };
            l.Sort();
            n = Math.Max(1, n);
            return new[] { l[l.Count / 2], (l[l.Count * 9 / 10] - l[l.Count / 10]) / 5.0, Math.Max(1e-3, r / n), Math.Max(1e-3, g / n), Math.Max(1e-3, b / n) };
        }
    }
}
