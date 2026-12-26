using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace MinGent
{
    sealed class HdrTone
    {
        public const int None = 0, Hlg = 1, Pq = 2;
        const double White = 203, Knee = 0.6;
        const float Top = 5;
        const int Fine = 32768, Dark = 8192;
        const float Dim = 0.0625f;
        static readonly Dictionary<string, int> known = new Dictionary<string, int>();
        static readonly HdrTone[] made = new HdrTone[3];

        readonly float[] light = new float[1024], swell;
        readonly byte[] shown = new byte[Fine + 1], dark = new byte[Dark + 1];

        HdrTone(int kind)
        {
            for (int i = 0; i < 1024; i++) light[i] = (float)(kind == Pq ? Perceptual(i / 1023.0) / White : Camera(i / 1023.0));
            if (kind == Hlg)
            {
                swell = new float[2049];
                for (int i = 0; i <= 2048; i++) swell[i] = (float)(1000 / White * Math.Pow(Math.Max(i, 0.25) / 2048.0, 0.2));
            }
            for (int i = 0; i <= Fine; i++)
            {
                double x = i * (double)Top / Fine;
                if (x > Knee) x = Knee + (1 - Knee) * (1 - Math.Exp(-(x - Knee) / (1 - Knee)));
                shown[i] = (byte)Math.Round(255 * Math.Pow(x, 1 / 2.4));
            }
            for (int i = 0; i <= Dark; i++) dark[i] = (byte)Math.Round(255 * Math.Pow(i * (double)Dim / Dark, 1 / 2.4));
        }

        static double Camera(double v) { return v <= 0.5 ? v * v / 3 : (Math.Exp((v - 0.55991073) / 0.17883277) + 0.28466892) / 12; }

        static double Perceptual(double v)
        {
            double p = Math.Pow(v, 1 / 78.84375);
            return 10000 * Math.Pow(Math.Max(0, p - 0.8359375) / (18.8515625 - 18.6875 * p), 1 / 0.1593017578125);
        }

        public static HdrTone For(int kind) { lock (made) return made[kind] ?? (made[kind] = new HdrTone(kind)); }

        public static int Kind(string path, MfMediaType type)
        {
            int said;
            if (type != null && type.GetUINT32(ref Mf.Transfer, out said) >= 0 && said > 0) return said == 15 ? Pq : said == 16 ? Hlg : None;
            string key;
            try { key = Path.GetFullPath(path).ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(path).Ticks; }
            catch (Exception) { return None; }
            int k;
            lock (known) if (known.TryGetValue(key, out k)) return k;
            try { k = Written(path); }
            catch (Exception) { k = None; }
            lock (known) { if (known.Count > 400) known.Clear(); known[key] = k; }
            return k;
        }

        static int Named(int code) { return code == 16 ? Pq : code == 18 ? Hlg : None; }

        static int Written(string path)
        {
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] head = new byte[16];
                if (f.Read(head, 0, 8) < 8) return None;
                if (head[0] == 0x1A && head[1] == 0x45)
                {
                    byte[] m = Part(f, 0, Math.Min(f.Length, 2000000));
                    for (int i = 0; i < m.Length - 4; i++) if (m[i] == 0x55 && m[i + 1] == 0xBA && m[i + 2] == 0x81) return Named(m[i + 3]);
                    return None;
                }
                for (long at = 0; at + 8 <= f.Length; )
                {
                    f.Position = at;
                    if (f.Read(head, 0, 16) < 8) return None;
                    long size = (long)head[0] << 24 | (long)head[1] << 16 | (long)head[2] << 8 | head[3];
                    if (size == 1) { size = 0; for (int i = 8; i < 16; i++) size = size << 8 | head[i]; }
                    if (size == 0) size = f.Length - at;
                    if (size < 8) return None;
                    if (head[4] == 'm' && head[5] == 'o' && head[6] == 'o' && head[7] == 'v')
                    {
                        byte[] m = Part(f, at, Math.Min(size, 60000000));
                        for (int i = 0; i < m.Length - 14; i++)
                            if (m[i] == 'c' && m[i + 1] == 'o' && m[i + 2] == 'l' && m[i + 3] == 'r' && m[i + 4] == 'n' && m[i + 5] == 'c' && m[i + 6] == 'l') return Named(m[i + 10] << 8 | m[i + 11]);
                        return None;
                    }
                    at += size;
                }
            }
            return None;
        }

        static byte[] Part(FileStream f, long at, long length)
        {
            byte[] b = new byte[length];
            f.Position = at;
            for (int got = 0, n; got < b.Length; got += n) if ((n = f.Read(b, got, b.Length - got)) <= 0) break;
            return b;
        }

        public void Draw(IntPtr scan, int pitch, int tall, int left, int top, int width, int height, bool half, bool full, BitmapData to)
        {
            int w = half ? width / 2 : width, h = half ? height / 2 : height, pairs = width / 2 + 1, rows = tall / 2;
            float even = 1023f / (full ? 1023 : 876), tint = 1023f / (full ? 1023 : 896), low = full ? 0 : 64;
            float cr = 1.4746f * tint, gb = -0.16455313f * tint, gr = -0.57135313f * tint, cb = 1.8814f * tint;
            IntPtr colour = new IntPtr(scan.ToInt64() + (long)pitch * tall), into = to.Scan0;
            int stride = to.Stride, room = Math.Max(0, pitch / 4 - left / 2);
            float[] sceneLight = light, grow = swell;
            byte[] end = shown, deep = dark;
            Scaler.Share(h, delegate(int a, int b)
            {
                short[] y0 = new short[width], y1 = half ? new short[width] : null, c0 = new short[pairs * 2], c1 = half ? null : new short[pairs * 2];
                float[] red = new float[pairs], green = new float[pairs], blue = new float[pairs];
                byte[] line = new byte[w * 4];
                int have = Math.Min(pairs, room) * 2;
                for (int y = a; y < b; y++)
                {
                    int row = top + (half ? y * 2 : y), near = Math.Min(rows - 1, row / 2);
                    Marshal.Copy(new IntPtr(scan.ToInt64() + (long)pitch * row + left * 2), y0, 0, width);
                    if (half) Marshal.Copy(new IntPtr(scan.ToInt64() + (long)pitch * (row + 1) + left * 2), y1, 0, width);
                    Marshal.Copy(new IntPtr(colour.ToInt64() + (long)pitch * near + (left / 2) * 4), c0, 0, have);
                    if (have < pairs * 2) { c0[have] = c0[have - 2]; c0[have + 1] = c0[have - 1]; }
                    if (!half)
                    {
                        int next = Math.Max(0, Math.Min(rows - 1, (row & 1) == 0 ? near - 1 : near + 1));
                        Marshal.Copy(new IntPtr(colour.ToInt64() + (long)pitch * next + (left / 2) * 4), c1, 0, have);
                        if (have < pairs * 2) { c1[have] = c1[have - 2]; c1[have + 1] = c1[have - 1]; }
                    }
                    for (int i = 0; i < pairs; i++)
                    {
                        float u = (c0[i * 2] & 0xFFFF) >> 6, v = (c0[i * 2 + 1] & 0xFFFF) >> 6;
                        if (!half) { u = u * 0.75f + ((c1[i * 2] & 0xFFFF) >> 6) * 0.25f; v = v * 0.75f + ((c1[i * 2 + 1] & 0xFFFF) >> 6) * 0.25f; }
                        u -= 512; v -= 512;
                        red[i] = v * cr; green[i] = u * gb + v * gr; blue[i] = u * cb;
                    }
                    for (int x = 0; x < w; x++)
                    {
                        float l, dr, dg, db;
                        if (half)
                        {
                            int p = x * 2;
                            l = (((y0[p] & 0xFFFF) + (y0[p + 1] & 0xFFFF) + (y1[p] & 0xFFFF) + (y1[p + 1] & 0xFFFF)) * (1 / 256f) - low) * even + 0.5f;
                            dr = red[x]; dg = green[x]; db = blue[x];
                        }
                        else
                        {
                            l = (((y0[x] & 0xFFFF) >> 6) - low) * even + 0.5f;
                            int i = x >> 1;
                            if ((x & 1) == 0) { dr = red[i]; dg = green[i]; db = blue[i]; }
                            else { dr = (red[i] + red[i + 1]) * 0.5f; dg = (green[i] + green[i + 1]) * 0.5f; db = (blue[i] + blue[i + 1]) * 0.5f; }
                        }
                        int ri = (int)(l + dr), gi = (int)(l + dg), bi = (int)(l + db);
                        float r = sceneLight[ri < 0 ? 0 : ri > 1023 ? 1023 : ri], g = sceneLight[gi < 0 ? 0 : gi > 1023 ? 1023 : gi], q = sceneLight[bi < 0 ? 0 : bi > 1023 ? 1023 : bi];
                        if (grow != null)
                        {
                            float k = grow[(int)((0.2627f * r + 0.678f * g + 0.0593f * q) * 2048)];
                            r *= k; g *= k; q *= k;
                        }
                        float R = 1.6605f * r - 0.5876f * g - 0.0728f * q, G = -0.1246f * r + 1.1329f * g - 0.0083f * q, B = -0.0182f * r - 0.1006f * g + 1.1187f * q;
                        int o = x * 4;
                        line[o] = B < Dim ? deep[B <= 0 ? 0 : (int)(B * (Dark / Dim) + 0.5f)] : end[B >= Top ? Fine : (int)(B * (Fine / Top) + 0.5f)];
                        line[o + 1] = G < Dim ? deep[G <= 0 ? 0 : (int)(G * (Dark / Dim) + 0.5f)] : end[G >= Top ? Fine : (int)(G * (Fine / Top) + 0.5f)];
                        line[o + 2] = R < Dim ? deep[R <= 0 ? 0 : (int)(R * (Dark / Dim) + 0.5f)] : end[R >= Top ? Fine : (int)(R * (Fine / Top) + 0.5f)];
                        line[o + 3] = 255;
                    }
                    Marshal.Copy(line, 0, new IntPtr(into.ToInt64() + (long)y * stride), line.Length);
                }
            });
        }
    }
}
