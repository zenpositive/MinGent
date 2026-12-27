using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MinGent.Workspace
{
    static class Gf
    {
        public static readonly byte[] Exp = new byte[512], Log = new byte[256];

        static Gf()
        {
            int x = 1;
            for (int i = 0; i < 255; i++)
            {
                Exp[i] = (byte)x;
                Log[x] = (byte)i;
                x <<= 1;
                if (x >= 256) x ^= 0x11D;
            }
            for (int i = 255; i < 512; i++) Exp[i] = Exp[i - 255];
        }

        public static int Mul(int a, int b) { return a == 0 || b == 0 ? 0 : Exp[Log[a] + Log[b]]; }
        public static int Div(int a, int b) { if (b == 0) throw new DivideByZeroException(); return a == 0 ? 0 : Exp[(Log[a] + 255 - Log[b]) % 255]; }
        public static int Pow(int e) { e %= 255; if (e < 0) e += 255; return Exp[e]; }

        public static byte[] Divisor(int degree)
        {
            byte[] r = new byte[degree];
            r[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    r[j] = (byte)Mul(r[j], root);
                    if (j + 1 < degree) r[j] ^= r[j + 1];
                }
                root = Mul(root, 2);
            }
            return r;
        }

        public static byte[] Remainder(byte[] data, int offset, int count, byte[] divisor)
        {
            byte[] r = new byte[divisor.Length];
            for (int k = 0; k < count; k++)
            {
                int factor = data[offset + k] ^ r[0];
                Array.Copy(r, 1, r, 0, r.Length - 1);
                r[r.Length - 1] = 0;
                for (int i = 0; i < r.Length; i++) r[i] ^= (byte)Mul(divisor[i], factor);
            }
            return r;
        }

        public static bool Correct(byte[] block, int ecc)
        {
            int n = block.Length;
            int[] syn = new int[ecc];
            bool clean = true;
            for (int i = 0; i < ecc; i++)
            {
                int s = 0, a = Pow(i);
                foreach (byte b in block) s = Mul(s, a) ^ b;
                syn[i] = s;
                if (s != 0) clean = false;
            }
            if (clean) return true;
            int[] lambda = { 1 }, prev = { 1 };
            int l = 0, m = 1, bb = 1;
            for (int k = 0; k < ecc; k++)
            {
                int d = syn[k];
                for (int i = 1; i <= l && i < lambda.Length; i++) d ^= Mul(lambda[i], syn[k - i]);
                if (d == 0) { m++; continue; }
                int coef = Div(d, bb);
                int[] t = (int[])lambda.Clone();
                int len = Math.Max(lambda.Length, prev.Length + m);
                int[] nl = new int[len];
                Array.Copy(lambda, nl, lambda.Length);
                for (int i = 0; i < prev.Length; i++) nl[i + m] ^= Mul(coef, prev[i]);
                lambda = nl;
                if (2 * l <= k) { l = k + 1 - l; prev = t; bb = d; m = 1; }
                else m++;
            }
            int deg = lambda.Length - 1;
            while (deg > 0 && lambda[deg] == 0) deg--;
            if (deg != l || l * 2 > ecc) return false;
            List<int> pos = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int xinv = Pow(-(n - 1 - i));
                int v = 0;
                for (int k = deg; k >= 0; k--) v = Mul(v, xinv) ^ lambda[k];
                if (v == 0) pos.Add(i);
            }
            if (pos.Count != l) return false;
            int[] omega = new int[ecc];
            for (int i = 0; i < ecc; i++)
            {
                int v = 0;
                for (int k = 0; k <= i && k <= deg; k++) v ^= Mul(lambda[k], syn[i - k]);
                omega[i] = v;
            }
            foreach (int p in pos)
            {
                int power = n - 1 - p;
                int x = Pow(power), xinv = Pow(-power);
                int num = 0;
                for (int k = ecc - 1; k >= 0; k--) num = Mul(num, xinv) ^ omega[k];
                int den = 0;
                for (int k = 1; k <= deg; k += 2) den ^= Mul(lambda[k], Pow(-power * (k - 1)));
                if (den == 0) return false;
                block[p] ^= (byte)Mul(x, Div(num, den));
            }
            for (int i = 0; i < ecc; i++)
            {
                int s = 0, a = Pow(i);
                foreach (byte b in block) s = Mul(s, a) ^ b;
                if (s != 0) return false;
            }
            return true;
        }
    }

    public sealed class QrCode
    {
        public readonly int Version, Size, Mask;
        public readonly char Level;
        readonly bool[,] modules;

        public bool this[int x, int y] { get { return x >= 0 && y >= 0 && x < Size && y < Size && modules[y, x]; } }

        static readonly int[][] EccPerBlock = {
            new[] { -1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            new[] { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 },
            new[] { -1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            new[] { -1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 } };
        static readonly int[][] Blocks = {
            new[] { -1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 },
            new[] { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 },
            new[] { -1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68 },
            new[] { -1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81 } };
        const string Levels = "LMQH";
        static readonly int[] FormatBits = { 1, 0, 3, 2 };
        const string Alnum = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

        internal static int RawModules(int v)
        {
            int r = (16 * v + 128) * v + 64;
            if (v >= 2)
            {
                int n = v / 7 + 2;
                r -= (25 * n - 10) * n - 55;
                if (v >= 7) r -= 36;
            }
            return r;
        }

        internal static int DataCodewords(int v, int lvl) { return RawModules(v) / 8 - EccPerBlock[lvl][v] * Blocks[lvl][v]; }

        internal static int[] AlignPositions(int v)
        {
            if (v == 1) return new int[0];
            int n = v / 7 + 2, size = v * 4 + 17;
            int step = v == 32 ? 26 : (v * 4 + n * 2 + 1) / (n * 2 - 2) * 2;
            int[] r = new int[n];
            r[0] = 6;
            for (int i = n - 1, pos = size - 7; i >= 1; i--, pos -= step) r[i] = pos;
            return r;
        }

        QrCode(int version, char level, int mask, bool[,] m, bool[,] f)
        {
            Version = version; Level = level; Mask = mask; Size = version * 4 + 17; modules = m;
        }

        sealed class Bits
        {
            public readonly List<bool> L = new List<bool>();
            public void Add(int v, int n) { for (int i = n - 1; i >= 0; i--) L.Add(((v >> i) & 1) != 0); }
        }

        static int Mode(string text, out byte[] bytes)
        {
            bytes = null;
            bool num = text.Length > 0, al = text.Length > 0;
            foreach (char c in text)
            {
                if (c < '0' || c > '9') num = false;
                if (Alnum.IndexOf(c) < 0) al = false;
            }
            if (num) return 1;
            if (al) return 2;
            bytes = new UTF8Encoding(false).GetBytes(text);
            return 4;
        }

        static int CountBits(int mode, int v)
        {
            int g = v <= 9 ? 0 : v <= 26 ? 1 : 2;
            return mode == 1 ? new[] { 10, 12, 14 }[g] : mode == 2 ? new[] { 9, 11, 13 }[g] : new[] { 8, 16, 16 }[g];
        }

        static int SegmentBits(int mode, int len, int v)
        {
            int data = mode == 1 ? len / 3 * 10 + (len % 3 == 0 ? 0 : len % 3 == 1 ? 4 : 7) : mode == 2 ? len / 2 * 11 + (len % 2) * 6 : len * 8;
            return 4 + CountBits(mode, v) + data;
        }

        public static QrCode Encode(string text, char level = 'M', int minVersion = 1, int mask = -1, bool boost = true)
        {
            text = text ?? "";
            int lvl = Levels.IndexOf(char.ToUpperInvariant(level));
            if (lvl < 0) throw new ArgumentException("error correction level is L, M, Q or H");
            byte[] bytes;
            int mode = Mode(text, out bytes);
            int len = mode == 4 ? bytes.Length : text.Length;
            int version = -1;
            for (int v = Math.Max(1, minVersion); v <= 40; v++)
                if (SegmentBits(mode, len, v) <= DataCodewords(v, lvl) * 8 && len < (1 << CountBits(mode, v))) { version = v; break; }
            if (version < 0) throw new ArgumentException("the text is too long for a QR code (" + len + " characters)");
            if (boost)
                for (int l = 3; l > lvl; l--)
                    if (SegmentBits(mode, len, version) <= DataCodewords(version, l) * 8) { lvl = l; break; }
            Bits bb = new Bits();
            bb.Add(mode, 4);
            bb.Add(len, CountBits(mode, version));
            if (mode == 1)
                for (int i = 0; i < text.Length; i += 3)
                {
                    int n = Math.Min(3, text.Length - i);
                    bb.Add(int.Parse(text.Substring(i, n), CultureInfo.InvariantCulture), n * 3 + 1);
                }
            else if (mode == 2)
                for (int i = 0; i < text.Length; i += 2)
                {
                    if (i + 1 < text.Length) bb.Add(Alnum.IndexOf(text[i]) * 45 + Alnum.IndexOf(text[i + 1]), 11);
                    else bb.Add(Alnum.IndexOf(text[i]), 6);
                }
            else foreach (byte b in bytes) bb.Add(b, 8);
            int capacity = DataCodewords(version, lvl) * 8;
            bb.Add(0, Math.Min(4, capacity - bb.L.Count));
            bb.Add(0, (8 - bb.L.Count % 8) % 8);
            for (int pad = 0xEC; bb.L.Count < capacity; pad ^= 0xEC ^ 0x11) bb.Add(pad, 8);
            byte[] data = new byte[bb.L.Count / 8];
            for (int i = 0; i < bb.L.Count; i++) if (bb.L[i]) data[i >> 3] |= (byte)(1 << (7 - (i & 7)));
            byte[] all = Interleave(data, version, lvl);
            int size = version * 4 + 17;
            bool[,] m = new bool[size, size], f = new bool[size, size];
            DrawFunctions(m, f, version);
            DrawCodewords(m, f, all, size);
            int bestMask = mask;
            if (mask < 0)
            {
                int best = int.MaxValue;
                for (int k = 0; k < 8; k++)
                {
                    bool[,] t = (bool[,])m.Clone();
                    ApplyMask(t, f, k);
                    DrawFormat(t, f, FormatBits[lvl], k);
                    int p = Penalty(t);
                    if (p < best) { best = p; bestMask = k; }
                }
            }
            ApplyMask(m, f, bestMask);
            DrawFormat(m, f, FormatBits[lvl], bestMask);
            return new QrCode(version, Levels[lvl], bestMask, m, f);
        }

        static byte[] Interleave(byte[] data, int v, int lvl)
        {
            int nb = Blocks[lvl][v], ecl = EccPerBlock[lvl][v], raw = RawModules(v) / 8;
            int shortCount = nb - raw % nb, shortLen = raw / nb;
            byte[] div = Gf.Divisor(ecl);
            List<byte[]> blocks = new List<byte[]>();
            int k = 0;
            for (int i = 0; i < nb; i++)
            {
                int dl = shortLen - ecl + (i < shortCount ? 0 : 1);
                byte[] ecc = Gf.Remainder(data, k, dl, div);
                byte[] blk = new byte[shortLen + 1];
                Array.Copy(data, k, blk, 0, dl);
                k += dl;
                Array.Copy(ecc, 0, blk, shortLen + 1 - ecl, ecl);
                blocks.Add(blk);
            }
            byte[] r = new byte[raw];
            int at = 0;
            for (int i = 0; i < shortLen + 1; i++)
                for (int j = 0; j < nb; j++)
                    if (i != shortLen - ecl || j >= shortCount) r[at++] = blocks[j][i];
            return r;
        }

        internal static void DrawFunctions(bool[,] m, bool[,] f, int v)
        {
            int size = v * 4 + 17;
            for (int i = 0; i < size; i++) { Set(m, f, 6, i, i % 2 == 0); Set(m, f, i, 6, i % 2 == 0); }
            Finder(m, f, 3, 3, size); Finder(m, f, size - 4, 3, size); Finder(m, f, 3, size - 4, size);
            int[] al = AlignPositions(v);
            for (int i = 0; i < al.Length; i++)
                for (int j = 0; j < al.Length; j++)
                {
                    if ((i == 0 && j == 0) || (i == 0 && j == al.Length - 1) || (i == al.Length - 1 && j == 0)) continue;
                    for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) Set(m, f, al[i] + dx, al[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }
            DrawFormat(m, f, 0, 0);
            if (v >= 7)
            {
                int bits = VersionBits(v);
                for (int i = 0; i < 18; i++)
                {
                    bool bit = ((bits >> i) & 1) != 0;
                    int a = size - 11 + i % 3, b = i / 3;
                    Set(m, f, a, b, bit);
                    Set(m, f, b, a, bit);
                }
            }
        }

        internal static int VersionBits(int v)
        {
            int rem = v;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            return v << 12 | rem;
        }

        internal static int FormatWord(int eccBits, int mask)
        {
            int data = eccBits << 3 | mask, rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            return (data << 10 | rem) ^ 0x5412;
        }

        static void Finder(bool[,] m, bool[,] f, int x, int y, int size)
        {
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int d = Math.Max(Math.Abs(dx), Math.Abs(dy)), xx = x + dx, yy = y + dy;
                    if (xx >= 0 && xx < size && yy >= 0 && yy < size) Set(m, f, xx, yy, d != 2 && d != 4);
                }
        }

        static void Set(bool[,] m, bool[,] f, int x, int y, bool dark) { m[y, x] = dark; f[y, x] = true; }

        static void DrawFormat(bool[,] m, bool[,] f, int eccBits, int mask)
        {
            int size = m.GetLength(0);
            int bits = FormatWord(eccBits, mask);
            for (int i = 0; i <= 5; i++) Set(m, f, 8, i, ((bits >> i) & 1) != 0);
            Set(m, f, 8, 7, ((bits >> 6) & 1) != 0);
            Set(m, f, 8, 8, ((bits >> 7) & 1) != 0);
            Set(m, f, 7, 8, ((bits >> 8) & 1) != 0);
            for (int i = 9; i < 15; i++) Set(m, f, 14 - i, 8, ((bits >> i) & 1) != 0);
            for (int i = 0; i < 8; i++) Set(m, f, size - 1 - i, 8, ((bits >> i) & 1) != 0);
            for (int i = 8; i < 15; i++) Set(m, f, 8, size - 15 + i, ((bits >> i) & 1) != 0);
            Set(m, f, 8, size - 8, true);
        }

        static void DrawCodewords(bool[,] m, bool[,] f, byte[] data, int size)
        {
            int i = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool up = ((right + 1) & 2) == 0;
                        int y = up ? size - 1 - vert : vert;
                        if (!f[y, x] && i < data.Length * 8)
                        {
                            m[y, x] = ((data[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                            i++;
                        }
                    }
            }
        }

        internal static bool MaskBit(int mask, int x, int y)
        {
            switch (mask)
            {
                case 0: return (x + y) % 2 == 0;
                case 1: return y % 2 == 0;
                case 2: return x % 3 == 0;
                case 3: return (x + y) % 3 == 0;
                case 4: return (x / 3 + y / 2) % 2 == 0;
                case 5: return x * y % 2 + x * y % 3 == 0;
                case 6: return (x * y % 2 + x * y % 3) % 2 == 0;
                default: return ((x + y) % 2 + x * y % 3) % 2 == 0;
            }
        }

        static void ApplyMask(bool[,] m, bool[,] f, int mask)
        {
            int size = m.GetLength(0);
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) if (!f[y, x] && MaskBit(mask, x, y)) m[y, x] = !m[y, x];
        }

        static int Penalty(bool[,] m)
        {
            int size = m.GetLength(0), p = 0, dark = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int a = 0; a < size; a++)
                {
                    int run = 1;
                    for (int b = 1; b < size; b++)
                    {
                        bool cur = pass == 0 ? m[a, b] : m[b, a], prev = pass == 0 ? m[a, b - 1] : m[b - 1, a];
                        if (cur == prev) run++;
                        else { if (run >= 5) p += run - 2; run = 1; }
                    }
                    if (run >= 5) p += run - 2;
                    for (int b = 0; b + 10 < size; b++)
                    {
                        bool ok1 = true, ok2 = true;
                        int[] pat = { 1, 0, 1, 1, 1, 0, 1, 0, 0, 0, 0 };
                        for (int k = 0; k < 11; k++)
                        {
                            bool v = pass == 0 ? m[a, b + k] : m[b + k, a];
                            if (v != (pat[k] == 1)) ok1 = false;
                            if (v != (pat[10 - k] == 1)) ok2 = false;
                        }
                        if (ok1) p += 40;
                        if (ok2) p += 40;
                    }
                }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (m[y, x]) dark++;
                    if (x + 1 < size && y + 1 < size && m[y, x] == m[y, x + 1] && m[y, x] == m[y + 1, x] && m[y, x] == m[y + 1, x + 1]) p += 3;
                }
            int total = size * size;
            p += Math.Abs(dark * 20 - total * 10) / total * 10;
            return p;
        }

        public Bitmap ToBitmap(int scale = 10, int border = 4, string dark = "#000000", string light = "#ffffff")
        {
            Color dc = Picture.Paint(dark), lc = Picture.Paint(light);
            int px = (Size + border * 2) * scale;
            Bitmap b = new Bitmap(px, px, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(b))
            using (SolidBrush db = new SolidBrush(dc))
            {
                g.Clear(lc);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        if (modules[y, x]) g.FillRectangle(db, (x + border) * scale, (y + border) * scale, scale, scale);
            }
            return b;
        }

        public string ToSvg(int border = 4, string dark = "#000000", string light = "#ffffff")
        {
            StringBuilder sb = new StringBuilder();
            int n = Size + border * 2;
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 ").Append(n).Append(' ').Append(n).Append("\" shape-rendering=\"crispEdges\">\n");
            sb.Append("<rect width=\"100%\" height=\"100%\" fill=\"").Append(light).Append("\"/>\n<path fill=\"").Append(dark).Append("\" d=\"");
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (modules[y, x]) sb.Append('M').Append(x + border).Append(',').Append(y + border).Append("h1v1h-1z");
            sb.Append("\"/>\n</svg>\n");
            return sb.ToString();
        }

        public void Save(string path, int scale = 10, int border = 4, string dark = "#000000", string light = "#ffffff")
        {
            if (Path.GetExtension(path).Equals(".svg", StringComparison.OrdinalIgnoreCase)) { File.WriteAllText(path, ToSvg(border, dark, light), new UTF8Encoding(false)); return; }
            using (Bitmap b = ToBitmap(scale, border, dark, light)) Codes.SaveBitmap(b, path);
        }

        public override string ToString() { return "QR version " + Version + " (" + Size + "x" + Size + "), error correction " + Level + ", mask " + Mask; }

        internal static string DecodeGrid(bool[,] grid, out string info)
        {
            info = null;
            int size = grid.GetLength(0);
            if ((size - 17) % 4 != 0 || size < 21) return null;
            int version = (size - 17) / 4;
            int f1 = 0, f2 = 0;
            for (int i = 0; i <= 5; i++) if (grid[i, 8]) f1 |= 1 << i;
            if (grid[7, 8]) f1 |= 1 << 6;
            if (grid[8, 8]) f1 |= 1 << 7;
            if (grid[8, 7]) f1 |= 1 << 8;
            for (int i = 9; i < 15; i++) if (grid[8, 14 - i]) f1 |= 1 << i;
            for (int i = 0; i < 8; i++) if (grid[8, size - 1 - i]) f2 |= 1 << i;
            for (int i = 8; i < 15; i++) if (grid[size - 15 + i, 8]) f2 |= 1 << i;
            int bestD = 99, eccBits = 0, mask = 0;
            for (int e = 0; e < 4; e++)
                for (int mk = 0; mk < 8; mk++)
                {
                    int w = FormatWord(e, mk);
                    int d = Math.Min(Pop(w ^ f1), Pop(w ^ f2));
                    if (d < bestD) { bestD = d; eccBits = e; mask = mk; }
                }
            if (bestD > 3) return null;
            if (version >= 7)
            {
                int v1 = 0, v2 = 0;
                for (int i = 0; i < 18; i++)
                {
                    int a = size - 11 + i % 3, b = i / 3;
                    if (grid[b, a]) v1 |= 1 << i;
                    if (grid[a, b]) v2 |= 1 << i;
                }
                int bv = -1, bd = 99;
                for (int v = 7; v <= 40; v++)
                {
                    int w = VersionBits(v), d = Math.Min(Pop(w ^ v1), Pop(w ^ v2));
                    if (d < bd) { bd = d; bv = v; }
                }
                if (bd <= 3 && bv * 4 + 17 == size) version = bv;
            }
            int lvl = Array.IndexOf(FormatBits, eccBits);
            bool[,] m = new bool[size, size], f = new bool[size, size];
            DrawFunctions(m, f, version);
            int raw = RawModules(version) / 8;
            byte[] cw = new byte[raw];
            int idx = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool up = ((right + 1) & 2) == 0;
                        int y = up ? size - 1 - vert : vert;
                        if (f[y, x] || idx >= raw * 8) continue;
                        bool bit = grid[y, x] ^ MaskBit(mask, x, y);
                        if (bit) cw[idx >> 3] |= (byte)(1 << (7 - (idx & 7)));
                        idx++;
                    }
            }
            int nb = Blocks[lvl][version], ecl = EccPerBlock[lvl][version];
            int shortCount = nb - raw % nb, shortLen = raw / nb;
            byte[][] blocks = new byte[nb][];
            for (int i = 0; i < nb; i++) blocks[i] = new byte[shortLen + (i < shortCount ? 0 : 1)];
            int at = 0;
            for (int i = 0; i < shortLen + 1; i++)
                for (int j = 0; j < nb; j++)
                {
                    if (i == shortLen - ecl && j < shortCount) continue;
                    int pos = j < shortCount && i > shortLen - ecl ? i - 1 : i;
                    blocks[j][pos] = cw[at++];
                }
            List<byte> data = new List<byte>();
            int fixedBlocks = 0;
            foreach (byte[] blk in blocks)
            {
                byte[] copy = (byte[])blk.Clone();
                if (!Gf.Correct(blk, ecl)) return null;
                for (int i = 0; i < blk.Length; i++) if (blk[i] != copy[i]) { fixedBlocks++; break; }
                for (int i = 0; i < blk.Length - ecl; i++) data.Add(blk[i]);
            }
            string text = Segments(data.ToArray(), version);
            if (text != null) info = "QR version " + version + ", error correction " + Levels[lvl] + (fixedBlocks > 0 ? ", repaired damage in " + fixedBlocks + " of " + nb + " blocks" : "");
            return text;
        }

        static int Pop(int x) { int c = 0; while (x != 0) { c += x & 1; x >>= 1; } return c; }

        static string Segments(byte[] data, int v)
        {
            int pos = 0;
            Func<int, int> read = delegate(int n)
            {
                int r = 0;
                for (int i = 0; i < n; i++)
                {
                    if (pos >= data.Length * 8) throw new IndexOutOfRangeException();
                    r = r << 1 | ((data[pos >> 3] >> (7 - (pos & 7))) & 1);
                    pos++;
                }
                return r;
            };
            StringBuilder sb = new StringBuilder();
            List<byte> bytes = new List<byte>();
            Encoding enc = null;
            Action flush = delegate
            {
                if (bytes.Count == 0) return;
                byte[] b = bytes.ToArray();
                bytes.Clear();
                if (enc != null) { sb.Append(enc.GetString(b)); return; }
                try { sb.Append(new UTF8Encoding(false, true).GetString(b)); }
                catch (DecoderFallbackException) { sb.Append(Encoding.GetEncoding(28591).GetString(b)); }
            };
            try
            {
                while (pos + 4 <= data.Length * 8)
                {
                    int mode = read(4);
                    if (mode == 0) break;
                    if (mode == 1)
                    {
                        flush();
                        int n = read(CountBits(1, v));
                        while (n >= 3) { sb.Append(read(10).ToString("000", CultureInfo.InvariantCulture)); n -= 3; }
                        if (n == 2) sb.Append(read(7).ToString("00", CultureInfo.InvariantCulture));
                        else if (n == 1) sb.Append(read(4).ToString(CultureInfo.InvariantCulture));
                    }
                    else if (mode == 2)
                    {
                        flush();
                        int n = read(CountBits(2, v));
                        while (n >= 2) { int x = read(11); sb.Append(Alnum[x / 45]).Append(Alnum[x % 45]); n -= 2; }
                        if (n == 1) sb.Append(Alnum[read(6)]);
                    }
                    else if (mode == 4)
                    {
                        int n = read(CountBits(4, v));
                        for (int i = 0; i < n; i++) bytes.Add((byte)read(8));
                    }
                    else if (mode == 7)
                    {
                        flush();
                        int first = read(8), eci = first;
                        if ((first & 0x80) != 0) eci = (first & 0x3F) << 8 | read(8);
                        if ((first & 0xC0) == 0xC0) eci = (first & 0x1F) << 16 | read(16);
                        enc = eci == 26 ? new UTF8Encoding(false) : eci == 3 || eci == 1 ? Encoding.GetEncoding(28591) : null;
                    }
                    else if (mode == 8)
                    {
                        flush();
                        int n = read(CountBits(1, v) - 2);
                        Encoding sj = Encoding.GetEncoding(932);
                        for (int i = 0; i < n; i++)
                        {
                            int x = read(13), c = x / 0xC0 << 8 | x % 0xC0;
                            c += c < 0x1F00 ? 0x8140 : 0xC140;
                            sb.Append(sj.GetString(new[] { (byte)(c >> 8), (byte)c }));
                        }
                    }
                    else if (mode == 3) { read(16); }
                    else if (mode == 5) { read(8); }
                    else return null;
                }
            }
            catch (IndexOutOfRangeException) { }
            flush();
            return sb.ToString();
        }
    }

    public sealed class FoundCode
    {
        public string Kind, Text, Info;
        public override string ToString() { return Kind + ": " + Text + (string.IsNullOrEmpty(Info) ? "" : " (" + Info + ")"); }
    }

    public static class Codes
    {
        internal static void SaveBitmap(Bitmap b, string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            ImageFormat f = ext == ".jpg" || ext == ".jpeg" ? ImageFormat.Jpeg : ext == ".bmp" ? ImageFormat.Bmp : ext == ".gif" ? ImageFormat.Gif : ImageFormat.Png;
            b.Save(path, f);
        }

        public static QrCode Qr(string text, char level = 'M') { return QrCode.Encode(text, level); }

        public static QrCode Qr(string text, string level) { return QrCode.Encode(text, string.IsNullOrEmpty(level) ? 'M' : char.ToUpperInvariant(level[0])); }

        public static string WiFi(string ssid, string password, string security = "WPA", bool hidden = false)
        {
            Func<string, string> esc = delegate(string s) { StringBuilder sb = new StringBuilder(); foreach (char c in s ?? "") { if ("\\;,:\"".IndexOf(c) >= 0) sb.Append('\\'); sb.Append(c); } return sb.ToString(); };
            return "WIFI:T:" + (string.IsNullOrEmpty(password) ? "nopass" : security) + ";S:" + esc(ssid) + ";" + (string.IsNullOrEmpty(password) ? "" : "P:" + esc(password) + ";") + (hidden ? "H:true;" : "") + ";";
        }

        public static string Contact(string name, string phone = null, string email = null, string org = null, string url = null)
        {
            StringBuilder sb = new StringBuilder("BEGIN:VCARD\nVERSION:3.0\nN:");
            string[] parts = (name ?? "").Trim().Split(' ');
            sb.Append(parts.Length > 1 ? parts[parts.Length - 1] + ";" + string.Join(" ", parts, 0, parts.Length - 1) : name).Append("\nFN:").Append(name).Append('\n');
            if (!string.IsNullOrEmpty(org)) sb.Append("ORG:").Append(org).Append('\n');
            if (!string.IsNullOrEmpty(phone)) sb.Append("TEL:").Append(phone).Append('\n');
            if (!string.IsNullOrEmpty(email)) sb.Append("EMAIL:").Append(email).Append('\n');
            if (!string.IsNullOrEmpty(url)) sb.Append("URL:").Append(url).Append('\n');
            return sb.Append("END:VCARD").ToString();
        }

        internal static readonly string[] Code128Patterns = {
            "212222","222122","222221","121223","121322","131222","122213","122312","132212","221213","221312","231212","112232","122132","122231","113222","123122","123221","223211","221132","221231","213212","223112","312131","311222","321122","321221","312212","322112","322211","212123","212321","232121","111323","131123","131321","112313","132113","132311","211313","231113","231311","112133","112331","132131","113123","113321","133121","313121","211331","231131","213113","213311","213131","311123","311321","331121","312113","312311","332111","314111","221411","431111","111224","111422","121124","121421","141122","141221","112214","112412","122114","122411","142112","142211","241211","221114","413111","241112","134111","111242","121142","121241","114212","124112","124211","411212","421112","421211","212141","214121","412121","111143","111341","131141","114113","114311","411113","411311","113141","114131","311141","411131","211412","211214","211232","2331112" };

        public static int[] Code128(string text)
        {
            List<int> codes = new List<int>();
            int i = 0;
            Func<int, int> digits = delegate(int at) { int n = 0; while (at + n < text.Length && char.IsDigit(text[at + n])) n++; return n; };
            foreach (char c in text) if (c > 127) throw new ArgumentException("Code 128 holds only ASCII characters; use a QR code for other text");
            bool useC = digits(0) >= 4 || (digits(0) == text.Length && text.Length >= 2 && text.Length % 2 == 0);
            int set = useC ? 'C' : 'B';
            codes.Add(useC ? 105 : 104);
            while (i < text.Length)
            {
                int d = digits(i);
                if (set == 'C')
                {
                    if (d >= 2) { codes.Add(int.Parse(text.Substring(i, 2), CultureInfo.InvariantCulture)); i += 2; continue; }
                    codes.Add(100); set = 'B';
                }
                if (d >= 4 && (d % 2 == 0 || i + d == text.Length && d >= 6) && (d >= 6 || i + d == text.Length))
                {
                    if (d % 2 == 1) { codes.Add(text[i] < 32 ? text[i] + 64 : text[i] - 32); i++; }
                    codes.Add(99); set = 'C';
                    continue;
                }
                char ch = text[i];
                if (ch < 32) { codes.Add(98); codes.Add(ch + 64); }
                else codes.Add(ch - 32);
                i++;
            }
            int sum = codes[0];
            for (int k = 1; k < codes.Count; k++) sum += codes[k] * k;
            codes.Add(sum % 103);
            codes.Add(106);
            List<int> widths = new List<int>();
            foreach (int c in codes) foreach (char w in Code128Patterns[c]) widths.Add(w - '0');
            return widths.ToArray();
        }

        static readonly string[] EanL = { "3211", "2221", "2122", "1411", "1132", "1231", "1114", "1312", "1213", "3112" };
        static readonly string[] EanG = { "1123", "1222", "2212", "1141", "2311", "1321", "4111", "2131", "3121", "2113" };
        static readonly string[] EanFirst = { "LLLLLL", "LLGLGG", "LLGGLG", "LLGGGL", "LGLLGG", "LGGLLG", "LGGGLL", "LGLGLG", "LGLGGL", "LGGLGL" };

        public static string EanCheck(string digits12)
        {
            int s = 0;
            for (int i = 0; i < digits12.Length; i++) s += (digits12[digits12.Length - 1 - i] - '0') * (i % 2 == 0 ? 3 : 1);
            return ((10 - s % 10) % 10).ToString(CultureInfo.InvariantCulture);
        }

        public static int[] Ean13(string code)
        {
            string c = (code ?? "").Replace(" ", "").Replace("-", "");
            foreach (char ch in c) if (!char.IsDigit(ch)) throw new ArgumentException("an EAN-13 code is digits only");
            if (c.Length == 12) c += EanCheck(c);
            if (c.Length != 13) throw new ArgumentException("an EAN-13 code has 12 or 13 digits");
            if (EanCheck(c.Substring(0, 12)) != c.Substring(12)) throw new ArgumentException("the check digit should be " + EanCheck(c.Substring(0, 12)));
            List<int> w = new List<int> { 1, 1, 1 };
            string parity = EanFirst[c[0] - '0'];
            for (int i = 1; i <= 6; i++) foreach (char x in (parity[i - 1] == 'L' ? EanL : EanG)[c[i] - '0']) w.Add(x - '0');
            w.AddRange(new[] { 1, 1, 1, 1, 1 });
            for (int i = 7; i <= 12; i++) foreach (char x in EanL[c[i] - '0']) w.Add(x - '0');
            w.AddRange(new[] { 1, 1, 1 });
            return w.ToArray();
        }

        public static Bitmap Barcode(string text, string kind = "code128", int moduleWidth = 3, int height = 120, bool label = true)
        {
            string k = (kind ?? "code128").ToLowerInvariant().Replace("-", "").Replace(" ", "");
            int[] widths = k == "ean13" || k == "ean" ? Ean13(text) : k == "code128" ? Code128(text) : null;
            if (widths == null) throw new ArgumentException("barcode kinds: code128, ean13 (QR codes: Codes.Qr)");
            int total = 0;
            foreach (int w in widths) total += w;
            int quiet = 10 * moduleWidth, textH = label ? Math.Max(14, height / 5) : 0;
            Bitmap b = new Bitmap(total * moduleWidth + quiet * 2, height + textH + moduleWidth * 4, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.White);
                int x = quiet;
                for (int i = 0; i < widths.Length; i++)
                {
                    if (i % 2 == 0) g.FillRectangle(Brushes.Black, x, moduleWidth * 2, widths[i] * moduleWidth, height);
                    x += widths[i] * moduleWidth;
                }
                if (label)
                {
                    string shown = k.StartsWith("ean") && text.Replace(" ", "").Length == 12 ? text.Replace(" ", "") + EanCheck(text.Replace(" ", "")) : text;
                    using (Font f = new Font("Consolas", textH * 0.8f, FontStyle.Regular, GraphicsUnit.Pixel))
                    {
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        SizeF sz = g.MeasureString(shown, f);
                        g.DrawString(shown, f, Brushes.Black, (b.Width - sz.Width) / 2, moduleWidth * 2 + height);
                    }
                }
            }
            return b;
        }

        public static void SaveBarcode(string text, string path, string kind = "code128", int moduleWidth = 3, int height = 120)
        {
            using (Bitmap b = Barcode(text, kind, moduleWidth, height)) SaveBitmap(b, path);
        }

        public static List<FoundCode> Read(string imagePath)
        {
            using (Picture p = Picture.Load(imagePath)) return Read(p.Bitmap);
        }

        public static List<FoundCode> Read(Bitmap bmp)
        {
            Bitmap work = bmp;
            bool own = false;
            int maxSide = Math.Max(bmp.Width, bmp.Height);
            if (maxSide > 2400)
            {
                double k = 2400.0 / maxSide;
                work = new Bitmap(bmp, Math.Max(1, (int)(bmp.Width * k)), Math.Max(1, (int)(bmp.Height * k)));
                own = true;
            }
            try
            {
                int w = work.Width, h = work.Height;
                byte[] gray = Gray(work);
                List<FoundCode> found = new List<FoundCode>();
                HashSet<string> seen = new HashSet<string>();
                foreach (bool[] bin in new[] { Otsu(gray), Adaptive(gray, w, h) })
                {
                    foreach (FoundCode c in QrReader.Find(bin, w, h))
                        if (seen.Add("QR\n" + c.Text)) found.Add(c);
                    foreach (FoundCode c in Linear.Find(bin, w, h))
                        if (seen.Add(c.Kind + "\n" + c.Text)) found.Add(c);
                    if (found.Count > 0) break;
                }
                return found;
            }
            finally { if (own) work.Dispose(); }
        }

        static byte[] Gray(Bitmap b)
        {
            int w = b.Width, h = b.Height;
            using (Bitmap c = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(c)) { g.Clear(Color.White); g.DrawImage(b, 0, 0, w, h); }
                BitmapData d = c.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                int[] px = new int[w * h];
                for (int y = 0; y < h; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), px, y * w, w);
                c.UnlockBits(d);
                byte[] r = new byte[w * h];
                for (int i = 0; i < r.Length; i++) { int p = px[i]; r[i] = (byte)(((p >> 16 & 255) * 299 + (p >> 8 & 255) * 587 + (p & 255) * 114) / 1000); }
                return r;
            }
        }

        static bool[] Otsu(byte[] g)
        {
            int[] hist = new int[256];
            foreach (byte v in g) hist[v]++;
            long total = g.Length, sum = 0;
            for (int i = 0; i < 256; i++) sum += (long)i * hist[i];
            long sumB = 0, wB = 0;
            double best = -1;
            int t = 128;
            for (int i = 0; i < 256; i++)
            {
                wB += hist[i];
                if (wB == 0) continue;
                long wF = total - wB;
                if (wF == 0) break;
                sumB += (long)i * hist[i];
                double mB = (double)sumB / wB, mF = (double)(sum - sumB) / wF, between = (double)wB * wF * (mB - mF) * (mB - mF);
                if (between > best) { best = between; t = i; }
            }
            bool[] r = new bool[g.Length];
            for (int i = 0; i < g.Length; i++) r[i] = g[i] <= t;
            return r;
        }

        static bool[] Adaptive(byte[] g, int w, int h)
        {
            long[] integral = new long[(w + 1) * (h + 1)];
            for (int y = 0; y < h; y++)
            {
                long row = 0;
                for (int x = 0; x < w; x++)
                {
                    row += g[y * w + x];
                    integral[(y + 1) * (w + 1) + x + 1] = integral[y * (w + 1) + x + 1] + row;
                }
            }
            int r = Math.Max(8, Math.Min(w, h) / 16);
            bool[] o = new bool[g.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int x0 = Math.Max(0, x - r), x1 = Math.Min(w, x + r + 1), y0 = Math.Max(0, y - r), y1 = Math.Min(h, y + r + 1);
                    long s = integral[y1 * (w + 1) + x1] - integral[y0 * (w + 1) + x1] - integral[y1 * (w + 1) + x0] + integral[y0 * (w + 1) + x0];
                    double mean = (double)s / ((x1 - x0) * (y1 - y0));
                    o[y * w + x] = g[y * w + x] < mean * 0.9;
                }
            return o;
        }
    }

    static class QrReader
    {
        sealed class Finder
        {
            public double X, Y, Module;
            public int Count;
        }

        static bool Ratio(int[] s, double tol)
        {
            int total = 0;
            for (int i = 0; i < 5; i++) { if (s[i] == 0) return false; total += s[i]; }
            if (total < 7) return false;
            double m = total / 7.0, v = m * tol;
            return Math.Abs(m - s[0]) < v && Math.Abs(m - s[1]) < v && Math.Abs(3 * m - s[2]) < 3 * v && Math.Abs(m - s[3]) < v && Math.Abs(m - s[4]) < v;
        }

        static double Cross(bool[] b, int w, int h, int cx, int cy, int dx, int dy, out double module)
        {
            module = 0;
            int[] s = new int[5];
            int x = cx, y = cy;
            while (x >= 0 && y >= 0 && x < w && y < h && b[y * w + x]) { s[2]++; x -= dx; y -= dy; }
            if (x < 0 || y < 0 || x >= w || y >= h) return double.NaN;
            while (x >= 0 && y >= 0 && x < w && y < h && !b[y * w + x]) { s[1]++; x -= dx; y -= dy; }
            if (x < 0 || y < 0 || x >= w || y >= h) return double.NaN;
            while (x >= 0 && y >= 0 && x < w && y < h && b[y * w + x]) { s[0]++; x -= dx; y -= dy; }
            x = cx + dx; y = cy + dy;
            while (x >= 0 && y >= 0 && x < w && y < h && b[y * w + x]) { s[2]++; x += dx; y += dy; }
            if (x < 0 || y < 0 || x >= w || y >= h) return double.NaN;
            while (x >= 0 && y >= 0 && x < w && y < h && !b[y * w + x]) { s[3]++; x += dx; y += dy; }
            if (x < 0 || y < 0 || x >= w || y >= h) return double.NaN;
            while (x >= 0 && y >= 0 && x < w && y < h && b[y * w + x]) { s[4]++; x += dx; y += dy; }
            if (!Ratio(s, 0.7)) return double.NaN;
            module = (s[0] + s[1] + s[2] + s[3] + s[4]) / 7.0;
            int end = dx != 0 ? x : y;
            return end - s[4] - s[3] - s[2] / 2.0;
        }

        static List<Finder> Finders(bool[] b, int w, int h)
        {
            List<Finder> list = new List<Finder>();
            int step = Math.Max(1, h / 400);
            for (int y = 0; y < h; y += step)
            {
                int[] s = new int[5];
                int state = 0;
                for (int x = 0; x <= w; x++)
                {
                    bool dark = x < w && b[y * w + x];
                    if (dark == (state % 2 == 0)) { s[state]++; continue; }
                    if (state == 4)
                    {
                        if (Ratio(s, 0.5))
                        {
                            double cx = x - s[4] - s[3] - s[2] / 2.0, mv, mh, md;
                            double cy = Cross(b, w, h, (int)cx, y, 0, 1, out mv);
                            if (!double.IsNaN(cy))
                            {
                                double cx2 = Cross(b, w, h, (int)cx, (int)cy, 1, 0, out mh);
                                if (!double.IsNaN(cx2))
                                {
                                    double dd = Cross(b, w, h, (int)cx2, (int)cy, 1, 1, out md);
                                    if (!double.IsNaN(dd)) Add(list, cx2, cy, (mv + mh) / 2);
                                }
                            }
                        }
                        s[0] = s[2]; s[1] = s[3]; s[2] = s[4]; s[3] = 1; s[4] = 0;
                        state = 3;
                        continue;
                    }
                    if (state == 0 && s[0] == 0) continue;
                    state++;
                    s[state] = 1;
                }
            }
            list.Sort(delegate(Finder p, Finder q) { return q.Count.CompareTo(p.Count); });
            return list;
        }

        static void Add(List<Finder> list, double x, double y, double m)
        {
            foreach (Finder f in list)
                if (Math.Abs(f.X - x) <= m * 2 && Math.Abs(f.Y - y) <= m * 2 && Math.Abs(f.Module - m) <= Math.Max(1, m * 0.4))
                {
                    f.X = (f.X * f.Count + x) / (f.Count + 1);
                    f.Y = (f.Y * f.Count + y) / (f.Count + 1);
                    f.Module = (f.Module * f.Count + m) / (f.Count + 1);
                    f.Count++;
                    return;
                }
            list.Add(new Finder { X = x, Y = y, Module = m, Count = 1 });
        }

        public static List<FoundCode> Find(bool[] b, int w, int h)
        {
            List<FoundCode> r = new List<FoundCode>();
            List<Finder> fs = Finders(b, w, h);
            if (fs.Count > 24) fs = fs.GetRange(0, 24);
            HashSet<string> done = new HashSet<string>();
            for (int i = 0; i < fs.Count; i++)
                for (int j = i + 1; j < fs.Count; j++)
                    for (int k = j + 1; k < fs.Count; k++)
                    {
                        Finder[] t = { fs[i], fs[j], fs[k] };
                        double m0 = t[0].Module, m1 = t[1].Module, m2 = t[2].Module;
                        if (Math.Max(m0, Math.Max(m1, m2)) > 1.6 * Math.Min(m0, Math.Min(m1, m2))) continue;
                        string text, info;
                        if (Try(b, w, h, t, out text, out info) && done.Add(text)) r.Add(new FoundCode { Kind = "QR", Text = text, Info = info });
                    }
            return r;
        }

        static bool Try(bool[] b, int w, int h, Finder[] t, out string text, out string info)
        {
            text = info = null;
            double d01 = Dist(t[0], t[1]), d02 = Dist(t[0], t[2]), d12 = Dist(t[1], t[2]);
            Finder tl, a, c;
            if (d12 >= d01 && d12 >= d02) { tl = t[0]; a = t[1]; c = t[2]; }
            else if (d02 >= d01) { tl = t[1]; a = t[0]; c = t[2]; }
            else { tl = t[2]; a = t[0]; c = t[1]; }
            double hyp = Math.Max(d01, Math.Max(d02, d12)), s1 = Dist(tl, a), s2 = Dist(tl, c);
            if (Math.Abs(s1 - s2) > 0.25 * Math.Max(s1, s2) || Math.Abs(hyp - Math.Sqrt(s1 * s1 + s2 * s2)) > 0.15 * hyp) return false;
            double cross = (a.X - tl.X) * (c.Y - tl.Y) - (a.Y - tl.Y) * (c.X - tl.X);
            Finder tr = cross > 0 ? a : c, bl = cross > 0 ? c : a;
            double module = (tl.Module + tr.Module + bl.Module) / 3;
            int dim = (int)Math.Round((Dist(tl, tr) + Dist(tl, bl)) / 2 / module) + 7;
            switch (dim & 3) { case 0: dim++; break; case 2: dim--; break; case 3: dim += 2; break; }
            foreach (int delta in new[] { 0, 4, -4 })
            {
                int size = dim + delta;
                if (size < 21 || size > 177) continue;
                double brx = tr.X - tl.X + bl.X, bry = tr.Y - tl.Y + bl.Y;
                double ax = brx, ay = bry, mx = size - 3.5, my = size - 3.5;
                if (size > 21)
                {
                    double ex = tl.X + (tr.X - tl.X) * (size - 10.0) / (size - 7) + (bl.X - tl.X) * (size - 10.0) / (size - 7);
                    double ey = tl.Y + (tr.Y - tl.Y) * (size - 10.0) / (size - 7) + (bl.Y - tl.Y) * (size - 10.0) / (size - 7);
                    double fx, fy;
                    double lu = Dist(tl, tr) / (size - 7), lv = Dist(tl, bl) / (size - 7);
                    double ux = (tr.X - tl.X) / (size - 7), uy = (tr.Y - tl.Y) / (size - 7), vx = (bl.X - tl.X) / (size - 7), vy = (bl.Y - tl.Y) / (size - 7);
                    if (lu <= 0 || lv <= 0) continue;
                    if (Alignment(b, w, h, ex, ey, module, ux, uy, vx, vy, out fx, out fy)) { ax = fx; ay = fy; mx = size - 6.5; my = size - 6.5; }
                    else { ax = ex; ay = ey; mx = size - 6.5; my = size - 6.5; }
                }
                double[] tr8 = Perspective(new[] { 3.5, 3.5, size - 3.5, 3.5, mx, my, 3.5, size - 3.5 }, new[] { tl.X, tl.Y, tr.X, tr.Y, ax, ay, bl.X, bl.Y });
                if (tr8 == null) continue;
                bool[,] grid = new bool[size, size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        double px, py;
                        Map(tr8, x + 0.5, y + 0.5, out px, out py);
                        int ix = (int)Math.Floor(px), iy = (int)Math.Floor(py);
                        if (ix < 0 || iy < 0 || ix >= w || iy >= h) { grid[y, x] = false; continue; }
                        grid[y, x] = b[iy * w + ix];
                    }
                text = QrCode.DecodeGrid(grid, out info);
                if (text != null) return true;
                bool[,] mirror = new bool[size, size];
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) mirror[y, x] = grid[x, y];
                text = QrCode.DecodeGrid(mirror, out info);
                if (text != null) { info += ", mirrored"; return true; }
            }
            return false;
        }

        static bool Alignment(bool[] b, int w, int h, double ex, double ey, double module, double ux, double uy, double vx, double vy, out double fx, out double fy)
        {
            fx = ex; fy = ey;
            int range = (int)Math.Ceiling(module * 7), best = int.MaxValue;
            bool found = false;
            int[] ddx = { 1, 0, -1, 0, 1, 1, -1, -1 }, ddy = { 0, 1, 0, -1, 1, -1, 1, -1 };
            for (int y = (int)(ey - range); y <= (int)(ey + range); y++)
                for (int x = (int)(ex - range); x <= (int)(ex + range); x++)
                {
                    if (x < 1 || y < 1 || x >= w - 1 || y >= h - 1 || !b[y * w + x]) continue;
                    int score = 0;
                    bool ok = true;
                    for (int k = 0; k < 8 && ok; k++)
                    {
                        double ox = ddx[k] * ux + ddy[k] * vx, oy = ddx[k] * uy + ddy[k] * vy;
                        int x1 = (int)Math.Round(x + ox), y1 = (int)Math.Round(y + oy);
                        int x2 = (int)Math.Round(x + ox * 2), y2 = (int)Math.Round(y + oy * 2);
                        if (x1 < 0 || y1 < 0 || x1 >= w || y1 >= h || x2 < 0 || y2 < 0 || x2 >= w || y2 >= h) { ok = false; break; }
                        if (b[y1 * w + x1]) score++;
                        if (!b[y2 * w + x2]) score++;
                    }
                    if (!ok) continue;
                    double d = (x - ex) * (x - ex) + (y - ey) * (y - ey);
                    int s = score * 100000 + (int)Math.Min(99999, d);
                    if (score <= 2 && s < best) { best = s; fx = x; fy = y; found = true; }
                }
            if (!found) return false;
            double sx = 0, sy = 0;
            int n = 0;
            int rr = (int)Math.Max(1, module / 2);
            for (int y = (int)fy - rr; y <= (int)fy + rr; y++)
                for (int x = (int)fx - rr; x <= (int)fx + rr; x++)
                    if (x >= 0 && y >= 0 && x < w && y < h && b[y * w + x]) { sx += x; sy += y; n++; }
            if (n > 0) { fx = sx / n + 0.5; fy = sy / n + 0.5; }
            return true;
        }

        static double Dist(Finder p, Finder q) { return Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y)); }

        static double[] Perspective(double[] src, double[] dst)
        {
            Matrix a = new Matrix(8, 8);
            double[] v = new double[8];
            for (int i = 0; i < 4; i++)
            {
                double x = src[i * 2], y = src[i * 2 + 1], u = dst[i * 2], w = dst[i * 2 + 1];
                a[i * 2, 0] = x; a[i * 2, 1] = y; a[i * 2, 2] = 1; a[i * 2, 6] = -x * u; a[i * 2, 7] = -y * u; v[i * 2] = u;
                a[i * 2 + 1, 3] = x; a[i * 2 + 1, 4] = y; a[i * 2 + 1, 5] = 1; a[i * 2 + 1, 6] = -x * w; a[i * 2 + 1, 7] = -y * w; v[i * 2 + 1] = w;
            }
            try { return a.Solve(v); } catch (InvalidOperationException) { return null; }
        }

        static void Map(double[] p, double x, double y, out double u, out double v)
        {
            double d = p[6] * x + p[7] * y + 1;
            u = (p[0] * x + p[1] * y + p[2]) / d;
            v = (p[3] * x + p[4] * y + p[5]) / d;
        }
    }

    static class Linear
    {
        static readonly string[] EanL = { "3211", "2221", "2122", "1411", "1132", "1231", "1114", "1312", "1213", "3112" };
        static readonly string[] EanFirst = { "LLLLLL", "LLGLGG", "LLGGLG", "LLGGGL", "LGLLGG", "LGGLLG", "LGGGLL", "LGLGLG", "LGLGGL", "LGGLGL" };

        public static List<FoundCode> Find(bool[] b, int w, int h)
        {
            List<FoundCode> r = new List<FoundCode>();
            Dictionary<string, int> votes = new Dictionary<string, int>();
            for (int pass = 0; pass < 2; pass++)
            {
                int lines = pass == 0 ? h : w;
                int step = Math.Max(1, lines / 60);
                for (int l = step / 2; l < lines; l += step)
                {
                    List<int> runs = new List<int>();
                    int len = pass == 0 ? w : h;
                    bool cur = false;
                    int run = 0;
                    for (int i = 0; i < len; i++)
                    {
                        bool d = pass == 0 ? b[l * w + i] : b[i * w + l];
                        if (i == 0) { cur = d; run = 1; continue; }
                        if (d == cur) run++;
                        else { runs.Add(cur ? run : -run); cur = d; run = 1; }
                    }
                    runs.Add(cur ? run : -run);
                    foreach (bool reverse in new[] { false, true })
                    {
                        List<int> rr = new List<int>(runs);
                        if (reverse) rr.Reverse();
                        foreach (string kind in new[] { "EAN-13", "Code 128" })
                        {
                            string t = kind == "EAN-13" ? Ean(rr) : C128(rr);
                            if (t == null) continue;
                            string key = kind + "\n" + t;
                            int v;
                            votes.TryGetValue(key, out v);
                            votes[key] = v + 1;
                        }
                    }
                }
            }
            foreach (KeyValuePair<string, int> kv in votes)
            {
                string[] parts = kv.Key.Split('\n');
                r.Add(new FoundCode { Kind = parts[0], Text = parts[1], Info = "read on " + kv.Value + (kv.Value == 1 ? " scan line" : " scan lines") });
            }
            return r;
        }

        static int Digit(int[] four, string[] table, out bool g)
        {
            g = false;
            int total = four[0] + four[1] + four[2] + four[3];
            double best = double.MaxValue;
            int digit = -1;
            for (int pass = 0; pass < 2; pass++)
                for (int d = 0; d < 10; d++)
                {
                    string p = table[d];
                    if (pass == 1) { char[] c = p.ToCharArray(); Array.Reverse(c); p = new string(c); }
                    double err = 0;
                    for (int k = 0; k < 4; k++) err += Math.Abs(four[k] * 7.0 / total - (p[k] - '0'));
                    if (err < best) { best = err; digit = d; g = pass == 1; }
                }
            return best < 1.6 ? digit : -1;
        }

        static string Ean(List<int> runs)
        {
            for (int s = 0; s + 59 <= runs.Count; s++)
            {
                if (runs[s] <= 0) continue;
                if (s > 0 && -runs[s - 1] < (runs[s] + runs[s + 2]) * 2) continue;
                int guard = runs[s] + -runs[s + 1] + runs[s + 2];
                double m = guard / 3.0;
                if (Math.Abs(runs[s] - m) > m * 0.6 || Math.Abs(-runs[s + 1] - m) > m * 0.6 || Math.Abs(runs[s + 2] - m) > m * 0.6) continue;
                StringBuilder digits = new StringBuilder(), parity = new StringBuilder();
                int at = s + 3;
                bool ok = true;
                for (int i = 0; i < 6 && ok; i++)
                {
                    int[] four = { -runs[at], runs[at + 1], -runs[at + 2], runs[at + 3] };
                    bool g;
                    int d = Digit(four, EanL, out g);
                    if (d < 0) ok = false;
                    digits.Append((char)('0' + d));
                    parity.Append(g ? 'G' : 'L');
                    at += 4;
                }
                if (!ok) continue;
                at += 5;
                for (int i = 0; i < 6 && ok; i++)
                {
                    if (at + 3 >= runs.Count) { ok = false; break; }
                    int[] four = { runs[at], -runs[at + 1], runs[at + 2], -runs[at + 3] };
                    bool g;
                    int d = Digit(four, EanL, out g);
                    if (d < 0 || g) ok = false;
                    digits.Append((char)('0' + d));
                    at += 4;
                }
                if (!ok) continue;
                int first = Array.IndexOf(EanFirst, parity.ToString());
                if (first < 0) continue;
                string code = (char)('0' + first) + digits.ToString();
                if (Codes.EanCheck(code.Substring(0, 12)) == code.Substring(12)) return code;
            }
            return null;
        }

        static string C128(List<int> runs)
        {
            for (int s = 0; s + 6 * 3 + 7 <= runs.Count; s++)
            {
                if (runs[s] <= 0) continue;
                if (s > 0 && -runs[s - 1] < runs[s] * 3) continue;
                List<int> codes = new List<int>();
                int at = s;
                bool stop = false;
                while (at + 6 <= runs.Count)
                {
                    int[] six = new int[6];
                    int total = 0;
                    for (int k = 0; k < 6; k++) { six[k] = Math.Abs(runs[at + k]); total += six[k]; }
                    int best = -1;
                    double be = double.MaxValue;
                    for (int c = 0; c < 106; c++)
                    {
                        string p = PatternOf(c);
                        double err = 0;
                        for (int k = 0; k < 6; k++) err += Math.Abs(six[k] * 11.0 / total - (p[k] - '0'));
                        if (err < be) { be = err; best = c; }
                    }
                    if (at + 7 <= runs.Count && codes.Count > 1)
                    {
                        int st = 0;
                        for (int k = 0; k < 7; k++) st += Math.Abs(runs[at + k]);
                        string sp = "2331112";
                        double err = 0;
                        for (int k = 0; k < 7; k++) err += Math.Abs(Math.Abs(runs[at + k]) * 13.0 / st - (sp[k] - '0'));
                        if (err < 1.5 && err < be) { stop = true; break; }
                    }
                    if (be > 1.5) break;
                    codes.Add(best);
                    at += 6;
                }
                if (!stop || codes.Count < 3 || codes[0] < 103 || codes[0] > 105) continue;
                int sum = codes[0];
                for (int k = 1; k < codes.Count - 1; k++) sum += codes[k] * k;
                if (sum % 103 != codes[codes.Count - 1]) continue;
                StringBuilder sb = new StringBuilder();
                char set = codes[0] == 103 ? 'A' : codes[0] == 104 ? 'B' : 'C';
                for (int k = 1; k < codes.Count - 1; k++)
                {
                    int c = codes[k];
                    if (set == 'C')
                    {
                        if (c < 100) sb.Append(c.ToString("00", CultureInfo.InvariantCulture));
                        else if (c == 100) set = 'B';
                        else if (c == 101) set = 'A';
                        continue;
                    }
                    if (c == 99) { set = 'C'; continue; }
                    if (c == 100) { set = 'B'; continue; }
                    if (c == 101) { set = 'A'; continue; }
                    if (c >= 96) continue;
                    if (set == 'B') sb.Append((char)(c + 32));
                    else sb.Append((char)(c < 64 ? c + 32 : c - 64));
                }
                return sb.ToString();
            }
            return null;
        }

        static string PatternOf(int c) { return Codes.Code128Patterns[c]; }
    }
}
