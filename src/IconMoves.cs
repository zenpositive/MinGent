using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MinGent
{
    static partial class AppIcons
    {
        const float Pi = (float)Math.PI;

        static float Sin(double a) { return (float)Math.Sin(a); }
        static float Cos(double a) { return (float)Math.Cos(a); }
        static float Span(float p, float a, float b) { return Math.Max(0, Math.Min(1, (p - a) / (b - a))); }
        static float Ease(float p) { return p < 0.5f ? 4 * p * p * p : 1 - (float)Math.Pow(2 - 2 * p, 3) / 2; }
        static float Out(float p) { return 1 - (1 - p) * (1 - p) * (1 - p); }
        static float Go(float p, float a, float b) { return Ease(Span(p, a, b)); }
        static float There(float p, float a, float b, float c, float d) { return Go(p, a, b) - Go(p, c, d); }
        static float Drop(float p, float a, float b)
        {
            float q = Span(p, a, b);
            return q < 0.55f ? (q / 0.55f) * (q / 0.55f) : 1 - 0.22f * Sin((q - 0.55f) / 0.45f * Pi);
        }

        sealed class Stage
        {
            public Graphics G;
            public Shape S;
            public Color Ink, Green;

            void Fill(GraphicsPath p, Color c, float alpha, Matrix m)
            {
                if (p == null || alpha <= 0.004f) return;
                GraphicsState was = m == null ? null : G.Save();
                if (m != null) G.MultiplyTransform(m);
                using (SolidBrush b = new SolidBrush(alpha >= 1 ? c : Color.FromArgb((int)(c.A * alpha), c))) G.FillPath(b, p);
                if (m != null) { G.Restore(was); m.Dispose(); }
            }

            public void Base(Matrix m = null, float alpha = 1) { Fill(S.Ink, Ink, alpha, m); }
            public void Live(Matrix m = null, float alpha = 1) { Fill(S.Beside, Green, alpha, m); }
            public void Base(int part, Matrix m = null, float alpha = 1) { Fill(S.Part(false, part), Ink, alpha, m); }
            public void Live(int part, Matrix m = null, float alpha = 1) { Fill(S.Part(true, part), Green, alpha, m); }

            public void Bar(float x, float h, bool green)
            {
                using (GraphicsPath p = Round(x - 1, 9 - h / 2, 2, h, 1)) using (SolidBrush b = new SolidBrush(green ? Green : Ink)) G.FillPath(b, p);
            }

            public void Within(RectangleF r, Action draw)
            {
                GraphicsState was = G.Save();
                G.SetClip(r, CombineMode.Intersect);
                draw();
                G.Restore(was);
            }

            public void Line(PointF[] l, float from, float to, float thick, Color c)
            {
                int a = (int)Math.Round(from * (l.Length - 1)), z = (int)Math.Round(to * (l.Length - 1));
                if (z - a < 1) return;
                PointF[] cut = new PointF[z - a + 1];
                Array.Copy(l, a, cut, 0, cut.Length);
                using (Pen p = new Pen(c, thick) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) G.DrawLines(p, cut);
            }

            public void Dot(PointF at, float r, Color c) { if (r > 0.05f) using (SolidBrush b = new SolidBrush(c)) G.FillEllipse(b, at.X - r, at.Y - r, 2 * r, 2 * r); }
        }

        static Matrix By(float x, float y) { return new Matrix(1, 0, 0, 1, x, y); }
        static Matrix Turn(float degrees, float x, float y) { Matrix m = new Matrix(); m.RotateAt(degrees, new PointF(x, y)); return m; }
        static Matrix Size(float sx, float sy, float x, float y) { return new Matrix(sx, 0, 0, sy, x - x * sx, y - y * sy); }
        static Matrix And(Matrix a, Matrix b) { a.Multiply(b, MatrixOrder.Append); b.Dispose(); return a; }

        static PointF At(PointF[] l, float p)
        {
            float x = Math.Max(0, Math.Min(1, p)) * (l.Length - 1);
            int i = Math.Min(l.Length - 2, (int)x);
            return new PointF(l[i].X + (l[i + 1].X - l[i].X) * (x - i), l[i].Y + (l[i + 1].Y - l[i].Y) * (x - i));
        }

        static float Ticks(float t, float each, int teeth)
        {
            float n = t / each, whole = (float)Math.Floor(n), p = n - whole;
            return (whole + Go(p, 0, 0.62f) + 0.12f * Sin(Span(p, 0.4f, 0.8f) * Pi)) * 360f / teeth;
        }

        static GraphicsPath Face(PointF[] q, float gap, float round)
        {
            int n = q.Length;
            float area = 0;
            for (int i = 0; i < n; i++) area += q[i].X * q[(i + 1) % n].Y - q[(i + 1) % n].X * q[i].Y;
            float way = Math.Sign(area);
            PointF[] c = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                PointF a = q[(i + n - 1) % n], b = q[i], d = q[(i + 1) % n];
                float ux = b.X - a.X, uy = b.Y - a.Y, vx = d.X - b.X, vy = d.Y - b.Y, ul = (float)Math.Sqrt(ux * ux + uy * uy), vl = (float)Math.Sqrt(vx * vx + vy * vy);
                if (ul < 0.4f || vl < 0.4f) return null;
                ux /= ul; uy /= ul; vx /= vl; vy /= vl;
                float sin = ux * vy - uy * vx;
                if (Math.Abs(sin) < 0.08f) return null;
                float px = -uy * way * gap, py = ux * way * gap, rx = -vy * way * gap, ry = vx * way * gap, k = ((rx - px) * vy - (ry - py) * vx) / sin;
                c[i] = new PointF(b.X + px + ux * k, b.Y + py + uy * k);
            }
            float left = 0;
            for (int i = 0; i < n; i++) left += c[i].X * c[(i + 1) % n].Y - c[(i + 1) % n].X * c[i].Y;
            if (left * way < 1.2f) return null;
            for (int i = 0; i < n; i++) if ((c[(i + 1) % n].X - c[i].X) * (q[(i + 1) % n].X - q[i].X) + (c[(i + 1) % n].Y - c[i].Y) * (q[(i + 1) % n].Y - q[i].Y) <= 0) return null;
            GraphicsPath g = new GraphicsPath();
            for (int i = 0; i < n; i++)
            {
                PointF a = c[(i + n - 1) % n], b = c[i], d = c[(i + 1) % n];
                float ul = Dist(a, b), vl = Dist(b, d), r = Math.Min(round, Math.Min(ul, vl) * 0.45f);
                PointF s = new PointF(b.X + (a.X - b.X) * r / ul, b.Y + (a.Y - b.Y) * r / ul), e = new PointF(b.X + (d.X - b.X) * r / vl, b.Y + (d.Y - b.Y) * r / vl);
                g.AddBezier(s, new PointF(s.X + (b.X - s.X) * 0.6f, s.Y + (b.Y - s.Y) * 0.6f), new PointF(e.X + (b.X - e.X) * 0.6f, e.Y + (b.Y - e.Y) * 0.6f), e);
            }
            g.CloseFigure();
            return g;
        }

        static float Dist(PointF a, PointF b) { return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }

        static void Turning(Stage s, float t)
        {
            float p = t % 1.7f / 1.7f;
            double turn = Math.PI / 4 + Math.PI / 2 * Go(p, 0, 0.8f);
            const float half = 4.9f, tilt = 0.5774f, tall = 0.8165f, middle = 9.55f;
            PointF[] top = new PointF[4], low = new PointF[4];
            for (int i = 0; i < 4; i++)
            {
                double a = turn + i * Math.PI / 2 + Math.PI / 4;
                float x = (float)(Math.Cos(a) * 1.41421), z = (float)(Math.Sin(a) * 1.41421);
                top[i] = new PointF(9 + x * half, middle - half * tall + z * half * tilt);
                low[i] = new PointF(top[i].X, top[i].Y + 2 * half * tall * 0.93f);
            }
            for (int i = 0; i < 4; i++)
            {
                double a = turn + (i + 1) * Math.PI / 2;
                if (Math.Sin(a) <= 0.02) continue;
                int j = (i + 1) % 4;
                float away = (float)Math.Max(0, (Math.Abs(Math.Cos(a)) - 0.7072) / 0.2928);
                using (GraphicsPath f = Face(new[] { top[i], top[j], low[j], low[i] }, 0.53f, 0.9f))
                    if (f != null) using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(s.Ink.A * (1 - 0.5f * away)), s.Ink))) s.G.FillPath(b, f);
            }
            using (GraphicsPath f = Face(top, 0.53f, 0.9f)) if (f != null) using (SolidBrush b = new SolidBrush(s.Green)) s.G.FillPath(b, f);
        }

        static readonly PointF[] Wells = { new PointF(5.9f, 9.6f), new PointF(7.7f, 5.2f), new PointF(12, 5.7f) };
        static readonly PointF[] Twig = Curve(4.5f, 13.5f, 8, 12.4f, 13.5f, 12.6f, 13.5f, 8.4f);

        static PointF[] Curve(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
        {
            PointF[] l = new PointF[33];
            for (int k = 0; k <= 32; k++) { float q = k / 32f, u = 1 - q; l[k] = new PointF(u * u * u * ax + 3 * u * u * q * bx + 3 * u * q * q * cx + q * q * q * dx, u * u * u * ay + 3 * u * u * q * by + 3 * u * q * q * cy + q * q * q * dy); }
            return l;
        }

        static GraphicsPath Round(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            float d = r * 2;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static bool Pose(string name, Stage s, float t)
        {
            float p, q, a;
            switch (name)
            {
                case "thought":
                    p = t % 4.2f;
                    s.Within(new RectangleF(-1, 4.7f, 20, 14), delegate { s.Base(); });
                    for (int side = 0; side < 2; side++)
                    {
                        a = p - (side == 0 ? 1.5f : 3.4f);
                        a = a > 0 && a < 0.42f ? 0.42f * Sin(a / 0.42f * 2 * Pi) * (1 - a / 0.42f) : 0;
                        s.Within(new RectangleF(side == 0 ? -2 : 9, -2, 11, 7.2f), delegate { s.Base(new Matrix(1, 0, a, 1, -5 * a, 0)); });
                    }
                    s.Live(Turn(Ticks(t, 0.42f, 7), 9, 10.2f));
                    return true;
                case "search":
                    a = t * 2 * Pi / 1.7f;
                    Matrix look = By(1.15f * Sin(a), 0.95f * (1 - Cos(a)) - 0.95f);
                    s.Base(look.Clone());
                    s.Live(look);
                    return true;
                case "pencil":
                    p = t % 1.5f / 1.5f;
                    q = Span(p, 0, 0.72f);
                    Matrix write = And(Turn(3.5f * Sin(q * 6 * Pi), 3, 15), By(-1.1f + 2.4f * q - 2.4f * Go(p, 0.76f, 1) + 1.1f - 1.1f * 1, 0.45f * Sin(q * 6 * Pi) - 0.9f * There(p, 0.74f, 0.84f, 0.88f, 1)));
                    s.Base(write.Clone());
                    s.Live(write);
                    return true;
                case "file":
                case "office":
                    p = t % 1.7f / 1.7f;
                    a = There(p, 0.1f, 0.38f, 0.5f, 0.8f);
                    s.Base();
                    s.Live(Size(1 - 0.75f * a, 1 - 0.75f * a, 10, 7));
                    return true;
                case "folder":
                    p = t % 1.5f / 1.5f;
                    a = There(p, 0.08f, 0.34f, 0.44f, 0.72f);
                    s.Live(By(0, -1.7f * a));
                    s.Base(And(new Matrix(1, 0, 0.16f * a, 1, -0.16f * a * 15, 0), Size(1, 1 - 0.1f * a, 9, 15)));
                    return true;
                case "terminal":
                    p = t % 1.8f / 1.8f;
                    s.Live(By(0.9f * There(p, 0, 0.1f, 0.12f, 0.24f), 0));
                    s.Base(Size(0.12f + 0.88f * Go(p, 0.14f, 0.5f), 1, 9.5f, 14), p < 0.56f || p > 0.7f && p < 0.86f ? 1 : 0.12f);
                    return true;
                case "code":
                    p = t % 1.6f / 1.6f;
                    a = There(p, 0.02f, 0.24f, 0.62f, 0.86f);
                    s.Base(0, By(-0.8f * a, 0));
                    s.Base(1, By(0.8f * a, 0));
                    q = Go(p, 0.16f, 0.5f);
                    if (p < 0.14f) s.Live(null, 1 - Span(p, 0.04f, 0.14f)); else s.Within(new RectangleF(0, 0, 18, 2.6f + 13.4f * q), delegate { s.Live(); });
                    return true;
                case "table":
                    p = t % 1.8f / 1.8f;
                    s.Live();
                    for (int i = 0; i < 4; i++) { int[] order = { 0, 3, 1, 2 }; float on = 0.09f + 0.13f * i; s.Base(order[i], null, 0.18f + 0.82f * (p < on ? 1 - Go(p, 0, 0.09f) : Go(p, on, on + 0.16f))); }
                    return true;
                case "chart":
                    p = t % 1.9f / 1.9f;
                    s.Base(1, Size(1, 1 - 0.55f * There(p, 0, 0.16f, 0.2f, 0.46f), 9, 16));
                    s.Live(Size(1, 1 - 0.6f * There(p, 0.05f, 0.21f, 0.27f, 0.54f), 9, 16));
                    s.Base(0, Size(1, 1 - 0.55f * There(p, 0.1f, 0.26f, 0.34f, 0.62f), 9, 16));
                    return true;
                case "pdf":
                    p = t % 1.5f / 1.5f;
                    q = Span(p, 0, 0.72f);
                    s.Base();
                    s.Live(And(Turn(3 * Sin(q * 6 * Pi), 8, 16), By(1.3f * q - 1.3f * Go(p, 0.76f, 1), 0.35f * Sin(q * 6 * Pi) - 0.8f * There(p, 0.74f, 0.84f, 0.88f, 1))));
                    return true;
                case "image":
                    p = t % 2.2f / 2.2f;
                    s.Base();
                    a = Out(Span(p, 0.04f, 0.42f));
                    s.Live(And(Size(0.35f + 0.65f * a, 0.35f + 0.65f * a, 11.4f, 7.6f), By(1.4f * (1 - a), 3.6f * (1 - a))), Span(p, 0.02f, 0.16f) * (1 - Span(p, 0.86f, 0.98f)));
                    return true;
                case "cube": Turning(s, t); return true;
                case "design":
                    p = t % 2.4f / 2.4f;
                    s.Base();
                    int hop = p < 0.3f ? 0 : p < 0.6f ? 1 : 2;
                    q = Go(p, 0.06f + 0.3f * hop, 0.26f + 0.3f * hop);
                    PointF from = Wells[hop], to = Wells[(hop + 1) % 3];
                    s.Dot(new PointF(from.X + (to.X - from.X) * q, from.Y + (to.Y - from.Y) * q - 2.6f * Sin(q * Pi)), 1.35f + 0.45f * Sin(q * Pi), s.Green);
                    return true;
                case "film":
                    p = t % 2.6f / 2.6f;
                    s.Base();
                    q = 2 + 8 * Span(p, 0.04f, 0.86f);
                    using (GraphicsPath run = Round(4, 11, q, 2, 0.99f)) using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(255 * (1 - Span(p, 0.92f, 1))), s.Green))) s.G.FillPath(b, run);
                    return true;
                case "globe":
                case "cursor":
                case "app":
                    p = t % 1.9f / 1.9f;
                    a = There(p, 0.04f, 0.2f, 0.72f, 0.92f);
                    q = 1 - 0.24f * There(p, 0.26f, 0.33f, 0.33f, 0.41f) - 0.24f * There(p, 0.46f, 0.53f, 0.53f, 0.61f);
                    s.Base();
                    s.Live(And(Size(q, q, 9.2f, 9.2f), By(-0.7f * a, -0.7f * a)));
                    return true;
                case "checklist":
                    p = t % 2f / 2f;
                    s.Base();
                    s.Within(new RectangleF(0, 0, 1.4f + 6.6f * Out(Span(p, 0.06f, 0.28f)), 9), delegate { s.Live(null, 1 - Span(p, 0.9f, 1)); });
                    s.Within(new RectangleF(0, 9, 1.4f + 6.6f * Out(Span(p, 0.34f, 0.56f)), 9), delegate { s.Live(null, 1 - Span(p, 0.9f, 1)); });
                    return true;
                case "branch":
                    p = t % 1.9f / 1.9f;
                    q = Go(p, 0.04f, 0.5f);
                    s.Base();
                    PointF node = q < 0.8f ? At(Twig, q / 0.8f) : new PointF(13.5f, 8.4f - 3.4f * (q - 0.8f) / 0.2f);
                    s.Dot(node, 1.5f + Go(p, 0.3f, 0.5f) - 2.5f * Go(p, 0.86f, 0.98f), s.Green);
                    return true;
                case "notes":
                    p = t % 1.6f / 1.6f;
                    s.Base();
                    s.Live(Size(0.12f + 0.88f * Go(p, 0.06f, 0.54f), 1, 6, 12), 1 - Span(p, 0.86f, 0.98f));
                    return true;
                case "ask":
                    p = t % 2.2f / 2.2f;
                    s.Base();
                    s.Live(Turn(15 * (Go(p, 0.04f, 0.18f) - 2 * Go(p, 0.22f, 0.4f) + Go(p, 0.44f, 0.58f)), 9, 9));
                    return true;
                case "wave":
                    for (int i = 0; i < 5; i++)
                    {
                        float h = 0.62f + 0.38f * Sin(t * 2 * Pi / 1.1f + i * 1.25f);
                        s.Bar(3 + 3 * i, new[] { 6, 12, 8, 14, 6 }[i] * h, i == 1 || i == 3);
                    }
                    return true;
                case "history":
                    s.Base();
                    s.Live(Turn(t % 2.4f / 2.4f * 360, 9, 9));
                    return true;
                case "bookmark":
                    p = t % 1.7f / 1.7f;
                    s.Live();
                    s.Base(By(0, 1.4f * There(p, 0.06f, 0.26f, 0.4f, 0.66f)));
                    return true;
                case "trash":
                    p = t % 1.6f / 1.6f;
                    s.Base();
                    s.Live(And(Turn(16 * There(p, 0.06f, 0.3f, 0.46f, 0.66f), 15.4f, 5), By(0, -0.5f * There(p, 0.06f, 0.3f, 0.46f, 0.66f))));
                    return true;
            }
            return false;
        }
    }
}
