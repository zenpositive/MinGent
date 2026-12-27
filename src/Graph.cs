using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class GraphSeries
    {
        public string Name = "";
        public double[] X, Y = new double[0], Size, Low, High;
        public string[] Points;
        public Color Color = Color.Empty;
        public Workspace.Fit Trend;

        public double At(int i) { return i >= 0 && i < Y.Length ? Y[i] : double.NaN; }
        public bool Ranged(int i) { return Low != null && High != null && i >= 0 && i < Low.Length && i < High.Length && !double.IsNaN(Low[i]) && !double.IsNaN(High[i]); }
    }

    sealed class GraphRule
    {
        public string Name = "", At = "";
        public double Value = double.NaN;
    }

    sealed class GraphBand { public string From = "", To = "", Name = ""; }

    sealed class GraphNote { public string At = "", Series = "", Text = ""; }

    sealed class Graph
    {
        public const string Asked = "bar, column, row, stacked, share, line, area, scatter, histogram, box, dots, slope, heat, waterfall, pie, donut";
        public const int MostSeries = 24, MostPoints = 20000;

        public string Kind = "bar", Title = "", Note = "", Source = "", Unit = "", XUnit = "", XName = "", YName = "", Language = "", Sort = "", Forecast = "", Format = "", Font = "", Accent = "", Ground = "";
        public List<string> Labels = new List<string>(), Mark = new List<string>();
        public List<GraphSeries> Series = new List<GraphSeries>();
        public List<GraphRule> Rules = new List<GraphRule>();
        public List<GraphBand> Bands = new List<GraphBand>();
        public List<GraphNote> Notes = new List<GraphNote>();
        public List<Color> Slices = new List<Color>();
        public bool Split, Log, Dark, Free;
        public int Values, Bins, Decimals = -1, Trend;
        public double From = double.NaN, To = double.NaN;
        public List<string> Found = new List<string>();

        public int Count
        {
            get
            {
                int n = 0;
                foreach (GraphSeries s in Series) n = Math.Max(n, s.Y.Length);
                return n;
            }
        }

        public bool Xy { get { return Series.Count > 0 && Series[0].X != null; } }

        static readonly Dictionary<string, string> Kinds = Map(
            "bar=bar|bars|grouped|grouped_bar|clustered|bar_chart|barchart|graph|chart",
            "column=column|columns|vertical|vertical_bar",
            "row=row|rows|hbar|barh|horizontal|horizontal_bar|horizontalbar|ranking|lollipop",
            "stacked=stacked|stack|stacked_bar|stackedbar|stacked_column|bar_stacked",
            "share=share|shares|percent|percentage|100|100%|stacked100|stacked_100|normalized|100%_stacked|percent_stacked",
            "line=line|lines|trend|timeseries|time_series|spline|curve|step|multiline|sparkline",
            "area=area|areas|stacked_area|filled",
            "scatter=scatter|points|xy|scatterplot|scatter_plot|bubble|point",
            "histogram=histogram|hist|distribution|frequency",
            "box=box|boxplot|box_plot|violin|strip|spread|jitter",
            "dots=dots|dot|dumbbell|range|gap|dotplot|dot_plot|before_after|interval",
            "slope=slope|slopegraph|slopechart|slope_chart",
            "heat=heat|heatmap|heat_map|matrix|calendar|correlation",
            "waterfall=waterfall|bridge|cascade",
            "pie=pie|pie_chart",
            "donut=donut|doughnut|ring");

        static Dictionary<string, string> Map(params string[] rows)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string r in rows)
            {
                int eq = r.IndexOf('=');
                foreach (string s in r.Substring(eq + 1).Split('|')) d[s] = r.Substring(0, eq);
            }
            return d;
        }

        public static string KindOf(string said)
        {
            string k;
            said = Regex.Replace((said ?? "").Trim(), @"[\s\-]+", "_");
            if (said.EndsWith("_chart", StringComparison.OrdinalIgnoreCase) || said.EndsWith("_plot", StringComparison.OrdinalIgnoreCase)) { if (Kinds.TryGetValue(said, out k)) return k; said = said.Substring(0, said.LastIndexOf('_')); }
            return Kinds.TryGetValue(said, out k) ? k : null;
        }

        public static Graph Parse(string json, out string problem)
        {
            problem = null;
            if (string.IsNullOrEmpty(json) || json.Trim().Length == 0) { problem = "the chart is empty"; return null; }
            if (json.Length > 2000000) { problem = "the chart is too long"; return null; }
            Dictionary<string, object> d = Json.TryParse(json.Trim()) as Dictionary<string, object>;
            if (d == null) { problem = "the chart is not valid JSON"; return null; }
            return Make(d, out problem);
        }

        static object First(Dictionary<string, object> d, params string[] names)
        {
            foreach (string n in names)
            {
                object o;
                if (d.TryGetValue(n, out o) && o != null) return o;
            }
            return null;
        }

        static string Text(object o, int most)
        {
            if (o == null || o is List<object> || o is Dictionary<string, object>) return "";
            string s = o is double ? ((double)o).ToString("0.######", CultureInfo.InvariantCulture) : Convert.ToString(o, CultureInfo.InvariantCulture);
            StringBuilder sb = new StringBuilder();
            foreach (char c in s) sb.Append(char.IsControl(c) ? ' ' : c);
            s = Regex.Replace(sb.ToString(), " {2,}", " ").Trim();
            return s.Length > most ? s.Substring(0, most - 1).TrimEnd() + "\u2026" : s;
        }

        static string Text(Dictionary<string, object> d, int most, params string[] names) { return Text(First(d, names), most); }

        static List<object> Many(object o)
        {
            if (o == null) return new List<object>();
            List<object> l = o as List<object>;
            return l ?? new List<object> { o };
        }

        static bool Yes(object o) { return o is bool ? (bool)o : o is double ? (double)o != 0 : o is string && ((string)o).Trim().ToLowerInvariant() == "true"; }

        public static double Number(object o)
        {
            if (o is double) return (double)o;
            if (o is int) return (int)o;
            if (o is long) return (long)o;
            string s = o as string;
            if (s == null) return double.NaN;
            s = Regex.Replace(s, @"[^\d.,eE+\-\u2212]", "").Replace('\u2212', '-');
            if (s.IndexOf(',') >= 0 && s.IndexOf('.') >= 0) s = s.LastIndexOf(',') > s.LastIndexOf('.') ? s.Replace(".", "").Replace(',', '.') : s.Replace(",", "");
            else if (Regex.IsMatch(s, @"^-?\d{1,3}(,\d{3})+$")) s = s.Replace(",", "");
            else s = s.Replace(',', '.');
            double v;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsInfinity(v) ? v : double.NaN;
        }

        static double[] Numbers(object o, List<string> names)
        {
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d != null)
            {
                double[] r = new double[d.Count];
                int k = 0;
                foreach (KeyValuePair<string, object> p in d) { if (names != null) names.Add(Text(p.Key, 80)); r[k++] = Number(p.Value); }
                return r;
            }
            List<object> l = o as List<object>;
            if (l == null) return o == null ? null : new[] { Number(o) };
            double[] v = new double[l.Count];
            for (int i = 0; i < v.Length; i++)
            {
                List<object> pair = l[i] as List<object>;
                Dictionary<string, object> one = l[i] as Dictionary<string, object>;
                if (pair != null && pair.Count >= 2) { if (names != null) names.Add(Text(pair[0], 80)); v[i] = Number(pair[pair.Count - 1]); }
                else if (one != null)
                {
                    if (names != null) names.Add(Text(First(one, "label", "name", "x", "category", "date"), 80));
                    v[i] = Number(First(one, "value", "y", "count", "total", "v"));
                }
                else v[i] = Number(l[i]);
            }
            return v;
        }

        static Color Shade(object o) { return o is string ? Workspace.ChartColors.Parse((string)o) : Color.Empty; }

        public static Graph Make(Dictionary<string, object> d, out string problem)
        {
            problem = null;
            Dictionary<string, object> inner = First(d, "data") as Dictionary<string, object>;
            if (inner != null && (inner.ContainsKey("datasets") || inner.ContainsKey("labels") || inner.ContainsKey("series")))
            {
                Dictionary<string, object> flat = new Dictionary<string, object>(d);
                flat.Remove("data");
                foreach (KeyValuePair<string, object> p in inner) if (!flat.ContainsKey(p.Key)) flat[p.Key] = p.Value;
                d = flat;
            }
            Graph g = new Graph();
            string said = Text(d, 40, "type", "kind", "chart_type", "chart");
            string kind = KindOf(said.Length == 0 ? "bar" : said);
            if (kind == null) { problem = "\"" + said + "\" is not a chart type. Use one of: " + Asked; return null; }
            g.Kind = kind;
            object title = First(d, "title", "headline");
            if (title is Dictionary<string, object>) title = First((Dictionary<string, object>)title, "text");
            g.Title = Text(title, 240);
            g.Note = Text(d, 300, "note", "subtitle", "description", "caption");
            g.Source = Text(d, 200, "source", "credit");
            g.Unit = Text(d, 24, "unit", "units", "y_unit");
            object asked = First(d, "unit", "units", "y_unit");
            if (g.Unit.Length > 0 && asked is string && ((string)asked).Trim() == g.Unit) g.Unit = (((string)asked)[0] == ' ' ? " " : "") + g.Unit + (((string)asked)[0] != ' ' && ((string)asked).EndsWith(" ", StringComparison.Ordinal) ? " " : "");
            g.XUnit = Text(d, 24, "x_unit");
            g.XName = Text(d, 80, "x_title", "x_label", "xlabel", "x_name", "x_axis");
            g.YName = Text(d, 80, "y_title", "y_label", "ylabel", "y_name", "y_axis");
            g.Language = Text(d, 12, "language", "lang", "locale");
            g.Format = Text(d, 40, "format");
            g.Font = Text(d, 60, "font", "typeface", "font_family");
            g.Accent = Text(d, 40, "accent");
            g.Ground = Text(d, 40, "ground", "background");
            g.Dark = Yes(First(d, "dark"));
            string sort = Text(d, 20, "sort", "order", "sorted").ToLowerInvariant();
            g.Sort = sort == "true" || sort.StartsWith("d", StringComparison.Ordinal) || sort == "-y" || sort == "largest" ? "down" : sort.StartsWith("a", StringComparison.Ordinal) || sort == "up" || sort == "y" ? "up" : "";
            object forecast = First(d, "forecast", "forecast_from", "projection_from");
            Dictionary<string, object> plan = forecast as Dictionary<string, object>;
            if (plan != null) forecast = First(plan, "steps", "periods", "count", "from", "at");
            int ahead = forecast is double && (double)forecast >= 1 && (double)forecast <= 200 ? (int)(double)forecast : 0;
            g.Forecast = ahead > 0 || forecast is List<object> || forecast is bool ? "" : Text(forecast, 80);
            g.Split = Yes(First(d, "split", "small_multiples", "facet", "facets", "panels"));
            g.Free = Yes(First(d, "own_scales", "free_scales"));
            g.Log = Yes(First(d, "log", "log_scale", "logarithmic"));
            object fit = First(d, "trend", "trendline", "trend_line", "regression");
            g.Trend = fit is double ? Math.Max(0, Math.Min(4, (int)(double)fit)) : Yes(fit) || fit is string && ((string)fit).Trim().ToLowerInvariant() == "linear" ? 1 : 0;
            object shown = First(d, "values_shown", "show_values", "show", "value_labels", "data_labels");
            g.Values = shown == null ? 0 : Yes(shown) ? 1 : -1;
            double bins = Number(First(d, "bins")), places = Number(First(d, "decimals"));
            if (bins >= 1 && bins <= 200) g.Bins = (int)bins;
            if (places >= 0 && places <= 6) g.Decimals = (int)places;
            g.From = Number(First(d, "from", "min", "y_min"));
            g.To = Number(First(d, "to", "max", "y_max"));
            foreach (object c in Many(First(d, "colors", "colours"))) g.Slices.Add(Shade(c));

            object labels = First(d, "labels", "categories", "x");
            foreach (object l in Many(labels)) if (!(labels is string)) g.Labels.Add(Text(l, 120));
            List<object> series = First(d, "series", "datasets", "lines_data") as List<object>;
            List<object> rows = First(d, "rows", "records", "data") as List<object>;
            string xKey = labels as string;
            if (series == null && rows != null && rows.Count > 0 && rows[0] is Dictionary<string, object> && !(((Dictionary<string, object>)rows[0]).ContainsKey("value") && ((Dictionary<string, object>)rows[0]).ContainsKey("label")))
            {
                Dictionary<string, object> head = (Dictionary<string, object>)rows[0];
                List<string> ys = new List<string>();
                foreach (object y in Many(First(d, "y", "values"))) if (y is string && head.ContainsKey((string)y)) ys.Add((string)y);
                if (xKey == null || !head.ContainsKey(xKey)) foreach (KeyValuePair<string, object> p in head) if (xKey == null || !head.ContainsKey(xKey)) xKey = p.Key;
                if (ys.Count == 0) foreach (KeyValuePair<string, object> p in head) if (p.Key != xKey && !double.IsNaN(Number(p.Value))) ys.Add(p.Key);
                bool xy = g.Kind == "scatter";
                List<double> xs = new List<double>();
                foreach (object r in rows) { Dictionary<string, object> one = r as Dictionary<string, object>; object v = null; if (one != null) one.TryGetValue(xKey, out v); if (xy) xs.Add(Number(v)); else g.Labels.Add(Text(v, 120)); }
                foreach (string y in ys)
                {
                    GraphSeries s = new GraphSeries { Name = y, Y = new double[rows.Count] };
                    for (int i = 0; i < rows.Count; i++) { object v = null; Dictionary<string, object> one = rows[i] as Dictionary<string, object>; if (one != null) one.TryGetValue(y, out v); s.Y[i] = Number(v); }
                    if (xy) s.X = xs.ToArray();
                    g.Series.Add(s);
                }
            }
            else if (series != null)
            {
                foreach (object o in series)
                {
                    Dictionary<string, object> sd = o as Dictionary<string, object>;
                    GraphSeries s = new GraphSeries();
                    List<string> names = new List<string>();
                    if (sd == null) { if (!(o is List<object>)) { problem = "each series needs a name and values, like {\"name\": \"2026\", \"values\": [1, 2, 3]}"; return null; } s.Y = Numbers(o, names); }
                    else
                    {
                        s.Name = Text(sd, 80, "name", "label", "title");
                        object v = First(sd, "values", "y", "data"), x = First(sd, "x");
                        List<object> pairs = v as List<object>;
                        if (x == null && pairs != null && pairs.Count > 0 && (g.Kind == "scatter" || g.Kind == "line") && Paired(pairs[0]))
                        {
                            s.X = new double[pairs.Count];
                            s.Y = new double[pairs.Count];
                            for (int i = 0; i < pairs.Count; i++) { object a, b; Pair(pairs[i], out a, out b); s.X[i] = Number(a); s.Y[i] = Number(b); if (g.Kind == "line") names.Add(Text(a, 120)); }
                            if (g.Kind == "line" && g.Labels.Count == 0 && Array.Exists(s.X, double.IsNaN)) { g.Labels.AddRange(names); s.X = null; }
                        }
                        else
                        {
                            s.Y = Numbers(v, names) ?? new double[0];
                            if (x is List<object>) { s.X = Numbers(x, null); if (g.Kind != "scatter" && Array.Exists(s.X, double.IsNaN)) { if (g.Labels.Count == 0) foreach (object l in (List<object>)x) g.Labels.Add(Text(l, 120)); s.X = null; } }
                        }
                        s.Color = Shade(First(sd, "color", "colour", "backgroundColor", "borderColor"));
                        s.Low = Numbers(First(sd, "low", "lower", "lows") as List<object>, null);
                        s.High = Numbers(First(sd, "high", "upper", "highs") as List<object>, null);
                        object off = First(sd, "error", "errors", "margin", "plus_minus");
                        if (s.Low == null && s.High == null && off != null)
                        {
                            double[] e = off is List<object> ? Numbers(off, null) : null;
                            double one = e == null ? Number(off) : double.NaN;
                            s.Low = new double[s.Y.Length];
                            s.High = new double[s.Y.Length];
                            for (int i = 0; i < s.Y.Length; i++) { double by = e == null ? one : i < e.Length ? e[i] : double.NaN; s.Low[i] = s.Y[i] - by; s.High[i] = s.Y[i] + by; }
                        }
                        if (sd.ContainsKey("sizes") || sd.ContainsKey("size")) s.Size = Numbers(First(sd, "sizes", "size"), null);
                        List<object> named = First(sd, "points", "point_names", "names") as List<object>;
                        if (named != null) { s.Points = new string[named.Count]; for (int i = 0; i < named.Count; i++) s.Points[i] = Text(named[i], 60); }
                    }
                    if (g.Labels.Count == 0 && names.Count > 0 && s.X == null) g.Labels.AddRange(names);
                    g.Series.Add(s);
                }
            }
            else
            {
                List<string> names = new List<string>();
                object v = First(d, "values", "y", "data", "rows");
                GraphSeries s = new GraphSeries { Name = Text(d, 80, "name") };
                s.Y = v == null || v is string ? null : Numbers(v, names);
                if (s.Y == null) { problem = "the chart has no values: give labels and series, like {\"labels\": [\"Jan\", \"Feb\"], \"series\": [{\"name\": \"Online\", \"values\": [120, 150]}]}"; return null; }
                if (g.Kind == "scatter") { List<object> xs = First(d, "x") as List<object>; if (xs != null) { s.X = Numbers(xs, null); g.Labels.Clear(); } }
                if (g.Labels.Count == 0) g.Labels.AddRange(names);
                g.Series.Add(s);
            }
            if (g.Series.Count == 0 || g.Count == 0) { problem = "the chart has no values"; return null; }
            if (g.Series.Count > MostSeries) { problem = g.Series.Count + " series are too many for one chart (" + MostSeries + " at most)"; return null; }
            if (g.Count > MostPoints) { problem = "the chart has too many points: add them up first"; return null; }
            bool any = false;
            foreach (GraphSeries s in g.Series) foreach (double y in s.Y) if (!double.IsNaN(y)) any = true;
            if (!any) { problem = "none of the values is a number"; return null; }
            if (g.Kind == "scatter" && !g.Xy)
            {
                double[] x = g.Labels.ConvertAll(delegate(string l) { return Number(l); }).ToArray();
                if (x.Length == 0 || Array.Exists(x, double.IsNaN)) { x = new double[g.Count]; for (int i = 0; i < x.Length; i++) x[i] = i + 1; }
                foreach (GraphSeries s in g.Series) s.X = x;
                g.Labels.Clear();
            }
            foreach (object m in Many(First(d, "highlight", "mark", "emphasis", "emphasize"))) g.Mark.Add(m is double && (double)m == Math.Floor((double)m) && (double)m >= 0 && (double)m < g.Labels.Count && !g.Labels.Contains(Text(m, 80)) ? g.Labels[(int)(double)m] : Text(m, 80));
            foreach (object r in Many(First(d, "rules", "reference_lines", "reference", "target", "targets", "goal", "lines")))
            {
                Dictionary<string, object> rd = r as Dictionary<string, object>;
                GraphRule rule = new GraphRule();
                if (rd == null) { rule.Value = Number(r); if (double.IsNaN(rule.Value)) rule.At = Text(r, 80); }
                else
                {
                    rule.Name = Text(rd, 80, "name", "label", "text", "title");
                    object at = First(rd, "at", "value", "y");
                    if (at == null) at = First(rd, "x");
                    string word = Text(at, 80);
                    if (g.Labels.Contains(word) || word == "median" || word == "mean" || word == "average") rule.At = word; else rule.Value = Number(at);
                }
                if (rule.At.Length > 0 || !double.IsNaN(rule.Value)) g.Rules.Add(rule);
            }
            foreach (object b in Many(First(d, "bands", "ranges", "spans")))
            {
                Dictionary<string, object> bd = b as Dictionary<string, object>;
                if (bd != null) g.Bands.Add(new GraphBand { From = Text(bd, 80, "from", "start", "x0"), To = Text(bd, 80, "to", "end", "x1"), Name = Text(bd, 80, "name", "label", "text") });
            }
            foreach (object n in Many(First(d, "notes", "annotations", "callouts")))
            {
                Dictionary<string, object> nd = n as Dictionary<string, object>;
                if (nd != null) g.Notes.Add(new GraphNote { At = Text(nd, 80, "at", "x", "label", "point"), Series = Text(nd, 80, "series"), Text = Text(nd, 160, "text", "note") });
            }
            if (ahead > 0) g.LookAhead(ahead);
            if (g.Trend > 0) foreach (GraphSeries s in g.Series) if (s.X != null) s.Trend = Workspace.Stats.Poly(s.X, s.Y, g.Trend);
            if (!g.Xy) while (g.Labels.Count < g.Count) g.Labels.Add((g.Labels.Count + 1).ToString(CultureInfo.InvariantCulture));
            return g;
        }

        static bool Paired(object o) { object a, b; return Pair(o, out a, out b); }

        static bool Pair(object o, out object a, out object b)
        {
            a = b = null;
            List<object> l = o as List<object>;
            if (l != null && l.Count >= 2) { a = l[0]; b = l[1]; return true; }
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d == null || !d.ContainsKey("x")) return false;
            a = First(d, "x");
            b = First(d, "y", "value");
            return true;
        }

        static object Plain(double v) { return double.IsNaN(v) || double.IsInfinity(v) ? null : (object)v; }

        static List<object> Plain(double[] v) { List<object> l = new List<object>(); foreach (double x in v) l.Add(Plain(x)); return l; }

        public Dictionary<string, object> Spec()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["type"] = Kind;
            Action<string, string> say = delegate(string k, string v) { if (!string.IsNullOrEmpty(v)) d[k] = v; };
            say("title", Title); say("note", Note); say("source", Source); say("unit", Unit); say("x_unit", XUnit); say("x_title", XName); say("y_title", YName); say("language", Language); say("sort", Sort); say("forecast", Forecast); say("format", Format);
            say("font", Font); say("accent", Accent); say("ground", Ground);
            if (Split) d["split"] = true;
            if (Free) d["own_scales"] = true;
            if (Log) d["log"] = true;
            if (Dark) d["dark"] = true;
            if (Trend > 0) d["trend"] = Trend == 1 ? (object)true : (double)Trend;
            if (Values != 0) d["values_shown"] = Values > 0;
            if (Bins > 0) d["bins"] = (double)Bins;
            if (Decimals >= 0) d["decimals"] = (double)Decimals;
            if (!double.IsNaN(From)) d["from"] = From;
            if (!double.IsNaN(To)) d["to"] = To;
            if (Labels.Count > 0) d["labels"] = Labels.ConvertAll(delegate(string s) { return (object)s; });
            List<object> all = new List<object>();
            foreach (GraphSeries s in Series)
            {
                Dictionary<string, object> o = new Dictionary<string, object>();
                if (s.Name.Length > 0) o["name"] = s.Name;
                if (s.X != null) o["x"] = Plain(s.X);
                o["values"] = Plain(s.Y);
                if (s.Size != null) o["sizes"] = Plain(s.Size);
                if (s.Low != null) o["low"] = Plain(s.Low);
                if (s.High != null) o["high"] = Plain(s.High);
                if (s.Points != null) o["points"] = new List<object>(s.Points);
                if (!s.Color.IsEmpty) o["color"] = ColorTranslator.ToHtml(s.Color);
                all.Add(o);
            }
            d["series"] = all;
            if (Slices.Count > 0) d["colors"] = Slices.ConvertAll(delegate(Color c) { return c.IsEmpty ? null : (object)ColorTranslator.ToHtml(c); });
            if (Mark.Count > 0) d["highlight"] = Mark.ConvertAll(delegate(string s) { return (object)s; });
            if (Rules.Count > 0) d["rules"] = Rules.ConvertAll(delegate(GraphRule r) { return (object)Json.O("at", r.At.Length > 0 ? (object)r.At : r.Value, "name", r.Name); });
            if (Bands.Count > 0) d["bands"] = Bands.ConvertAll(delegate(GraphBand b) { return (object)Json.O("from", b.From, "to", b.To, "name", b.Name); });
            if (Notes.Count > 0) d["notes"] = Notes.ConvertAll(delegate(GraphNote n) { return (object)Json.O("at", n.At, "series", n.Series, "text", n.Text); });
            return d;
        }

        public string ToJson() { return Json.Write(Spec()); }

        void LookAhead(int steps)
        {
            if (Xy || Labels.Count < 4 || Series.Count > 8 || Kind != "bar" && Kind != "column" && Kind != "line" && Kind != "area") { Found.Add("No forecast was made: it needs one to eight series over time (type line, bar or area) with at least four values."); return; }
            int gap;
            GraphTime t = GraphTime.Read(Labels, Language);
            int season = t == null ? 0 : t.Round(out gap);
            List<string> next = GraphTime.After(Labels, Language, steps);
            if (next == null) { Found.Add("No forecast was made: the labels don't go on in a way that can be continued. Use dates, months, quarters or years."); return; }
            int n = Labels.Count;
            if (Kind == "bar" || Kind == "column") Kind = "line";
            foreach (GraphSeries s in Series)
            {
                double[] past = new double[n];
                for (int i = 0; i < n; i++) past[i] = s.At(i);
                Workspace.Forecast f = Workspace.Stats.Forecast(past, steps, season);
                double[] y = new double[n + steps], lo = new double[n + steps], hi = new double[n + steps];
                for (int i = 0; i < n; i++) { y[i] = past[i]; lo[i] = hi[i] = double.NaN; }
                for (int h = 0; h < steps; h++) { y[n + h] = Tidy(f.Values[h], past); lo[n + h] = Tidy(f.Likely[h], past); hi[n + h] = Tidy(f.Likeliest[h], past); }
                s.Y = y;
                s.Low = lo;
                s.High = hi;
                Found.Add((Series.Count > 1 ? s.Name + ": " : "") + f.Says + (f.Notes.Count > 0 ? " " + string.Join(" ", f.Notes.ToArray()) : ""));
            }
            Labels.AddRange(next);
            Forecast = next[0];
        }

        static double Tidy(double v, double[] like)
        {
            if (double.IsNaN(v)) return v;
            int most = 0;
            foreach (double d in like)
            {
                if (double.IsNaN(d)) continue;
                int k = 0;
                while (k < 4 && Math.Abs(d - Math.Round(d, k)) > 1e-9 * Math.Max(1, Math.Abs(d))) k++;
                most = Math.Max(most, k);
            }
            return Math.Round(v, most);
        }

        public Graph Copy()
        {
            Graph g = (Graph)MemberwiseClone();
            g.Labels = new List<string>(Labels);
            g.Mark = new List<string>(Mark);
            g.Series = Series.ConvertAll(delegate(GraphSeries s) { return new GraphSeries { Name = s.Name, X = s.X, Y = s.Y, Size = s.Size, Low = s.Low, High = s.High, Points = s.Points, Color = s.Color, Trend = s.Trend }; });
            g.Rules = new List<GraphRule>(Rules);
            g.Bands = new List<GraphBand>(Bands);
            g.Notes = new List<GraphNote>(Notes);
            g.Slices = new List<Color>(Slices);
            return g;
        }

        static readonly Regex Rest = new Regex(@"^(other|others|rest|muut|muu|loput|andere|sonstige|rest|\u00f6vriga|\u00f6vrigt|autres|otros|otras|altri|outros|overig|andet|annet|inne)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool IsRest(string label) { return Rest.IsMatch((label ?? "").Trim()); }

        public void Order()
        {
            if (Sort.Length == 0 || Xy || Labels.Count < 2) return;
            int n = Labels.Count;
            int[] at = new int[n];
            double[] sum = new double[n];
            for (int i = 0; i < n; i++)
            {
                at[i] = i;
                if (Kind == "dots" && Series.Count > 1) sum[i] = Series[Series.Count - 1].At(i) - Series[0].At(i);
                else foreach (GraphSeries s in Series) if (!double.IsNaN(s.At(i))) { sum[i] += s.At(i); if (Series.Count > 1 && Kind != "stacked" && Kind != "share" && Kind != "area") break; }
                if (double.IsNaN(sum[i])) sum[i] = double.NegativeInfinity;
            }
            bool down = Sort == "down";
            Array.Sort(at, delegate(int a, int b)
            {
                bool ra = IsRest(Labels[a]), rb = IsRest(Labels[b]);
                if (ra != rb) return ra ? 1 : -1;
                int c = down ? sum[b].CompareTo(sum[a]) : sum[a].CompareTo(sum[b]);
                return c != 0 ? c : a.CompareTo(b);
            });
            Labels = new List<string>(Array.ConvertAll(at, delegate(int i) { return Labels[i]; }));
            foreach (GraphSeries s in Series) s.Y = Array.ConvertAll(at, delegate(int i) { return s.At(i); });
            if (Slices.Count > 0) Slices = new List<Color>(Array.ConvertAll(at, delegate(int i) { return i < Slices.Count ? Slices[i] : Color.Empty; }));
            Sort = "";
        }

        public int Find(string label)
        {
            if (string.IsNullOrEmpty(label)) return -1;
            int i = Labels.IndexOf(label);
            if (i >= 0) return i;
            i = Labels.FindIndex(delegate(string l) { return string.Equals(l.Trim(), label.Trim(), StringComparison.OrdinalIgnoreCase); });
            if (i >= 0) return i;
            GraphTime a = GraphTime.Read(Labels, Language);
            if (a == null) return -1;
            GraphTime b = GraphTime.Read(new List<string> { label }, Language);
            if (b == null) return -1;
            for (int k = 0; k < a.At.Length; k++) if (a.At[k] == b.At[0] || a.Bare && a.At[k].Month == b.At[0].Month && a.Step == 'm') return k;
            for (int k = a.At.Length - 1; k >= 0; k--) if (a.At[k] <= b.At[0]) return k == a.At.Length - 1 && b.At[0] > a.At[k].AddDays(400) ? -1 : k;
            return -1;
        }
    }

    sealed class GraphTime
    {
        public DateTime[] At;
        public char Step;
        public bool Bare;

        static readonly Dictionary<string, Dictionary<string, int>> months = new Dictionary<string, Dictionary<string, int>>();

        static Dictionary<string, int> Months(string lang)
        {
            lock (months)
            {
                Dictionary<string, int> d;
                if (months.TryGetValue(lang, out d)) return d;
                d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (CultureInfo c in new[] { GraphWords.Culture(lang), CultureInfo.InvariantCulture })
                    for (int m = 1; m <= 12; m++)
                        foreach (string s in new[] { c.DateTimeFormat.GetMonthName(m), c.DateTimeFormat.GetAbbreviatedMonthName(m), c.DateTimeFormat.MonthGenitiveNames[m - 1], c.DateTimeFormat.AbbreviatedMonthGenitiveNames[m - 1] })
                        {
                            string t = s.Trim().TrimEnd('.');
                            if (t.Length > 1 && !d.ContainsKey(t)) d[t] = m;
                            if (t.EndsWith("kuu", StringComparison.Ordinal) && !d.ContainsKey(t.Substring(0, t.Length - 3))) d[t.Substring(0, t.Length - 3)] = m;
                        }
                if (!d.ContainsKey("Sept")) d["Sept"] = 9;
                return months[lang] = d;
            }
        }

        public static GraphTime Read(List<string> labels, string lang)
        {
            if (labels == null || labels.Count == 0) return null;
            Dictionary<string, int> names = Months(string.IsNullOrEmpty(lang) ? "en" : lang);
            DateTime[] at = new DateTime[labels.Count];
            char step = '\0';
            bool bare = false;
            int year = 2001, was = 0;
            for (int i = 0; i < at.Length; i++)
            {
                string s = (labels[i] ?? "").Trim();
                Match m;
                char k;
                int y, mo = 1, d = 1, h = 0, mi = 0;
                bool own = false;
                if ((m = Regex.Match(s, @"^(1[5-9]\d\d|20\d\d|21\d\d)$")).Success) { k = 'y'; y = int.Parse(s, CultureInfo.InvariantCulture); }
                else if ((m = Regex.Match(s, @"^(\d{4})[-/.](\d{1,2})$")).Success) { k = 'm'; y = N(m, 1); mo = N(m, 2); }
                else if ((m = Regex.Match(s, @"^(\d{1,2})[/.](\d{4})$")).Success) { k = 'm'; y = N(m, 2); mo = N(m, 1); }
                else if ((m = Regex.Match(s, @"^(\d{4})-(\d{1,2})-(\d{1,2})(?:[T ](\d{1,2}):(\d{2})(?::\d{2}(?:\.\d+)?)?Z?)?$")).Success)
                {
                    y = N(m, 1); mo = N(m, 2); d = N(m, 3);
                    k = 'd';
                    if (m.Groups[4].Success) { h = N(m, 4); mi = N(m, 5); if (h != 0 || mi != 0 || step == 'h') k = 'h'; }
                }
                else if ((m = Regex.Match(s, @"^(\d{1,2})\.(\d{1,2})\.(\d{4})$")).Success) { k = 'd'; y = N(m, 3); mo = N(m, 2); d = N(m, 1); }
                else if ((m = Regex.Match(s, @"^(\d{1,2})/(\d{1,2})/(\d{4})$")).Success) { k = 'd'; y = N(m, 3); mo = N(m, 1); d = N(m, 2); if (mo > 12 || GraphWords.DayFirst(labels)) { int t = mo; mo = d; d = t; } }
                else if ((m = Regex.Match(s, @"^(?:Q([1-4])[ /-]?(\d{4})|(\d{4})[ /-]?Q([1-4]))$", RegexOptions.IgnoreCase)).Success) { k = 'q'; y = m.Groups[2].Success ? N(m, 2) : N(m, 3); mo = ((m.Groups[1].Success ? N(m, 1) : N(m, 4)) - 1) * 3 + 1; }
                else if ((m = Regex.Match(s, @"^(\p{L}{2,}\.?)(?:[ -](?:(\d{4})|['\u2019]?(\d{2})))?$")).Success && names.TryGetValue(m.Groups[1].Value.TrimEnd('.'), out mo))
                {
                    k = 'm';
                    if (m.Groups[2].Success) y = N(m, 2);
                    else if (m.Groups[3].Success) y = 2000 + N(m, 3);
                    else { own = true; if (mo <= was) year++; y = year; was = mo; }
                }
                else if ((m = Regex.Match(s, @"^(\d{1,2})\.? (\p{L}{2,})\.?(?: (\d{4}))?$")).Success && names.TryGetValue(m.Groups[2].Value, out mo)) { k = 'd'; d = N(m, 1); own = !m.Groups[3].Success; y = own ? 2001 : N(m, 3); }
                else if ((m = Regex.Match(s, @"^(\p{L}{3,})\.? (\d{1,2})(?:,? (\d{4}))?$")).Success && names.TryGetValue(m.Groups[1].Value, out mo)) { k = 'd'; d = N(m, 2); own = !m.Groups[3].Success; y = own ? 2001 : N(m, 3); }
                else return null;
                if (mo < 1 || mo > 12 || d < 1 || d > DateTime.DaysInMonth(Math.Max(1, Math.Min(9999, y)), mo) || h > 23 || mi > 59 || y < 1000 || y > 3000) return null;
                if (step == '\0') { step = k; bare = own; }
                else if (step != k) { if (step == 'd' && k == 'h' || step == 'h' && k == 'd') step = 'h'; else return null; }
                at[i] = new DateTime(y, mo, d, h, mi, 0);
            }
            bool up = true;
            for (int i = 1; i < at.Length; i++) if (at[i] <= at[i - 1]) up = false;
            return up ? new GraphTime { At = at, Step = step, Bare = bare } : null;
        }

        static int N(Match m, int g) { return int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture); }

        public int Round(out int gap)
        {
            gap = 1;
            if (Step == 'y') return 1;
            if (Step == 'q') return 4;
            if (Step == 'm') { gap = Math.Max(1, Middle(delegate(int i) { return (At[i].Year - At[i - 1].Year) * 12 + At[i].Month - At[i - 1].Month; })); return gap <= 6 && 12 % gap == 0 ? 12 / gap : 1; }
            if (Step == 'h') { gap = Math.Max(1, Middle(delegate(int i) { return (int)Math.Round((At[i] - At[i - 1]).TotalMinutes); })); return gap <= 720 && 1440 % gap == 0 ? 1440 / gap : 0; }
            gap = Math.Max(1, Middle(delegate(int i) { return (int)Math.Round((At[i] - At[i - 1]).TotalDays); }));
            bool close;
            int leap = Leap(gap, out close);
            return leap > 0 ? leap <= 6 && 12 % leap == 0 ? 12 / leap : 0 : gap == 1 ? 7 : gap == 7 ? 52 : 0;
        }

        int Leap(int gap, out bool close)
        {
            close = false;
            if (Step != 'd' || At.Length < 2 || gap < 28) return 0;
            bool same = true;
            close = true;
            foreach (DateTime x in At) { if (x.Day != At[0].Day) same = false; if (x.Day != DateTime.DaysInMonth(x.Year, x.Month)) close = false; }
            return same || close ? Math.Max(1, (int)Math.Round(gap / 30.44)) : 0;
        }

        int Middle(Func<int, int> between)
        {
            List<int> l = new List<int>();
            for (int i = 1; i < At.Length; i++) l.Add(between(i));
            if (l.Count == 0) return 1;
            l.Sort();
            return l[l.Count / 2];
        }

        public static List<string> After(List<string> labels, string lang, int steps)
        {
            List<string> r = new List<string>();
            GraphTime t = Read(labels, lang);
            string last = labels[labels.Count - 1].Trim();
            if (t == null)
            {
                Match m = Regex.Match(last, @"^(.*?)(\d+)(\D*)$");
                if (!m.Success || !InOrder(labels, lang)) return null;
                long n = long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                for (int i = 1; i <= steps; i++) r.Add(m.Groups[1].Value + (n + i).ToString(CultureInfo.InvariantCulture).PadLeft(m.Groups[2].Value.StartsWith("0", StringComparison.Ordinal) ? m.Groups[2].Length : 1, '0') + m.Groups[3].Value);
                return r;
            }
            int gap;
            t.Round(out gap);
            DateTime at = t.At[t.At.Length - 1];
            Match word = Regex.Match(last, @"^(\p{L}{2,}\.?)([ -]?['\u2019]?)(\d{2,4})?$");
            bool close;
            int leap = t.Leap(gap, out close);
            for (int i = 1; i <= steps; i++)
            {
                DateTime later = leap > 0 ? at.AddMonths(leap * i) : at;
                if (close) later = new DateTime(later.Year, later.Month, DateTime.DaysInMonth(later.Year, later.Month));
                DateTime d = leap > 0 ? later : t.Step == 'y' ? at.AddYears(i) : t.Step == 'q' ? at.AddMonths(3 * i) : t.Step == 'm' ? at.AddMonths(gap * i) : t.Step == 'h' ? at.AddMinutes((double)gap * i) : at.AddDays((double)gap * i);
                string s;
                if (t.Step == 'y') s = d.Year.ToString(CultureInfo.InvariantCulture);
                else if (t.Step == 'q') s = Regex.IsMatch(last, "^[Qq]") ? "Q" + ((d.Month - 1) / 3 + 1) + " " + d.Year : d.Year + " Q" + ((d.Month - 1) / 3 + 1);
                else if (t.Step == 'm' && word.Success)
                {
                    string name = null;
                    for (int k = 0; k < t.At.Length && name == null; k++) if (t.At[k].Month == d.Month) name = Regex.Match(labels[k].Trim(), @"^\p{L}{2,}\.?").Value;
                    if (string.IsNullOrEmpty(name)) name = GraphWords.Month(d.Month, GraphWords.Culture(lang));
                    s = name + (word.Groups[3].Success ? word.Groups[2].Value + (word.Groups[3].Length == 2 ? (d.Year % 100).ToString("00", CultureInfo.InvariantCulture) : d.Year.ToString(CultureInfo.InvariantCulture)) : "");
                }
                else if (t.Step == 'm') s = Regex.IsMatch(last, @"^\d{1,2}[/.]") ? d.Month.ToString("00", CultureInfo.InvariantCulture) + last.Substring(last.IndexOfAny(new[] { '/', '.' }), 1) + d.Year : d.Year + "-" + d.Month.ToString("00", CultureInfo.InvariantCulture);
                else if (t.Step == 'h') s = d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                else if (Regex.IsMatch(last, @"^\d{1,2}\.\d{1,2}\.\d{4}$")) s = d.Day + "." + d.Month + "." + d.Year;
                else if (Regex.IsMatch(last, @"^\d{1,2}/\d{1,2}/\d{4}$")) s = GraphWords.DayFirst(labels) ? d.Day + "/" + d.Month + "/" + d.Year : d.Month + "/" + d.Day + "/" + d.Year;
                else if (Regex.IsMatch(last, @"^\d{4}-")) s = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                else if (Regex.IsMatch(last, @"^\d")) s = d.Day + (last.IndexOf('.') >= 0 ? ". " : " ") + GraphWords.Month(d.Month, GraphWords.Culture(lang)) + (t.Bare ? "" : " " + d.Year);
                else s = GraphWords.Month(d.Month, GraphWords.Culture(lang)) + " " + d.Day + (t.Bare ? "" : ", " + d.Year);
                r.Add(s);
            }
            return r;
        }

        static readonly Regex Ordered = new Regex(@"^(?:[<>\u2264\u2265]?\s*\d+(?:[.,]\d+)?\s*(?:[-\u2013+]|to)?\s*(?:\d+(?:[.,]\d+)?)?\+?\s*\p{L}{0,8}|(?:week|w|vk|viikko|woche|kw|vecka|day|step|level|q)\s?\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Days = new Regex(@"^(mon|tue|wed|thu|fri|sat|sun|ma|ti|ke|to|pe|la|su|mo|di|mi|do|fr|sa|so|m\u00e5n|tis|ons|tor|fre|l\u00f6r|s\u00f6n|maanantai|tiistai|keskiviikko|torstai|perjantai|lauantai|sunnuntai|montag|dienstag|mittwoch|donnerstag|freitag|samstag|sonntag)(day|nesday|rsday|urday|sday)?\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool InOrder(List<string> labels, string lang)
        {
            if (labels.Count < 2) return false;
            if (Read(labels, lang) != null) return true;
            return labels.TrueForAll(delegate(string s) { return Ordered.IsMatch(s.Trim()); }) || labels.TrueForAll(delegate(string s) { return Days.IsMatch(s.Trim()); });
        }

        public double Place(int i) { return Step == 'y' ? At[i].Year : Step == 'm' || Step == 'q' ? At[i].Year * 12 + At[i].Month - 1 : (At[i] - new DateTime(1970, 1, 1)).TotalDays; }

        public string Name(int i, CultureInfo c, bool year)
        {
            DateTime t = At[i];
            if (Step == 'y') return t.Year.ToString(CultureInfo.InvariantCulture);
            if (Step == 'q') return "Q" + ((t.Month - 1) / 3 + 1) + (year && !Bare ? " " + t.Year : "");
            string month = GraphWords.Month(t.Month, c);
            if (Step == 'm') return month + (year && !Bare ? " " + t.Year : "");
            string tongue = GraphWords.Two(c), day = tongue == "en" ? t.Day + " " + month : t.Day + "." + (tongue == "fi" ? t.Month + "." : " " + month);
            if (year && !Bare) day += (tongue == "fi" ? "" : " ") + t.Year;
            return Step == 'h' ? day + " " + t.ToString("HH:mm", CultureInfo.InvariantCulture) : day;
        }
    }

    static class GraphWords
    {
        public static CultureInfo Culture(string lang)
        {
            if (string.IsNullOrEmpty(lang)) return CultureInfo.InvariantCulture;
            string two = lang.Split('-', '_')[0].ToLowerInvariant();
            if (two == "en") return CultureInfo.InvariantCulture;
            if (two == "no") two = "nb";
            try
            {
                CultureInfo c = CultureInfo.GetCultureInfo(two);
                return c.IsNeutralCulture ? CultureInfo.CreateSpecificCulture(two) : c;
            }
            catch (ArgumentException) { return CultureInfo.InvariantCulture; }
        }

        public static string Two(CultureInfo c) { return c.Equals(CultureInfo.InvariantCulture) ? "en" : c.TwoLetterISOLanguageName; }

        public static string Month(int m, CultureInfo c)
        {
            string s = c.DateTimeFormat.GetAbbreviatedMonthName(m).Trim().TrimEnd('.');
            if (s.EndsWith("kuu", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 3);
            return s;
        }

        public static bool DayFirst(List<string> labels)
        {
            foreach (string s in labels) { Match m = Regex.Match(s, @"^(\d{1,2})/(\d{1,2})/\d{4}$"); if (m.Success && int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) > 12) return true; }
            return false;
        }

        static readonly Regex Finnish = new Regex(@"\b(ja|on|ei|vuonna|kpl|muut|yhteens\u00e4|euroa|tammi|helmi|maalis|huhti|touko|kes\u00e4|hein\u00e4|elo|syys|loka|marras|joulu)(kuu\w*)?\b|\u00e4\u00e4|yy|\u00f6\u00f6|uo|\u00e4\w*\u00f6|\u00f6\w*\u00e4|\b\w+(ssa|ss\u00e4|sta|st\u00e4|lla|ll\u00e4|ksi|iin|een|inen|iset|uus|yys)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex German = new Regex(@"\b(und|der|die|das|mit|von|f\u00fcr|im|pro|je|ist|nach|nicht|M\u00e4rz|Mai|Okt|Dez|Januar|Februar|Juni|Juli|Oktober|Dezember)\b|\u00df", RegexOptions.CultureInvariant);
        static readonly Regex Swedish = new Regex(@"\b(och|att|f\u00f6r|p\u00e5|\u00e4r|av|med|maj|juni|juli|augusti|januari|februari)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex English = new Regex(@"\b(the|and|of|by|in|per|with|to|from|than|is|are|as|on|at|more|most|month|year|sales|cost|May|March|July|October|December|Oct|Dec)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Detect(Graph g, string fallback)
        {
            if (g.Language.Length > 0) return Tongues.Of(g.Language, "").Split('-')[0].ToLowerInvariant();
            StringBuilder sb = new StringBuilder(g.Title + " " + g.Note + " " + g.YName + " " + g.XName);
            foreach (GraphSeries s in g.Series) sb.Append(' ').Append(s.Name);
            foreach (GraphNote n in g.Notes) sb.Append(' ').Append(n.Text);
            for (int i = 0; i < Math.Min(24, g.Labels.Count); i++) sb.Append(' ').Append(g.Labels[i]);
            string all = sb.ToString();
            int en = English.Matches(all).Count, fi = Finnish.Matches(all).Count, de = German.Matches(all).Count, sv = Swedish.Matches(all).Count;
            if (fi >= 2 && fi > en && fi >= de && fi >= sv) return "fi";
            if (de >= 2 && de > en && de >= sv) return "de";
            if (sv >= 2 && sv > en) return "sv";
            if (en >= 1) return "en";
            string guess = Tongues.Of("", all);
            if (guess != "en") return guess;
            return string.IsNullOrEmpty(fallback) ? "en" : fallback.Split('-')[0].ToLowerInvariant();
        }
    }

    sealed class GraphNumbers
    {
        const string Front = "\u20ac$\u00a3\u00a5\u20b9\u20a9";
        static readonly HashSet<string> Spaced = new HashSet<string> { "fi", "de", "sv", "nb", "nn", "da", "fr", "es", "cs", "sk", "ru", "et", "lv", "lt", "uk", "pl", "sl", "hr", "bg" };
        static readonly Dictionary<string, string[]> Big = new Dictionary<string, string[]>
        {
            { "en", new[] { "k", "m", "bn", "tn" } }, { "de", new[] { null, "\u00a0Mio.", "\u00a0Mrd.", "\u00a0Bio." } }, { "fi", new[] { null, "\u00a0milj.", "\u00a0mrd.", "\u00a0bilj." } }, { "sv", new[] { null, "\u00a0mn", "\u00a0md", "\u00a0bn" } },
            { "nb", new[] { null, "\u00a0mill.", "\u00a0mrd.", "\u00a0bill." } }, { "da", new[] { null, "\u00a0mio.", "\u00a0mia.", "\u00a0bio." } }, { "nl", new[] { null, "\u00a0mln.", "\u00a0mld.", "\u00a0bln." } }, { "fr", new[] { null, "\u00a0M", "\u00a0Md", null } },
            { "es", new[] { null, "\u00a0M", null, null } }, { "it", new[] { null, "\u00a0mln", "\u00a0mld", null } }, { "pt", new[] { null, "\u00a0mi", "\u00a0bi", "\u00a0tri" } }, { "pl", new[] { null, "\u00a0mln", "\u00a0mld", "\u00a0bln" } }
        };

        readonly CultureInfo c;
        readonly string lang, unit, given;
        readonly bool behind, ahead;
        readonly NumberFormatInfo f;
        public readonly bool Small;
        public int Places;

        public GraphNumbers(string language, string unit, string format, int decimals, IEnumerable<double> values)
        {
            c = GraphWords.Culture(language);
            lang = GraphWords.Two(c);
            this.unit = (unit ?? "").Trim();
            behind = this.unit.Length > 0 && unit[0] == ' ';
            ahead = this.unit.Length > 0 && !behind && unit[unit.Length - 1] == ' ';
            given = format ?? "";
            f = (NumberFormatInfo)c.NumberFormat.Clone();
            if (f.NumberGroupSeparator.Trim().Length == 0) f.NumberGroupSeparator = "\u00a0";
            f.NegativeSign = "\u2212";
            if (given == "%") { this.unit = "%"; }
            double top = 0;
            int need = 0;
            foreach (double v in values)
            {
                double a = Math.Abs(v);
                if (double.IsNaN(a) || double.IsInfinity(a)) continue;
                top = Math.Max(top, a);
            }
            int most = top >= 1000 ? 0 : top >= 100 ? 1 : top >= 1 ? 2 : 4;
            foreach (double v in values)
            {
                double a = Math.Abs(v) * (given == "%" ? 100 : 1);
                if (double.IsNaN(a) || double.IsInfinity(a)) continue;
                while (need < most && Math.Abs(Math.Round(a, need) - a) > Math.Max(1e-9, a * 0.004)) need++;
            }
            Places = decimals >= 0 ? decimals : need;
            Small = this.unit.Length <= 3 && !Regex.IsMatch(this.unit, @"^\p{L}");
        }

        public string Unit { get { return unit; } }

        string With(string n)
        {
            if (unit.Length == 0) return n;
            if (ahead || !behind && lang == "en" && unit.Length <= 3 && Front.IndexOf(unit[0]) >= 0) return n[0] == '\u2212' ? "\u2212" + unit + n.Substring(1) : unit + n;
            bool tight = unit == "%" ? !Spaced.Contains(lang) : unit == "x" || unit == "\u00d7" || unit == "\u00b0" || lang == "en" && unit.StartsWith("\u00b0", StringComparison.Ordinal);
            return n + (tight ? "" : "\u00a0") + unit;
        }

        string Cut(double v, int places)
        {
            string s = v.ToString("#,0" + (places > 0 ? "." + new string('0', places) : ""), f);
            return Regex.IsMatch(s, @"^\u2212[0.,]+$") ? s.Substring(1) : s;
        }

        bool Own(double v, out string s)
        {
            s = null;
            if (given.Length == 0 || given == "%") return false;
            try { s = v.ToString(given, f); return true; }
            catch (FormatException) { return false; }
        }

        public string Bare(double v)
        {
            string s;
            if (Own(v, out s)) return s;
            return Cut(given == "%" ? v * 100 : v, Places);
        }

        public string Full(double v)
        {
            string s;
            if (double.IsNaN(v)) return "";
            if (Own(v, out s)) return unit.Length == 0 ? s : With(s);
            return With(Cut(given == "%" ? v * 100 : v, Places));
        }

        public string One(double v)
        {
            string s;
            if (double.IsNaN(v) || Own(v, out s)) return Full(v);
            double a = Math.Abs(v) * (given == "%" ? 100 : 1);
            int places = a >= 100 ? 0 : a >= 10 ? 1 : 2;
            while (places > 0 && Math.Abs(Math.Round(a, places - 1) - Math.Round(a, places)) < 1e-9) places--;
            return With(Cut(given == "%" ? v * 100 : v, places));
        }

        public string Brief(double v) { return Brief(v, 3, true); }

        public string Brief(double v, int digits, bool named)
        {
            string s;
            if (Own(v, out s)) return named ? With(s) : s;
            if (given == "%") v *= 100;
            double a = Math.Abs(v);
            string[] big;
            if (!Big.TryGetValue(lang, out big)) big = new string[4];
            double[] size = { 1e3, 1e6, 1e9, 1e12 };
            for (int i = 3; i >= 0; i--)
            {
                if (big[i] == null || a < size[i] * (i == 0 ? 10 : 0.9995)) continue;
                double w = a / size[i];
                int places = Math.Max(0, digits - (w >= 100 ? 3 : w >= 10 ? 2 : 1));
                while (places > 0 && Math.Abs(Math.Round(w, places - 1) - w) < w * 0.0005) places--;
                string n = Cut(v / size[i], places) + big[i];
                return named ? With(n) : n;
            }
            s = Cut(v, a >= 1000 ? 0 : Places);
            return named ? With(s) : s;
        }

        public string[] Alike(double[] v, bool named)
        {
            string[] r = new string[v.Length], big;
            if (!Big.TryGetValue(lang, out big)) big = new string[4];
            double[] size = { 1e3, 1e6, 1e9, 1e12 };
            int[] group = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                double a = Math.Abs(v[i]) * (given == "%" ? 100 : 1);
                group[i] = -1;
                for (int k = 3; k >= 0 && group[i] < 0; k--) if (big[k] != null && a >= size[k] * (k == 0 ? 10 : 0.9995)) group[i] = k;
                r[i] = double.IsNaN(a) ? "" : Brief(v[i], 3, named);
            }
            string own;
            if (v.Length == 0 || Own(v[0], out own)) return r;
            for (int k = 0; k < 4; k++)
                for (int places = 0; places < 4 && Array.IndexOf(group, k) >= 0; places++)
                {
                    bool good = true;
                    HashSet<string> seen = new HashSet<string>();
                    HashSet<double> had = new HashSet<double>();
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (group[i] != k) continue;
                        double x = v[i] * (given == "%" ? 100 : 1) / size[k];
                        string n = Cut(x, places) + big[k];
                        if (Math.Abs(Math.Round(x, places) - x) > Math.Abs(x) * 0.005 || had.Add(v[i]) && !seen.Add(n)) good = false;
                        r[i] = named ? With(n) : n;
                    }
                    if (good) break;
                }
            return r;
        }

        public string Tick(double v, double step, double top, bool named)
        {
            string s;
            if (Own(v, out s)) return named ? With(s) : s;
            if (given == "%") { v *= 100; step *= 100; top *= 100; }
            string[] big;
            if (!Big.TryGetValue(lang, out big)) big = new string[4];
            double[] size = { 1e3, 1e6, 1e9, 1e12 };
            string word = "";
            double k = 1;
            if (v != 0) for (int i = 3; i >= 0; i--) if (big[i] != null && Math.Abs(top) >= size[i] * (i == 0 ? 10 : 1)) { k = size[i]; word = big[i]; break; }
            int places = 0;
            double st = step / k;
            while (places < 6 && Math.Abs(Math.Round(st, places) - st) > st * 1e-6) places++;
            if (v == 0) places = 0;
            string n = Cut(v / k, places) + word;
            return named ? With(n) : n;
        }
    }
}
