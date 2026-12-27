using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Xml;

namespace MinGent
{
    class OfficeChartSpec
    {
        public string Type = "bar", Title = "", Note = "", Format;
        public readonly List<KeyValuePair<double, string>> Goals = new List<KeyValuePair<double, string>>();
        public int Guess;
        public List<string> Labels = new List<string>();
        public List<string> Names = new List<string>();
        public List<double[]> Values = new List<double[]>();
        public List<double[]> Xs = new List<double[]>();
        public List<string> Colors = new List<string>(), Slices = new List<string>();
        public bool Show;
        public readonly List<int> Marked = new List<int>();

        public bool Scatter { get { return Type == "scatter"; } }
        public bool Round { get { return Type == "pie" || Type == "donut"; } }
        public bool Native { get { return Array.IndexOf(new[] { "bar", "column", "hbar", "stacked", "line", "area", "pie", "donut", "scatter" }, Type) >= 0; } }

        public static OfficeChartSpec Parse(string json, out string problem)
        {
            problem = null;
            object o = Json.TryParse(json ?? "");
            if (!(o is Dictionary<string, object>)) { problem = "the chart block is not JSON"; return null; }
            return From((Dictionary<string, object>)o, out problem);
        }

        public static OfficeChartSpec Of(Graph g)
        {
            string t = g.Kind == "column" ? "bar" : g.Kind == "row" ? "hbar" : g.Kind;
            if (Array.IndexOf(new[] { "bar", "hbar", "stacked", "line", "area", "pie", "donut", "scatter" }, t) < 0 || g.Split || g.Log || g.Bands.Count > 0 || g.Notes.Count > 0 || g.Trend > 0 || g.Forecast.Length > 0 || g.Count > 200) return null;
            foreach (GraphSeries s in g.Series) if (s.Low != null || s.High != null || s.Size != null || s.Points != null) return null;
            foreach (GraphRule r in g.Rules) if (double.IsNaN(r.Value) || t == "hbar" || t == "pie" || t == "donut" || t == "scatter") return null;
            Graph o = g.Copy();
            o.Order();
            if (t == "bar" && o.Series.Count == 1) { int longest = 0; foreach (string l in o.Labels) longest = Math.Max(longest, l.Length); if (g.Kind != "column" && longest * o.Labels.Count > 90 && !GraphTime.InOrder(o.Labels, o.Language)) t = "hbar"; }
            if (t == "hbar" && o.Rules.Count > 0) return null;
            OfficeChartSpec c = new OfficeChartSpec { Type = t, Title = g.Title, Note = g.Note.Length > 0 && g.Source.Length > 0 ? g.Note + " (" + g.Source + ")" : g.Note.Length > 0 ? g.Note : g.Source };
            foreach (string l in o.Labels) c.Labels.Add(l);
            foreach (GraphSeries s in o.Series) { c.Names.Add(s.Name); c.Values.Add(s.Y); c.Xs.Add(s.X); c.Colors.Add(s.Color.IsEmpty ? null : System.Drawing.ColorTranslator.ToHtml(s.Color)); }
            foreach (System.Drawing.Color s in g.Slices) c.Slices.Add(s.IsEmpty ? null : System.Drawing.ColorTranslator.ToHtml(s));
            foreach (string m in g.Mark) { int at = o.Labels.FindIndex(delegate(string l) { return string.Equals(l, m, StringComparison.OrdinalIgnoreCase); }); if (at >= 0) c.Marked.Add(at); }
            GraphTime time = GraphTime.Read(o.Labels, GraphWords.Detect(g, "en"));
            if (c.Marked.Count == 0 && g.Mark.Count == 0 && g.Title.Length > 0 && o.Series.Count == 1 && o.Labels.Count > 2 && g.Slices.Count == 0 && (t == "bar" || t == "hbar"))
            {
                System.Globalization.CultureInfo own = GraphWords.Culture(GraphWords.Detect(g, "en"));
                for (int i = 0; i < o.Labels.Count; i++)
                    if (o.Labels[i].Length > 1 && !System.Text.RegularExpressions.Regex.IsMatch(o.Labels[i], @"^\d{1,2}$") && GraphPlan.Said(g.Title, o.Labels[i]) || time != null && time.Step == 'm' && o.Labels.Count <= 12 && GraphPlan.Said(g.Title, own.DateTimeFormat.GetMonthName(time.At[i].Month))) c.Marked.Add(i);
                if (c.Marked.Count > Math.Max(1, o.Labels.Count / 3)) c.Marked.Clear();
            }
            if (time != null && !time.Bare && t != "hbar") { System.Globalization.CultureInfo own = GraphWords.Culture(GraphWords.Detect(g, "en")); for (int i = 0; i < c.Labels.Count; i++) c.Labels[i] = time.Name(i, own, i == 0 || time.At[i].Year != time.At[i - 1].Year); }
            foreach (GraphRule r in g.Rules) c.Goals.Add(new KeyValuePair<double, string>(r.Value, r.Name));
            int dec = 0;
            double most = 0;
            foreach (double[] v in c.Values) foreach (double x in v) if (!double.IsNaN(x)) most = Math.Max(most, Math.Abs(x));
            foreach (double[] v in c.Values) foreach (double x in v) while (dec < (most >= 1000 ? 0 : most >= 100 ? 1 : 2) && !double.IsNaN(x) && Math.Abs(Math.Round(x, dec) - x) > 1e-9) dec++;
            string n = "#,##0" + (dec > 0 ? "." + new string('0', dec) : ""), u = g.Unit.Trim();
            bool front = u.Length > 0 && u.Length <= 3 && "$\u20AC\u00A3\u00A5".IndexOf(u[0]) >= 0 && g.Unit[0] != ' ' && (g.Language.Length == 0 || g.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase));
            c.Format = g.Format == "%" ? "0%" : u.Length == 0 ? n : front ? "\"" + u + "\"" + n : n + "\"" + (u == "%" ? "" : "\u00a0") + u.Replace("\"", "") + "\"";
            c.Show = c.Values.Count == 1 && c.Labels.Count <= 12;
            return c;
        }

        public static OfficeChartSpec From(Dictionary<string, object> o, out string problem)
        {
            problem = null;
            OfficeChartSpec c = new OfficeChartSpec();
            c.Type = (Json.Str(o, "type") ?? "bar").Trim().ToLowerInvariant();
            if (c.Type == "doughnut") c.Type = "donut";
            if (c.Type == "horizontal" || c.Type == "barh") c.Type = "hbar";
            c.Title = Json.Str(o, "title") ?? "";
            c.Format = Json.Str(o, "format");
            c.Show = Json.Bool(o, "values_on") || Json.Bool(o, "show");
            foreach (object x in Json.List(o, "colors") ?? Json.List(o, "colours") ?? new List<object>()) c.Slices.Add(x as string);
            List<object> labels = OfficeArgs.List(o, "labels");
            if (labels != null) foreach (object l in labels) c.Labels.Add(l == null ? "" : Convert.ToString(l, CultureInfo.InvariantCulture));
            List<object> series = OfficeArgs.List(o, "series");
            if (series == null)
            {
                List<object> vals = OfficeArgs.List(o, "values");
                if (vals != null) series = new List<object> { new Dictionary<string, object> { { "name", Json.Str(o, "name") ?? "" }, { "values", vals } } };
            }
            if (series == null || series.Count == 0) { problem = "the chart has no series"; return null; }
            foreach (object s in series)
            {
                if (!(s is Dictionary<string, object>)) { problem = "each series should look like {\"name\": \"2026\", \"values\": [1, 2, 3]}"; return null; }
                c.Names.Add(Json.Str(s, "name") ?? "Series " + (c.Names.Count + 1));
                c.Values.Add(Nums(Json.Get(s, c.Scatter && Json.Get(s, "y") != null ? "y" : "values") ?? Json.Get(s, "data")));
                c.Xs.Add(c.Scatter ? Nums(Json.Get(s, "x")) : null);
                c.Colors.Add(Json.Str(s, "color") ?? Json.Str(s, "colour"));
            }
            int n = 0;
            foreach (double[] v in c.Values) n = Math.Max(n, v.Length);
            if (n == 0) { problem = "the chart has no values"; return null; }
            c.Note = Json.Str(o, "note") ?? "";
            c.Guess = OfficeArgs.Int(o, "guess", 0);
            foreach (object x in OfficeArgs.List(o, "goals") ?? OfficeArgs.List(o, "goal") ?? new List<object>())
            {
                double at = Graph.Number(x is Dictionary<string, object> ? Json.Get(x, "at") ?? Json.Get(x, "value") : x);
                if (!double.IsNaN(at)) c.Goals.Add(new KeyValuePair<double, string>(at, x is Dictionary<string, object> ? Json.Str(x, "name") ?? "" : ""));
            }
            if (c.Goals.Count > 0 && (c.Type == "hbar" || c.Round || c.Scatter)) c.Goals.Clear();
            object marked = Json.Get(o, "mark") ?? Json.Get(o, "highlight");
            foreach (object x in marked as List<object> ?? (marked == null ? new List<object>() : new List<object> { marked }))
            {
                int at = x is double ? (int)(double)x : c.Labels.IndexOf(x as string);
                if (at >= 0) c.Marked.Add(at);
            }
            string unit = Json.Str(o, "unit");
            if (string.IsNullOrEmpty(c.Format) && !string.IsNullOrEmpty(unit) && unit.Length < 12)
            {
                int after = 0;
                foreach (double[] v in c.Values) foreach (double x in v) while (after < 2 && !double.IsNaN(x) && Math.Abs(Math.Round(x, after) - x) > 1e-9) after++;
                c.Format = "#,##0" + (after == 0 ? "" : "." + new string('0', after)) + "\"" + unit.Replace("\"", "") + "\"";
            }
            else if (string.IsNullOrEmpty(c.Format))
            {
                bool whole = true, wide = false;
                foreach (double[] v in c.Values) foreach (double x in v) { if (double.IsNaN(x)) continue; if (Math.Abs(x) > 500) wide = true; if (Math.Abs(x) < 1000 && Math.Abs(x - Math.Round(x)) > 1e-9) whole = false; }
                if (whole && wide) c.Format = "#,##0";
            }
            if (!c.Scatter) while (c.Labels.Count < n) c.Labels.Add((c.Labels.Count + 1).ToString(CultureInfo.InvariantCulture));
            if (c.Round && c.Values.Count > 1) { c.Values.RemoveRange(1, c.Values.Count - 1); c.Names.RemoveRange(1, c.Names.Count - 1); c.Xs.RemoveRange(1, c.Xs.Count - 1); c.Colors.Clear(); }
            return c;
        }

        static double[] Nums(object o)
        {
            List<object> l = o as List<object>;
            if (l == null) return new double[0];
            double[] r = new double[l.Count];
            for (int i = 0; i < l.Count; i++)
            {
                object v = l[i];
                if (v is double) r[i] = (double)v;
                else if (v is long) r[i] = (long)v;
                else if (v is int) r[i] = (int)v;
                else
                {
                    double d;
                    r[i] = v != null && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN;
                }
            }
            return r;
        }

        public Workspace.Chart ToChart()
        {
            string t = Type == "column" ? "bar" : Type;
            Workspace.Chart ch = new Workspace.Chart(t, Title);
            ch.Accent = "";
            if (!Scatter) ch.Labels = Labels.ToArray();
            string[] colors = OfficeChart.SeriesColors(this, null, null);
            for (int i = 0; i < Values.Count; i++)
            {
                if (Scatter && Xs[i] != null && Xs[i].Length > 0) ch.Add(Names[i], Xs[i], Values[i]);
                else ch.Add(Names[i], Values[i]);
                if (!Round) ch.Series[ch.Series.Count - 1].Color = "#" + colors[i];
            }
            if (!string.IsNullOrEmpty(Format)) ch.Format = Format;
            return ch;
        }

        public byte[] Workbook()
        {
            XlsxSheet s = new XlsxSheet();
            s.Name = "Sheet1";
            s.Header = true;
            List<XlsxCell> head = new List<XlsxCell>();
            if (Scatter)
            {
                for (int i = 0; i < Values.Count; i++)
                {
                    head.Add(new XlsxCell { Kind = XlsxCell.Text, Value = Names[i] + " x", Bold = true });
                    head.Add(new XlsxCell { Kind = XlsxCell.Text, Value = Names[i], Bold = true });
                }
            }
            else
            {
                head.Add(new XlsxCell { Kind = XlsxCell.Text, Value = "", Bold = true });
                foreach (string n in Names) head.Add(new XlsxCell { Kind = XlsxCell.Text, Value = n, Bold = true });
            }
            s.Rows.Add(head);
            int rows = Points;
            for (int r = 0; r < rows; r++)
            {
                List<XlsxCell> row = new List<XlsxCell>();
                if (Scatter)
                    for (int i = 0; i < Values.Count; i++) { row.Add(Cell(Xs[i], r)); row.Add(Cell(Values[i], r)); }
                else
                {
                    row.Add(new XlsxCell { Kind = XlsxCell.Text, Value = r < Labels.Count ? Labels[r] : "" });
                    foreach (double[] v in Values) row.Add(Cell(v, r));
                }
                s.Rows.Add(row);
            }
            return XlsxWriter.Build(new List<XlsxSheet> { s }, Title.Length > 0 ? Title : "Chart data");
        }

        static XlsxCell Cell(double[] v, int r)
        {
            if (v == null || r >= v.Length || double.IsNaN(v[r])) return new XlsxCell { Kind = XlsxCell.Empty };
            return new XlsxCell { Kind = XlsxCell.Number, Num = v[r], Value = v[r].ToString("R", CultureInfo.InvariantCulture) };
        }

        public int Points
        {
            get
            {
                int n = Scatter ? 0 : Labels.Count;
                foreach (double[] v in Values) n = Math.Max(n, v.Length);
                return n;
            }
        }
    }

    sealed class OfficeChartLook
    {
        public string Ink = "4B5563", Strong, Grid = "E3E6EA", Axis = "B8BEC6", Accent, Calm, Face = "Segoe UI", Lang = "en-US";
        public string[] Extra;
        public int Size = 1100;
        public double Width, Height;
        public List<List<double[]>> Bars;
        public List<List<string>> Paints;

        public OfficeChartLook Seen(List<object> list, double w, double h)
        {
            if (list == null || list.Count == 0 || w <= 0 || h <= 0) return this;
            List<List<double[]>> bars = new List<List<double[]>>();
            List<List<string>> paints = new List<List<string>>();
            foreach (object s in list)
            {
                List<double[]> b = new List<double[]>();
                List<string> c = new List<string>();
                foreach (object o in s as List<object> ?? new List<object>())
                {
                    List<object> v = o as List<object>;
                    if (v == null || v.Count < 5 || !(v[4] is string)) return this;
                    b.Add(new[] { Json.Num(v[0]) / w, Json.Num(v[1]) / h, Json.Num(v[2]) / w, Json.Num(v[3]) / h });
                    c.Add((string)v[4]);
                }
                bars.Add(b);
                paints.Add(c);
            }
            Bars = bars;
            Paints = paints;
            return this;
        }
    }

    static class OfficeNumber
    {
        public static string Show(double v, string format)
        {
            if (string.IsNullOrEmpty(format) || format == "General") return v.ToString("0.##", CultureInfo.InvariantCulture);
            try { return v.ToString(format, CultureInfo.InvariantCulture); } catch (FormatException) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
        }
    }

    static class OfficeChart
    {
        public const string C = "http://schemas.openxmlformats.org/drawingml/2006/chart";
        const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        public static string[] SeriesColors(OfficeChartSpec c, string accent, string[] extra)
        {
            List<System.Drawing.Color> taken = new List<System.Drawing.Color>();
            System.Drawing.Color[] own = new System.Drawing.Color[c.Values.Count];
            for (int i = 0; i < own.Length; i++)
            {
                own[i] = Workspace.ChartColors.Parse(i < c.Colors.Count ? c.Colors[i] : null);
                if (!own[i].IsEmpty) taken.Add(own[i]);
            }
            System.Drawing.Color[] auto = GraphColors.Pick(Workspace.ChartColors.Parse("#" + (accent ?? "2B59C3")), System.Drawing.Color.White, Math.Max(1, own.Length - taken.Count), taken, false);
            string[] r = new string[own.Length];
            int k = 0;
            for (int i = 0; i < own.Length; i++)
            {
                System.Drawing.Color col = own[i].IsEmpty ? auto[k++ % auto.Length] : own[i];
                r[i] = col.R.ToString("X2") + col.G.ToString("X2") + col.B.ToString("X2");
            }
            return r;
        }

        public static readonly string[] Palette = { "2B59C3", "1A7F64", "B35900", "8250DF", "0E7490", "B42318", "6E7781", "BF3989" };

        static string Esc(string s) { return DocXml.Esc(s ?? ""); }
        static string N(double v) { return v.ToString("R", CultureInfo.InvariantCulture); }

        public static string Col(int i)
        {
            string s = "";
            i++;
            while (i > 0) { int m = (i - 1) % 26; s = (char)('A' + m) + s; i = (i - 1) / 26; }
            return s;
        }

        static string Quote(string sheet) { return "'" + (sheet ?? "Sheet1").Replace("'", "''") + "'"; }

        public sealed class Source
        {
            public string Sheet;
            public int LabelCol = -1, FirstRow, LastRow;
            public int[] ValueCols, XCols;
            public int NameRow = -1;
            public bool Across;
        }

        public static Source Embedded(OfficeChartSpec c)
        {
            Source s = new Source();
            s.Sheet = "Sheet1";
            s.NameRow = 0;
            s.FirstRow = 1;
            s.LastRow = c.Points;
            s.ValueCols = new int[c.Values.Count];
            if (c.Scatter)
            {
                s.XCols = new int[c.Values.Count];
                for (int i = 0; i < c.Values.Count; i++) { s.XCols[i] = i * 2; s.ValueCols[i] = i * 2 + 1; }
            }
            else
            {
                s.LabelCol = 0;
                for (int i = 0; i < c.Values.Count; i++) s.ValueCols[i] = i + 1;
            }
            return s;
        }

        static string Ref(Source s, int col, int r0, int r1)
        {
            if (s.Across) return Quote(s.Sheet) + "!$" + Col(r0) + "$" + (col + 1) + (r1 > r0 ? ":$" + Col(r1) + "$" + (col + 1) : "");
            return Quote(s.Sheet) + "!$" + Col(col) + "$" + (r0 + 1) + (r1 > r0 ? ":$" + Col(col) + "$" + (r1 + 1) : "");
        }

        static string StrCache(IList<string> vals)
        {
            StringBuilder sb = new StringBuilder("<c:strCache><c:ptCount val=\"" + vals.Count + "\"/>");
            for (int i = 0; i < vals.Count; i++) sb.Append("<c:pt idx=\"").Append(i).Append("\"><c:v>").Append(Esc(vals[i])).Append("</c:v></c:pt>");
            return sb.Append("</c:strCache>").ToString();
        }

        static string NumCache(double[] vals, int count, string fmt)
        {
            StringBuilder sb = new StringBuilder("<c:numCache><c:formatCode>" + Esc(fmt ?? "General") + "</c:formatCode><c:ptCount val=\"" + count + "\"/>");
            for (int i = 0; i < count && vals != null && i < vals.Length; i++)
                if (!double.IsNaN(vals[i])) sb.Append("<c:pt idx=\"").Append(i).Append("\"><c:v>").Append(N(vals[i])).Append("</c:v></c:pt>");
            return sb.Append("</c:numCache>").ToString();
        }

        static string Fmt(string f)
        {
            if (string.IsNullOrEmpty(f)) return "General";
            if (f == "%") return "0%";
            return f;
        }

        public static string Xml(OfficeChartSpec c, Source src, bool external)
        {
            return Xml(c, src, external, "4B5563", "E3E6EA", "B8BEC6", null, null, 1100);
        }

        public static string Xml(OfficeChartSpec c, Source src, bool external, string ink, string gridColor, string axisColor, string accent, string[] extra, int size)
        {
            return Xml(c, src, external, new OfficeChartLook { Ink = ink, Grid = gridColor, Axis = axisColor, Accent = accent, Extra = extra, Size = size });
        }

        static double Wide(string s, double pt) { return (s ?? "").Length * pt * .54; }

        static string Text(OfficeChartLook k, string color, int size, bool bold)
        {
            return "<c:txPr><a:bodyPr/><a:lstStyle/><a:p><a:pPr><a:defRPr sz=\"" + size + "\" b=\"" + (bold ? 1 : 0) + "\"><a:solidFill><a:srgbClr val=\"" + color + "\"/></a:solidFill><a:latin typeface=\"" + Esc(k.Face) + "\"/><a:cs typeface=\"" + Esc(k.Face.Replace("-lt", "-cs")) + "\"/></a:defRPr></a:pPr><a:endParaRPr lang=\"" + k.Lang + "\"/></a:p></c:txPr>";
        }

        static string Show(bool value, bool name, bool label, bool share)
        {
            return "<c:showLegendKey val=\"0\"/><c:showVal val=\"" + (value ? 1 : 0) + "\"/><c:showCatName val=\"" + (label ? 1 : 0) + "\"/><c:showSerName val=\"" + (name ? 1 : 0) + "\"/><c:showPercent val=\"" + (share ? 1 : 0) + "\"/><c:showBubbleSize val=\"0\"/>";
        }

        static void Step(double low, double high, out double from, out double to, out double step)
        {
            double rough = (high - low <= 0 ? 1 : high - low) / 4, power = Math.Pow(10, Math.Floor(Math.Log10(rough)));
            step = 10 * power;
            foreach (double m in new[] { 1, 2, 2.5, 5, 10 }) if (m * power >= rough * .9999) { step = m * power; break; }
            from = Math.Floor(low / step + 1e-9) * step;
            to = Math.Ceiling(high / step - 1e-9) * step;
        }

        public static string Drawn(OfficeChartSpec c, OfficeChartLook look) { return Xml(c, Embedded(c), true, look); }

        static double[] Fit(OfficeChartSpec c, OfficeChartLook k, bool stacked, double from, double to, out double gap, out double lap)
        {
            gap = lap = 0;
            int n = c.Points, each = c.Values.Count, a = c.Type == "hbar" ? 1 : 0, v = 1 - a;
            if (k.Bars == null || k.Bars.Count != each || n < 2 || k.Bars.Exists(delegate(List<double[]> l) { return l.Count != n; })) return null;
            double thick = k.Bars[0][0][2 + a], start = k.Bars[0][0][a], all = (stacked ? k.Bars[0][0][a] : k.Bars[each - 1][0][a]) + thick - start, slot = (k.Bars[0][n - 1][a] - start) / (n - 1), most = 0, unit = 0, zero = double.NaN;
            if (thick <= 0 || slot < all * .98) return null;
            for (int s = 0; s < each; s++)
                for (int i = 0; i < n; i++)
                {
                    double x = c.Values[s][i], size = k.Bars[s][i][2 + v], near = k.Bars[s][i][v];
                    if (double.IsNaN(x) || Math.Abs(x) <= most) continue;
                    most = Math.Abs(x);
                    unit = size / most;
                    if (s == 0 || !stacked) zero = a == 1 == x > 0 ? near : near + size;
                }
            if (unit <= 0 || double.IsNaN(zero)) return null;
            gap = Math.Max(0, Math.Min(500, (slot - all) / thick * 100));
            lap = stacked ? 100 : each > 1 ? Math.Max(-100, Math.Min(100, (thick - k.Bars[1][0][a] + start) / thick * 100)) : 0;
            double at = start - (slot - all) / 2, wide = (to - from) * unit;
            return a == 1 ? new[] { zero + from * unit, at, wide, slot * n } : new[] { at, zero - to * unit, slot * n, wide };
        }

        public static string Xml(OfficeChartSpec c, Source src, bool external, OfficeChartLook k)
        {
            string[] colors = SeriesColors(c, k.Accent, k.Extra);
            if (k.Paints != null && k.Paints.Count == colors.Length) for (int i = 0; i < colors.Length; i++) { int m = c.Marked.Count > 0 && c.Marked[0] < k.Paints[i].Count ? c.Marked[0] : 0; if (m < k.Paints[i].Count) colors[i] = k.Paints[i][m]; }
            string t = c.Type, fmt = Fmt(c.Format), solid = "<a:solidFill><a:srgbClr val=\"{0}\"/></a:solidFill>", strong = k.Strong ?? k.Ink;
            double most = 0;
            foreach (double[] own in c.Values) if (own != null) foreach (double v in own) if (!double.IsNaN(v)) most = Math.Max(most, Math.Abs(v));
            if (fmt.IndexOf('%') >= 0) most *= 100;
            string rough = System.Text.RegularExpressions.Regex.Replace(fmt, @"0\.0+", most >= 5 ? "0" : most >= .5 ? "0.0" : "0.00");
            string labels = System.Text.RegularExpressions.Regex.Replace(fmt, @"0\.0+", delegate(System.Text.RegularExpressions.Match m) { return most >= 1000 ? "0" : most >= 100 && m.Length > 3 ? "0.0" : m.Value; });
            bool stacked = t == "stacked", bar = t == "bar" || t == "column" || t == "hbar" || stacked || t == "histogram", line = t == "line", area = t == "area";
            if (!bar && !line && !area && !c.Round && !c.Scatter) { t = "bar"; bar = true; }
            int pts = c.Points, series = c.Values.Count, size = k.Size, thick = Math.Max(22225, Math.Min(47625, (int)(size * .16 * 127)));
            double pt = size / 100.0, low = double.MaxValue, high = double.MinValue, from, to, step;
            for (int p = 0; p < (c.Scatter ? 0 : pts); p++)
            {
                double sum = 0;
                foreach (double[] v in c.Values) if (p < v.Length && !double.IsNaN(v[p])) { sum += v[p]; if (!stacked) { low = Math.Min(low, v[p]); high = Math.Max(high, v[p]); } }
                if (stacked) { low = Math.Min(low, sum); high = Math.Max(high, sum); }
            }
            foreach (KeyValuePair<double, string> goal in c.Goals) { low = Math.Min(low, goal.Key); high = Math.Max(high, goal.Key); }
            if (low > high) { low = 0; high = 1; }
            if (bar || area || low > 0 && low < (high - low) * .6) low = Math.Min(0, low);
            if (high < 0) high = bar || area ? 0 : high;
            Step(low, high, out from, out to, out step);
            bool ends = line && k.Width > 0 && series <= 5 && pts > 1;
            if (ends)
            {
                List<double> last = new List<double>();
                foreach (double[] v in c.Values) if (v.Length < pts || double.IsNaN(v[pts - 1])) ends = false; else last.Add(v[pts - 1]);
                last.Sort();
                for (int i = 1; ends && i < last.Count; i++) if ((last[i] - last[i - 1]) / (to - from) * k.Height * .8 < pt * 1.25) ends = false;
            }
            bool key = series > 1 && !ends || t == "donut", bare = bar && !stacked && c.Show;
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<c:chartSpace xmlns:c=\"").Append(C).Append("\" xmlns:a=\"").Append(A).Append("\" xmlns:r=\"").Append(R).Append("\"><c:date1904 val=\"0\"/><c:roundedCorners val=\"0\"/><c:chart>");
            if (c.Title.Length > 0) sb.Append("<c:title><c:tx><c:rich><a:bodyPr/><a:lstStyle/><a:p><a:pPr" + (k.Width > 0 ? " algn=\"l\"" : "") + "><a:defRPr sz=\"").Append(size + 300).Append("\" b=\"1\"/></a:pPr><a:r><a:rPr lang=\"").Append(k.Lang).Append("\" sz=\"").Append(size + 300).Append("\" b=\"1\">").Append(string.Format(solid, strong)).Append("</a:rPr><a:t>").Append(Esc(c.Title)).Append("</a:t></a:r></a:p>").Append(c.Note.Length == 0 ? "" : "<a:p><a:pPr" + (k.Width > 0 ? " algn=\"l\"" : "") + "><a:defRPr sz=\"" + size + "\" b=\"0\"/></a:pPr><a:r><a:rPr lang=\"" + k.Lang + "\" sz=\"" + size + "\" b=\"0\">" + string.Format(solid, k.Ink) + "</a:rPr><a:t>" + Esc(c.Note) + "</a:t></a:r></a:p>").Append("</c:rich></c:tx>" + (k.Width > 0 ? "<c:layout><c:manualLayout><c:xMode val=\"edge\"/><c:yMode val=\"edge\"/><c:x val=\"0.012\"/><c:y val=\"0.02\"/></c:manualLayout></c:layout>" : "") + "<c:overlay val=\"0\"/></c:title><c:autoTitleDeleted val=\"0\"/>");
            else sb.Append("<c:autoTitleDeleted val=\"1\"/>");
            double left = 0, top = 0, wide = 0, deep = 0;
            double said = c.Title.Length == 0 || k.Width <= 0 ? 0 : (size / 100.0 + 3) * 1.25 * Math.Max(1, Math.Min(3, Math.Ceiling(Wide(c.Title, size / 100.0 + 3) / (k.Width * .8)))) + pt * 1.1 + (c.Note.Length == 0 ? 0 : pt * 1.25 * Math.Max(1, Math.Min(3, Math.Ceiling(Wide(c.Note, pt) / (k.Width * .8)))));
            if (k.Width > 0 && !c.Round && !c.Scatter)
            {
                double ticks = 0, names = 0;
                for (double v = from; v <= to + step / 2; v += step) ticks = Math.Max(ticks, Wide(OfficeNumber.Show(v, fmt), pt));
                foreach (string l in c.Labels) names = Math.Max(names, Wide(l, pt));
                left = t == "hbar" ? Math.Min(k.Width * .4, names + pt) : bare ? 0 : ticks + pt * .8;
                double right = pt * .8;
                if (ends) foreach (string n in c.Names) right = Math.Max(right, Wide(n, pt) + pt * 1.4);
                else if (t == "hbar" && bare) right = Wide(OfficeNumber.Show(high, fmt), pt) + pt;
                right = Math.Min(right, k.Width * .35);
                top = said + (key ? pt * 2.6 : bare && t != "hbar" ? pt * 1.8 : pt * .7);
                double foot = t == "hbar" ? bare ? 0 : pt * 2 : pt * 2;
                wide = k.Width - left - right;
                deep = k.Height - top - foot;
            }
            double gap = series > 1 && !stacked ? 60 : 45, lap = stacked ? 100 : -4, gap2, lap2;
            if (bar && wide > 20 && deep > 20)
            {
                double[] own = Fit(c, k, stacked, from, bare ? high : to, out gap2, out lap2);
                if (own != null) { left = own[0] * k.Width; top = own[1] * k.Height; wide = own[2] * k.Width; deep = own[3] * k.Height; gap = gap2; lap = lap2; if (bare) to = high; }
            }
            Func<double, double, string> share = delegate(double a, double all) { return Math.Max(0, Math.Min(1, a / all)).ToString("0.####", CultureInfo.InvariantCulture); };
            if (wide > 20 && deep > 20) sb.Append("<c:plotArea><c:layout><c:manualLayout><c:layoutTarget val=\"inner\"/><c:xMode val=\"edge\"/><c:yMode val=\"edge\"/><c:x val=\"").Append(share(left, k.Width)).Append("\"/><c:y val=\"").Append(share(top, k.Height)).Append("\"/><c:w val=\"").Append(share(wide, k.Width)).Append("\"/><c:h val=\"").Append(share(deep, k.Height)).Append("\"/></c:manualLayout></c:layout>");
            else sb.Append("<c:plotArea><c:layout/>");
            string group = stacked ? "stacked" : bar ? "clustered" : "standard";
            if (bar) sb.Append("<c:barChart><c:barDir val=\"").Append(t == "hbar" ? "bar" : "col").Append("\"/><c:grouping val=\"").Append(group).Append("\"/><c:varyColors val=\"0\"/>");
            else if (line) sb.Append("<c:lineChart><c:grouping val=\"standard\"/><c:varyColors val=\"0\"/>");
            else if (area) sb.Append("<c:areaChart><c:grouping val=\"standard\"/><c:varyColors val=\"0\"/>");
            else if (t == "pie") sb.Append("<c:pieChart><c:varyColors val=\"1\"/>");
            else if (t == "donut") sb.Append("<c:doughnutChart><c:varyColors val=\"1\"/>");
            else sb.Append("<c:scatterChart><c:scatterStyle val=\"lineMarker\"/><c:varyColors val=\"0\"/>");
            for (int i = 0; i < series; i++)
            {
                string color = colors[i], paint = string.Format(solid, color);
                sb.Append("<c:ser><c:idx val=\"").Append(i).Append("\"/><c:order val=\"").Append(i).Append("\"/>");
                if (src.NameRow >= 0) sb.Append("<c:tx><c:strRef><c:f>").Append(Esc(Ref(src, src.ValueCols[i], src.NameRow, src.NameRow))).Append("</c:f>").Append(StrCache(new[] { c.Names[i] })).Append("</c:strRef></c:tx>");
                else sb.Append("<c:tx><c:v>").Append(Esc(c.Names[i])).Append("</c:v></c:tx>");
                string dot = "<c:spPr>" + paint + "<a:ln><a:noFill/></a:ln></c:spPr>";
                if (c.Scatter) sb.Append("<c:spPr><a:ln w=\"19050\"><a:noFill/></a:ln></c:spPr><c:marker><c:symbol val=\"circle\"/><c:size val=\"7\"/>").Append(dot).Append("</c:marker>");
                else if (line)
                {
                    bool few = pts <= 8 && !ends;
                    sb.Append("<c:spPr><a:ln w=\"").Append(thick).Append("\" cap=\"rnd\">").Append(paint).Append("<a:round/></a:ln></c:spPr><c:marker>").Append(few ? "<c:symbol val=\"circle\"/><c:size val=\"6\"/>" + dot : "<c:symbol val=\"none\"/>").Append("</c:marker>");
                    for (int p = Math.Max(1, pts - c.Guess); p < pts - (ends ? 1 : 0); p++) sb.Append("<c:dPt><c:idx val=\"").Append(p).Append("\"/><c:marker><c:symbol val=\"none\"/></c:marker><c:bubble3D val=\"0\"/><c:spPr><a:ln w=\"" + thick + "\" cap=\"rnd\">").Append(paint).Append("<a:prstDash val=\"sysDash\"/><a:round/></a:ln></c:spPr></c:dPt>");
                    if (ends) sb.Append("<c:dPt><c:idx val=\"").Append(pts - 1).Append("\"/><c:marker><c:symbol val=\"circle\"/><c:size val=\"8\"/>").Append(dot).Append("</c:marker><c:bubble3D val=\"0\"/><c:spPr><a:ln w=\"" + thick + "\" cap=\"rnd\">").Append(paint).Append(c.Guess > 0 ? "<a:prstDash val=\"sysDash\"/>" : "").Append("<a:round/></a:ln></c:spPr></c:dPt>");
                }
                else if (!c.Round) sb.Append("<c:spPr>").Append(paint).Append("</c:spPr>");
                if (bar) sb.Append("<c:invertIfNegative val=\"0\"/>");
                if (bar && k.Paints != null && k.Paints.Count == series && k.Paints[i].Count == pts)
                {
                    for (int p = 0; p < pts; p++) if (k.Paints[i][p] != color) sb.Append("<c:dPt><c:idx val=\"").Append(p).Append("\"/><c:invertIfNegative val=\"0\"/><c:bubble3D val=\"0\"/><c:spPr>").Append(string.Format(solid, k.Paints[i][p])).Append("</c:spPr></c:dPt>");
                }
                else if (bar && series == 1 && c.Marked.Count > 0)
                    for (int p = 0; p < pts; p++) if (!c.Marked.Contains(p)) sb.Append("<c:dPt><c:idx val=\"").Append(p).Append("\"/><c:invertIfNegative val=\"0\"/><c:bubble3D val=\"0\"/><c:spPr>").Append(string.Format(solid, k.Calm ?? k.Axis)).Append("</c:spPr></c:dPt>");
                if (c.Round)
                {
                    string[] pal = SeriesColors(new OfficeChartSpec { Values = new List<double[]>(new double[Math.Max(1, pts)][]), Colors = c.Slices }, k.Accent, k.Extra);
                    for (int p = 0; p < pts; p++) sb.Append("<c:dPt><c:idx val=\"").Append(p).Append("\"/><c:bubble3D val=\"0\"/><c:spPr>").Append(string.Format(solid, pal[p % pal.Length])).Append("</c:spPr></c:dPt>");
                    if (t == "pie") sb.Append("<c:dLbls><c:numFmt formatCode=\"0%\" sourceLinked=\"0\"/><c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr>").Append(Text(k, strong, size, false)).Append("<c:dLblPos val=\"outEnd\"/>").Append(Show(false, false, true, true)).Append("<c:separator>\n</c:separator><c:showLeaderLines val=\"0\"/></c:dLbls>");
                    else sb.Append("<c:dLbls><c:numFmt formatCode=\"0%\" sourceLinked=\"0\"/><c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr>").Append(Text(k, "FFFFFF", size, true)).Append(Show(false, false, false, true)).Append("<c:showLeaderLines val=\"0\"/></c:dLbls>");
                }
                else if (ends) sb.Append("<c:dLbls><c:dLbl><c:idx val=\"").Append(pts - 1).Append("\"/><c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr>").Append(Text(k, color, size, true)).Append("<c:dLblPos val=\"r\"/>").Append(Show(series == 1 && c.Names[i].StartsWith("Series ", StringComparison.Ordinal), series > 1 || !c.Names[i].StartsWith("Series ", StringComparison.Ordinal), false, false)).Append("</c:dLbl>").Append(Show(false, false, false, false)).Append("</c:dLbls>");
                else if (bare) sb.Append("<c:dLbls><c:numFmt formatCode=\"").Append(Esc(labels)).Append("\" sourceLinked=\"0\"/><c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr>").Append(Text(k, strong, size, true)).Append("<c:dLblPos val=\"outEnd\"/>").Append(Show(true, false, false, false)).Append("</c:dLbls>");
                if (c.Scatter)
                {
                    int xc = src.XCols != null ? src.XCols[i] : -1;
                    double[] xs = c.Xs[i] ?? new double[0], ys = c.Values[i];
                    if (xc >= 0) sb.Append("<c:xVal><c:numRef><c:f>").Append(Esc(Ref(src, xc, src.FirstRow, src.FirstRow + Math.Max(0, xs.Length - 1)))).Append("</c:f>").Append(NumCache(xs, xs.Length, "General")).Append("</c:numRef></c:xVal>");
                    sb.Append("<c:yVal><c:numRef><c:f>").Append(Esc(Ref(src, src.ValueCols[i], src.FirstRow, src.FirstRow + Math.Max(0, ys.Length - 1)))).Append("</c:f>").Append(NumCache(ys, ys.Length, fmt)).Append("</c:numRef></c:yVal><c:smooth val=\"0\"/>");
                }
                else
                {
                    if (src.LabelCol >= 0) sb.Append("<c:cat><c:strRef><c:f>").Append(Esc(Ref(src, src.LabelCol, src.FirstRow, src.FirstRow + pts - 1))).Append("</c:f>").Append(StrCache(c.Labels.Count > pts ? c.Labels.GetRange(0, pts) : c.Labels)).Append("</c:strRef></c:cat>");
                    sb.Append("<c:val><c:numRef><c:f>").Append(Esc(Ref(src, src.ValueCols[i], src.FirstRow, src.FirstRow + pts - 1))).Append("</c:f>").Append(NumCache(c.Values[i], pts, fmt)).Append("</c:numRef></c:val>");
                    if (line) sb.Append("<c:smooth val=\"0\"/>");
                }
                sb.Append("</c:ser>");
            }
            if (bar) sb.Append("<c:gapWidth val=\"").Append((int)Math.Round(gap)).Append("\"/><c:overlap val=\"").Append((int)Math.Round(lap)).Append("\"/>");
            if (line) sb.Append("<c:marker val=\"1\"/>");
            if (t == "pie") sb.Append("<c:firstSliceAng val=\"0\"/></c:pieChart>");
            else if (t == "donut") sb.Append("<c:firstSliceAng val=\"0\"/><c:holeSize val=\"62\"/></c:doughnutChart>");
            else
            {
                sb.Append("<c:axId val=\"50010\"/><c:axId val=\"50020\"/>").Append(bar ? "</c:barChart>" : line ? "</c:lineChart>" : area ? "</c:areaChart>" : "</c:scatterChart>");
                if (c.Goals.Count > 0 && t != "hbar" && !c.Scatter)
                {
                    sb.Append("<c:lineChart><c:grouping val=\"standard\"/><c:varyColors val=\"0\"/>");
                    for (int g = 0; g < c.Goals.Count; g++)
                    {
                        string tone = string.Format(solid, k.Ink);
                        sb.Append("<c:ser><c:idx val=\"").Append(series + g).Append("\"/><c:order val=\"").Append(series + g).Append("\"/><c:tx><c:v>").Append(Esc(c.Goals[g].Value.Length > 0 ? c.Goals[g].Value : "Goal")).Append("</c:v></c:tx><c:spPr><a:ln w=\"15875\" cap=\"flat\">").Append(tone).Append("<a:prstDash val=\"dash\"/></a:ln></c:spPr><c:marker><c:symbol val=\"none\"/></c:marker>");
                        int free = 0;
                        double least = double.MaxValue;
                        for (int p = 0; p < pts && bar; p++) { double tall = double.MinValue; foreach (double[] v in c.Values) if (p < v.Length && !double.IsNaN(v[p])) tall = Math.Max(tall, v[p]); if (tall < least) { least = tall; free = p; } }
                        if (c.Goals[g].Value.Length > 0) sb.Append("<c:dLbls><c:dLbl><c:idx val=\"").Append(free).Append("\"/><c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr>").Append(Text(k, k.Ink, size, false)).Append("<c:dLblPos val=\"t\"/>").Append(Show(false, true, false, false)).Append("</c:dLbl>").Append(Show(false, false, false, false)).Append("</c:dLbls>");
                        sb.Append("<c:val><c:numLit><c:formatCode>General</c:formatCode><c:ptCount val=\"").Append(pts).Append("\"/>");
                        for (int p = 0; p < pts; p++) sb.Append("<c:pt idx=\"").Append(p).Append("\"><c:v>").Append(N(c.Goals[g].Key)).Append("</c:v></c:pt>");
                        sb.Append("</c:numLit></c:val><c:smooth val=\"0\"/></c:ser>");
                    }
                    sb.Append("<c:marker val=\"1\"/><c:axId val=\"50010\"/><c:axId val=\"50020\"/></c:lineChart>");
                }
                string grid = "<c:majorGridlines><c:spPr><a:ln w=\"9525\">" + string.Format(solid, k.Grid) + "</a:ln></c:spPr></c:majorGridlines>", axis = "<c:spPr><a:ln w=\"9525\">" + string.Format(solid, k.Axis) + "</a:ln></c:spPr>", none = "<c:spPr><a:ln><a:noFill/></a:ln></c:spPr>";
                const string Ticks = "<c:majorTickMark val=\"none\"/><c:minorTickMark val=\"none\"/><c:tickLblPos val=\"";
                if (c.Scatter)
                {
                    sb.Append("<c:valAx><c:axId val=\"50010\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"b\"/><c:numFmt formatCode=\"General\" sourceLinked=\"0\"/>" + Ticks + "low\"/>").Append(axis).Append("<c:crossAx val=\"50020\"/><c:crosses val=\"autoZero\"/><c:crossBetween val=\"midCat\"/></c:valAx>");
                    sb.Append("<c:valAx><c:axId val=\"50020\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"l\"/>").Append(grid).Append("<c:numFmt formatCode=\"").Append(Esc(rough)).Append("\" sourceLinked=\"0\"/>" + Ticks + "low\"/>").Append(none).Append("<c:crossAx val=\"50010\"/><c:crosses val=\"autoZero\"/><c:crossBetween val=\"midCat\"/></c:valAx>");
                }
                else
                {
                    bool flat = t == "hbar";
                    string ends2 = wide > 20 ? "<c:max val=\"" + N(Math.Round(to, 10)) + "\"/><c:min val=\"" + N(Math.Round(from, 10)) + "\"/>" : "";
                    sb.Append("<c:catAx><c:axId val=\"50010\"/><c:scaling><c:orientation val=\"").Append(flat ? "maxMin" : "minMax").Append("\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"").Append(flat ? "l" : "b").Append("\"/><c:numFmt formatCode=\"General\" sourceLinked=\"0\"/>" + Ticks + "low\"/>").Append(axis).Append(flat ? Text(k, strong, size, false) : "").Append("<c:crossAx val=\"50020\"/><c:crosses val=\"autoZero\"/><c:auto val=\"1\"/><c:lblAlgn val=\"ctr\"/><c:lblOffset val=\"100\"/><c:noMultiLvlLbl val=\"0\"/></c:catAx>");
                    sb.Append("<c:valAx><c:axId val=\"50020\"/><c:scaling><c:orientation val=\"minMax\"/>").Append(ends2).Append("</c:scaling><c:delete val=\"").Append(bare ? 1 : 0).Append("\"/><c:axPos val=\"").Append(flat ? "b" : "l").Append("\"/>").Append(bare ? "" : grid).Append("<c:numFmt formatCode=\"").Append(Esc(rough)).Append("\" sourceLinked=\"0\"/>" + Ticks + "nextTo\"/>").Append(none).Append("<c:crossAx val=\"50010\"/><c:crosses val=\"").Append(flat ? "max" : "autoZero").Append("\"/><c:crossBetween val=\"").Append(bar ? "between" : "midCat").Append("\"/>").Append(wide > 20 ? "<c:majorUnit val=\"" + N(Math.Round(step, 10)) + "\"/>" : "").Append("</c:valAx>");
                }
            }
            sb.Append("<c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr></c:plotArea>");
            string silent = "";
            for (int g = 0; g < c.Goals.Count; g++) silent += "<c:legendEntry><c:idx val=\"" + (series + g) + "\"/><c:delete val=\"1\"/></c:legendEntry>";
            if (key) sb.Append("<c:legend><c:legendPos val=\"").Append(c.Round ? "r" : "t").Append("\"/>").Append(silent).Append(wide > 20 ? "<c:layout><c:manualLayout><c:xMode val=\"edge\"/><c:yMode val=\"edge\"/><c:x val=\"" + share(Math.Max(0, left - pt * .4), k.Width) + "\"/><c:y val=\"" + share(said, k.Height) + "\"/></c:manualLayout></c:layout>" : "").Append("<c:overlay val=\"0\"/>").Append(Text(k, strong, size, false)).Append("</c:legend>");
            sb.Append("<c:plotVisOnly val=\"1\"/><c:dispBlanksAs val=\"gap\"/></c:chart><c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr>").Append(Text(k, k.Ink, size, false));
            if (external) sb.Append("<c:externalData r:id=\"rId1\"><c:autoUpdate val=\"0\"/></c:externalData>");
            return sb.Append("</c:chartSpace>").ToString();
        }

        public static string ChartRels(string workbookTarget)
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/package\" Target=\"" + workbookTarget + "\"/></Relationships>";
        }

        public const string ChartType = "application/vnd.openxmlformats-officedocument.drawingml.chart+xml";
        public const string ChartRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/chart";
        public const string XlsxType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    }

    static class ChartEdit
    {
        const string C = OfficePackage.C, A = OfficePackage.A;

        static XmlElement Plot(XmlDocument d)
        {
            XmlElement area = OfficeXml.Path(d.DocumentElement, C, "chart", "plotArea");
            if (area == null) return null;
            foreach (XmlNode n in area.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e != null && e.NamespaceURI == C && e.LocalName.EndsWith("Chart", StringComparison.Ordinal) && OfficeXml.Children(e, C, "ser").Count > 0) return e;
            }
            return null;
        }

        static string Kind(XmlElement plot)
        {
            string k = plot.LocalName.Substring(0, plot.LocalName.Length - 5);
            if (k == "bar")
            {
                XmlElement dir = OfficeXml.Child(plot, C, "barDir");
                XmlElement grp = OfficeXml.Child(plot, C, "grouping");
                string g = grp != null ? grp.GetAttribute("val") : "";
                k = dir != null && dir.GetAttribute("val") == "bar" ? "horizontal bar" : "column";
                if (g == "stacked" || g == "percentStacked") k = "stacked " + k;
            }
            else if (k == "doughnut") k = "donut";
            return k;
        }

        static List<string> Cache(XmlElement holder)
        {
            List<string> l = new List<string>();
            if (holder == null) return l;
            XmlElement cache = null;
            foreach (string name in new[] { "strCache", "numCache" })
            {
                List<XmlElement> found = OfficeXml.All(holder, C, name);
                if (found.Count > 0) { cache = found[0]; break; }
            }
            if (cache == null)
            {
                List<XmlElement> lit = OfficeXml.All(holder, C, "v");
                foreach (XmlElement v in lit) l.Add(v.InnerText);
                return l;
            }
            XmlElement count = OfficeXml.Child(cache, C, "ptCount");
            int n = 0;
            if (count != null) int.TryParse(count.GetAttribute("val"), out n);
            for (int i = 0; i < n && i < 10000; i++) l.Add("");
            foreach (XmlElement pt in OfficeXml.Children(cache, C, "pt"))
            {
                int idx;
                if (!int.TryParse(pt.GetAttribute("idx"), out idx) || idx < 0 || idx > 10000) continue;
                while (l.Count <= idx) l.Add("");
                XmlElement v = OfficeXml.Child(pt, C, "v");
                l[idx] = v != null ? v.InnerText : "";
            }
            return l;
        }

        public static string Title(XmlDocument d)
        {
            XmlElement t = OfficeXml.Path(d.DocumentElement, C, "chart", "title");
            if (t == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (XmlElement a in OfficeXml.All(t, A, "t")) sb.Append(a.InnerText);
            if (sb.Length == 0) foreach (XmlElement v in OfficeXml.All(t, C, "v")) sb.Append(v.InnerText);
            return sb.ToString();
        }

        public static string Describe(OfficePackage pkg, string part)
        {
            XmlDocument d;
            try { d = pkg.Xml(part); } catch (OfficeException) { return "chart"; }
            XmlElement plot = Plot(d);
            if (plot == null) return "chart";
            StringBuilder sb = new StringBuilder();
            sb.Append(Kind(plot)).Append(" chart");
            string title = Title(d);
            if (title.Length > 0) sb.Append(" \"").Append(OfficeXml.Short(title, 60)).Append('"');
            List<XmlElement> sers = OfficeXml.Children(plot, C, "ser");
            bool scatter = plot.LocalName == "scatterChart" || plot.LocalName == "bubbleChart";
            List<string> cats = Cache(OfficeXml.Child(sers[0], C, scatter ? "xVal" : "cat"));
            if (cats.Count > 0) sb.Append(scatter ? "; x " : "; labels ").Append(OfficeXml.Short(string.Join(", ", cats.ToArray()), 160));
            foreach (XmlElement s in sers)
            {
                List<string> name = Cache(OfficeXml.Child(s, C, "tx"));
                List<string> vals = Cache(OfficeXml.Child(s, C, scatter ? "yVal" : "val")).ConvertAll<string>(delegate(string x) { double q; return double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out q) ? q.ToString("0.####", CultureInfo.InvariantCulture) : x; });
                sb.Append("; ").Append(name.Count > 0 && name[0].Length > 0 ? name[0] : "series").Append(": ").Append(OfficeXml.Short(string.Join(", ", vals.ToArray()), 160));
            }
            return sb.ToString();
        }

        public static string Update(OfficePackage pkg, string part, Dictionary<string, object> e)
        {
            XmlDocument d = pkg.Xml(part);
            XmlElement plot = Plot(d);
            if (plot == null) throw new OfficeException("this chart has no data series to change");
            bool scatter = plot.LocalName == "scatterChart" || plot.LocalName == "bubbleChart";
            Dictionary<string, object> args = new Dictionary<string, object>(e);
            args["type"] = scatter ? "scatter" : "bar";
            string problem = null;
            OfficeChartSpec spec = OfficeArgs.Has(e, "series") || OfficeArgs.Has(e, "values") ? OfficeChartSpec.From(args, out problem) : null;
            List<string> said = new List<string>();
            if (spec != null)
            {
                if (plot.LocalName == "pieChart" || plot.LocalName == "doughnutChart" || plot.LocalName == "pie3DChart" || plot.LocalName == "ofPieChart") spec.Type = "pie";
                List<XmlElement> sers = OfficeXml.Children(plot, C, "ser");
                OfficeChart.Source src = OfficeChart.Embedded(spec);
                int count = spec.Values.Count, pts = spec.Points;
                int nextIdx = 0;
                foreach (XmlElement ser in OfficeXml.All(d, C, "ser"))
                {
                    int v;
                    XmlElement idx = OfficeXml.Child(ser, C, "idx");
                    if (idx != null && int.TryParse(idx.GetAttribute("val"), out v)) nextIdx = Math.Max(nextIdx, v + 1);
                }
                XmlElement last = sers[sers.Count - 1];
                for (int i = 0; i < count; i++)
                {
                    XmlElement ser;
                    if (i < sers.Count) ser = sers[i];
                    else
                    {
                        ser = (XmlElement)last.CloneNode(true);
                        foreach (string drop in new[] { "spPr", "dPt", "dLbls", "trendline", "errBars" })
                            foreach (XmlElement x in OfficeXml.Children(ser, C, drop)) ser.RemoveChild(x);
                        Val(ser, "idx", nextIdx);
                        Val(ser, "order", nextIdx);
                        nextIdx++;
                        plot.InsertAfter(ser, last);
                        last = ser;
                    }
                    string name = spec.Names[i];
                    if (!Named(e, i))
                    {
                        List<string> old = Cache(OfficeXml.Child(ser, C, "tx"));
                        if (old.Count > 0 && old[0].Length > 0) name = spec.Names[i] = old[0];
                    }
                    Text(d, ser, src, i, name);
                    if (scatter)
                    {
                        double[] xs = spec.Xs[i] ?? new double[0];
                        Numbers(d, ser, "xVal", Ref(src, src.XCols[i], src.FirstRow, src.FirstRow + Math.Max(0, xs.Length - 1)), xs, xs.Length);
                        Numbers(d, ser, "yVal", Ref(src, src.ValueCols[i], src.FirstRow, src.FirstRow + Math.Max(0, spec.Values[i].Length - 1)), spec.Values[i], spec.Values[i].Length);
                    }
                    else
                    {
                        Labels(d, ser, Ref(src, src.LabelCol, src.FirstRow, src.FirstRow + pts - 1), spec.Labels.Count > pts ? spec.Labels.GetRange(0, pts) : spec.Labels);
                        Numbers(d, ser, "val", Ref(src, src.ValueCols[i], src.FirstRow, src.FirstRow + pts - 1), spec.Values[i], pts);
                    }
                }
                for (int i = count; i < sers.Count; i++) plot.RemoveChild(sers[i]);
                foreach (OfficePackage.Rel r in pkg.Rels(part))
                    if (!r.External && r.Type.EndsWith("/package", StringComparison.Ordinal) && pkg.Has(r.Part)) pkg.Put(r.Part, spec.Workbook());
                said.Add(count + (count == 1 ? " series" : " series") + " with " + pts + (pts == 1 ? " point" : " points"));
            }
            else if (OfficeArgs.Has(e, "series") || OfficeArgs.Has(e, "values")) throw new OfficeException("chart_data: " + problem);
            else if (!OfficeArgs.Has(e, "title")) throw new OfficeException("chart_data needs series (or values) and labels, or a title");
            string title = OfficeArgs.Str(e, "title");
            if (title != null)
            {
                SetTitle(d, title);
                said.Add("title set");
            }
            pkg.Touch(part);
            return string.Join(", ", said.ToArray());
        }

        static bool Named(Dictionary<string, object> e, int i)
        {
            List<object> series = OfficeArgs.List(e, "series");
            if (series == null || i >= series.Count) return false;
            return OfficeArgs.Has(series[i] as Dictionary<string, object>, "name");
        }

        static string Ref(OfficeChart.Source s, int col, int r0, int r1)
        {
            return "Sheet1!$" + OfficeChart.Col(col) + "$" + (r0 + 1) + (r1 > r0 ? ":$" + OfficeChart.Col(col) + "$" + (r1 + 1) : "");
        }

        static void Val(XmlElement ser, string local, int v)
        {
            XmlElement e = OfficeXml.Child(ser, C, local);
            if (e != null) e.SetAttribute("val", v.ToString(CultureInfo.InvariantCulture));
        }

        static XmlElement Slot(XmlDocument d, XmlElement ser, string local, string[] after)
        {
            XmlElement e = OfficeXml.Child(ser, C, local);
            if (e != null) { e.RemoveAll(); return e; }
            e = d.CreateElement("c", local, C);
            XmlNode refNode = null;
            foreach (XmlNode n in ser.ChildNodes)
            {
                XmlElement x = n as XmlElement;
                if (x != null && Array.IndexOf(after, x.LocalName) >= 0) refNode = x;
            }
            if (refNode != null) ser.InsertAfter(e, refNode); else ser.PrependChild(e);
            return e;
        }

        static readonly string[] Head = { "idx", "order" };
        static readonly string[] BeforeCat = { "idx", "order", "tx", "spPr", "invertIfNegative", "pictureOptions", "marker", "dPt", "dLbls", "trendline", "errBars", "explosion" };

        static void Text(XmlDocument d, XmlElement ser, OfficeChart.Source src, int i, string name)
        {
            XmlElement tx = Slot(d, ser, "tx", Head);
            XmlElement sr = d.CreateElement("c", "strRef", C);
            XmlElement f = d.CreateElement("c", "f", C);
            f.InnerText = "Sheet1!$" + OfficeChart.Col(src.ValueCols[i]) + "$1";
            sr.AppendChild(f);
            sr.AppendChild(StrCache(d, new List<string> { name }));
            tx.AppendChild(sr);
        }

        static XmlElement StrCache(XmlDocument d, List<string> vals)
        {
            XmlElement cache = d.CreateElement("c", "strCache", C);
            XmlElement cnt = d.CreateElement("c", "ptCount", C);
            cnt.SetAttribute("val", vals.Count.ToString(CultureInfo.InvariantCulture));
            cache.AppendChild(cnt);
            for (int k = 0; k < vals.Count; k++)
            {
                XmlElement pt = d.CreateElement("c", "pt", C);
                pt.SetAttribute("idx", k.ToString(CultureInfo.InvariantCulture));
                XmlElement v = d.CreateElement("c", "v", C);
                v.InnerText = vals[k] ?? "";
                pt.AppendChild(v);
                cache.AppendChild(pt);
            }
            return cache;
        }

        static void Labels(XmlDocument d, XmlElement ser, string reference, List<string> labels)
        {
            XmlElement cat = OfficeXml.Child(ser, C, "cat");
            if (cat == null)
            {
                cat = d.CreateElement("c", "cat", C);
                XmlElement val = OfficeXml.Child(ser, C, "val");
                if (val != null) ser.InsertBefore(cat, val); else ser.AppendChild(cat);
            }
            cat.RemoveAll();
            XmlElement sr = d.CreateElement("c", "strRef", C);
            XmlElement f = d.CreateElement("c", "f", C);
            f.InnerText = reference;
            sr.AppendChild(f);
            sr.AppendChild(StrCache(d, labels));
            cat.AppendChild(sr);
        }

        static void Numbers(XmlDocument d, XmlElement ser, string local, string reference, double[] vals, int count)
        {
            XmlElement holder = OfficeXml.Child(ser, C, local);
            string fmt = "General";
            if (holder != null)
            {
                List<XmlElement> fc = OfficeXml.All(holder, C, "formatCode");
                if (fc.Count > 0 && fc[0].InnerText.Length > 0) fmt = fc[0].InnerText;
                holder.RemoveAll();
            }
            else
            {
                holder = d.CreateElement("c", local, C);
                XmlNode refNode = null;
                foreach (XmlNode n in ser.ChildNodes)
                {
                    XmlElement x = n as XmlElement;
                    if (x != null && (Array.IndexOf(BeforeCat, x.LocalName) >= 0 || x.LocalName == "cat" || x.LocalName == "xVal")) refNode = x;
                }
                if (refNode != null) ser.InsertAfter(holder, refNode); else ser.AppendChild(holder);
            }
            XmlElement nr = d.CreateElement("c", "numRef", C);
            XmlElement f = d.CreateElement("c", "f", C);
            f.InnerText = reference;
            nr.AppendChild(f);
            XmlElement cache = d.CreateElement("c", "numCache", C);
            XmlElement fc2 = d.CreateElement("c", "formatCode", C);
            fc2.InnerText = fmt;
            cache.AppendChild(fc2);
            XmlElement cnt = d.CreateElement("c", "ptCount", C);
            cnt.SetAttribute("val", count.ToString(CultureInfo.InvariantCulture));
            cache.AppendChild(cnt);
            for (int k = 0; k < count && k < vals.Length; k++)
            {
                if (double.IsNaN(vals[k])) continue;
                XmlElement pt = d.CreateElement("c", "pt", C);
                pt.SetAttribute("idx", k.ToString(CultureInfo.InvariantCulture));
                XmlElement v = d.CreateElement("c", "v", C);
                v.InnerText = vals[k].ToString("R", CultureInfo.InvariantCulture);
                pt.AppendChild(v);
                cache.AppendChild(pt);
            }
            nr.AppendChild(cache);
            holder.AppendChild(nr);
        }

        static void SetTitle(XmlDocument d, string title)
        {
            XmlElement chart = OfficeXml.Child(d.DocumentElement, C, "chart");
            XmlElement t = OfficeXml.Child(chart, C, "title");
            XmlElement auto = OfficeXml.Child(chart, C, "autoTitleDeleted");
            if (title.Length == 0)
            {
                if (t != null) chart.RemoveChild(t);
                if (auto != null) auto.SetAttribute("val", "1");
                return;
            }
            List<XmlElement> ts = t != null ? OfficeXml.All(t, A, "t") : new List<XmlElement>();
            if (ts.Count > 0)
            {
                ts[0].InnerText = title;
                for (int i = 1; i < ts.Count; i++) ts[i].InnerText = "";
                return;
            }
            if (t != null) chart.RemoveChild(t);
            t = d.CreateElement("c", "title", C);
            XmlElement tx = d.CreateElement("c", "tx", C);
            XmlElement rich = d.CreateElement("c", "rich", C);
            rich.AppendChild(d.CreateElement("a", "bodyPr", A));
            rich.AppendChild(d.CreateElement("a", "lstStyle", A));
            XmlElement p = d.CreateElement("a", "p", A);
            XmlElement r = d.CreateElement("a", "r", A);
            XmlElement at = d.CreateElement("a", "t", A);
            at.InnerText = title;
            r.AppendChild(at);
            p.AppendChild(r);
            rich.AppendChild(p);
            tx.AppendChild(rich);
            t.AppendChild(tx);
            XmlElement ov = d.CreateElement("c", "overlay", C);
            ov.SetAttribute("val", "0");
            t.AppendChild(ov);
            chart.PrependChild(t);
            if (auto != null) auto.SetAttribute("val", "0");
        }
    }
}
