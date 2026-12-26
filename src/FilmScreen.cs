using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MinGent
{
    sealed class Keyed
    {
        public string Wish = "";
        public MediaPlan.Clip Behind;
        public Color Solid = Color.Empty;
        public double Later, Share, Strength = 1;
        public bool Blue, Ready;
        const int GW = 24, GH = 14;
        float[] map;

        public Keyed Same() { return (Keyed)MemberwiseClone(); }

        static int Over(int c, bool blue)
        {
            int r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255;
            return blue ? b - Math.Max(r, g) : g - Math.Max(r, b);
        }

        public bool Measure(List<Bitmap> pictures)
        {
            List<int[]> all = new List<int[]>();
            List<Size> size = new List<Size>();
            long green = 0, blue = 0, total = 0;
            foreach (Bitmap f in pictures)
            {
                int[] px = new int[f.Width * f.Height];
                BitmapData d = f.LockBits(new Rectangle(0, 0, f.Width, f.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                try { for (int y = 0; y < f.Height; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), px, y * f.Width, f.Width); }
                finally { f.UnlockBits(d); }
                foreach (int c in px) { if (Over(c, false) > 32) green++; else if (Over(c, true) > 32) blue++; }
                total += px.Length;
                all.Add(px); size.Add(f.Size);
            }
            Blue = Wish == "blue" || Wish != "green" && blue > green;
            Share = (Blue ? blue : green) / (double)Math.Max(1, total);
            if (Share < 0.08) return false;
            int[] edge = new int[256], whole = new int[256];
            int ne = 0, nw = 0;
            for (int k = 0; k < all.Count; k++)
                for (int y = 0, i = 0; y < size[k].Height; y++)
                    for (int x = 0; x < size[k].Width; x++, i++)
                    {
                        int o = Over(all[k][i], Blue);
                        if (o <= 32) continue;
                        whole[o]++; nw++;
                        if (x < size[k].Width * 0.18 || x > size[k].Width * 0.82 || y < size[k].Height * 0.15) { edge[o]++; ne++; }
                    }
            int[] from = ne > nw * 0.05 ? edge : whole;
            int want = (from == edge ? ne : nw) / 2, at = 0;
            for (int s = 0; at < 255; at++) if ((s += from[at]) > want) break;
            double least = Math.Max(30, at * 0.55);
            List<int>[] cells = new List<int>[GW * GH];
            for (int k = 0; k < all.Count; k++)
            {
                int W = size[k].Width, H = size[k].Height, step = Math.Max(1, W / 480);
                for (int y = 0; y < H; y += step)
                    for (int x = 0; x < W; x += step)
                    {
                        int c = all[k][y * W + x];
                        if (Over(c, Blue) < least) continue;
                        int q = Math.Min(GH - 1, y * GH / H) * GW + Math.Min(GW - 1, x * GW / W);
                        if (cells[q] == null) cells[q] = new List<int>();
                        cells[q].Add(c);
                    }
            }
            map = new float[GW * GH * 4];
            bool[] have = new bool[GW * GH];
            int most = 0;
            foreach (List<int> l in cells) if (l != null) most = Math.Max(most, l.Count);
            for (int q = 0; q < cells.Length; q++)
            {
                List<int> l = cells[q];
                if (l == null || l.Count < most * 0.08) continue;
                bool b = Blue;
                l.Sort(delegate(int m, int n) { return Over(m, b).CompareTo(Over(n, b)); });
                double r = 0, g = 0, bl = 0, n2 = 0;
                for (int i = l.Count * 2 / 5; i < Math.Max(l.Count * 2 / 5 + 1, l.Count * 4 / 5); i++) { r += l[i] >> 16 & 255; g += l[i] >> 8 & 255; bl += l[i] & 255; n2++; }
                map[q * 4] = (float)(r / n2); map[q * 4 + 1] = (float)(g / n2); map[q * 4 + 2] = (float)(bl / n2);
                have[q] = true;
            }
            for (int round = 0; round < GW + GH; round++)
            {
                bool[] now = (bool[])have.Clone();
                bool more = false;
                for (int y = 0; y < GH; y++)
                    for (int x = 0; x < GW; x++)
                    {
                        int q = y * GW + x;
                        if (have[q]) continue;
                        double[] s = new double[3];
                        int n = 0;
                        for (int j = -1; j <= 1; j++)
                            for (int i = -1; i <= 1; i++)
                            {
                                if (x + i < 0 || y + j < 0 || x + i >= GW || y + j >= GH || !have[q + j * GW + i]) continue;
                                for (int k = 0; k < 3; k++) s[k] += map[(q + j * GW + i) * 4 + k];
                                n++;
                            }
                        if (n == 0) { more = true; continue; }
                        for (int k = 0; k < 3; k++) map[q * 4 + k] = (float)(s[k] / n);
                        now[q] = true;
                    }
                have = now;
                if (!more) break;
            }
            for (int q = 0; q < GW * GH; q++) map[q * 4 + 3] = Math.Max(20, Blue ? map[q * 4 + 2] - Math.Max(map[q * 4], map[q * 4 + 1]) : map[q * 4 + 1] - Math.Max(map[q * 4], map[q * 4 + 2]));
            return Ready = true;
        }

        public double[] Extent(List<Bitmap> pictures)
        {
            double x0 = 1, y0 = 1, x1 = 0, y1 = 0;
            foreach (Bitmap f in pictures)
            {
                int W = f.Width, H = f.Height;
                int[] px = new int[W * H], across = new int[W], down = new int[H];
                BitmapData d = f.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                try { for (int y = 0; y < H; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), px, y * W, W); }
                finally { f.UnlockBits(d); }
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        if (Over(px[y * W + x], Blue) < map[(Math.Min(GH - 1, y * GH / H) * GW + Math.Min(GW - 1, x * GW / W)) * 4 + 3] * 0.35) { across[x]++; down[y]++; }
                int a = 0, b = W - 1, c = 0, e = H - 1;
                while (a < b && across[a] < H * 0.015) a++;
                while (b > a && across[b] < H * 0.015) b--;
                while (c < e && down[c] < W * 0.01) c++;
                while (e > c && down[e] < W * 0.01) e--;
                if (b - a < W * 0.03 || e - c < H * 0.05) continue;
                x0 = Math.Min(x0, a / (double)W); x1 = Math.Max(x1, (b + 1) / (double)W); y0 = Math.Min(y0, c / (double)H); y1 = Math.Max(y1, (e + 1) / (double)H);
            }
            if (x1 <= x0) return null;
            x0 = Math.Max(0, x0 - 0.02); x1 = Math.Min(1, x1 + 0.02); y0 = Math.Max(0, y0 - 0.03); if (y1 > 0.97) y1 = 1; else y1 = Math.Min(1, y1 + 0.02);
            return new[] { x0, y0, x1 - x0, y1 - y0 };
        }

        public void Mix(Bitmap front, Bitmap back, RectangleF area, Rectangle shown, double[] part, double seen)
        {
            Rectangle a = Rectangle.Intersect(Rectangle.Intersect(Rectangle.Round(area), shown), new Rectangle(0, 0, back.Width, back.Height));
            if (a.Width < 2 || a.Height < 2 || !Ready) return;
            int W = a.Width, H = a.Height;
            int[] px = new int[W * H];
            byte[] m = new byte[W * H], s = new byte[W * H];
            float[] fx = new float[W];
            int[] ix = new int[W];
            for (int x = 0; x < W; x++)
            {
                double u = part[0] + (a.X + x + 0.5 - area.X) / area.Width * part[2], g = Math.Max(0, Math.Min(GW - 1.001, u * GW - 0.5));
                ix[x] = (int)g; fx[x] = (float)(g - ix[x]);
            }
            float lo = (float)(0.13 / Strength), hi = (float)(0.8 / Strength), one = (float)seen;
            bool blue = Blue;
            BitmapData f = front.LockBits(new Rectangle(0, 0, front.Width, front.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb), b = back.LockBits(new Rectangle(0, 0, back.Width, back.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
            try
            {
                long pf = f.Scan0.ToInt64(), pb = b.Scan0.ToInt64();
                int sf = f.Stride, sb = b.Stride;
                Pixels.Rows(H, delegate(int y0, int y1)
                {
                    float[] row = new float[GW];
                    for (int y = y0; y < y1; y++)
                    {
                        Marshal.Copy(new IntPtr(pf + (long)(a.Y + y) * sf + 4L * a.X), px, y * W, W);
                        double g = Math.Max(0, Math.Min(GH - 1.001, (part[1] + (a.Y + y + 0.5 - area.Y) / area.Height * part[3]) * GH - 0.5));
                        int iy = (int)g;
                        float v = (float)(g - iy);
                        for (int q = 0; q < GW; q++) row[q] = map[(iy * GW + q) * 4 + 3] * (1 - v) + map[((iy + 1) * GW + q) * 4 + 3] * v;
                        for (int x = 0, i = y * W; x < W; x++, i++)
                        {
                            float k = Over(px[i], blue) / (row[ix[x]] * (1 - fx[x]) + row[ix[x] + 1] * fx[x]), t = (hi - k) / (hi - lo);
                            m[i] = t <= 0 ? (byte)0 : t >= 1 ? (byte)255 : (byte)(t * 255);
                        }
                    }
                });
                Pixels.Rows(H, delegate(int y0, int y1)
                {
                    for (int y = y0; y < y1; y++)
                    {
                        int u = Math.Max(0, y - 1) * W, c = y * W, d = Math.Min(H - 1, y + 1) * W;
                        for (int x = 0; x < W; x++)
                        {
                            int l = x > 0 ? x - 1 : 0, r = x < W - 1 ? x + 1 : x;
                            s[c + x] = (byte)((m[u + l] + m[u + r] + m[d + l] + m[d + r] + 2 * (m[u + x] + m[d + x] + m[c + l] + m[c + r]) + 4 * m[c + x] + 8) >> 4);
                        }
                    }
                });
                Pixels.Rows(H, delegate(int y0, int y1)
                {
                    int[] line = new int[W];
                    float[] row = new float[GW * 3];
                    for (int y = y0; y < y1; y++)
                    {
                        IntPtr to = new IntPtr(pb + (long)(a.Y + y) * sb + 4L * a.X);
                        Marshal.Copy(to, line, 0, W);
                        double g0 = Math.Max(0, Math.Min(GH - 1.001, (part[1] + (a.Y + y + 0.5 - area.Y) / area.Height * part[3]) * GH - 0.5));
                        int iy = (int)g0;
                        float v = (float)(g0 - iy);
                        for (int q = 0; q < GW; q++) for (int k = 0; k < 3; k++) row[q * 3 + k] = map[(iy * GW + q) * 4 + k] * (1 - v) + map[((iy + 1) * GW + q) * 4 + k] * v;
                        for (int x = 0, i = y * W; x < W; x++, i++)
                        {
                            int al = s[i];
                            if (al == 0) continue;
                            float t = al / 255f, e = 1 - t;
                            int c = px[i], o = line[x];
                            float R = c >> 16 & 255, G = c >> 8 & 255, B = c & 255;
                            if (al < 255)
                            {
                                int q = ix[x] * 3;
                                float w = fx[x], z = 1 - w, top = 255 * t;
                                R = Math.Max(0, Math.Min(top, R - e * (row[q] * z + row[q + 3] * w)));
                                G = Math.Max(0, Math.Min(top, G - e * (row[q + 1] * z + row[q + 4] * w)));
                                B = Math.Max(0, Math.Min(top, B - e * (row[q + 2] * z + row[q + 5] * w)));
                            }
                            if (blue) { float most = Math.Max(R, G) * t * t + (R + G) / 2 * (1 - t * t); if (B > most) B = most; }
                            else { float most = Math.Max(R, B) * t * t + (R + B) / 2 * (1 - t * t); if (G > most) G = most; }
                            R += e * (o >> 16 & 255); G += e * (o >> 8 & 255); B += e * (o & 255);
                            if (one < 0.999f) { R = (o >> 16 & 255) * (1 - one) + R * one; G = (o >> 8 & 255) * (1 - one) + G * one; B = (o & 255) * (1 - one) + B * one; }
                            line[x] = (int)Math.Min(255, R + 0.5f) << 16 | (int)Math.Min(255, G + 0.5f) << 8 | (int)Math.Min(255, B + 0.5f);
                        }
                        Marshal.Copy(line, 0, to, W);
                    }
                });
            }
            finally { front.UnlockBits(f); back.UnlockBits(b); }
        }
    }
}
