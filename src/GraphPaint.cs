using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace MinGent
{
    static class GraphColors
    {
        static double In(byte v) { double c = v / 255.0; return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        static double Out(double c) { return c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055; }
        static double Root(double v) { return v < 0 ? -Math.Pow(-v, 1.0 / 3) : Math.Pow(v, 1.0 / 3); }

        static double[] Lab(double r, double g, double b)
        {
            double l = Root(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b), m = Root(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b), s = Root(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
            return new[] { 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s, 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s };
        }

        public static double[] Lab(Color c) { return Lab(In(c.R), In(c.G), In(c.B)); }

        static double[] Rgb(double l, double a, double b)
        {
            double x = l + 0.3963377774 * a + 0.2158037573 * b, y = l - 0.1055613458 * a - 0.0638541728 * b, z = l - 0.0894841775 * a - 1.2914855480 * b;
            x *= x * x; y *= y * y; z *= z * z;
            return new[] { 4.0767416621 * x - 3.3077115913 * y + 0.2309699292 * z, -1.2684380046 * x + 2.6097574011 * y - 0.3413193965 * z, -0.0041960863 * x - 0.7034186147 * y + 1.7076147010 * z };
        }

        public static Color FromLab(double l, double a, double b)
        {
            double[] c = Rgb(l, a, b);
            double lo = 0, hi = 1;
            if (Bad(c))
            {
                for (int i = 0; i < 14; i++) { double k = (lo + hi) / 2; if (Bad(Rgb(l, a * k, b * k))) hi = k; else lo = k; }
                c = Rgb(l, a * lo, b * lo);
            }
            return Color.FromArgb(Byte(c[0]), Byte(c[1]), Byte(c[2]));
        }

        static bool Bad(double[] c) { foreach (double v in c) if (v < -0.0005 || v > 1.0005) return true; return false; }
        static int Byte(double v) { return Math.Max(0, Math.Min(255, (int)Math.Round(Out(Math.Max(0, Math.Min(1, v))) * 255))); }

        public static Color Lch(double l, double c, double h) { return FromLab(l, c * Math.Cos(h * Math.PI / 180), c * Math.Sin(h * Math.PI / 180)); }

        public static Color Mix(Color a, Color b, double t)
        {
            double[] p = Lab(a), q = Lab(b);
            return FromLab(p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t, p[2] + (q[2] - p[2]) * t);
        }

        static double Bright(Color c) { return 0.2126 * In(c.R) + 0.7152 * In(c.G) + 0.0722 * In(c.B); }

        public static double Contrast(Color a, Color b)
        {
            double x = Bright(a), y = Bright(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        static readonly double[][] Eyes =
        {
            new[] { 0.152286, 1.052583, -0.204868, 0.114503, 0.786281, 0.099216, -0.003882, -0.048116, 1.051998 },
            new[] { 0.367322, 0.860646, -0.227968, 0.280085, 0.672501, 0.047413, -0.011820, 0.042940, 0.968881 }
        };

        public static double Apart(Color a, Color b) { return Far(Lab(a), Lab(b)); }

        static double Far(double[] p, double[] q) { return 100 * Math.Sqrt((p[0] - q[0]) * (p[0] - q[0]) + (p[1] - q[1]) * (p[1] - q[1]) + (p[2] - q[2]) * (p[2] - q[2])); }

        public static double ApartBlind(Color a, Color b)
        {
            double least = double.MaxValue;
            double[] p = { In(a.R), In(a.G), In(a.B) }, q = { In(b.R), In(b.G), In(b.B) };
            foreach (double[] m in Eyes) least = Math.Min(least, Far(Through(m, p), Through(m, q)));
            return least;
        }

        static double[] Through(double[] m, double[] c)
        {
            Func<int, double> row = delegate(int i) { return Math.Max(0, Math.Min(1, m[i * 3] * c[0] + m[i * 3 + 1] * c[1] + m[i * 3 + 2] * c[2])); };
            return Lab(row(0), row(1), row(2));
        }

        public static Color Strong(Color c, Color ground, double least)
        {
            if (Contrast(c, ground) >= least) return c;
            double[] p = Lab(c);
            double toward = Lab(ground)[0] > 0.5 ? 0 : 1;
            for (int i = 1; i <= 40; i++)
            {
                Color t = FromLab(p[0] + (toward - p[0]) * i / 40, p[1], p[2]);
                if (Contrast(t, ground) >= least) return t;
            }
            return toward == 0 ? Color.Black : Color.White;
        }

        public static Color Upon(Color fill, Color a, Color b) { return Contrast(fill, a) >= Contrast(fill, b) ? a : b; }

        public static Color[] Pick(Color accent, Color ground, int n, IList<Color> taken, bool tonal)
        {
            List<Color> got = new List<Color>(), all = new List<Color>(taken ?? new Color[0]);
            bool dark = Lab(ground)[0] < 0.5;
            accent = Strong(accent, ground, 3);
            double[] a = Lab(accent);
            double hue = Math.Atan2(a[2], a[1]) * 180 / Math.PI;
            List<Color> first = tonal
                ? new List<Color> { accent, Mix(accent, dark ? Color.White : Color.FromArgb(0x10, 0x14, 0x18), dark ? 0.55 : 0.5), Mix(accent, ground, 0.56), Lch(dark ? 0.62 : 0.66, 0.012, hue) }
                : new List<Color> { accent, Lch(dark ? 0.80 : 0.40, 0.025, hue) };
            List<Color> rest = new List<Color>();
            double[][] levels = dark ? new[] { new[] { 0.78, 0.13 }, new[] { 0.68, 0.14 }, new[] { 0.87, 0.10 } } : new[] { new[] { 0.62, 0.15 }, new[] { 0.52, 0.13 }, new[] { 0.74, 0.14 } };
            int[] hues = { 250, 60, 30, 235, 80, 190, 145, 262, 15, 210, 100 };
            foreach (double[] l in levels) foreach (int h in all.Count + n > 7 ? new[] { 250, 60, 30, 235, 80, 190, 145, 262, 15, 210, 100, 300, 330, 345 } : hues) { Color c = Lch(l[0], l[1], h); if (Contrast(c, ground) >= (l[0] == levels[2][0] && !dark ? 2 : 2.8)) rest.Add(c); }
            while (got.Count < n)
            {
                Color best = Color.Empty;
                double most = -1;
                if (first.Count > 0)
                {
                    best = first[0];
                    first.RemoveAt(0);
                    foreach (Color o in all) if (Apart(best, o) < 12 || ApartBlind(best, o) < 6) best = Color.Empty;
                    if (best.IsEmpty) continue;
                }
                else foreach (Color c in rest)
                {
                    double least = 3;
                    foreach (Color o in all) least = Math.Min(least, Math.Min(Apart(c, o) / 15, ApartBlind(c, o) / 9));
                    double[] p = Lab(c);
                    double warm = 0.06 * Math.Cos((Math.Atan2(p[2], p[1]) * 180 / Math.PI - (hue + 180)) * Math.PI / 180);
                    if (least + warm > most) { most = least + warm; best = c; }
                }
                got.Add(best);
                all.Add(best);
            }
            return got.ToArray();
        }
    }

    sealed class GraphLook
    {
        public Color Ground, Ink, Soft, Line, Foot, Mute, Accent, Bad;
        public bool Dark;

        public static GraphLook Of(Color ground, Color ink, Color accent)
        {
            GraphLook l = new GraphLook { Ground = ground, Dark = GraphColors.Lab(ground)[0] < 0.5 };
            l.Ink = ink.IsEmpty ? l.Dark ? Color.FromArgb(0xF2, 0xF3, 0xF4) : Color.FromArgb(0x14, 0x15, 0x17) : ink;
            l.Soft = GraphColors.Strong(GraphColors.Mix(l.Ink, ground, 0.36), ground, 4.6);
            l.Line = GraphColors.Mix(l.Ink, ground, l.Dark ? 0.83 : 0.89);
            l.Foot = GraphColors.Mix(l.Ink, ground, 0.5);
            l.Mute = GraphColors.Mix(l.Ink, ground, l.Dark ? 0.62 : 0.73);
            l.Accent = GraphColors.Strong(accent.IsEmpty ? Color.FromArgb(0x16, 0xA3, 0x4A) : accent, ground, 3);
            l.Bad = l.Dark ? Color.FromArgb(0xF0, 0x7B, 0x6B) : Color.FromArgb(0xD1, 0x43, 0x33);
            if (GraphColors.ApartBlind(l.Bad, l.Accent) < 9) l.Bad = GraphColors.Lch(l.Dark ? 0.82 : 0.66, 0.15, 65);
            return l;
        }

        public static GraphLook For(Graph g)
        {
            Color ground = Workspace.ChartColors.Parse(g.Ground), accent = Workspace.ChartColors.Parse(g.Accent);
            if (ground.IsEmpty) ground = g.Dark ? Color.FromArgb(0x16, 0x17, 0x19) : Color.White;
            if (accent.IsEmpty) accent = Workspace.ChartColors.AppAccent(GraphColors.Lab(ground)[0] < 0.5);
            return Of(ground, Color.Empty, accent);
        }

        public static GraphLook In(Theme th)
        {
            GraphLook l = Of(th.Back, th.Fore, th.Accent);
            if (th.HighContrast) { l.Soft = l.Ink; l.Line = l.Foot = l.Mute = th.ChromeDim; }
            return l;
        }

        public string Key { get { return Ground.ToArgb() + "|" + Ink.ToArgb() + "|" + Accent.ToArgb(); } }
    }

    abstract class GraphPen
    {
        public const int Title = 0, Note = 1, Label = 2, Strong = 3, Small = 4;
        readonly Dictionary<string, float> known = new Dictionary<string, float>();

        protected abstract float Measure(string s, int font);
        public abstract Font Face(int font);
        public abstract float Size(int font);
        public abstract float Line(int font);
        public abstract float Rise(int font);

        public float Width(string s, int font)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string key = font + s;
            float w;
            if (known.TryGetValue(key, out w)) return w;
            if (known.Count > 6000) known.Clear();
            return known[key] = Measure(s, font);
        }
    }

    sealed class PicturePen : GraphPen, IDisposable
    {
        readonly Font[] fonts = new Font[5];
        readonly float[] sizes = new float[5], lines = new float[5], rises = new float[5];
        readonly Bitmap pad = new Bitmap(8, 8, PixelFormat.Format32bppArgb);
        readonly Graphics g;
        public readonly StringFormat Set;
        public readonly string Family;

        public static float Base(float w, float h) { return Math.Max(9f, (float)(Math.Sqrt(Math.Max(1, w) * Math.Min(h <= 0 ? w * 0.6 : h, w * 1.2)) / 41)); }

        public PicturePen(float size, FontFamily given)
        {
            g = Graphics.FromImage(pad);
            Set = new StringFormat(StringFormat.GenericTypographic);
            Set.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip;
            float[] k = { 1.6f, 1.08f, 1, 1, 0.88f };
            FontFamily plain = given ?? Pick("Segoe UI Variable Text", "Segoe UI", "DejaVu Sans", "Arial"), semi = given ?? Pick("Segoe UI Variable Text Semibold", "Segoe UI Semibold"), big = given ?? Pick("Segoe UI Variable Display Semibold", "Segoe UI Semibold");
            Family = plain.Name;
            for (int i = 0; i < 5; i++)
            {
                bool strong = i == Title || i == Strong;
                FontFamily ff = strong ? (i == Title ? big : semi) ?? plain : plain;
                FontStyle st = strong && ff == plain && ff.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : ff.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
                sizes[i] = size * k[i];
                fonts[i] = new Font(ff, sizes[i], st, GraphicsUnit.Pixel);
                float em = ff.GetEmHeight(st);
                rises[i] = sizes[i] * ff.GetCellAscent(st) / em;
                lines[i] = sizes[i] * (ff.GetCellAscent(st) + ff.GetCellDescent(st)) / em;
            }
        }

        static FontFamily Pick(params string[] names)
        {
            foreach (string n in names) foreach (FontFamily f in FontFamily.Families) if (string.Equals(f.Name, n, StringComparison.OrdinalIgnoreCase)) return f;
            return names.Length > 3 ? FontFamily.GenericSansSerif : null;
        }

        protected override float Measure(string s, int font) { return g.MeasureString(s, fonts[font], int.MaxValue, Set).Width; }
        public override Font Face(int font) { return fonts[font]; }
        public override float Size(int font) { return sizes[font]; }
        public override float Line(int font) { return lines[font]; }
        public override float Rise(int font) { return rises[font]; }

        public void Dispose()
        {
            foreach (Font f in fonts) f.Dispose();
            Set.Dispose();
            g.Dispose();
            pad.Dispose();
        }
    }

    sealed class ScreenPen : GraphPen
    {
        readonly ChatFonts f;
        readonly Graphics g;

        public ScreenPen(Graphics g, ChatFonts f) { this.g = g; this.f = f; }

        public override Font Face(int font) { return font == Title ? f.Chart : font == Strong ? f.SmallBold : font == Small ? f.Tiny : f.Small; }
        protected override float Measure(string s, int font) { return f.Width(g, s, Face(font)); }
        public override float Size(int font) { return Face(font).SizeInPoints * 96f * UI.Scale / 72f; }
        public override float Line(int font) { return Face(font).Height; }
        public override float Rise(int font) { return Face(font).Height * 0.8f; }
    }

    sealed class GraphShape
    {
        public const int Bar = 0, Line = 1, Area = 2, Dot = 3, Text = 4, Rule = 5, Slice = 6;
        public const int Still = 0, Up = 1, Across = 2, Drawn = 3, After = 4, Pop = 5;
        public int Kind, Font, Align, At = -1, Series = -1, Grow, Ends;
        public float X, Y, W, H, Thick, Round, Base;
        public PointF[] P;
        public Color Fill;
        public string Say;
        public bool Dash, Halo;
        public double Wait;
    }

    sealed class GraphZone
    {
        public RectangleF R;
        public int At = -1, Series = -1;
        public float Line = float.NaN;
        public bool Near;
        public string Head = "";
        public readonly List<string> Names = new List<string>(), Values = new List<string>();
        public readonly List<Color> Colors = new List<Color>();
        public readonly List<PointF> Dots = new List<PointF>();
    }

    static class GraphPaint
    {
        public const double Length = 900;

        static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return 1 - Math.Pow(1 - t, 3); }

        static GraphicsPath Rounded(RectangleF r, float d, int ends)
        {
            GraphicsPath p = new GraphicsPath();
            d = Math.Min(d, Math.Min(r.Width, r.Height));
            bool tl = ends == 0 || ends == 1 || ends == 4, tr = ends == 0 || ends == 1 || ends == 2, br = ends == 0 || ends == 3 || ends == 2, bl = ends == 0 || ends == 3 || ends == 4;
            if (d < 0.5f || ends < 0) { p.AddRectangle(r); return p; }
            if (tl) p.AddArc(r.X, r.Y, d, d, 180, 90); else p.AddLine(r.X, r.Y, r.X, r.Y);
            if (tr) p.AddArc(r.Right - d, r.Y, d, d, 270, 90); else p.AddLine(r.Right, r.Y, r.Right, r.Y);
            if (br) p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); else p.AddLine(r.Right, r.Bottom, r.Right, r.Bottom);
            if (bl) p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); else p.AddLine(r.X, r.Bottom, r.X, r.Bottom);
            p.CloseFigure();
            return p;
        }

        static void Around(Graphics g, string say, Font face, float size, Point at, float width, Color ground)
        {
            using (GraphicsPath path = new GraphicsPath())
            using (Pen q = new Pen(ground, Math.Max(3, size * 0.3f)))
            {
                q.LineJoin = LineJoin.Round;
                path.AddString(say, face.FontFamily, (int)face.Style, size, new PointF(0, 0), StringFormat.GenericTypographic);
                RectangleF b = path.GetBounds();
                if (b.Width < 1) return;
                float wide = width > 4 && Math.Abs(b.Width - width) < width * 0.12f ? (width - 1) / b.Width : 1;
                using (Matrix m = new Matrix(wide, 0, 0, 1, at.X, at.Y)) path.Transform(m);
                g.DrawPath(q, path);
            }
        }

        public static void Draw(Graphics g, GraphPlan p, GraphPen pen, float ox, float oy, double time, GraphZone over) { Draw(g, p, pen, ox, oy, time, over, int.MaxValue); }

        public static void Draw(Graphics g, GraphPlan p, GraphPen pen, float ox, float oy, double time, GraphZone over, int most)
        {
            ScreenPen screen = pen as ScreenPen;
            GraphicsState was = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            bool done = time >= Length || time < 0;
            Color ground = p.Look.Ground;
            if (over != null && !float.IsNaN(over.Line))
                using (Pen q = new Pen(GraphColors.Mix(p.Look.Soft, ground, 0.35), 1)) g.DrawLine(q, (float)Math.Floor(ox + over.Line) + 0.5f, oy + over.R.Top, (float)Math.Floor(ox + over.Line) + 0.5f, oy + over.R.Bottom);
            foreach (GraphShape s in p.Shapes)
            {
                if (most-- <= 0) break;
                double t = done || s.Grow == GraphShape.Still ? 1 : s.Grow == GraphShape.After ? Ease((time - 420 - s.Wait) / 300) : s.Grow == GraphShape.Pop ? Ease((time - 360 - s.Wait) / 260) : Ease((time - s.Wait) / 560);
                if (t <= 0) continue;
                bool dim = over != null && over.At >= 0 && s.At >= 0 && (s.Kind == GraphShape.Bar || s.Kind == GraphShape.Slice || s.Kind == GraphShape.Dot && over.Near) && (s.At != over.At || over.Series >= 0 && s.Series >= 0 && s.Series != over.Series);
                Color fill = dim ? GraphColors.Mix(s.Fill, ground, 0.45) : s.Fill;
                switch (s.Kind)
                {
                    case GraphShape.Rule:
                        using (Pen q = new Pen(s.Grow == GraphShape.Still ? fill : Theme.Blend(ground, fill, t), Math.Max(1, s.Thick)))
                        {
                            if (s.Dash) { q.DashStyle = DashStyle.Custom; q.DashPattern = new[] { 3f, 3f }; }
                            float x0 = ox + s.X, y0 = oy + s.Y, x1 = ox + s.W, y1 = oy + s.H;
                            if (s.Y == s.H) y0 = y1 = (float)Math.Floor(y0) + (q.Width % 2 == 1 ? 0.5f : 0);
                            else if (s.X == s.W) x0 = x1 = (float)Math.Floor(x0) + (q.Width % 2 == 1 ? 0.5f : 0);
                            g.DrawLine(q, x0, y0, x1, y1);
                        }
                        break;
                    case GraphShape.Bar:
                        {
                            RectangleF r = new RectangleF(ox + s.X, oy + s.Y, s.W, s.H);
                            if (t < 1 && s.Grow == GraphShape.Up) { float b = oy + s.Base; r = RectangleF.FromLTRB(r.Left, (float)(b + (r.Top - b) * t), r.Right, (float)(b + (r.Bottom - b) * t)); }
                            else if (t < 1 && s.Grow == GraphShape.Across) { float b = ox + s.Base; r = RectangleF.FromLTRB((float)(b + (r.Left - b) * t), r.Top, (float)(b + (r.Right - b) * t), r.Bottom); }
                            else if (t < 1) fill = Theme.Blend(ground, fill, t);
                            if (r.Width <= 0 || r.Height <= 0) break;
                            using (GraphicsPath path = Rounded(r, s.Round * 2, s.Ends))
                            using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
                            if (s.Dash) using (GraphicsPath path = Rounded(RectangleF.Inflate(r, -s.Thick / 2, -s.Thick / 2), s.Round * 2, s.Ends)) using (Pen q = new Pen(s.Fill, s.Thick)) { using (SolidBrush b = new SolidBrush(GraphColors.Mix(s.Fill, ground, 0.78))) g.FillPath(b, path); q.DashPattern = new[] { 3f, 2f }; g.DrawPath(q, path); }
                            break;
                        }
                    case GraphShape.Slice:
                        {
                            float sweep = (float)(s.H * t);
                            if (sweep <= 0.01f) break;
                            using (GraphicsPath path = Ring(ox + s.X, oy + s.Y, s.W, s.Base, (float)(-90 + (s.Thick + 90) * t), sweep))
                            using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
                            break;
                        }
                    case GraphShape.Area:
                    case GraphShape.Line:
                        {
                            if (s.P == null || s.P.Length < 2) break;
                            PointF[] q = Array.ConvertAll(s.P, delegate(PointF a) { return new PointF(ox + a.X, oy + a.Y); });
                            GraphicsState st = null;
                            if (t < 1 && s.Grow == GraphShape.Drawn)
                            {
                                st = g.Save();
                                g.SetClip(new RectangleF(ox + s.X - 8, oy - 20, (float)((s.W + 16) * t), p.H + 40), CombineMode.Intersect);
                            }
                            if (s.Kind == GraphShape.Area) using (SolidBrush b = new SolidBrush(fill)) g.FillPolygon(b, q);
                            else using (Pen line = new Pen(fill, s.Thick))
                            {
                                line.LineJoin = LineJoin.Round;
                                line.StartCap = line.EndCap = LineCap.Round;
                                if (s.Dash) { line.DashStyle = DashStyle.Custom; line.DashPattern = new[] { 1.2f, 2.2f }; line.DashCap = DashCap.Round; }
                                g.DrawLines(line, q);
                            }
                            if (st != null) g.Restore(st);
                            break;
                        }
                    case GraphShape.Dot:
                        {
                            float r = (float)(s.W * (s.Grow == GraphShape.Pop || s.Grow == GraphShape.After ? 0.4 + 0.6 * t : 1));
                            if (s.Halo) using (SolidBrush b = new SolidBrush(ground)) g.FillEllipse(b, ox + s.X - r - s.Thick, oy + s.Y - r - s.Thick, (r + s.Thick) * 2, (r + s.Thick) * 2);
                            using (SolidBrush b = new SolidBrush(t < 1 ? Theme.Blend(ground, fill, t) : fill)) g.FillEllipse(b, ox + s.X - r, oy + s.Y - r, r * 2, r * 2);
                            break;
                        }
                    case GraphShape.Text:
                        {
                            Color c = t < 1 ? Theme.Blend(ground, fill, t) : fill;
                            if (dim) c = GraphColors.Mix(s.Fill, ground, 0.4);
                            float x = ox + s.X - (s.Align == 0 ? s.W / 2 : s.Align > 0 ? s.W : 0), y = oy + s.Y;
                            if (screen != null)
                            {
                                Point at = new Point((int)Math.Round(x), (int)Math.Round(y));
                                const TextFormatFlags flat = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping;
                                if (s.Halo) Around(g, s.Say, pen.Face(s.Font), pen.Size(s.Font), at, s.W, ground);
                                TextRenderer.DrawText(g, s.Say, pen.Face(s.Font), at, c, flat);
                                break;
                            }
                            PicturePen pic = (PicturePen)pen;
                            if (s.Halo)
                                using (GraphicsPath path = new GraphicsPath())
                                using (Pen q = new Pen(ground, pen.Size(s.Font) * 0.28f))
                                {
                                    q.LineJoin = LineJoin.Round;
                                    path.AddString(s.Say, pen.Face(s.Font).FontFamily, (int)pen.Face(s.Font).Style, pen.Size(s.Font), new PointF(x, y), pic.Set);
                                    g.DrawPath(q, path);
                                }
                            using (SolidBrush b = new SolidBrush(c)) g.DrawString(s.Say, pen.Face(s.Font), b, x, y, pic.Set);
                            break;
                        }
                }
            }
            if (over != null)
                for (int i = 0; i < over.Dots.Count; i++)
                {
                    float r = p.Em * 0.34f, x = ox + over.Dots[i].X, y = oy + over.Dots[i].Y;
                    using (SolidBrush b = new SolidBrush(ground)) g.FillEllipse(b, x - r - 2, y - r - 2, r * 2 + 4, r * 2 + 4);
                    using (SolidBrush b = new SolidBrush(over.Colors[Math.Min(i, over.Colors.Count - 1)])) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
                }
            g.Restore(was);
        }

        static GraphicsPath Ring(float cx, float cy, float r, float hole, float from, float sweep)
        {
            GraphicsPath p = new GraphicsPath();
            if (sweep >= 359.9f) { p.FillMode = FillMode.Alternate; p.AddEllipse(cx - r, cy - r, r * 2, r * 2); if (hole > 0) p.AddEllipse(cx - hole, cy - hole, hole * 2, hole * 2); return p; }
            p.AddArc(cx - r, cy - r, r * 2, r * 2, from, sweep);
            if (hole > 0) p.AddArc(cx - hole, cy - hole, hole * 2, hole * 2, from + sweep, -sweep); else p.AddLine(cx, cy, cx, cy);
            p.CloseFigure();
            return p;
        }

        public static FontFamily Family(Graph g)
        {
            if (g.Font.Length == 0) return null;
            foreach (FontFamily f in FontFamily.Families) if (string.Equals(f.Name, g.Font, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }

        public static Bitmap Picture(Graph g, int width, int height, float scale, string lang, List<string> told)
        {
            width = Math.Max(240, Math.Min(6000, width));
            height = height <= 0 ? 0 : Math.Max(160, Math.Min(6000, height));
            scale = Math.Max(0.25f, Math.Min(4, scale));
            GraphLook look = GraphLook.For(g);
            using (PicturePen pen = new PicturePen(PicturePen.Base(width, height), Family(g)))
            {
                GraphPlan p = GraphPlan.Make(g, pen, look, width, height, pen.Size(GraphPen.Label) * 1.9f, lang);
                if (height == 0) height = (int)Math.Ceiling(p.H);
                if (told != null) told.AddRange(p.Told);
                Bitmap b = new Bitmap((int)Math.Round(width * scale), (int)Math.Round(height * scale), PixelFormat.Format32bppArgb);
                using (Graphics q = Graphics.FromImage(b))
                {
                    q.Clear(look.Ground);
                    q.ScaleTransform(scale, scale);
                    q.TextRenderingHint = TextRenderingHint.AntiAlias;
                    Draw(q, p, pen, 0, 0, -1, null);
                }
                return b;
            }
        }

        static string N(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
        static string Hex(Color c) { return "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2"); }
        static string X(string s) { return System.Security.SecurityElement.Escape(s ?? ""); }

        public static string Inks(Graph g)
        {
            GraphLook l = GraphLook.For(g);
            return "accent " + Hex(l.Accent) + ", words " + Hex(l.Ink) + ", quiet words " + Hex(l.Soft) + ", ground " + Hex(l.Ground);
        }

        public static string Svg(Graph g, int width, int height, string lang, List<string> told, float room = 1.9f)
        {
            GraphLook look = GraphLook.For(g);
            using (PicturePen pen = new PicturePen(PicturePen.Base(width, height), Family(g)))
            {
                GraphPlan p = GraphPlan.Make(g, pen, look, width, height, pen.Size(GraphPen.Label) * room, lang);
                if (told != null) told.AddRange(p.Told);
                StringBuilder s = new StringBuilder();
                s.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 ").Append(N(p.W)).Append(' ').Append(N(p.H)).Append("\" width=\"").Append(N(p.W)).Append("\" height=\"").Append(N(p.H)).Append("\" role=\"img\" font-family=\"").Append(X(pen.Family == "Segoe UI Variable Text" || pen.Family == "Segoe UI" || pen.Family == "DejaVu Sans" ? "'Segoe UI Variable Text', 'Segoe UI', system-ui, sans-serif" : "'" + pen.Family + "', sans-serif")).Append("\" style=\"font-variant-numeric: tabular-nums\">\n");
                s.Append("<title>").Append(X(g.Title.Length > 0 ? g.Title : "Chart")).Append("</title>\n<desc>").Append(X(GraphTable.Read(g, lang))).Append("</desc>\n");
                s.Append("<metadata id=\"mingent-chart\">").Append(X(g.ToJson())).Append("</metadata>\n");
                s.Append("<rect width=\"100%\" height=\"100%\" fill=\"").Append(Hex(look.Ground)).Append("\"/>\n");
                foreach (GraphShape q in p.Shapes)
                {
                    string dash = q.Dash ? " stroke-dasharray=\"" + N(q.Kind == GraphShape.Line ? q.Thick * 1.2 : 3) + " " + N(q.Kind == GraphShape.Line ? q.Thick * 2.2 : 3) + "\"" : "";
                    if (q.Kind == GraphShape.Rule) s.Append("<line x1=\"").Append(N(q.X)).Append("\" y1=\"").Append(N(q.Y)).Append("\" x2=\"").Append(N(q.W)).Append("\" y2=\"").Append(N(q.H)).Append("\" stroke=\"").Append(Hex(q.Fill)).Append("\" stroke-width=\"").Append(N(Math.Max(1, q.Thick))).Append('"').Append(dash).Append("/>\n");
                    else if (q.Kind == GraphShape.Bar) s.Append("<path d=\"").Append(Outline(q)).Append("\" fill=\"").Append(Hex(q.Dash ? GraphColors.Mix(q.Fill, look.Ground, 0.78) : q.Fill)).Append('"').Append(q.Dash ? " stroke=\"" + Hex(q.Fill) + "\" stroke-width=\"" + N(q.Thick) + "\" stroke-dasharray=\"" + N(q.Thick * 3) + " " + N(q.Thick * 2) + "\"" : "").Append("/>\n");
                    else if (q.Kind == GraphShape.Slice) s.Append("<path d=\"").Append(Wedge(q)).Append("\" fill=\"").Append(Hex(q.Fill)).Append("\"/>\n");
                    else if (q.Kind == GraphShape.Dot) s.Append("<circle cx=\"").Append(N(q.X)).Append("\" cy=\"").Append(N(q.Y)).Append("\" r=\"").Append(N(q.W + (q.Halo ? q.Thick / 2 : 0))).Append("\" fill=\"").Append(Hex(q.Fill)).Append('"').Append(q.Halo ? " stroke=\"" + Hex(look.Ground) + "\" stroke-width=\"" + N(q.Thick) + "\"" : "").Append("/>\n");
                    else if (q.Kind == GraphShape.Line || q.Kind == GraphShape.Area)
                    {
                        if (q.P == null || q.P.Length < 2) continue;
                        s.Append("<path d=\"M");
                        for (int i = 0; i < q.P.Length; i++) s.Append(i == 0 ? "" : "L").Append(N(q.P[i].X)).Append(' ').Append(N(q.P[i].Y));
                        if (q.Kind == GraphShape.Area) s.Append("Z\" fill=\"").Append(Hex(q.Fill)).Append("\"/>\n");
                        else s.Append("\" fill=\"none\" stroke=\"").Append(Hex(q.Fill)).Append("\" stroke-width=\"").Append(N(q.Thick)).Append("\" stroke-linejoin=\"round\" stroke-linecap=\"round\"").Append(dash).Append("/>\n");
                    }
                    else if (q.Kind == GraphShape.Text) s.Append("<text x=\"").Append(N(q.X)).Append("\" y=\"").Append(N(q.Y + pen.Rise(q.Font))).Append("\" font-size=\"").Append(N(pen.Size(q.Font))).Append('"').Append(q.Font == GraphPen.Title || q.Font == GraphPen.Strong ? " font-weight=\"600\"" : "").Append(q.Align == 0 ? " text-anchor=\"middle\"" : q.Align > 0 ? " text-anchor=\"end\"" : "").Append(q.Halo ? " paint-order=\"stroke\" stroke=\"" + Hex(look.Ground) + "\" stroke-width=\"" + N(pen.Size(q.Font) * 0.28) + "\" stroke-linejoin=\"round\"" : "").Append(" fill=\"").Append(Hex(q.Fill)).Append("\">").Append(X(q.Say)).Append("</text>\n");
                }
                return s.Append("</svg>\n").ToString();
            }
        }

        static string Outline(GraphShape q)
        {
            float x = q.X, y = q.Y, w = q.W, h = q.H, r = Math.Min(q.Round, Math.Min(w, h) / 2);
            bool tl = q.Ends == 0 || q.Ends == 1 || q.Ends == 4, tr = q.Ends == 0 || q.Ends == 1 || q.Ends == 2, br = q.Ends == 0 || q.Ends == 3 || q.Ends == 2, bl = q.Ends == 0 || q.Ends == 3 || q.Ends == 4;
            if (r < 0.25f || q.Ends < 0) tl = tr = br = bl = false;
            Func<bool, float, float, string> to = delegate(bool on, float ax, float ay) { return on ? "a" + N(r) + " " + N(r) + " 0 0 1 " + N(ax) + " " + N(ay) : ""; };
            return "M" + N(x + (tl ? r : 0)) + " " + N(y) + "H" + N(x + w - (tr ? r : 0)) + to(tr, r, r) + "V" + N(y + h - (br ? r : 0)) + to(br, -r, r) + "H" + N(x + (bl ? r : 0)) + to(bl, -r, -r) + "V" + N(y + (tl ? r : 0)) + to(tl, r, -r) + "Z";
        }

        static string Wedge(GraphShape q)
        {
            Func<double, double, string> at = delegate(double deg, double r) { return N(q.X + Math.Cos(deg * Math.PI / 180) * r) + " " + N(q.Y + Math.Sin(deg * Math.PI / 180) * r); };
            double a = q.Thick, sweep = Math.Min(359.99, q.H), b = a + sweep;
            string big = sweep > 180 ? "1" : "0";
            return "M" + at(a, q.W) + "A" + N(q.W) + " " + N(q.W) + " 0 " + big + " 1 " + at(b, q.W) + (q.Base > 0 ? "L" + at(b, q.Base) + "A" + N(q.Base) + " " + N(q.Base) + " 0 " + big + " 0 " + at(a, q.Base) : "L" + N(q.X) + " " + N(q.Y)) + "Z";
        }
    }
}
