using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MinGent.Workspace
{
    sealed class Neat
    {
        const int Faint = 9;
        readonly Rectangle g;
        readonly int[] px;
        int paper, ink = 22;

        Neat(Bitmap b, Rectangle region)
        {
            g = region;
            px = new int[g.Width * g.Height];
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try { for (int y = 0; y < g.Height; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)(y + g.Top) * d.Stride + 4 * g.Left), px, y * g.Width, g.Width); }
            finally { b.UnlockBits(d); }
        }

        int At(int x, int y) { return px[(y - g.Top) * g.Width + x - g.Left]; }

        static int Far(int a, int b)
        {
            int r = Math.Abs((a >> 16 & 255) - (b >> 16 & 255)), h = Math.Abs((a >> 8 & 255) - (b >> 8 & 255)), l = Math.Abs((a & 255) - (b & 255));
            return Math.Max(r, Math.Max(h, l));
        }

        bool Dark(int x, int y) { return Far(At(x, y), paper) > ink; }

        double Paper(List<int> seen)
        {
            if (seen.Count == 0) return 0;
            Dictionary<int, int> votes = new Dictionary<int, int>();
            int best = 0, most = 0;
            foreach (int c in seen) { int k = c >> 4 & 0x0F0F0F, n; votes.TryGetValue(k, out n); votes[k] = ++n; if (n > most) { most = n; best = k; } }
            long r = 0, h = 0, l = 0, m = 0;
            Dictionary<int, int> same0 = new Dictionary<int, int>();
            int top = 0, one = 0;
            foreach (int c in seen) if ((c >> 4 & 0x0F0F0F) == best) { int q = c & 0xFFFFFF, n; r += q >> 16; h += q >> 8 & 255; l += q & 255; m++; same0.TryGetValue(q, out n); same0[q] = ++n; if (n > top) { top = n; one = q; } }
            paper = top > m * 0.3 ? one : (int)(r / m) << 16 | (int)(h / m) << 8 | (int)(l / m);
            int same = 0;
            foreach (int c in seen) if (Far(c, paper) <= 11) same++;
            return same / (double)seen.Count;
        }

        bool Quiet(List<Point> where)
        {
            int all = 0, rough = 0;
            foreach (Point p in where)
            {
                int c = At(p.X, p.Y), d = Far(c, paper);
                if (d > 11) continue;
                all++;
                if (d <= 2) continue;
                int e = Math.Max(Far(c, At(Math.Min(g.Right - 1, p.X + 1), p.Y)), Far(c, At(p.X, Math.Min(g.Bottom - 1, p.Y + 1))));
                if (e > 0 && e <= 11) rough++;
            }
            return rough <= all * 0.02;
        }

        Rectangle Within(Rectangle r)
        {
            int[] off = new int[4];
            for (int s = 0; s < 4; s++)
            {
                bool across = s % 2 == 0;
                int most = (int)((across ? r.Width : r.Height) * 0.35);
                for (int k = 0; k < most; k++)
                {
                    int p = s == 0 ? r.Left + k : s == 1 ? r.Top + k : s == 2 ? r.Right - 1 - k : r.Bottom - 1 - k, other = 0, all = across ? r.Height : r.Width;
                    for (int q = 0; q < all; q++) if (Far(across ? At(p, r.Top + q) : At(r.Left + q, p), paper) > 5) other++;
                    if (other > all * 0.6) off[s] = k + 1; else if (k > off[s] + 3) break;
                }
            }
            return Rectangle.FromLTRB(r.Left + off[0], r.Top + off[1], r.Right - off[2], r.Bottom - off[3]);
        }

        sealed class Band
        {
            public int Top, Bottom, Foot;
            public bool Rule, Chosen;
            public int High { get { return Bottom - Top; } }
        }

        public static List<RectangleF> Lines(Bitmap b, RectangleF want, float u, double pad)
        {
            List<RectangleF> same = new List<RectangleF> { want };
            Rectangle all = new Rectangle(0, 0, b.Width, b.Height), r = Rectangle.Intersect(Rectangle.Round(want), all);
            if (r.Width < 6 || r.Height < 6) return same;
            int up = (int)Math.Min(r.Height * 0.7 + 4, 40 * u), side = (int)(50 * u) + Math.Min(r.Height, (int)(60 * u));
            Rectangle g = Rectangle.Intersect(Rectangle.FromLTRB(r.Left - side, r.Top - up, r.Right + side, r.Bottom + up), all);
            Neat n = new Neat(b, g);
            List<int> seen = new List<int>();
            int hop = Math.Max(1, (int)Math.Sqrt(r.Width * (double)r.Height / 60000));
            for (int y = r.Top; y < r.Bottom; y += hop) for (int x = r.Left; x < r.Right; x += hop) seen.Add(n.At(x, y));
            if (n.Paper(seen) < 0.45) return same;
            Rectangle whole = r;
            r = n.Within(r);
            if (r.Width < 6 || r.Height < 6) return same;
            int bend = (int)(14 * u);
            bool[] rule = new bool[g.Width];
            for (int x = g.Left; x < g.Right; x++)
            {
                int m = 0;
                for (int y = r.Top; y < r.Bottom; y++) if (n.Dark(x, y)) m++;
                rule[x - g.Left] = m >= r.Height * 0.92;
            }
            for (int x = 0; x < rule.Length; )
            {
                if (!rule[x]) { x++; continue; }
                int e = x;
                while (e < rule.Length && rule[e]) e++;
                if (e - x > Math.Max(3, 2.5 * u)) for (int i = x; i < e; i++) rule[i] = false;
                x = e;
            }
            int[] ink = new int[g.Height];
            for (int y = g.Top; y < g.Bottom; y++) for (int x = r.Left; x < r.Right; x++) if (!rule[x - g.Left] && n.Dark(x, y)) ink[y - g.Top]++;
            List<Band> bands = new List<Band>();
            for (int y = 0; y < ink.Length; )
            {
                if (ink[y] == 0) { y++; continue; }
                int e = y, most = 0;
                while (e < ink.Length && (ink[e] > 0 || e + 1 < ink.Length && ink[e + 1] > 0)) { most = Math.Max(most, ink[e]); e++; }
                Band d = new Band { Top = g.Top + y, Bottom = g.Top + e };
                d.Rule = d.High <= Math.Max(2, 2 * u) && most >= r.Width * 0.9;
                bands.Add(d);
                y = e;
            }
            for (int i = 0; i + 1 < bands.Count; )
            {
                Band a = bands[i], c = bands[i + 1];
                int gap = c.Top - a.Bottom, big = Math.Max(a.High, c.High), small = Math.Min(a.High, c.High);
                if (!a.Rule && !c.Rule && small < big * 0.4 && gap < big * 0.28) { a.Bottom = c.Bottom; bands.RemoveAt(i + 1); } else i++;
            }
            List<Band> met = new List<Band>();
            Func<Band, double> over = delegate(Band d) { return (Math.Min(d.Bottom, r.Bottom) - Math.Max(d.Top, r.Top)) / (double)d.High; };
            foreach (Band d in bands) if (!d.Rule && over(d) > 0) met.Add(d);
            if (met.Count == 0) return same;
            foreach (Band d in met)
            {
                d.Chosen = over(d) >= (met.Count == 1 ? 0.2 : 0.4);
                if (d.Top <= g.Top && g.Top > 0) d.Top = Math.Max(d.Top, r.Top);
                if (d.Bottom >= g.Bottom && g.Bottom < all.Bottom) d.Bottom = Math.Min(d.Bottom, r.Bottom);
            }
            List<int> tall = new List<int>();
            foreach (Band d in met)
            {
                int most = 0;
                for (int y = d.Top; y < d.Bottom; y++) most = Math.Max(most, ink[y - g.Top]);
                d.Foot = d.Bottom;
                while (d.Foot - 1 > d.Top + d.High / 2 && ink[d.Foot - 1 - g.Top] < most * 0.38) d.Foot--;
                if (d.Chosen) tall.Add(d.Foot - d.Top);
            }
            if (tall.Count == 0) return same;
            tall.Sort();
            int usual = tall[tall.Count / 2], line = 0;
            foreach (int t in tall) if (t <= usual * 1.6) line = Math.Max(line, t);
            List<RectangleF> bars = new List<RectangleF>();
            foreach (Band d in met)
            {
                if (!d.Chosen) continue;
                bool thing = d.High > usual * 2;
                double h = thing ? d.High : line, much = thing ? Math.Min(0.04, pad) : pad, top = (thing ? d.Top : d.Foot - h) - h * much, bottom = thing ? d.Bottom + h * much : d.Foot + h * (0.24 + pad);
                top = Math.Min(top, d.Top - 1);
                bottom = Math.Max(bottom, d.Bottom + 1);
                foreach (Band o in bands) if (o != d) { if (o.Bottom <= d.Top) top = Math.Max(top, o.Bottom + 1); else if (o.Top >= d.Bottom) bottom = Math.Min(bottom, o.Top - 1); }
                bottom = Math.Max(bottom, d.Bottom);
                bool[] col = new bool[g.Width];
                for (int x = g.Left; x < g.Right; x++) if (!rule[x - g.Left]) for (int y = d.Top; y < d.Bottom; y++) if (n.Dark(x, y)) { col[x - g.Left] = true; break; }
                int near = Math.Max(2, (int)Math.Round(line * 0.12)), wide = Math.Max(6, (int)Math.Round(line * 1.3));
                int from = r.Left - g.Left, to = r.Right - g.Left;
                while (from < to && !col[from]) from++;
                while (to > from && !col[to - 1]) to--;
                if (from >= to) continue;
                for (bool more = from <= r.Left - g.Left + near; more; ) { more = false; for (int k = 1; k <= near + 1 && from - k >= 0; k++) if (col[from - k]) { from -= k; more = true; break; } }
                for (bool more = to >= r.Right - g.Left - near; more; ) { more = false; for (int k = 0; k <= near && to + k < col.Length; k++) if (col[to + k]) { to += k + 1; more = true; break; } }
                double room = (thing ? line : h) * (pad + 0.06);
                for (int x = from; x < to; )
                {
                    int e = x, gap = 0;
                    for (int q = x; q < to; q++) { if (col[q]) { e = q + 1; gap = 0; } else if (++gap > wide) break; }
                    double left = room, right = room;
                    for (int k = 1; k <= room * 2 + 1; k++)
                    {
                        if (x - k >= 0 && (col[x - k] || rule[x - k])) { left = Math.Min(left, (k - 1) / 2.0); break; }
                        if (x - k < 0) break;
                    }
                    for (int k = 0; k <= room * 2; k++)
                    {
                        if (e + k < col.Length && (col[e + k] || rule[e + k])) { right = Math.Min(right, k / 2.0); break; }
                        if (e + k >= col.Length) break;
                    }
                    float x0 = (float)Math.Max(0, Math.Floor(g.Left + x - left)), x1 = (float)Math.Min(all.Right, Math.Ceiling(g.Left + e + right)), y0 = (float)Math.Max(0, Math.Floor(top)), y1 = (float)Math.Min(all.Bottom, Math.Ceiling(bottom));
                    bars.Add(RectangleF.FromLTRB(x0, y0, x1, y1));
                    x = e;
                    while (x < to && !col[x]) x++;
                }
            }
            if (bars.Count == 0) return same;
            int left0 = 0;
            for (int y = r.Top; y < r.Bottom && left0 < 4; y++)
            {
                bool skip = false;
                foreach (Band d in bands) if (!d.Chosen && y >= d.Top - 2 && y < d.Bottom + 2) { skip = true; break; }
                if (skip) continue;
                for (int x = r.Left; x < r.Right; x++)
                {
                    if (Far(n.At(x, y), n.paper) <= Faint) continue;
                    bool ok = r != whole && (x < r.Left + bend || x >= r.Right - bend) && (y < r.Top + bend || y >= r.Bottom - bend) && Far(n.At(x, y), n.paper) <= n.ink;
                    for (int k = Math.Max(0, x - g.Left - 2); k <= Math.Min(rule.Length - 1, x - g.Left + 2) && !ok; k++) ok = rule[k];
                    foreach (RectangleF q in bars) if (ok || x >= q.Left && x < q.Right && y >= q.Top && y < q.Bottom) { ok = true; break; }
                    if (!ok && ++left0 >= 4) break;
                }
            }
            return left0 >= 4 ? same : bars;
        }

        public struct Outline { public RectangleF At; public float Round, Gap; }

        public static Outline Frame(Bitmap b, RectangleF want, float u, float line, float round, bool border = true)
        {
            Outline o = new Outline { At = want, Round = round, Gap = 6 * u };
            Rectangle all = new Rectangle(0, 0, b.Width, b.Height), r = Rectangle.Intersect(Rectangle.Round(want), all);
            float rim = line / 2 + 1.4f * u;
            Func<RectangleF, RectangleF> inside = delegate(RectangleF q)
            {
                if (!border) return q;
                float x0 = Math.Max(rim, q.Left), y0 = Math.Max(rim, q.Top), x1 = Math.Min(b.Width - rim, q.Right), y1 = Math.Min(b.Height - rim, q.Bottom);
                return x1 - x0 < 4 || y1 - y0 < 4 ? q : RectangleF.FromLTRB(x0, y0, x1, y1);
            };
            o.At = inside(want);
            if (r.Width < 10 || r.Height < 10) return o;
            int m = (int)Math.Max(8, 12 * u);
            Rectangle g = Rectangle.Intersect(Rectangle.Inflate(r, 2 * m, 2 * m), all);
            Neat n = new Neat(b, g);
            List<int> seen = new List<int>();
            List<Point> where = new List<Point>();
            foreach (double k in new[] { 1.0, 0.6, 0.3 })
            {
                Rectangle q = Rectangle.Intersect(Rectangle.Inflate(r, (int)(m * k), (int)(m * k)), all);
                int hop = Math.Max(1, (q.Width + q.Height) / 700);
                for (int x = q.Left; x < q.Right; x += hop) { where.Add(new Point(x, q.Top)); where.Add(new Point(x, q.Bottom - 1)); }
                for (int y = q.Top; y < q.Bottom; y += hop) { where.Add(new Point(q.Left, y)); where.Add(new Point(q.Right - 1, y)); }
            }
            foreach (Point p in where) seen.Add(n.At(p.X, p.Y));
            if (n.Paper(seen) < 0.5) return o;
            if (n.Quiet(where)) n.ink = 4;
            int trimX = r.Width / 9, trimY = r.Height / 9;
            bool[] crossRow = new bool[g.Height], crossCol = new bool[g.Width];
            for (int y = r.Top; y < r.Bottom; y++) { int k = 0; for (int x = r.Left; x < r.Right; x++) if (n.Dark(x, y)) k++; crossRow[y - g.Top] = k > r.Width * 0.9 && n.Dark(Math.Max(g.Left, r.Left - m), y) | n.Dark(Math.Min(g.Right - 1, r.Right + m), y); }
            for (int x = r.Left; x < r.Right; x++) { int k = 0; for (int y = r.Top; y < r.Bottom; y++) if (n.Dark(x, y)) k++; crossCol[x - g.Left] = k > r.Height * 0.9 && n.Dark(x, Math.Max(g.Top, r.Top - m)) | n.Dark(x, Math.Min(g.Bottom - 1, r.Bottom + m)); }
            Func<int, int> inCol = delegate(int x) { int k = 0; for (int y = r.Top + trimY; y < r.Bottom - trimY; y++) if (!crossRow[y - g.Top] && n.Dark(x, y)) k++; return k; };
            Func<int, int> inRow = delegate(int y) { int k = 0; for (int x = r.Left + trimX; x < r.Right - trimX; x++) if (!crossCol[x - g.Left] && n.Dark(x, y)) k++; return k; };
            int[] at = { r.Left, r.Top, r.Right - 1, r.Bottom - 1 }, way = { -1, -1, 1, 1 }, edge = { g.Left, g.Top, g.Right - 1, g.Bottom - 1 }, got = new int[4];
            bool[] set = new bool[4];
            int[] frame = new int[4];
            int framed = 0, clean = Math.Max(3, (int)(4 * u));
            for (int s = 0; s < 4; s++)
            {
                Func<int, int> ink = s % 2 == 0 ? inCol : inRow;
                double full = (s % 2 == 0 ? r.Height - 2 * trimY : r.Width - 2 * trimX) * 0.85;
                frame[s] = -1;
                for (int k = 0; k <= m; k++) { int p = at[s] + way[s] * k; if (p < g.Left && s % 2 == 0 || p < g.Top && s % 2 == 1 || (s % 2 == 0 ? p >= g.Right : p >= g.Bottom)) break; if (ink(p) >= full) frame[s] = p; else if (frame[s] >= 0) break; }
                if (frame[s] >= 0) framed++;
                int here = at[s], limit = (int)Math.Max(24 * u, (s % 2 == 0 ? b.Width : b.Height) * 0.024);
                limit = Math.Min(limit, (s % 2 == 0 ? r.Width : r.Height) / 3);
                if (ink(here) > 0)
                {
                    int last = here, free = 0;
                    for (int k = 1; k <= 2 * m; k++)
                    {
                        int p = here + way[s] * k;
                        if (way[s] < 0 ? p < edge[s] : p > edge[s]) break;
                        if (ink(p) > 0) { last = p; free = 0; } else if (++free >= clean) break;
                    }
                    if (free >= clean && Math.Abs(last - here) <= m) { got[s] = last; set[s] = true; }
                }
                else for (int k = 1; k <= limit; k++) { int p = here - way[s] * k; if (ink(p) > 0) { got[s] = p; set[s] = true; break; } }
            }
            for (int s = 0; s < 4; s += 2)
            {
                int o2 = 2 - s;
                if (!set[s] || set[o2] || !set[1] && !set[3] || r.Height > 70 * u) continue;
                int high = (set[3] ? got[3] : r.Bottom) - (set[1] ? got[1] : r.Top);
                if (r.Height > high * 3.4) continue;
                for (int k = 1; k <= r.Width * 0.7; k++) { int p = at[o2] - way[o2] * k; if (inCol(p) > 0) { got[o2] = p; set[o2] = true; break; } }
            }
            if (framed >= 3) for (int s = 0; s < 4; s++) if (frame[s] >= 0) { got[s] = frame[s]; set[s] = true; }
            if (set[0] && set[1] && set[2] && set[3])
            {
                int half = n.Half(got[0], got[1], got[2], got[3]);
                if (half > 0)
                    for (int s = 0; s < 4; s++)
                        for (int k = 0; k <= 9; k++)
                        {
                            int p = got[s] - way[s] * k, on = 0;
                            foreach (double q in new[] { 0.35, 0.5, 0.65 }) { int x = s % 2 == 0 ? p : got[0] + (int)((got[2] - got[0]) * q), y = s % 2 == 0 ? got[1] + (int)((got[3] - got[1]) * q) : p; if (Far(n.At(x, y), n.paper) > half) on++; }
                            if (on == 3) { got[s] = p; break; }
                        }
            }
            int done = 0;
            List<double> gaps = new List<double>();
            for (int s = 0; s < 4; s++) if (set[s]) { done++; gaps.Add(way[s] * (at[s] - got[s])); }
            if (done < 2) return o;
            gaps.Sort();
            double least = line / 2 + 2.6 * u, gap = Math.Max(least, Math.Min(13 * u, (gaps[(gaps.Count - 1) / 2] + gaps[gaps.Count / 2]) / 2));
            int cl = set[0] ? got[0] : r.Left, ct = set[1] ? got[1] : r.Top, cr = set[2] ? got[2] : r.Right - 1, cb = set[3] ? got[3] : r.Bottom - 1;
            for (int s = 0; s < 4; s++)
            {
                if (!set[s]) continue;
                int span = (int)Math.Ceiling(gap + line + 2 * u);
                for (int k = 1; k <= span; k++)
                {
                    int p = got[s] + way[s] * k;
                    if (way[s] < 0 ? p < edge[s] : p > edge[s]) { if (way[s] < 0 ? p < 0 : p >= (s == 2 ? b.Width : b.Height)) gap = Math.Min(gap, Math.Max(line / 2 + 1, k - 1 - rim)); break; }
                    bool hit = false;
                    if (s % 2 == 0) { for (int y = ct; y <= cb && !hit; y++) hit = !(y >= r.Top && y < r.Bottom && crossRow[y - g.Top]) && n.Dark(p, y); }
                    else for (int x = cl; x <= cr && !hit; x++) hit = !(x >= r.Left && x < r.Right && crossCol[x - g.Left]) && n.Dark(x, p);
                    if (hit && k > 1) { gap = Math.Min(gap, Math.Max(line / 2 + 1, k / 2.0)); break; }
                }
            }
            float e = o.Gap = (float)gap;
            RectangleF box = RectangleF.FromLTRB(set[0] ? cl - e : r.Left, set[1] ? ct - e : r.Top, set[2] ? cr + 1 + e : r.Right, set[3] ? cb + 1 + e : r.Bottom);
            if (done == 4)
            {
                double bend = n.Bend(cl, ct, cr, cb);
                if (bend >= 0) o.Round = (float)Math.Max(2 * u, Math.Min(Math.Min(box.Width, box.Height) / 2, bend + gap));
            }
            o.At = inside(box);
            return o;
        }

        int Half(int l, int t, int r, int b)
        {
            int w = r - l + 1, h = b - t + 1;
            if (w < 12 || h < 12) return -1;
            List<int> deep = new List<int>();
            for (int x = l + w / 4; x <= r - w / 4; x++) { deep.Add(Far(At(x, t + 4), paper)); deep.Add(Far(At(x, b - 4), paper)); }
            deep.Sort();
            int half = deep[deep.Count / 2] / 2;
            return half < 3 || deep[deep.Count / 5] < half ? -1 : half;
        }

        double Bend(int l, int t, int r, int b)
        {
            int half = Half(l, t, r, b), w = r - l + 1, h = b - t + 1;
            if (half < 0) return -1;
            Func<int, int, bool> solid = delegate(int x, int y) { return Far(At(x, y), paper) > half; };
            int up = 0, side = 0;
            while (up < 4 && !solid(l + w / 2, t + up)) up++;
            while (side < 4 && !solid(l + side, t + h / 2)) side++;
            int most = Math.Min(w, h) / 2, k = 0;
            while (k < most && !solid(l + side + k, t + up + k)) k++;
            return k / 0.293;
        }

        public static double Busy(Bitmap b, RectangleF area)
        {
            Rectangle r = Rectangle.Intersect(Rectangle.Round(area), new Rectangle(0, 0, b.Width, b.Height));
            if (r.Width < 3 || r.Height < 3) return 1;
            Neat n = new Neat(b, r);
            double cx = r.Left + r.Width / 2.0, cy = r.Top + r.Height / 2.0, R = Math.Min(r.Width, r.Height) / 2.0;
            int hard = 0, all = 0;
            for (int y = r.Top; y < r.Bottom - 1; y++)
                for (int x = r.Left; x < r.Right - 1; x++)
                {
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > R * R) continue;
                    all++;
                    int c = n.At(x, y);
                    if (Math.Max(Far(c, n.At(x + 1, y)), Far(c, n.At(x, y + 1))) > 48) hard++;
                }
            return Math.Max(0, hard - 2.6 * R) / Math.Max(1, all);
        }
    }
}
