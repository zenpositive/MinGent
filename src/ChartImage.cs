using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;

namespace MinGent.Workspace
{
    public sealed class Series
    {
        public string Name = "";
        public double[] X;
        public double[] Y = new double[0];
        public Fit Trend;
        public string Color;
    }

    public sealed class Chart
    {
        public string Type = "bar";
        public string Title = "", Subtitle = "", XLabel = "", YLabel = "";
        public string[] Labels;
        public List<Series> Series = new List<Series>();
        public bool Dark, ShowValues, StartAtZero;
        public string Format;
        public int Bins;
        public string Accent;
        Color[] shades, own;
        int[] slot;
        int mine;

        static readonly Color[] Light = { C(0x4C78A8), C(0x59A14F), C(0xE15759), C(0xF28E2B), C(0xB07AA1), C(0x76B7B2), C(0xEDC948), C(0x9C755F), C(0xFF9DA7), C(0x79706E) };
        static readonly Color[] DarkSet = { C(0x7BA7D7), C(0x86C97B), C(0xF28E8E), C(0xF5B26B), C(0xD4A6C8), C(0x8FD1CC), C(0xF0D878), C(0xC9A48E), C(0xFFB8C0), C(0xB5ADAA) };
        static readonly string[] Kinds = { "bar", "hbar", "stacked", "line", "area", "scatter", "histogram", "pie", "donut", "box" };

        static Color C(int rgb) { return System.Drawing.Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

        public Chart() { }

        public Chart(string type) : this(type, "") { }

        public Chart(string type, string title)
        {
            Type = (type ?? "bar").Trim().ToLowerInvariant();
            Title = title ?? "";
        }

        public Chart Add(string name, double[] values)
        {
            Series s = new Series();
            s.Name = name ?? "";
            s.Y = values ?? new double[0];
            Series.Add(s);
            return this;
        }

        public Chart Add(string name, double[] x, double[] y)
        {
            Series s = new Series();
            s.Name = name ?? "";
            s.X = x;
            s.Y = y ?? new double[0];
            Series.Add(s);
            return this;
        }

        public Chart Trend(int degree)
        {
            foreach (Series s in Series) if (s.X != null) s.Trend = Stats.Poly(s.X, s.Y, degree);
            return this;
        }

        public static Chart From(Table t, string type, string labelColumn, params string[] valueColumns)
        {
            Chart c = new Chart(type, t.Name);
            bool xy = c.Type == "scatter" || ((c.Type == "line" || c.Type == "area") && labelColumn != null && Numeric(t, labelColumn));
            if (labelColumn != null && !xy) c.Labels = t.Texts(labelColumn);
            if (labelColumn != null) c.XLabel = Nice(labelColumn);
            if (valueColumns == null || valueColumns.Length == 0)
            {
                List<string> v = new List<string>();
                foreach (string col in t.Columns) if (col != labelColumn && Numeric(t, col)) v.Add(col);
                valueColumns = v.ToArray();
            }
            foreach (string col in valueColumns)
            {
                if (xy) c.Add(Nice(col), t.Numbers(labelColumn), t.Numbers(col));
                else c.Add(Nice(col), t.Numbers(col));
            }
            if (valueColumns.Length == 1) c.YLabel = Nice(valueColumns[0]);
            return c;
        }

        static string Nice(string column)
        {
            string s = (column ?? "").Replace('_', ' ').Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            if (s.Length > 0 && s == s.ToLowerInvariant()) s = char.ToUpperInvariant(s[0]) + s.Substring(1);
            return s;
        }

        static bool Numeric(Table t, string col)
        {
            int i = t.Index(col), n = 0;
            foreach (object[] r in t.Rows) { if (r[i] == null) continue; if (!(r[i] is double || r[i] is long)) return false; n++; }
            return n > 0;
        }

        public void Save(string path) { Save(path, 1200, 700); }

        public void Save(string path, int width, int height)
        {
            string full = Files.Full(path);
            using (Bitmap b = Render(width, height))
            {
                string ext = Path.GetExtension(full).ToLowerInvariant();
                if (ext == ".jpg" || ext == ".jpeg") b.Save(full, ImageFormat.Jpeg);
                else if (ext == ".bmp") b.Save(full, ImageFormat.Bmp);
                else b.Save(full, ImageFormat.Png);
            }
        }

        public Bitmap Render(int width, int height) { return Render(width, height, 1); }

        public Bitmap Render(int width, int height, float scale)
        {
            if (Array.IndexOf(Kinds, Type) < 0) throw new ArgumentException("Unknown chart type \"" + Type + "\". Use one of: " + string.Join(", ", Kinds) + ".");
            width = Math.Max(320, Math.Min(6000, width));
            height = Math.Max(240, Math.Min(6000, height));
            scale = Math.Max(1, Math.Min(4, scale));
            Bitmap bm = new Bitmap((int)Math.Round(width * scale), (int)Math.Round(height * scale), PixelFormat.Format32bppArgb);
            shades = null;
            using (Graphics g = Graphics.FromImage(bm))
            using (Painter p = new Painter(g, width, height, Dark))
            {
                g.ScaleTransform(scale, scale);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(p.Back);
                RectangleF area = p.Header(Title, Subtitle);
                if (Type == "pie" || Type == "donut") Pie(p, area);
                else
                {
                    area = Legend(p, area);
                    if (Type == "scatter" || ((Type == "line" || Type == "area") && Series.Count > 0 && Series[0].X != null)) Xy(p, area);
                    else if (Type == "histogram") Histogram(p, area);
                    else if (Type == "box") Box(p, area);
                    else Categories(p, area);
                }
            }
            return bm;
        }

        Color Shade(int i)
        {
            if (shades == null)
            {
                own = new Color[Series.Count];
                slot = new int[Series.Count];
                List<Color> taken = new List<Color>();
                int k = 0;
                for (int s = 0; s < Series.Count; s++)
                {
                    own[s] = ChartColors.Parse(Series[s].Color);
                    if (own[s].IsEmpty) slot[s] = k++;
                    else taken.Add(own[s]);
                }
                mine = taken.Count;
                Color accent = Accent == null ? ChartColors.AppAccent(Dark) : ChartColors.Parse(Accent);
                shades = ChartColors.Order(accent, Dark ? DarkSet : Light, taken);
            }
            int n = i;
            if (i >= 0 && i < own.Length)
            {
                if (!own[i].IsEmpty) return own[i];
                n = slot[i];
            }
            else if (i >= own.Length) n = i - mine;
            return shades[((n % shades.Length) + shades.Length) % shades.Length];
        }

        RectangleF Legend(Painter p, RectangleF area)
        {
            bool show = Series.Count > 1 || (Series.Count == 1 && Series[0].Trend != null);
            if (!show || Type == "histogram" || Type == "box") return area;
            float x = area.Left, y = area.Top, rowH = p.Small.Height + 6;
            float lines = 1;
            for (int i = 0; i < Series.Count; i++)
            {
                string name = Series[i].Name.Length > 0 ? Series[i].Name : "Series " + (i + 1);
                float w = 16 + p.G.MeasureString(name, p.Small).Width + 18;
                if (x + w > area.Right && x > area.Left) { x = area.Left; y += rowH; lines++; }
                using (SolidBrush b = new SolidBrush(Shade(i))) p.G.FillRectangle(b, x, y + rowH / 2 - 5, 10, 10);
                p.Text(name, p.Small, p.Muted, x + 15, y + 2);
                x += w;
            }
            if (Series.Count == 1 && Series[0].Trend != null)
            {
                string t = "Trend";
                using (Pen pen = new Pen(p.Ink, 2)) { pen.DashStyle = DashStyle.Dash; p.G.DrawLine(pen, x, y + rowH / 2, x + 14, y + rowH / 2); }
                p.Text(t, p.Small, p.Muted, x + 18, y + 2);
            }
            float used = lines * rowH + 8;
            return new RectangleF(area.Left, area.Top + used, area.Width, area.Height - used);
        }

        void Range(List<double> values, bool zero, out double lo, out double hi, out double step)
        {
            double min = double.MaxValue, max = double.MinValue;
            foreach (double v in values) { if (double.IsNaN(v) || double.IsInfinity(v)) continue; min = Math.Min(min, v); max = Math.Max(max, v); }
            if (min == double.MaxValue) { min = 0; max = 1; }
            if (zero || StartAtZero || (min >= 0 && min <= (max - min) * 2)) { min = Math.Min(min, 0); max = Math.Max(max, 0); }
            if (max == min) { max = min + (min == 0 ? 1 : Math.Abs(min) * 0.5); if (zero) min = Math.Min(min, 0); }
            step = MinGent.Charts.Step(max - min, 5);
            lo = Math.Floor(min / step + 1e-9) * step;
            hi = Math.Ceiling(max / step - 1e-9) * step;
            if (hi <= lo) hi = lo + step;
        }

        string Num(double v, double step, double top)
        {
            if (!string.IsNullOrEmpty(Format))
            {
                if (Format == "%") return (v * 100).ToString(step * 100 >= 1 ? "0" : "0.#", CultureInfo.InvariantCulture) + "%";
                try { return v.ToString(Format, CultureInfo.InvariantCulture); } catch (FormatException) { }
            }
            return MinGent.Charts.Num(v, step, top);
        }

        string Value(double v)
        {
            if (!string.IsNullOrEmpty(Format)) return Num(v, 1, v);
            return v.ToString(Math.Abs(v) >= 100 ? "#,0" : "#,0.##", CultureInfo.InvariantCulture);
        }

        void YAxis(Painter p, RectangleF plot, double lo, double hi, double step, bool horizontal)
        {
            double top = Math.Max(Math.Abs(lo), Math.Abs(hi));
            using (Pen grid = new Pen(p.Grid, 1))
                for (double v = lo; v <= hi + step * 1e-6; v += step)
                {
                    string s = Num(v, step, top);
                    if (!horizontal)
                    {
                        float y = (float)(plot.Bottom - (v - lo) / (hi - lo) * plot.Height);
                        p.G.DrawLine(grid, plot.Left, y, plot.Right, y);
                        SizeF sz = p.G.MeasureString(s, p.Small);
                        p.Text(s, p.Small, p.Muted, plot.Left - sz.Width - 6, y - sz.Height / 2);
                    }
                    else
                    {
                        float x = (float)(plot.Left + (v - lo) / (hi - lo) * plot.Width);
                        p.G.DrawLine(grid, x, plot.Top, x, plot.Bottom);
                        SizeF sz = p.G.MeasureString(s, p.Small);
                        p.Text(s, p.Small, p.Muted, x - sz.Width / 2, plot.Bottom + 6);
                    }
                }
        }

        float YRoom(Painter p, double lo, double hi, double step)
        {
            float w = 0;
            double top = Math.Max(Math.Abs(lo), Math.Abs(hi));
            for (double v = lo; v <= hi + step * 1e-6; v += step) w = Math.Max(w, p.G.MeasureString(Num(v, step, top), p.Small).Width);
            return w + 10;
        }

        RectangleF Plot(Painter p, RectangleF area, float left, float bottom)
        {
            float yl = YLabel.Length > 0 ? p.Small.Height + 8 : 0;
            float xl = XLabel.Length > 0 ? p.Small.Height + 8 : 0;
            RectangleF plot = new RectangleF(area.Left + left + yl, area.Top + 6, area.Width - left - yl - 12, area.Height - bottom - xl - 6);
            if (YLabel.Length > 0)
            {
                GraphicsState st = p.G.Save();
                p.G.TranslateTransform(area.Left, plot.Top + plot.Height / 2);
                p.G.RotateTransform(-90);
                SizeF sz = p.G.MeasureString(YLabel, p.Small);
                p.Text(YLabel, p.Small, p.Muted, -sz.Width / 2, 0);
                p.G.Restore(st);
            }
            if (XLabel.Length > 0)
            {
                SizeF sz = p.G.MeasureString(XLabel, p.Small);
                p.Text(XLabel, p.Small, p.Muted, plot.Left + plot.Width / 2 - sz.Width / 2, area.Bottom - sz.Height);
            }
            return plot;
        }

        void Categories(Painter p, RectangleF area)
        {
            bool horizontal = Type == "hbar", stacked = Type == "stacked", bars = Type != "line" && Type != "area";
            int n = 0;
            foreach (Series s in Series) n = Math.Max(n, s.Y.Length);
            if (n == 0) { p.Empty(area); return; }
            string[] labels = new string[n];
            for (int i = 0; i < n; i++) labels[i] = Labels != null && i < Labels.Length ? Labels[i] ?? "" : (i + 1).ToString(CultureInfo.InvariantCulture);
            List<double> vals = new List<double>();
            if (stacked)
                for (int i = 0; i < n; i++)
                {
                    double pos = 0, neg = 0;
                    foreach (Series s in Series) { double v = i < s.Y.Length ? s.Y[i] : double.NaN; if (double.IsNaN(v)) continue; if (v >= 0) pos += v; else neg += v; }
                    vals.Add(pos); vals.Add(neg);
                }
            else foreach (Series s in Series) vals.AddRange(s.Y);
            double lo, hi, step;
            Range(vals, bars, out lo, out hi, out step);
            if (horizontal)
            {
                float labelW = 0;
                foreach (string l in labels) labelW = Math.Max(labelW, Math.Min(area.Width * 0.35f, p.G.MeasureString(l, p.Small).Width));
                RectangleF plot = Plot(p, area, labelW + 10, p.Small.Height + 10);
                YAxis(p, plot, lo, hi, step, true);
                float band = plot.Height / n, bw = band * 0.7f / Math.Max(1, Series.Count);
                float zero = (float)(plot.Left + (0 - lo) / (hi - lo) * plot.Width);
                for (int i = 0; i < n; i++)
                {
                    float y0 = plot.Top + band * i + band * 0.15f;
                    string l = p.Fit(labels[i], p.Small, labelW);
                    SizeF sz = p.G.MeasureString(l, p.Small);
                    p.Text(l, p.Small, p.Muted, plot.Left - sz.Width - 8, plot.Top + band * i + band / 2 - sz.Height / 2);
                    for (int si = 0; si < Series.Count; si++)
                    {
                        double v = i < Series[si].Y.Length ? Series[si].Y[i] : double.NaN;
                        if (double.IsNaN(v)) continue;
                        float x = (float)(plot.Left + (v - lo) / (hi - lo) * plot.Width);
                        RectangleF r = new RectangleF(Math.Min(zero, x), y0 + bw * si, Math.Abs(x - zero), bw - 2);
                        using (SolidBrush b = new SolidBrush(Shade(si))) p.G.FillRectangle(b, r);
                        if (ShowValues || n * Series.Count <= 16) p.Text(Value(v), p.Small, p.Ink, r.Right + 4, r.Top + r.Height / 2 - p.Small.Height / 2);
                    }
                }
                return;
            }
            float xRoom = p.Small.Height + 10;
            bool rotate = false;
            float maxLabel = 0;
            foreach (string l in labels) maxLabel = Math.Max(maxLabel, p.G.MeasureString(l, p.Small).Width);
            float left = YRoom(p, lo, hi, step);
            float guess = (area.Width - left) / n;
            if (maxLabel > guess * 0.95f) { rotate = true; xRoom = Math.Min(area.Height * 0.3f, maxLabel * 0.72f + 12); }
            RectangleF pl = Plot(p, area, left, xRoom);
            YAxis(p, pl, lo, hi, step, false);
            float bandW = pl.Width / n;
            float zeroY = (float)(pl.Bottom - (0 - lo) / (hi - lo) * pl.Height);
            int every = rotate ? Math.Max(1, (int)Math.Ceiling(p.Small.Height * 1.6f / bandW)) : 1;
            for (int i = 0; i < n; i++)
            {
                if (i % every != 0) continue;
                string l = rotate ? p.Fit(labels[i], p.Small, xRoom * 1.3f) : p.Fit(labels[i], p.Small, bandW - 4);
                float cx = pl.Left + bandW * i + bandW / 2;
                if (!rotate)
                {
                    SizeF sz = p.G.MeasureString(l, p.Small);
                    p.Text(l, p.Small, p.Muted, cx - sz.Width / 2, pl.Bottom + 6);
                }
                else
                {
                    GraphicsState st = p.G.Save();
                    p.G.TranslateTransform(cx, pl.Bottom + 6);
                    p.G.RotateTransform(-40);
                    SizeF sz = p.G.MeasureString(l, p.Small);
                    p.Text(l, p.Small, p.Muted, -sz.Width, 0);
                    p.G.Restore(st);
                }
            }
            if (bars)
            {
                float groupW = bandW * 0.72f, bw = stacked ? groupW : groupW / Math.Max(1, Series.Count);
                bool labelsOn = ShowValues || (!stacked && n * Series.Count <= 14);
                for (int i = 0; i < n; i++)
                {
                    float gx = pl.Left + bandW * i + (bandW - groupW) / 2;
                    double up = 0, down = 0;
                    for (int si = 0; si < Series.Count; si++)
                    {
                        double v = i < Series[si].Y.Length ? Series[si].Y[i] : double.NaN;
                        if (double.IsNaN(v)) continue;
                        double from = 0;
                        if (stacked) { from = v >= 0 ? up : down; if (v >= 0) up += v; else down += v; }
                        float y1 = (float)(pl.Bottom - (from - lo) / (hi - lo) * pl.Height), y2 = (float)(pl.Bottom - (from + v - lo) / (hi - lo) * pl.Height);
                        float x = stacked ? gx : gx + bw * si;
                        RectangleF r = new RectangleF(x, Math.Min(y1, y2), Math.Max(1, bw - (stacked ? 0 : 2)), Math.Abs(y2 - y1));
                        using (SolidBrush b = new SolidBrush(Shade(si))) p.G.FillRectangle(b, r);
                        if (labelsOn)
                        {
                            string s = Value(v);
                            SizeF sz = p.G.MeasureString(s, p.Small);
                            if (sz.Width <= bw + 8) p.Text(s, p.Small, p.Ink, x + bw / 2 - sz.Width / 2, v >= 0 ? r.Top - sz.Height - 1 : r.Bottom + 1);
                        }
                    }
                }
            }
            else
                for (int si = 0; si < Series.Count; si++)
                {
                    List<PointF> pts = new List<PointF>();
                    for (int i = 0; i < Series[si].Y.Length; i++)
                    {
                        double v = Series[si].Y[i];
                        if (double.IsNaN(v)) { Stroke(p, si, pts, pl, zeroY); pts.Clear(); continue; }
                        pts.Add(new PointF(pl.Left + bandW * i + bandW / 2, (float)(pl.Bottom - (v - lo) / (hi - lo) * pl.Height)));
                    }
                    Stroke(p, si, pts, pl, zeroY);
                }
            using (Pen axis = new Pen(p.Axis, 1)) p.G.DrawLine(axis, pl.Left, Math.Min(pl.Bottom, Math.Max(pl.Top, zeroY)), pl.Right, Math.Min(pl.Bottom, Math.Max(pl.Top, zeroY)));
        }

        void Stroke(Painter p, int si, List<PointF> pts, RectangleF plot, float baseY)
        {
            if (pts.Count == 0) return;
            Color c = Shade(si);
            if (Type == "area" && pts.Count > 1)
            {
                float y0 = Math.Min(plot.Bottom, Math.Max(plot.Top, baseY));
                List<PointF> poly = new List<PointF>(pts);
                poly.Add(new PointF(pts[pts.Count - 1].X, y0));
                poly.Add(new PointF(pts[0].X, y0));
                using (SolidBrush b = new SolidBrush(System.Drawing.Color.FromArgb(Series.Count > 1 ? 70 : 90, c))) p.G.FillPolygon(b, poly.ToArray());
            }
            if (pts.Count > 1) using (Pen pen = new Pen(c, 2.5f)) { pen.LineJoin = LineJoin.Round; p.G.DrawLines(pen, pts.ToArray()); }
            if (pts.Count <= 40) using (SolidBrush b = new SolidBrush(c)) foreach (PointF q in pts) p.G.FillEllipse(b, q.X - 3.5f, q.Y - 3.5f, 7, 7);
        }

        void Xy(Painter p, RectangleF area)
        {
            List<double> xs = new List<double>(), ys = new List<double>();
            foreach (Series s in Series)
            {
                int n = Math.Min(s.X == null ? 0 : s.X.Length, s.Y.Length);
                for (int i = 0; i < n; i++) if (!double.IsNaN(s.X[i]) && !double.IsNaN(s.Y[i])) { xs.Add(s.X[i]); ys.Add(s.Y[i]); }
            }
            if (xs.Count == 0) { p.Empty(area); return; }
            double ylo, yhi, ystep, xlo, xhi, xstep;
            Range(ys, false, out ylo, out yhi, out ystep);
            Range(xs, false, out xlo, out xhi, out xstep);
            RectangleF plot = Plot(p, area, YRoom(p, ylo, yhi, ystep), p.Small.Height + 10);
            YAxis(p, plot, ylo, yhi, ystep, false);
            double xtop = Math.Max(Math.Abs(xlo), Math.Abs(xhi));
            for (double v = xlo; v <= xhi + xstep * 1e-6; v += xstep)
            {
                float x = (float)(plot.Left + (v - xlo) / (xhi - xlo) * plot.Width);
                string s = MinGent.Charts.Num(v, xstep, xtop);
                SizeF sz = p.G.MeasureString(s, p.Small);
                p.Text(s, p.Small, p.Muted, x - sz.Width / 2, plot.Bottom + 6);
                using (Pen grid = new Pen(p.Grid, 1)) p.G.DrawLine(grid, x, plot.Top, x, plot.Bottom);
            }
            for (int si = 0; si < Series.Count; si++)
            {
                Series s = Series[si];
                int n = Math.Min(s.X == null ? 0 : s.X.Length, s.Y.Length);
                List<PointF> pts = new List<PointF>();
                List<int> order = new List<int>();
                for (int i = 0; i < n; i++) if (!double.IsNaN(s.X[i]) && !double.IsNaN(s.Y[i])) order.Add(i);
                if (Type != "scatter") order.Sort(delegate(int a, int b) { return s.X[a].CompareTo(s.X[b]); });
                foreach (int i in order) pts.Add(new PointF((float)(plot.Left + (s.X[i] - xlo) / (xhi - xlo) * plot.Width), (float)(plot.Bottom - (s.Y[i] - ylo) / (yhi - ylo) * plot.Height)));
                if (Type == "scatter")
                {
                    float r = pts.Count > 2000 ? 1.5f : pts.Count > 300 ? 2.5f : 4f;
                    using (SolidBrush b = new SolidBrush(System.Drawing.Color.FromArgb(pts.Count > 300 ? 150 : 210, Shade(si))))
                        foreach (PointF q in pts) p.G.FillEllipse(b, q.X - r, q.Y - r, r * 2, r * 2);
                }
                else Stroke(p, si, pts, plot, (float)(plot.Bottom - (0 - ylo) / (yhi - ylo) * plot.Height));
                if (s.Trend != null && !double.IsNaN(s.Trend.Intercept))
                {
                    List<PointF> line = new List<PointF>();
                    for (int k = 0; k <= 60; k++)
                    {
                        double x = xlo + (xhi - xlo) * k / 60.0, y = s.Trend.Predict(x);
                        if (y < ylo - (yhi - ylo) || y > yhi + (yhi - ylo)) continue;
                        line.Add(new PointF((float)(plot.Left + (x - xlo) / (xhi - xlo) * plot.Width), (float)(plot.Bottom - (y - ylo) / (yhi - ylo) * plot.Height)));
                    }
                    GraphicsState st = p.G.Save();
                    p.G.SetClip(plot);
                    using (Pen pen = new Pen(Series.Count > 1 ? Shade(si) : p.Ink, 2)) { pen.DashStyle = DashStyle.Dash; if (line.Count > 1) p.G.DrawLines(pen, line.ToArray()); }
                    p.G.Restore(st);
                    if (Series.Count == 1) p.Text(s.Trend.ToString(), p.Small, p.Muted, plot.Left + 8, plot.Top + 4);
                }
            }
            using (Pen axis = new Pen(p.Axis, 1)) { p.G.DrawLine(axis, plot.Left, plot.Bottom, plot.Right, plot.Bottom); p.G.DrawLine(axis, plot.Left, plot.Top, plot.Left, plot.Bottom); }
        }

        void Histogram(Painter p, RectangleF area)
        {
            if (Series.Count == 0) { p.Empty(area); return; }
            Table h = Stats.Histogram(Series[0].Y, Bins);
            if (h.Count == 0) { p.Empty(area); return; }
            double[] from = h.Numbers("from"), to = h.Numbers("to"), count = h.Numbers("count");
            double lo, hi, step;
            Range(new List<double>(count), true, out lo, out hi, out step);
            List<double> edges = new List<double>(from);
            edges.Add(to[to.Length - 1]);
            double xlo = from[0], xhi = to[to.Length - 1];
            if (string.IsNullOrEmpty(YLabel)) YLabel = "Count";
            if (string.IsNullOrEmpty(XLabel)) XLabel = Series[0].Name;
            RectangleF plot = Plot(p, area, YRoom(p, lo, hi, step), p.Small.Height + 10);
            YAxis(p, plot, lo, hi, step, false);
            using (SolidBrush b = new SolidBrush(Shade(0)))
                for (int i = 0; i < count.Length; i++)
                {
                    float x1 = (float)(plot.Left + (from[i] - xlo) / (xhi - xlo) * plot.Width), x2 = (float)(plot.Left + (to[i] - xlo) / (xhi - xlo) * plot.Width);
                    float y = (float)(plot.Bottom - (count[i] - lo) / (hi - lo) * plot.Height);
                    p.G.FillRectangle(b, x1 + 0.5f, y, Math.Max(1, x2 - x1 - 1), plot.Bottom - y);
                }
            double xstep = MinGent.Charts.Step(xhi - xlo, 6), xtop = Math.Max(Math.Abs(xlo), Math.Abs(xhi));
            for (double v = Math.Ceiling(xlo / xstep - 1e-9) * xstep; v <= xhi + xstep * 1e-6; v += xstep)
            {
                float x = (float)(plot.Left + (v - xlo) / (xhi - xlo) * plot.Width);
                string s = Num(v, xstep, xtop);
                SizeF sz = p.G.MeasureString(s, p.Small);
                p.Text(s, p.Small, p.Muted, x - sz.Width / 2, plot.Bottom + 6);
            }
            using (Pen axis = new Pen(p.Axis, 1)) p.G.DrawLine(axis, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
        }

        void Box(Painter p, RectangleF area)
        {
            int n = Series.Count;
            if (n == 0) { p.Empty(area); return; }
            List<double> all = new List<double>();
            foreach (Series s in Series) all.AddRange(s.Y);
            double lo, hi, step;
            Range(all, false, out lo, out hi, out step);
            RectangleF plot = Plot(p, area, YRoom(p, lo, hi, step), p.Small.Height + 10);
            YAxis(p, plot, lo, hi, step, false);
            float band = plot.Width / n;
            for (int si = 0; si < n; si++)
            {
                double[] v = Series[si].Y;
                double q1 = Stats.Percentile(v, 25), q2 = Stats.Median(v), q3 = Stats.Percentile(v, 75), iqr = q3 - q1;
                double wl = double.NaN, wh = double.NaN;
                foreach (double d in v)
                {
                    if (double.IsNaN(d)) continue;
                    if (d >= q1 - 1.5 * iqr && (double.IsNaN(wl) || d < wl)) wl = d;
                    if (d <= q3 + 1.5 * iqr && (double.IsNaN(wh) || d > wh)) wh = d;
                }
                if (double.IsNaN(q2)) continue;
                Func<double, float> Y = delegate(double d) { return (float)(plot.Bottom - (d - lo) / (hi - lo) * plot.Height); };
                float cx = plot.Left + band * si + band / 2, bw = Math.Min(band * 0.5f, 90);
                Color c = Shade(si);
                using (Pen pen = new Pen(p.Ink, 1.5f))
                {
                    p.G.DrawLine(pen, cx, Y(wl), cx, Y(q1));
                    p.G.DrawLine(pen, cx, Y(q3), cx, Y(wh));
                    p.G.DrawLine(pen, cx - bw / 4, Y(wl), cx + bw / 4, Y(wl));
                    p.G.DrawLine(pen, cx - bw / 4, Y(wh), cx + bw / 4, Y(wh));
                }
                using (SolidBrush b = new SolidBrush(System.Drawing.Color.FromArgb(200, c))) p.G.FillRectangle(b, cx - bw / 2, Y(q3), bw, Math.Max(1, Y(q1) - Y(q3)));
                using (Pen pen = new Pen(p.Ink, 2.5f)) p.G.DrawLine(pen, cx - bw / 2, Y(q2), cx + bw / 2, Y(q2));
                using (Pen pen = new Pen(c, 1.5f))
                    foreach (double d in v)
                        if (!double.IsNaN(d) && (d < wl || d > wh)) p.G.DrawEllipse(pen, cx - 3.5f, Y(d) - 3.5f, 7, 7);
                string name = p.Fit(Series[si].Name.Length > 0 ? Series[si].Name : "Series " + (si + 1), p.Small, band - 6);
                SizeF sz = p.G.MeasureString(name, p.Small);
                p.Text(name, p.Small, p.Muted, cx - sz.Width / 2, plot.Bottom + 6);
            }
        }

        void Pie(Painter p, RectangleF area)
        {
            if (Series.Count == 0) { p.Empty(area); return; }
            double[] v = Series[0].Y;
            double total = 0;
            foreach (double d in v) if (!double.IsNaN(d) && d > 0) total += d;
            if (total <= 0) { p.Empty(area); return; }
            float legendW = Math.Min(area.Width * 0.38f, 360);
            float d0 = Math.Min(area.Width - legendW - 40, area.Height - 20);
            RectangleF pie = new RectangleF(area.Left + 10, area.Top + (area.Height - d0) / 2, d0, d0);
            float start = -90;
            int count = 0;
            for (int i = 0; i < v.Length; i++)
            {
                if (double.IsNaN(v[i]) || v[i] <= 0) continue;
                float sweep = (float)(v[i] / total * 360);
                using (SolidBrush b = new SolidBrush(Shade(i))) p.G.FillPie(b, pie.X, pie.Y, pie.Width, pie.Height, start, sweep);
                using (Pen pen = new Pen(p.Back, 2)) p.G.DrawPie(pen, pie.X, pie.Y, pie.Width, pie.Height, start, sweep);
                if (sweep > 14)
                {
                    double mid = (start + sweep / 2) * Math.PI / 180, rr = pie.Width / 2 * (Type == "donut" ? 0.78 : 0.66);
                    string pct = (v[i] / total * 100).ToString(sweep > 40 ? "0" : "0.#", CultureInfo.InvariantCulture) + "%";
                    SizeF sz = p.G.MeasureString(pct, p.Label);
                    using (SolidBrush tb = new SolidBrush(System.Drawing.Color.White))
                        p.G.DrawString(pct, p.Label, tb, (float)(pie.X + pie.Width / 2 + Math.Cos(mid) * rr - sz.Width / 2), (float)(pie.Y + pie.Height / 2 + Math.Sin(mid) * rr - sz.Height / 2));
                }
                start += sweep;
                count++;
            }
            if (Type == "donut")
                using (SolidBrush b = new SolidBrush(p.Back)) p.G.FillEllipse(b, pie.X + pie.Width * 0.28f, pie.Y + pie.Height * 0.28f, pie.Width * 0.44f, pie.Height * 0.44f);
            float lx = pie.Right + 30, ly = pie.Top + Math.Max(0, (pie.Height - count * (p.Small.Height + 10)) / 2);
            for (int i = 0; i < v.Length; i++)
            {
                if (double.IsNaN(v[i]) || v[i] <= 0) continue;
                string name = Labels != null && i < Labels.Length ? Labels[i] : (i + 1).ToString(CultureInfo.InvariantCulture);
                using (SolidBrush b = new SolidBrush(Shade(i))) p.G.FillRectangle(b, lx, ly + 3, 12, 12);
                p.Text(p.Fit(name + "  " + Value(v[i]), p.Small, area.Right - lx - 20), p.Small, p.Ink, lx + 18, ly);
                ly += p.Small.Height + 10;
            }
        }
    }

    public static class ChartColors
    {
        public static Color Parse(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Trim().Length == 0) return Color.Empty;
            try
            {
                Color c = ColorTranslator.FromHtml(text.Trim());
                return c.IsEmpty || c.A == 0 ? Color.Empty : Color.FromArgb(255, c.R, c.G, c.B);
            }
            catch (Exception) { return Color.Empty; }
        }

        public static Color AppAccent(bool dark)
        {
            return Parse(Environment.GetEnvironmentVariable(dark ? "MINGENT_ACCENT_DARK" : "MINGENT_ACCENT"));
        }

        public static Color[] Order(Color accent, Color[] palette, IList<Color> taken)
        {
            List<Color> seen = new List<Color>();
            if (taken != null) seen.AddRange(taken);
            List<Color> order = new List<Color>(), later = new List<Color>();
            if (!accent.IsEmpty && Apart(accent, seen)) { order.Add(accent); seen.Add(accent); }
            int fixedCount = seen.Count;
            foreach (Color c in palette)
            {
                if (Apart(c, seen.GetRange(0, fixedCount))) order.Add(c);
                else later.Add(c);
            }
            order.AddRange(later);
            return order.ToArray();
        }

        static bool Apart(Color c, List<Color> others)
        {
            foreach (Color o in others) if (Distance(c, o) < 40) return false;
            return true;
        }

        public static double Distance(Color a, Color b)
        {
            double[] p = Lab(a), q = Lab(b);
            return Math.Sqrt((p[0] - q[0]) * (p[0] - q[0]) + (p[1] - q[1]) * (p[1] - q[1]) + (p[2] - q[2]) * (p[2] - q[2]));
        }

        static double[] Lab(Color c)
        {
            double r = Linear(c.R), g = Linear(c.G), b = Linear(c.B);
            double x = F((0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047);
            double y = F(0.2126 * r + 0.7152 * g + 0.0722 * b);
            double z = F((0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883);
            return new[] { 116 * y - 16, 500 * (x - y), 200 * (y - z) };
        }

        static double Linear(byte v)
        {
            double c = v / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        static double F(double t) { return t > 0.008856 ? Math.Pow(t, 1.0 / 3) : 7.787 * t + 16.0 / 116; }
    }

    sealed class Painter : IDisposable
    {
        public readonly Graphics G;
        public readonly Font TitleFont, Sub, Small, Label;
        public readonly Color Back, Ink, Muted, Grid, Axis;
        readonly int width, height;

        public Painter(Graphics g, int w, int h, bool dark)
        {
            G = g;
            width = w;
            height = h;
            float scale = Math.Max(0.8f, Math.Min(2.5f, Math.Min(w / 1200f, h / 700f) * 1.0f + 0.15f));
            string family = Family();
            TitleFont = new Font(family, 17 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            Sub = new Font(family, 13 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            Small = new Font(family, 12.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            Label = new Font(family, 13 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            Back = dark ? Color.FromArgb(0x1E, 0x1F, 0x22) : Color.White;
            Ink = dark ? Color.FromArgb(0xE8, 0xE8, 0xEA) : Color.FromArgb(0x22, 0x24, 0x28);
            Muted = dark ? Color.FromArgb(0xA8, 0xAB, 0xB2) : Color.FromArgb(0x5F, 0x63, 0x6B);
            Grid = dark ? Color.FromArgb(0x33, 0x35, 0x3A) : Color.FromArgb(0xEC, 0xED, 0xF0);
            Axis = dark ? Color.FromArgb(0x6A, 0x6D, 0x74) : Color.FromArgb(0xB4, 0xB7, 0xBD);
        }

        static string Family()
        {
            foreach (string f in new[] { "Segoe UI", "Arial", "DejaVu Sans" })
                foreach (FontFamily ff in FontFamily.Families) if (ff.Name == f) return f;
            return FontFamily.GenericSansSerif.Name;
        }

        public void Dispose() { TitleFont.Dispose(); Sub.Dispose(); Small.Dispose(); Label.Dispose(); }

        public void Text(string s, Font f, Color c, float x, float y)
        {
            using (SolidBrush b = new SolidBrush(c)) G.DrawString(s, f, b, x, y);
        }

        public string Fit(string s, Font f, float room)
        {
            s = (s ?? "").Replace('\n', ' ');
            if (room <= 8 || G.MeasureString(s, f).Width <= room) return s;
            int lo = 0, hi = s.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (G.MeasureString(s.Substring(0, mid) + "…", f).Width <= room) lo = mid; else hi = mid - 1;
            }
            return lo == 0 ? "…" : s.Substring(0, lo).TrimEnd() + "…";
        }

        public RectangleF Header(string title, string sub)
        {
            float pad = Math.Max(16, width * 0.025f), y = pad;
            if (!string.IsNullOrEmpty(title)) { Text(Fit(title, TitleFont, width - pad * 2), TitleFont, Ink, pad, y); y += TitleFont.Height + 4; }
            if (!string.IsNullOrEmpty(sub)) { Text(Fit(sub, Sub, width - pad * 2), Sub, Muted, pad, y); y += Sub.Height + 4; }
            y += string.IsNullOrEmpty(title) && string.IsNullOrEmpty(sub) ? 0 : 10;
            return new RectangleF(pad, y, width - pad * 2, height - y - pad);
        }

        public void Empty(RectangleF area)
        {
            string s = "No data to chart";
            SizeF sz = G.MeasureString(s, Sub);
            Text(s, Sub, Muted, area.Left + area.Width / 2 - sz.Width / 2, area.Top + area.Height / 2 - sz.Height / 2);
        }
    }
}
