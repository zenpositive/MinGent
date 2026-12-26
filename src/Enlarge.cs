using System;

namespace MinGent.Workspace
{
    static class Enlarge
    {
        const int Tile = 256, Lap = 12;
        const double Most = 1.7e6;

        public static bool Fits(Photo p) { return (double)p.W * p.H <= Most; }

        public static Photo To(Photo p, int w, int h, double own, Action<string> say, CancelToken ct)
        {
            Photo plain = p.Size(w, h);
            if (!Fits(p) || w <= p.W * 1.15 && h <= p.H * 1.15) return plain;
            ulong mark = Mark(p, w, h, own);
            lock (gate) if (kept != null && mark == keptMark) return Photo.Of(w, h, Wide(kept[0]), Wide(kept[1]), Wide(kept[2]), plain.A);
            int W = p.W * 4, H = p.H * 4, core = Tile - 2 * Lap, across = (p.W + core - 1) / core, down = (p.H + core - 1) / core, done = 0;
            float[][] from = { Coded(p.R), Coded(p.G), Coded(p.B) }, to = { new float[W * H], new float[W * H], new float[W * H] };
            for (int ty = 0; ty < down; ty++)
                for (int tx = 0; tx < across; tx++)
                {
                    if (ct != null && ct.IsCancelled) return null;
                    if (say != null && across * down > 2) say("Making it bigger, part " + (++done) + " of " + across * down);
                    int x0 = tx * core, y0 = ty * core, cw = Math.Min(core, p.W - x0), ch = Math.Min(core, p.H - y0), tw = cw + 2 * Lap, th = ch + 2 * Lap;
                    float[] x = new float[3 * tw * th];
                    for (int c = 0; c < 3; c++)
                        for (int y = 0; y < th; y++)
                        {
                            int sy = Mirror(y0 - Lap + y, p.H) * p.W, o = (c * th + y) * tw;
                            for (int i = 0; i < tw; i++) x[o + i] = from[c][sy + Mirror(x0 - Lap + i, p.W)];
                        }
                    float[] r = Nets.Run(Nets.Enlarge, x, 1, 3, th, tw);
                    int rw = tw * 4;
                    for (int c = 0; c < 3; c++)
                        for (int y = 0; y < ch * 4; y++)
                            Array.Copy(r, (c * th * 4 + y + Lap * 4) * rw + Lap * 4, to[c], (y0 * 4 + y) * W + x0 * 4, cw * 4);
                }
            float[][] flat = { Coded(plain.R), Coded(plain.G), Coded(plain.B) };
            double times = (double)w / p.W;
            for (int c = 0; c < 3; c++) if (w != W || h != H) to[c] = Plane.Size(to[c], W, H, w, h);
            float[] was = Grey(flat), now = Grey(to), off = new float[w * h];
            for (int i = 0; i < off.Length; i++) off[i] = was[i] - now[i];
            off = Plane.Soft(off, w, h, Math.Max(2, 1.6 * times));
            float[][] tint = new float[3][];
            for (int c = 0; c < 3; c++)
            {
                float[] t = new float[w * h], f = flat[c], q = to[c];
                Photo.Rows(h, delegate(int y0, int y1) { for (int i = y0 * w; i < y1 * w; i++) t[i] = f[i] - was[i] - (q[i] - now[i]); });
                tint[c] = Plane.Soft(t, w, h, Math.Max(0.8, 0.55 * times));
            }
            float[] rough = Grain(Grey(from), p.W, p.H, w, h), busy = Plane.Size(Busy(Grey(from), p.W, p.H), p.W, p.H, w, h);
            for (int c = 0; c < 3; c++)
            {
                float[] q = to[c], f = flat[c], t = tint[c];
                Photo.Rows(h, delegate(int y0, int y1)
                {
                    for (int i = y0 * w; i < y1 * w; i++)
                    {
                        float v = q[i] + off[i] + t[i];
                        v += (f[i] - v) * ((float)own + (0.5f - (float)own) * busy[i]) + rough[i];
                        q[i] = (float)Photo.Lin(Math.Max(0, Math.Min(1, v)));
                    }
                });
            }
            ushort[][] keep = { Tight(to[0]), Tight(to[1]), Tight(to[2]) };
            lock (gate)
            {
                kept = keep;
                keptMark = mark;
                if (forget == null) forget = new System.Threading.Timer(delegate { lock (gate) kept = null; }, null, -1, -1);
                forget.Change(900000, -1);
            }
            return Photo.Of(w, h, to[0], to[1], to[2], plain.A);
        }

        static readonly object gate = new object();
        static ushort[][] kept;
        static ulong keptMark;
        static System.Threading.Timer forget;

        static ushort[] Tight(float[] v)
        {
            ushort[] r = new ushort[v.Length];
            for (int i = 0; i < r.Length; i++) r[i] = (ushort)(Math.Sqrt(Math.Max(0, Math.Min(1, v[i]))) * 65535 + 0.5);
            return r;
        }

        static float[] Wide(ushort[] v)
        {
            float[] r = new float[v.Length];
            for (int i = 0; i < r.Length; i++) { float q = v[i] / 65535f; r[i] = q * q; }
            return r;
        }

        static ulong Mark(Photo p, int w, int h, double own)
        {
            ulong k = 14695981039346656037;
            foreach (float[] c in new[] { p.R, p.G, p.B })
                for (int i = 0; i < c.Length; i++) k = (k ^ (ulong)(uint)(int)(c[i] * 1e6f)) * 1099511628211;
            foreach (int v in new[] { p.W, w, h, (int)(own * 1000) }) k = (k ^ (ulong)(uint)v) * 1099511628211;
            return k;
        }

        static float[] Busy(float[] grey, int w, int h)
        {
            float[] g = Plane.Soft(grey, w, h, 0.6), xx = new float[w * h], yy = new float[w * h], xy = new float[w * h];
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    float a = (g[i - w + 1] + 2 * g[i + 1] + g[i + w + 1] - g[i - w - 1] - 2 * g[i - 1] - g[i + w - 1]) / 4, b = (g[i + w - 1] + 2 * g[i + w] + g[i + w + 1] - g[i - w - 1] - 2 * g[i - w] - g[i - w + 1]) / 4;
                    xx[i] = a * a; yy[i] = b * b; xy[i] = a * b;
                }
            float[] sum = new float[w * h], calm = new float[w * h];
            float[] jx = Plane.Soft(xx, w, h, 2.6), jy = Plane.Soft(yy, w, h, 2.6), jm = Plane.Soft(xy, w, h, 2.6);
            for (int i = 0; i < sum.Length; i++) { sum[i] = (float)Math.Sqrt(jx[i] + jy[i]); calm[i] = Math.Sqrt(xx[i] + yy[i]) < 0.35 * sum[i] ? 1 : 0; }
            calm = Plane.Soft(calm, w, h, 2.6);
            float[] r = new float[w * h];
            for (int i = 0; i < r.Length; i++)
            {
                double one = jx[i] - jy[i], way = Math.Sqrt(one * one + 4 * jm[i] * jm[i]) / (jx[i] + jy[i] + 1e-6);
                r[i] = (float)(Step((sum[i] - 0.03) / 0.04) * Step((0.62 - way) / 0.25) * Step((0.5 - calm[i]) / 0.15));
            }
            r = Plane.Box(r, w, h, 5);
            for (int i = 0; i < r.Length; i++) r[i] = (float)Step((r[i] - 0.36) / 0.28);
            return Plane.Soft(r, w, h, 2.5);
        }

        static double Step(double v) { return Math.Max(0, Math.Min(1, v)); }

        static float[] Grey(float[][] c)
        {
            float[] r = new float[c[0].Length];
            for (int i = 0; i < r.Length; i++) r[i] = 0.299f * c[0][i] + 0.587f * c[1][i] + 0.114f * c[2][i];
            return r;
        }

        static float[] Grain(float[] small, int sw, int sh, int w, int h)
        {
            float[] s = Plane.Soft(small, sw, sh, 0.9), e = new float[small.Length];
            for (int i = 0; i < e.Length; i++) e[i] = (float)Math.Sqrt(Math.Min(0.06f, Math.Abs(small[i] - s[i])));
            e = Plane.Soft(e, sw, sh, 2.2);
            for (int i = 0; i < e.Length; i++) e[i] = e[i] * e[i];
            e = Plane.Size(e, sw, sh, w, h);
            float[] n = new float[w * h];
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                {
                    uint k = (uint)(y * 7919 + 104729) * 2654435761u | 1;
                    for (int x = 0; x < w; x++)
                    {
                        float v = 0;
                        for (int j = 0; j < 4; j++) { k ^= k << 13; k ^= k >> 17; k ^= k << 5; v += (k & 0xFFFF) / 65536f - 0.5f; }
                        n[y * w + x] = v;
                    }
                }
            });
            float[] a = Plane.Soft(n, w, h, 0.6);
            for (int i = 0; i < n.Length; i++) n[i] = a[i] * (e[i] * 1.7f + 0.004f);
            return n;
        }

        static int Mirror(int i, int n)
        {
            if (n == 1) return 0;
            while (i < 0 || i >= n) i = i < 0 ? -i : 2 * n - 2 - i;
            return i;
        }

        static float[] Coded(float[] p)
        {
            float[] r = new float[p.Length];
            for (int i = 0; i < r.Length; i++) r[i] = Photo.Code(p[i]) / 255;
            return r;
        }
    }
}
