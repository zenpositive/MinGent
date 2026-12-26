using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    static class Mend
    {
        static readonly float[] Share = { 0.80f, 0.27f, 0.12f, 0.058f, 0.029f };

        public static double Hiss(float[] p, int w, int h)
        {
            List<float> all = new List<float>();
            int step = Math.Max(1, (int)Math.Sqrt((double)w * h / 160000));
            for (int y = 1; y < h - 1; y += step)
                for (int x = 1; x < w - 1; x += step)
                {
                    int o = y * w + x;
                    all.Add(Math.Abs(p[o - w - 1] - 2 * p[o - w] + p[o - w + 1] - 2 * p[o - 1] + 4 * p[o] - 2 * p[o + 1] + p[o + w - 1] - 2 * p[o + w] + p[o + w + 1]));
                }
            if (all.Count < 30) return 0;
            all.Sort();
            return all[(int)(all.Count * 0.35)] / 0.4538 / 6;
        }

        static float[] Calm(float[] p, int w, int h, double noise, int levels, double keep, double fade = 1)
        {
            float[] left = p, sum = new float[w * h];
            for (int l = 0; l < levels; l++)
            {
                double s = 0.75 * Math.Pow(2, l);
                float[] low = Plane.Soft(left, w, h, s), d = new float[w * h], e = new float[w * h];
                float t = (float)(noise * noise * Share[l] * Math.Pow(fade, l));
                float[] now = left;
                Photo.Rows(h, delegate(int y0, int y1) { for (int i = y0 * w; i < y1 * w; i++) { d[i] = now[i] - low[i]; e[i] = d[i] * d[i]; } });
                e = Plane.Box(e, w, h, l == 0 ? 2 : l + 2);
                Photo.Rows(h, delegate(int y0, int y1)
                {
                    for (int i = y0 * w; i < y1 * w; i++)
                    {
                        float g = Math.Max(0, 1 - 1.25f * t / Math.Max(1e-12f, e[i]));
                        sum[i] += d[i] * (g + (1 - g) * (float)keep);
                    }
                });
                left = low;
            }
            for (int i = 0; i < sum.Length; i++) sum[i] += left[i];
            return sum;
        }

        static float[] Alike(float[] p, int w, int h, double noise, double tight)
        {
            const int far = 5, side = 2;
            float[] result = new float[w * h];
            float free = (float)(2 * noise * noise), k = (float)(1 / (tight * tight * noise * noise));
            float[] table = new float[1025];
            for (int i = 0; i < 1024; i++) table[i] = (float)Math.Exp(-i / 128.0);
            Photo.Rows(h, delegate(int y0, int y1)
            {
                int rows = y1 - y0, high = rows + 2 * side;
                float[] sum = new float[rows * w], all = new float[rows * w], top = new float[rows * w], d = new float[high * w], line = new float[w];
                for (int dy = -far; dy <= far; dy++)
                    for (int dx = -far; dx <= far; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        for (int j = 0; j < high; j++)
                        {
                            int a = Math.Max(0, Math.Min(h - 1, y0 - side + j)), b = Math.Max(0, Math.Min(h - 1, a + dy)), ao = a * w, bo = b * w, o = j * w, from = Math.Max(0, -dx), upto = Math.Min(w, w - dx);
                            for (int x = 0; x < from; x++) { float q = p[ao + x] - p[bo]; d[o + x] = q * q; }
                            for (int x = from; x < upto; x++) { float q = p[ao + x] - p[bo + x + dx]; d[o + x] = q * q; }
                            for (int x = upto; x < w; x++) { float q = p[ao + x] - p[bo + w - 1]; d[o + x] = q * q; }
                        }
                        Array.Clear(line, 0, w);
                        for (int j = 0; j < 2 * side; j++) for (int x = 0; x < w; x++) line[x] += d[j * w + x];
                        for (int j = 0; j < rows; j++)
                        {
                            int add = (j + 2 * side) * w, drop = (j - 1) * w, o = j * w, b = Math.Max(0, Math.Min(h - 1, y0 + j + dy)) * w;
                            for (int x = 0; x < w; x++) line[x] += d[add + x];
                            if (j > 0) for (int x = 0; x < w; x++) line[x] -= d[drop + x];
                            float s = 0;
                            for (int x = -side; x < side; x++) s += line[Math.Max(0, x)];
                            for (int x = 0; x < w; x++)
                            {
                                s += line[x + side < w ? x + side : w - 1];
                                float v = (s * 0.04f - free) * k, g;
                                s -= line[x - side > 0 ? x - side : 0];
                                if (v >= 8) continue;
                                g = v <= 0 ? 1 : table[(int)(v * 128)];
                                int c = x + dx;
                                sum[o + x] += g * p[b + (c < 0 ? 0 : c >= w ? w - 1 : c)];
                                all[o + x] += g;
                                if (g > top[o + x]) top[o + x] = g;
                            }
                        }
                    }
                for (int i = 0; i < sum.Length; i++) { float g = Math.Max(0.02f, top[i]); result[y0 * w + i] = (sum[i] + g * p[y0 * w + i]) / (all[i] + g); }
            });
            return result;
        }

        public static void Quiet(Photo p, double much, out double was)
        {
            int w = p.W, h = p.H, n = w * h;
            float[] y = new float[n], a = new float[n], b = new float[n];
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int i = y0 * w; i < y1 * w; i++)
                {
                    float r = Photo.Code(p.R[i]) / 255, g = Photo.Code(p.G[i]) / 255, v = Photo.Code(p.B[i]) / 255;
                    y[i] = 0.299f * r + 0.587f * g + 0.114f * v;
                    a[i] = v - y[i];
                    b[i] = r - y[i];
                }
            });
            double hiss = Math.Max(0.0012, Hiss(y, w, h)), tint = Math.Max(0.0012, Math.Max(Hiss(a, w, h), Hiss(b, w, h)));
            was = hiss * 255;
            float[] own = y;
            y = Alike(y, w, h, hiss, 0.34 + 0.4 * much);
            double rest = Hiss(y, w, h);
            if (hiss > 0.012) y = Calm(y, w, h, Math.Max(rest, hiss * 0.3), 4, 0.2);
            float keep = (float)(0.16 * (1.15 - much));
            Photo.Rows(h, delegate(int y0, int y1) { for (int i = y0 * w; i < y1 * w; i++) y[i] += (own[i] - y[i]) * keep; });
            a = Calm(a, w, h, Math.Max(tint, hiss) * (1.1 + much), 5, 0.04, 0.62);
            b = Calm(b, w, h, Math.Max(tint, hiss) * (1.1 + much), 5, 0.04, 0.62);
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int i = y0 * w; i < y1 * w; i++)
                {
                    float r = y[i] + b[i], v = y[i] + a[i], g = (y[i] - 0.299f * r - 0.114f * v) / 0.587f;
                    p.R[i] = (float)Photo.Lin(Math.Max(0, Math.Min(1, r)));
                    p.G[i] = (float)Photo.Lin(Math.Max(0, Math.Min(1, g)));
                    p.B[i] = (float)Photo.Lin(Math.Max(0, Math.Min(1, v)));
                }
            });
        }

        public static void Sharpen(Photo p, double much, double radius)
        {
            int w = p.W, h = p.H, n = w * h;
            float[] l = p.Light(), y = new float[n];
            Photo.Rows(h, delegate(int y0, int y1) { for (int i = y0 * w; i < y1 * w; i++) y[i] = Photo.Code(l[i]) / 255; });
            double hiss = Hiss(y, w, h);
            float[] s = Plane.Soft(y, w, h, radius), t = Plane.Soft(y, w, h, radius * 2.6);
            int r = Math.Max(1, (int)Math.Ceiling(radius));
            float gate = (float)Math.Max(0.004, hiss * 1.6), k = (float)(2.1 * much), k2 = (float)(0.35 * much);
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int yy = y0; yy < y1; yy++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = yy * w + x;
                        float d = y[i] - s[i], e = s[i] - t[i], m = Math.Abs(d), g = m <= gate * 0.4f ? 0 : Math.Min(1, (m - gate * 0.4f) / gate), v = y[i] + k * d * g + k2 * e, lo = float.MaxValue, hi = 0;
                        for (int j = Math.Max(0, yy - r); j <= Math.Min(h - 1, yy + r); j++) for (int q = Math.Max(0, x - r); q <= Math.Min(w - 1, x + r); q++) { float z = y[j * w + q]; if (z < lo) lo = z; if (z > hi) hi = z; }
                        float room = 0.028f + 0.25f * (hi - lo) * 0.2f;
                        v = Math.Max(lo - room, Math.Min(hi + room, v));
                        v = Math.Max(0, Math.Min(1, v));
                        float was = l[i], now = (float)Photo.Lin(v);
                        if (was < 1e-4f) { float add = now - was; p.R[i] = Math.Max(0, p.R[i] + add); p.G[i] = Math.Max(0, p.G[i] + add); p.B[i] = Math.Max(0, p.B[i] + add); }
                        else { float f = now / was; p.R[i] *= f; p.G[i] *= f; p.B[i] *= f; }
                    }
            });
        }

        public static void Recolour(Photo p, float[] mask, float r, float g, float b, double much)
        {
            float tl, tu, tv;
            Develop.Lab(r, g, b, out tl, out tu, out tv);
            double sum = 0, all = 0;
            for (int i = 0; i < p.R.Length; i++) { if (mask != null && mask[i] < 0.6f || p.A != null && p.A[i] < 0.6f) continue; float l, u, v; Develop.Lab(p.R[i], p.G[i], p.B[i], out l, out u, out v); sum += l; all++; }
            float mean = (float)(sum / Math.Max(1, all)), k = (float)much;
            Photo.Rows(p.H, delegate(int y0, int y1)
            {
                for (int i = y0 * p.W; i < y1 * p.W; i++)
                {
                    float l, u, v, a, c, d;
                    Develop.Lab(p.R[i], p.G[i], p.B[i], out l, out u, out v);
                    float shine = Math.Max(0, Math.Min(1, (l - 0.9f) / 0.1f)), L = Math.Max(0, Math.Min(1, l <= mean ? l * tl / Math.Max(0.05f, mean) : 1 - (1 - l) * (1 - tl) / Math.Max(0.05f, 1 - mean))), z = Math.Max(0, Math.Min(1.15f, L / Math.Max(0.05f, tl))) * (1 - shine);
                    if (L > tl) z = Math.Max(0, 1 - (L - tl) / Math.Max(0.05f, 1 - tl)) * 0.55f + 0.45f * (1 - shine);
                    Develop.Fitted(l + (L - l) * k, u + (tu * z - u) * k, v + (tv * z - v) * k, out a, out c, out d);
                    p.R[i] = a; p.G[i] = c; p.B[i] = d;
                }
            });
        }

        public static void Like(Photo p, Photo model, double much)
        {
            double[] a = Colours(p), b = Colours(model);
            float[] mapL = Curve(p, model);
            float k = (float)much;
            Photo.Rows(p.H, delegate(int y0, int y1)
            {
                for (int i = y0 * p.W; i < y1 * p.W; i++)
                {
                    float l, u, v, r, g, c;
                    Develop.Lab(p.R[i], p.G[i], p.B[i], out l, out u, out v);
                    int z = Math.Max(0, Math.Min(2, l < 0.33f ? 0 : l < 0.66f ? 1 : 2));
                    float q = Math.Max(0, Math.Min(1, l)) * 255, L = mapL[(int)q] + (mapL[Math.Min(255, (int)q + 1)] - mapL[(int)q]) * (q - (int)q);
                    float pos = Math.Max(0, Math.Min(2, l * 3 - 0.5f));
                    int lo = (int)Math.Min(1, pos);
                    float f = pos - lo;
                    float ua = Mix(a, lo, f, 0), va = Mix(a, lo, f, 1), sa = Mix(a, lo, f, 2), ub = Mix(b, lo, f, 0), vb = Mix(b, lo, f, 1), sb = Mix(b, lo, f, 2), s = Math.Max(0.55f, Math.Min(1.7f, sb / Math.Max(0.004f, sa)));
                    Develop.Fitted(l + (L - l) * k, u + ((u - ua) * s + ub - u) * k, v + ((v - va) * s + vb - v) * k, out r, out g, out c);
                    p.R[i] = r; p.G[i] = g; p.B[i] = c;
                }
            });
        }

        static float Mix(double[] t, int lo, float f, int k) { return (float)(t[lo * 3 + k] * (1 - f) + t[(lo + 1) * 3 + k] * f); }

        static double[] Colours(Photo p)
        {
            Photo s = p.Within(500);
            double[] r = new double[9], n = new double[3], whole = new double[3];
            float[][] lab = { new float[s.W * s.H], new float[s.W * s.H], new float[s.W * s.H] };
            double all = 0;
            for (int i = 0; i < lab[0].Length; i++)
            {
                Develop.Lab(s.R[i], s.G[i], s.B[i], out lab[0][i], out lab[1][i], out lab[2][i]);
                if (s.A != null && s.A[i] < 0.5f) continue;
                int z = lab[0][i] < 0.33f ? 0 : lab[0][i] < 0.66f ? 1 : 2;
                n[z]++; all++;
                r[z * 3] += lab[1][i]; r[z * 3 + 1] += lab[2][i];
                whole[0] += lab[1][i]; whole[1] += lab[2][i];
            }
            whole[0] /= Math.Max(1, all); whole[1] /= Math.Max(1, all);
            double pull = all * 0.04 + 1;
            for (int z = 0; z < 3; z++) { r[z * 3] = (r[z * 3] + whole[0] * pull) / (n[z] + pull); r[z * 3 + 1] = (r[z * 3 + 1] + whole[1] * pull) / (n[z] + pull); }
            for (int i = 0; i < lab[0].Length; i++)
            {
                if (s.A != null && s.A[i] < 0.5f) continue;
                int z = lab[0][i] < 0.33f ? 0 : lab[0][i] < 0.66f ? 1 : 2;
                double u = lab[1][i] - r[z * 3], v = lab[2][i] - r[z * 3 + 1], d = u * u + v * v;
                r[z * 3 + 2] += d; whole[2] += d;
            }
            for (int z = 0; z < 3; z++) r[z * 3 + 2] = Math.Sqrt((r[z * 3 + 2] + whole[2] / Math.Max(1, all) * pull) / (n[z] + pull));
            return r;
        }

        static float[] Curve(Photo p, Photo model)
        {
            double[] from = Steps(p), to = Steps(model);
            float[] r = new float[256];
            for (int i = 0; i < 256; i++)
            {
                double v = i / 255.0;
                int k = 0;
                while (k < from.Length - 2 && v > from[k + 1]) k++;
                double t = (v - from[k]) / Math.Max(0.004, from[k + 1] - from[k]);
                t = Math.Max(0, Math.Min(1, t));
                r[i] = (float)(to[k] + (to[k + 1] - to[k]) * t);
            }
            for (int round = 0; round < 6; round++) { float[] q = (float[])r.Clone(); for (int i = 4; i < 252; i++) r[i] = (q[i - 4] + q[i - 2] + q[i] * 2 + q[i + 2] + q[i + 4]) / 6; }
            for (int i = 0; i < 256; i++) { float v = i / 255f; r[i] = Math.Max(v - 0.22f, Math.Min(v + 0.22f, r[i])); }
            return r;
        }

        static double[] Steps(Photo p)
        {
            Photo s = p.Within(500);
            List<float> l = new List<float>();
            for (int i = 0; i < s.R.Length; i++) { if (s.A != null && s.A[i] < 0.5f) continue; float a, b, c; Develop.Lab(s.R[i], s.G[i], s.B[i], out a, out b, out c); l.Add(Math.Max(0, Math.Min(1, a))); }
            l.Sort();
            double[] at = { 0.01, 0.1, 0.25, 0.5, 0.75, 0.9, 0.99 }, r = new double[at.Length + 2];
            r[r.Length - 1] = 1;
            for (int i = 0; i < at.Length; i++) r[i + 1] = l.Count == 0 ? at[i] : l[(int)(at[i] * (l.Count - 1))];
            for (int i = 1; i < r.Length; i++) r[i] = Math.Max(r[i], r[i - 1] + 0.002);
            return r;
        }
    }
}
