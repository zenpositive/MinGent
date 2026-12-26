using System;
using System.Collections.Generic;
using System.Globalization;

namespace MinGent.Workspace
{
    sealed class Develop
    {
        public double Exposure, Contrast, Highlights, Shadows, Whites, Blacks, Clarity, Texture, Haze, Warm, Tint, Vibrance, Saturation, Vignette, Grain;
        public bool Grey;
        public float[] Gains, Floor, Ceiling;
        public readonly double[] Hue = new double[8], Sat = new double[8], Lum = new double[8];

        public static readonly string[] Colours = { "red", "orange", "yellow", "green", "aqua", "blue", "purple", "magenta" };
        static readonly double[] Middle = { 29, 58, 105, 142, 195, 258, 305, 350 };

        const double Mid = 0.18;

        static double Within(double v) { return Math.Max(-1, Math.Min(1, v / 100)); }

        public static bool Knows(string name)
        {
            switch (name)
            {
                case "exposure": case "contrast": case "highlights": case "shadows": case "whites": case "blacks": case "clarity": case "texture": case "dehaze": case "haze":
                case "temperature": case "warmth": case "tint": case "vibrance": case "saturation": case "vignette": case "grain": case "levels": return true;
            }
            return Array.IndexOf(Colours, name) >= 0;
        }

        public string Set(string name, string[] w)
        {
            double v = 0;
            int colour = Array.IndexOf(Colours, name);
            if (colour >= 0)
            {
                for (int i = 1; i + 1 < w.Length; i += 2)
                {
                    if (!double.TryParse(w[i + 1].TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return "a number was expected after " + w[i];
                    string k = w[i].ToLowerInvariant();
                    if (k.StartsWith("hue", StringComparison.Ordinal)) Hue[colour] += Within(v);
                    else if (k.StartsWith("sat", StringComparison.Ordinal)) Sat[colour] += Within(v);
                    else if (k.StartsWith("lum", StringComparison.Ordinal) || k.StartsWith("light", StringComparison.Ordinal) || k.StartsWith("bright", StringComparison.Ordinal)) Lum[colour] += Within(v);
                    else return "use: " + name + " hue|saturation|light NUMBER";
                }
                return w.Length < 3 ? "use: " + name + " hue|saturation|light NUMBER" : null;
            }
            if (w.Length < 2 || !double.TryParse(name == "temperature" || name == "warmth" ? w[1].TrimEnd('%', 'K', 'k') : w[1].TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return "a number was expected";
            switch (name)
            {
                case "levels":
                    {
                        double top;
                        if (w.Length < 3 || !double.TryParse(w[2].TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out top) || top - v < 5) return "use: levels BLACK WHITE, both 0 to 100";
                        float lo = (float)Photo.Lin(Math.Max(0, v) / 100), hi = (float)Photo.Lin(top / 100);
                        Floor = new[] { lo, lo, lo };
                        Ceiling = new[] { hi, hi, hi };
                        break;
                    }
                case "exposure": Exposure += Math.Max(-5, Math.Min(5, v)); break;
                case "contrast": Contrast += Within(v); break;
                case "highlights": Highlights += Within(v); break;
                case "shadows": Shadows += Within(v); break;
                case "whites": Whites += Within(v); break;
                case "blacks": Blacks += Within(v); break;
                case "clarity": Clarity += Within(v); break;
                case "texture": Texture += Within(v); break;
                case "dehaze": Haze += Within(v); break;
                case "haze": Haze -= Within(v); break;
                case "temperature": case "warmth":
                    Warm += Math.Abs(v) > 1000 ? Math.Max(-1.5, Math.Min(1.5, (1e6 / 6500 - 1e6 / v) / -100)) : Within(v);
                    break;
                case "tint": Tint += Within(v); break;
                case "vibrance": Vibrance += Within(v); break;
                case "saturation": Saturation += Within(v); break;
                case "vignette": Vignette += Within(v); break;
                case "grain": Grain += Math.Abs(Within(v)); break;
            }
            return null;
        }

        static double[] Locus(double mired)
        {
            double t = 1e6 / Math.Max(40, Math.Min(500, mired)), x = t <= 4000 ? -0.2661239e9 / (t * t * t) - 0.2343589e6 / (t * t) + 0.8776956e3 / t + 0.179910 : -3.0258469e9 / (t * t * t) + 2.1070379e6 / (t * t) + 0.2226347e3 / t + 0.240390;
            double y = t <= 2222 ? -1.1063814 * x * x * x - 1.34811020 * x * x + 2.18555832 * x - 0.20219683 : t <= 4000 ? -0.9549476 * x * x * x - 1.37418593 * x * x + 2.09137015 * x - 0.16748867 : 3.0817580 * x * x * x - 5.87338670 * x * x + 3.75112997 * x - 0.37001483;
            return new[] { x / y, 1, (1 - x - y) / y };
        }

        static readonly double[] ToXyz = { 0.4124564, 0.3575761, 0.1804375, 0.2126729, 0.7151522, 0.0721750, 0.0193339, 0.1191920, 0.9503041 };
        static readonly double[] FromXyz = { 3.2404542, -1.5371385, -0.4985314, -0.9692660, 1.8760108, 0.0415560, 0.0556434, -0.2040259, 1.0572252 };
        static readonly double[] Cone = { 0.8951, 0.2664, -0.1614, -0.7502, 1.7135, 0.0367, 0.0389, -0.0685, 1.0296 };
        static readonly double[] Back = { 0.9869929, -0.1470543, 0.1599627, 0.4323053, 0.5183603, 0.0492912, -0.0085287, 0.0400428, 0.9684867 };

        static double[] Times(double[] a, double[] b)
        {
            double[] r = new double[9];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) for (int k = 0; k < 3; k++) r[i * 3 + j] += a[i * 3 + k] * b[k * 3 + j];
            return r;
        }

        static double[] On(double[] m, double[] v) { return new[] { m[0] * v[0] + m[1] * v[1] + m[2] * v[2], m[3] * v[0] + m[4] * v[1] + m[5] * v[2], m[6] * v[0] + m[7] * v[1] + m[8] * v[2] }; }

        float[] White()
        {
            double[] m = { 1, 0, 0, 0, 1, 0, 0, 0, 1 };
            if (Warm != 0)
            {
                double[] a = On(Cone, Locus(153.8)), b = On(Cone, Locus(153.8 + 95 * Warm));
                double[] d = { b[0] / a[0], 0, 0, 0, b[1] / a[1], 0, 0, 0, b[2] / a[2] };
                m = Times(FromXyz, Times(Back, Times(d, Times(Cone, ToXyz))));
            }
            double g = Math.Pow(2, -0.32 * Tint), rb = Math.Pow(2, 0.09 * Tint);
            double[] own = { (Gains != null ? Gains[0] : 1) * rb, (Gains != null ? Gains[1] : 1) * g, (Gains != null ? Gains[2] : 1) * rb };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) m[i * 3 + j] *= own[i];
            double[] grey = On(m, new double[] { 1, 1, 1 });
            double y = 0.2126 * grey[0] + 0.7152 * grey[1] + 0.0722 * grey[2], e = Math.Pow(2, Exposure) / y;
            return Array.ConvertAll(m, delegate(double v) { return (float)(v * e); });
        }

        static float Smooth(float a, float b, float x)
        {
            float t = (x - a) / (b - a);
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            return t * t * (3 - 2 * t);
        }

        const float Log2 = 1.4426950408889634f;

        static float Stops(float y) { return (float)Math.Log(Math.Max(y, 1e-5f) / Mid) * Log2; }

        bool Toned { get { return Highlights != 0 || Shadows != 0 || Whites != 0 || Blacks != 0 || Clarity != 0 || Texture != 0 || Contrast != 0; } }
        bool Painted { get { if (Vibrance != 0 || Saturation != 0 || Grey) return true; for (int i = 0; i < 8; i++) if (Hue[i] != 0 || Sat[i] != 0 || Lum[i] != 0) return true; return false; } }
        public bool Any { get { return Floor != null || Toned || Painted || Exposure != 0 || Warm != 0 || Tint != 0 || Gains != null || Haze != 0 || Vignette != 0 || Grain != 0; } }

        public Photo Run(Photo p)
        {
            Photo r = p.Copy();
            int w = r.W, h = r.H;
            if (Floor != null)
            {
                float[][] q = { r.R, r.G, r.B };
                Photo.Rows(h, delegate(int y0, int y1) { for (int c = 0; c < 3; c++) { float lo = Floor[c], k = 1 / Math.Max(0.004f, Ceiling[c] - lo); float[] v = q[c]; for (int i = y0 * w; i < y1 * w; i++) v[i] = Math.Max(0, (v[i] - lo) * k); } });
            }
            if (Exposure != 0 || Warm != 0 || Tint != 0 || Gains != null)
            {
                float[] m = White();
                Photo.Rows(h, delegate(int y0, int y1)
                {
                    for (int i = y0 * w; i < y1 * w; i++)
                    {
                        float a = r.R[i], b = r.G[i], c = r.B[i], u = Math.Max(0, m[0] * a + m[1] * b + m[2] * c), v = Math.Max(0, m[3] * a + m[4] * b + m[5] * c), z = Math.Max(0, m[6] * a + m[7] * b + m[8] * c), burnt = Smooth(0.86f, 0.985f, Math.Min(a, Math.Min(b, c)));
                        if (burnt > 0) { float y = 0.2126f * u + 0.7152f * v + 0.0722f * z, q = y / (0.2126f * a + 0.7152f * b + 0.0722f * c); u += (a * q - u) * burnt; v += (b * q - v) * burnt; z += (c * q - z) * burnt; }
                        r.R[i] = u;
                        r.G[i] = v;
                        r.B[i] = z;
                    }
                });
            }
            if (Haze != 0) Clear(r, Haze);
            if (Toned) Tone(r);
            if (Vignette != 0) Edge(r);
            Shoulder(r);
            if (Painted) Paint(r);
            if (Grain != 0) Speckle(r);
            return r;
        }

        void Tone(Photo r)
        {
            int w = r.W, h = r.H, side = Math.Max(w, h);
            float[] y = r.Light(), l = new float[w * h];
            Photo.Rows(h, delegate(int y0, int y1) { for (int i = y0 * w; i < y1 * w; i++) l[i] = Stops(y[i]); });
            float[] wide = Plane.Follow(l, l, w, h, Math.Max(6, side / 38), 0.22), near = null;
            if (Clarity != 0 || Texture != 0) near = Plane.Follow(l, l, w, h, Math.Max(2, side / 420), 0.05);
            float sh = (float)(Shadows > 0 ? 1.7 * Shadows : 1.4 * Shadows), hi = (float)(Highlights < 0 ? 1.35 * Highlights : 0.8 * Highlights), wh = (float)(0.6 * Whites), bl = (float)(1.5 * Blacks);
            float mid = (float)(0.95 * Clarity), fine = (float)(1.3 * Texture), k = (float)(0.5 * Contrast);
            float[] curve = new float[4098];
            for (int i = 0; i < curve.Length; i++) { double q = i / 4096.0, t = Photo.Gam(q * q); t += k * 4 * (t - 0.46) * t * (1 - t); curve[i] = (float)Photo.Lin(Math.Max(0, Math.Min(1, t))); }
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int i = y0 * w; i < y1 * w; i++)
                {
                    float b = wide[i], f = b;
                    if (sh != 0) f += sh * (1 - Smooth(-3.6f, 0.3f, b)) * Smooth(-9.5f, -5.5f, b);
                    if (hi != 0) f += hi * Smooth(-0.6f, 1.7f, b) * (hi < 0 ? 1 - 0.8f * Smooth(1.75f, 2.45f, b) : 1);
                    if (wh != 0) f += wh * Smooth(0.6f, 2.47f, b);
                    if (bl != 0) f += bl * (1 - Smooth(-6.8f, -2.2f, b));
                    float d = l[i] - b;
                    if (near != null)
                    {
                        float m = near[i] - b, s = l[i] - near[i], calm = Smooth(-7.5f, -4f, b);
                        m *= 1 + mid * calm * (1 - 0.35f * Smooth(1.2f, 2.5f, b)) / (1 + Math.Abs(m) * 0.35f);
                        s *= 1 + (fine + 0.25f * mid) * calm;
                        d = m + s;
                    }
                    float n = (float)Math.Exp((f + d) / Log2) * (float)Mid;
                    if (k != 0 && n < 1) { float q = (float)Math.Sqrt(n) * 4096; int j = (int)q; n = curve[j] + (curve[j + 1] - curve[j]) * (q - j); }
                    float g = n / Math.Max(y[i], 1e-5f);
                    if (y[i] < 2e-4f) g = 1 + (g - 1) * y[i] / 2e-4f;
                    r.R[i] *= g; r.G[i] *= g; r.B[i] *= g;
                }
            });
        }

        static void Shoulder(Photo r)
        {
            int w = r.W, n = r.W * r.H, step = Math.Max(1, n / 200000);
            List<float> top = new List<float>();
            for (int i = 0; i < n; i += step) { float m = Math.Max(r.R[i], Math.Max(r.G[i], r.B[i])); if (m > 1) top.Add(m); }
            if (top.Count == 0) return;
            top.Sort();
            const float knee = 0.8f;
            float peak = Math.Min(8, Math.Max(1.02f, top[Math.Max(0, (int)(top.Count * 0.98) - 1)])), q = 0.75f / (1 - knee), full = 1 - (float)Math.Exp(-(peak - knee) * q);
            Photo.Rows(r.H, delegate(int y0, int y1)
            {
                for (int i = y0 * w; i < y1 * w; i++)
                {
                    float m = Math.Max(r.R[i], Math.Max(r.G[i], r.B[i]));
                    if (m <= knee) continue;
                    float s = m >= peak ? 1 : knee + (1 - knee) * (1 - (float)Math.Exp(-(m - knee) * q)) / full, g = s / m, white = 0.55f * Smooth(1, 1 + peak, m), v = s;
                    r.R[i] = r.R[i] * g * (1 - white) + v * white;
                    r.G[i] = r.G[i] * g * (1 - white) + v * white;
                    r.B[i] = r.B[i] * g * (1 - white) + v * white;
                }
            });
        }

        static float[] Least(float[] p, int w, int h, int r)
        {
            float[] a = new float[w * h], b = new float[w * h];
            Photo.Rows(h, delegate(int y0, int y1) { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { float m = 1e9f; for (int i = Math.Max(0, x - r); i <= Math.Min(w - 1, x + r); i++) m = Math.Min(m, p[y * w + i]); a[y * w + x] = m; } });
            Photo.Rows(h, delegate(int y0, int y1) { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { float m = 1e9f; for (int i = Math.Max(0, y - r); i <= Math.Min(h - 1, y + r); i++) m = Math.Min(m, a[i * w + x]); b[y * w + x] = m; } });
            return b;
        }

        static void Clear(Photo r, double much)
        {
            int w = r.W, h = r.H;
            Photo s = r.Within(700);
            int n = s.W * s.H, rad = Math.Max(3, Math.Max(s.W, s.H) / 70);
            float[] low = new float[n];
            for (int i = 0; i < n; i++) low[i] = Math.Min(s.R[i], Math.Min(s.G[i], s.B[i]));
            low = Least(low, s.W, s.H, rad);
            float[] sorted = (float[])low.Clone();
            Array.Sort(sorted);
            float line = sorted[Math.Max(0, n - 1 - n / 500)];
            double[] air = new double[3];
            int c = 0;
            for (int i = 0; i < n; i++) if (low[i] >= line) { air[0] += s.R[i]; air[1] += s.G[i]; air[2] += s.B[i]; c++; }
            for (int i = 0; i < 3; i++) air[i] = Math.Max(0.05, air[i] / Math.Max(1, c));
            double grey = (air[0] + air[1] + air[2]) / 3;
            for (int i = 0; i < 3; i++) air[i] = air[i] * 0.6 + grey * 0.4;
            if (much < 0)
            {
                float keep = (float)(1 + much * 0.6), ar = (float)(air[0] * (1 - keep)), ag = (float)(air[1] * (1 - keep)), ab = (float)(air[2] * (1 - keep));
                Photo.Rows(h, delegate(int y0, int y1) { for (int i = y0 * w; i < y1 * w; i++) { r.R[i] = r.R[i] * keep + ar; r.G[i] = r.G[i] * keep + ag; r.B[i] = r.B[i] * keep + ab; } });
                return;
            }
            for (int i = 0; i < n; i++) low[i] = (float)Math.Min(s.R[i] / air[0], Math.Min(s.G[i] / air[1], s.B[i] / air[2]));
            low = Least(low, s.W, s.H, rad);
            float[] guide = s.Light();
            for (int i = 0; i < n; i++) { guide[i] = Photo.Code(guide[i]) / 255; low[i] = (float)(1 - 0.92 * much * Math.Min(1, low[i])); }
            low = Plane.Follow(guide, low, s.W, s.H, rad * 4, 0.0006);
            float a0 = (float)air[0], a1 = (float)air[1], a2 = (float)air[2];
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        float t = Math.Max(0.2f, Math.Min(1, Plane.At(low, s.W, s.H, (x + 0.5) * s.W / w - 0.5, (y + 0.5) * s.H / h - 0.5))), lift = 1 + 0.35f * (1 - t);
                        r.R[i] = Math.Max(0, (r.R[i] - a0) / t + a0) * lift;
                        r.G[i] = Math.Max(0, (r.G[i] - a1) / t + a1) * lift;
                        r.B[i] = Math.Max(0, (r.B[i] - a2) / t + a2) * lift;
                    }
            });
        }

        void Edge(Photo r)
        {
            int w = r.W, h = r.H;
            double cx = w / 2.0, cy = h / 2.0, far = Math.Sqrt(cx * cx + cy * cy);
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float d = (float)(Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / far), g = (float)Math.Pow(2, 1.5 * Vignette * Smooth(0.35f, 1.05f, d));
                        int i = y * w + x;
                        r.R[i] *= g; r.G[i] *= g; r.B[i] *= g;
                    }
            });
        }

        public static void Lab(float r, float g, float b, out float l, out float u, out float v)
        {
            double a = Math.Pow(Math.Max(0, 0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b), 1 / 3.0), c = Math.Pow(Math.Max(0, 0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b), 1 / 3.0), d = Math.Pow(Math.Max(0, 0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b), 1 / 3.0);
            l = (float)(0.2104542553 * a + 0.7936177850 * c - 0.0040720468 * d);
            u = (float)(1.9779984951 * a - 2.4285922050 * c + 0.4505937099 * d);
            v = (float)(0.0259040371 * a + 0.7827717662 * c - 0.8086757660 * d);
        }

        public static void Rgb(float l, float u, float v, out float r, out float g, out float b)
        {
            float a = l + 0.3963377774f * u + 0.2158037573f * v, c = l - 0.1055613458f * u - 0.0638541728f * v, d = l - 0.0894841775f * u - 1.2914855480f * v;
            a = a * a * a; c = c * c * c; d = d * d * d;
            r = 4.0767416621f * a - 3.3077115913f * c + 0.2309699292f * d;
            g = -1.2684380046f * a + 2.6097574011f * c - 0.3413193965f * d;
            b = -0.0041960863f * a - 0.7034186147f * c + 1.7076147010f * d;
        }

        public static void Fitted(float l, float u, float v, out float r, out float g, out float b)
        {
            Rgb(l, u, v, out r, out g, out b);
            if (r >= -0.0005f && g >= -0.0005f && b >= -0.0005f && r <= 1.0005f && g <= 1.0005f && b <= 1.0005f) { r = Math.Max(0, r); g = Math.Max(0, g); b = Math.Max(0, b); return; }
            if (l >= 1) { r = g = b = 1; return; }
            float lo = 0, hi = 1;
            for (int i = 0; i < 9; i++)
            {
                float m = (lo + hi) / 2;
                Rgb(l, u * m, v * m, out r, out g, out b);
                if (r >= 0 && g >= 0 && b >= 0 && r <= 1 && g <= 1 && b <= 1) lo = m; else hi = m;
            }
            Rgb(l, u * lo, v * lo, out r, out g, out b);
            r = Math.Max(0, Math.Min(1, r)); g = Math.Max(0, Math.Min(1, g)); b = Math.Max(0, Math.Min(1, b));
        }

        void Paint(Photo r)
        {
            int w = r.W;
            double[,] near = new double[360, 8];
            for (int a = 0; a < 360; a++)
                for (int c = 0; c < 8; c++)
                {
                    double before = Middle[(c + 7) % 8] - Middle[c], after = Middle[(c + 1) % 8] - Middle[c], d = a - Middle[c];
                    if (before > 0) before -= 360;
                    if (after < 0) after += 360;
                    if (d > 180) d -= 360;
                    if (d < -180) d += 360;
                    double t = d < 0 ? d / before : d / after;
                    near[a, c] = t >= 1 ? 0 : 0.5 + 0.5 * Math.Cos(Math.PI * t);
                }
            float[] turn = new float[361], more = new float[361], light = new float[361];
            for (int a = 0; a <= 360; a++) for (int c = 0; c < 8; c++) { float q = (float)near[a % 360, c]; turn[a] += q * (float)(Hue[c] * 32 * Math.PI / 180); more[a] += q * (float)Sat[c]; light[a] += q * (float)Lum[c]; }
            float sat = (float)(Saturation > 0 ? 1 + 0.9 * Saturation : 1 + Saturation), vib = (float)Vibrance;
            bool grey = Grey;
            Photo.Rows(r.H, delegate(int y0, int y1)
            {
                for (int i = y0 * w; i < y1 * w; i++)
                {
                    float l, u, v;
                    Lab(r.R[i], r.G[i], r.B[i], out l, out u, out v);
                    float c = (float)Math.Sqrt(u * u + v * v), deg = (float)(Math.Atan2(v, u) * 180 / Math.PI);
                    if (deg < 0) deg += 360;
                    int k = Math.Min(359, (int)deg);
                    float f = deg - k, sure = Smooth(0.008f, 0.05f, c), lum = (light[k] + (light[k + 1] - light[k]) * f) * sure;
                    if (lum != 0) l *= 1 + 0.32f * lum;
                    if (grey) { l = Math.Max(0, Math.Min(1, l)); float z = l * l * l; r.R[i] = r.G[i] = r.B[i] = z; continue; }
                    float skin = Smooth(22, 40, deg) * (1 - Smooth(72, 92, deg)), s = sat;
                    if (vib > 0) s *= 1 + vib * 0.8f * (1 - Smooth(0.05f, 0.24f, c)) * (1 - 0.65f * skin);
                    else if (vib < 0) s *= 1 + vib * 0.75f * (1 - 0.5f * skin);
                    float own = more[k] + (more[k + 1] - more[k]) * f;
                    s *= own > 0 ? 1 + 0.9f * own * sure : 1 + own * sure;
                    float t = (turn[k] + (turn[k + 1] - turn[k]) * f) * sure;
                    float cu = u * s, cv = v * s;
                    if (t != 0) { float co = (float)Math.Cos(t), si = (float)Math.Sin(t), z = cu * co - cv * si; cv = cu * si + cv * co; cu = z; }
                    float a, b, d;
                    Fitted(l, cu, cv, out a, out b, out d);
                    r.R[i] = a; r.G[i] = b; r.B[i] = d;
                }
            });
        }

        void Speckle(Photo r)
        {
            int w = r.W, h = r.H, n = w * h;
            float[] noise = new float[n];
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int i = y0 * w; i < y1 * w; i++)
                {
                    uint k = (uint)i * 2654435761u;
                    float s = 0;
                    for (int j = 0; j < 4; j++) { k ^= k >> 16; k *= 0x45d9f3b; k ^= k >> 13; s += (k & 0xFFFF) / 65535f; }
                    noise[i] = (s - 2) * 1.7f;
                }
            });
            double wide = Math.Max(0.55, Math.Max(w, h) / 3200.0);
            noise = Plane.Soft(noise, w, h, wide);
            float much = (float)(Grain * 0.075 * Math.Max(1, 2.4 * wide));
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int i = y0 * w; i < y1 * w; i++)
                {
                    float y = 0.2126f * r.R[i] + 0.7152f * r.G[i] + 0.0722f * r.B[i], t = Photo.Code(y) / 255, q = Math.Max(0, Math.Min(1, t + noise[i] * much * (0.35f + 2.6f * t * (1 - t)))), g = (float)Photo.Lin(q) / Math.Max(y, 1e-4f);
                    if (y < 1e-3f) { float a = (float)Photo.Lin(q) - y; r.R[i] += a; r.G[i] += a; r.B[i] += a; }
                    else { r.R[i] *= g; r.G[i] *= g; r.B[i] *= g; }
                }
            });
        }
    }
}
