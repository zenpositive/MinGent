using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MinGent
{
    static class GifMaker
    {
        const int Same = 255;
        const int Side = 32;
        static int[] grid;

        static int[] Grid()
        {
            if (grid != null) return grid;
            int all = Side * Side, ones = all / 10;
            double[] near = new double[all], heat = new double[all];
            bool[] on = new bool[all];
            int[] rank = new int[all];
            for (int i = 0; i < all; i++)
            {
                int x = Math.Min(i % Side, Side - i % Side), y = Math.Min(i / Side, Side - i / Side);
                near[i] = Math.Exp(-(x * x + y * y) / 4.5);
            }
            Action<int, bool> set = delegate(int at, bool put)
            {
                on[at] = put;
                int ax = at % Side, ay = at / Side;
                for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++) heat[y * Side + x] += (put ? 1 : -1) * near[(y - ay + Side) % Side * Side + (x - ax + Side) % Side];
            };
            Func<bool, int> pick = delegate(bool full)
            {
                int best = -1;
                for (int i = 0; i < all; i++) if (on[i] == full && (best < 0 || (full ? heat[i] > heat[best] : heat[i] < heat[best]))) best = i;
                return best;
            };
            Random r = new Random(7);
            for (int n = 0; n < ones; ) { int at = r.Next(all); if (!on[at]) { set(at, true); n++; } }
            for (int turn = 0; turn < 400; turn++)
            {
                int tight = pick(true);
                set(tight, false);
                int hole = pick(false);
                set(hole, true);
                if (hole == tight) break;
            }
            bool[] kept = (bool[])on.Clone();
            double[] warm = (double[])heat.Clone();
            for (int k = ones - 1; k >= 0; k--) { int at = pick(true); set(at, false); rank[at] = k; }
            Array.Copy(kept, on, all);
            Array.Copy(warm, heat, all);
            for (int k = ones; k < all; k++) { int at = pick(false); set(at, true); rank[at] = k; }
            for (int i = 0; i < all; i++) rank[i] = (int)Math.Round((rank[i] + 0.5) / all * 14 - 7);
            return grid = rank;
        }

        sealed class Box
        {
            public List<int> Bins;
            public double Spread, Middle;
            public int Axis;
        }

        sealed class Tally
        {
            public readonly double[] Count = new double[32768], R = new double[32768], G = new double[32768], B = new double[32768];

            public void Add(int[] px)
            {
                foreach (int c in px)
                {
                    int r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255, k = r >> 3 << 10 | g >> 3 << 5 | b >> 3;
                    Count[k]++; R[k] += r; G[k] += g; B[k] += b;
                }
            }

            double At(int bin, int axis) { return (axis == 0 ? R[bin] : axis == 1 ? G[bin] : B[bin]) / Count[bin]; }

            Box Measured(List<int> bins)
            {
                Box x = new Box { Bins = bins };
                for (int a = 0; a < 3; a++)
                {
                    double n = 0, sum = 0, sq = 0;
                    foreach (int k in bins) { double w = Math.Pow(Count[k], 0.6), v = At(k, a); n += w; sum += v * w; sq += v * v * w; }
                    double spread = (sq - sum * sum / n) * (a == 0 ? 0.8 : a == 1 ? 1.2 : 0.55);
                    if (a == 0 || spread > x.Spread) { x.Spread = spread; x.Axis = a; x.Middle = sum / n; }
                }
                return x;
            }

            public int[] Palette(int most)
            {
                List<int> all = new List<int>();
                for (int k = 0; k < 32768; k++) if (Count[k] > 0) all.Add(k);
                List<Box> boxes = new List<Box> { Measured(all) };
                while (boxes.Count < most)
                {
                    int best = -1;
                    for (int i = 0; i < boxes.Count; i++) if (boxes[i].Bins.Count > 1 && boxes[i].Spread > 0.01 && (best < 0 || boxes[i].Spread > boxes[best].Spread)) best = i;
                    if (best < 0) break;
                    Box x = boxes[best];
                    List<int> low = new List<int>(), high = new List<int>();
                    foreach (int k in x.Bins) (At(k, x.Axis) <= x.Middle ? low : high).Add(k);
                    if (low.Count == 0 || high.Count == 0) { x.Spread = 0; continue; }
                    boxes[best] = Measured(low);
                    boxes.Add(Measured(high));
                }
                int[] p = new int[boxes.Count];
                for (int i = 0; i < p.Length; i++)
                {
                    double n = 0, r = 0, g = 0, b = 0;
                    foreach (int k in boxes[i].Bins) { n += Count[k]; r += R[k]; g += G[k]; b += B[k]; }
                    p[i] = (int)Math.Round(r / n) << 16 | (int)Math.Round(g / n) << 8 | (int)Math.Round(b / n);
                }
                return p;
            }
        }

        sealed class Packer
        {
            readonly int[] keys = new int[16384], codes = new int[16384];
            readonly byte[] block = new byte[256];
            Stream to;
            int size, next, held, bits, filled;

            void Put(int code)
            {
                held |= code << bits;
                bits += size;
                while (bits >= 8) { Byte((byte)held); held >>= 8; bits -= 8; }
            }

            void Byte(byte b)
            {
                block[++filled] = b;
                if (filled == 255) Flush();
            }

            void Flush()
            {
                if (filled == 0) return;
                block[0] = (byte)filled;
                to.Write(block, 0, filled + 1);
                filled = 0;
            }

            void Fresh()
            {
                Put(256);
                Array.Clear(keys, 0, keys.Length);
                size = 9;
                next = 258;
            }

            public void Pack(byte[] px, int count, Stream into)
            {
                to = into;
                size = 9; held = bits = filled = 0;
                to.WriteByte(8);
                Fresh();
                int cur = px[0];
                for (int i = 1; i < count; i++)
                {
                    int key = (cur << 8 | px[i]) + 1, at = (key * 40503 >> 4) & 16383;
                    while (keys[at] != 0 && keys[at] != key) at = at + 1 & 16383;
                    if (keys[at] == key) { cur = codes[at]; continue; }
                    Put(cur);
                    if (next < 4096)
                    {
                        if (next == 1 << size && size < 12) size++;
                        keys[at] = key;
                        codes[at] = next++;
                    }
                    else Fresh();
                    cur = px[i];
                }
                Put(cur);
                if (next < 4096 && next == 1 << size && size < 12) size++;
                Put(257);
                if (bits > 0) Byte((byte)held);
                Flush();
                to.WriteByte(0);
            }
        }

        static void Pixels(Bitmap b, int[] px)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try { for (int y = 0; y < b.Height; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), px, y * b.Width, b.Width); }
            finally { b.UnlockBits(d); }
        }

        static void Word(Stream s, int v) { s.WriteByte((byte)v); s.WriteByte((byte)(v >> 8)); }

        public static void Make(int count, Func<int, Bitmap> frame, string file, int w, int h, int hundredths, Func<bool> cancelled, Action<string> phase)
        {
            int[] now = new int[w * h];
            Tally tally = new Tally();
            using (Bitmap small = new Bitmap(w, h, PixelFormat.Format32bppRgb))
            {
                Scaler scaler = new Scaler();
                Func<int, bool> read = delegate(int k)
                {
                    if (cancelled()) throw new MediaException("stopped");
                    Bitmap f = frame(k);
                    if (f == null) return false;
                    scaler.Put(f, 0, new RectangleF(0, 0, f.Width, f.Height), small, new RectangleF(0, 0, w, h), new Rectangle(0, 0, w, h), 1);
                    Pixels(small, now);
                    return true;
                };
                phase("Choosing the colours of the GIF");
                for (int i = 0, n = Math.Min(count, 30); i < n; i++) if (read((int)((i + 0.5) * count / n))) tally.Add(now);
                int[] palette = tally.Palette(Same);
                Write(count, read, now, palette, file, w, h, hundredths, phase);
            }
        }

        static void Write(int count, Func<int, bool> read, int[] now, int[] palette, string file, int w, int h, int hundredths, Action<string> phase)
        {
            short[] near = new short[32768];
            for (int i = 0; i < near.Length; i++) near[i] = -1;
            int[] shown = new int[w * h], noise = Grid();
            byte[] marks = new byte[w * h], part = new byte[w * h];
            Packer packer = new Packer();
            using (FileStream o = new FileStream(file, FileMode.Create, FileAccess.ReadWrite))
            {
                byte[] head = Encoding.ASCII.GetBytes("GIF89a");
                o.Write(head, 0, head.Length);
                Word(o, w); Word(o, h);
                o.WriteByte(0xF7); o.WriteByte(0); o.WriteByte(0);
                for (int i = 0; i < 256; i++) { int c = i < palette.Length ? palette[i] : 0; o.WriteByte((byte)(c >> 16)); o.WriteByte((byte)(c >> 8)); o.WriteByte((byte)c); }
                byte[] loop = { 0x21, 0xFF, 11, (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C', (byte)'A', (byte)'P', (byte)'E', (byte)'2', (byte)'.', (byte)'0', 3, 1, 0, 0, 0 };
                o.Write(loop, 0, loop.Length);
                long wait = -1;
                int waits = 0, last = -1;
                for (int k = 0; k < count; k++)
                {
                    int pct = (int)(100L * k / count);
                    if (pct / 5 != last) { last = pct / 5; phase("Writing the GIF (" + pct / 5 * 5 + "%)"); }
                    if (!read(k)) break;
                    int x0 = w, y0 = h, x1 = -1, y1 = -1;
                    for (int y = 0; y < h; y++)
                        for (int x = 0, i = y * w; x < w; x++, i++)
                        {
                            int c = now[i], r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255;
                            if (k > 0)
                            {
                                int s = shown[i], dr = r - (s >> 16 & 255), dg = g - (s >> 8 & 255), db = b - (s & 255);
                                if (dr < 6 && dr > -6 && dg < 5 && dg > -5 && db < 8 && db > -8) { marks[i] = Same; continue; }
                            }
                            shown[i] = c;
                            int t = noise[(y & 31) << 5 | x & 31];
                            r += t; g += t; b += t;
                            int bin = (r < 0 ? 0 : r > 255 ? 31 : r >> 3) << 10 | (g < 0 ? 0 : g > 255 ? 31 : g >> 3) << 5 | (b < 0 ? 0 : b > 255 ? 31 : b >> 3);
                            int hit = near[bin];
                            if (hit < 0) near[bin] = (short)(hit = Nearest(palette, (bin >> 10) * 8 + 4, (bin >> 5 & 31) * 8 + 4, (bin & 31) * 8 + 4));
                            marks[i] = (byte)hit;
                            if (x < x0) x0 = x;
                            if (x > x1) x1 = x;
                            if (y < y0) y0 = y;
                            if (y > y1) y1 = y;
                        }
                    if (x1 < 0) { waits += hundredths; continue; }
                    Waited(o, wait, waits);
                    o.WriteByte(0x21); o.WriteByte(0xF9); o.WriteByte(4); o.WriteByte((byte)(k == 0 ? 4 : 5));
                    wait = o.Position;
                    waits = hundredths;
                    Word(o, 0); o.WriteByte(Same); o.WriteByte(0);
                    int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
                    o.WriteByte(0x2C); Word(o, x0); Word(o, y0); Word(o, bw); Word(o, bh); o.WriteByte(0);
                    for (int y = 0; y < bh; y++) Buffer.BlockCopy(marks, (y + y0) * w + x0, part, y * bw, bw);
                    packer.Pack(part, bw * bh, o);
                }
                Waited(o, wait, waits);
                o.WriteByte(0x3B);
            }
        }

        static void Waited(FileStream o, long at, int hundredths)
        {
            if (at < 0) return;
            long end = o.Position;
            o.Position = at;
            Word(o, Math.Min(65535, hundredths));
            o.Position = end;
        }

        static int Nearest(int[] palette, int r, int g, int b)
        {
            int best = 0, least = int.MaxValue;
            for (int i = 0; i < palette.Length; i++)
            {
                int dr = r - (palette[i] >> 16), dg = g - (palette[i] >> 8 & 255), db = b - (palette[i] & 255), d = dr * dr * 3 + dg * dg * 5 + db * db * 2;
                if (d < least) { least = d; best = i; }
            }
            return best;
        }
    }
}
