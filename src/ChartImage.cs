using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;

namespace MinGent.Workspace
{
    public sealed class Series
    {
        public string Name = "";
        public double[] X;
        public double[] Y = new double[0];
        public double[] Sizes;
        public string[] Points;
        public Fit Trend;
        public string Color;
    }

    public sealed class Chart
    {
        public string Type = "bar";
        public string Title = "", Subtitle = "", Source = "", XLabel = "", YLabel = "", Unit = "", XUnit = "", Language = "", Font = "", Background = "", Sort = "", Forecast = "";
        public string[] Labels, Highlight;
        public List<Series> Series = new List<Series>();
        public bool Dark, ShowValues, StartAtZero, Split, OwnScales, Log;
        public string Format;
        public int Bins, Decimals = -1;
        public double Lowest = double.NaN, Highest = double.NaN;
        public string Accent;
        int bend;
        readonly List<GraphRule> rules = new List<GraphRule>();
        readonly List<GraphBand> bands = new List<GraphBand>();
        readonly List<GraphNote> notes = new List<GraphNote>();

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
            bend = Math.Max(1, Math.Min(4, degree));
            return this;
        }

        public Chart Rule(double value, string name) { rules.Add(new GraphRule { Value = value, Name = name ?? "" }); return this; }

        public Chart Rule(string at, string name) { rules.Add(new GraphRule { At = at ?? "", Name = name ?? "" }); return this; }

        public Chart Band(string from, string to, string name) { bands.Add(new GraphBand { From = from ?? "", To = to ?? "", Name = name ?? "" }); return this; }

        public Chart Note(string at, string text) { return Note(at, "", text); }

        public Chart Note(string at, string series, string text) { notes.Add(new GraphNote { At = at ?? "", Series = series ?? "", Text = text ?? "" }); return this; }

        public static Chart From(Table t, string type, string labelColumn, params string[] valueColumns)
        {
            Chart c = new Chart(type, "");
            string kind = Graph.KindOf(c.Type);
            bool xy = kind == "scatter" || ((kind == "line" || kind == "area") && labelColumn != null && Numeric(t, labelColumn));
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

        internal Graph ToGraph()
        {
            Graph g = new Graph();
            g.Kind = Graph.KindOf(Type);
            if (g.Kind == null) throw new ArgumentException("Unknown chart type \"" + Type + "\". Use one of: " + Graph.Asked + ".");
            if (Series.Count == 0) throw new ArgumentException("The chart has no values yet: use Add(name, values).");
            g.Title = Title ?? "";
            g.Note = Subtitle ?? "";
            g.Source = Source ?? "";
            g.XName = XLabel ?? "";
            g.YName = YLabel ?? "";
            g.Unit = Unit ?? "";
            g.XUnit = XUnit ?? "";
            g.Language = Language ?? "";
            g.Font = Font ?? "";
            g.Ground = Background ?? "";
            g.Accent = Accent ?? "";
            g.Format = Format ?? "";
            g.Sort = Sort ?? "";
            g.Forecast = Forecast ?? "";
            g.Dark = Dark;
            g.Split = Split;
            g.Free = OwnScales;
            g.Log = Log;
            g.Bins = Math.Max(0, Math.Min(200, Bins));
            g.Decimals = Math.Max(-1, Math.Min(6, Decimals));
            g.Trend = bend;
            g.Values = ShowValues ? 1 : 0;
            g.From = StartAtZero && double.IsNaN(Lowest) ? 0 : Lowest;
            g.To = Highest;
            if (Labels != null) foreach (string l in Labels) g.Labels.Add(l ?? "");
            if (Highlight != null) foreach (string h in Highlight) g.Mark.Add(h ?? "");
            g.Rules.AddRange(rules);
            g.Bands.AddRange(bands);
            g.Notes.AddRange(notes);
            foreach (Series s in Series)
            {
                double[] y = s.Y ?? new double[0];
                for (int i = 0; i < y.Length; i++) if (double.IsInfinity(y[i])) { y = (double[])y.Clone(); for (int k = i; k < y.Length; k++) if (double.IsInfinity(y[k])) y[k] = double.NaN; }
                g.Series.Add(new GraphSeries { Name = s.Name ?? "", X = s.X, Y = y, Size = s.Sizes, Points = s.Points, Trend = s.Trend, Color = ChartColors.Parse(s.Color) });
            }
            Dictionary<string, object> d = g.Spec();
            string problem;
            Graph made = Graph.Make(d, out problem);
            if (made == null) throw new ArgumentException("The chart can't be drawn: " + problem + ".");
            return made;
        }

        public string Check()
        {
            Graph g = ToGraph();
            List<string> told = new List<string>();
            using (Bitmap b = GraphPaint.Picture(g, 1000, 0, 1, "en", told)) { }
            return GraphCheck.Report(g, told, true);
        }

        public void Save(string path) { Save(path, 0, 0); }

        public void Save(string path, int width, int height) { GraphFile.Save(ToGraph(), Files.Full(path), width, height, "en", null); }

        public Bitmap Render(int width, int height) { return Render(width, height, 1); }

        public Bitmap Render(int width, int height, float scale) { return GraphPaint.Picture(ToGraph(), width, height, scale, "en", null); }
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
}
