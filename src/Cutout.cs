using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MinGent.Workspace
{
    static class Cutout
    {
        const int Kinds = 5, Side = 460;

        sealed class Blend
        {
            public readonly double[] Weight = new double[Kinds];
            readonly double[,] mean = new double[Kinds, 3];
            readonly double[,] inverse = new double[Kinds, 6];
            readonly double[] scale = new double[Kinds];

            public void Learn(float[] px, int[] kind, bool[] mine)
            {
                double[] n = new double[Kinds];
                double[,] sum = new double[Kinds, 3], pro = new double[Kinds, 6];
                double all = 0;
                for (int i = 0; i < kind.Length; i++)
                {
                    if (!mine[i]) continue;
                    int k = kind[i];
                    double r = px[i * 3], g = px[i * 3 + 1], b = px[i * 3 + 2];
                    n[k]++; all++;
                    sum[k, 0] += r; sum[k, 1] += g; sum[k, 2] += b;
                    pro[k, 0] += r * r; pro[k, 1] += r * g; pro[k, 2] += r * b; pro[k, 3] += g * g; pro[k, 4] += g * b; pro[k, 5] += b * b;
                }
                for (int k = 0; k < Kinds; k++)
                {
                    Weight[k] = all > 0 ? n[k] / all : 0;
                    if (n[k] < 1) continue;
                    double mr = sum[k, 0] / n[k], mg = sum[k, 1] / n[k], mb = sum[k, 2] / n[k];
                    mean[k, 0] = mr; mean[k, 1] = mg; mean[k, 2] = mb;
                    double a = pro[k, 0] / n[k] - mr * mr + 0.01, b = pro[k, 1] / n[k] - mr * mg, c = pro[k, 2] / n[k] - mr * mb;
                    double d = pro[k, 3] / n[k] - mg * mg + 0.01, e = pro[k, 4] / n[k] - mg * mb, f = pro[k, 5] / n[k] - mb * mb + 0.01;
                    double A = d * f - e * e, B = c * e - b * f, C = b * e - c * d, det = Math.Max(1e-9, a * A + b * B + c * C);
                    inverse[k, 0] = A / det; inverse[k, 1] = B / det; inverse[k, 2] = C / det;
                    inverse[k, 3] = (a * f - c * c) / det; inverse[k, 4] = (b * c - a * e) / det; inverse[k, 5] = (a * d - b * b) / det;
                    scale[k] = 1 / Math.Sqrt(det);
                }
            }

            double One(int k, double r, double g, double b)
            {
                if (Weight[k] <= 0) return 0;
                r -= mean[k, 0]; g -= mean[k, 1]; b -= mean[k, 2];
                double q = r * (r * inverse[k, 0] + 2 * g * inverse[k, 1] + 2 * b * inverse[k, 2]) + g * (g * inverse[k, 3] + 2 * b * inverse[k, 4]) + b * b * inverse[k, 5];
                return scale[k] * Math.Exp(-0.5 * q);
            }

            public int Nearest(double r, double g, double b)
            {
                int best = 0;
                double top = -1;
                for (int k = 0; k < Kinds; k++) { double p = One(k, r, g, b); if (p > top) { top = p; best = k; } }
                return best;
            }

            public double Cost(double r, double g, double b)
            {
                double p = 0;
                for (int k = 0; k < Kinds; k++) p += Weight[k] * One(k, r, g, b);
                return -Math.Log(Math.Max(1e-40, p));
            }
        }

        static void Sort(float[] px, bool[] mine, int[] kind)
        {
            List<int> at = new List<int>();
            for (int i = 0; i < mine.Length; i++) if (mine[i]) at.Add(i);
            if (at.Count == 0) return;
            Random pick = new Random(7);
            double[,] c = new double[Kinds, 3];
            double[] far = new double[at.Count];
            int first = at[pick.Next(at.Count)];
            for (int k = 0; k < Kinds; k++)
            {
                for (int d = 0; d < 3; d++) c[k, d] = px[first * 3 + d];
                double sum = 0;
                for (int j = 0; j < far.Length; j++)
                {
                    double q = Apart(px, at[j], c, k);
                    far[j] = k == 0 ? q : Math.Min(far[j], q);
                    sum += far[j];
                }
                double t = pick.NextDouble() * sum;
                int hit = 0;
                while (hit < far.Length - 1 && (t -= far[hit]) > 0) hit++;
                first = at[hit];
            }
            for (int round = 0; round < 10; round++)
            {
                double[,] sum = new double[Kinds, 3];
                double[] n = new double[Kinds];
                foreach (int i in at)
                {
                    int best = 0;
                    double least = double.MaxValue;
                    for (int k = 0; k < Kinds; k++) { double q = Apart(px, i, c, k); if (q < least) { least = q; best = k; } }
                    kind[i] = best;
                    n[best]++;
                    for (int d = 0; d < 3; d++) sum[best, d] += px[i * 3 + d];
                }
                for (int k = 0; k < Kinds; k++) if (n[k] > 0) for (int d = 0; d < 3; d++) c[k, d] = sum[k, d] / n[k];
            }
        }

        static double Apart(float[] px, int i, double[,] c, int k)
        {
            double a = px[i * 3] - c[k, 0], b = px[i * 3 + 1] - c[k, 1], d = px[i * 3 + 2] - c[k, 2];
            return a * a + b * b + d * d;
        }

        sealed class Cut
        {
            readonly int w, h, n;
            readonly float[] link, end;
            readonly sbyte[] parent;
            readonly byte[] tree;
            readonly int[] stamp, dist, next;
            const sbyte None = -1, End = 8, Orphan = 9;
            static readonly int[] Dx = { -1, 0, 1, -1, 1, -1, 0, 1 }, Dy = { -1, -1, -1, 0, 0, 1, 1, 1 };
            int head = -1, tail = -1, clock;
            readonly Queue<int> orphans = new Queue<int>();

            public Cut(int w, int h)
            {
                this.w = w; this.h = h; n = w * h;
                link = new float[n * 8]; end = new float[n]; parent = new sbyte[n]; tree = new byte[n]; stamp = new int[n]; dist = new int[n]; next = new int[n];
            }

            public void Ends(int i, double subject, double ground) { end[i] = (float)(subject - ground); }
            public void Link(int i, int k, double v) { link[i * 8 + k] = (float)v; link[To(i, k) * 8 + 7 - k] = (float)v; }
            int To(int i, int k) { return i + Dx[k] + Dy[k] * w; }
            bool Has(int i, int k) { int x = i % w + Dx[k], y = i / w + Dy[k]; return x >= 0 && y >= 0 && x < w && y < h; }

            void Wake(int i)
            {
                if (next[i] != 0) return;
                next[i] = -1;
                if (head < 0) head = i; else next[tail] = i + 1;
                tail = i;
            }

            public bool[] Run()
            {
                for (int i = 0; i < n; i++)
                {
                    parent[i] = None;
                    if (end[i] == 0) continue;
                    tree[i] = end[i] > 0 ? (byte)1 : (byte)2;
                    parent[i] = End;
                    dist[i] = 1;
                    Wake(i);
                }
                while (head >= 0)
                {
                    int p = head;
                    if (tree[p] == 0) { Drop(); continue; }
                    int from = -1, by = 0;
                    for (int k = 0; k < 8 && from < 0; k++)
                    {
                        if (!Has(p, k)) continue;
                        int q = To(p, k);
                        float room = tree[p] == 1 ? link[p * 8 + k] : link[q * 8 + 7 - k];
                        if (room <= 0) continue;
                        if (tree[q] == 0) { tree[q] = tree[p]; parent[q] = (sbyte)(7 - k); stamp[q] = stamp[p]; dist[q] = dist[p] + 1; Wake(q); }
                        else if (tree[q] != tree[p]) { from = p; by = k; }
                        else if (stamp[q] <= stamp[p] && dist[q] > dist[p]) { parent[q] = (sbyte)(7 - k); stamp[q] = stamp[p]; dist[q] = dist[p] + 1; }
                    }
                    if (from < 0) { Drop(); continue; }
                    clock++;
                    if (tree[from] == 1) Push(from, by); else Push(To(from, by), 7 - by);
                    while (orphans.Count > 0) Adopt(orphans.Dequeue());
                }
                bool[] r = new bool[n];
                for (int i = 0; i < n; i++) r[i] = tree[i] == 1;
                return r;
            }

            void Drop()
            {
                int p = head, q = next[p];
                next[p] = 0;
                head = q > 0 ? q - 1 : -1;
            }

            void Push(int s, int k)
            {
                int t = To(s, k);
                float flow = link[s * 8 + k];
                for (int i = s; ; i = To(i, parent[i])) { if (parent[i] == End) { flow = Math.Min(flow, end[i]); break; } flow = Math.Min(flow, link[To(i, parent[i]) * 8 + 7 - parent[i]]); }
                for (int i = t; ; i = To(i, parent[i])) { if (parent[i] == End) { flow = Math.Min(flow, -end[i]); break; } flow = Math.Min(flow, link[i * 8 + parent[i]]); }
                link[s * 8 + k] -= flow;
                link[t * 8 + 7 - k] += flow;
                for (int i = s; ;)
                {
                    if (parent[i] == End) { end[i] -= flow; if (end[i] <= 0) { end[i] = 0; parent[i] = Orphan; orphans.Enqueue(i); } break; }
                    int up = To(i, parent[i]), e = up * 8 + 7 - parent[i];
                    link[i * 8 + parent[i]] += flow;
                    link[e] -= flow;
                    if (link[e] <= 0) { link[e] = 0; parent[i] = Orphan; orphans.Enqueue(i); }
                    i = up;
                }
                for (int i = t; ;)
                {
                    if (parent[i] == End) { end[i] += flow; if (end[i] >= 0) { end[i] = 0; parent[i] = Orphan; orphans.Enqueue(i); } break; }
                    int up = To(i, parent[i]), e = i * 8 + parent[i];
                    link[up * 8 + 7 - parent[i]] += flow;
                    link[e] -= flow;
                    if (link[e] <= 0) { link[e] = 0; parent[i] = Orphan; orphans.Enqueue(i); }
                    i = up;
                }
            }

            void Adopt(int p)
            {
                byte mine = tree[p];
                int best = -1, least = int.MaxValue;
                for (int k = 0; k < 8; k++)
                {
                    if (!Has(p, k)) continue;
                    int q = To(p, k);
                    if (tree[q] != mine || (mine == 1 ? link[q * 8 + 7 - k] : link[p * 8 + k]) <= 0) continue;
                    int d = 0, j = q;
                    bool rooted = false;
                    while (true)
                    {
                        if (stamp[j] == clock) { d += dist[j]; rooted = true; break; }
                        sbyte up = parent[j];
                        d++;
                        if (up == End) { stamp[j] = clock; dist[j] = 1; rooted = true; break; }
                        if (up == Orphan || up == None) break;
                        j = To(j, up);
                    }
                    if (!rooted) continue;
                    if (d < least) { least = d; best = k; }
                    for (j = q; stamp[j] != clock; j = To(j, parent[j])) { stamp[j] = clock; dist[j] = d--; }
                }
                if (best >= 0) { parent[p] = (sbyte)best; stamp[p] = clock; dist[p] = least + 1; return; }
                for (int k = 0; k < 8; k++)
                {
                    if (!Has(p, k)) continue;
                    int q = To(p, k);
                    if (tree[q] != mine) continue;
                    if ((mine == 1 ? link[q * 8 + 7 - k] : link[p * 8 + k]) > 0) Wake(q);
                    if (parent[q] >= 0 && parent[q] < 8 && To(q, parent[q]) == p) { parent[q] = Orphan; orphans.Enqueue(q); }
                }
                tree[p] = 0;
                parent[p] = None;
            }
        }

        static bool[] Subject(float[] px, int w, int h, Rectangle box)
        {
            int n = w * h;
            bool[] inside = new bool[n], subject = new bool[n], ground = new bool[n];
            for (int i = 0; i < n; i++) { inside[i] = box.Contains(i % w, i / w); subject[i] = inside[i]; ground[i] = !inside[i]; }
            double beta = 0;
            int pairs = 0;
            int[] dx = { 1, -1, 0, 1 }, dy = { 0, 1, 1, 1 }, slot = { 4, 5, 6, 7 };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    for (int k = 0; k < 4; k++)
                    {
                        int x2 = x + dx[k], y2 = y + dy[k];
                        if (x2 < 0 || x2 >= w || y2 >= h) continue;
                        beta += Step(px, y * w + x, y2 * w + x2);
                        pairs++;
                    }
            beta = beta <= 0 ? 0 : 1 / (2 * beta / pairs);
            int[] kind = new int[n];
            Sort(px, subject, kind);
            Sort(px, ground, kind);
            Blend fore = new Blend(), back = new Blend();
            for (int round = 0; round < 5; round++)
            {
                fore.Learn(px, kind, subject);
                back.Learn(px, kind, ground);
                Cut cut = new Cut(w, h);
                for (int i = 0; i < n; i++)
                {
                    double r = px[i * 3], g = px[i * 3 + 1], b = px[i * 3 + 2];
                    if (inside[i]) cut.Ends(i, back.Cost(r, g, b), fore.Cost(r, g, b)); else cut.Ends(i, 0, 450);
                    int x = i % w, y = i / w;
                    for (int k = 0; k < 4; k++)
                    {
                        int x2 = x + dx[k], y2 = y + dy[k];
                        if (x2 < 0 || x2 >= w || y2 >= h) continue;
                        cut.Link(i, slot[k], 50 * Math.Exp(-beta * Step(px, i, y2 * w + x2)) / (k == 1 || k == 3 ? 1.4142 : 1));
                    }
                }
                bool[] now = cut.Run();
                int changed = 0, left = 0;
                for (int i = 0; i < n; i++) { if (now[i] != subject[i]) changed++; subject[i] = now[i]; ground[i] = !now[i]; if (now[i]) left++; }
                if (left < n / 400) return null;
                if (changed < n / 2000) break;
                for (int i = 0; i < n; i++) { double r = px[i * 3], g = px[i * 3 + 1], b = px[i * 3 + 2]; kind[i] = subject[i] ? fore.Nearest(r, g, b) : back.Nearest(r, g, b); }
            }
            return Whole(subject, w, h);
        }

        static double Step(float[] px, int i, int j)
        {
            double a = px[i * 3] - px[j * 3], b = px[i * 3 + 1] - px[j * 3 + 1], c = px[i * 3 + 2] - px[j * 3 + 2];
            return a * a + b * b + c * c;
        }

        static bool[] Whole(bool[] mask, int w, int h)
        {
            int n = w * h;
            int[] name = new int[n];
            List<int> size = new List<int> { 0 };
            Stack<int> s = new Stack<int>();
            for (int i = 0; i < n; i++)
            {
                if (name[i] != 0) continue;
                int id = size.Count, count = 0;
                name[i] = id;
                s.Push(i);
                while (s.Count > 0)
                {
                    int p = s.Pop(), x = p % w, y = p / w;
                    count++;
                    if (x > 0 && name[p - 1] == 0 && mask[p - 1] == mask[i]) { name[p - 1] = id; s.Push(p - 1); }
                    if (x < w - 1 && name[p + 1] == 0 && mask[p + 1] == mask[i]) { name[p + 1] = id; s.Push(p + 1); }
                    if (y > 0 && name[p - w] == 0 && mask[p - w] == mask[i]) { name[p - w] = id; s.Push(p - w); }
                    if (y < h - 1 && name[p + w] == 0 && mask[p + w] == mask[i]) { name[p + w] = id; s.Push(p + w); }
                }
                size.Add(count);
            }
            int most = 0;
            for (int i = 0; i < n; i++) if (mask[i]) most = Math.Max(most, size[name[i]]);
            bool[] r = new bool[n];
            for (int i = 0; i < n; i++) r[i] = mask[i] ? size[name[i]] * 25 >= most : size[name[i]] * 400 < most;
            return r;
        }

        static float[] Mean(float[] v, int w, int h, int r)
        {
            float[] a = new float[v.Length], b = new float[v.Length];
            for (int y = 0; y < h; y++)
            {
                double sum = 0;
                for (int x = 0; x < Math.Min(w, r); x++) sum += v[y * w + x];
                int count = Math.Min(w, r);
                for (int x = 0; x < w; x++)
                {
                    if (x + r < w) { sum += v[y * w + x + r]; count++; }
                    if (x - r - 1 >= 0) { sum -= v[y * w + x - r - 1]; count--; }
                    a[y * w + x] = (float)(sum / count);
                }
            }
            for (int x = 0; x < w; x++)
            {
                double sum = 0;
                for (int y = 0; y < Math.Min(h, r); y++) sum += a[y * w + x];
                int count = Math.Min(h, r);
                for (int y = 0; y < h; y++)
                {
                    if (y + r < h) { sum += a[(y + r) * w + x]; count++; }
                    if (y - r - 1 >= 0) { sum -= a[(y - r - 1) * w + x]; count--; }
                    b[y * w + x] = (float)(sum / count);
                }
            }
            return b;
        }

        static float[] Follow(float[] light, float[] mask, int w, int h, int r)
        {
            int n = w * h;
            float[] both = new float[n], self = new float[n];
            for (int i = 0; i < n; i++) { both[i] = light[i] * mask[i]; self[i] = light[i] * light[i]; }
            float[] ml = Mean(light, w, h, r), mm = Mean(mask, w, h, r), mb = Mean(both, w, h, r), ms = Mean(self, w, h, r), a = new float[n], b = new float[n];
            for (int i = 0; i < n; i++) { a[i] = (mb[i] - ml[i] * mm[i]) / (ms[i] - ml[i] * ml[i] + 1e-4f); b[i] = mm[i] - a[i] * ml[i]; }
            a = Mean(a, w, h, r);
            b = Mean(b, w, h, r);
            for (int i = 0; i < n; i++) a[i] = Math.Max(0, Math.Min(1, (a[i] * light[i] + b[i] - 0.12f) / 0.76f));
            return a;
        }

        public static string Best(Bitmap bmp, double x, double y, double wide, double high, Action<string> say, CancelToken ct, out double share)
        {
            share = 0;
            try
            {
                if (Nets.Need(Nets.Subject, say, ct) == null)
                {
                    if (say != null) say("Cutting it out");
                    Photo p = Photo.From(bmp);
                    string why;
                    bool all = x <= 0.045 && y <= 0.045 && wide >= 0.9 && high >= 0.9;
                    float[] m = Areas.Coarse(p, all ? null : new[] { x * 100, y * 100, wide * 100, high * 100 }, out why);
                    if (m != null)
                    {
                        m = Matte.Alpha(p, Areas.Clean(m, p.W, p.H, null, 0, null));
                        Matte.Pure(p, m);
                        if (p.A != null) for (int i = 0; i < m.Length; i++) m[i] *= p.A[i];
                        p.A = m;
                        double kept = 0;
                        foreach (float v in m) kept += v;
                        share = kept / m.Length;
                        using (Bitmap made = p.Bitmap(false))
                        {
                            BitmapData from = made.LockBits(new Rectangle(0, 0, made.Width, made.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb), to = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                            try { byte[] row = new byte[made.Width * 4]; for (int j = 0; j < made.Height; j++) { Marshal.Copy(IntPtr.Add(from.Scan0, j * from.Stride), row, 0, row.Length); Marshal.Copy(row, 0, IntPtr.Add(to.Scan0, j * to.Stride), row.Length); } }
                            finally { made.UnlockBits(from); bmp.UnlockBits(to); }
                        }
                        return null;
                    }
                }
            }
            catch (Exception) { share = 0; }
            return Run(bmp, x, y, wide, high, out share);
        }

        public static string Run(Bitmap bmp, double x, double y, double wide, double high, out double share)
        {
            share = 0;
            int W = bmp.Width, H = bmp.Height;
            double s = Math.Min(1, Side / (double)Math.Max(W, H));
            int w = Math.Max(8, (int)Math.Round(W * s)), h = Math.Max(8, (int)Math.Round(H * s));
            Rectangle box = Rectangle.Intersect(new Rectangle((int)Math.Round(x * w), (int)Math.Round(y * h), (int)Math.Round(wide * w), (int)Math.Round(high * h)), new Rectangle(0, 0, w, h));
            if (box.Width < 6 || box.Height < 6) return "the box is too small";
            if (box.Width * box.Height > 0.96 * w * h) return "leave some of the ground outside the box: it shows what has to go";
            float[] small = new float[w * h * 3];
            using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(bmp, new Rectangle(0, 0, w, h)); }
                byte[] q = Bytes(b);
                for (int i = 0; i < w * h; i++) { small[i * 3] = q[i * 4 + 2]; small[i * 3 + 1] = q[i * 4 + 1]; small[i * 3 + 2] = q[i * 4]; }
            }
            bool[] subject = Subject(small, w, h, box);
            if (subject == null) return "nothing in that box stands out from the ground around it";
            byte[] px = Bytes(bmp);
            int n = W * H;
            float[] light = new float[n], mask = new float[n];
            for (int i = 0; i < n; i++) light[i] = (0.299f * px[i * 4 + 2] + 0.587f * px[i * 4 + 1] + 0.114f * px[i * 4]) / 255;
            for (int j = 0; j < H; j++)
            {
                double v = Math.Max(0, Math.Min(h - 1, (j + 0.5) * h / H - 0.5));
                int v0 = (int)v, v1 = Math.Min(h - 1, v0 + 1);
                for (int i = 0; i < W; i++)
                {
                    double u = Math.Max(0, Math.Min(w - 1, (i + 0.5) * w / W - 0.5));
                    int u0 = (int)u, u1 = Math.Min(w - 1, u0 + 1);
                    double top = (subject[v0 * w + u0] ? 1 - (u - u0) : 0) + (subject[v0 * w + u1] ? u - u0 : 0), low = (subject[v1 * w + u0] ? 1 - (u - u0) : 0) + (subject[v1 * w + u1] ? u - u0 : 0);
                    mask[j * W + i] = (float)(top * (1 - (v - v0)) + low * (v - v0));
                }
            }
            int reach = Math.Max(2, Math.Max(W, H) / 170);
            float[] alpha = Follow(light, mask, W, H, reach);
            float[] solid = new float[n];
            for (int i = 0; i < n; i++) solid[i] = alpha[i] > 0.97f ? 1 : 0;
            float[] near = Mean(solid, W, H, reach);
            double kept = 0;
            for (int c = 0; c < 3; c++)
            {
                float[] v = new float[n];
                for (int i = 0; i < n; i++) v[i] = px[i * 4 + c] * solid[i];
                v = Mean(v, W, H, reach);
                for (int i = 0; i < n; i++)
                {
                    if (alpha[i] >= 0.97f || alpha[i] <= 0 || near[i] < 0.02f) continue;
                    double pure = v[i] / near[i];
                    px[i * 4 + c] = (byte)Math.Max(0, Math.Min(255, Math.Round(pure + (px[i * 4 + c] - pure) * alpha[i] * alpha[i])));
                }
            }
            for (int i = 0; i < n; i++) { px[i * 4 + 3] = (byte)Math.Round(px[i * 4 + 3] * alpha[i]); kept += alpha[i]; }
            share = kept / n;
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { for (int j = 0; j < H; j++) Marshal.Copy(px, j * W * 4, IntPtr.Add(d.Scan0, j * d.Stride), W * 4); }
            finally { bmp.UnlockBits(d); }
            return null;
        }

        static byte[] Bytes(Bitmap b)
        {
            byte[] r = new byte[b.Width * b.Height * 4];
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try { for (int j = 0; j < b.Height; j++) Marshal.Copy(IntPtr.Add(d.Scan0, j * d.Stride), r, j * b.Width * 4, b.Width * 4); }
            finally { b.UnlockBits(d); }
            return r;
        }
    }
}
