using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MinGent.Workspace
{
    static class NameTags
    {
        public static Vec3[] Dots(Mesh m, Vec3 by, int most)
        {
            List<double> sum = new List<double>();
            double all = 0;
            foreach (int[] t in m.Triangles) { all += (m.Vertices[t[1]] - m.Vertices[t[0]]).Cross(m.Vertices[t[2]] - m.Vertices[t[0]]).Length; sum.Add(all); }
            int n = Math.Min(most, m.Triangles.Count);
            Vec3[] r = new Vec3[n];
            for (int i = 0; i < n; i++)
            {
                int k = m.Triangles.Count <= most ? i : sum.BinarySearch(all * (i + 0.5) / n);
                if (k < 0) k = Math.Min(~k, m.Triangles.Count - 1);
                int[] t = m.Triangles[k];
                r[i] = (m.Vertices[t[0]] + m.Vertices[t[1]] + m.Vertices[t[2]]) * (1 / 3.0) + by;
            }
            return r;
        }

        public sealed class Ground
        {
            public readonly int W, H, Cell;
            public readonly int[] Who;
            public readonly double[] Near;
            public readonly bool[] Dashed;

            public Ground(int width, int height, int cell)
            {
                Cell = cell;
                W = width / cell + 1;
                H = height / cell + 1;
                Who = new int[W * H];
                Near = new double[W * H];
                Dashed = new bool[W * H];
                for (int i = 0; i < Near.Length; i++) { Who[i] = -1; Near[i] = -double.MaxValue; }
            }

            void Put(int x, int y, double d, int who)
            {
                if (x < 0 || y < 0 || x >= W || y >= H) return;
                int k = y * W + x;
                if (d <= Near[k]) return;
                Near[k] = d;
                Who[k] = who;
            }

            public void Fill(PointF a, PointF b, PointF c, double da, double db, double dc, int who)
            {
                float k = 1f / Cell;
                float ax = a.X * k, ay = a.Y * k, bx = b.X * k, by = b.Y * k, cx = c.X * k, cy = c.Y * k;
                Put((int)Math.Floor(ax), (int)Math.Floor(ay), da, who);
                Put((int)Math.Floor(bx), (int)Math.Floor(by), db, who);
                Put((int)Math.Floor(cx), (int)Math.Floor(cy), dc, who);
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
                float all = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay);
                if (Math.Abs(all) < 1e-6f) return;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float u = ((bx - px) * (cy - py) - (cx - px) * (by - py)) / all, v = ((cx - px) * (ay - py) - (ax - px) * (cy - py)) / all, w = 1 - u - v;
                        if (u < 0 || v < 0 || w < 0) continue;
                        Put(x, y, u * da + v * db + w * dc, who);
                    }
            }

            public void Dash(PointF a, PointF b)
            {
                int n = Math.Max(1, (int)(2 * Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) / Cell));
                for (int i = 0; i <= n; i++)
                {
                    int x = (int)((a.X + (b.X - a.X) * i / n) / Cell), y = (int)((a.Y + (b.Y - a.Y) * i / n) / Cell);
                    if (x >= 0 && y >= 0 && x < W && y < H) Dashed[y * W + x] = true;
                }
            }

            public bool Struck(RectangleF r)
            {
                for (int y = Math.Max(0, (int)(r.Top / Cell)); y <= Math.Min(H - 1, (int)(r.Bottom / Cell)); y++)
                    for (int x = Math.Max(0, (int)(r.Left / Cell)); x <= Math.Min(W - 1, (int)(r.Right / Cell)); x++) if (Dashed[y * W + x]) return true;
                return false;
            }

            public RectangleF Drawn()
            {
                int x0 = W, y0 = H, x1 = -1, y1 = -1;
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (Who[y * W + x] >= 0 || Dashed[y * W + x]) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                return x1 < 0 ? RectangleF.Empty : RectangleF.FromLTRB(x0 * Cell, y0 * Cell, (x1 + 1) * Cell, (y1 + 1) * Cell);
            }

            public int At(float x, float y)
            {
                int cx = (int)(x / Cell), cy = (int)(y / Cell);
                return x < 0 || y < 0 || cx >= W || cy >= H ? -1 : Who[cy * W + cx];
            }

            public bool Free(float x, float y, double d, double slack)
            {
                int cx = (int)(x / Cell), cy = (int)(y / Cell);
                return x < 0 || y < 0 || cx >= W || cy >= H || Who[cy * W + cx] < 0 || d > Near[cy * W + cx] - slack;
            }

            public List<PointF> Of(Predicate<int> own)
            {
                List<PointF> r = new List<PointF>();
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (Who[y * W + x] >= 0 && own(Who[y * W + x])) r.Add(new PointF((x + 0.5f) * Cell, (y + 0.5f) * Cell));
                return r;
            }

            public int Covered(RectangleF r)
            {
                int n = 0;
                for (int y = Math.Max(0, (int)(r.Top / Cell)); y <= Math.Min(H - 1, (int)(r.Bottom / Cell)); y++)
                    for (int x = Math.Max(0, (int)(r.Left / Cell)); x <= Math.Min(W - 1, (int)(r.Right / Cell)); x++) if (Who[y * W + x] >= 0) n++;
                return n;
            }
        }

        public sealed class Call
        {
            public string Text;
            public List<int> Pieces;
            public SizeF Size;
            public RectangleF Box;
            public PointF From, To;
            public bool Shown;
            internal readonly List<Spot> Spots = new List<Spot>();
            internal int Seen;
        }

        internal sealed class Spot { public int Who = -1; public RectangleF Part; public List<PointF> Inner; public int Seen; }

        static float Far(PointF p, RectangleF r)
        {
            float dx = Math.Max(0, Math.Max(r.Left - p.X, p.X - r.Right)), dy = Math.Max(0, Math.Max(r.Top - p.Y, p.Y - r.Bottom));
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        static bool Crosses(PointF a, PointF b, PointF c, PointF d)
        {
            Func<PointF, PointF, PointF, float> side = delegate(PointF p, PointF q, PointF r) { return (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X); };
            return side(a, b, c) > 0 != side(a, b, d) > 0 && side(c, d, a) > 0 != side(c, d, b) > 0;
        }

        static bool Through(PointF a, PointF b, RectangleF r)
        {
            for (int i = 0; i <= 24; i++) if (r.Contains(a.X + (b.X - a.X) * i / 24f, a.Y + (b.Y - a.Y) * i / 24f)) return true;
            return false;
        }

        static void Look(List<Call> l, Ground g)
        {
            foreach (Call c in l)
            {
                c.Shown = false;
                c.Spots.Clear();
                foreach (int who in c.Pieces.GetRange(0, Math.Min(8, c.Pieces.Count)))
                {
                    int me = who;
                    List<PointF> all = g.Of(delegate(int w) { return w == me; });
                    if (all.Count == 0) continue;
                    float x0 = float.MaxValue, y0 = float.MaxValue, x1 = -float.MaxValue, y1 = -float.MaxValue;
                    foreach (PointF p in all) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
                    Spot s = new Spot { Who = me, Part = RectangleF.FromLTRB(x0, y0, x1, y1), Seen = all.Count };
                    for (int deep = 3; deep >= 1; deep--)
                    {
                        float d = deep * g.Cell;
                        s.Inner = all.FindAll(delegate(PointF p)
                        {
                            for (int k = 0; k < 8; k++) if (g.At(p.X + (float)Math.Cos(k * Math.PI / 4) * d, p.Y + (float)Math.Sin(k * Math.PI / 4) * d) != me) return false;
                            return true;
                        });
                        if (s.Inner.Count > 0) break;
                    }
                    if (s.Inner.Count == 0) s.Inner = all;
                    c.Spots.Add(s);
                }
            }
        }

        public static void Beside(List<Call> l, Ground g, RectangleF area, float gap, Dictionary<string, int> last)
        {
            if (last == null) Look(l, g);
            foreach (Call c in l) { c.Shown = false; c.Seen = 0; foreach (Spot s in c.Spots) c.Seen = Math.Max(c.Seen, s.Seen); }
            List<Call> todo = l.FindAll(delegate(Call c) { return c.Spots.Count > 0; });
            if (last == null) todo.Sort(delegate(Call a, Call b) { return a.Seen.CompareTo(b.Seen); });
            for (int round = 0; round < (last == null ? 3 : 2); round++)
                foreach (Call c in todo)
                {
                    c.Shown = false;
                    double best = double.MaxValue;
                    int was = -1, now = -1;
                    if (last == null || !last.TryGetValue(c.Text, out was)) was = -1;
                    RectangleF where = RectangleF.Empty;
                    PointF from = PointF.Empty, to = PointF.Empty;
                    for (int n = 0; n < c.Spots.Count; n++)
                    {
                        Spot s = c.Spots[n];
                        PointF mid = new PointF(s.Part.X + s.Part.Width / 2, s.Part.Y + s.Part.Height / 2);
                        double shy = 3 * (1 - (double)s.Seen / c.Seen);
                        for (int ring = 0; ring < 9; ring++)
                            for (int k = 0; k < 24; k++)
                            {
                                double turn = k * Math.PI / 12, vx = Math.Cos(turn), vy = Math.Sin(turn), off = gap * (0.8 + ring * (0.9 + ring * 0.16));
                                double hx = s.Part.Width / 2 + c.Size.Width / 2 + off, hy = s.Part.Height / 2 + c.Size.Height / 2 + off;
                                double go = Math.Min(Math.Abs(vx) < 1e-6 ? double.MaxValue : hx / Math.Abs(vx), Math.Abs(vy) < 1e-6 ? double.MaxValue : hy / Math.Abs(vy));
                                RectangleF box = new RectangleF((float)(mid.X + vx * go - c.Size.Width / 2), (float)(mid.Y + vy * go - c.Size.Height / 2), c.Size.Width, c.Size.Height);
                                if (!area.Contains(box)) continue;
                                RectangleF wide = RectangleF.Inflate(box, gap * 0.35f, gap * 0.35f);
                                if (l.Exists(delegate(Call o) { return o != c && o.Shown && o.Box.IntersectsWith(wide); })) continue;
                                int over = g.Covered(wide);
                                int code = n * 1000 + ring * 24 + k;
                                double cost = shy - (code == was ? 4 : 0) + (over == 0 ? 0 : 7 + 30.0 * over * g.Cell * g.Cell / (wide.Width * wide.Height)) + (g.Struck(box) ? 2.5 : 0);
                                if (cost >= best) continue;
                                PointF spot = s.Inner[0];
                                float near = float.MaxValue;
                                foreach (PointF p in s.Inner) { float d = Far(p, box); if (d < near) { near = d; spot = p; } }
                                PointF edge = new PointF(Math.Max(box.Left, Math.Min(box.Right, spot.X)), Math.Max(box.Top, Math.Min(box.Bottom, spot.Y)));
                                cost += near / gap * 0.55;
                                int others = 0, steps = Math.Max(1, (int)(near / g.Cell));
                                for (int i = 0; i < steps; i++) { int who = g.At(spot.X + (edge.X - spot.X) * i / steps, spot.Y + (edge.Y - spot.Y) * i / steps); if (who >= 0 && (s.Who >= 0 ? who != s.Who : !s.Part.Contains(spot.X + (edge.X - spot.X) * i / steps, spot.Y + (edge.Y - spot.Y) * i / steps))) others++; }
                                cost += others * g.Cell / gap * 1.6;
                                foreach (Call o in l)
                                {
                                    if (o == c || !o.Shown) continue;
                                    if (Through(spot, edge, o.Box)) cost += 30;
                                    if (Crosses(spot, edge, o.From, o.To)) cost += 12;
                                    if (Through(o.From, o.To, box)) cost += 30;
                                }
                                if (cost >= best) continue;
                                best = cost;
                                now = code;
                                where = box;
                                from = spot;
                                to = edge;
                            }
                    }
                    if (best == double.MaxValue) { if (last != null) last.Remove(c.Text); continue; }
                    if (last != null) last[c.Text] = now;
                    c.Box = where;
                    c.From = from;
                    c.To = to;
                    c.Shown = true;
                }
        }

        public static void Put(Graphics g, List<Call> l, Ground ground, Font f, Color ink, Color paper, int alpha, float unit)
        {
            Func<int, Color, Color> thin = delegate(int a, Color c) { return Color.FromArgb(a * alpha / 255, c); };
            using (SolidBrush text = new SolidBrush(thin(255, ink)))
            using (SolidBrush plate = new SolidBrush(thin(225, paper)))
            using (Pen halo = new Pen(thin(200, paper), 4.6f * unit))
            using (Pen line = new Pen(thin(255, ink), 1.7f * unit))
            {
                foreach (Call c in l)
                {
                    if (!c.Shown) continue;
                    float r = 5 * unit, d = 3.6f * unit;
                    g.DrawLine(halo, c.From, c.To);
                    g.DrawLine(line, c.From, c.To);
                    g.FillEllipse(plate, c.From.X - r, c.From.Y - r, 2 * r, 2 * r);
                    g.FillEllipse(text, c.From.X - d, c.From.Y - d, 2 * d, 2 * d);
                }
                foreach (Call c in l)
                {
                    if (!c.Shown) continue;
                    if (ground.Covered(c.Box) > 0 || ground.Struck(c.Box)) using (GraphicsPath gp = Glyphs.RoundF(RectangleF.Inflate(c.Box, 5 * unit, unit), 5 * unit)) g.FillPath(plate, gp);
                    g.DrawString(c.Text, f, text, new PointF(c.Box.X + unit, c.Box.Y), StringFormat.GenericTypographic);
                }
            }
        }
    }
}
