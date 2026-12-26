using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    static class Matte
    {
        static float[] Solve(float[][] colour, float[] start, float[] known, float[] mask, float[] trust, int w, int h, int r, double eps, int rounds)
        {
            int side = 2 * r + 1, span = 4 * r + 1, cells = span * span, edge = 2 * r, W = w + 2 * edge, H = h + 2 * edge, count = 0;
            float[] result = new float[w * h];
            for (int i = 0; i < result.Length; i++) { result[i] = known[i]; if (known[i] < 0) count++; }
            if (count == 0) return result;
            int[] at = new int[count];
            bool[] need = new bool[w * h];
            count = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (known[i] >= 0) continue;
                    at[count++] = i;
                    for (int j = Math.Max(0, y - r); j <= Math.Min(h - 1, y + r); j++) for (int k = Math.Max(0, x - r); k <= Math.Min(w - 1, x + r); k++) need[j * w + k] = true;
                }
            float[] cr = colour[0], cg = colour[1], cb = colour[2];
            float[] facts = new float[w * h * 10];
            Photo.Rows(h, delegate(int y0, int y1)
            {
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if (!need[y * w + x]) continue;
                        double n = 0, mr = 0, mg = 0, mb = 0, rr = 0, rg = 0, rb = 0, gg = 0, gb = 0, bb = 0;
                        for (int j = Math.Max(0, y - r); j <= Math.Min(h - 1, y + r); j++)
                            for (int k = Math.Max(0, x - r); k <= Math.Min(w - 1, x + r); k++)
                            {
                                int o = j * w + k;
                                double u = cr[o], v = cg[o], z = cb[o];
                                n++; mr += u; mg += v; mb += z; rr += u * u; rg += u * v; rb += u * z; gg += v * v; gb += v * z; bb += z * z;
                            }
                        mr /= n; mg /= n; mb /= n;
                        double a = rr / n - mr * mr + eps, b = rg / n - mr * mg, d = rb / n - mr * mb, e = gg / n - mg * mg + eps, f = gb / n - mg * mb, g = bb / n - mb * mb + eps;
                        double p = e * g - f * f, s = d * f - b * g, t = b * f - d * e, det = 1 / (a * p + b * s + d * t);
                        int q = (y * w + x) * 10;
                        facts[q] = (float)mr; facts[q + 1] = (float)mg; facts[q + 2] = (float)mb; facts[q + 3] = (float)(1 / n);
                        facts[q + 4] = (float)(p * det); facts[q + 5] = (float)(s * det); facts[q + 6] = (float)(t * det);
                        facts[q + 7] = (float)((a * g - d * d) * det); facts[q + 8] = (float)((b * d - a * f) * det); facts[q + 9] = (float)((a * e - b * b) * det);
                    }
            });
            float[] share = new float[count * cells];
            Photo.Rows(count, delegate(int k0, int k1)
            {
                for (int k = k0; k < k1; k++)
                {
                    int i = at[k], x = i % w, y = i / w, own = 0, to = k * cells;
                    float u = cr[i], v = cg[i], z = cb[i];
                    for (int wy = Math.Max(0, y - r); wy <= Math.Min(h - 1, y + r); wy++)
                        for (int wx = Math.Max(0, x - r); wx <= Math.Min(w - 1, x + r); wx++)
                        {
                            own++;
                            int q = (wy * w + wx) * 10;
                            float mr = facts[q], mg = facts[q + 1], mb = facts[q + 2], n = facts[q + 3], du = u - mr, dv = v - mg, dz = z - mb;
                            float a = facts[q + 4] * du + facts[q + 5] * dv + facts[q + 6] * dz, b = facts[q + 5] * du + facts[q + 7] * dv + facts[q + 8] * dz, c = facts[q + 6] * du + facts[q + 8] * dv + facts[q + 9] * dz;
                            float flat = 1 - a * mr - b * mg - c * mb;
                            for (int j = Math.Max(0, wy - r); j <= Math.Min(h - 1, wy + r); j++)
                            {
                                int from = Math.Max(0, wx - r), upto = Math.Min(w - 1, wx + r), o = j * w + from, s = to + (j - y + edge) * span + from - x + edge;
                                for (int m = from; m <= upto; m++, o++, s++) share[s] += n * (flat + a * cr[o] + b * cg[o] + c * cb[o]);
                            }
                        }
                    float each = 1f / own;
                    for (int s = to; s < to + cells; s++) share[s] *= each;
                }
            });
            float[] full = new float[W * H], X = new float[count], E = new float[count], D = new float[count], A = new float[count], base0 = new float[count];
            int[] place = new int[count];
            for (int k = 0; k < count; k++) place[k] = (at[k] / w + edge) * W + at[k] % w + edge;
            Action<float[], float[], bool> times = delegate(float[] v, float[] to, bool rim)
            {
                if (v != null) for (int k = 0; k < count; k++) full[place[k]] = v[k];
                Photo.Rows(count, delegate(int k0, int k1)
                {
                    for (int k = k0; k < k1; k++)
                    {
                        float s = 0;
                        int c = k * cells, o = place[k] - edge * W - edge;
                        for (int j = 0; j < span; j++, o += W) for (int m = 0; m < span; m++, c++) s += share[c] * full[o + m];
                        to[k] = rim ? s : v[k] * (1 + trust[at[k]]) - s;
                    }
                });
            };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (known[y * w + x] > 0) full[(y + edge) * W + x + edge] = known[y * w + x];
            times(null, base0, true);
            Array.Clear(full, 0, full.Length);
            for (int k = 0; k < count; k++) X[k] = start[at[k]];
            times(X, A, false);
            double was = 0;
            for (int k = 0; k < count; k++) { int i = at[k]; E[k] = trust[i] * mask[i] + base0[k] - A[k]; float z = E[k] / (1 + trust[i]); D[k] = z; was += (double)E[k] * z; }
            double first = was;
            for (int t = 0; t < rounds && was > first * 1e-5 && was > 1e-9; t++)
            {
                times(D, A, false);
                double down = 0, now = 0;
                for (int k = 0; k < count; k++) down += (double)D[k] * A[k];
                float step = (float)(was / Math.Max(1e-20, down));
                for (int k = 0; k < count; k++) { X[k] += step * D[k]; E[k] -= step * A[k]; now += (double)E[k] * E[k] / (1 + trust[at[k]]); }
                float turn = (float)(now / was);
                for (int k = 0; k < count; k++) D[k] = E[k] / (1 + trust[at[k]]) + turn * D[k];
                was = now;
            }
            for (int k = 0; k < count; k++) result[at[k]] = X[k];
            return result;
        }

        static float[] Known(float[] mask, int w, int h, int reach)
        {
            int n = w * h;
            float[] sure = new float[n], empty = new float[n], soft = Plane.Soft(mask, w, h, Math.Max(1, reach * 0.6)), k = new float[n];
            for (int i = 0; i < n; i++) { sure[i] = mask[i] > 0.93f ? 1 : 0; empty[i] = mask[i] < 0.06f ? 1 : 0; }
            float[] a = Plane.Box(sure, w, h, reach), b = Plane.Box(empty, w, h, reach);
            for (int i = 0; i < n; i++) k[i] = a[i] > 0.999f ? 1 : b[i] > 0.999f ? 0 : -1;
            return k;
        }

        static float[] Trust(float[] m, int w, int h, int reach)
        {
            float[] t = new float[m.Length];
            for (int i = 0; i < t.Length; i++) t[i] = 4 * m[i] * (1 - m[i]);
            t = Plane.Box(t, w, h, reach);
            for (int i = 0; i < t.Length; i++) { float q = Math.Max(0, Math.Min(1, (t[i] - 0.22f) / 0.3f)); t[i] = 0.004f + 0.2f * (1 - q) * (1 - q); }
            return t;
        }

        public static float[] Alpha(Photo p, float[] mask)
        {
            const int most = 1500;
            int side = Math.Max(p.W, p.H);
            Photo s = p.Within(most);
            int w = s.W, h = s.H;
            float[] m = Plane.Size(mask, p.W, p.H, w, h);
            float[][] c = { Codes(s.R), Codes(s.G), Codes(s.B) };
            if (side < most) for (int i = 0; i < 3; i++) c[i] = Plane.Soft(c[i], w, h, 0.8);
            int W, H;
            float[] half = Plane.Less(m, w, h, 2, out W, out H);
            float[][] hc = { Plane.Less(c[0], w, h, 2, out W, out H), Plane.Less(c[1], w, h, 2, out W, out H), Plane.Less(c[2], w, h, 2, out W, out H) };
            int reach = Math.Max(3, Math.Max(w, h) / 170);
            float[] a = Solve(hc, half, Known(half, W, H, Math.Max(2, reach / 2)), half, Trust(half, W, H, reach), W, H, 2, 2e-5, 40), up = new float[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) up[y * w + x] = Plane.At(a, W, H, (x + 0.5) / 2 - 0.5, (y + 0.5) / 2 - 0.5);
            a = Plane.Soft(Solve(c, up, Known(m, w, h, reach), m, Trust(m, w, h, reach * 2), w, h, 1, 1.5e-5, 24), w, h, 0.45);
            for (int i = 0; i < a.Length; i++) a[i] = Math.Max(0, Math.Min(1, (a[i] - 0.06f) / 0.9f));
            if (w == p.W && h == p.H) return a;
            float[] light = p.Light(), full = new float[p.W * p.H];
            Photo.Rows(p.H, delegate(int y0, int y1) { for (int y = y0; y < y1; y++) for (int x = 0; x < p.W; x++) { int i = y * p.W + x; full[i] = Plane.At(a, w, h, (x + 0.5) * w / p.W - 0.5, (y + 0.5) * h / p.H - 0.5); light[i] = Photo.Code(light[i]) / 255; } });
            float[] sharp = Plane.Follow(light, full, p.W, p.H, Math.Max(2, side / most * 2), 2e-4);
            Photo.Rows(p.H, delegate(int y0, int y1) { for (int i = y0 * p.W; i < y1 * p.W; i++) { float q = full[i]; full[i] = q <= 0.004f ? 0 : q >= 0.996f ? 1 : Math.Max(0, Math.Min(1, q + (sharp[i] - q) * 0.8f)); } });
            return full;
        }

        static float[] Codes(float[] p) { float[] r = new float[p.Length]; for (int i = 0; i < p.Length; i++) r[i] = Photo.Code(p[i]) / 255; return r; }

        static float[] Near(float[] p, int w, int h, int W, int H)
        {
            float[] r = new float[W * H];
            for (int y = 0; y < H; y++) { int o = Math.Min(h - 1, y * h / H) * w; for (int x = 0; x < W; x++) r[y * W + x] = p[o + Math.Min(w - 1, x * w / W)]; }
            return r;
        }

        public static void Pure(Photo p, float[] alpha)
        {
            int levels = (int)Math.Ceiling(Math.Log(Math.Max(p.W, p.H), 2));
            float[][] f = { new float[1], new float[1], new float[1] }, b = { new float[1], new float[1], new float[1] };
            int pw = 1, ph = 1;
            for (int l = 0; l <= levels; l++)
            {
                int w = l == levels ? p.W : Math.Max(1, (int)Math.Round(Math.Pow(p.W, (double)l / levels))), h = l == levels ? p.H : Math.Max(1, (int)Math.Round(Math.Pow(p.H, (double)l / levels)));
                float[] a = l == levels ? alpha : Near(alpha, p.W, p.H, w, h);
                float[][] c = { l == levels ? p.R : Near(p.R, p.W, p.H, w, h), l == levels ? p.G : Near(p.G, p.W, p.H, w, h), l == levels ? p.B : Near(p.B, p.W, p.H, w, h) };
                for (int k = 0; k < 3; k++) { f[k] = Near(f[k], pw, ph, w, h); b[k] = Near(b[k], pw, ph, w, h); }
                int rounds = Math.Max(w, h) <= 32 ? 10 : 2;
                bool[] skip = null;
                if (w * h > 60000)
                {
                    float[] part = new float[w * h];
                    for (int i = 0; i < part.Length; i++) part[i] = a[i] > 0.001f && a[i] < 0.9999f ? 1 : 0;
                    part = Plane.Box(part, w, h, 3);
                    skip = new bool[w * h];
                    for (int i = 0; i < part.Length; i++) if (part[i] <= 0) { skip[i] = true; for (int k = 0; k < 3; k++) { f[k][i] = c[k][i]; b[k][i] = c[k][i]; } }
                }
                for (int t = 0; t < rounds; t++)
                {
                    float[][] fo = { (float[])f[0].Clone(), (float[])f[1].Clone(), (float[])f[2].Clone() }, bo = { (float[])b[0].Clone(), (float[])b[1].Clone(), (float[])b[2].Clone() };
                    Photo.Rows(h, delegate(int y0, int y1)
                    {
                        for (int y = y0; y < y1; y++)
                            for (int x = 0; x < w; x++)
                            {
                                int i = y * w + x;
                                if (skip != null && skip[i]) continue;
                                float q = a[i], z = 1 - q;
                                if (q >= 0.9999f) { for (int k = 0; k < 3; k++) f[k][i] = c[k][i]; if (l == levels) continue; }
                                float a00 = q * q, a01 = q * z, a11 = z * z;
                                float n0 = 0, n1 = 0, n2 = 0, g0 = 0, g1 = 0, g2 = 0;
                                for (int j = 0; j < 4; j++)
                                {
                                    int nx = Math.Max(0, Math.Min(w - 1, x + (j == 0 ? -1 : j == 1 ? 1 : 0))), ny = Math.Max(0, Math.Min(h - 1, y + (j == 2 ? -1 : j == 3 ? 1 : 0))), o = ny * w + nx;
                                    float d = 1e-5f + Math.Abs(q - a[o]);
                                    a00 += d; a11 += d;
                                    n0 += d * fo[0][o]; n1 += d * fo[1][o]; n2 += d * fo[2][o];
                                    g0 += d * bo[0][o]; g1 += d * bo[1][o]; g2 += d * bo[2][o];
                                }
                                float det = 1 / (a00 * a11 - a01 * a01);
                                for (int k = 0; k < 3; k++)
                                {
                                    float v = c[k][i], u = q * v + (k == 0 ? n0 : k == 1 ? n1 : n2), s = z * v + (k == 0 ? g0 : k == 1 ? g1 : g2);
                                    f[k][i] = Math.Max(0, Math.Min(1, det * (a11 * u - a01 * s)));
                                    b[k][i] = Math.Max(0, Math.Min(1, det * (a00 * s - a01 * u)));
                                }
                            }
                    });
                }
                pw = w; ph = h;
            }
            p.R = f[0]; p.G = f[1]; p.B = f[2];
        }

        public sealed class Piece { public int Id, Count, X0 = int.MaxValue, Y0 = int.MaxValue, X1 = -1, Y1 = -1; }

        public static int[] Pieces(float[] mask, int w, int h, float line, List<Piece> found)
        {
            int[] name = new int[w * h];
            Stack<int> s = new Stack<int>();
            for (int i = 0; i < name.Length; i++)
            {
                if (name[i] != 0 || mask[i] < line) continue;
                Piece p = new Piece { Id = found.Count + 1 };
                found.Add(p);
                name[i] = p.Id;
                s.Push(i);
                while (s.Count > 0)
                {
                    int q = s.Pop(), x = q % w, y = q / w;
                    p.Count++;
                    if (x < p.X0) p.X0 = x;
                    if (x > p.X1) p.X1 = x;
                    if (y < p.Y0) p.Y0 = y;
                    if (y > p.Y1) p.Y1 = y;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            int o = ny * w + nx;
                            if (name[o] == 0 && mask[o] >= line) { name[o] = p.Id; s.Push(o); }
                        }
                }
            }
            return name;
        }
    }
}
