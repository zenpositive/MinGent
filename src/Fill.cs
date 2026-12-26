using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    static class Fill
    {
        static float[] Pull(float[] p, float[] known, int w, int h)
        {
            if (w <= 1 && h <= 1) return (float[])p.Clone();
            int W = (w + 1) / 2, H = (h + 1) / 2;
            float[] q = new float[W * H], k = new float[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float s = 0, n = 0;
                    for (int j = 0; j < 2; j++)
                        for (int i = 0; i < 2; i++)
                        {
                            int xx = x * 2 + i, yy = y * 2 + j;
                            if (xx >= w || yy >= h) continue;
                            int o = yy * w + xx;
                            s += p[o] * known[o];
                            n += known[o];
                        }
                    q[y * W + x] = n > 0 ? s / n : 0;
                    k[y * W + x] = Math.Min(1, n);
                }
            float[] low = Pull(q, k, W, H), r = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = y * w + x;
                    r[o] = known[o] >= 1 ? p[o] : p[o] * known[o] + Plane.At(low, W, H, (x + 0.5) / 2 - 0.5, (y + 0.5) / 2 - 0.5) * (1 - known[o]);
                }
            return r;
        }

        public static float[] Membrane(float[] p, float[] hole, int w, int h)
        {
            float[] known = new float[w * h];
            for (int i = 0; i < known.Length; i++) known[i] = hole[i] > 0.02f ? 0 : 1;
            float[] r = Pull(p, known, w, h);
            for (int t = 0; t < 24; t++)
            {
                float[] q = (float[])r.Clone();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int o = y * w + x;
                        if (known[o] > 0) continue;
                        r[o] = (q[y * w + Math.Max(0, x - 1)] + q[y * w + Math.Min(w - 1, x + 1)] + q[Math.Max(0, y - 1) * w + x] + q[Math.Min(h - 1, y + 1) * w + x]) / 4;
                    }
            }
            return r;
        }

        static float[] Code(float[] p) { float[] r = new float[p.Length]; for (int i = 0; i < p.Length; i++) r[i] = Photo.Code(p[i]) / 255; return r; }

        static bool Calm(float[][] c, float[] hole, int w, int h)
        {
            float[] near = Plane.Box(hole, w, h, Math.Max(3, Math.Max(w, h) / 24));
            double worst = 0;
            foreach (float[] raw in c)
            {
                float[] p = Plane.Soft(raw, w, h, 1.2);
                double n = 0, sx = 0, sy = 0, sz = 0, xx = 0, yy = 0, xy = 0, xz = 0, yz = 0;
                for (int i = 0; i < p.Length; i++)
                {
                    if (hole[i] > 0.02f || near[i] <= 0.0005f) continue;
                    double x = (i % w) / (double)w, y = (i / w) / (double)w, z = p[i];
                    n++; sx += x; sy += y; sz += z; xx += x * x; yy += y * y; xy += x * y; xz += x * z; yz += y * z;
                }
                if (n < 30) return false;
                double a = xx - sx * sx / n, b = xy - sx * sy / n, d = yy - sy * sy / n, e = xz - sx * sz / n, f = yz - sy * sz / n, det = a * d - b * b;
                double u = det > 1e-9 ? (e * d - f * b) / det : 0, v = det > 1e-9 ? (f * a - e * b) / det : 0, m = (sz - u * sx - v * sy) / n, r = 0;
                for (int i = 0; i < p.Length; i++)
                {
                    if (hole[i] > 0.02f || near[i] <= 0.0005f) continue;
                    double t = p[i] - m - u * (i % w) / w - v * (i / w) / w;
                    r += t * t;
                }
                worst = Math.Max(worst, Math.Sqrt(r / n));
            }
            return worst < 0.013;
        }

        static float Gap(float[][] c, int w, int h, int a, int b, int r, float stop)
        {
            int ax = a % w, ay = a / w, bx = b % w, by = b / w;
            float s = 0;
            for (int j = -r; j <= r; j++)
            {
                int ya = Math.Max(0, Math.Min(h - 1, ay + j)) * w, yb = Math.Max(0, Math.Min(h - 1, by + j)) * w;
                for (int i = -r; i <= r; i++)
                {
                    int p = ya + Math.Max(0, Math.Min(w - 1, ax + i)), q = yb + Math.Max(0, Math.Min(w - 1, bx + i));
                    float u = c[0][p] - c[0][q], v = c[1][p] - c[1][q], z = c[2][p] - c[2][q];
                    s += u * u + v * v + z * z;
                }
                if (s > stop) return s;
            }
            return s;
        }

        static int[] Twins(float[][] c, float[] hole, int w, int h)
        {
            const int r = 3;
            int n = w * h;
            int[] at = new int[n];
            float[] cost = new float[n];
            bool[] free = new bool[n];
            float[] wide = Plane.Box(hole, w, h, r + 1);
            List<int> source = new List<int>(), want = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int x = i % w, y = i / w;
                free[i] = wide[i] <= 0.0001f && x >= r && y >= r && x < w - r && y < h - r;
                if (free[i]) source.Add(i);
                if (hole[i] > 0.001f) want.Add(i); else at[i] = i;
            }
            if (source.Count < 200) return null;
            Random rnd = new Random(7);
            foreach (int i in want) { at[i] = source[rnd.Next(source.Count)]; cost[i] = Gap(c, w, h, i, at[i], r, float.MaxValue); }
            for (int t = 0; t < 7; t++)
            {
                int step = t % 2 == 0 ? 1 : -1;
                for (int k = 0; k < want.Count; k++)
                {
                    int i = want[step > 0 ? k : want.Count - 1 - k], x = i % w, y = i / w;
                    for (int s = 0; s < 2; s++)
                    {
                        int nx = x - (s == 0 ? step : 0), ny = y - (s == 1 ? step : 0);
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int from = at[ny * w + nx], cx = from % w + x - nx, cy = from / w + y - ny;
                        if (cx < 0 || cy < 0 || cx >= w || cy >= h) continue;
                        int q = cy * w + cx;
                        if (!free[q] || q == at[i]) continue;
                        float d = Gap(c, w, h, i, q, r, cost[i]);
                        if (d < cost[i]) { cost[i] = d; at[i] = q; }
                    }
                    int bx = at[i] % w, by = at[i] / w;
                    for (int reach = Math.Max(w, h) / 2; reach >= 1; reach /= 2)
                    {
                        int cx = bx + rnd.Next(-reach, reach + 1), cy = by + rnd.Next(-reach, reach + 1);
                        if (cx < 0 || cy < 0 || cx >= w || cy >= h) continue;
                        int q = cy * w + cx;
                        if (!free[q]) continue;
                        float d = Gap(c, w, h, i, q, r, cost[i]);
                        if (d < cost[i]) { cost[i] = d; at[i] = q; }
                    }
                }
            }
            return at;
        }

        static void One(Photo p, float[] mask, Matte.Piece z)
        {
            const int S = 512;
            int size = Math.Max(z.X1 - z.X0, z.Y1 - z.Y0) + 1, side = Math.Max((int)(size * 2.3), Math.Min(320, Math.Max(p.W, p.H)));
            int cx = (z.X0 + z.X1) / 2, cy = (z.Y0 + z.Y1) / 2, L = side >= p.W ? (p.W - side) / 2 : Math.Max(0, Math.Min(p.W - side, cx - side / 2)), U = side >= p.H ? (p.H - side) / 2 : Math.Max(0, Math.Min(p.H - side, cy - side / 2));
            Photo part = new Photo(side, side);
            float[] hole = new float[side * side], outside = new float[side * side];
            float[][] from = { p.R, p.G, p.B }, to = { part.R, part.G, part.B };
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    int sx = x + L, sy = y + U, o = y * side + x;
                    bool off = sx < 0 || sy < 0 || sx >= p.W || sy >= p.H;
                    if (off) outside[o] = 1;
                    int fx = sx < 0 ? -sx - 1 : sx >= p.W ? 2 * p.W - sx - 1 : sx, fy = sy < 0 ? -sy - 1 : sy >= p.H ? 2 * p.H - sy - 1 : sy;
                    int q = Math.Max(0, Math.Min(p.H - 1, fy)) * p.W + Math.Max(0, Math.Min(p.W - 1, fx));
                    for (int c = 0; c < 3; c++) to[c][o] = from[c][q];
                    hole[o] = mask[q];
                }
            Photo small = part.Size(S, S);
            float[] gap = Plane.Size(hole, side, side, S, S);
            for (int i = 0; i < gap.Length; i++) gap[i] = gap[i] > 0.02f ? 1 : 0;
            gap = Plane.Box(gap, S, S, 3);
            for (int i = 0; i < gap.Length; i++) gap[i] = gap[i] > 0.001f ? 1 : 0;
            float[][] c0 = { Code(small.R), Code(small.G), Code(small.B) }, made = new float[3][];
            bool calm = Calm(c0, gap, S, S);
            if (!calm && Nets.Possible)
            {
                float[] x = new float[4 * S * S];
                for (int i = 0; i < S * S; i++) { x[3 * S * S + i] = gap[i]; for (int c = 0; c < 3; c++) x[c * S * S + i] = c0[c][i] * (1 - gap[i]); }
                float[] r = Nets.Run(Nets.Fill, x, 1, 4, S, S);
                for (int c = 0; c < 3; c++) { made[c] = new float[S * S]; for (int i = 0; i < S * S; i++) made[c][i] = Math.Max(0, Math.Min(1, r[c * S * S + i])); }
                for (int c = 0; c < 3; c++) for (int i = 0; i < S * S; i++) if (gap[i] <= 0) made[c][i] = c0[c][i];
            }
            else for (int c = 0; c < 3; c++) made[c] = Membrane(c0[c], gap, S, S);
            int[] twin = Twins(made, gap, S, S);
            double scale = (double)side / S;
            float[] soft = Plane.Soft(hole, side, side, Math.Max(0.8, side / 700.0));
            for (int c = 0; c < 3; c++)
            {
                float[] full = Code(to[c]), low = Plane.Size(c0[c], S, S, side, side), up = Plane.Size(made[c], S, S, side, side), fine = new float[side * side];
                float[] smooth = calm ? Plane.Soft(made[c], S, S, 2) : null, upSmooth = calm ? Plane.Size(smooth, S, S, side, side) : null, own = calm ? Plane.Size(Plane.Soft(c0[c], S, S, 2), S, S, side, side) : null;
                Photo.Rows(side, delegate(int y0, int y1)
                {
                    for (int y = y0; y < y1; y++)
                        for (int x = 0; x < side; x++)
                        {
                            int o = y * side + x;
                            if (hole[o] <= 0.001f && soft[o] <= 0.001f) continue;
                            float v = calm ? upSmooth[o] : up[o];
                            if (twin != null)
                            {
                                int gx = Math.Min(S - 1, (int)((x + 0.5) / scale)), gy = Math.Min(S - 1, (int)((y + 0.5) / scale)), t = twin[gy * S + gx];
                                int qx = (int)Math.Round((t % S - gx) * scale) + x, qy = (int)Math.Round((t / S - gy) * scale) + y;
                                if (qx >= 0 && qy >= 0 && qx < side && qy < side) { int q = qy * side + qx; if (hole[q] <= 0.001f) v += (full[q] - (calm ? own[q] : low[q])) * (scale > 1.05 || calm ? 1 : 0); }
                            }
                            fine[o] = Math.Max(0, Math.Min(1, v));
                        }
                });
                for (int y = 0; y < side; y++)
                    for (int x = 0; x < side; x++)
                    {
                        int o = y * side + x;
                        if (outside[o] > 0 || hole[o] <= 0.001f && soft[o] <= 0.001f) continue;
                        float k = Math.Max(hole[o], Math.Min(1, soft[o] * 1.6f)), v = full[o] + (fine[o] - full[o]) * k;
                        from[c][(y + U) * p.W + x + L] = (float)Photo.Lin(v);
                    }
            }
        }

        public static string Remove(Photo p, float[] mask, CancelToken ct)
        {
            int w = p.W, h = p.H, grow = Math.Max(2, Math.Max(w, h) / 260);
            float[] m = Plane.Box(mask, w, h, grow);
            for (int i = 0; i < m.Length; i++) m[i] = m[i] > 0.12f || mask[i] > 0.4f ? 1 : 0;
            double all = 0;
            foreach (float v in m) all += v;
            if (all < 1) return "nothing is marked there";
            if (all > 0.7 * w * h) return "that is most of the picture; crop instead";
            int s = Math.Max(1, Math.Max(w, h) / 900), W, H;
            float[] less = Plane.Less(m, w, h, s, out W, out H), near = Plane.Box(less, W, H, Math.Max(2, Math.Max(W, H) / 45));
            List<Matte.Piece> found = new List<Matte.Piece>();
            int[] name = Matte.Pieces(near, W, H, 0.0005f, found);
            foreach (Matte.Piece z in found)
            {
                if (ct != null && ct.IsCancelled) return "stopped";
                Matte.Piece q = new Matte.Piece { Id = z.Id };
                float[] own = new float[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int o = y * w + x;
                        if (m[o] <= 0 || name[y / s * W + x / s] != z.Id) continue;
                        own[o] = 1;
                        q.Count++;
                        if (x < q.X0) q.X0 = x;
                        if (x > q.X1) q.X1 = x;
                        if (y < q.Y0) q.Y0 = y;
                        if (y > q.Y1) q.Y1 = y;
                    }
                if (q.Count > 0) One(p, own, q);
            }
            return null;
        }

        public static int Dust(Photo p, double much)
        {
            int w = p.W, h = p.H, done = 0;
            float[] m = Marks(p, much);
            List<Matte.Piece> found = new List<Matte.Piece>();
            int[] name = Matte.Pieces(m, w, h, 0.5f, found);
            int most = (int)(w * (double)h * 0.004);
            float[][] c = { p.R, p.G, p.B };
            foreach (Matte.Piece q in found)
            {
                int wide = q.X1 - q.X0 + 1, high = q.Y1 - q.Y0 + 1;
                if (q.Count < 3 || q.Count > most) continue;
                double thick = q.Count / Math.Max(1, Math.Sqrt((double)wide * wide + high * high));
                if (thick > Math.Max(w, h) / 90.0) continue;
                int pad = (int)Math.Max(6, thick * 4), x0 = Math.Max(0, q.X0 - pad), y0 = Math.Max(0, q.Y0 - pad), x1 = Math.Min(w, q.X1 + pad + 1), y1 = Math.Min(h, q.Y1 + pad + 1), cw = x1 - x0, ch = y1 - y0;
                float[] hole = new float[cw * ch];
                for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++) hole[y * cw + x] = name[(y + y0) * w + x + x0] == q.Id ? 1 : 0;
                hole = Plane.Box(hole, cw, ch, Math.Max(1, (int)Math.Round(thick * 0.35)));
                for (int i = 0; i < hole.Length; i++) hole[i] = hole[i] > 0.02f ? 1 : 0;
                int move = (int)Math.Max(3, thick * 2.5), dx = wide >= high ? 0 : move, dy = wide >= high ? move : 0;
                for (int k = 0; k < 3; k++)
                {
                    float[] part = Plane.Part(c[k], w, h, x0, y0, cw, ch), flat = Membrane(part, hole, cw, ch), soft = Plane.Soft(part, cw, ch, 1.4);
                    for (int y = 0; y < ch; y++)
                        for (int x = 0; x < cw; x++)
                        {
                            int i = y * cw + x;
                            if (hole[i] <= 0) continue;
                            int u = x + dx < cw ? x + dx : x - dx, v = y + dy < ch ? y + dy : y - dy, o = Math.Max(0, Math.Min(ch - 1, v)) * cw + Math.Max(0, Math.Min(cw - 1, u));
                            float grain = hole[o] > 0 ? 0 : part[o] - soft[o];
                            c[k][(y + y0) * w + x + x0] = Math.Max(0, flat[i] + grain * 0.8f);
                        }
                }
                done++;
            }
            return done;
        }

        public static float[] Marks(Photo p, double much)
        {
            int w = p.W, h = p.H, side = Math.Max(w, h), r = Math.Max(2, side / 420);
            float[] y = Code(p.Light()), m = new float[w * h];
            float[] calm = Plane.Soft(y, w, h, Math.Max(0.6, side / 3500.0)), mid = Middle(calm, w, h, r);
            float[] d = new float[w * h];
            for (int i = 0; i < d.Length; i++) d[i] = Math.Abs(calm[i] - mid[i]);
            float[] usual = Plane.Box(d, w, h, Math.Max(8, side / 40));
            float line = (float)(0.16 - 0.12 * Math.Max(0, Math.Min(1, much)));
            for (int i = 0; i < d.Length; i++) m[i] = d[i] > line && d[i] > usual[i] * 4.5f ? 1 : 0;
            return m;
        }

        static float[] Middle(float[] p, int w, int h, int r)
        {
            float[] t = new float[w * h];
            Photo.Rows(h, delegate(int y0, int y1)
            {
                float[] v = new float[25];
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int n = 0;
                        for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) v[n++] = p[Math.Max(0, Math.Min(h - 1, y + j * r)) * w + Math.Max(0, Math.Min(w - 1, x + i * r))];
                        Array.Sort(v);
                        t[y * w + x] = v[12];
                    }
            });
            return t;
        }
    }
}
