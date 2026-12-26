using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    sealed class Grade
    {
        public bool Auto;
        public double Light, Contrast, Colour, Warmth, Tint;
        int[] red, green, blue;

        static double Num(object v)
        {
            if (v is double) return (double)v;
            if (v is long) return (long)v;
            if (v is int) return (int)v;
            double d;
            string s = Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
            bool percent = s.EndsWith("%", StringComparison.Ordinal);
            if (!double.TryParse(s.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return 0;
            return percent ? d / 100 : d;
        }

        static double Within(double v) { return Math.Max(-1, Math.Min(1, Math.Abs(v) > 1.5 ? v / 100 : v)); }

        public static Grade Read(object v)
        {
            if (v == null || v is bool && !(bool)v) return null;
            Dictionary<string, object> d = v as Dictionary<string, object>;
            Grade g = new Grade();
            if (d == null)
            {
                string s = Convert.ToString(v, CultureInfo.InvariantCulture).ToLowerInvariant();
                if (s.TrimStart().StartsWith("{", StringComparison.Ordinal)) return Read(Json.TryParse(s));
                if (Regex.IsMatch(s, "^(none|no|off|as it is|original)?$")) return null;
                g.Auto = true;
                if (Regex.IsMatch(s, "warm")) g.Warmth = 0.18;
                if (Regex.IsMatch(s, "cool|cold")) g.Warmth = -0.18;
                if (Regex.IsMatch(s, "black|mono|grey|gray")) g.Colour = -1;
                if (Regex.IsMatch(s, "soft|calm|muted|faded")) { g.Contrast = -0.12; g.Colour = -0.18; }
                if (Regex.IsMatch(s, "strong|punch|vivid|bold")) { g.Contrast = 0.2; g.Colour = 0.15; }
                return g;
            }
            foreach (KeyValuePair<string, object> kv in d)
            {
                string k = kv.Key.ToLowerInvariant();
                if (k == "auto") g.Auto = kv.Value is bool ? (bool)kv.Value : Num(kv.Value) > 0;
                else if (Regex.IsMatch(k, "^(light|exposure|brightness)$")) g.Light = Within(Num(kv.Value));
                else if (k == "contrast") g.Contrast = Within(Num(kv.Value));
                else if (Regex.IsMatch(k, "^(colou?r|saturation|vibrance)$")) g.Colour = Within(Num(kv.Value));
                else if (Regex.IsMatch(k, "^(warmth|temperature|warm)$")) g.Warmth = Within(Num(kv.Value));
                else if (k == "tint") g.Tint = Within(Num(kv.Value));
            }
            return g.Auto || Math.Abs(g.Light) + Math.Abs(g.Contrast) + Math.Abs(g.Colour) + Math.Abs(g.Warmth) + Math.Abs(g.Tint) > 0.004 ? g : null;
        }

        public Grade Copy() { return new Grade { Auto = Auto, Light = Light, Contrast = Contrast, Colour = Colour, Warmth = Warmth, Tint = Tint }; }

        static double Lin(double c) { return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        static double Gam(double c) { return c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055; }

        public string Sign { get { return Light.ToString("0.###", CultureInfo.InvariantCulture) + "/" + Contrast.ToString("0.###", CultureInfo.InvariantCulture) + "/" + Warmth.ToString("0.###", CultureInfo.InvariantCulture) + "/" + Tint.ToString("0.###", CultureInfo.InvariantCulture); } }

        public double[] Found
        {
            get { return new[] { Light, Contrast, Warmth, Tint }; }
            set { Light = value[0]; Contrast = value[1]; Warmth = value[2]; Tint = value.Length > 3 ? value[3] : 0; Auto = false; red = null; }
        }

        public void Measure(Bitmap up)
        {
            int[] bins = new int[256];
            double r = 0, b = 0, g = 0;
            int n = 0, even = 0;
            using (Bitmap s = new Bitmap(up, 160, Math.Max(1, 160 * up.Height / up.Width)))
                for (int y = 0; y < s.Height; y++)
                    for (int x = 0; x < s.Width; x++)
                    {
                        Color c = s.GetPixel(x, y);
                        int l = (c.R * 54 + c.G * 183 + c.B * 19) >> 8, most = Math.Max(c.R, Math.Max(c.G, c.B)), least = Math.Min(c.R, Math.Min(c.G, c.B));
                        bins[l]++;
                        n++;
                        if (l > 40 && l < 230 && most - least < 56) { r += c.R; g += c.G; b += c.B; even++; }
                    }
            Func<double, double> at = delegate(double q) { int sum = 0; for (int i = 0; i < 256; i++) { sum += bins[i]; if (sum >= n * q) return i / 255.0; } return 1; };
            double lo = at(0.01), mid = at(0.5), hi = at(0.99);
            double stops = Math.Log(Math.Max(0.02, Lin(0.44)) / Math.Max(0.004, Lin(mid))) / Math.Log(2) * 0.45;
            if (stops > 0) stops = Math.Min(hi > 0.97 ? stops * 0.5 : stops, Math.Max(0, Math.Log(Lin(0.93) / Math.Max(0.004, Lin(at(0.92)))) / Math.Log(2)));
            Light = Within(Light + Math.Max(-0.4, Math.Min(0.75, stops)) / 1.6);
            Contrast = Within(Contrast + Math.Max(0, Math.Min(0.35, (0.82 - (hi - lo)) * 0.8)));
            if (even > n * 0.08)
            {
                double cast = Math.Log(Math.Max(1, r) / Math.Max(1, b));
                Warmth = Within(Warmth + Math.Max(-0.3, Math.Min(0.3, -(cast - 0.04) * 0.9)));
                double off = Off(r / even, g / even, b / even);
                if (Math.Abs(off) > 0.006) Tint = Within(Tint - Math.Max(-0.7, Math.Min(0.7, off * 0.7 / 0.023)));
            }
            Auto = false;
            red = null;
        }

        static double Off(double r, double g, double b)
        {
            r = Lin(r / 255); g = Lin(g / 255); b = Lin(b / 255);
            double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0), m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0), s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
            double x = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s, y = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;
            return x - (y > 0 ? 0.45 : 0.3) * y;
        }

        void Build()
        {
            int[] r = new int[256], g = new int[256], b = new int[256];
            double gain = Math.Pow(2, Light * 1.6), k = 1 + Math.Max(0, Contrast) * 3.2, p = 0.42;
            double wr = 1 + 0.16 * Warmth, wb = 1 - 0.2 * Warmth, wg = 1 - 0.012 * Math.Abs(Warmth);
            wr *= 1 + 0.05 * Tint; wb *= 1 + 0.05 * Tint; wg *= 1 - 0.1 * Tint;
            double even = 0.2126 * wr + 0.7152 * wg + 0.0722 * wb;
            wr /= even; wg /= even; wb /= even;
            double lowEnd = 1 / (1 + Math.Exp(k * p * 1.6)), top = 1 / (1 + Math.Exp(-k * (1 - p) * 1.6));
            for (int i = 0; i < 256; i++)
                for (int c = 0; c < 3; c++)
                {
                    double v = Lin(i / 255.0) * gain * (c == 0 ? wr : c == 1 ? wg : wb);
                    if (v > 0.72) v = 0.72 + 0.28 * (1 - Math.Exp(-(v - 0.72) / 0.28)) / (1 - Math.Exp(-(Math.Max(1.02, gain * 1.1) - 0.72) / 0.28));
                    v = Gam(Math.Max(0, Math.Min(1, v)));
                    if (Contrast > 0) { double s = (1 / (1 + Math.Exp(-k * (v - p) * 1.6)) - lowEnd) / (top - lowEnd); v = v + (s - v) * Math.Min(1, Contrast * 1.6); }
                    else if (Contrast < 0) v = p + (v - p) * (1 + Contrast * 0.6) + 0.02 * -Contrast;
                    int o = (int)Math.Round(Math.Max(0, Math.Min(1, v)) * 255);
                    if (c == 0) r[i] = o; else if (c == 1) g[i] = o; else b[i] = o;
                }
            red = r; green = g; blue = b;
        }

        public void Apply(Bitmap f) { Apply(f, f); }

        public void Apply(Bitmap f, Bitmap to)
        {
            if (red == null) Build();
            int w = f.Width, h = f.Height, sat = (int)Math.Round((1 + Colour) * 256);
            Rectangle all = new Rectangle(0, 0, w, h);
            BitmapData a = f.LockBits(all, f == to ? ImageLockMode.ReadWrite : ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb), b = f == to ? a : to.LockBits(all, ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                int parts = Math.Max(1, Math.Min(8, Environment.ProcessorCount)), left = parts;
                IntPtr from = a.Scan0, into = b.Scan0;
                int sa = a.Stride, sb = b.Stride;
                int[] r = red, g = green, bl = blue;
                using (ManualResetEvent done = new ManualResetEvent(false))
                {
                    for (int q = 0; q < parts; q++)
                    {
                        int y0 = h * q / parts, y1 = h * (q + 1) / parts;
                        WaitCallback work = delegate
                        {
                            byte[] line = new byte[w * 4];
                            for (int y = y0; y < y1; y++)
                            {
                                Marshal.Copy(new IntPtr(from.ToInt64() + (long)y * sa), line, 0, line.Length);
                                for (int i = 0; i < line.Length; i += 4)
                                {
                                    int R = r[line[i + 2]], G = g[line[i + 1]], B = bl[line[i]];
                                    if (sat != 256)
                                    {
                                        int l = (R * 54 + G * 183 + B * 19) >> 8, s = sat;
                                        if (sat > 256) { int most = Math.Max(R, Math.Max(G, B)), least = Math.Min(R, Math.Min(G, B)); s = 256 + (sat - 256) * (320 - Math.Min(255, most - least)) / 320; }
                                        R = l + ((R - l) * s >> 8); G = l + ((G - l) * s >> 8); B = l + ((B - l) * s >> 8);
                                        if (((R | G | B) & ~255) != 0) { R = R < 0 ? 0 : R > 255 ? 255 : R; G = G < 0 ? 0 : G > 255 ? 255 : G; B = B < 0 ? 0 : B > 255 ? 255 : B; }
                                    }
                                    line[i] = (byte)B; line[i + 1] = (byte)G; line[i + 2] = (byte)R; line[i + 3] = 255;
                                }
                                Marshal.Copy(line, 0, new IntPtr(into.ToInt64() + (long)y * sb), line.Length);
                            }
                            if (Interlocked.Decrement(ref left) == 0) done.Set();
                        };
                        if (q == parts - 1) work(null); else ThreadPool.QueueUserWorkItem(work);
                    }
                    done.WaitOne();
                }
            }
            finally { f.UnlockBits(a); if (f != to) to.UnlockBits(b); }
        }
    }
}
