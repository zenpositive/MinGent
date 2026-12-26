using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace MinGent
{
    sealed class Gray
    {
        public int W, H;
        public float[] P;
        public Gray Half;

        public static Gray Of(Bitmap f, int rotation, int most, int levels)
        {
            bool turn = rotation == 90 || rotation == 270;
            int sw = f.Width, sh = f.Height, w = turn ? sh : sw, h = turn ? sw : sh;
            double k = Math.Max(1, Math.Max(w, h) / (double)most);
            Gray g = new Gray { W = Math.Max(8, (int)Math.Round(w / k)), H = Math.Max(8, (int)Math.Round(h / k)) };
            g.P = new float[g.W * g.H];
            BitmapData d = f.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                int n = Math.Max(1, Math.Min(4, (int)Math.Round(k)));
                int[][] rows = new int[sh][];
                double fx = w / (double)g.W, fy = h / (double)g.H;
                for (int y = 0; y < g.H; y++)
                    for (int x = 0; x < g.W; x++)
                    {
                        int sum = 0;
                        for (int j = 0; j < n; j++)
                            for (int i = 0; i < n; i++)
                            {
                                int ux = Math.Min(w - 1, (int)((x + (i + 0.5) / n) * fx)), uy = Math.Min(h - 1, (int)((y + (j + 0.5) / n) * fy));
                                int px = rotation == 90 ? sw - 1 - uy : rotation == 270 ? uy : rotation == 180 ? sw - 1 - ux : ux, py = rotation == 90 ? ux : rotation == 270 ? sh - 1 - ux : rotation == 180 ? sh - 1 - uy : uy;
                                int[] row = rows[py];
                                if (row == null) { row = rows[py] = new int[sw]; Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)py * d.Stride), row, 0, sw); }
                                int c = row[px];
                                sum += (c >> 16 & 255) * 54 + (c >> 8 & 255) * 183 + (c & 255) * 19;
                            }
                        g.P[y * g.W + x] = sum / (256f * n * n);
                    }
            }
            finally { f.UnlockBits(d); }
            g.Down(levels);
            return g;
        }

        public void Down(int levels)
        {
            if (levels < 2 || W < 40 || H < 40) return;
            Gray s = new Gray { W = W / 2, H = H / 2 };
            s.P = new float[s.W * s.H];
            for (int y = 0; y < s.H; y++)
                for (int x = 0; x < s.W; x++)
                {
                    int a = 2 * y * W + 2 * x;
                    s.P[y * s.W + x] = (P[a] + P[a + 1] + P[a + W] + P[a + W + 1]) * 0.25f;
                }
            Half = s;
            s.Down(levels - 1);
        }
    }

    static class Drift
    {
        const int R = 7;

        public static List<float[]> Points(Gray g, double x0, double y0, double x1, double y1, int most)
        {
            List<float[]> l = new List<float[]>();
            int a = Math.Max(R + 2, (int)x0), b = Math.Max(R + 2, (int)y0), c = Math.Min(g.W - R - 3, (int)x1), d = Math.Min(g.H - R - 3, (int)y1);
            if (c - a < 4 || d - b < 4) return l;
            double cell = Math.Max(4, Math.Sqrt((c - a) * (double)(d - b) / most));
            float[] p = g.P;
            int W = g.W;
            for (double cy = b; cy < d; cy += cell)
                for (double cx = a; cx < c; cx += cell)
                {
                    float best = 0;
                    int bx = 0, by = 0, step = Math.Max(2, (int)(cell / 7));
                    for (int y = (int)cy; y < Math.Min(d, cy + cell); y += step)
                        for (int x = (int)cx; x < Math.Min(c, cx + cell); x += step)
                        {
                            float xx = 0, yy = 0, xy = 0;
                            for (int j = -3; j <= 3; j++)
                                for (int i = -3, q = (y + j) * W + x - 3; i <= 3; i++, q++)
                                {
                                    float gx = p[q + 1] - p[q - 1], gy = p[q + W] - p[q - W];
                                    xx += gx * gx; yy += gy * gy; xy += gx * gy;
                                }
                            float half = (xx + yy) / 2, e = half - (float)Math.Sqrt(Math.Max(0, (xx - yy) * (xx - yy) / 4 + xy * xy));
                            if (e > best) { best = e; bx = x; by = y; }
                        }
                    if (best > 900) l.Add(new[] { bx, by, best });
                }
            if (l.Count > most) { l.Sort(delegate(float[] m, float[] n) { return n[2].CompareTo(m[2]); }); l.RemoveRange(most, l.Count - most); }
            return l;
        }

        static bool Step(Gray a, Gray b, float x, float y, ref float u, ref float v, out float off)
        {
            off = 99;
            int W = a.W, side = 2 * R + 1;
            if (x < R + 1 || y < R + 1 || x > a.W - R - 3 || y > a.H - R - 3) return false;
            int ix = (int)x, iy = (int)y;
            float fx = x - ix, fy = y - iy, w00 = (1 - fx) * (1 - fy), w01 = fx * (1 - fy), w10 = (1 - fx) * fy, w11 = fx * fy;
            float[] t = new float[side * side], gx = new float[side * side], gy = new float[side * side], p = a.P, o = b.P;
            float xx = 0, yy = 0, xy = 0;
            for (int j = 0, k = 0; j < side; j++)
                for (int i = 0, q = (iy - R + j) * W + ix - R; i < side; i++, k++, q++)
                {
                    t[k] = p[q] * w00 + p[q + 1] * w01 + p[q + W] * w10 + p[q + W + 1] * w11;
                    float r = p[q + 1] * w00 + p[q + 2] * w01 + p[q + W + 1] * w10 + p[q + W + 2] * w11, l = p[q - 1] * w00 + p[q] * w01 + p[q + W - 1] * w10 + p[q + W] * w11;
                    float d = p[q + W] * w00 + p[q + W + 1] * w01 + (iy - R + j + 2 < a.H ? p[q + 2 * W] * w10 + p[q + 2 * W + 1] * w11 : p[q + W] * w10 + p[q + W + 1] * w11), n = p[q - W] * w00 + p[q - W + 1] * w01 + p[q] * w10 + p[q + 1] * w11;
                    gx[k] = (r - l) * 0.5f; gy[k] = (d - n) * 0.5f;
                    xx += gx[k] * gx[k]; yy += gy[k] * gy[k]; xy += gx[k] * gy[k];
                }
            float det = xx * yy - xy * xy;
            if (det < 1e-3f || (xx + yy) / 2 - Math.Sqrt((xx - yy) * (xx - yy) / 4 + xy * xy) < 12) return false;
            for (int it = 0; it < 14; it++)
            {
                float X = x + u, Y = y + v;
                if (X < R + 1 || Y < R + 1 || X > b.W - R - 3 || Y > b.H - R - 3) return false;
                int jx = (int)X, jy = (int)Y;
                float hx = X - jx, hy = Y - jy, v00 = (1 - hx) * (1 - hy), v01 = hx * (1 - hy), v10 = (1 - hx) * hy, v11 = hx * hy, ex = 0, ey = 0, bad = 0;
                for (int j = 0, k = 0; j < side; j++)
                    for (int i = 0, q = (jy - R + j) * b.W + jx - R; i < side; i++, k++, q++)
                    {
                        float e = t[k] - (o[q] * v00 + o[q + 1] * v01 + o[q + b.W] * v10 + o[q + b.W + 1] * v11);
                        ex += e * gx[k]; ey += e * gy[k]; bad += e < 0 ? -e : e;
                    }
                off = bad / (side * side);
                float du = (yy * ex - xy * ey) / det, dv = (xx * ey - xy * ex) / det;
                u += du; v += dv;
                if (du * du + dv * dv < 0.0009f) break;
            }
            return true;
        }

        public static bool Follow(Gray a, Gray b, float x, float y, out float u, out float v, out float off)
        {
            List<Gray> la = new List<Gray>(), lb = new List<Gray>();
            for (Gray g = a; g != null; g = g.Half) la.Add(g);
            for (Gray g = b; g != null; g = g.Half) lb.Add(g);
            u = v = 0; off = 99;
            bool ok = false;
            for (int k = Math.Min(la.Count, lb.Count) - 1; k >= 0; k--)
            {
                float s = 1f / (1 << k), pu = u, pv = v;
                ok = Step(la[k], lb[k], x * s, y * s, ref u, ref v, out off);
                if (!ok) { u = pu; v = pv; }
                if (k > 0) { u *= 2; v *= 2; }
            }
            return ok && off < 22;
        }

        public static double[] Fit(List<float[]> l, double near, out int held)
        {
            held = 0;
            if (l.Count < 3) return null;
            Random pick = new Random(7);
            double[] best = null;
            for (int it = 0; it < 90; it++)
            {
                float[] p = l[pick.Next(l.Count)], q = l[pick.Next(l.Count)];
                double dx = q[0] - p[0], dy = q[1] - p[1], len = dx * dx + dy * dy;
                if (len < 64) continue;
                double ex = q[2] - p[2], ey = q[3] - p[3], a = (dx * ex + dy * ey) / len, b = (dx * ey - dy * ex) / len;
                if (a < 0.7 || a > 1.4 || Math.Abs(b) > 0.35) continue;
                double[] m = { a, b, p[2] - a * p[0] + b * p[1], p[3] - b * p[0] - a * p[1] };
                int n = 0;
                foreach (float[] o in l) if (Miss(m, o) < near) n++;
                if (n > held) { held = n; best = m; }
            }
            if (best == null || held < 3) return null;
            for (int round = 0; round < 3; round++)
            {
                double n = 0, px = 0, py = 0, qx = 0, qy = 0;
                foreach (float[] o in l) if (Miss(best, o) < near) { n++; px += o[0]; py += o[1]; qx += o[2]; qy += o[3]; }
                if (n < 3) return best;
                px /= n; py /= n; qx /= n; qy /= n;
                double s = 0, c = 0, d = 0;
                foreach (float[] o in l) if (Miss(best, o) < near) { double x = o[0] - px, y = o[1] - py, X = o[2] - qx, Y = o[3] - qy; s += x * x + y * y; c += x * X + y * Y; d += x * Y - y * X; }
                if (s < 1e-6) return best;
                double a = c / s, b = d / s;
                best = new[] { a, b, qx - a * px + b * py, qy - b * px - a * py };
                held = (int)n;
            }
            return best;
        }

        static double Miss(double[] m, float[] o)
        {
            double x = m[0] * o[0] - m[1] * o[1] + m[2] - o[2], y = m[1] * o[0] + m[0] * o[1] + m[3] - o[3];
            return Math.Sqrt(x * x + y * y);
        }

        public static double[] Between(Gray a, Gray b)
        {
            List<float[]> pairs = new List<float[]>();
            foreach (float[] p in Points(a, 0, 0, a.W, a.H, 90))
            {
                float u, v, off;
                if (Follow(a, b, p[0], p[1], out u, out v, out off)) pairs.Add(new[] { p[0], p[1], p[0] + u, p[1] + v });
            }
            int held;
            double[] m = Fit(pairs, 1.1, out held);
            return m == null || held < 6 || held < pairs.Count * 0.25 ? null : m;
        }

        public static double Alike(float[] patch, int side, Gray g, double cx, double cy, double w, double h)
        {
            double sa = 0, sb = 0, aa = 0, bb = 0, ab = 0;
            int n = 0;
            for (int j = 0; j < side; j++)
                for (int i = 0; i < side; i++)
                {
                    double x = cx + ((i + 0.5) / side - 0.5) * w, y = cy + ((j + 0.5) / side - 0.5) * h;
                    if (x < 0 || y < 0 || x > g.W - 2 || y > g.H - 2) continue;
                    int ix = (int)x, iy = (int)y;
                    double fx = x - ix, fy = y - iy, v = (g.P[iy * g.W + ix] * (1 - fx) + g.P[iy * g.W + ix + 1] * fx) * (1 - fy) + (g.P[(iy + 1) * g.W + ix] * (1 - fx) + g.P[(iy + 1) * g.W + ix + 1] * fx) * fy, a = patch[j * side + i];
                    sa += a; sb += v; aa += a * a; bb += v * v; ab += a * v; n++;
                }
            if (n < side * side / 3) return 0;
            double va = aa - sa * sa / n, vb = bb - sb * sb / n;
            return va < 1 || vb < 1 ? 0 : (ab - sa * sb / n) / Math.Sqrt(va * vb);
        }

        public static float[] Patch(Gray g, double cx, double cy, double w, double h, int side)
        {
            float[] p = new float[side * side];
            for (int j = 0; j < side; j++)
                for (int i = 0; i < side; i++)
                {
                    double x = Math.Max(0, Math.Min(g.W - 1, cx + ((i + 0.5) / side - 0.5) * w)), y = Math.Max(0, Math.Min(g.H - 1, cy + ((j + 0.5) / side - 0.5) * h));
                    p[j * side + i] = g.P[(int)y * g.W + (int)x];
                }
            return p;
        }
    }

    sealed class Hidden
    {
        public string What = "", How = "blur";
        public double[] Box;
        public double At = -1, From = -1, To = -1;
        public bool Stays;
        public Patch Patch;
        public string Op = "";
        public readonly List<double[][]> Ways = new List<double[][]>();

        public string Spec { get { return What + How + Op + (Box == null ? "" : string.Join(",", Array.ConvertAll(Box, delegate(double d) { return d.ToString("0.####", CultureInfo.InvariantCulture); }))) + "@" + At.ToString("0.###", CultureInfo.InvariantCulture) + "/" + From.ToString("0.###", CultureInfo.InvariantCulture) + "/" + To.ToString("0.###", CultureInfo.InvariantCulture) + Stays; } }
    }

    delegate Gray Looking(double t, int most, bool people, out double when, out List<double[]> faces);

    sealed class Touch
    {
        public bool Steady;
        public double Zoom = 1, Shake;
        public List<Hidden> Hides = new List<Hidden>();
        public Hidden Led;
        public Retouch Fix;
        public readonly List<string> Told = new List<string>();
        double[] times;
        double[][] warp;
        Bitmap work, other;

        public bool Draws { get { return Steady || Hides.Count > 0 || Fix != null; } }
        public bool Any { get { return Draws || Led != null; } }
        public string Spec { get { return (Steady ? "s" : "") + (Fix == null ? "" : Fix.Spec) + (Led == null ? "" : "L" + Led.Spec) + string.Join("|", Hides.ConvertAll(delegate(Hidden h) { return h.Spec; }).ToArray()); } }

        public Touch Same() { Touch t = (Touch)MemberwiseClone(); t.work = t.other = null; if (Fix != null) t.Fix = Fix.Same(); return t; }

        const int Side = 24;

        sealed class Seen
        {
            public double T;
            public int W, H;
            public byte[] P;
            public List<double[]> Faces;

            public Gray Full(int levels)
            {
                Gray g = new Gray { W = W, H = H, P = new float[P.Length] };
                for (int i = 0; i < P.Length; i++) g.P[i] = P[i];
                g.Down(levels);
                return g;
            }
        }

        sealed class Film
        {
            readonly List<Seen> l;
            readonly Dictionary<int, Gray> near = new Dictionary<int, Gray>();
            public Film(List<Seen> l) { this.l = l; }
            public int Count { get { return l.Count; } }
            public double T(int i) { return l[i].T; }
            public int W { get { return l[0].W; } }
            public int H { get { return l[0].H; } }
            public List<double[]> Faces(int i) { return l[i].Faces; }

            public Gray this[int i]
            {
                get
                {
                    Gray g;
                    if (near.TryGetValue(i, out g)) return g;
                    if (near.Count > 5) near.Clear();
                    return near[i] = l[i].Full(3);
                }
            }
        }

        public void Study(Looking look, double from, double length, double fps, Func<bool> stop, Action<string> phase, Action finish = null)
        {
            List<Hidden> loose = Hides.FindAll(delegate(Hidden h) { return h.Ways.Count == 0; });
            if (!Steady && Led == null && loose.Count == 0) return;
            bool track = loose.Count > 0 || Led != null, people = Led != null && Led.What == "faces" || loose.Exists(delegate(Hidden h) { return h.What == "faces"; });
            double rate = Math.Max(4, Math.Min(Steady ? 60 : 30, fps > 0 ? fps : 30)), held = Math.Min(30, rate);
            int most = 480;
            const double Room = 3.4e8;
            if (track && length * held * 135000 > Room) { held = Math.Max(10, Room / 135000 / length); if (length * held * 135000 > Room) { most = 320; held = Math.Max(2, Math.Min(held, Room / 60000 / length)); } if (!Steady) rate = held; }
            double step = 1 / rate, next = from, seek = from;
            List<Seen> seen = new List<Seen>();
            List<double> ts = new List<double>();
            List<double[]> path = new List<double[]>();
            Gray last = null;
            double x = 0, y = 0, turn = 0, size = 0;
            int lost = 0, n = 0, all = Math.Max(1, (int)Math.Ceiling(length * rate));
            for (double t = from; t <= from + length + step * 0.5; t += step)
            {
                if (stop()) return;
                double when;
                List<double[]> faces;
                bool met = people && t >= seek - 1e-6;
                Gray g = look(t, most, met, out when, out faces);
                if (g == null) break;
                if (n++ % 30 == 0) phase((people ? "Looking for faces" : Steady ? "Finding out how it shakes" : "Following it through the recording") + " (" + Math.Min(99, 100 * n / all) + "%)");
                if (ts.Count > 0 && when <= ts[ts.Count - 1] + 1e-6 && !met) continue;
                if (met) seek = t + 0.27;
                bool same = ts.Count > 0 && when <= ts[ts.Count - 1] + 1e-6;
                if (Steady && !same)
                {
                    double[] m = last == null ? null : Drift.Between(last, g);
                    if (m != null)
                    {
                        double cx = g.W / 2.0, cy = g.H / 2.0;
                        x += m[0] * cx - m[1] * cy + m[2] - cx; y += m[1] * cx + m[0] * cy + m[3] - cy;
                        turn += Math.Atan2(m[1], m[0]); size += Math.Log(Math.Sqrt(m[0] * m[0] + m[1] * m[1]));
                    }
                    else if (last != null) lost++;
                    path.Add(new[] { x / g.W, y / g.W, turn, size });
                    ts.Add(when);
                }
                else if (!same) ts.Add(when);
                if (track && (t >= next - 1e-6 || met))
                {
                    Seen k = seen.Count > 0 && same ? seen[seen.Count - 1] : null;
                    if (k == null)
                    {
                        k = new Seen { T = when, W = g.W, H = g.H, P = new byte[g.P.Length] };
                        for (int i = 0; i < k.P.Length; i++) k.P[i] = (byte)Math.Max(0, Math.Min(255, g.P[i] + 0.5f));
                        seen.Add(k);
                        while (next <= t + 1e-6) next += 1 / held;
                    }
                    if (met && k.Faces == null) k.Faces = faces;
                }
                if (Steady) last = g;
            }
            if (finish != null) finish();
            if (Steady && path.Count > 2) { times = ts.ToArray(); Calm(path.ToArray(), last.W, last.H, lost); }
            if (seen.Count == 0) return;
            Film film = new Film(seen);
            phase("Following it through the recording");
            if (people)
            {
                List<double[][]> tracks = People(film, stop, loose.Exists(delegate(Hidden h) { return h.What == "faces"; }));
                foreach (Hidden h in loose) if (h.What == "faces") foreach (double[][] w in tracks) h.Ways.Add(Between(w, h.From, h.To));
                if (Led != null && Led.What == "faces") { double[][] one = Leading(tracks, film); if (one != null) Led.Ways.Add(one); }
            }
            foreach (Hidden h in loose) { if (stop()) return; if (h.What != "faces") Follow(h, film, true); }
            if (Led != null && Led.What != "faces") Follow(Led, film, false);
        }

        void Calm(double[][] c, double W, double H, int lost)
        {
            int n = c.Length;
            double step = Math.Max(0.005, (times[n - 1] - times[0]) / Math.Max(1, n - 1));
            double[][] p = new double[n][];
            for (int i = 0; i < n; i++) p[i] = (double[])c[i].Clone();
            double shake = 0;
            int reach = Math.Max(1, (int)Math.Round(0.12 / step));
            for (int i = reach; i + reach < n; i++) shake += Math.Abs(2 * c[i][0] - c[i - reach][0] - c[i + reach][0]) + Math.Abs(2 * c[i][1] - c[i - reach][1] - c[i + reach][1]);
            Shake = shake /= Math.Max(1, n - 2 * reach);
            if (shake < 0.0004 && lost < n * 0.7) { Told.Add("it hardly shakes, so it is left as it was"); return; }
            if (lost > n * 0.4) Told.Add("the picture moves too fast, or has too little in it, to steady it well");
            double room = Math.Max(0.015, Math.Min(0.05, shake * 7)), tilt = Math.Max(0.006, Math.Min(0.03, shake * 4));
            double[] most = { room, room * 1.1 * H / W, tilt, tilt * 0.6 };
            int wide = Math.Max(2, (int)Math.Round(0.5 / step));
            for (int round = 0; round < 24; round++)
                for (int k = 0; k < 4; k++)
                {
                    double[] sums = new double[n + 1];
                    for (int i = 0; i < n; i++) sums[i + 1] = sums[i] + p[i][k];
                    for (int i = 0; i < n; i++)
                    {
                        int r = Math.Min(wide, Math.Min(i, n - 1 - i));
                        double v = (sums[i + r + 1] - sums[i - r]) / (2 * r + 1);
                        p[i][k] = Math.Max(c[i][k] - most[k], Math.Min(c[i][k] + most[k], v));
                    }
                }
            int soft = Math.Max(1, (int)Math.Round(0.13 / step));
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < 4; k++)
                {
                    double[] sums = new double[n + 1];
                    for (int i = 0; i < n; i++) sums[i + 1] = sums[i] + p[i][k];
                    for (int i = 0; i < n; i++) { int r = Math.Min(soft, Math.Min(i, n - 1 - i)); p[i][k] = (sums[i + r + 1] - sums[i - r]) / (2 * r + 1); }
                }
            warp = new double[n][];
            double ar = W / H, need = 0;
            for (int i = 0; i < n; i++)
            {
                double dx = p[i][0] - c[i][0], dy = p[i][1] - c[i][1], da = p[i][2] - c[i][2], ds = p[i][3] - c[i][3];
                warp[i] = new[] { dx, dy, da, ds };
                double side = Math.Abs(dx) + Math.Abs(Math.Sin(da)) / ar / 2 + Math.Max(0, -ds) / 2, up = Math.Abs(dy) * ar + Math.Abs(Math.Sin(da)) * ar / 2 + Math.Max(0, -ds) / 2;
                need = Math.Max(need, Math.Max(side, up));
            }
            Zoom = Math.Min(1.25, 1 / Math.Max(0.5, 1 - 2 * need) + 0.004);
            Told.Add("steadied; " + Math.Max(1, Math.Round((1 - 1 / Zoom) * 100)) + " % of the picture around it had to go for that");
        }

        double[] Now(double t)
        {
            int a = 0, b = times.Length - 1;
            while (b - a > 1) { int m = (a + b) / 2; if (times[m] <= t) a = m; else b = m; }
            double p = b == a ? 0 : Math.Max(0, Math.Min(1, (t - times[a]) / Math.Max(1e-6, times[b] - times[a])));
            double[] r = new double[4];
            for (int k = 0; k < 4; k++) r[k] = warp[a][k] + (warp[b][k] - warp[a][k]) * p;
            return r;
        }

        static double[][] Between(double[][] way, double from, double to)
        {
            return from < 0 && to < 0 ? way : Array.FindAll(way, delegate(double[] b) { return (from < 0 || b[0] >= from - 0.02) && (to < 0 || b[0] <= to + 0.02); });
        }

        void Follow(Hidden h, Film film, bool hide)
        {
            int n = film.Count, start = 0, W = film.W, H = film.H;
            double wish = h.At < 0 ? film.T(0) : h.At;
            for (int i = 1; i < n; i++) if (Math.Abs(film.T(i) - wish) < Math.Abs(film.T(start) - wish)) start = i;
            double[] box = { (h.Box[0] + h.Box[2] / 2) * W, (h.Box[1] + h.Box[3] / 2) * H, h.Box[2] * W, h.Box[3] * H };
            double[][] way = new double[n][];
            way[start] = box;
            if (h.Stays) for (int i = 0; i < n; i++) way[i] = box;
            else
            {
                int a = Chase(film, way, start, 1), b = Chase(film, way, start, -1);
                string what = hide ? "what is hidden" : "what it follows";
                if (a < n - 1 && (h.To < 0 || film.T(a) < h.To - 0.3)) Told.Add(what + " went out of sight at " + Clock(film.T(a)) + " of the recording; if it comes back, give it a second box from there");
                if (b > 0 && (h.From < 0 || film.T(b) > h.From + 0.3)) Told.Add(what + " isn't found before " + Clock(film.T(b)) + " of the recording");
            }
            double[][] calm = Calmer(way, film, 0);
            h.Ways.Add(Between(calm, h.From, h.To));
        }

        static string Clock(double s) { return (int)s / 60 + ":" + (s % 60).ToString("00.0", CultureInfo.InvariantCulture); }

        static double[] Moved(double[] m, double[] b)
        {
            double s = Math.Max(0.94, Math.Min(1.06, Math.Sqrt(m[0] * m[0] + m[1] * m[1])));
            return new[] { m[0] * b[0] - m[1] * b[1] + m[2], m[1] * b[0] + m[0] * b[1] + m[3], b[2] * s, b[3] * s };
        }

        static double Like(float[] key, float[] born, Gray g, double[] b) { return Math.Max(Drift.Alike(key, Side, g, b[0], b[1], b[2], b[3]), Drift.Alike(born, Side, g, b[0], b[1], b[2], b[3])); }

        static int Chase(Film film, double[][] way, int start, int dir)
        {
            double[] b = (double[])way[start].Clone();
            Gray first = film[start];
            float[] key = Drift.Patch(first, b[0], b[1], b[2], b[3], Side), born = (float[])key.Clone();
            double rests = 0.5;
            int bad = 0, end = start, gone = -1;
            for (int i = start + dir; i >= 0 && i < film.Count; i += dir)
            {
                Gray a = film[i - dir], g = film[i];
                double[] all = Drift.Between(a, g), with = all == null ? null : Moved(all, b), own = null;
                double px = Math.Max(3, b[2] * 0.1), py = Math.Max(3, b[3] * 0.1);
                List<float[]> pairs = new List<float[]>();
                foreach (float[] p in Drift.Points(a, b[0] - b[2] / 2 - px, b[1] - b[3] / 2 - py, b[0] + b[2] / 2 + px, b[1] + b[3] / 2 + py, 40))
                {
                    float u, v, off;
                    if (Drift.Follow(a, g, p[0], p[1], out u, out v, out off)) pairs.Add(new[] { p[0], p[1], p[0] + u, p[1] + v });
                }
                int held;
                double[] m = Drift.Fit(pairs, 1.4, out held);
                if (m != null && held >= 4 && held > pairs.Count * 0.35) own = Moved(m, b);
                else if (pairs.Count > 0)
                {
                    List<float> us = new List<float>(), vs = new List<float>();
                    foreach (float[] p in pairs) { us.Add(p[2] - p[0]); vs.Add(p[3] - p[1]); }
                    us.Sort(); vs.Sort();
                    own = new[] { b[0] + us[us.Count / 2], b[1] + vs[vs.Count / 2], b[2], b[3] };
                }
                double least = Math.Min(b[2], b[3]);
                bool trust = false;
                if (with == null) b = own ?? b;
                else if (own == null) { b = with; trust = rests > 0.7; }
                else
                {
                    double apart = Math.Sqrt((own[0] - with[0]) * (own[0] - with[0]) + (own[1] - with[1]) * (own[1] - with[1]));
                    bool same = apart < Math.Max(0.7, least * 0.02);
                    double sw = Like(key, born, g, with), so = Like(key, born, g, own);
                    if (same) b = so >= sw ? own : with;
                    else if (rests > 0.7 && sw + 0.25 > so) { b = with; trust = true; }
                    else b = sw + (rests - 0.5) * 0.5 > so ? with : own;
                    rests = rests * 0.94 + (same ? 0.06 : 0);
                }
                double like = Like(key, born, g, b);
                if (rests > 0.7 && like < 0.6) trust = true;
                if (!trust && like < 0.9)
                {
                    double best = like, r = Math.Max(3, least * (like < 0.6 ? 0.6 : 0.25));
                    double[] at = b;
                    int k0 = like < 0.6 ? 7 : 4;
                    if (rests > 0.7) r = Math.Max(2, least * 0.06);
                    for (int j = -k0; j <= k0; j++)
                        for (int k = -k0; k <= k0; k++)
                        {
                            double[] c = { b[0] + k * r / k0, b[1] + j * r / k0, b[2], b[3] };
                            double v = Drift.Alike(key, Side, g, c[0], c[1], c[2], c[3]);
                            if (v > best + 0.02) { best = v; at = c; }
                        }
                    b = at; like = best;
                    if (with != null && like > 0.55 && Math.Sqrt((b[0] - with[0]) * (b[0] - with[0]) + (b[1] - with[1]) * (b[1] - with[1])) > Math.Max(1.5, least * 0.06)) rests *= 0.8;
                }
                if (b[0] < -b[2] * 0.3 || b[1] < -b[3] * 0.3 || b[0] > g.W + b[2] * 0.3 || b[1] > g.H + b[3] * 0.3 || b[2] > g.W * 3) { if (gone >= 0) end = gone; break; }
                if (gone >= 0)
                {
                    if (like > 0.62) { gone = -1; bad = 0; }
                    else if (Math.Abs(film.T(i) - film.T(gone)) > 4)
                    {
                        for (int k = gone; k >= 0 && k < film.Count && (i - k) * dir >= 0; k += dir) if (Math.Abs(film.T(k) - film.T(gone)) > 0.6) way[k] = null;
                        end = gone;
                        break;
                    }
                }
                else if (!trust)
                {
                    bad = like < 0.42 ? bad + 1 : 0;
                    if (bad > 9) gone = i - dir * 9;
                }
                if (!trust && like > 0.72 && Math.Abs(i - start) % 5 == 0)
                {
                    float[] now = Drift.Patch(g, b[0], b[1], b[2], b[3], Side);
                    for (int k = 0; k < key.Length; k++) key[k] = key[k] * 0.85f + now[k] * 0.15f;
                }
                way[i] = b;
                if (gone < 0) end = i;
            }
            if (gone >= 0) for (int k = gone; k >= 0 && k < film.Count; k += dir) if (Math.Abs(film.T(k) - film.T(gone)) > 0.6) way[k] = null;
            return end;
        }

        List<double[][]> People(Film film, Func<bool> stop, bool hide)
        {
            int n = film.Count, W = film.W, H = film.H, looked = 0, met = 0;
            List<List<double[]>> tracks = new List<List<double[]>>();
            for (int i = 0; i < n; i++)
            {
                List<double[]> l = film.Faces(i);
                if (l == null) continue;
                looked++;
                if (l.Count > 0) met++;
                foreach (double[] f in l)
                {
                    double[] b = { i, (f[0] + f[2] / 2) * W, (f[1] + f[3] / 2) * H, f[2] * W, f[3] * H };
                    List<double[]> to = null;
                    double near = 1e9;
                    foreach (List<double[]> t in tracks)
                    {
                        double[] e = t[t.Count - 1];
                        double gap = film.T(i) - film.T((int)e[0]);
                        if (e[0] == i || gap > 6) continue;
                        double d = Math.Sqrt((e[1] - b[1]) * (e[1] - b[1]) + (e[2] - b[2]) * (e[2] - b[2])) / Math.Max(e[3], b[3]), s = Math.Max(e[3], b[3]) / Math.Max(1, Math.Min(e[3], b[3]));
                        if (d < (gap > 1.6 ? 1.7 : 0.9 + gap) && s < 1.9 && d < near) { near = d; to = t; }
                    }
                    if (to == null) tracks.Add(to = new List<double[]>());
                    to.Add(b);
                }
            }
            tracks.RemoveAll(delegate(List<double[]> t) { return t.Count < 2 && looked > 6 && t[0][4] < H * 0.07; });
            List<double[][]> made = new List<double[][]>();
            if (tracks.Count == 0) { Told.Add("no face was found in it" + (Led != null && Led.What == "faces" ? ". To stay with an animal or a thing give follow a box round it at one moment: {at: \"0:06\", box: [left, top, width, height]} in percent" : "")); return made; }
            if (hide) Told.Add("faces are hidden; one was seen in " + Math.Round(100.0 * met / looked) + " % of the pictures. Look at the result: a face from the side or far away can be missed, and needs a box of its own");
            foreach (List<double[]> t in tracks)
            {
                if (stop()) return made;
                double[][] way = new double[n][];
                for (int k = 0; k + 1 < t.Count; k++)
                    for (int i = (int)t[k][0]; i <= (int)t[k + 1][0]; i++)
                    {
                        double p = (film.T(i) - film.T((int)t[k][0])) / Math.Max(1e-6, film.T((int)t[k + 1][0]) - film.T((int)t[k][0]));
                        way[i] = new[] { t[k][1] + (t[k + 1][1] - t[k][1]) * p, t[k][2] + (t[k + 1][2] - t[k][2]) * p, t[k][3] + (t[k + 1][3] - t[k][3]) * p, t[k][4] + (t[k + 1][4] - t[k][4]) * p };
                    }
                int a = (int)t[0][0], z = (int)t[t.Count - 1][0];
                way[a] = new[] { t[0][1], t[0][2], t[0][3], t[0][4] };
                way[z] = new[] { t[t.Count - 1][1], t[t.Count - 1][2], t[t.Count - 1][3], t[t.Count - 1][4] };
                foreach (int dir in new[] { 1, -1 })
                {
                    int edge = dir > 0 ? z : a;
                    double[][] more = new double[n][];
                    more[edge] = way[edge];
                    int end = Chase(film, more, edge, dir);
                    for (int i = edge + dir; i >= 0 && i < n && (end - i) * dir >= 0 && Math.Abs(film.T(i) - film.T(edge)) < 2.5; i += dir) way[i] = more[i];
                }
                made.Add(Calmer(way, film, 1));
            }
            return made;
        }

        static double[][] Leading(List<double[][]> tracks, Film film)
        {
            List<double[]> l = new List<double[]>();
            double[][] now = null;
            for (int i = 0; i < film.Count; i++)
            {
                double t = film.T(i);
                double[] here = now == null ? null : Where(now, t);
                double[] best = here;
                double[][] of = now;
                foreach (double[][] w in tracks)
                {
                    double[] b = Where(w, t);
                    if (b != null && (best == null || b[2] * b[3] > best[2] * best[3] * 1.6)) { best = b; of = w; }
                }
                now = of;
                if (best != null) l.Add(new[] { t, best[0], best[1], best[2], best[3], 1 });
            }
            return l.Count == 0 ? null : l.ToArray();
        }

        static double[][] Calmer(double[][] way, Film film, int round)
        {
            int n = way.Length, W = film.W, H = film.H;
            double step = n > 1 ? (film.T(n - 1) - film.T(0)) / (n - 1) : 0.04;
            int r = Math.Max(1, (int)Math.Round(0.08 / Math.Max(0.005, step))), hold = Math.Max(1, (int)Math.Round(0.25 / Math.Max(0.005, step)));
            double[][] calm = new double[n][];
            for (int i = 0; i < n; i++)
            {
                if (way[i] == null) continue;
                double[] s = new double[4];
                double w = 0;
                for (int k = Math.Max(0, i - r); k <= Math.Min(n - 1, i + r); k++) if (way[k] != null) { double q = 1 - Math.Abs(k - i) / (r + 1.0); w += q; for (int j = 0; j < 4; j++) s[j] += way[k][j] * q; }
                calm[i] = new[] { s[0] / w, s[1] / w, s[2] / w, s[3] / w };
            }
            List<double[]> l = new List<double[]>();
            for (int i = 0; i < n; i++)
            {
                double[] b = calm[i];
                for (int k = 1; b == null && k <= hold; k++) b = i - k >= 0 && calm[i - k] != null ? calm[i - k] : i + k < n && calm[i + k] != null ? calm[i + k] : null;
                if (b != null) l.Add(new[] { film.T(i), b[0] / W, b[1] / H, b[2] / W, b[3] / H, round });
            }
            return l.ToArray();
        }

        public static double[] Where(double[][] way, double t)
        {
            if (way.Length == 0) return null;
            int a = 0, b = way.Length - 1;
            while (b - a > 1) { int m = (a + b) / 2; if (way[m][0] <= t) a = m; else b = m; }
            if (t <= way[a][0]) b = a; else if (t >= way[b][0]) a = b;
            double wide = way[b][0] - way[a][0], p = wide < 1e-6 ? 0 : (t - way[a][0]) / wide;
            if (wide > 0.6) { if (p < 0.5) b = a; else a = b; p = 0; }
            if (Math.Min(Math.Abs(t - way[a][0]), Math.Abs(t - way[b][0])) > 0.35 && (a == b || wide > 0.6)) return null;
            double[] r = new double[5];
            for (int k = 0; k < 5; k++) r[k] = way[a][k + 1] + (way[b][k + 1] - way[a][k + 1]) * p;
            return r;
        }

        public Bitmap Apply(Bitmap f, int rotation, double t)
        {
            bool turn = rotation == 90 || rotation == 270;
            int w = turn ? f.Height : f.Width, h = turn ? f.Width : f.Height;
            Bitmap a = Paper(ref work, w, h);
            Pixels.Upright(f, a, rotation);
            if (Fix != null) Fix.Apply(a, t, Hides);
            foreach (Hidden d in Hides)
                foreach (double[][] way in d.Ways)
                {
                    if (d.How == "gone") break;
                    double[] b = Where(way, t);
                    if (b == null) continue;
                    bool face = b[4] > 0.5;
                    double bw = b[2] * w * (face ? 1.5 : 1.2), bh = b[3] * h * (face ? 1.75 : 1.2), cx = b[0] * w, cy = b[1] * h - (face ? b[3] * h * 0.08 : 0);
                    Pixels.Hide(a, cx - bw / 2, cy - bh / 2, bw, bh, face, d.How);
                }
            if (!Steady || warp == null) return a;
            double[] m = Now(t);
            Bitmap o = Paper(ref other, w, h);
            Pixels.Warp(a, o, m[0] * w, m[1] * w, m[2], Math.Exp(m[3]) * Zoom);
            return o;
        }

        static Bitmap Paper(ref Bitmap b, int w, int h)
        {
            if (b == null || b.Width != w || b.Height != h) { if (b != null) b.Dispose(); b = new Bitmap(w, h, PixelFormat.Format32bppRgb); }
            return b;
        }

        public void Clear()
        {
            if (work != null) work.Dispose();
            if (other != null) other.Dispose();
            work = other = null;
        }
    }

    static class Pixels
    {
        public static void Rows(int h, Action<int, int> work)
        {
            int parts = Math.Max(1, Math.Min(8, Math.Min(Environment.ProcessorCount, h / 16 + 1))), left = parts;
            if (parts == 1) { work(0, h); return; }
            Exception bad = null;
            using (ManualResetEvent done = new ManualResetEvent(false))
            {
                for (int q = 0; q < parts; q++)
                {
                    int y0 = (int)((long)h * q / parts), y1 = (int)((long)h * (q + 1) / parts);
                    WaitCallback one = delegate { try { work(y0, y1); } catch (Exception e) { bad = e; } finally { if (Interlocked.Decrement(ref left) == 0) done.Set(); } };
                    if (q == parts - 1) one(null); else ThreadPool.QueueUserWorkItem(one);
                }
                done.WaitOne();
            }
            if (bad != null) throw bad;
        }

        public static int[] Read(Bitmap b)
        {
            int w = b.Width, h = b.Height;
            int[] p = new int[w * h];
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try { for (int y = 0; y < h; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), p, y * w, w); }
            finally { b.UnlockBits(d); }
            return p;
        }

        public static void Write(Bitmap b, int[] p)
        {
            int w = b.Width, h = b.Height;
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try { for (int y = 0; y < h; y++) Marshal.Copy(p, y * w, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), w); }
            finally { b.UnlockBits(d); }
        }

        public static void Upright(Bitmap f, Bitmap to, int rotation)
        {
            int sw = f.Width, sh = f.Height, w = to.Width, h = to.Height;
            BitmapData a = f.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb), b = to.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                long from = a.Scan0.ToInt64(), into = b.Scan0.ToInt64();
                int sa = a.Stride, sb = b.Stride;
                if (rotation == 0 || rotation == 180)
                    Rows(h, delegate(int y0, int y1)
                    {
                        int[] line = new int[w];
                        for (int y = y0; y < y1; y++)
                        {
                            Marshal.Copy(new IntPtr(from + (long)(rotation == 0 ? y : h - 1 - y) * sa), line, 0, w);
                            if (rotation == 180) Array.Reverse(line);
                            Marshal.Copy(line, 0, new IntPtr(into + (long)y * sb), w);
                        }
                    });
                else
                    Rows(sh, delegate(int y0, int y1)
                    {
                        const int Band = 32;
                        int[] line = new int[sw], row = new int[Band];
                        for (int s = y0; s < y1; s += Band)
                        {
                            int m = Math.Min(Band, y1 - s);
                            int[] block = new int[m * sw];
                            for (int k = 0; k < m; k++) Marshal.Copy(new IntPtr(from + (long)(s + k) * sa), block, k * sw, sw);
                            for (int uy = 0; uy < h; uy++)
                            {
                                int sx = rotation == 90 ? sw - 1 - uy : uy;
                                for (int k = 0; k < m; k++) row[rotation == 90 ? k : m - 1 - k] = block[k * sw + sx];
                                int ux = rotation == 90 ? s : sh - s - m;
                                Marshal.Copy(row, 0, new IntPtr(into + (long)uy * sb + 4L * ux), m);
                            }
                        }
                    });
            }
            finally { f.UnlockBits(a); to.UnlockBits(b); }
        }

        public static void Warp(Bitmap f, Bitmap to, double dx, double dy, double turn, double size)
        {
            int w = f.Width, h = f.Height;
            double c = Math.Cos(turn) / size, s = Math.Sin(turn) / size, ox = w / 2.0 + dx, oy = h / 2.0 + dy;
            BitmapData a = f.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb), b = to.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                long from = a.Scan0.ToInt64(), into = b.Scan0.ToInt64();
                int sa = a.Stride, sb = b.Stride;
                int[] src = new int[w * h];
                Rows(h, delegate(int y0, int y1) { for (int y = y0; y < y1; y++) Marshal.Copy(new IntPtr(from + (long)y * sa), src, y * w, w); });
                Rows(h, delegate(int y0, int y1)
                {
                    int[] line = new int[w];
                    int stepX = (int)Math.Round(c * 65536), stepY = (int)Math.Round(-s * 65536);
                    for (int y = y0; y < y1; y++)
                    {
                        double X = c * (0.5 - ox) + s * (y + 0.5 - oy) + w / 2.0 - 0.5, Y = -s * (0.5 - ox) + c * (y + 0.5 - oy) + h / 2.0 - 0.5;
                        long px = (long)(X * 65536), py = (long)(Y * 65536);
                        for (int x = 0; x < w; x++, px += stepX, py += stepY)
                        {
                            int ix = (int)(px >> 16), iy = (int)(py >> 16), fx = (int)(px >> 8) & 255, fy = (int)(py >> 8) & 255;
                            if (ix < 0) { ix = 0; fx = 0; } else if (ix > w - 2) { ix = w - 2; fx = 255; }
                            if (iy < 0) { iy = 0; fy = 0; } else if (iy > h - 2) { iy = h - 2; fy = 255; }
                            int q = iy * w + ix;
                            uint p0 = (uint)src[q], p1 = (uint)src[q + 1], p2 = (uint)src[q + w], p3 = (uint)src[q + w + 1];
                            uint w3 = (uint)(fx * fy) >> 8, w1 = (uint)fx - w3, w2 = (uint)fy - w3, w0 = 256 - (uint)fx - w2;
                            uint rb = ((p0 & 0xFF00FF) * w0 + (p1 & 0xFF00FF) * w1 + (p2 & 0xFF00FF) * w2 + (p3 & 0xFF00FF) * w3) >> 8 & 0xFF00FF;
                            uint gg = ((p0 >> 8 & 0xFF) * w0 + (p1 >> 8 & 0xFF) * w1 + (p2 >> 8 & 0xFF) * w2 + (p3 >> 8 & 0xFF) * w3) & 0xFF00;
                            line[x] = (int)(rb | gg);
                        }
                        Marshal.Copy(line, 0, new IntPtr(into + (long)y * sb), w);
                    }
                });
            }
            finally { f.UnlockBits(a); to.UnlockBits(b); }
        }

        public static void Hide(Bitmap f, double x, double y, double w, double h, bool round, string how)
        {
            int x0 = Math.Max(0, (int)Math.Floor(x)), y0 = Math.Max(0, (int)Math.Floor(y)), x1 = Math.Min(f.Width, (int)Math.Ceiling(x + w)), y1 = Math.Min(f.Height, (int)Math.Ceiling(y + h));
            if (x1 - x0 < 2 || y1 - y0 < 2) return;
            int W = x1 - x0, H = y1 - y0;
            double cell = Math.Max(3, Math.Min(W, H) / (round ? 5.5 : 2.7));
            int cw = Math.Max(2, (int)Math.Round(W / cell)), ch = Math.Max(2, (int)Math.Round(H / cell));
            BitmapData d = f.LockBits(new Rectangle(0, 0, f.Width, f.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
            try
            {
                int[] px = new int[W * H];
                for (int j = 0; j < H; j++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)(j + y0) * d.Stride + 4L * x0), px, j * W, W);
                long[] sr = new long[cw * ch], sg = new long[cw * ch], sb = new long[cw * ch];
                int[] n = new int[cw * ch];
                for (int j = 0; j < H; j++)
                    for (int i = 0; i < W; i++)
                    {
                        int q = Math.Min(ch - 1, j * ch / H) * cw + Math.Min(cw - 1, i * cw / W), c = px[j * W + i];
                        sr[q] += c >> 16 & 255; sg[q] += c >> 8 & 255; sb[q] += c & 255; n[q]++;
                    }
                float[] r = new float[cw * ch], g = new float[cw * ch], b = new float[cw * ch];
                for (int q = 0; q < n.Length; q++) { int m = Math.Max(1, n[q]); r[q] = sr[q] / (float)m; g[q] = sg[q] / (float)m; b[q] = sb[q] / (float)m; }
                double cx = x + w / 2 - x0, cy = y + h / 2 - y0;
                for (int j = 0; j < H; j++)
                    for (int i = 0; i < W; i++)
                    {
                        double u = (i + 0.5 - cx) / (w / 2), v = (j + 0.5 - cy) / (h / 2), far = round ? Math.Sqrt(u * u + v * v) : Math.Pow(Math.Pow(Math.Abs(u), 8) + Math.Pow(Math.Abs(v), 8), 0.125), a = how == "blur" ? Math.Max(0, Math.Min(1, (1 - far) / 0.12)) : far <= 1 ? 1 : 0;
                        if (a <= 0) continue;
                        float R = 0, G = 0, B = 0;
                        if (how != "black")
                        {
                            if (how == "pixels") { int q = Math.Min(ch - 1, j * ch / H) * cw + Math.Min(cw - 1, i * cw / W); R = r[q]; G = g[q]; B = b[q]; }
                            else
                            {
                                float gx = Math.Max(0, Math.Min(cw - 1.001f, (i + 0.5f) * cw / W - 0.5f)), gy = Math.Max(0, Math.Min(ch - 1.001f, (j + 0.5f) * ch / H - 0.5f));
                                int ix = (int)gx, iy = (int)gy, q = iy * cw + ix;
                                float fx = gx - ix, fy = gy - iy;
                                fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                                float w0 = (1 - fx) * (1 - fy), w1 = fx * (1 - fy), w2 = (1 - fx) * fy, w3 = fx * fy;
                                R = r[q] * w0 + r[q + 1] * w1 + r[q + cw] * w2 + r[q + cw + 1] * w3;
                                G = g[q] * w0 + g[q + 1] * w1 + g[q + cw] * w2 + g[q + cw + 1] * w3;
                                B = b[q] * w0 + b[q + 1] * w1 + b[q + cw] * w2 + b[q + cw + 1] * w3;
                            }
                        }
                        int o = px[j * W + i];
                        float k = (float)a, e = 1 - k;
                        px[j * W + i] = (int)((o >> 16 & 255) * e + R * k + 0.5f) << 16 | (int)((o >> 8 & 255) * e + G * k + 0.5f) << 8 | (int)((o & 255) * e + B * k + 0.5f);
                    }
                for (int j = 0; j < H; j++) Marshal.Copy(px, j * W, new IntPtr(d.Scan0.ToInt64() + (long)(j + y0) * d.Stride + 4L * x0), W);
            }
            finally { f.UnlockBits(d); }
        }
    }
}
