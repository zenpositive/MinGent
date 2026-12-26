using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    sealed class Marks
    {
        const string Red = "#E5383B";
        readonly Bitmap b;
        readonly Func<string, double, double> read;
        readonly List<string> told;
        readonly float u;

        public Marks(Bitmap b, Func<string, double, double> read, List<string> told)
        {
            this.b = b;
            this.read = read;
            this.told = told;
            u = (float)Math.Max(0.55, Math.Sqrt((double)b.Width * b.Height) / 900);
        }

        double X(string s) { return read(s, b.Width); }
        double Y(string s) { return read(s, b.Height); }

        static bool Number(string s) { double v; return double.TryParse(s.Trim().TrimEnd(',', '%').Replace("px", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

        static Color Paint(string s)
        {
            try { return Picture.Paint(s); }
            catch (ArgumentException e) { throw new StudioProblem(e.Message); }
        }

        static Color Tone(string s)
        {
            switch (s.Trim().ToLowerInvariant())
            {
                case "red": s = Red; break;
                case "green": s = "#1F9D55"; break;
                case "blue": s = "#1F6FEB"; break;
                case "orange": s = "#EF7622"; break;
                case "yellow": s = "#FFC72E"; break;
            }
            return Paint(s);
        }

        Graphics Pen()
        {
            Graphics g = Graphics.FromImage(b);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            return g;
        }

        static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        RectangleF Area(string[] w, int at)
        {
            if (w.Length < at + 4) throw new StudioProblem("four values were expected: X Y WIDTH HEIGHT, in pixels or percent");
            return new RectangleF((float)X(w[at]), (float)Y(w[at + 1]), (float)X(w[at + 2]), (float)Y(w[at + 3]));
        }

        static Color Edge { get { return Color.FromArgb(235, 255, 255, 255); } }

        void Shadow(Graphics g, RectangleF r, float radius, float strength)
        {
            for (int i = 5; i >= 1; i--)
                using (GraphicsPath p = Round(RectangleF.Inflate(new RectangleF(r.X, r.Y + 2.2f * u * i * 0.6f, r.Width, r.Height), i * 1.5f * u, i * 1.5f * u), radius + i * 1.5f * u))
                using (SolidBrush s = new SolidBrush(Color.FromArgb((int)(strength * (18 - i * 2)), 0, 0, 0))) g.FillPath(s, p);
        }

        public void Draw(string name, string op, string[] w)
        {
            string colour = Red;
            float line0 = 3.4f * u;
            Neat.Outline round = new Neat.Outline();
            List<RectangleF> bars = null;
            string dot = null;
            PointF put = PointF.Empty;
            if (name == "box")
            {
                round = Neat.Frame(b, Area(w, 1), u, line0, 7 * u);
                for (int i = 5; i < w.Length; i++) if (Regex.IsMatch(w[i], @"^(\d{1,2}|[A-Z])\.?$")) dot = w[i].TrimEnd('.'); else colour = w[i];
                if (dot != null) put = Spot(round);
            }
            else if (name == "spotlight") round = Neat.Frame(b, Area(w, 1), u, 0, 9 * u, false);
            else if (name == "marker" || name == "mark") bars = Neat.Lines(b, Area(w, 1), u, 0.1);
            using (Graphics g = Pen())
                switch (name)
                {
                    case "arrow":
                        if (w.Length < 5) throw new StudioProblem("use: arrow X1 Y1 X2 Y2 [COLOR], the second point is the tip");
                        if (w.Length > 5) colour = w[5];
                        Arrow(g, X(w[1]), Y(w[2]), X(w[3]), Y(w[4]), Tone(colour), w.Length > 6 && Number(w[6]) ? (float)(read(w[6], 1) / 100 * 1) : 1);
                        break;
                    case "line":
                        if (w.Length < 5) throw new StudioProblem("use: line X1 Y1 X2 Y2 [COLOR] [WIDTH]");
                        using (Pen p = new Pen(Paint(w.Length > 5 ? w[5] : Red), w.Length > 6 ? (float)read(w[6], b.Width) : 3.4f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, (float)X(w[1]), (float)Y(w[2]), (float)X(w[3]), (float)Y(w[4]));
                        break;
                    case "box":
                        {
                            using (GraphicsPath p = Round(round.At, round.Round))
                            {
                                using (Pen edge = new Pen(Edge, line0 + 2.4f * u) { LineJoin = LineJoin.Round }) g.DrawPath(edge, p);
                                using (Pen pen = new Pen(Tone(colour), line0) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
                            }
                            if (dot != null) Dot(g, put.X, put.Y, dot, Tone(colour));
                            break;
                        }
                    case "number":
                        {
                            if (w.Length < 4) throw new StudioProblem("use: number X Y N [COLOR]");
                            if (w.Length > 4) colour = w[4];
                            float r = 17.5f * u;
                            Dot(g, Math.Max(r, Math.Min(b.Width - r, (float)X(w[1]))), Math.Max(r, Math.Min(b.Height - r, (float)Y(w[2]))), w[3], Tone(colour));
                            break;
                        }
                    case "note": Note(g, op, w); break;
                    case "marker": case "mark":
                        {
                            foreach (RectangleF r in bars) Multiply(r, Paint(w.Length > 5 ? w[5] : "#FFE14D"));
                            break;
                        }
                    case "spotlight":
                        {
                            double much = w.Length > 5 ? read(w[5], 1) : 55;
                            using (GraphicsPath p = Round(round.At, round.Round))
                            using (GraphicsPath all = new GraphicsPath(FillMode.Alternate))
                            using (SolidBrush s = new SolidBrush(Color.FromArgb((int)Math.Max(0, Math.Min(255, much * 2.55)), 0, 0, 0)))
                            {
                                all.AddRectangle(new Rectangle(-1, -1, b.Width + 2, b.Height + 2));
                                all.AddPath(p, false);
                                g.FillPath(s, all);
                            }
                            break;
                        }
                    case "zoom": case "magnify": Zoom(g, w); break;
                    case "rect":
                        {
                            RectangleF r = Area(w, 1);
                            bool fill = w.Length > 6 && w[6].Equals("fill", StringComparison.OrdinalIgnoreCase);
                            Color c = Paint(w.Length > 5 ? w[5] : Red);
                            if (fill) using (SolidBrush s = new SolidBrush(c)) g.FillRectangle(s, r);
                            else using (Pen p = new Pen(c, w.Length > 6 && Number(w[6]) ? (float)read(w[6], b.Width) : 2)) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
                            break;
                        }
                    case "text": Text(g, op); break;
                }
        }

        void Dot(Graphics g, float x, float y, string n, Color c)
        {
            float r = 15 * u;
            Shadow(g, new RectangleF(x - r, y - r, 2 * r, 2 * r), r, 0.7f);
            using (SolidBrush s = new SolidBrush(Color.White)) g.FillEllipse(s, x - r - 1.8f * u, y - r - 1.8f * u, 2 * r + 3.6f * u, 2 * r + 3.6f * u);
            using (SolidBrush s = new SolidBrush(c)) g.FillEllipse(s, x - r, y - r, 2 * r, 2 * r);
            using (Font f = new Font("Segoe UI", (n.Length > 1 ? 15.5f : 18) * u, FontStyle.Bold, GraphicsUnit.Pixel))
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddString(n, f.FontFamily, (int)FontStyle.Bold, f.Size, PointF.Empty, StringFormat.GenericTypographic);
                RectangleF t = p.GetBounds();
                using (System.Drawing.Drawing2D.Matrix m = new System.Drawing.Drawing2D.Matrix()) { m.Translate(x - t.X - t.Width / 2, y - t.Y - t.Height / 2); p.Transform(m); }
                using (SolidBrush s = new SolidBrush(0.299 * c.R + 0.587 * c.G + 0.114 * c.B > 170 ? Color.Black : Color.White)) g.FillPath(s, p);
            }
        }

        PointF Spot(Neat.Outline o)
        {
            RectangleF r = o.At;
            float R = 15 * u, rim = R + 2.4f * u, gap = o.Gap, clear = R + 4 * u, slide = Math.Max(0, Math.Min(R * 0.85f, clear - gap * 1.414f)) * 0.707f, mid = r.Y + r.Height / 2;
            List<PointF> at = new List<PointF>();
            if (r.Height < R * 2.9f) { at.Add(new PointF(r.Left + Math.Min(0, gap - clear), mid)); at.Add(new PointF(r.Right - Math.Min(0, gap - clear), mid)); }
            at.Add(new PointF(r.Left - slide, r.Top - slide));
            at.Add(new PointF(r.Right + slide, r.Top - slide));
            at.Add(new PointF(r.Left - slide, r.Bottom + slide));
            at.Add(new PointF(r.Right + slide, r.Bottom + slide));
            PointF best = at[0];
            double least = double.MaxValue;
            for (int i = 0; i < at.Count; i++)
            {
                PointF p = new PointF(Math.Max(rim, Math.Min(b.Width - rim, at[i].X)), Math.Max(rim, Math.Min(b.Height - rim, at[i].Y)));
                double moved = Math.Abs(p.X - at[i].X) + Math.Abs(p.Y - at[i].Y), score = Neat.Busy(b, new RectangleF(p.X - R * 0.88f, p.Y - R * 0.88f, R * 1.76f, R * 1.76f)) * 100 + moved / u * 4 + i * 2;
                if (score < least) { least = score; best = p; }
            }
            return best;
        }

        void Arrow(Graphics g, double x0, double y0, double x1, double y1, Color c, float times)
        {
            double dx = x1 - x0, dy = y1 - y0, len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 4) throw new StudioProblem("the arrow has no length");
            double ex = dx / len, ey = dy / len, k = u * times, head = Math.Min(24 * k, len * 0.6), wide = 11.5 * k * head / (24 * k), tail = 1.9 * k, neck = 3.6 * k;
            double bx = x1 - ex * head * 0.82, by = y1 - ey * head * 0.82, wx = x1 - ex * head, wy = y1 - ey * head;
            Func<double, double, double, double, PointF> at = delegate(double px, double py, double side, double unused) { return new PointF((float)(px - ey * side), (float)(py + ex * side)); };
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddPolygon(new[] { at(x0, y0, tail, 0), at(bx, by, neck, 0), at(wx, wy, wide, 0), new PointF((float)x1, (float)y1), at(wx, wy, -wide, 0), at(bx, by, -neck, 0), at(x0, y0, -tail, 0) });
                using (GraphicsPath s = (GraphicsPath)p.Clone())
                using (System.Drawing.Drawing2D.Matrix m = new System.Drawing.Drawing2D.Matrix())
                {
                    m.Translate(0, 1.6f * u);
                    s.Transform(m);
                    using (Pen soft = new Pen(Color.FromArgb(46, 0, 0, 0), 5.5f * u) { LineJoin = LineJoin.Round }) g.DrawPath(soft, s);
                }
                using (Pen edge = new Pen(Color.White, 3.6f * u) { LineJoin = LineJoin.Round }) g.DrawPath(edge, p);
                using (Pen same = new Pen(c, 1.2f * u) { LineJoin = LineJoin.Round }) g.DrawPath(same, p);
                using (SolidBrush s = new SolidBrush(c)) g.FillPath(s, p);
            }
        }

        static string After(string op, int words)
        {
            string s = op.Trim();
            for (int i = 0; i < words; i++) { Match m = Regex.Match(s, "^(\"[^\"]*\"|\\S+)\\s*"); s = m.Success ? s.Substring(m.Length) : ""; }
            return s.Trim();
        }

        static string Bare(string t)
        {
            t = t.Trim();
            if (t.Length > 1 && (t[0] == '"' || t[0] == '\'') && t[t.Length - 1] == t[0]) t = t.Substring(1, t.Length - 2);
            return t.Replace("\\n", "\n");
        }

        void Note(Graphics g, string op, string[] w)
        {
            if (w.Length < 4) throw new StudioProblem("use: note X Y TEXT");
            string t = Bare(After(op, 3));
            using (Font f = new Font("Segoe UI Semibold", 17.5f * u, FontStyle.Regular, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.None })
            {
                float px = 12 * u, py = 8 * u;
                SizeF s = g.MeasureString(t, f, new SizeF(Math.Max(120 * u, b.Width * 0.36f), 9999), sf);
                float wide = s.Width + 1.5f * u + 2 * px, high = s.Height + 2 * py, x = (float)X(w[1]), y = (float)Y(w[2]);
                x = Math.Max(4 * u, Math.Min(b.Width - wide - 4 * u, x));
                y = Math.Max(4 * u, Math.Min(b.Height - high - 4 * u, y));
                RectangleF r = new RectangleF(x, y, wide, high);
                Shadow(g, r, 8 * u, 0.9f);
                using (GraphicsPath p = Round(r, 8 * u))
                {
                    using (SolidBrush ink = new SolidBrush(Color.FromArgb(24, 24, 26))) g.FillPath(ink, p);
                    using (Pen edge = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1, u))) g.DrawPath(edge, p);
                }
                using (SolidBrush white = new SolidBrush(Color.White)) g.DrawString(t, f, white, new RectangleF(x + px, y + py, s.Width + 1.5f * u, s.Height + 2), sf);
            }
        }

        void Multiply(RectangleF area, Color c)
        {
            Rectangle r = Rectangle.Intersect(Rectangle.Round(area), new Rectangle(0, 0, b.Width, b.Height));
            if (r.Width < 1 || r.Height < 1) throw new StudioProblem("that place is outside the picture");
            using (Bitmap part = b.Clone(r, PixelFormat.Format32bppArgb))
            using (ImageAttributes ia = new ImageAttributes())
            using (Graphics g = Pen())
            using (GraphicsPath p = Round(r, 3 * u))
            {
                Color at = part.GetPixel(0, 0);
                bool dark = 0.299 * at.R + 0.587 * at.G + 0.114 * at.B < 110;
                if (dark) { using (SolidBrush s = new SolidBrush(Color.FromArgb(92, c))) g.FillPath(s, p); return; }
                ia.SetColorMatrix(new ColorMatrix(new[] { new[] { c.R / 255f, 0, 0, 0, 0 }, new[] { 0, c.G / 255f, 0, 0, 0 }, new[] { 0, 0, c.B / 255f, 0, 0 }, new float[] { 0, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 0, 1 } }));
                g.SetClip(p);
                g.DrawImage(part, r, 0, 0, r.Width, r.Height, GraphicsUnit.Pixel, ia);
            }
        }

        void Zoom(Graphics g, string[] w)
        {
            if (w.Length < 7) throw new StudioProblem("use: zoom X Y WIDTH HEIGHT TOX TOY [TIMES] [COLOR]. The first four are what gets magnified, TOX TOY the top left corner of the enlarged view");
            RectangleF from = Area(w, 1);
            float times = w.Length > 7 && Number(w[7]) ? (float)Math.Max(1.2, Math.Min(8, read(w[7], 1))) : 2.2f;
            from = Neat.Frame(b, from, u, 2.6f * u, 4 * u).At;
            Color c = Tone(w.Length > 8 ? w[8] : w.Length > 7 && !Number(w[7]) ? w[7] : Red);
            RectangleF to = new RectangleF((float)X(w[5]), (float)Y(w[6]), from.Width * times, from.Height * times);
            if (to.Width > b.Width || to.Height > b.Height) throw new StudioProblem("the enlarged view would be bigger than the picture; take a smaller piece or fewer times");
            to.X = Math.Max(5 * u, Math.Min(b.Width - to.Width - 5 * u, to.X));
            to.Y = Math.Max(5 * u, Math.Min(b.Height - to.Height - 5 * u, to.Y));
            using (Bitmap part = new Bitmap(Math.Max(1, (int)to.Width), Math.Max(1, (int)to.Height), PixelFormat.Format32bppArgb))
            {
                using (Graphics k = Graphics.FromImage(part))
                using (ImageAttributes ia = new ImageAttributes())
                {
                    k.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    k.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    k.DrawImage(b, new Rectangle(0, 0, part.Width, part.Height), from.X, from.Y, from.Width, from.Height, GraphicsUnit.Pixel, ia);
                }
                float line = 2.6f * u;
                using (Pen thin = new Pen(c, 1.6f * u))
                {
                    PointF[] a = { new PointF(from.Left, from.Top), new PointF(from.Right, from.Top), new PointF(from.Left, from.Bottom), new PointF(from.Right, from.Bottom) }, z = { new PointF(to.Left, to.Top), new PointF(to.Right, to.Top), new PointF(to.Left, to.Bottom), new PointF(to.Right, to.Bottom) };
                    bool beside = Math.Abs((to.X + to.Width / 2) - (from.X + from.Width / 2)) * b.Height > Math.Abs((to.Y + to.Height / 2) - (from.Y + from.Height / 2)) * b.Width, first = beside ? to.X + to.Width / 2 > from.X + from.Width / 2 : to.Y + to.Height / 2 > from.Y + from.Height / 2;
                    int i = beside ? (first ? 1 : 0) : (first ? 2 : 0), j = beside ? (first ? 3 : 2) : (first ? 3 : 1), m = beside ? (first ? 0 : 1) : (first ? 0 : 2), n = beside ? (first ? 2 : 3) : (first ? 1 : 3);
                    using (Pen edge = new Pen(Edge, 3.4f * u)) { g.DrawLine(edge, a[i], z[m]); g.DrawLine(edge, a[j], z[n]); }
                    g.DrawLine(thin, a[i], z[m]);
                    g.DrawLine(thin, a[j], z[n]);
                    using (GraphicsPath p = Round(from, 4 * u)) { using (Pen edge = new Pen(Edge, 4.4f * u)) g.DrawPath(edge, p); using (Pen own = new Pen(c, line)) g.DrawPath(own, p); }
                }
                Shadow(g, to, 9 * u, 1.3f);
                using (GraphicsPath p = Round(to, 9 * u))
                {
                    using (TextureBrush t = new TextureBrush(part, WrapMode.Clamp)) { t.TranslateTransform(to.X, to.Y); g.FillPath(t, p); }
                    using (Pen edge = new Pen(Edge, line + 2.2f * u)) g.DrawPath(edge, p);
                    using (Pen own = new Pen(c, line)) g.DrawPath(own, p);
                }
            }
        }

        void Text(Graphics g, string op)
        {
            Match m = Regex.Match(op.Trim(), @"^text\s+(-?[\d.]+(?:%|px)?),?\s+(-?[\d.]+(?:%|px)?),?\s+([\d.]+(?:%|px)?)\s+(\S+)\s+(.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (!m.Success) throw new StudioProblem("use: text X Y SIZE COLOR [bold] [center|right] [font \"NAME\"] TEXT");
            string t = m.Groups[5].Value.Trim(), font = "Segoe UI", side = "left";
            bool bold = false;
            while (true)
            {
                Match q = Regex.Match(t, "^(bold|center|centre|middle|right|left|font\\s+(?:\"([^\"]+)\"|(\\S+)))\\s+(?=\\S)", RegexOptions.IgnoreCase);
                if (!q.Success) break;
                string v = q.Groups[1].Value.ToLowerInvariant();
                if (v == "bold") bold = true;
                else if (v.StartsWith("font", StringComparison.Ordinal)) font = q.Groups[2].Success ? q.Groups[2].Value : q.Groups[3].Value;
                else side = v == "right" ? "right" : v == "left" ? "left" : "center";
                t = t.Substring(q.Length);
            }
            t = Bare(t);
            using (Font f = new Font(font, (float)read(m.Groups[3].Value, b.Height), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush s = new SolidBrush(Paint(m.Groups[4].Value)))
            using (StringFormat sf = new StringFormat(side == "left" ? StringFormat.GenericDefault : StringFormat.GenericTypographic))
            {
                if (!f.Name.Equals(font, StringComparison.OrdinalIgnoreCase)) told.Add("There is no typeface \"" + font + "\" on this PC, so " + f.Name + " was used.");
                sf.Alignment = side == "center" ? StringAlignment.Center : side == "right" ? StringAlignment.Far : StringAlignment.Near;
                float x = (float)X(m.Groups[1].Value), y = (float)Y(m.Groups[2].Value);
                SizeF z = g.MeasureString(t, f, 99999, sf);
                float left = side == "center" ? x - z.Width / 2 : side == "right" ? x - z.Width : x;
                if (left < -2 || left + z.Width > b.Width + 2 || y < -2 || y + z.Height > b.Height + z.Height * 0.2f) told.Add("The text \"" + (t.Length > 40 ? t.Substring(0, 40) + "\u2026" : t) + "\" runs out of the picture: it needs " + Math.Ceiling(z.Width) + "x" + Math.Ceiling(z.Height) + " pixels.");
                g.DrawString(t, f, s, x, y, sf);
            }
        }

        public Bitmap Stage(string[] w)
        {
            double pad = w.Length > 1 && Number(w[1]) ? read(w[1], Math.Min(b.Width, b.Height)) : Math.Min(b.Width, b.Height) * 0.08;
            Color c = Paint(w.Length > 2 ? w[2] : w.Length > 1 && !Number(w[1]) ? w[1] : "#DDE1E6");
            int p = (int)Math.Round(Math.Max(2, pad)), W = b.Width + 2 * p, H = b.Height + 2 * p;
            Bitmap r = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            r.SetResolution(96, 96);
            float round = Math.Max(4, Math.Min(b.Width, b.Height) * 0.012f), k = p / 34f;
            using (Graphics g = Graphics.FromImage(r))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(c);
                for (int i = 18; i >= 1; i--)
                {
                    float grow = (float)Math.Pow(i / 18.0, 1.7) * 24 * k;
                    using (GraphicsPath q = Round(RectangleF.Inflate(new RectangleF(p + 4 * k, p + 6 * k, b.Width - 8 * k, b.Height - 2 * k), grow, grow), round + grow))
                    using (SolidBrush s = new SolidBrush(Color.FromArgb(i > 11 ? 1 : 2, 0, 0, 0))) g.FillPath(s, q);
                }
                using (GraphicsPath q = Round(new RectangleF(p, p, b.Width, b.Height), round))
                using (TextureBrush t = new TextureBrush(b, WrapMode.Clamp))
                {
                    t.TranslateTransform(p, p);
                    g.FillPath(t, q);
                    using (Pen edge = new Pen(Color.FromArgb(28, 0, 0, 0), 1)) g.DrawPath(edge, q);
                }
            }
            return r;
        }

        static readonly Regex Mail = new Regex(@"[\p{L}\d._%+-]+\s?[@\u00A9\u00AE]\s?[\p{L}\d-]+(?:\s?\.\s?[\p{L}\d-]+)*", RegexOptions.CultureInvariant);
        static readonly Regex Phone = new Regex(@"(?<![\d.,])(?:\+|00)?\(?\d[\d\s().\-\u2013/]{5,}\d(?!\d)", RegexOptions.CultureInvariant);
        static readonly Regex Dated = new Regex(@"^\s*(?:\d{1,2}[./-]\d{1,2}[./-](?:\d{4}|\d{2})|\d{4}-\d{1,2}-\d{1,2})(?:\D+\d{1,2}(?:[:.]\d{2}(?:[:.]\d{2})?)?)?\s*$", RegexOptions.CultureInvariant);
        static readonly Regex Account = new Regex(@"\b[A-Z]{2}\s?\d{2}(?:\s?[\dA-Z]{2,4}){3,8}\b|\b(?:\d[ -]?){12,19}\b", RegexOptions.CultureInvariant);

        sealed class Hit { public RectangleF At; public string Kind, Text; public List<RectangleF> Bars; }

        List<Hit> Seek(string what, List<string> names, out int lines)
        {
            List<Hit> hits = new List<Hit>();
            float k = Math.Max(b.Width, b.Height) < 3400 ? 2 : 1;
            List<OcrLine> found;
            using (Picture p = new Picture(new Bitmap(b.Width * (int)k, b.Height * (int)k, PixelFormat.Format32bppArgb)))
            {
                p.Bitmap.SetResolution(96, 96);
                using (Graphics g = Graphics.FromImage(p.Bitmap)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.Clear(Color.White); g.DrawImage(b, new Rectangle(0, 0, p.Width, p.Height)); }
                try { found = Ocr.Lines(p, null); }
                catch (Exception e) { throw new StudioProblem("the text could not be read (" + e.Message.TrimEnd('.') + "); give the place instead: hide X Y WIDTH HEIGHT"); }
            }
            lines = found.Count;
            foreach (OcrLine l in found)
            {
                StringBuilder sb = new StringBuilder();
                List<int> owner = new List<int>();
                for (int i = 0; i < l.Words.Count; i++)
                {
                    if (i > 0) { sb.Append(' '); owner.Add(i - 1); }
                    foreach (char c in l.Words[i].Text) { sb.Append(c); owner.Add(i); }
                }
                string line = sb.ToString();
                Action<int, int, string> hit = delegate(int from, int length, string kind)
                {
                    int a = owner[from], z = owner[Math.Min(owner.Count - 1, from + length - 1)];
                    RectangleF r = RectangleF.Empty;
                    List<string> said = new List<string>();
                    for (int i = a; i <= z; i++)
                    {
                        OcrLine q = l.Words[i];
                        RectangleF one = new RectangleF((float)q.X / k, (float)q.Y / k, (float)q.Width / k, (float)q.Height / k);
                        r = r.IsEmpty ? one : RectangleF.Union(r, one);
                        said.Add(q.Text);
                    }
                    if (!r.IsEmpty) hits.Add(new Hit { At = r, Kind = kind, Text = string.Join(" ", said.ToArray()) });
                };
                if (what == "emails" || what == "private")
                {
                    foreach (Match m in Mail.Matches(line)) if (m.Value.IndexOf('.') >= 0 || m.Value.IndexOf('@') >= 0) hit(m.Index, m.Length, "e-mail address");
                }
                if (what == "numbers" || what == "private") foreach (Match m in Account.Matches(line)) hit(m.Index, m.Length, "account or card number");
                if (what == "phones" || what == "numbers" || what == "private")
                    foreach (Match m in Phone.Matches(line))
                    {
                        int digits = 0;
                        foreach (char c in m.Value) if (char.IsDigit(c)) digits++;
                        if (digits < 7 || Dated.IsMatch(m.Value)) continue;
                        hit(m.Index, m.Length, "phone number");
                    }
                foreach (string n in names)
                {
                    string want = Plain(n);
                    if (want.Length == 0) continue;
                    string flat = Plain(line);
                    for (int at = flat.IndexOf(want, StringComparison.Ordinal); at >= 0 && flat.Length == line.Length; at = flat.IndexOf(want, at + 1, StringComparison.Ordinal))
                    {
                        if (at > 0 && char.IsLetterOrDigit(flat[at - 1])) continue;
                        hit(at, want.Length, "\u201C" + n + "\u201D");
                    }
                }
            }
            return hits;
        }

        static string Plain(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                string d = c.ToString().Normalize(NormalizationForm.FormD);
                sb.Append(char.ToLowerInvariant(d[0]));
            }
            return sb.ToString();
        }

        void Cover(Graphics g, RectangleF r, bool text)
        {
            float grow = text ? Math.Max(2, r.Height * 0.16f) : 0;
            r = RectangleF.Inflate(r, grow, grow);
            Rectangle around = Rectangle.Intersect(Rectangle.Round(RectangleF.Inflate(r, 3 * u, 3 * u)), new Rectangle(0, 0, b.Width, b.Height));
            List<int> light = new List<int>();
            for (int x = around.Left; x < around.Right; x += Math.Max(1, around.Width / 60)) { light.Add(Lum(b.GetPixel(x, around.Top))); light.Add(Lum(b.GetPixel(x, around.Bottom - 1))); }
            light.Sort();
            int v = light.Count == 0 ? 255 : light[light.Count / 2], tone = v > 128 ? Math.Max(120, v - 70) : Math.Min(140, v + 62);
            using (GraphicsPath p = Round(r, Math.Min(4 * u, r.Height * 0.22f)))
            using (SolidBrush s = new SolidBrush(Color.FromArgb(tone, tone, tone)))
            {
                SmoothingMode was = g.SmoothingMode;
                g.FillPath(s, p);
                RectangleF inner = RectangleF.Inflate(r, -Math.Min(4 * u, r.Height * 0.22f) * 0.35f, -Math.Min(4 * u, r.Height * 0.22f) * 0.35f);
                g.SmoothingMode = SmoothingMode.None;
                g.FillRectangle(s, Rectangle.Round(inner));
                g.SmoothingMode = was;
            }
        }

        static int Lum(Color c) { return (int)(0.299 * c.R + 0.587 * c.G + 0.114 * c.B); }

        void Mask(RectangleF f)
        {
            Rectangle r = Rectangle.Intersect(Rectangle.Round(RectangleF.Inflate(f, f.Width * 0.12f, f.Height * 0.16f)), new Rectangle(0, 0, b.Width, b.Height));
            if (r.Width < 2 || r.Height < 2) return;
            int across = 5, down = Math.Max(3, (int)Math.Round(5.0 * r.Height / r.Width));
            using (Bitmap tiny = new Bitmap(across, down, PixelFormat.Format24bppRgb))
            {
                using (Graphics k = Graphics.FromImage(tiny)) { k.InterpolationMode = InterpolationMode.HighQualityBilinear; k.PixelOffsetMode = PixelOffsetMode.HighQuality; k.DrawImage(b, new Rectangle(0, 0, across, down), r, GraphicsUnit.Pixel); }
                using (Bitmap big = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb))
                {
                    using (Graphics k = Graphics.FromImage(big))
                    using (ImageAttributes ia = new ImageAttributes()) { k.InterpolationMode = InterpolationMode.HighQualityBilinear; k.PixelOffsetMode = PixelOffsetMode.HighQuality; ia.SetWrapMode(WrapMode.TileFlipXY); k.DrawImage(tiny, new Rectangle(0, 0, r.Width, r.Height), 0, 0, across, down, GraphicsUnit.Pixel, ia); }
                    using (Graphics g = Pen())
                    using (TextureBrush t = new TextureBrush(big, WrapMode.Clamp)) { t.TranslateTransform(r.X, r.Y); g.FillEllipse(t, r); }
                }
            }
        }

        public int Hide(string op, string[] w, Action<string> say)
        {
            if (w.Length < 2) throw new StudioProblem("use: hide X Y WIDTH HEIGHT, hide private, hide emails, hide phones, hide numbers, hide faces, or hide text Anna Virtanen, Kotikatu 3");
            string what = w[1].ToLowerInvariant();
            if (Number(w[1]))
            {
                List<RectangleF> bars = Neat.Lines(b, Area(w, 1), u, 0.2);
                using (Graphics g = Pen()) foreach (RectangleF r in bars) Cover(g, r, false);
                return bars.Count;
            }
            if (what == "faces" || what == "face")
            {
                List<double[]> f = MinGent.Faces.In(b);
                foreach (double[] q in f) Mask(new RectangleF((float)(q[0] * b.Width), (float)(q[1] * b.Height), (float)(q[2] * b.Width), (float)(q[3] * b.Height)));
                told.Add(f.Count == 0 ? "No face was found, so nothing was covered; give the places instead: hide X Y WIDTH HEIGHT." : "Made " + f.Count + (f.Count == 1 ? " face" : " faces") + " unrecognisable. Turned and small faces can be missed, so look at the picture.");
                return f.Count;
            }
            List<string> names = new List<string>();
            if (what == "email" || what == "mail" || what == "mails" || what == "e-mails") what = "emails";
            if (what == "phone" || what == "phonenumbers") what = "phones";
            if (what == "number" || what == "accounts" || what == "cards") what = "numbers";
            if (what == "text" || what == "names" || what == "name" || what == "words" || what == "word") { foreach (string s in After(op, 2).Split(',', ';')) if (Bare(s).Length > 0) names.Add(Bare(s)); what = "text"; if (names.Count == 0) throw new StudioProblem("say which words, with commas between them: hide text Anna Virtanen, Kotikatu 3"); }
            else if (what != "private" && what != "emails" && what != "phones" && what != "numbers") { names.Add(Bare(After(op, 1))); what = "text"; }
            if (say != null) say("Reading the text in the picture");
            int all = 0, lines;
            List<string> list = new List<string>();
            HashSet<string> missing = new HashSet<string>();
            foreach (string n in names) missing.Add("\u201C" + n + "\u201D");
            for (int round = 0; round < 2; round++)
            {
                List<Hit> hits = Seek(what, names, out lines);
                if (round == 0 && lines == 0) { told.Add("Windows found no text in the picture, so nothing was covered. Give the places instead: hide X Y WIDTH HEIGHT."); return 0; }
                if (hits.Count == 0) break;
                foreach (Hit h in hits) h.Bars = Neat.Lines(b, h.At, u, 0.2);
                using (Graphics g = Pen()) foreach (Hit h in hits) { bool own = h.Bars.Count == 1 && h.Bars[0] == h.At; foreach (RectangleF r in h.Bars) Cover(g, r, own); all++; missing.Remove(h.Kind); if (list.Count < 12) list.Add(h.Kind + (h.Kind[0] == '\u201C' ? "" : " " + h.Text) + " at " + Math.Round(h.At.X) + "," + Math.Round(h.At.Y)); }
            }
            told.Add(all == 0 ? "Nothing like that was found, so nothing was covered." : "Covered " + all + (all == 1 ? " place: " : " places: ") + string.Join("; ", list.ToArray()) + ".");
            if (missing.Count > 0 && all > 0) told.Add("Not found: " + string.Join(", ", new List<string>(missing).ToArray()) + ".");
            told.Add("Text recognition can miss small, pale or slanted writing. Look at the picture before it goes out, and cover what is left with hide X Y WIDTH HEIGHT.");
            return all;
        }
    }
}
