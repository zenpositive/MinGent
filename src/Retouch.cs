using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using MinGent.Workspace;

namespace MinGent
{
    sealed class Patch
    {
        int kw, kh, x0, y0, w, h, ex, ey, ew, eh;
        int[] full, wide, ringX, ringY, ringC;
        byte[] much;
        bool[] looks;
        double bx, by, bw;
        readonly List<Level> levels = new List<Level>(), own = new List<Level>();
        public bool Still;
        public double Grain;

        sealed class Level
        {
            public double Size;
            public float[] U, V, Y, X1, Y1;
        }

        sealed class Lit
        {
            public int X, Y, W, H, Step;
            public float[] P;

            public float At(double x, double y)
            {
                x = (x - X + 0.5) / Step - 0.5; y = (y - Y + 0.5) / Step - 0.5;
                int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
                if (ix < 0 || iy < 0 || ix >= W - 1 || iy >= H - 1) return float.NaN;
                float fx = (float)(x - ix), fy = (float)(y - iy);
                int q = iy * W + ix;
                return (P[q] * (1 - fx) + P[q + 1] * fx) * (1 - fy) + (P[q + W] * (1 - fx) + P[q + W + 1] * fx) * fy;
            }

            public static Lit Of(int[] px, int W, int H, int x0, int y0, int x1, int y1, int step)
            {
                x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(W, x1); y1 = Math.Min(H, y1);
                Lit l = new Lit { X = x0, Y = y0, Step = step, W = (x1 - x0) / step, H = (y1 - y0) / step };
                if (l.W < 3 || l.H < 3) return null;
                l.P = new float[l.W * l.H];
                for (int j = 0; j < l.H; j++)
                    for (int i = 0; i < l.W; i++)
                    {
                        int s = 0;
                        for (int b = 0; b < step; b++) { int q = (y0 + j * step + b) * W + x0 + i * step; for (int a = 0; a < step; a++) { int c = px[q + a]; s += (c >> 16 & 255) * 77 + (c >> 8 & 255) * 151 + (c & 255) * 28; } }
                        l.P[j * l.W + i] = s / (256f * step * step);
                    }
                return l;
            }
        }

        void Study(List<Level> into, bool thing)
        {
            int size = Math.Max(1, (int)Math.Round(Math.Sqrt((thing ? w * (double)h : ew * (double)eh) / 90000)));
            for (int n = 0; n < 4; n++, size *= 2)
            {
                Lit l = Lit.Of(wide, ew, eh, 0, 0, ew, eh, size);
                if (l == null || Math.Min(l.W, l.H) < 10 || thing && Math.Min(w, h) / size < 7) break;
                List<float> u = new List<float>(), v = new List<float>(), y = new List<float>(), gx = new List<float>(), gy = new List<float>();
                int hop = Math.Max(1, (int)Math.Sqrt((thing ? w * (double)h / size / size : l.W * (double)l.H) / 5000));
                for (int j = 1; j < l.H - 1; j += hop)
                    for (int i = 1; i < l.W - 1; i += hop)
                    {
                        int q = j * l.W + i;
                        if (thing) { int a = (int)((i + 0.5) * size) + ex - x0, b = (int)((j + 0.5) * size) + ey - y0; if (a < 0 || b < 0 || a >= w || b >= h || much[b * w + a] < 40) continue; }
                        u.Add((float)((i + 0.5) * size - 0.5 + ex - bx)); v.Add((float)((j + 0.5) * size - 0.5 + ey - by));
                        y.Add(l.P[q]); gx.Add((l.P[q + 1] - l.P[q - 1]) / (2 * size)); gy.Add((l.P[q + l.W] - l.P[q - l.W]) / (2 * size));
                    }
                if (u.Count < 60) break;
                into.Insert(0, new Level { Size = size, U = u.ToArray(), V = v.ToArray(), Y = y.ToArray(), X1 = gx.ToArray(), Y1 = gy.ToArray() });
            }
        }

        double Settle(int[] px, int W, int H, double[] pose, List<Level> levels, bool shift)
        {
            double share = 0;
            double[] was = (double[])pose.Clone();
            foreach (Level l in levels)
            {
                double s = Math.Sqrt(pose[0] * pose[0] + pose[1] * pose[1]);
                double left = 1e9, top = 1e9, right = -1e9, bottom = -1e9;
                foreach (double[] c in new[] { new double[] { ex - bx, ey - by }, new double[] { ex + ew - bx, ey - by }, new double[] { ex - bx, ey + eh - by }, new double[] { ex + ew - bx, ey + eh - by } })
                {
                    double x = pose[2] + pose[0] * c[0] - pose[1] * c[1], y = pose[3] + pose[1] * c[0] + pose[0] * c[1];
                    left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
                int step = Math.Max(1, (int)Math.Round(l.Size * s)), room = 6 * step + 4;
                Lit f = Lit.Of(px, W, H, (int)left - room, (int)top - room, (int)right + room, (int)bottom + room, step);
                if (f == null) return 0;
                double shade = 0, scale = 12;
                for (int round = 0; round < 12; round++)
                {
                    double[,] h = new double[5, 6];
                    double[] j = new double[5];
                    List<float> off = new List<float>();
                    int n = 0, good = 0;
                    for (int i = 0; i < l.U.Length; i++)
                    {
                        double u = l.U[i], v = l.V[i];
                        float q = f.At(pose[2] + pose[0] * u - pose[1] * v, pose[3] + pose[1] * u + pose[0] * v);
                        if (float.IsNaN(q)) continue;
                        double e = q - l.Y[i] - shade, z = Math.Abs(e) / (scale * 3), k = z >= 1 ? 0 : (1 - z * z) * (1 - z * z);
                        n++;
                        off.Add((float)Math.Abs(e));
                        if (Math.Abs(e) < 9 + 2.5 * Grain) good++;
                        if (k <= 0) continue;
                        double gx = l.X1[i], gy = l.Y1[i];
                        j[0] = shift ? 0 : (gx * u + gy * v) / 100; j[1] = shift ? 0 : (gy * u - gx * v) / 100; j[2] = gx; j[3] = gy; j[4] = 1;
                        for (int a = 0; a < 5; a++) { for (int b = a; b < 5; b++) h[a, b] += k * j[a] * j[b]; h[a, 5] += k * j[a] * e; }
                    }
                    if (n < 40) return 0;
                    share = good / (double)n;
                    off.Sort();
                    scale = Math.Max(3 + Grain * 0.6, 1.5 * off[off.Count / 2]);
                    for (int a = 0; a < 5; a++) { for (int b = 0; b < a; b++) h[a, b] = h[b, a]; h[a, a] *= 1.0001; }
                    h[0, 0] += 1e-3; h[1, 1] += 1e-3; h[2, 2] += 1e-3; h[3, 3] += 1e-3;
                    double[] d = Solve(h);
                    if (d == null) break;
                    double da = 1 + d[0] / 100, db = d[1] / 100, t = da * da + db * db, ia = da / t, ib = -db / t, tx = -(ia * d[2] - ib * d[3]), ty = -(ib * d[2] + ia * d[3]);
                    double cx = pose[2] + pose[0] * tx - pose[1] * ty, cy = pose[3] + pose[1] * tx + pose[0] * ty, na = pose[0] * ia - pose[1] * ib, nb = pose[0] * ib + pose[1] * ia;
                    pose[0] = na; pose[1] = nb; pose[2] = cx; pose[3] = cy;
                    shade += d[4];
                    if (Math.Abs(d[2]) + Math.Abs(d[3]) < 0.02 * l.Size && Math.Abs(d[0]) + Math.Abs(d[1]) < 0.01) break;
                }
            }
            double grown = Math.Sqrt((pose[0] * pose[0] + pose[1] * pose[1]) / (was[0] * was[0] + was[1] * was[1]));
            if (grown < 0.8 || grown > 1.25 || Math.Abs(pose[2] - was[2]) > 0.12 * W || Math.Abs(pose[3] - was[3]) > 0.12 * W) return 0;
            return share;
        }

        static double[] Solve(double[,] m)
        {
            const int N = 5;
            for (int c = 0; c < N; c++)
            {
                int p = c;
                for (int r = c + 1; r < N; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[p, c])) p = r;
                if (Math.Abs(m[p, c]) < 1e-9) return null;
                if (p != c) for (int k = 0; k <= N; k++) { double t = m[c, k]; m[c, k] = m[p, k]; m[p, k] = t; }
                for (int r = 0; r < N; r++) if (r != c) { double q = m[r, c] / m[c, c]; for (int k = c; k <= N; k++) m[r, k] -= q * m[c, k]; }
            }
            double[] x = new double[N];
            for (int i = 0; i < N; i++) x[i] = m[i, N] / m[i, i];
            return x;
        }

        public sealed class Place { public double[] Shade = new double[3], Pose, Off = new double[2]; public double Sure; }

        static readonly sbyte[] dust = Dust();

        static sbyte[] Dust()
        {
            Random r = new Random(7);
            double[] g = new double[65536];
            for (int i = 0; i < g.Length; i++) g[i] = Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
            sbyte[] s = new sbyte[65536];
            for (int i = 0; i < s.Length; i++) s[i] = (sbyte)Math.Max(-120, Math.Min(120, (g[i] + 0.5 * g[i + 1 & 65535] + 0.5 * g[i + 256 & 65535]) * 32 / 1.225));
            return s;
        }

        static int Far(int a, int b) { return Math.Max(Math.Abs((a >> 16 & 255) - (b >> 16 & 255)), Math.Max(Math.Abs((a >> 8 & 255) - (b >> 8 & 255)), Math.Abs((a & 255) - (b & 255)))); }

        static float[] Wide(float[] a, int w, int h, int r)
        {
            float[] t = new float[a.Length], o = new float[a.Length];
            for (int y = 0; y < h; y++)
            {
                float s = 0;
                for (int x = -r; x < w; x++)
                {
                    if (x + r < w) s += a[y * w + x + r];
                    if (x - r - 1 >= 0) s -= a[y * w + x - r - 1];
                    if (x >= 0) t[y * w + x] = s / (2 * r + 1);
                }
            }
            for (int x = 0; x < w; x++)
            {
                float s = 0;
                for (int y = -r; y < h; y++)
                {
                    if (y + r < h) s += t[(y + r) * w + x];
                    if (y - r - 1 >= 0) s -= t[(y - r - 1) * w + x];
                    if (y >= 0) o[y * w + x] = s / (2 * r + 1);
                }
            }
            return o;
        }

        public static Patch Of(Bitmap before, Bitmap after, double[] box)
        {
            int W = before.Width, H = before.Height;
            int[] a = Pixels.Read(before), b = Pixels.Read(after);
            int l = W, t = H, r = -1, e = -1;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (Far(a[y * W + x], b[y * W + x]) > 3) { if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > e) e = y; }
            if (r < 0) return null;
            const int Soft = 12;
            Patch p = new Patch { kw = W, kh = H, x0 = Math.Max(0, l - Soft), y0 = Math.Max(0, t - Soft), bx = (box[0] + box[2] / 2) * W, by = (box[1] + box[3] / 2) * H, bw = box[2] };
            p.w = Math.Min(W, r + 1 + Soft) - p.x0; p.h = Math.Min(H, e + 1 + Soft) - p.y0;
            p.much = new byte[p.w * p.h];
            float[] m = new float[p.w * p.h];
            for (int y = 0; y < p.h; y++)
                for (int x = 0; x < p.w; x++)
                {
                    int q = (y + p.y0) * W + x + p.x0, i = y * p.w + x;
                    m[i] = Far(a[q], b[q]) > 3 ? 1 : 0;
                }
            m = Wide(m, p.w, p.h, 6);
            for (int i = 0; i < m.Length; i++) m[i] = m[i] > 0.002f ? 1 : 0;
            m = Wide(m, p.w, p.h, 4);
            for (int i = 0; i < m.Length; i++) p.much[i] = (byte)Math.Max(0, Math.Min(255, m[i] * 255 + 0.5f));
            List<int> rx = new List<int>(), ry = new List<int>(), rc = new List<int>();
            int far = Math.Max(W / 18, Math.Max(14, Math.Min(p.w, p.h) / 7)), hop = Math.Max(2, (int)Math.Sqrt(2.0 * (p.w + p.h + 2 * far) * far / 900));
            for (int y = p.y0 - far; y < p.y0 + p.h + far; y += hop)
                for (int x = p.x0 - far; x < p.x0 + p.w + far; x += hop)
                {
                    if (x < 0 || y < 0 || x >= W || y >= H || x >= p.x0 && x < p.x0 + p.w && y >= p.y0 && y < p.y0 + p.h) continue;
                    rx.Add(x); ry.Add(y); rc.Add(a[y * W + x]);
                }
            for (int y = 0; y < p.h && rx.Count < 60; y += 2) for (int x = 0; x < p.w; x += 2) if (p.much[y * p.w + x] == 0) { rx.Add(x + p.x0); ry.Add(y + p.y0); rc.Add(a[(y + p.y0) * W + x + p.x0]); }
            p.ex = Math.Max(0, p.x0 - far); p.ey = Math.Max(0, p.y0 - far);
            p.ew = Math.Min(W, p.x0 + p.w + far) - p.ex; p.eh = Math.Min(H, p.y0 + p.h + far) - p.ey;
            p.wide = new int[p.ew * p.eh]; p.full = new int[p.ew * p.eh];
            for (int y = 0; y < p.eh; y++) { Array.Copy(a, (y + p.ey) * W + p.ex, p.wide, y * p.ew, p.ew); Array.Copy(b, (y + p.ey) * W + p.ex, p.full, y * p.ew, p.ew); }
            int[] bins = new int[32768];
            int thing = 0;
            for (int y = 0; y < p.h; y++)
                for (int x = 0; x < p.w; x++)
                {
                    int q = (y + p.y0) * W + x + p.x0, c = a[q];
                    if (Far(c, b[q]) > 14) { bins[(c >> 19 & 31) << 10 | (c >> 11 & 31) << 5 | c >> 3 & 31]++; thing++; }
                }
            p.looks = new bool[32768];
            int[] rank = new int[32768];
            for (int i = 0; i < rank.Length; i++) rank[i] = i;
            int[] many = (int[])bins.Clone();
            Array.Sort(many, rank);
            int had = 0;
            for (int o = rank.Length - 1; o >= 0 && had < thing * 0.8; o--)
            {
                int i = rank[o];
                if (bins[i] < Math.Max(4, thing * 0.004)) break;
                had += bins[i];
                for (int r1 = Math.Max(0, (i >> 10) - 1); r1 <= Math.Min(31, (i >> 10) + 1); r1++) for (int g1 = Math.Max(0, (i >> 5 & 31) - 1); g1 <= Math.Min(31, (i >> 5 & 31) + 1); g1++) for (int b1 = Math.Max(0, (i & 31) - 1); b1 <= Math.Min(31, (i & 31) + 1); b1++) p.looks[r1 << 10 | g1 << 5 | b1] = true;
            }
            p.Study(p.levels, false);
            p.Study(p.own, true);
            p.ringX = rx.ToArray(); p.ringY = ry.ToArray(); p.ringC = rc.ToArray();
            return p;
        }

        static double Middle(List<int> l) { l.Sort(); int n = l.Count; return n == 0 ? 0 : (l[(n - 1) / 2] + l[n / 2]) / 2.0; }

        static int Mix(int[] s, int w, int h, double u, double v)
        {
            int ix = (int)Math.Floor(u), iy = (int)Math.Floor(v), fx = (int)((u - ix) * 256), fy = (int)((v - iy) * 256);
            if (ix < 0) { ix = 0; fx = 0; } else if (ix > w - 2) { ix = Math.Max(0, w - 2); fx = 255; }
            if (iy < 0) { iy = 0; fy = 0; } else if (iy > h - 2) { iy = Math.Max(0, h - 2); fy = 255; }
            int q = iy * w + ix, right = Math.Min(s.Length - 1, q + 1), down = Math.Min(s.Length - 1, q + w), both = Math.Min(s.Length - 1, q + w + 1);
            uint p0 = (uint)s[q], p1 = (uint)s[right], p2 = (uint)s[down], p3 = (uint)s[both], w3 = (uint)(fx * fy) >> 8, w1 = (uint)fx - w3, w2 = (uint)fy - w3, w0 = 256 - (uint)fx - w2;
            uint rb = ((p0 & 0xFF00FF) * w0 + (p1 & 0xFF00FF) * w1 + (p2 & 0xFF00FF) * w2 + (p3 & 0xFF00FF) * w3) >> 8 & 0xFF00FF, g = ((p0 >> 8 & 0xFF) * w0 + (p1 >> 8 & 0xFF) * w1 + (p2 >> 8 & 0xFF) * w2 + (p3 >> 8 & 0xFF) * w3) & 0xFF00;
            return (int)(rb | g);
        }

        public void Lay(int[] px, int W, int H, double[] at, double t, Place now)
        {
            double k = W / (double)kw;
            double[] pose = { k, 0, bx * W / kw, by * H / kh }, lit = now.Shade;
            if (!Still)
            {
                double[] told = { k * (at[2] <= 0 ? 1 : at[2] / bw), 0, at[0] * W, at[1] * H };
                double[] one = now.Pose == null ? null : (double[])now.Pose.Clone(), two = (double[])told.Clone();
                double fits = one == null ? 0 : Settle(px, W, H, one, levels, false);
                if (fits < 0.55) { double other = Settle(px, W, H, two, levels, false); if (other > fits) { fits = other; one = two; } }
                if (fits > 0.3) { pose = one; now.Pose = one; } else pose = now.Pose ?? told;
                now.Sure = fits;
            }
            double pa = pose[0], pb = pose[1], cx = pose[2], cy = pose[3], pn = pa * pa + pb * pb, sx = 0, sy = 0;
            if (!Still && own.Count > 0)
            {
                double[] here = (double[])pose.Clone(), there = { pa, pb, cx + now.Off[0], cy + now.Off[1] };
                double plain = Match(px, W, H, pose), a1 = Settle(px, W, H, here, own, true), a2 = now.Off[0] == 0 && now.Off[1] == 0 ? 0 : Settle(px, W, H, there, own, true);
                if (a2 >= a1) { a1 = a2; here = there; }
                if (a1 > 0.45 && 1 - a1 < (1 - plain) * 0.8 && Math.Abs(here[2] - cx) + Math.Abs(here[3] - cy) > 0.8) { sx = here[2] - cx; sy = here[3] - cy; now.Off[0] = sx; now.Off[1] = sy; }
                else if (a1 < 0.3) { sx = now.Off[0]; sy = now.Off[1]; }
                else now.Off[0] = now.Off[1] = 0;
            }
            bool same = Still && Math.Abs(k - 1) < 1e-9;
            int beyond = Still ? 0 : kw / 9, gl = x0 == 0 ? beyond : 0, gr = x0 + w >= kw ? beyond : 0, gt = y0 == 0 ? beyond : 0, gb = y0 + h >= kh ? beyond : 0;
            double l0 = 1e9, t0 = 1e9, r0 = -1e9, b0 = -1e9;
            for (int c = 0; c < 4; c++)
            {
                double u = (c % 2 == 0 ? x0 - gl : x0 + w + gr) - bx, v = (c / 2 == 0 ? y0 - gt : y0 + h + gb) - by, x = cx + sx + pa * u - pb * v, y = cy + sy + pb * u + pa * v;
                l0 = Math.Min(l0, x); r0 = Math.Max(r0, x); t0 = Math.Min(t0, y); b0 = Math.Max(b0, y);
            }
            int left = Math.Max(0, (int)Math.Floor(l0)), top = Math.Max(0, (int)Math.Floor(t0)), right = Math.Min(W, (int)Math.Ceiling(r0)), bottom = Math.Min(H, (int)Math.Ceiling(b0));
            int nw = right - left, nh = bottom - top;
            if (nw < 2 || nh < 2) return;
            List<int>[] each = new List<int>[15];
            for (int i = 0; i < 15; i++) each[i] = new List<int>();
            List<int>[] raw = { new List<int>(), new List<int>(), new List<int>() };
            for (int i = 0; i < ringC.Length; i++)
            {
                double ru = ringX[i] - bx, rv = ringY[i] - by;
                int x = (int)Math.Round(cx + pa * ru - pb * rv), y = (int)Math.Round(cy + pb * ru + pa * rv);
                if (x < 0 || y < 0 || x >= W || y >= H || Covered(x - cx - sx, y - cy - sy, pa, pb, pn)) continue;
                int c = px[y * W + x], q = (ringX[i] > x0 + w / 2 ? 1 : 0) + (ringY[i] > y0 + h / 2 ? 2 : 0);
                int[] d = new int[3];
                bool near = true;
                for (int j = 0; j < 3; j++) { d[j] = (c >> 16 - 8 * j & 255) - (ringC[i] >> 16 - 8 * j & 255); if (Math.Abs(d[j] - lit[j]) > 42 + 3 * Grain) near = false; }
                for (int j = 0; j < 3; j++) raw[j].Add(d[j]);
                if (near) for (int j = 0; j < 3; j++) { each[q * 3 + j].Add(d[j]); each[12 + j].Add(d[j]); }
            }
            bool sure = each[12].Count > ringC.Length * 0.3;
            double[] off = new double[12];
            if (sure) for (int j = 0; j < 3; j++) lit[j] = Middle(each[12 + j]);
            else if (raw[0].Count > 30)
            {
                double[] mid = { Middle(raw[0]), Middle(raw[1]), Middle(raw[2]) };
                bool even = true;
                for (int j = 0; j < 3; j++) { double m = mid[j]; if (Middle(raw[j].ConvertAll(delegate(int q) { return (int)Math.Abs(q - m); })) > 13 + Grain) even = false; }
                if (even) for (int j = 0; j < 3; j++) lit[j] = mid[j];
            }
            for (int q = 0; q < 4; q++) for (int j = 0; j < 3; j++) off[q * 3 + j] = each[q * 3].Count < Math.Max(14, ringC.Length / 12) ? lit[j] : Middle(each[q * 3 + j]);
            int[] zone = null;
            float[] more = null;
            if (!Still)
            {
                int z = Math.Max(24, W / 13);
                zone = new[] { Math.Max(0, left - z), Math.Max(0, top - z), Math.Min(W, right + z), Math.Min(H, bottom + z) };
                more = Rest(px, W, zone, pose, sx, sy, lit);
                if (more == null) zone = null; else { left = zone[0]; top = zone[1]; right = zone[2]; bottom = zone[3]; nw = right - left; nh = bottom - top; }
            }
            double cell;
            int gw, gh;
            float[] free = Front(px, W, H, pose, sx, sy, lit, zone, more, out cell, out gw, out gh);
            int seed = (int)(Math.Abs(t * 7919.77) % 65536);
            Pixels.Rows(nh, delegate(int from, int to)
            {
                for (int j = from; j < to; j++)
                    for (int i = 0; i < nw; i++)
                    {
                        double qx = i + left - cx - sx, qy = j + top - cy - sy, u = (pa * qx + pb * qy) / pn + bx - x0, v = (pa * qy - pb * qx) / pn + by - y0;
                        int ui = (int)Math.Round(u), vi = (int)Math.Round(v);
                        if (ui < 0 && ui >= -gl) ui = 0; else if (ui >= w && ui < w + gr) ui = w - 1;
                        if (vi < 0 && vi >= -gt) vi = 0; else if (vi >= h && vi < h + gb) vi = h - 1;
                        bool within = ui >= 0 && vi >= 0 && ui < w && vi < h;
                        if (!within && more == null) continue;
                        double a = within ? much[vi * w + ui] / 255.0 : 0;
                        if (more != null) a = Math.Max(a, more[j * nw + i]);
                        if (a <= 0) continue;
                        if (free != null)
                        {
                            double gx = Math.Max(0, Math.Min(gw - 1.001, (u + x0 - ex) / cell - 0.5)), gy = Math.Max(0, Math.Min(gh - 1.001, (v + y0 - ey) / cell - 0.5));
                            int ix = (int)gx, iy = (int)gy, q = iy * gw + ix;
                            double hx = gx - ix, hy = gy - iy, z = (free[q] * (1 - hx) + free[q + 1] * hx) * (1 - hy) + (free[q + gw] * (1 - hx) + free[q + gw + 1] * hx) * hy;
                            z = Math.Max(0, Math.Min(1, (z - 0.35) / 0.3));
                            a *= z * z * (3 - 2 * z);
                            if (a <= 0) continue;
                        }
                        double fx = Math.Max(0, Math.Min(1, u / w)), fy = Math.Max(0, Math.Min(1, v / h));
                        double or = (off[0] * (1 - fx) + off[3] * fx) * (1 - fy) + (off[6] * (1 - fx) + off[9] * fx) * fy, og = (off[1] * (1 - fx) + off[4] * fx) * (1 - fy) + (off[7] * (1 - fx) + off[10] * fx) * fy, ob = (off[2] * (1 - fx) + off[5] * fx) * (1 - fy) + (off[8] * (1 - fx) + off[11] * fx) * fy;
                        int m = (j + top) * W + i + left, n = px[m], o = same ? full[(vi + y0 - ey) * ew + ui + x0 - ex] : Mix(full, ew, eh, (pa * (qx + sx) + pb * (qy + sy)) / pn + bx - ex, (pa * (qy + sy) - pb * (qx + sx)) / pn + by - ey);
                        double g = Grain > 0.8 ? dust[seed + i + j * 257 & 65535] * Grain / 32 : 0, e = 1 - a;
                        px[m] = Tone((n >> 16 & 255) * e + ((o >> 16 & 255) + or + g) * a) << 16 | Tone((n >> 8 & 255) * e + ((o >> 8 & 255) + og + g) * a) << 8 | Tone((n & 255) * e + ((o & 255) + ob + g) * a);
                    }
            });
        }

        float[] Rest(int[] px, int W, int[] zone, double[] pose, double sx, double sy, double[] lit)
        {
            int zw = zone[2] - zone[0], zh = zone[3] - zone[1];
            byte[] kind = new byte[zw * zh];
            double pa = pose[0], pb = pose[1], pn = pa * pa + pb * pb, limit = 24 + 2.4 * Grain;
            MinGent.Pixels.Rows(zh, delegate(int from, int to)
            {
                for (int j = from; j < to; j++)
                    for (int i = 0; i < zw; i++)
                    {
                        double qx = i + zone[0] - pose[2], qy = j + zone[1] - pose[3];
                        if (Cover(qx - sx, qy - sy, pa, pb, pn) > 170) { kind[j * zw + i] = 2; continue; }
                        int u = (int)Math.Round((pa * qx + pb * qy) / pn + bx - ex), v = (int)Math.Round((pa * qy - pb * qx) / pn + by - ey);
                        if (u < 0 || v < 0 || u >= ew || v >= eh) continue;
                        int c = px[(j + zone[1]) * W + i + zone[0]], o = full[v * ew + u];
                        double r = (c >> 16 & 255) - lit[0], g = (c >> 8 & 255) - lit[1], b = (c & 255) - lit[2];
                        if (Math.Max(Math.Abs(r - (o >> 16 & 255)), Math.Max(Math.Abs(g - (o >> 8 & 255)), Math.Abs(b - (o & 255)))) < limit) continue;
                        kind[j * zw + i] = (byte)(looks[Math.Max(0, Math.Min(31, (int)r >> 3)) << 10 | Math.Max(0, Math.Min(31, (int)g >> 3)) << 5 | Math.Max(0, Math.Min(31, (int)b >> 3))] ? 1 : 4);
                    }
            });
            Stack<int> s = new Stack<int>();
            for (int i = 0; i < kind.Length; i++)
            {
                if (kind[i] != 2) continue;
                int x = i % zw, y = i / zw;
                if (x > 0 && kind[i - 1] == 1 || x < zw - 1 && kind[i + 1] == 1 || y > 0 && kind[i - zw] == 1 || y < zh - 1 && kind[i + zw] == 1) s.Push(i);
            }
            int found = 0;
            while (s.Count > 0)
            {
                int i = s.Pop(), x = i % zw, y = i / zw;
                for (int d = 0; d < 4; d++)
                {
                    int k = d == 0 && x > 0 ? i - 1 : d == 1 && x < zw - 1 ? i + 1 : d == 2 && y > 0 ? i - zw : d == 3 && y < zh - 1 ? i + zw : -1;
                    if (k >= 0 && kind[k] == 1) { kind[k] = 3; found++; s.Push(k); }
                }
            }
            int inside = 0, rim = 0;
            for (int i = 0; i < kind.Length; i++)
            {
                if (kind[i] == 2) inside++;
                else if (kind[i] == 3) { int x = i % zw, y = i / zw; if (x < 2 && zone[0] > 0 || y < 2 && zone[1] > 0 || x > zw - 3 && zone[2] < W || y > zh - 3 && zone[3] < px.Length / W) rim++; }
            }
            if (found < 12 || found > inside * 0.5 || rim > Math.Max(8, found * 0.02)) return null;
            List<int> edge = new List<int>();
            for (int i = 0; i < kind.Length; i++) if (kind[i] == 3) edge.Add(i);
            for (int step = Math.Max(5, W / 150); step > 0 && edge.Count > 0; step--)
            {
                List<int> next = new List<int>();
                foreach (int i in edge)
                {
                    int x = i % zw, y = i / zw;
                    for (int d = 0; d < 4; d++)
                    {
                        int k = d == 0 && x > 0 ? i - 1 : d == 1 && x < zw - 1 ? i + 1 : d == 2 && y > 0 ? i - zw : d == 3 && y < zh - 1 ? i + zw : -1;
                        if (k >= 0 && (kind[k] == 4 || kind[k] == 1)) { kind[k] = 3; next.Add(k); }
                    }
                }
                edge = next;
            }
            float[] m = new float[kind.Length];
            for (int i = 0; i < m.Length; i++) m[i] = kind[i] == 3 ? 1 : 0;
            m = Wide(m, zw, zh, 5);
            for (int i = 0; i < m.Length; i++) m[i] = m[i] > 0.02f ? 1 : 0;
            return Wide(m, zw, zh, 2);
        }

        bool Covered(double x, double y, double pa, double pb, double pn) { return Cover(x, y, pa, pb, pn) > 0; }

        int Cover(double x, double y, double pa, double pb, double pn)
        {
            int u = (int)Math.Round((pa * x + pb * y) / pn + bx - x0), v = (int)Math.Round((pa * y - pb * x) / pn + by - y0);
            return u >= 0 && v >= 0 && u < w && v < h ? much[v * w + u] : 0;
        }

        double Match(int[] px, int W, int H, double[] pose)
        {
            if (own.Count == 0) return 0;
            Level l = own[own.Count - 1];
            List<double> off = new List<double>();
            for (int i = 0; i < l.U.Length; i += 3)
            {
                int x = (int)Math.Round(pose[2] + pose[0] * l.U[i] - pose[1] * l.V[i]), y = (int)Math.Round(pose[3] + pose[1] * l.U[i] + pose[0] * l.V[i]);
                if (x < 0 || y < 0 || x >= W || y >= H) continue;
                int c = px[y * W + x];
                off.Add(((c >> 16 & 255) * 77 + (c >> 8 & 255) * 151 + (c & 255) * 28) / 256.0 - l.Y[i]);
            }
            if (off.Count < 20) return 0;
            List<double> s = new List<double>(off);
            s.Sort();
            double mid = s[s.Count / 2];
            int good = 0;
            foreach (double d in off) if (Math.Abs(d - mid) < 9 + 2.5 * Grain) good++;
            return good / (double)off.Count;
        }

        float[] Front(int[] px, int W, int H, double[] pose, double sx, double sy, double[] lit, int[] zone, float[] more, out double cell, out int gw, out int gh)
        {
            cell = Math.Max(3, Math.Min(w, h) / 36.0);
            gw = Math.Max(2, (int)Math.Ceiling(ew / cell)); gh = Math.Max(2, (int)Math.Ceiling(eh / cell));
            bool[] other = new bool[gw * gh], rim = new bool[gw * gh], some = new bool[gw * gh], begin = new bool[gw * gh];
            double most = 27 + 2.6 * Grain;
            int all = 0, hit = 0;
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    double sum = 0, mx = (x + 0.5) * cell + ex, my = (y + 0.5) * cell + ey, pn = pose[0] * pose[0] + pose[1] * pose[1];
                    int n = 0, mu = (int)mx - x0, mv = (int)my - y0;
                    bool part = mu >= 0 && mv >= 0 && mu < w && mv < h && much[mv * w + mu] > 0;
                    double ox = part ? sx : 0, oy = part ? sy : 0;
                    for (int s = 0; s < 9; s++)
                    {
                        int u = (int)((x + (s % 3 + 0.5) / 3) * cell), v = (int)((y + (s / 3 + 0.5) / 3) * cell);
                        if (u >= ew || v >= eh) continue;
                        double ru = u + ex - bx, rv = v + ey - by;
                        int fx = (int)Math.Round(pose[2] + ox + pose[0] * ru - pose[1] * rv), fy = (int)Math.Round(pose[3] + oy + pose[1] * ru + pose[0] * rv);
                        if (fx < 0 || fy < 0 || fx >= W || fy >= H || more != null && fx >= zone[0] && fy >= zone[1] && fx < zone[2] && fy < zone[3] && more[(fy - zone[1]) * (zone[2] - zone[0]) + fx - zone[0]] > 0.1f || !part && (sx != 0 || sy != 0) && Covered(fx - pose[2] - sx, fy - pose[3] - sy, pose[0], pose[1], pn)) continue;
                        int c = px[fy * W + fx], o = wide[v * ew + u];
                        sum += Math.Max(Math.Abs((c >> 16 & 255) - (o >> 16 & 255) - lit[0]), Math.Max(Math.Abs((c >> 8 & 255) - (o >> 8 & 255) - lit[1]), Math.Abs((c & 255) - (o & 255) - lit[2])));
                        n++;
                    }
                    int i = y * gw + x;
                    rim[i] = n > 0 && !(mx >= x0 && mx < x0 + w && my >= y0 && my < y0 + h);
                    other[i] = n > 0 && sum / n > most;
                    some[i] = !part && n > 0 && sum / n > most * 0.36 + 2;
                    begin[i] = rim[i] && other[i];
                    if (rim[i]) { all++; if (other[i]) hit++; }
                }
            if (hit < Math.Max(3, all * 0.05)) return null;
            if (hit > all * 0.8) return new float[gw * gh];
            bool[] shut = Grown(Grown(other, gw, gh, true), gw, gh, false);
            for (int i = 0; i < shut.Length; i++) shut[i] |= other[i] || some[i];
            bool[] front = Reach(shut, begin, gw, gh, true), core = Grown(Grown(front, gw, gh, false), gw, gh, false);
            core = Grown(Grown(core, gw, gh, true), gw, gh, true);
            for (int i = 0; i < front.Length; i++) front[i] = front[i] && (core[i] || rim[i]);
            front = Reach(front, begin, gw, gh, true);
            bool[] open = Reach(front, rim, gw, gh, false);
            int over = 0;
            foreach (bool q in open) if (!q) over++;
            if (over > open.Length * 0.35)
            {
                bool[] seen = new bool[open.Length], seed = new bool[open.Length];
                for (int i = 0; i < open.Length; i++)
                {
                    if (!open[i] || seen[i]) continue;
                    Array.Clear(seed, 0, seed.Length);
                    seed[i] = true;
                    bool[] one = Reach(open, seed, gw, gh, true);
                    int size = 0;
                    for (int j = 0; j < one.Length; j++) if (one[j]) { size++; seen[j] = true; }
                    if (size < open.Length * 0.14) for (int j = 0; j < one.Length; j++) if (one[j]) open[j] = false;
                }
            }
            float[] free = new float[gw * gh], soft = new float[gw * gh];
            for (int i = 0; i < free.Length; i++) free[i] = open[i] ? 1 : 0;
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    float s = 0;
                    int n = 0;
                    for (int j = Math.Max(0, y - 1); j <= Math.Min(gh - 1, y + 1); j++) for (int i = Math.Max(0, x - 1); i <= Math.Min(gw - 1, x + 1); i++) { s += free[j * gw + i]; n++; }
                    soft[y * gw + x] = s / n;
                }
            return soft;
        }

        static bool[] Grown(bool[] a, int w, int h, bool more)
        {
            bool[] o = new bool[a.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool any = a[y * w + x];
                    for (int j = Math.Max(0, y - 1); j <= Math.Min(h - 1, y + 1) && any != more; j++) for (int i = Math.Max(0, x - 1); i <= Math.Min(w - 1, x + 1); i++) if (a[j * w + i] == more) { any = more; break; }
                    o[y * w + x] = any;
                }
            return o;
        }

        static bool[] Reach(bool[] a, bool[] from, int w, int h, bool what)
        {
            bool[] got = new bool[a.Length];
            Stack<int> s = new Stack<int>();
            for (int i = 0; i < a.Length; i++) if (from[i] && a[i] == what) { got[i] = true; s.Push(i); }
            while (s.Count > 0)
            {
                int i = s.Pop(), x = i % w, y = i / w;
                foreach (int d in new[] { -1, 1, -w, w })
                {
                    if (d == -1 && x == 0 || d == 1 && x == w - 1 || d == -w && y == 0 || d == w && y == h - 1) continue;
                    int j = i + d;
                    if (!got[j] && a[j] == what) { got[j] = true; s.Push(j); }
                }
            }
            return got;
        }

        static int Tone(double v) { return v <= 0 ? 0 : v >= 254.5 ? 255 : (int)(v + 0.5); }
    }

    sealed class Retouch
    {
        const int N = 17;
        public readonly List<string> Tones = new List<string>();
        public double Quiet, Crisp, At = -1, Noise, Beat;
        long[] table;
        int[] px, before;
        short[] luma;
        double last = double.NaN;
        Dictionary<Patch, Patch.Place> lit = new Dictionary<Patch, Patch.Place>();

        public string Spec { get { return "R" + string.Join(";", Tones.ToArray()) + "|" + Quiet.ToString(CultureInfo.InvariantCulture) + "|" + Crisp.ToString(CultureInfo.InvariantCulture) + "|" + At.ToString(CultureInfo.InvariantCulture); } }

        public Retouch Same() { Retouch r = (Retouch)MemberwiseClone(); r.px = r.before = null; r.luma = null; r.last = double.NaN; r.lit = new Dictionary<Patch, Patch.Place>(); return r; }

        public void Fit(Bitmap was, Bitmap now)
        {
            int W = Math.Min(was.Width, now.Width), H = Math.Min(was.Height, now.Height), n = N * N * N;
            int[] a = Pixels.Read(was), b = Pixels.Read(now);
            int hop = Math.Max(1, (int)Math.Sqrt(W * (double)H / 260000));
            List<int> from = new List<int>(), to = new List<int>();
            for (int y = 0; y < H; y += hop) for (int x = 0; x < W; x += hop) { from.Add(a[y * was.Width + x]); to.Add(b[y * now.Width + x]); }
            double[][] map = { new double[n], new double[n], new double[n] };
            double[] weight = new double[n];
            int[] node = new int[8];
            double[] part = new double[8];
            for (int round = 0; round < 7; round++)
            {
                double[][] sum = { new double[n], new double[n], new double[n] };
                Array.Clear(weight, 0, n);
                for (int i = 0; i < from.Count; i++)
                {
                    int c = from[i], d = to[i];
                    Around(c, node, part);
                    for (int j = 0; j < 3; j++)
                    {
                        double r = (d >> 16 - 8 * j & 255) - (c >> 16 - 8 * j & 255);
                        for (int q = 0; q < 8; q++) r -= map[j][node[q]] * part[q];
                        for (int q = 0; q < 8; q++) sum[j][node[q]] += r * part[q];
                    }
                    for (int q = 0; q < 8; q++) weight[node[q]] += part[q];
                }
                for (int j = 0; j < 3; j++) for (int q = 0; q < n; q++) if (weight[q] > 0) map[j][q] += sum[j][q] / (weight[q] + 1.5);
            }
            bool[] known = new bool[n];
            for (int q = 0; q < n; q++) known[q] = weight[q] > 2;
            for (int j = 0; j < 3; j++) Spread(map[j], known);
            table = new long[n];
            for (int q = 0; q < n; q++)
            {
                int[] c = { q / (N * N), q / N % N, q % N };
                long v = 0;
                for (int j = 0; j < 3; j++) v = v << 21 | (long)Math.Max(0, Math.Min(4080, Math.Round((c[j] * 255.0 / (N - 1) + map[j][q]) * 16)));
                table[q] = v;
            }
        }

        static void Around(int c, int[] node, double[] part)
        {
            double r = (c >> 16 & 255) * (N - 1) / 255.0, g = (c >> 8 & 255) * (N - 1) / 255.0, b = (c & 255) * (N - 1) / 255.0;
            int ir = Math.Min(N - 2, (int)r), ig = Math.Min(N - 2, (int)g), ib = Math.Min(N - 2, (int)b);
            double fr = r - ir, fg = g - ig, fb = b - ib;
            for (int q = 0; q < 8; q++)
            {
                node[q] = ((ir + (q >> 2)) * N + ig + (q >> 1 & 1)) * N + ib + (q & 1);
                part[q] = ((q >> 2) == 1 ? fr : 1 - fr) * ((q >> 1 & 1) == 1 ? fg : 1 - fg) * ((q & 1) == 1 ? fb : 1 - fb);
            }
        }

        static void Spread(double[] m, bool[] known)
        {
            double[] v = (double[])m.Clone();
            bool[] has = (bool[])known.Clone();
            int[] step = { N * N, N, 1 };
            for (int pass = 0; pass < 90; pass++)
            {
                double[] next = (double[])v.Clone();
                bool[] got = (bool[])has.Clone();
                bool full = true;
                for (int q = 0; q < v.Length; q++)
                {
                    int[] c = { q / (N * N), q / N % N, q % N };
                    double s = 0;
                    int n = 0;
                    for (int j = 0; j < 3; j++)
                    {
                        if (c[j] > 0 && has[q - step[j]]) { s += v[q - step[j]]; n++; }
                        if (c[j] < N - 1 && has[q + step[j]]) { s += v[q + step[j]]; n++; }
                    }
                    if (n == 0) { if (!has[q]) full = false; continue; }
                    if (known[q]) next[q] = pass < 3 ? m[q] * 0.8 + s / n * 0.2 : v[q]; else { next[q] = has[q] ? v[q] * 0.4 + s / n * 0.6 : s / n; got[q] = true; }
                }
                v = next; has = got;
                if (full && pass > 60) break;
            }
            Array.Copy(v, m, v.Length);
        }

        public void Apply(Bitmap b, double t, List<Hidden> hides)
        {
            int w = b.Width, h = b.Height;
            if (px == null || px.Length != w * h) { px = new int[w * h]; before = null; }
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
            try
            {
                long at = d.Scan0.ToInt64();
                int stride = d.Stride;
                Pixels.Rows(h, delegate(int y0, int y1) { for (int y = y0; y < y1; y++) Marshal.Copy(new IntPtr(at + (long)y * stride), px, y * w, w); });
                if (Quiet > 0 && Beat > 0.25) Calm(w, h, t);
                if (!(t > last && t - last < 0.5)) lit.Clear();
                last = t;
                foreach (Hidden o in hides)
                    if (o.Patch != null)
                        foreach (double[][] way in o.Ways) { double[] p = Touch.Where(way, t); if (p == null) continue; Patch.Place l; if (!lit.TryGetValue(o.Patch, out l)) lit[o.Patch] = l = new Patch.Place(); o.Patch.Lay(px, w, h, p, t, l); }
                if (table != null) Colour(w, h);
                if (Crisp > 0) Sharpen(w, h);
                Pixels.Rows(h, delegate(int y0, int y1) { for (int y = y0; y < y1; y++) Marshal.Copy(px, y * w, new IntPtr(at + (long)y * stride), w); });
            }
            finally { b.UnlockBits(d); }
        }

        static short Light(int c) { return (short)((c >> 16 & 255) * 77 + (c >> 8 & 255) * 151 + (c & 255) * 28 >> 6); }

        static int Change(int a, int b) { return Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) + 2 * Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) + Math.Abs((a & 255) - (b & 255)); }

        const int R = 2, Area = 25;

        static void Changes(int[] a, int[] b, int w, int h, int y0, int y1, Action<int, int[]> use)
        {
            int[] col = new int[w], row = new int[w];
            for (int y = y0 - R; y <= y0 + R; y++) { int q = Math.Max(0, Math.Min(h - 1, y)) * w; for (int x = 0; x < w; x++) col[x] += Change(a[q + x], b[q + x]); }
            for (int y = y0; y < y1; y++)
            {
                int run = col[0] * (R + 1);
                for (int x = 1; x <= R; x++) run += col[Math.Min(w - 1, x)];
                for (int x = 0; x < w; x++) { row[x] = run / Area; run += col[Math.Min(w - 1, x + R + 1)] - col[Math.Max(0, x - R)]; }
                use(y, row);
                if (y + 1 >= y1) break;
                int add = Math.Min(h - 1, y + 1 + R) * w, off = Math.Max(0, y - R) * w;
                for (int x = 0; x < w; x++) col[x] += Change(a[add + x], b[add + x]) - Change(a[off + x], b[off + x]);
            }
        }

        public static double Pulse(Bitmap a, Bitmap b)
        {
            int w = a.Width, h = a.Height;
            if (b.Width != w || b.Height != h) return 0;
            int[] p = MinGent.Pixels.Read(a), q = MinGent.Pixels.Read(b), many = new int[1021];
            Changes(p, q, w, h, 0, h, delegate(int y, int[] row) { if (y % 3 == 0) for (int x = 0; x < w; x += 3) many[row[x]]++; });
            long all = 0, seen = 0;
            foreach (int n in many) all += n;
            for (int i = 0; i < many.Length; i++) { seen += many[i]; if (seen >= all * 0.25) return i / 4.0; }
            return 0;
        }

        void Calm(int w, int h, double t)
        {
            if (before == null || !(t > last && t - last < 0.25)) { before = (int[])px.Clone(); return; }
            double most = 0.5 + 0.38 * Math.Min(100, Quiet) / 100, low = (0.98 * Beat + 0.4) * 4, high = (1.55 * Beat + 1.4) * 4;
            int[] keep = new int[1021], made = new int[w * h];
            for (int i = 0; i < keep.Length; i++) { double z = Math.Max(0, Math.Min(1, (i - low) / (high - low))); keep[i] = (int)(256 * most * (1 - z * z * (3 - 2 * z))); }
            MinGent.Pixels.Rows(h, delegate(int y0, int y1)
            {
                Changes(px, before, w, h, y0, y1, delegate(int y, int[] row)
                {
                    int at = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int k = keep[row[x]], c = px[at + x] & 0xFFFFFF;
                        if (k > 0)
                        {
                            int p = before[at + x], e = 256 - k;
                            uint rb = ((uint)(c & 0xFF00FF) * (uint)e + (uint)(p & 0xFF00FF) * (uint)k + 0x800080) >> 8 & 0xFF00FF, g = ((uint)(c >> 8 & 255) * (uint)e + (uint)(p >> 8 & 255) * (uint)k + 128) & 0xFF00;
                            c = (int)(rb | g);
                        }
                        made[at + x] = c;
                    }
                });
            });
            before = made;
            Array.Copy(made, px, made.Length);
        }

        void Colour(int w, int h)
        {
            int[] spot = new int[256], rest = new int[256];
            for (int i = 0; i < 256; i++) { double v = i * (N - 1) / 255.0; spot[i] = Math.Min(N - 2, (int)v); rest[i] = (int)Math.Round((v - spot[i]) * 256); }
            long[] tab = table;
            const int NN = N * N;
            const long Half = 2048L << 42 | 2048L << 21 | 2048L;
            Pixels.Rows(h, delegate(int y0, int y1)
            {
                int had = -1, gave = 0;
                for (int i = y0 * w; i < y1 * w; i++)
                {
                    int c = px[i] & 0xFFFFFF;
                    if (c == had) { px[i] = gave; continue; }
                    int r = c >> 16, g = c >> 8 & 255, b = c & 255, fr = rest[r], fg = rest[g], fb = rest[b], q = spot[r] * NN + spot[g] * N + spot[b], s1, s2, f1, f2, f3;
                    if (fr >= fg) { if (fg >= fb) { s1 = NN; s2 = NN + N; f1 = fr; f2 = fg; f3 = fb; } else if (fr >= fb) { s1 = NN; s2 = NN + 1; f1 = fr; f2 = fb; f3 = fg; } else { s1 = 1; s2 = NN + 1; f1 = fb; f2 = fr; f3 = fg; } }
                    else if (fb >= fg) { s1 = 1; s2 = N + 1; f1 = fb; f2 = fg; f3 = fr; }
                    else if (fb >= fr) { s1 = N; s2 = N + 1; f1 = fg; f2 = fb; f3 = fr; }
                    else { s1 = N; s2 = NN + N; f1 = fg; f2 = fr; f3 = fb; }
                    long v = tab[q] * (256 - f1) + tab[q + s1] * (f1 - f2) + tab[q + s2] * (f2 - f3) + tab[q + NN + N + 1] * f3 + Half;
                    had = c;
                    px[i] = gave = (int)(v >> 54 & 255) << 16 | (int)(v >> 33 & 255) << 8 | (int)(v >> 12 & 255);
                }
            });
        }

        void Sharpen(int w, int h)
        {
            if (luma == null || luma.Length != w * h) luma = new short[w * h];
            Pixels.Rows(h, delegate(int y0, int y1) { for (int i = y0 * w; i < y1 * w; i++) luma[i] = Light(px[i]); });
            double still = Quiet > 0 ? 0.5 : 1, floor = 0.7 * Math.Min(6, Noise) * still * 4;
            int[] add = new int[4097];
            for (int i = 0; i < add.Length; i++) { double v = i - 2048, u = Math.Sign(v) * Math.Max(0, Math.Abs(v) - floor) / 4; add[i] = (int)Math.Round(Math.Max(-26, Math.Min(26, u * Crisp / 100 * 1.9))); }
            Pixels.Rows(h, delegate(int y0, int y1)
            {
                for (int y = Math.Max(1, y0); y < Math.Min(h - 1, y1); y++)
                    for (int x = 1; x < w - 1; x++)
                    {
                        int i = y * w + x, l = luma[i], blur = (l * 4 + (luma[i - 1] + luma[i + 1] + luma[i - w] + luma[i + w]) * 2 + luma[i - w - 1] + luma[i - w + 1] + luma[i + w - 1] + luma[i + w + 1]) >> 4, a = add[Math.Max(-2048, Math.Min(2048, l - blur)) + 2048];
                        if (a == 0) continue;
                        int c = px[i], r = (c >> 16 & 255) + a, g = (c >> 8 & 255) + a, b = (c & 255) + a;
                        px[i] = (r < 0 ? 0 : r > 255 ? 255 : r) << 16 | (g < 0 ? 0 : g > 255 ? 255 : g) << 8 | (b < 0 ? 0 : b > 255 ? 255 : b);
                    }
            });
        }
    }

    partial class EditMediaTool
    {
        static readonly Regex Toned = new Regex(@"^(auto|levels|exposure|brightness|contrast|highlights?|shadows?|whites?|blacks?|dehaze|temperature|warmth|tint|whitebalance|vibrance|saturation|gr[ae]yscale|recolou?r|(red|orange|yellow|green|aqua|blue|purple|magenta)\s+(hue|saturation|light))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static double Much(string op, double usual, int at)
        {
            string[] w = Regex.Split(op.Trim(), @"\s+");
            double v;
            return w.Length > at && double.TryParse(w[at].TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? Math.Max(0, Math.Min(100, Math.Abs(v))) : usual;
        }

        static void Photographic(Dictionary<string, object> e, Touch t, List<string> trouble, string where)
        {
            object v = First(e, "retouch", "photo_changes", "fix");
            if (v == null) return;
            Dictionary<string, object> d = v as Dictionary<string, object>;
            Retouch r = new Retouch();
            if (d != null) { r.At = Time(d, "at", Time(d, "time", -1)); v = First(d, "changes", "ops", "do") ?? "auto"; }
            List<object> l = v as List<object>;
            if (l == null) l = v is bool ? new List<object> { "auto" } : new List<object>(Array.ConvertAll(Regex.Split(Convert.ToString(v, CultureInfo.InvariantCulture).Trim(), @"\s*[\n;,]\s*"), delegate(string s) { return (object)s; }));
            foreach (object o in l)
            {
                string op = Convert.ToString(o, CultureInfo.InvariantCulture).Trim(), w = Regex.Match(op.ToLowerInvariant(), "^[a-z]+").Value;
                if (op.Length == 0) continue;
                if (Toned.IsMatch(op)) r.Tones.Add(op);
                else if (w == "denoise" || w == "noise") r.Quiet = Much(op, 45, 1);
                else if (w == "sharpen" || w == "clarity" || w == "texture") r.Crisp = Math.Max(r.Crisp, Much(op, 40, 1));
                else if (w == "remove" || w == "erase")
                {
                    Match at = Regex.Match(op, @"\s(?:at|@)\s*([\d:.]+)\s*s?$", RegexOptions.IgnoreCase);
                    string rest = at.Success ? op.Substring(0, at.Index) : op;
                    bool all = Regex.IsMatch(rest, @"^\w+\s+all\b", RegexOptions.IgnoreCase);
                    double[] box = Spot(Regex.Replace(rest, @"^\w+\s+(all\s+)?", "", RegexOptions.IgnoreCase));
                    if (box == null) { trouble.Add(where + "remove takes a box round the thing in percent of the picture, such as remove 72% 8% 12% 10%, and the moment it was measured at: {at: \"0:04\", changes: [...]}"); continue; }
                    double when;
                    t.Hides.Add(new Hidden { What = "box", How = "gone", Box = box, At = at.Success && VideoFrames.TryTime(at.Groups[1].Value, out when) ? when : r.At, Op = "remove " + (all ? "all " : "") + string.Join(" ", Array.ConvertAll(box, delegate(double x) { return (x * 100).ToString("0.###", CultureInfo.InvariantCulture) + "%"; })) });
                }
                else trouble.Add(where + "retouch keeps the same change over a whole clip, so it takes light and colour (auto, exposure, shadows, highlights, contrast, temperature and so on), denoise, sharpen and remove. \"" + op + "\" is for one picture: take the frame out with the image tool, path recording@time, and put it into the film as a picture. A clip has its own crop, turn, zoom, steady, hide and key");
            }
            t.Fix = r;
        }

        internal static string Picked(string video, double at, CancelToken ct, out string bad)
        {
            string wrong = null, file = null;
            Func<bool> stop = delegate { return ct != null && ct.IsCancelled; };
            try
            {
                MediaThread.Run<bool>(delegate
                {
                    MediaInfo m = MediaInfo.Probe(video);
                    if (!m.HasVideo) { wrong = Path.GetFileName(video) + " has no picture Windows can read"; return false; }
                    if (m.Seconds > 0 && at > m.Seconds) { wrong = Path.GetFileName(video) + " is only " + MediaSheet.Stamp(m.Seconds) + " long"; return false; }
                    using (VideoSource v = new VideoSource(video, Math.Max(0, at), m))
                    {
                        Bitmap f = v.At(m.Seconds > 0 ? Math.Min(at, Math.Max(0, m.Seconds - 0.05)) : at);
                        if (f == null) { wrong = "there is no picture at " + MediaSheet.Stamp(at); return false; }
                        string dir = Path.Combine(Path.GetTempPath(), "MinGent", "frames");
                        Directory.CreateDirectory(dir);
                        file = Path.Combine(dir, Path.GetFileNameWithoutExtension(video) + " " + at.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', '-') + ".png");
                        using (Bitmap up = Upright(f, v.Rotation, 100000)) up.Save(file, ImageFormat.Png);
                    }
                    return true;
                }, stop);
            }
            catch (MediaException e) { wrong = e.Message; }
            bad = wrong;
            return wrong == null ? file : null;
        }

        static string Condition(string path, MediaInfo m, double at)
        {
            try
            {
                using (VideoSource v = new VideoSource(path, at, m))
                {
                    Bitmap f = v.At(at);
                    if (f == null) return "";
                    double[] b = Bars(new MediaPlan.Clip { Path = path, Info = m });
                    using (Bitmap whole = Upright(f, v.Rotation, 100000))
                    using (Bitmap up = b == null ? new Bitmap(whole) : whole.Clone(new Rectangle((int)(b[0] * whole.Width), (int)(b[1] * whole.Height), Math.Max(8, (int)(b[2] * whole.Width)), Math.Max(8, (int)(b[3] * whole.Height))), PixelFormat.Format32bppRgb))
                    {
                        Judge j = Judge.Of(Workspace.Photo.From(up), null);
                        bool needs = j.Middle < 0.27 || j.High < 0.72 || j.Low > 0.07 && j.High < 0.9 || j.Noise > 3 || j.Sharp > 0 && j.Sharp < 1.5;
                        return "Its picture, measured at " + Clock(at) + ": " + j.Words(true) + (needs ? " Where that is a fault and not the mood, retouch on the clip evens it out over its whole length." : "") + "\n";
                    }
                }
            }
            catch (MediaException) { return ""; }
        }

        static bool Lit(Bitmap b)
        {
            int[] p = MinGent.Pixels.Read(b);
            int bright = 0, n = 0;
            for (int i = 0; i < p.Length; i += 37) { n++; if ((p[i] >> 16 & 255) + (p[i] >> 8 & 255) * 2 + (p[i] & 255) > 34 * 4) bright++; }
            return bright > n * 0.04;
        }

        static Bitmap Moment(MediaPlan.Clip c, double at, int most)
        {
            Bitmap got = null;
            Frames(c, Math.Max(0, at), 0, 1, most, delegate(Bitmap b) { got = new Bitmap(b); });
            return got;
        }

        static bool Stands(MediaPlan.Clip c, double from, double length, double[] box)
        {
            List<Gray> g = new List<Gray>();
            Frames(c, from, length, 6, 480, delegate(Bitmap b) { g.Add(Gray.Of(b, 0, 480, 3)); });
            for (int i = 1; i < g.Count; i++)
            {
                double[] m = Drift.Between(g[0], g[i]);
                if (m == null) continue;
                double x = (box[0] + box[2] / 2) * g[0].W, y = (box[1] + box[3] / 2) * g[0].H, dx = m[0] * x - m[1] * y + m[2] - x, dy = m[1] * x + m[0] * y + m[3] - y;
                if (Math.Abs(dx) > 0.7 || Math.Abs(dy) > 0.7 || Math.Abs(Math.Sqrt(m[0] * m[0] + m[1] * m[1]) - 1) > 0.004) return false;
            }
            return true;
        }

        static Bitmap Average(MediaPlan.Clip c, double at, int n)
        {
            double fps = c.Info.Fps > 0 ? c.Info.Fps : 30, end = c.Info.Seconds > 0 ? c.Info.Seconds : at + 1, from = Math.Max(0, Math.Min(at, end - n / fps - 0.05));
            int[] r = null, g = null, b = null;
            int w = 0, h = 0, m = 0;
            Frames(c, from, n / fps, n, 100000, delegate(Bitmap f)
            {
                int[] p = MinGent.Pixels.Read(f);
                if (r == null) { w = f.Width; h = f.Height; r = new int[w * h]; g = new int[w * h]; b = new int[w * h]; }
                if (p.Length != r.Length) return;
                for (int i = 0; i < p.Length; i++) { r[i] += p[i] >> 16 & 255; g[i] += p[i] >> 8 & 255; b[i] += p[i] & 255; }
                m++;
            });
            if (m == 0) return null;
            int[] o = new int[w * h];
            for (int i = 0; i < o.Length; i++) o[i] = (r[i] + m / 2) / m << 16 | (g[i] + m / 2) / m << 8 | (b[i] + m / 2) / m;
            Bitmap made = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            MinGent.Pixels.Write(made, o);
            return made;
        }

        static string Changed(FilmJob job, Bitmap b, IList<string> ops, out Bitmap made, List<string> told)
        {
            made = null;
            Bitmap copy = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb);
            copy.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(copy)) { g.Clear(Color.Black); g.DrawImage(b, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); }
            using (Studio s = new Studio(new Picture(copy), delegate(string name) { throw new StudioProblem("other files can't be used here"); }, delegate(string x) { job.Phase(x); }, job.Ct))
            {
                foreach (string op in ops) { string err = s.Do(op); if (err != null) return "\"" + op + "\": " + err; }
                foreach (string x in s.Told) told.Add(x);
                using (Bitmap f = s.Finish()) { made = new Bitmap(f.Width, f.Height, PixelFormat.Format32bppRgb); using (Graphics g = Graphics.FromImage(made)) g.DrawImage(f, new Rectangle(0, 0, f.Width, f.Height), 0, 0, f.Width, f.Height, GraphicsUnit.Pixel); }
            }
            return null;
        }

        static void Mend(FilmJob job, MediaPlan.Clip c, string where)
        {
            Touch t = c.Touch;
            Retouch r = t.Fix;
            double from = c.From, length = Math.Max(0.05, c.Length * c.Speed);
            if (c.Info.Seconds > 0) length = Math.Min(length, Math.Max(0.05, c.Info.Seconds - from - 0.05));
            job.Phase("Retouching " + Path.GetFileName(c.Path));
            double beat = 1 / (c.Info.Fps > 0 ? c.Info.Fps : 30);
            Bitmap was = null;
            try
            {
                Frames(c, Math.Max(0, from + length / 2 - 2 * beat), 4 * beat, 4, 100000, delegate(Bitmap b)
                {
                    if (was == null) r.Noise = Judge.Of(Workspace.Photo.From(b), null).Noise; else { r.Beat = Math.Max(r.Beat, Retouch.Pulse(was, b)); was.Dispose(); }
                    was = new Bitmap(b);
                });
            }
            finally { if (was != null) was.Dispose(); }
            r.Beat = Math.Min(r.Beat, 1.8 * r.Noise + 0.6);
            if (r.Quiet > 0 && r.Beat < 0.8) t.Told.Add("there is hardly any noise in it, so denoise changes little");
            if (r.Tones.Count > 0)
            {
                List<Bitmap> l = new List<Bitmap>();
                try
                {
                    List<Bitmap> dark = new List<Bitmap>();
                    Frames(c, from, length, 9, 720, delegate(Bitmap b) { (Lit(b) ? l : dark).Add(new Bitmap(b)); });
                    if (l.Count == 0) { l.AddRange(dark); dark.Clear(); }
                    foreach (Bitmap b in dark) b.Dispose();
                    while (l.Count > 3) { int k = l.Count > 5 ? 0 : l.Count == 5 ? 1 : 2; l[k].Dispose(); l.RemoveAt(k); if (l.Count > 5) { l[l.Count - 1].Dispose(); l.RemoveAt(l.Count - 1); } }
                    if (l.Count > 0)
                        using (Bitmap row = new Bitmap(l[0].Width * l.Count, l[0].Height, PixelFormat.Format32bppRgb))
                        {
                            using (Graphics g = Graphics.FromImage(row)) for (int i = 0; i < l.Count; i++) g.DrawImage(l[i], new Rectangle(i * l[0].Width, 0, l[0].Width, l[0].Height));
                            Bitmap made;
                            List<string> told = new List<string>();
                            string err = Changed(job, row, r.Tones, out made, told);
                            if (err != null) { job.Trouble.Add(where + "retouch: " + err); return; }
                            using (made) r.Fit(row, made);
                            foreach (string s in told) t.Told.Add(s.TrimEnd('.'));
                        }
                }
                finally { foreach (Bitmap b in l) b.Dispose(); }
            }
            foreach (Hidden h in t.Hides)
            {
                if (h.How != "gone" || h.Patch != null) continue;
                if (job.Stop()) return;
                double at = h.At >= 0 ? h.At : from + Math.Min(length / 2, 0.1);
                bool still = h.Stays || Stands(c, Math.Min(from, at), Math.Max(length, at - from + 0.1), h.Box);
                h.At = at;
                if (!still && !Inside(job, c, h, where)) return;
                job.Phase("Taking something out of " + Path.GetFileName(c.Path));
                using (Bitmap key = still && r.Beat > 1 ? Average(c, at, 8) : Moment(c, at, 100000))
                {
                    if (key == null) { job.Trouble.Add(where + "there is no picture at " + MediaSheet.Stamp(at)); return; }
                    Bitmap made;
                    List<string> told = new List<string>();
                    string err = Changed(job, key, new[] { h.Op }, out made, told);
                    if (err != null) { job.Trouble.Add(where + "retouch: " + err); return; }
                    using (made) h.Patch = made.Width == key.Width && made.Height == key.Height ? Patch.Of(key, made, h.Box) : null;
                    if (h.Patch == null) { job.Trouble.Add(where + "nothing was found to take out in that box at " + MediaSheet.Stamp(at) + "; look at the recording with times and measure it again"); return; }
                }
                h.Patch.Still = still;
                h.Patch.Grain = r.Beat > 1 ? r.Beat / 1.128 * (r.Quiet > 0 ? 0.45 : 1) * (still ? 1 : 0.7) : 0;
                if (!still) { t.Told.Add("the camera moves, so what replaces it is moved along; look at a few moments of it"); continue; }
                List<double[]> way = new List<double[]>();
                for (double s = Math.Max(0, from - 1); s <= from + length + 1.5; s += 0.25) way.Add(new[] { s, h.Box[0] + h.Box[2] / 2, h.Box[1] + h.Box[3] / 2, h.Box[2], h.Box[3], 0 });
                h.Ways.Add(way.ToArray());
            }
        }
    }
}
