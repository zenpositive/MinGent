using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace MinGent
{
    sealed class Scaler
    {
        const long Even = 1L | 1L << 21 | 1L << 42, Trim = 2047L * Even;
        long[] mid = new long[0];
        int[] whole = new int[0];

        sealed class Taps
        {
            public int Count, Low, High;
            public int[] First, Weight;
        }

        static double Curve(double x, bool soft)
        {
            x = Math.Abs(x);
            if (soft) return x < 1 ? 1 - x : 0;
            return x < 1 ? (1.5 * x - 2.5) * x * x + 1 : x < 2 ? ((-0.5 * x + 2.5) * x - 4) * x + 2 : 0;
        }

        static Taps Kernel(double from, double span, double at, double wide, int first, int end, int unit)
        {
            double step = span / wide, s = Math.Max(1, step);
            bool soft = step >= 1.3;
            double reach = (soft ? 1 : 2) * s;
            int n = Math.Max(2, (int)Math.Ceiling(reach * 2 - 1e-6));
            Taps t = new Taps { Count = n, First = new int[end - first], Weight = new int[(end - first) * n], Low = int.MaxValue, High = int.MinValue };
            double[] w = new double[n];
            for (int i = first; i < end; i++)
            {
                double u = from + (i + 0.5 - at) * step - 0.5;
                int a = (int)Math.Ceiling(u - reach + 1e-9);
                double sum = 0;
                for (int k = 0; k < n; k++) sum += w[k] = Curve((a + k - u) / s, soft);
                int left = unit, big = 0;
                for (int k = 0; k < n; k++)
                {
                    int v = (int)Math.Round(w[k] / sum * unit);
                    t.Weight[(i - first) * n + k] = v;
                    left -= v;
                    if (w[k] > w[big]) big = k;
                }
                t.Weight[(i - first) * n + big] += left;
                t.First[i - first] = a;
                if (a < t.Low) t.Low = a;
                if (a + n > t.High) t.High = a + n;
            }
            return t;
        }

        internal static void Share(int count, Action<int, int> work)
        {
            int parts = Math.Max(1, Math.Min(Math.Min(8, Environment.ProcessorCount), count / 16)), left = parts;
            if (parts == 1) { work(0, count); return; }
            Exception bad = null;
            using (ManualResetEvent done = new ManualResetEvent(false))
            {
                for (int q = 0; q < parts; q++)
                {
                    int a = (int)((long)count * q / parts), b = (int)((long)count * (q + 1) / parts);
                    WaitCallback one = delegate
                    {
                        try { work(a, b); }
                        catch (Exception e) { bad = e; }
                        finally { if (Interlocked.Decrement(ref left) == 0) done.Set(); }
                    };
                    if (q == parts - 1) one(null); else ThreadPool.QueueUserWorkItem(one);
                }
                done.WaitOne();
            }
            if (bad != null) throw bad;
        }

        static bool Whole(float v) { return Math.Abs(v - Math.Round(v)) < 0.01; }

        void Same(Bitmap src, int rotation, int uw, int uh, Bitmap canvas, Rectangle clip, int dx, int dy)
        {
            Rectangle seen = Rectangle.Intersect(clip, new Rectangle(-dx, -dy, uw, uh));
            if (seen.Width <= 0 || seen.Height <= 0) return;
            int sw = src.Width, sh = src.Height;
            BitmapData sd = src.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            BitmapData dd = canvas.LockBits(new Rectangle(0, 0, canvas.Width, canvas.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
            try
            {
                long from = sd.Scan0.ToInt64(), into = dd.Scan0.ToInt64() + (long)seen.Top * dd.Stride + seen.Left * 4;
                int ss = sd.Stride, ds = dd.Stride, u0 = seen.Left + dx, v0 = seen.Top + dy, w = seen.Width, h = seen.Height;
                if (rotation == 0)
                {
                    IntPtr row = new IntPtr(w * 4);
                    for (int y = 0; y < h; y++) Mf.Copy(new IntPtr(into + (long)y * ds), new IntPtr(from + (long)(y + v0) * ss + u0 * 4), row);
                    return;
                }
                if (whole.Length < sw * sh) whole = new int[sw * sh];
                int[] all = whole;
                Share(sh, delegate(int a, int b) { for (int y = a; y < b; y++) Marshal.Copy(new IntPtr(from + (long)y * ss), all, y * sw, sw); });
                Share(h, delegate(int a, int b)
                {
                    int[] line = new int[w];
                    for (int y = a; y < b; y++)
                    {
                        int v = y + v0, at = rotation == 90 ? u0 * sw + sw - 1 - v : rotation == 270 ? (sh - 1 - u0) * sw + v : (sh - 1 - v) * sw + sw - 1 - u0, step = rotation == 90 ? sw : rotation == 270 ? -sw : -1;
                        for (int x = 0; x < w; x++, at += step) line[x] = all[at];
                        Marshal.Copy(line, 0, new IntPtr(into + (long)y * ds), w);
                    }
                });
            }
            finally { src.UnlockBits(sd); canvas.UnlockBits(dd); }
        }

        public void Put(Bitmap src, int rotation, RectangleF part, Bitmap canvas, RectangleF to, Rectangle clip, double alpha)
        {
            int sw = src.Width, sh = src.Height;
            bool turn = rotation == 90 || rotation == 270;
            int uw = turn ? sh : sw, uh = turn ? sw : sh;
            clip.Intersect(new Rectangle(0, 0, canvas.Width, canvas.Height));
            clip.Intersect(Rectangle.FromLTRB((int)Math.Floor(to.Left + 0.5), (int)Math.Floor(to.Top + 0.5), (int)Math.Floor(to.Right + 0.5), (int)Math.Floor(to.Bottom + 0.5)));
            if (clip.Width <= 0 || clip.Height <= 0 || alpha <= 0.002) return;
            if (alpha >= 0.998 && Math.Abs(part.Width - to.Width) < 0.01 && Math.Abs(part.Height - to.Height) < 0.01 && Whole(part.X - to.X) && Whole(part.Y - to.Y))
            {
                Same(src, rotation, uw, uh, canvas, clip, (int)Math.Round(part.X - to.X), (int)Math.Round(part.Y - to.Y));
                return;
            }
            Taps h = Kernel(part.X, part.Width, to.X, to.Width, clip.Left, clip.Right, 4096), v = Kernel(part.Y, part.Height, to.Y, to.Height, clip.Top, clip.Bottom, 1024);
            int low = Math.Max(0, Math.Min(uh - 1, v.Low)), high = Math.Max(low + 1, Math.Min(uh, v.High)), w = clip.Width, rows = high - low;
            if (mid.Length < rows * w) mid = new long[rows * w];
            long[] m = mid;
            BitmapData sd = src.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                long scan = sd.Scan0.ToInt64();
                int stride = sd.Stride;
                int[] all = null;
                if (rotation != 0)
                {
                    if (whole.Length < sw * sh) whole = new int[sw * sh];
                    all = whole;
                    int[] into = all;
                    Share(sh, delegate(int a, int b) { for (int y = a; y < b; y++) Marshal.Copy(new IntPtr(scan + (long)y * stride), into, y * sw, sw); });
                }
                Share(rows, delegate(int a, int b)
                {
                    int pad = h.Low < 0 ? -h.Low : 0, len = Math.Max(uw, h.High) + pad, n = h.Count, need0 = Math.Max(0, h.Low), need1 = Math.Min(uw, h.High);
                    int[] first = h.First, weight = h.Weight, plain = rotation == 0 ? new int[need1 - need0] : null;
                    long[] line = new long[len];
                    const long Lift = (96L * 4096 + 512) * Even;
                    for (int r = a; r < b; r++)
                    {
                        int y = r + low, at = need0, step = 1;
                        int[] take = all;
                        if (rotation == 0) { Marshal.Copy(new IntPtr(scan + (long)y * stride + need0 * 4), plain, 0, plain.Length); take = plain; at = 0; }
                        else if (rotation == 90) { at = need0 * sw + sw - 1 - y; step = sw; }
                        else if (rotation == 270) { at = (sh - 1 - need0) * sw + y; step = -sw; }
                        else { at = (sh - 1 - y) * sw + sw - 1 - need0; step = -1; }
                        for (int u = pad + need0; u < pad + need1; u++, at += step) { ulong p = (uint)take[at]; line[u] = (long)(p & 255 | (p >> 8 & 255) << 21 | (p >> 16 & 255) << 42); }
                        for (int u = 0; u < pad; u++) line[u] = line[pad];
                        for (int u = pad + uw; u < len; u++) line[u] = line[pad + uw - 1];
                        int o = r * w;
                        if (n == 4)
                            for (int x = 0, q = 0; x < w; x++, q += 4)
                            {
                                int k = first[x] + pad;
                                m[o + x] = line[k] * weight[q] + line[k + 1] * weight[q + 1] + line[k + 2] * weight[q + 2] + line[k + 3] * weight[q + 3] + Lift >> 10 & Trim;
                            }
                        else
                            for (int x = 0, q = 0; x < w; x++, q += n)
                            {
                                long s = Lift;
                                for (int k = first[x] + pad, t = 0; t < n; t++) s += line[k + t] * weight[q + t];
                                m[o + x] = s >> 10 & Trim;
                            }
                    }
                });
            }
            finally { src.UnlockBits(sd); }
            Rectangle full = new Rectangle(0, 0, canvas.Width, canvas.Height);
            BitmapData dd = canvas.LockBits(full, alpha < 0.998 || clip != full ? ImageLockMode.ReadWrite : ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                int stride = dd.Stride;
                long scan = dd.Scan0.ToInt64() + (long)clip.Top * stride + clip.Left * 4;
                int mix = alpha < 0.998 ? (int)Math.Round(alpha * 256) : 256;
                Share(clip.Height, delegate(int a, int b)
                {
                    int n = v.Count;
                    int[] line = new int[w], rowsAt = new int[n], c = new int[n];
                    const long Half = 2048 * Even;
                    for (int y = a; y < b; y++)
                    {
                        IntPtr row = new IntPtr(scan + (long)y * stride);
                        for (int k = 0; k < n; k++) { rowsAt[k] = (Math.Max(low, Math.Min(high - 1, v.First[y] + k)) - low) * w; c[k] = v.Weight[y * n + k]; }
                        if (mix < 256) Marshal.Copy(row, line, 0, w);
                        int o0 = rowsAt[0], o1 = rowsAt[1], o2 = n == 4 ? rowsAt[2] : 0, o3 = n == 4 ? rowsAt[3] : 0;
                        long c0 = c[0], c1 = c[1], c2 = n == 4 ? c[2] : 0, c3 = n == 4 ? c[3] : 0;
                        for (int x = 0; x < w; x++)
                        {
                            long s = Half;
                            if (n == 4) s += m[o0 + x] * c0 + m[o1 + x] * c1 + m[o2 + x] * c2 + m[o3 + x] * c3;
                            else for (int k = 0; k < n; k++) s += m[rowsAt[k] + x] * c[k];
                            int cb = (int)(s >> 12 & 511) - 96, cg = (int)(s >> 33 & 511) - 96, cr = (int)(s >> 54 & 511) - 96;
                            if (((cb | cg | cr) & ~255) != 0) { cb = cb < 0 ? 0 : cb > 255 ? 255 : cb; cg = cg < 0 ? 0 : cg > 255 ? 255 : cg; cr = cr < 0 ? 0 : cr > 255 ? 255 : cr; }
                            if (mix < 256) { int p = line[x]; cb = ((p & 255) * (256 - mix) + cb * mix) >> 8; cg = ((p >> 8 & 255) * (256 - mix) + cg * mix) >> 8; cr = ((p >> 16 & 255) * (256 - mix) + cr * mix) >> 8; }
                            line[x] = cb | cg << 8 | cr << 16 | -16777216;
                        }
                        Marshal.Copy(line, 0, row, w);
                    }
                });
            }
            finally { canvas.UnlockBits(dd); }
        }
    }
}
