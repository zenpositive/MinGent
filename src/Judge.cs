using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MinGent.Workspace
{
    sealed class Judge
    {
        public double Low, Dark, Middle, Bright, High, Black, Burnt, Chroma, Noise, ColourNoise, Sharp, Warm, Tint, Sure;
        public double[] SharpAt;

        static double At(float[] sorted, double part) { return sorted[(int)Math.Max(0, Math.Min(sorted.Length - 1, part * (sorted.Length - 1)))]; }

        public static Judge Of(Photo p, float[] mask)
        {
            Judge j = new Judge();
            Photo s = p.Within(720);
            float[] m = mask == null ? null : Plane.Size(mask, p.W, p.H, s.W, s.H), l = s.Light();
            List<float> tones = new List<float>(l.Length);
            double chroma = 0;
            int black = 0, burnt = 0;
            for (int i = 0; i < l.Length; i++)
            {
                if (m != null && m[i] < 0.5f || s.A != null && s.A[i] < 0.5f) continue;
                float t = Photo.Code(l[i]) / 255;
                tones.Add(t);
                if (t < 0.018f) black++;
                if (Math.Min(s.R[i], Math.Min(s.G[i], s.B[i])) > 0.965f) burnt++;
                float a, b, c;
                Develop.Lab(s.R[i], s.G[i], s.B[i], out a, out b, out c);
                chroma += Math.Sqrt(b * b + c * c);
            }
            if (tones.Count < 20) return j;
            float[] q = tones.ToArray();
            Array.Sort(q);
            j.Low = At(q, 0.004); j.Dark = At(q, 0.06); j.Middle = At(q, 0.5); j.Bright = At(q, 0.94); j.High = At(q, 0.996);
            j.Black = (double)black / q.Length;
            j.Burnt = (double)burnt / q.Length;
            j.Chroma = chroma / q.Length;
            float[] g = Cast(s, m, out j.Sure);
            double[] a1 = { Math.Log(g[0] / g[2], 2), Math.Log(g[1] / Math.Sqrt(g[0] * g[2]), 2) }, a2 = Whites(s, m, At(q, 0.9), At(q, 0.995));
            j.Warm = Agree(a1[0], a2 == null ? a1[0] * 0.6 : a2[0]);
            j.Tint = Agree(a1[1], a2 == null ? a1[1] * 0.6 : a2[1]);
            Grain(p, j);
            Edges(p, m == null ? null : mask, j);
            return j;
        }

        static double Agree(double a, double b) { return a * b <= 0 ? 0 : Math.Abs(b) >= Math.Abs(a) ? a : b + (a - b) * 0.25; }

        static double[] Whites(Photo s, float[] mask, double from, double upto)
        {
            double r = 0, g = 0, b = 0, n = 0;
            for (int i = 0; i < s.R.Length; i++)
            {
                if (mask != null && mask[i] < 0.5f || s.A != null && s.A[i] < 0.5f) continue;
                double y = 0.2126 * s.R[i] + 0.7152 * s.G[i] + 0.0722 * s.B[i], t = Photo.Code((float)y) / 255;
                if (t < from || t > upto || Math.Max(s.R[i], Math.Max(s.G[i], s.B[i])) > 0.93) continue;
                float l, u, v;
                Develop.Lab(s.R[i], s.G[i], s.B[i], out l, out u, out v);
                double off = Math.Sqrt(u * u + v * v) / Math.Max(0.25, l);
                if (off > 0.19) continue;
                double w = 1 - off / 0.19;
                r += w * s.R[i] / y; g += w * s.G[i] / y; b += w * s.B[i] / y; n += w;
            }
            if (n < s.R.Length * 0.004) return null;
            return new[] { Math.Log(b / r, 2), Math.Log(Math.Sqrt(r * b) / g, 2) };
        }

        public static float[] Cast(Photo s, float[] mask, out double sure)
        {
            int n = s.W * s.H;
            double[] g = { 1, 1, 1 };
            sure = 0;
            for (int round = 0; round < 9; round++)
            {
                double[] sum = new double[3];
                double all = 0, seen = 0, reach = round < 3 ? 0.075 : 0.042;
                for (int i = 0; i < n; i++)
                {
                    if (mask != null && mask[i] < 0.5f || s.A != null && s.A[i] < 0.5f) continue;
                    double r = s.R[i] * g[0], v = s.G[i] * g[1], b = s.B[i] * g[2], y = 0.2126 * r + 0.7152 * v + 0.0722 * b;
                    if (y < 0.012 || Math.Max(s.R[i], Math.Max(s.G[i], s.B[i])) > 0.94) continue;
                    seen++;
                    float l, a, c;
                    Develop.Lab((float)r, (float)v, (float)b, out l, out a, out c);
                    double off = Math.Sqrt(a * a + c * c) / Math.Max(0.25, l);
                    if (off > reach) continue;
                    double w = (1 - off / reach) * Math.Min(1, l * 1.6);
                    sum[0] += w * s.R[i] / y; sum[1] += w * s.G[i] / y; sum[2] += w * s.B[i] / y;
                    all += w;
                }
                if (all < 0.004 * n) break;
                sure = Math.Min(1, all / Math.Max(1, seen) * 6);
                double[] to = { all / sum[0], all / sum[1], all / sum[2] };
                double level = 0.2126 / to[0] + 0.7152 / to[1] + 0.0722 / to[2];
                for (int k = 0; k < 3; k++) g[k] = Math.Max(0.45, Math.Min(2.2, to[k] * level));
            }
            return new[] { (float)g[0], (float)g[1], (float)g[2] };
        }

        static void Grain(Photo p, Judge j)
        {
            int w = p.W, h = p.H, side = 24, nx = w / side, ny = h / side;
            if (nx < 3 || ny < 3) return;
            int step = Math.Max(1, (int)Math.Sqrt(nx * ny / 900.0));
            List<double> grey = new List<double>(), tint = new List<double>();
            for (int by = 0; by < ny; by += step)
                for (int bx = 0; bx < nx; bx += step)
                {
                    double sum = 0, two = 0, level = 0, wide = 0, first = 0;
                    int n = 0;
                    float[] codes = new float[side * side], colour = new float[side * side];
                    for (int y = 0; y < side; y++)
                        for (int x = 0; x < side; x++)
                        {
                            int o = (by * side + y) * w + bx * side + x;
                            float r = Photo.Code(p.R[o]), g = Photo.Code(p.G[o]), b = Photo.Code(p.B[o]);
                            codes[y * side + x] = 0.299f * r + 0.587f * g + 0.114f * b;
                            colour[y * side + x] = r - g;
                        }
                    for (int y = 1; y < side - 1; y++)
                        for (int x = 1; x < side - 1; x++)
                        {
                            int o = y * side + x;
                            float d = codes[o - side - 1] - 2 * codes[o - side] + codes[o - side + 1] - 2 * codes[o - 1] + 4 * codes[o] - 2 * codes[o + 1] + codes[o + side - 1] - 2 * codes[o + side] + codes[o + side + 1];
                            float e = colour[o - side - 1] - 2 * colour[o - side] + colour[o - side + 1] - 2 * colour[o - 1] + 4 * colour[o] - 2 * colour[o + 1] + colour[o + side - 1] - 2 * colour[o + side] + colour[o + side + 1];
                            sum += Math.Abs(d); two += Math.Abs(e); level += codes[o]; n++;
                            wide += codes[o] * codes[o];
                        }
                    first = level / n;
                    if (first < 6 || first > 247 || wide / n - first * first > 90) continue;
                    grey.Add(sum / n * Math.Sqrt(Math.PI / 2) / 6);
                    tint.Add(two / n * Math.Sqrt(Math.PI / 2) / 6);
                }
            if (grey.Count < 6) return;
            grey.Sort();
            tint.Sort();
            j.Noise = grey[grey.Count / 3];
            j.ColourNoise = tint[tint.Count / 3];
        }

        static void Edges(Photo p, float[] mask, Judge j)
        {
            Photo s = p.Within(2200);
            int w = s.W, h = s.H, cells = 12;
            float[] l = s.Light(), m = mask == null ? null : Plane.Size(mask, p.W, p.H, w, h);
            Photo.Rows(h, delegate(int y0, int y1) { for (int i = y0 * w; i < y1 * w; i++) l[i] = Photo.Code(l[i]); });
            float[] soft = Plane.Soft(l, w, h, 1.6);
            double[] best = new double[cells * cells];
            for (int cy = 0; cy < cells; cy++)
                for (int cx = 0; cx < cells; cx++)
                {
                    int xa = Math.Max(1, cx * w / cells), xb = Math.Min(w - 1, (cx + 1) * w / cells), ya = Math.Max(1, cy * h / cells), yb = Math.Min(h - 1, (cy + 1) * h / cells);
                    List<double> found = new List<double>();
                    for (int y = ya; y < yb; y++)
                        for (int x = xa; x < xb; x++)
                        {
                            int o = y * w + x;
                            if (m != null && m[o] < 0.5f) continue;
                            double gx = l[o + 1] - l[o - 1], gy = l[o + w] - l[o - w], a = Math.Sqrt(gx * gx + gy * gy);
                            if (a < 24) continue;
                            double sx = soft[o + 1] - soft[o - 1], sy = soft[o + w] - soft[o - w];
                            found.Add(a / Math.Max(4, Math.Sqrt(sx * sx + sy * sy)));
                        }
                    if (found.Count < 25) continue;
                    found.Sort();
                    best[cy * cells + cx] = found[(int)(found.Count * 0.9)];
                }
            double top = 0;
            int at = -1;
            for (int i = 0; i < best.Length; i++) if (best[i] > top) { top = best[i]; at = i; }
            j.Sharp = top;
            if (at >= 0) j.SharpAt = new[] { (at % cells + 0.5) * 100 / cells, (at / cells + 0.5) * 100 / cells };
        }

        static double Best(List<int> xs, List<int> ys, List<float> k, bool level, int w, int h, double most, out double sure)
        {
            sure = 0;
            const double step = 0.1;
            int half = (int)Math.Round(most / step);
            double[] score = new double[half * 2 + 1];
            if (xs.Count < 200) return 0;
            Photo.Rows(score.Length, delegate(int a0, int a1)
            {
                for (int a = a0; a < a1; a++)
                {
                    double t = Math.Tan((a - half) * step * Math.PI / 180);
                    float[] bin = new float[(level ? h : w) + (level ? w : h) + 4];
                    int mid = bin.Length / 2;
                    for (int i = 0; i < xs.Count; i++)
                    {
                        double v = level ? ys[i] - h / 2.0 - (xs[i] - w / 2.0) * t : xs[i] - w / 2.0 + (ys[i] - h / 2.0) * t;
                        int b = (int)Math.Floor(v);
                        float f = (float)(v - b), z = k[i];
                        b += mid;
                        if (b < 0 || b + 1 >= bin.Length) continue;
                        bin[b] += z * (1 - f);
                        bin[b + 1] += z * f;
                    }
                    double s = 0;
                    foreach (float v in bin) s += (double)v * v;
                    score[a] = s;
                }
            });
            double[] sorted = (double[])score.Clone();
            Array.Sort(sorted);
            double usual = Math.Max(1e-9, sorted[sorted.Length / 2]), top = double.MinValue;
            int best = half, inner = (int)Math.Round(0.7 / step), outer = (int)Math.Round(2.4 / step);
            for (int i = 0; i < score.Length; i++)
            {
                double s = 0;
                int n = 0;
                for (int j = Math.Max(0, i - outer); j <= Math.Min(score.Length - 1, i + outer); j++) if (Math.Abs(j - i) >= inner) { s += score[j]; n++; }
                double v = (score[i] - s / n) / usual / (1 + Math.Abs(i - half) * step / 14);
                if (v > top) { top = v; best = i; }
            }
            sure = top;
            double off = 0;
            if (best > 0 && best < score.Length - 1) { double a = score[best - 1], b = score[best], c = score[best + 1], d = a - 2 * b + c; if (d < 0) off = 0.5 * (a - c) / d; }
            return (best - half + off) * step;
        }

        static void Lines(Photo p, bool level, double from, double to, List<int> xs, List<int> ys, List<float> k, out int w, out int h)
        {
            Photo s = p.Within(900);
            w = s.W;
            h = s.H;
            float[] l = s.Light();
            for (int i = 0; i < l.Length; i++) l[i] = Photo.Code(l[i]);
            l = Plane.Soft(l, w, h, 1.1);
            for (int y = 1; y < h - 1; y++)
                for (int x = Math.Max(1, (int)(w * from)); x < Math.Min(w - 1, (int)(w * to)); x++)
                {
                    int o = y * w + x;
                    double gx = l[o + 1] - l[o - 1], gy = l[o + w] - l[o - w], a = level ? Math.Abs(gy) : Math.Abs(gx), b = level ? Math.Abs(gx) : Math.Abs(gy);
                    if (a < 7 || b > a * 0.32) continue;
                    double u = level ? Math.Abs(l[o + w] - l[o]) : Math.Abs(l[o + 1] - l[o]), v = level ? Math.Abs(l[o] - l[o - w]) : Math.Abs(l[o] - l[o - 1]);
                    if (Math.Abs(u - v) > a * 0.45) continue;
                    xs.Add(x); ys.Add(y); k.Add((float)Math.Min(1, a / 40));
                }
        }

        public static double Tilt(Photo p, out double sure)
        {
            List<int> xs = new List<int>(), ys = new List<int>(), xv = new List<int>(), yv = new List<int>();
            List<float> k = new List<float>(), kv = new List<float>();
            int w, h;
            double a, b, sa, sb;
            Lines(p, true, 0, 1, xs, ys, k, out w, out h);
            a = Best(xs, ys, k, true, w, h, 12, out sa);
            Lines(p, false, 0, 1, xv, yv, kv, out w, out h);
            b = Best(xv, yv, kv, false, w, h, 12, out sb);
            bool same = Math.Abs(a - b) < 1.2;
            sure = same ? sa + sb : Math.Max(sa, sb);
            if (Math.Abs(a) > 11.7) { sa = 0; sure = sb; }
            if (Math.Abs(b) > 11.7) { sb = 0; sure = sa; }
            if (sa + sb <= 0) return 0;
            return same ? (a * sa + b * sb) / (sa + sb) : sa >= sb ? a : b;
        }

        public static double Lean(Photo p, out double tilt, out double sure)
        {
            double[] at = { 0.18, 0.5, 0.82 }, lean = new double[3], how = new double[3];
            for (int i = 0; i < 3; i++)
            {
                List<int> xs = new List<int>(), ys = new List<int>();
                List<float> k = new List<float>();
                int w, h;
                Lines(p, false, at[i] - 0.18, at[i] + 0.18, xs, ys, k, out w, out h);
                lean[i] = Math.Tan(Best(xs, ys, k, false, w, h, 16, out how[i]) * Math.PI / 180);
                if (Math.Abs(lean[i]) > 0.28) how[i] = 0;
                how[i] = Math.Min(2, how[i]);
            }
            double n = 0, sx = 0, sy = 0, xx = 0, xy = 0;
            for (int i = 0; i < 3; i++) { double x = at[i] - 0.5; n += how[i]; sx += how[i] * x; sy += how[i] * lean[i]; xx += how[i] * x * x; xy += how[i] * x * lean[i]; }
            sure = Math.Min(how[0], how[2]);
            tilt = 0;
            if (n <= 0) return 0;
            double d = n * xx - sx * sx, slope = Math.Abs(d) < 1e-9 ? 0 : (n * xy - sx * sy) / d;
            tilt = (sy - slope * sx) / n;
            return slope;
        }

        static string N(double v) { return (v > 0 ? "+" : "") + v.ToString(Math.Abs(v) < 10 ? "0.##" : "0", CultureInfo.InvariantCulture); }

        public static Develop Auto(Photo p, float[] faces, double much, bool light, bool colour, out string told)
        {
            Photo s = p.Within(420);
            float[] f = faces == null ? null : Plane.Size(faces, p.W, p.H, s.W, s.H);
            Judge was = Of(s, null);
            Develop d = new Develop();
            List<string> did = new List<string>();
            double warm = 0, tint = 0;
            if (light && was.Low > 0.075)
            {
                float[] floor = new float[3], roof = new float[3];
                float[][] c = { s.R, s.G, s.B };
                double grey0 = 0, grey1 = 0;
                for (int k = 0; k < 3; k++)
                {
                    float[] q = (float[])c[k].Clone();
                    Array.Sort(q);
                    floor[k] = (float)At(q, 0.003);
                    roof[k] = (float)At(q, 0.997);
                    grey0 += floor[k] / 3;
                    grey1 += roof[k] / 3;
                }
                double own = colour ? 0.7 : 0, stretch = was.High < 0.9 ? 1 : 0;
                for (int k = 0; k < 3; k++)
                {
                    floor[k] = (float)((floor[k] * own + grey0 * (1 - own)) * 0.92 * much);
                    roof[k] = (float)(1 + stretch * much * ((roof[k] * own + grey1 * (1 - own)) * 1.04 - 1));
                }
                d.Floor = floor;
                d.Ceiling = roof;
                did.Add("levels " + Math.Round(Photo.Gam(grey0 * 0.92 * much) * 100) + " " + Math.Round(Photo.Gam(1 + stretch * much * (grey1 * 1.04 - 1)) * 100) + (colour ? " for each colour" : ""));
                s = d.Run(s);
                was = Of(s, null);
            }
            if (colour)
            {
                double w = was.Warm, t = was.Tint, k = Math.Min(1, was.Sure * 1.4) * much * (d.Floor != null ? 0.5 : 1);
                float[] sky = Areas.Sky(s);
                double up = 0;
                if (sky != null) foreach (float v in sky) up += v;
                if (sky != null && up > sky.Length * 0.12) k *= 0.5;
                warm = Math.Round(Math.Max(-70, Math.Min(55, w / 1.02 * 72 * k * (w < 0 ? Math.Max(0, Math.Min(0.8, (-w - 0.25) / 0.6)) : Math.Max(0, Math.Min(0.55, (w - 0.08) / 0.4))))));
                tint = Math.Round(Math.Max(-30, Math.Min(30, -t / 0.41 * 60 * k * Math.Max(0, Math.Min(0.8, (Math.Abs(t) - 0.05) / 0.12)))));
            }
            double e = 0, hi = 0, sh = 0, wh = 0, bl = 0;
            if (light)
            {
                bool under = was.High < 0.72;
                double room = Math.Max(Stop(0.88) - Stop(was.Bright), Stop(0.985) - Stop(was.High)), goal = was.Middle < 0.38 ? was.Middle + (0.42 - was.Middle) * (under ? 0.95 : 0.6) : was.Middle > 0.68 && was.Burnt > 0.01 ? was.Middle - (was.Middle - 0.62) * 0.7 : was.Middle;
                double top = Math.Max(0.1, Math.Min(2.8, room + 0.15)), face0 = f == null ? 0 : Tones(s, f).Middle, want = face0 <= 0 ? 0 : face0 < 0.46 ? face0 + (0.5 - face0) * 0.8 : face0 > 0.78 ? 0.74 : face0;
                for (int round = 0; round < 6; round++)
                {
                    Develop t = new Develop { Exposure = e, Highlights = hi / 100, Shadows = sh / 100, Whites = wh / 100, Blacks = bl / 100, Warm = warm / 100, Tint = tint / 100 };
                    Photo now = t.Run(s);
                    Judge j = Tones(now), face = want > 0 ? Tones(now, f) : null;
                    double miss = goal - j.Middle;
                    if (face != null) miss = miss * 0.35 + (want - face.Middle) * 0.65;
                    e = Math.Max(-1.2, Math.Min(face != null ? Math.Max(top, 0.8) : top, e + miss * 2.6));
                    if (j.High > 0.985 && j.Bright > 0.8) hi = Math.Max(-60, hi - 12 - (j.High - 0.985) * 500);
                    else if (j.High < 0.95 && hi == 0) wh = Math.Min(40, wh + (0.97 - j.High) * 120);
                    if (j.Dark < 0.09 && j.Bright > 0.55 && was.Black < 0.2) sh = Math.Min(35, sh + (0.12 - j.Dark) * 130);
                    if (j.Low > 0.04) bl = Math.Max(-45, bl - (j.Low - 0.02) * 190);
                }
                if (Math.Abs(e) < 0.12) e = 0;
            }
            e = Math.Round(e * much * 20) / 20; hi = Math.Round(hi * much); sh = Math.Round(sh * much); wh = Math.Round(wh * much); bl = Math.Round(bl * much);
            double vib = light && was.Chroma < 0.022 && was.Chroma > 0.007 && was.High - was.Low < 0.62 ? Math.Round(14 * much) : 0;
            string[] names = { "temperature", "tint", "exposure", "highlights", "shadows", "whites", "blacks", "vibrance" };
            double[] values = { warm, tint, e, hi, sh, wh, bl, vib };
            for (int i = 0; i < names.Length; i++)
            {
                if (Math.Abs(values[i]) < (i == 2 ? 0.05 : 3)) continue;
                d.Set(names[i], new[] { names[i], values[i].ToString(CultureInfo.InvariantCulture) });
                did.Add(names[i] + " " + N(values[i]));
            }
            told = did.Count == 0 ? "nothing to correct" : string.Join(", ", did.ToArray());
            return d;
        }

        static double Stop(double code) { return Math.Log(Math.Max(1e-4, Photo.Lin(code)), 2); }

        static Judge Tones(Photo s) { return Tones(s, null); }

        static Judge Tones(Photo s, float[] mask)
        {
            Judge j = new Judge();
            float[] l = s.Light();
            List<float> t = new List<float>(l.Length);
            for (int i = 0; i < l.Length; i++) if ((mask == null || mask[i] > 0.6f) && (s.A == null || s.A[i] > 0.5f)) t.Add(Photo.Code(l[i]) / 255);
            if (t.Count < 20) return j;
            float[] q = t.ToArray();
            Array.Sort(q);
            j.Low = At(q, 0.004); j.Dark = At(q, 0.06); j.Middle = At(q, 0.5); j.Bright = At(q, 0.94); j.High = At(q, 0.996);
            return j;
        }

        static string Share(double v) { return v < 0.01 ? "under 1 %" : Math.Round(v * 100).ToString(CultureInfo.InvariantCulture) + " %"; }

        public string Words(bool photo)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("Light: middle tone ").Append(Math.Round(Middle * 100)).Append(" of 100").Append(Middle < 0.27 ? " (dark)" : Middle > 0.72 ? " (bright)" : "").Append(", darkest ").Append(Math.Round(Low * 100)).Append(", brightest ").Append(Math.Round(High * 100)).Append('.');
            if (Low > 0.07 && High < 0.9) sb.Append(" Flat, neither black nor white in it.");
            if (Burnt > 0.004) sb.Append(' ').Append(Share(Burnt)).Append(" is burnt out: nothing left there to bring back.");
            if (Black > 0.02) sb.Append(' ').Append(Share(Black)).Append(" is black.");
            if (photo && Sure > 0.12 && (Warm > 0.16 || Warm < -0.3 || Math.Abs(Tint) > 0.1))
            {
                double t = Math.Round(Warm / 1.02 * 43), g = Math.Round(-Tint / 0.41 * 36);
                sb.Append(" On average it leans to ").Append(Warm > 0.16 ? "blue" : Warm < -0.3 ? "yellow or orange" : "").Append(Math.Abs(Tint) > 0.1 ? (Warm > 0.16 || Warm < -0.3 ? " and " : "") + (Tint > 0 ? "magenta" : "green") : "").Append(". That is right for sky, sea, grass, shade and evening light; only if something that was really grey or white looks tinted too, use whitebalance on that spot, or about").Append(Math.Abs(t) >= 3 ? " temperature " + N(t) : "").Append(Math.Abs(g) >= 3 ? " tint " + N(g) : "").Append('.');
            }
            if (photo && Noise > 1.6) sb.Append(" Noise ").Append(Noise.ToString("0.0", CultureInfo.InvariantCulture)).Append(Noise > 5 ? " (strong)" : Noise > 3 ? " (clearly visible)" : " (visible when enlarged)").Append('.');
            if (photo && Sharp > 0) sb.Append(Sharp < 1.25 ? " Out of focus or shaken: nothing in it is sharp." : Sharp < 1.5 ? " Slightly soft." : "");
            return sb.ToString();
        }
    }
}
