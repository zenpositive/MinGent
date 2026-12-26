using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace MinGent.Workspace
{
    sealed class Photo
    {
        public readonly int W, H;
        public float[] R, G, B, A;

        static readonly float[] open = Open();
        static readonly float[] coded = Coded();

        public Photo(int w, int h)
        {
            W = w;
            H = h;
            R = new float[w * h];
            G = new float[w * h];
            B = new float[w * h];
        }

        static float[] Open()
        {
            float[] t = new float[256];
            for (int i = 0; i < 256; i++) t[i] = (float)Lin(i / 255.0);
            return t;
        }

        static float[] Coded()
        {
            float[] t = new float[4098];
            for (int i = 0; i < t.Length; i++) { double q = i / 4096.0; t[i] = (float)(Gam(q * q) * 255); }
            return t;
        }

        public static double Lin(double c) { return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        public static double Gam(double c) { return c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055; }
        public static float Of(byte v) { return open[v]; }

        public static float Code(float v)
        {
            if (!(v > 0)) return 0;
            if (v >= 1) return 255;
            float q = (float)Math.Sqrt(v) * 4096;
            int i = (int)q;
            return coded[i] + (coded[i + 1] - coded[i]) * (q - i);
        }

        public static void Rows(int count, Action<int, int> work)
        {
            int parts = Math.Min(count, Math.Max(1, Environment.ProcessorCount * 2));
            if (parts <= 1) { if (count > 0) work(0, count); return; }
            Parallel.For(0, parts, delegate(int k) { work((int)((long)count * k / parts), (int)((long)count * (k + 1) / parts)); });
        }

        public static Photo From(Bitmap b)
        {
            Photo r = new Photo(b.Width, b.Height);
            int w = r.W, h = r.H;
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                bool clear = false;
                float[] a = new float[w * h];
                Rows(h, delegate(int y0, int y1)
                {
                    int[] row = new int[w];
                    bool some = false;
                    for (int y = y0; y < y1; y++)
                    {
                        Marshal.Copy(IntPtr.Add(d.Scan0, y * d.Stride), row, 0, w);
                        int o = y * w;
                        for (int x = 0; x < w; x++, o++)
                        {
                            int v = row[x], q = (v >> 24) & 255;
                            r.R[o] = open[(v >> 16) & 255];
                            r.G[o] = open[(v >> 8) & 255];
                            r.B[o] = open[v & 255];
                            a[o] = q / 255f;
                            if (q != 255) some = true;
                        }
                    }
                    if (some) clear = true;
                });
                if (clear) r.A = a;
            }
            finally { b.UnlockBits(d); }
            return r;
        }

        static int Step(float v, int x, int y, int c, bool smooth)
        {
            float q = Code(v);
            int n = (int)(q + 0.5f);
            if (smooth && Math.Abs(q - n) > 0.04f)
            {
                uint k = (uint)(x * 0x1f1f1f1f ^ y * 0x5f356495 ^ c * 0x2c1b3c6d);
                k ^= k >> 15; k *= 0x2c1b3c6d; k ^= k >> 12; k *= 0x297a2d39; k ^= k >> 15;
                n = (int)(q + (k & 0xFFFF) / 65536f);
            }
            return n < 0 ? 0 : n > 255 ? 255 : n;
        }

        public Bitmap Bitmap(bool smooth)
        {
            int w = W, h = H;
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                Rows(h, delegate(int y0, int y1)
                {
                    int[] row = new int[w];
                    for (int y = y0; y < y1; y++)
                    {
                        int o = y * w;
                        for (int x = 0; x < w; x++, o++)
                        {
                            int a = A == null ? 255 : (int)(Math.Max(0, Math.Min(1, A[o])) * 255 + 0.5f);
                            row[x] = a << 24 | Step(R[o], x, y, 1, smooth) << 16 | Step(G[o], x, y, 2, smooth) << 8 | Step(B[o], x, y, 3, smooth);
                        }
                        Marshal.Copy(row, 0, IntPtr.Add(d.Scan0, y * d.Stride), w);
                    }
                });
            }
            finally { b.UnlockBits(d); }
            return b;
        }

        public Photo Copy()
        {
            Photo r = new Photo(1, 1, this);
            r.R = (float[])R.Clone();
            r.G = (float[])G.Clone();
            r.B = (float[])B.Clone();
            if (A != null) r.A = (float[])A.Clone();
            return r;
        }

        Photo(int a, int b, Photo like) { W = like.W; H = like.H; }

        public static Photo Of(int w, int h, float[] r, float[] g, float[] b, float[] a)
        {
            Photo q = new Photo(1, 1, new Photo(w, h, true));
            q.R = r; q.G = g; q.B = b; q.A = a;
            return q;
        }

        Photo(int w, int h, bool bare) { W = w; H = h; }

        public float[] Light()
        {
            float[] y = new float[W * H];
            Rows(H, delegate(int y0, int y1) { for (int i = y0 * W; i < y1 * W; i++) y[i] = 0.2126f * R[i] + 0.7152f * G[i] + 0.0722f * B[i]; });
            return y;
        }

        public IEnumerable<float[]> Planes() { yield return R; yield return G; yield return B; if (A != null) yield return A; }

        public Photo Each(Func<float[], float[]> f, int w, int h) { return Of(w, h, f(R), f(G), f(B), A == null ? null : f(A)); }

        public Photo Size(int w, int h)
        {
            if (w == W && h == H) return this;
            if (A == null) return Each(delegate(float[] p) { return Plane.Size(p, W, H, w, h); }, w, h);
            float[] a = Plane.Size(A, W, H, w, h);
            Photo r = Of(w, h, null, null, null, a);
            for (int c = 0; c < 3; c++)
            {
                float[] p = c == 0 ? R : c == 1 ? G : B, m = new float[p.Length];
                Rows(H, delegate(int y0, int y1) { for (int i = y0 * W; i < y1 * W; i++) m[i] = p[i] * A[i]; });
                m = Plane.Size(m, W, H, w, h);
                Rows(h, delegate(int y0, int y1) { for (int i = y0 * w; i < y1 * w; i++) m[i] = a[i] > 1e-4f ? m[i] / a[i] : 0; });
                if (c == 0) r.R = m; else if (c == 1) r.G = m; else r.B = m;
            }
            return r;
        }

        public Photo Within(int most)
        {
            int s = Math.Max(W, H);
            if (s <= most) return this;
            return Size(Math.Max(1, (int)Math.Round((double)W * most / s)), Math.Max(1, (int)Math.Round((double)H * most / s)));
        }

        public Photo Part(int x, int y, int w, int h) { return Each(delegate(float[] p) { return Plane.Part(p, W, H, x, y, w, h); }, w, h); }

        public Photo Warp(int w, int h, Func<double, double, double[]> back, bool clear)
        {
            Photo r = new Photo(w, h);
            float[] a = clear || A != null ? new float[w * h] : null;
            float[][] from = { R, G, B }, to = { r.R, r.G, r.B };
            Rows(h, delegate(int y0, int y1)
            {
                float[] kx = new float[6], ky = new float[6];
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < w; x++)
                    {
                        double[] p = back(x + 0.5, y + 0.5);
                        double u = p[0] - 0.5, v = p[1] - 0.5;
                        int o = y * w + x;
                        bool outside = u < -0.5 || v < -0.5 || u > W - 0.5 || v > H - 0.5;
                        if (outside && clear) continue;
                        int ux = (int)Math.Floor(u), vy = (int)Math.Floor(v);
                        Plane.Cubic(u - ux, kx);
                        Plane.Cubic(v - vy, ky);
                        for (int c = 0; c < 4; c++)
                        {
                            float[] s = c < 3 ? from[c] : A;
                            if (c == 3) { if (a == null) continue; if (A == null) { a[o] = 1; continue; } }
                            float sum = 0;
                            for (int j = 0; j < 4; j++)
                            {
                                int yy = Math.Max(0, Math.Min(H - 1, vy - 1 + j)) * W;
                                float line = 0;
                                for (int i = 0; i < 4; i++) line += kx[i] * s[yy + Math.Max(0, Math.Min(W - 1, ux - 1 + i))];
                                sum += ky[j] * line;
                            }
                            if (c < 3) to[c][o] = Math.Max(0, sum); else a[o] = Math.Max(0, Math.Min(1, sum));
                        }
                    }
            });
            r.A = a;
            return r;
        }

        public void Mix(Photo other, float[] mask)
        {
            float[][] a = { R, G, B }, b = { other.R, other.G, other.B };
            Rows(H, delegate(int y0, int y1)
            {
                for (int c = 0; c < 3; c++)
                {
                    float[] p = a[c], q = b[c];
                    for (int i = y0 * W; i < y1 * W; i++) p[i] += (q[i] - p[i]) * mask[i];
                }
            });
        }
    }

    static class Plane
    {
        public static void Cubic(double t, float[] k)
        {
            const double a = -0.5;
            double u = 1 + t, v = 1 - t, z = 2 - t;
            k[0] = (float)(a * u * u * u - 5 * a * u * u + 8 * a * u - 4 * a);
            k[1] = (float)((a + 2) * t * t * t - (a + 3) * t * t + 1);
            k[2] = (float)((a + 2) * v * v * v - (a + 3) * v * v + 1);
            k[3] = (float)(a * z * z * z - 5 * a * z * z + 8 * a * z - 4 * a);
        }

        static double Lanczos(double x)
        {
            x = Math.Abs(x);
            if (x < 1e-7) return 1;
            if (x >= 3) return 0;
            double p = Math.PI * x;
            return 3 * Math.Sin(p) * Math.Sin(p / 3) / (p * p);
        }

        sealed class Taps { public int[] From; public float[][] K; }

        static Taps Kernel(int n, int m)
        {
            Taps t = new Taps { From = new int[m], K = new float[m][] };
            double s = (double)n / m, wide = Math.Max(1, s) * 3;
            for (int i = 0; i < m; i++)
            {
                double c = (i + 0.5) * s - 0.5;
                int a = (int)Math.Ceiling(c - wide), b = (int)Math.Floor(c + wide), lo = Math.Max(0, a), hi = Math.Min(n - 1, b);
                double[] k = new double[hi - lo + 1];
                double sum = 0;
                for (int j = a; j <= b; j++) { double v = Lanczos((j - c) / Math.Max(1, s)); k[Math.Max(lo, Math.Min(hi, j)) - lo] += v; sum += v; }
                t.From[i] = lo;
                t.K[i] = Array.ConvertAll(k, delegate(double v) { return (float)(v / sum); });
            }
            return t;
        }

        public static float[] Size(float[] p, int w, int h, int W, int H)
        {
            if (w == W && h == H) return (float[])p.Clone();
            Taps tx = Kernel(w, W), ty = Kernel(h, H);
            float[] mid = new float[W * h], r = new float[W * H];
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float[] k = tx.K[x];
                        int o = y * w + tx.From[x];
                        float s = 0;
                        for (int i = 0; i < k.Length; i++) s += k[i] * p[o + i];
                        mid[y * W + x] = s;
                    }
            });
            Photo.Rows(H, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                {
                    float[] k = ty.K[y];
                    int o = y * W;
                    for (int i = 0; i < k.Length; i++)
                    {
                        int from = (ty.From[y] + i) * W;
                        float q = k[i];
                        for (int x = 0; x < W; x++) r[o + x] += q * mid[from + x];
                    }
                    for (int x = 0; x < W; x++) if (r[o + x] < 0) r[o + x] = 0;
                }
            });
            return r;
        }

        public static float[] Part(float[] p, int w, int h, int x, int y, int W, int H)
        {
            float[] r = new float[W * H];
            for (int j = 0; j < H; j++)
            {
                int s = y + j;
                if (s < 0 || s >= h) continue;
                int a = Math.Max(0, -x), b = Math.Min(W, w - x);
                if (b > a) Array.Copy(p, s * w + x + a, r, j * W + a, b - a);
            }
            return r;
        }

        public static float[] Box(float[] p, int w, int h, int r)
        {
            if (r < 1) return (float[])p.Clone();
            float[] a = new float[w * h], b = new float[w * h];
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                {
                    int o = y * w;
                    double s = 0;
                    int n = 0;
                    for (int x = 0; x < Math.Min(w, r); x++) { s += p[o + x]; n++; }
                    for (int x = 0; x < w; x++)
                    {
                        if (x + r < w) { s += p[o + x + r]; n++; }
                        if (x - r - 1 >= 0) { s -= p[o + x - r - 1]; n--; }
                        a[o + x] = (float)(s / n);
                    }
                }
            });
            Photo.Rows(w, delegate(int x0, int x1)
            {
                int c = x1 - x0, n = 0;
                double[] s = new double[c];
                for (int y = 0; y < Math.Min(h, r); y++, n++) for (int x = 0; x < c; x++) s[x] += a[y * w + x0 + x];
                for (int y = 0; y < h; y++)
                {
                    if (y + r < h) { int o = (y + r) * w + x0; for (int x = 0; x < c; x++) s[x] += a[o + x]; n++; }
                    if (y - r - 1 >= 0) { int o = (y - r - 1) * w + x0; for (int x = 0; x < c; x++) s[x] -= a[o + x]; n--; }
                    int t = y * w + x0;
                    for (int x = 0; x < c; x++) b[t + x] = (float)(s[x] / n);
                }
            });
            return b;
        }

        public static float[] Soft(float[] p, int w, int h, double sigma)
        {
            if (sigma < 0.2) return (float[])p.Clone();
            if (sigma > 3)
            {
                double ideal = Math.Sqrt(12 * sigma * sigma / 3 + 1);
                int lo = (int)Math.Floor(ideal);
                if (lo % 2 == 0) lo--;
                int m = (int)Math.Round((12 * sigma * sigma - 3 * lo * lo - 12 * lo - 9) / (-4.0 * lo - 4));
                float[] q = p;
                for (int i = 0; i < 3; i++) q = Box(q, w, h, ((i < m ? lo : lo + 2) - 1) / 2);
                return q;
            }
            int r = (int)Math.Ceiling(sigma * 3);
            float[] k = new float[r * 2 + 1];
            double sum = 0;
            for (int i = -r; i <= r; i++) sum += Math.Exp(-i * i / (2 * sigma * sigma));
            for (int i = -r; i <= r; i++) k[i + r] = (float)(Math.Exp(-i * i / (2 * sigma * sigma)) / sum);
            float[] a = new float[w * h], b = new float[w * h];
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                {
                    int o = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        float s = 0;
                        if (x >= r && x + r < w) for (int i = -r; i <= r; i++) s += k[i + r] * p[o + x + i];
                        else for (int i = -r; i <= r; i++) s += k[i + r] * p[o + Math.Max(0, Math.Min(w - 1, x + i))];
                        a[o + x] = s;
                    }
                }
            });
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                    for (int i = -r; i <= r; i++)
                    {
                        int from = Math.Max(0, Math.Min(h - 1, y + i)) * w, o = y * w;
                        float q = k[i + r];
                        for (int x = 0; x < w; x++) b[o + x] += q * a[from + x];
                    }
            });
            return b;
        }

        public static float[] Less(float[] p, int w, int h, int s, out int W, out int H)
        {
            int cw = W = Math.Max(1, (w + s - 1) / s), ch = H = Math.Max(1, (h + s - 1) / s);
            float[] r = new float[cw * ch];
            Photo.Rows(ch, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < cw; x++)
                    {
                        int xe = Math.Min(w, (x + 1) * s), ye = Math.Min(h, (y + 1) * s);
                        float t = 0;
                        for (int j = y * s; j < ye; j++) for (int i = x * s; i < xe; i++) t += p[j * w + i];
                        r[y * cw + x] = t / ((xe - x * s) * (ye - y * s));
                    }
            });
            return r;
        }

        public static float At(float[] p, int w, int h, double x, double y)
        {
            x = Math.Max(0, Math.Min(w - 1, x));
            y = Math.Max(0, Math.Min(h - 1, y));
            int x0 = (int)x, y0 = (int)y, x1 = Math.Min(w - 1, x0 + 1), y1 = Math.Min(h - 1, y0 + 1);
            float u = (float)(x - x0), v = (float)(y - y0);
            return (p[y0 * w + x0] * (1 - u) + p[y0 * w + x1] * u) * (1 - v) + (p[y1 * w + x0] * (1 - u) + p[y1 * w + x1] * u) * v;
        }

        public static float[] Follow(float[] guide, float[] p, int w, int h, int r, double eps)
        {
            int s = Math.Max(1, r / 4), cw, ch;
            float[] g = s == 1 ? guide : Less(guide, w, h, s, out cw, out ch), q = s == 1 ? p : ReferenceEquals(guide, p) ? g : Less(p, w, h, s, out cw, out ch);
            cw = s == 1 ? w : Math.Max(1, (w + s - 1) / s);
            ch = s == 1 ? h : Math.Max(1, (h + s - 1) / s);
            int n = cw * ch, k = Math.Max(1, r / s);
            float[] gg = new float[n], gq = new float[n];
            for (int i = 0; i < n; i++) { gg[i] = g[i] * g[i]; gq[i] = g[i] * q[i]; }
            float[] mg = Box(g, cw, ch, k), mq = Box(q, cw, ch, k), mgg = Box(gg, cw, ch, k), mgq = Box(gq, cw, ch, k), a = new float[n], b = new float[n];
            for (int i = 0; i < n; i++)
            {
                double v = mgg[i] - (double)mg[i] * mg[i], c = mgq[i] - (double)mg[i] * mq[i];
                a[i] = (float)(c / (Math.Max(0, v) + eps));
                b[i] = mq[i] - a[i] * mg[i];
            }
            a = Box(a, cw, ch, k);
            b = Box(b, cw, ch, k);
            float[] t = new float[w * h];
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int o = y * w + x;
                        if (s == 1) { t[o] = a[o] * guide[o] + b[o]; continue; }
                        double u = (x + 0.5) / s - 0.5, v = (y + 0.5) / s - 0.5;
                        t[o] = At(a, cw, ch, u, v) * guide[o] + At(b, cw, ch, u, v);
                    }
            });
            return t;
        }
    }
}
