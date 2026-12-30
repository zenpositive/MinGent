using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class GraphPlan
    {
        public float W, H, Em, TitleEnd;
        public readonly List<GraphShape> Shapes = new List<GraphShape>();
        public readonly List<GraphZone> Zones = new List<GraphZone>();
        public readonly List<string> Told = new List<string>();
        public GraphLook Look;
        public Graph Of;
        public RectangleF Plot;
        public bool Quiet;
        public int Heads;
        public float HeadH;

        Graph g;
        GraphPen pen;
        GraphNumbers num, xnum;
        string lang;
        CultureInfo culture;
        GraphTime time;
        bool inOrder, free, someAt, someSeries;
        bool[] markedAt, markedSeries;
        Color[] tones;
        float x0, x1;
        readonly List<RectangleF> taken = new List<RectangleF>();
        readonly List<PointF[]> drawn = new List<PointF[]>();

        const int Title = GraphPen.Title, Note = GraphPen.Note, Label = GraphPen.Label, Strong = GraphPen.Strong, Small = GraphPen.Small;

        static readonly Dictionary<string, string[]> Own = new Dictionary<string, string[]>
        {
            { "en", new[] { "Forecast", "Average", "Median", "Total", "Source" } }, { "fi", new[] { "Ennuste", "Keskiarvo", "Mediaani", "Yhteens\u00e4", "L\u00e4hde" } }, { "de", new[] { "Prognose", "Durchschnitt", "Median", "Gesamt", "Quelle" } },
            { "sv", new[] { "Prognos", "Genomsnitt", "Median", "Totalt", "K\u00e4lla" } }, { "nb", new[] { "Prognose", "Gjennomsnitt", "Median", "Totalt", "Kilde" } }, { "da", new[] { "Prognose", "Gennemsnit", "Median", "I alt", "Kilde" } },
            { "nl", new[] { "Prognose", "Gemiddelde", "Mediaan", "Totaal", "Bron" } }, { "fr", new[] { "Pr\u00e9vision", "Moyenne", "M\u00e9diane", "Total", "Source" } }, { "es", new[] { "Previsi\u00f3n", "Media", "Mediana", "Total", "Fuente" } },
            { "it", new[] { "Previsione", "Media", "Mediana", "Totale", "Fonte" } }, { "pt", new[] { "Previs\u00e3o", "M\u00e9dia", "Mediana", "Total", "Fonte" } }, { "pl", new[] { "Prognoza", "\u015arednia", "Mediana", "Razem", "\u0179r\u00f3d\u0142o" } },
            { "et", new[] { "Prognoos", "Keskmine", "Mediaan", "Kokku", "Allikas" } }
        };

        public static string Word(int i, string lang)
        {
            string[] w;
            return (Own.TryGetValue(lang ?? "en", out w) ? w : Own["en"])[i];
        }

        public static GraphPlan Make(Graph given, GraphPen pen, GraphLook look, float w, float h, float pad, string lang)
        {
            GraphPlan p = new GraphPlan();
            p.Build(given.Copy(), pen, look, w, h, pad, lang);
            return p;
        }

        void Build(Graph given, GraphPen pen, GraphLook look, float w, float h, float pad, string said)
        {
            g = Of = given;
            this.pen = pen;
            Look = look;
            W = w;
            H = h;
            free = h <= 0;
            Em = pen.Size(Label);
            g.Language = lang = GraphWords.Detect(g, said);
            culture = GraphWords.Culture(lang);
            Read();
            if (g.Sort.Length > 0) { g.Order(); Read(); }
            x0 = pad;
            x1 = w - pad;
            float y = Header(pad);
            Heads = Shapes.Count;
            HeadH = Heads > 0 ? y - 0.1f * Em : 0;
            List<string> feet = g.Source.Length > 0 ? Wrap(Regex.IsMatch(g.Source, @"^\p{L}+:\s") ? g.Source : Word(4, lang) + ": " + g.Source, Small, x1 - x0, 2, false) : new List<string>();
            float foot = feet.Count > 0 ? feet.Count * pen.Line(Small) + 0.9f * Em : 0;
            Settle(free ? 0 : h - pad - foot - y);
            List<double> all = new List<double>();
            foreach (GraphSeries s in g.Series) all.AddRange(s.Y);
            num = new GraphNumbers(lang, g.Unit, g.Format, g.Decimals, all);
            if (g.Xy) { List<double> xs = new List<double>(); foreach (GraphSeries s in g.Series) if (s.X != null) xs.AddRange(s.X); xnum = new GraphNumbers(lang, g.XUnit, "", -1, xs); }
            Marks();
            Colours();
            float end = Body(y, free ? 0 : h - pad - foot - y);
            if (feet.Count > 0)
            {
                end = free ? end + 0.7f * Em : h - pad - feet.Count * pen.Line(Small);
                foreach (string line in feet) { T(line, Small, x0, end, -1, Look.Soft); end += pen.Line(Small); }
            }
            if (free) H = end + pad;
        }

        void Read()
        {
            time = g.Xy ? null : GraphTime.Read(g.Labels, lang);
            inOrder = time != null || !g.Xy && GraphTime.InOrder(g.Labels, lang);
        }

        GraphShape T(string s, int font, float x, float y, int align, Color c)
        {
            GraphShape t = new GraphShape { Kind = GraphShape.Text, Say = s ?? "", Font = font, X = x, Y = y, Align = align, Fill = c, W = pen.Width(s, font), H = pen.Line(font) };
            Shapes.Add(t);
            return t;
        }

        static RectangleF Box(GraphShape t) { return new RectangleF(t.X - (t.Align == 0 ? t.W / 2 : t.Align > 0 ? t.W : 0), t.Y, t.W, t.H); }

        GraphShape Rule(float x, float y, float tox, float toy, Color c)
        {
            GraphShape t = new GraphShape { Kind = GraphShape.Rule, X = x, Y = y, W = tox, H = toy, Fill = c, Thick = Math.Max(1, Em * 0.06f) };
            Shapes.Add(t);
            return t;
        }

        GraphShape Bar(float x, float y, float w, float h, Color c, int ends, int at, int series)
        {
            GraphShape t = new GraphShape { Kind = GraphShape.Bar, X = x, Y = y, W = w, H = h, Fill = c, Ends = ends, At = at, Series = series, Round = Math.Min(Em * 0.22f, Math.Min(w, h) * 0.3f) };
            Shapes.Add(t);
            return t;
        }

        GraphShape Dot(float x, float y, float r, Color c, bool halo, int at, int series)
        {
            GraphShape t = new GraphShape { Kind = GraphShape.Dot, X = x, Y = y, W = r, Fill = c, Halo = halo, Thick = Math.Max(1.5f, Em * 0.13f), At = at, Series = series, Grow = GraphShape.Pop };
            Shapes.Add(t);
            return t;
        }

        string Cut(string s, int font, float room)
        {
            if (pen.Width(s, font) <= room) return s;
            int lo = 0, hi = s.Length;
            while (lo < hi) { int mid = (lo + hi + 1) / 2; if (pen.Width(s.Substring(0, mid).TrimEnd() + "\u2026", font) <= room) lo = mid; else hi = mid - 1; }
            return lo == 0 ? "\u2026" : s.Substring(0, lo).TrimEnd() + "\u2026";
        }

        List<string> Wrap(string s, int font, float room, int most, bool even)
        {
            List<string> l = Broken(s, font, room);
            if (even && l.Count > 1 && l.Count <= most)
            {
                float lo = room * 0.45f, hi = room;
                for (int i = 0; i < 8; i++) { float mid = (lo + hi) / 2; if (Broken(s, font, mid).Count > l.Count) lo = mid; else hi = mid; }
                l = Broken(s, font, hi);
            }
            if (l.Count > most) { string rest = string.Join(" ", l.GetRange(most - 1, l.Count - most + 1).ToArray()); l.RemoveRange(most - 1, l.Count - most + 1); l.Add(Cut(rest, font, room)); }
            return l;
        }

        List<string> Broken(string s, int font, float room)
        {
            List<string> l = new List<string>();
            string line = "";
            foreach (string word in s.Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && pen.Width(next, font) > room) { l.Add(line); line = word; } else line = next;
                while (pen.Width(line, font) > room && line.Length > 4)
                {
                    int n = line.Length - 1;
                    while (n > 3 && pen.Width(line.Substring(0, n) + "-", font) > room) n--;
                    int dash = line.LastIndexOfAny(new[] { '-', '/' }, Math.Min(n, line.Length - 1));
                    if (dash > 2 && dash < line.Length - 1) { l.Add(line.Substring(0, dash + 1)); line = line.Substring(dash + 1); }
                    else { l.Add(line.Substring(0, n) + "-"); line = line.Substring(n); }
                }
            }
            if (line.Length > 0) l.Add(line);
            return l;
        }

        bool Torn(string l, float room) { return Broken(l, Label, room).Exists(delegate(string s) { return s.EndsWith("-", StringComparison.Ordinal) && l.IndexOf(s, StringComparison.Ordinal) < 0; }); }

        float Header(float y)
        {
            float w = x1 - x0;
            TitleEnd = y;
            if (g.Title.Length > 0)
            {
                foreach (string line in Wrap(g.Title, Title, w, 3, true)) { T(line, Title, x0, y, -1, Look.Ink); y += pen.Line(Title); }
                y += 0.12f * Em;
            }
            string note = g.Note;
            if (note.Length == 0 && g.YName.Length > 0 && !g.Xy) note = g.YName + (g.Unit.Length > 0 && g.YName.IndexOf(g.Unit.Trim(), StringComparison.OrdinalIgnoreCase) < 0 ? ", " + g.Unit.Trim() : "");
            if (note.Length > 0) { foreach (string line in Wrap(note, Note, w, 3, false)) { T(line, Note, x0, y, -1, Look.Soft); y += pen.Line(Note); } }
            return g.Title.Length > 0 || note.Length > 0 ? y + 0.95f * Em : y;
        }

        void Settle(float room)
        {
            int n = g.Labels.Count, m = g.Series.Count;
            float w = x1 - x0;
            if (g.Kind == "pie" || g.Kind == "donut")
            {
                List<double> v = new List<double>();
                bool minus = false;
                double sum = 0;
                foreach (double d in g.Series[0].Y) { if (double.IsNaN(d) || d == 0) continue; if (d < 0) minus = true; else { v.Add(d); sum += d; } }
                v.Sort();
                bool even = v.Count > 3 && v[v.Count - 1] < v[0] * 1.35;
                if (minus || v.Count > 6 || even || m > 1 || v.Count < 2)
                {
                    Told.Add(m > 1 ? "A " + g.Kind + " shows one series only, so this is drawn as stacked shares." : minus ? "A " + g.Kind + " can't show negative values, so this is drawn as bars." : v.Count < 2 ? "One part isn't a " + g.Kind + ", so it is drawn as a bar." : "A " + g.Kind + (even ? " whose parts are nearly the same size" : " with " + v.Count + " parts") + " can't be compared by eye, so this is drawn as bars, the biggest first.");
                    g.Kind = m > 1 ? "share" : "row";
                    if (m == 1 && !inOrder) { g.Sort = "down"; g.Order(); Read(); }
                }
            }
            if (g.Kind == "slope" && n != 2)
            {
                if (n < 2) g.Kind = "row";
                else { Told.Add("A slope chart compares two points in time, and there are " + n + ", so this is drawn as lines."); g.Kind = "line"; }
            }
            if ((g.Kind == "line" || g.Kind == "area") && g.Count < 2) g.Kind = "bar";
            float widest = 0;
            foreach (string l in g.Labels) widest = Math.Max(widest, pen.Width(l, Label));
            float gutter = n * m > 18 || g.Values < 0 || g.Kind == "stacked" || g.Kind == "share" ? 3.6f * Em : 0, slot = (w - gutter) / Math.Max(1, n);
            bool fits = true;
            if (time == null) foreach (string l in g.Labels) if (pen.Width(l, Label) > slot - 0.4f * Em && (Torn(l, slot - 0.15f * Em) || Broken(l, Label, slot - 0.4f * Em).Count > 2)) fits = false;
            if (g.Kind == "bar") g.Kind = inOrder && fits ? "column" : free || n >= 5 || !fits ? "row" : "column";
            else if (g.Kind == "column" && !fits) { Told.Add("The names don't fit under columns, so this is drawn as rows."); g.Kind = "row"; }
            if ((g.Kind == "stacked" || g.Kind == "share") && (!fits || !inOrder && free)) g.Kind += "-row";
        }

        void Marks()
        {
            int n = g.Xy ? 0 : g.Labels.Count, m = g.Series.Count;
            markedAt = new bool[n];
            markedSeries = new bool[m];
            foreach (string mark in g.Mark)
            {
                int s = g.Series.FindIndex(delegate(GraphSeries q) { return string.Equals(q.Name.Trim(), mark.Trim(), StringComparison.OrdinalIgnoreCase); }), i = s >= 0 && m > 1 || g.Xy ? -1 : g.Find(mark);
                if (s >= 0 && m > 1) { markedSeries[s] = true; someSeries = true; }
                else if (i >= 0) { markedAt[i] = true; someAt = true; }
                else if (!g.Series.Exists(delegate(GraphSeries q) { return q.Points != null && Array.Exists(q.Points, delegate(string p) { return string.Equals(p, mark, StringComparison.OrdinalIgnoreCase); }); })) Told.Add("highlight \"" + mark + "\" is neither a label nor a series in this chart.");
            }
            if (g.Mark.Count > 0 || g.Title.Length == 0) return;
            if (m > 1)
            {
                int hit = 0;
                bool[] on = new bool[m];
                for (int s = 0; s < m; s++) if (g.Series[s].Name.Length > 1 && Said(g.Series[s].Name)) { on[s] = true; hit++; }
                if (hit > 0 && hit < m && g.Kind != "share" && g.Kind != "stacked" && g.Kind != "heat" && g.Kind != "share-row" && g.Kind != "stacked-row") { markedSeries = on; someSeries = true; return; }
            }
            if (n < 3 || g.Slices.Count > 0 || g.Kind == "line" || g.Kind == "area" || g.Kind == "histogram" || g.Kind == "box" || g.Kind == "slope" || g.Kind == "heat" || g.Kind == "waterfall" || m > 1) return;
            int found = 0;
            bool[] at = new bool[n];
            for (int i = 0; i < n; i++)
            {
                string l = g.Labels[i];
                bool yes = l.Length > 1 && !(time == null && Regex.IsMatch(l, @"^\d{1,2}$")) && Said(l);
                if (!yes && time != null && time.Step == 'm') { string full = culture.DateTimeFormat.GetMonthName(time.At[i].Month); int same = 0; foreach (DateTime t in time.At) if (t.Month == time.At[i].Month) same++; yes = same == 1 && full.Length > 2 && Said(full); }
                if (yes) { at[i] = true; found++; }
            }
            if (found > 0 && found <= Math.Max(1, n / 3)) { markedAt = at; someAt = true; }
        }

        bool Said(string name) { return Said(g.Title, name); }

        public static bool Said(string title, string name)
        {
            name = name.Trim();
            return Regex.IsMatch(title, @"(?<![\p{L}\p{N}])" + Regex.Escape(name) + (name.Length > 3 && char.IsLetter(name[name.Length - 1]) ? @"\p{L}{0,2}" : "") + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase);
        }

        void Colours()
        {
            int m = g.Series.Count;
            tones = new Color[m];
            List<Color> taken = new List<Color>();
            bool stack = g.Kind.StartsWith("stacked", StringComparison.Ordinal) || g.Kind.StartsWith("share", StringComparison.Ordinal) || g.Kind == "area";
            for (int s = 0; s < m; s++)
            {
                if (!g.Series[s].Color.IsEmpty) { tones[s] = g.Series[s].Color; taken.Add(tones[s]); }
                else if (m > 1 && g.Slices.Count > s && !g.Slices[s].IsEmpty) { tones[s] = g.Slices[s]; taken.Add(tones[s]); }
                else if (someSeries && !markedSeries[s] || stack && Graph.IsRest(g.Series[s].Name)) tones[s] = Look.Mute;
            }
            List<int> open = new List<int>();
            for (int s = 0; s < m; s++) if (tones[s].IsEmpty) open.Add(s);
            if (open.Count == 0) return;
            GraphTime years = open.Count > 1 && open.Count == m && !stack && g.Kind != "heat" ? GraphTime.Read(g.Series.ConvertAll(delegate(GraphSeries s) { return s.Name; }), lang) : null;
            bool pair = open.Count == 2 && m == 2 && !stack && Regex.IsMatch(g.Series[0].Name + "|" + g.Series[1].Name, @"^(before|last|previous|old|plan|budget|target|ennen|viime|edellinen|budjetti|vorher|vorjahr|f\u00f6re|avant|\d{4})\b[^|]*\|", RegexOptions.IgnoreCase);
            if (years != null || pair)
            {
                for (int k = 0; k < m; k++) tones[k] = k == m - 1 ? Look.Accent : GraphColors.Mix(Look.Ink, Look.Ground, Math.Min(0.72, 0.5 + 0.1 * (m - 2 - k)));
                return;
            }
            Color[] picked = GraphColors.Pick(Look.Accent, Look.Ground, open.Count, taken, stack);
            if (stack && open.Count > 1 && g.Title.Length > 0)
            {
                int lead = open.FindIndex(delegate(int s) { return g.Series[s].Name.Length > 2 && Said(g.Series[s].Name); }), where = int.MaxValue;
                if (lead >= 0)
                {
                    for (int k = 0; k < open.Count; k++) { string name = g.Series[open[k]].Name; int at = name.Length > 2 && Said(name) ? g.Title.IndexOf(name, StringComparison.OrdinalIgnoreCase) : -1; if (at >= 0 && at < where) { where = at; lead = k; } }
                    int first = open[lead];
                    open.RemoveAt(lead);
                    open.Insert(0, first);
                }
            }
            for (int k = 0; k < open.Count; k++) tones[open[k]] = picked[k];
        }

        Color Shade(int i, int s)
        {
            if (g.Series.Count == 1 && i < g.Slices.Count && !g.Slices[i].IsEmpty) return g.Slices[i];
            if (someAt && i < markedAt.Length && !markedAt[i]) return g.Series.Count > 1 ? GraphColors.Mix(tones[s], Look.Ground, 0.62) : Look.Mute;
            return tones[s];
        }

        Color Written(Color c) { return GraphColors.Strong(c, Look.Ground, 4.5); }

        float Body(float y, float room)
        {
            if (g.Split && g.Series.Count > 1 && !g.Xy) return Panels(y, room);
            switch (g.Kind)
            {
                case "row": return Rows(y, room, false, false);
                case "stacked-row": return Rows(y, room, true, false);
                case "share-row": return Rows(y, room, true, true);
                case "stacked": return Columns(y, room, true, false);
                case "share": return Columns(y, room, true, true);
                case "line": return Lines(y, room, false);
                case "area": return Lines(y, room, true);
                case "scatter": return Points(y, room);
                case "histogram": return Bins(y, room);
                case "box": return Spread(y, room);
                case "dots": return Dots(y, room);
                case "slope": return Slope(y, room);
                case "heat": return Heat(y, room);
                case "waterfall": return Steps(y, room);
                case "pie": case "donut": return Pie(y, room);
                default: return Columns(y, room, false, false);
            }
        }

        static double Nice(double span, int parts, bool whole)
        {
            if (span <= 0 || double.IsNaN(span) || double.IsInfinity(span)) return 1;
            double raw = span / Math.Max(1, parts), mag = Math.Pow(10, Math.Floor(Math.Log10(raw))), lead = raw / mag;
            double s = (lead <= 1.0001 ? 1 : lead <= 2.0001 ? 2 : lead <= 2.5001 && (mag >= 10 || !whole) ? 2.5 : lead <= 5.0001 ? 5 : 10) * mag;
            return whole ? Math.Max(1, s) : s;
        }

        bool Whole { get { return num.Places == 0; } }

        void Range(double min, double max, bool zero, int parts, out double lo, out double hi, out double step)
        {
            if (double.IsInfinity(min) || min > max) { min = 0; max = 1; }
            if (zero || min >= 0 && min <= max * 0.45 || max <= 0 && max >= min * 0.45) { min = Math.Min(0, min); max = Math.Max(0, max); }
            if (!double.IsNaN(g.From) && !zero) min = g.From; else if (!double.IsNaN(g.From) && g.From < min) min = g.From;
            if (!double.IsNaN(g.To)) max = g.To;
            if (max - min < 1e-12) { double by = Math.Abs(max) < 1e-12 ? 1 : Math.Abs(max) * 0.2; max += by; if (min != 0) min -= by; }
            step = Nice(max - min, parts, Whole);
            lo = min == 0 ? 0 : !double.IsNaN(g.From) ? min : Math.Floor(min / step + 1e-9) * step;
            double next = Math.Ceiling(max / step - 1e-9) * step;
            hi = !double.IsNaN(g.To) ? max : max == 0 ? 0 : next - max < step * 0.22 ? next : max;
        }

        static List<double> TicksOf(double lo, double hi, double step)
        {
            List<double> t = new List<double>();
            for (double v = Math.Ceiling(lo / step - 1e-6) * step; v <= hi + step * 1e-6 && t.Count < 40; v += step) t.Add(Math.Abs(v) < step * 1e-9 ? 0 : v);
            return t;
        }

        static int Struck(IList<PointF> line, int i, float left, float right, float top, float high)
        {
            float c = 0;
            for (int j = i - 1; j <= i + 1; j += 2)
            {
                if (j < 0 || j >= line.Count || float.IsNaN(line[j].Y)) continue;
                float dx = line[j].X - line[i].X, dy = line[j].Y - line[i].Y, far = (float)Math.Sqrt(dx * dx + dy * dy);
                for (float d = 1; d < far; d++)
                {
                    float x = dx * d / far, y = line[i].Y + dy * d / far;
                    if (x > left && x < right && y > top && y < top + high) c++;
                    else if (Math.Abs(x) > right - left) break;
                }
            }
            return (int)(c / 2);
        }

        string Tick(double v, double step, double top, bool last) { return num.Tick(v, step, top, num.Small || last && num.Unit.Length <= 8); }

        float Gutter(List<double> ticks, double step, double top)
        {
            float w = 0;
            for (int i = 0; i < ticks.Count; i++) w = Math.Max(w, pen.Width(Tick(ticks[i], step, top, i == ticks.Count - 1), Label));
            return w + 0.9f * Em;
        }

        void Grid(List<double> ticks, double step, double top, Func<double, float> Y, float left, float right, bool foot)
        {
            for (int i = 0; i < ticks.Count; i++)
            {
                float y = Y(ticks[i]);
                bool zero = ticks[i] == 0 && foot;
                Rule(left, y, right, y, zero ? Look.Foot : Look.Line);
                if (g.Rules.Exists(delegate(GraphRule r) { return !double.IsNaN(r.Value) && Math.Abs(Y(r.Value) - y) < pen.Line(Label) * 0.8f; }) && i < ticks.Count - 1) continue;
                GraphShape t = T(Tick(ticks[i], step, top, i == ticks.Count - 1), Label, left, y - pen.Line(Label) - 0.06f * Em, -1, Look.Soft);
                t.Halo = true;
            }
        }

        float Key(float y, List<string> names, List<Color> colors, bool line)
        {
            float x = x0, h = pen.Line(Label);
            for (int i = 0; i < names.Count; i++)
            {
                if (names[i].Length == 0) continue;
                string s = Cut(names[i], Label, x1 - x0 - 2 * Em);
                float w = 1.15f * Em + pen.Width(s, Label);
                if (x > x0 && x + w > x1) { x = x0; y += h + 0.3f * Em; }
                if (line) { GraphShape r = Rule(x, y + h / 2, x + 0.85f * Em, y + h / 2, colors[i]); r.Thick = Math.Max(2, Em * 0.18f); }
                else { GraphShape b = Bar(x, y + (h - 0.72f * Em) / 2, 0.72f * Em, 0.72f * Em, colors[i], 0, -1, -1); b.Round = Em * 0.16f; }
                T(s, Label, x + 1.15f * Em, y, -1, Look.Ink);
                x += w + 1.5f * Em;
            }
            return y + h + 0.85f * Em;
        }

        List<string> Names { get { return g.Series.ConvertAll(delegate(GraphSeries s) { return s.Name; }); } }

        struct Mark { public float X; public string Main, Under; }

        List<Mark> Dates(Func<DateTime, float> X, DateTime from, DateTime to, float room)
        {
            char step = time.Step;
            double days = (to - from).TotalDays;
            List<KeyValuePair<char, int>> tries = new List<KeyValuePair<char, int>>();
            Action<char, int[]> add = delegate(char c, int[] l) { foreach (int k in l) tries.Add(new KeyValuePair<char, int>(c, k)); };
            if (step == 'h') { if (days <= 4) add('h', new[] { 1, 2, 3, 6, 12 }); add('d', new[] { 1, 2, 7, 14 }); add('m', new[] { 1, 2, 3, 6 }); }
            else if (step == 'd') { if (days <= 75) add('d', new[] { 1, 2, 7, 14 }); add('m', new[] { 1, 2, 3, 6 }); }
            else if (step == 'm') add('m', new[] { 1, 2, 3, 6 });
            else if (step == 'q') add('q', new[] { 1, 2 });
            add('y', new[] { 1, 2, 5, 10, 20, 25, 50, 100 });
            List<Mark> best = null;
            foreach (KeyValuePair<char, int> t in tries)
            {
                List<Mark> l = new List<Mark>();
                char c = t.Key;
                int k = t.Value;
                DateTime at = c == 'y' ? new DateTime(from.Year, 1, 1) : c == 'm' || c == 'q' ? new DateTime(from.Year, from.Month, 1) : c == 'd' ? from.Date : new DateTime(from.Year, from.Month, from.Day, from.Hour, 0, 0);
                int shown = 0;
                float last = float.NegativeInfinity, half = 0;
                bool tight = false;
                int guard = 0, year = 0, day = 0, month = 0;
                for (; at <= to && guard++ < 4000; at = c == 'y' ? at.AddYears(1) : c == 'm' ? at.AddMonths(1) : c == 'q' ? at.AddMonths(3) : c == 'd' ? at.AddDays(1) : at.AddHours(1))
                {
                    if (at < from) continue;
                    if (c == 'y' && at.Year % k != 0 || c == 'm' && (at.Month - 1) % k != 0 || c == 'q' && ((at.Month - 1) / 3) % k != 0 || c == 'h' && at.Hour % k != 0) continue;
                    if (c == 'd' && k == 2 && (at - from.Date).Days % 2 != 0 || c == 'd' && k >= 7 && ((at - from.Date).Days) % k != 0) continue;
                    Mark m = new Mark { X = X(at), Under = "" };
                    if (c == 'y') m.Main = at.Year.ToString(CultureInfo.InvariantCulture);
                    else if (c == 'q') { m.Main = "Q" + ((at.Month - 1) / 3 + 1); if (!time.Bare && at.Year != year) m.Under = at.Year.ToString(CultureInfo.InvariantCulture); }
                    else if (c == 'm') { m.Main = GraphWords.Month(at.Month, culture); if (!time.Bare && at.Year != year) m.Under = at.Year.ToString(CultureInfo.InvariantCulture); }
                    else if (c == 'd') { m.Main = at.Day.ToString(CultureInfo.InvariantCulture); if (at.Month != month) { m.Main = lang == "fi" ? at.Day + "." + at.Month + "." : lang == "en" ? at.Day + " " + GraphWords.Month(at.Month, culture) : at.Day + ". " + GraphWords.Month(at.Month, culture); if (!time.Bare && at.Year != year) m.Under = at.Year.ToString(CultureInfo.InvariantCulture); } else if (lang == "fi" || lang == "de") m.Main += "."; }
                    else { m.Main = at.ToString("HH:mm", CultureInfo.InvariantCulture); if (at.Day != day) m.Under = lang == "fi" ? at.Day + "." + at.Month + "." : at.Day + " " + GraphWords.Month(at.Month, culture); }
                    year = at.Year; day = at.Day; month = at.Month;
                    float w = Math.Max(pen.Width(m.Main, Label), pen.Width(m.Under, Label)) / 2;
                    if (m.X - w < last + half + 0.55f * Em) tight = true;
                    last = m.X;
                    half = w;
                    l.Add(m);
                    shown++;
                }
                if (shown == 0) continue;
                best = l;
                if (!tight) return l;
            }
            return best ?? new List<Mark>();
        }

        float DatesHeight(List<Mark> l) { return 0.45f * Em + pen.Line(Label) * (l.Exists(delegate(Mark m) { return m.Under.Length > 0; }) ? 2 : 1); }

        void Write(List<Mark> l, float y, float left, float right)
        {
            foreach (Mark m in l)
            {
                float a = pen.Width(m.Main, Label) / 2, b = pen.Width(m.Under, Label) / 2, x = Math.Max(left + a, Math.Min(right - a, m.X));
                T(m.Main, Label, x, y + 0.4f * Em, 0, Look.Soft);
                if (m.Under.Length > 0) T(m.Under, Label, Math.Max(left + b, Math.Min(right - b, x)), y + 0.4f * Em + pen.Line(Label), 0, Look.Soft);
            }
        }

        double Rules(ref double min, ref double max)
        {
            foreach (GraphRule r in g.Rules)
            {
                if (r.At == "median" || r.At == "mean" || r.At == "average")
                {
                    double[] v = g.Series[Math.Max(0, Array.IndexOf(markedSeries, true))].Y;
                    r.Value = r.At == "median" ? Workspace.Stats.Median(v) : Workspace.Stats.Mean(v);
                    if (r.Name.Length == 0) r.Name = Word(r.At == "median" ? 2 : 1, lang);
                    r.At = "";
                }
                if (r.At.Length == 0 && !double.IsNaN(r.Value)) { min = Math.Min(min, r.Value); max = Math.Max(max, r.Value); }
            }
            return 0;
        }

        void Lay(Func<double, float> Y, Func<int, float> X, RectangleF plot, float left)
        {
            foreach (GraphRule r in g.Rules)
            {
                if (r.At.Length == 0 && !double.IsNaN(r.Value))
                {
                    float y = Y(r.Value);
                    if (y < plot.Top - 1 || y > plot.Bottom + 1) continue;
                    GraphShape line = Rule(left, y, plot.Right, y, Look.Ink);
                    line.Thick = Math.Max(1, Em * 0.09f);
                    line.Grow = GraphShape.After;
                    string s = (r.Name.Length > 0 ? r.Name + " " : "") + num.One(r.Value);
                    RectangleF spot = Free(new SizeF(pen.Width(s, Strong), pen.Line(Strong)), new[] { new PointF(plot.Right - pen.Width(s, Strong), y - pen.Line(Strong) - 0.2f * Em), new PointF(plot.Right - pen.Width(s, Strong), y + 0.12f * Em), new PointF(plot.Left + 0.4f * Em, y - pen.Line(Strong) - 0.2f * Em), new PointF((plot.Left + plot.Right - pen.Width(s, Strong)) / 2, y - pen.Line(Strong) - 0.2f * Em) });
                    GraphShape t = T(s, Strong, spot.X, spot.Y, -1, Look.Ink);
                    t.Halo = true;
                    t.Grow = GraphShape.After;
                    taken.Add(spot);
                }
                else if (r.At.Length > 0 && X != null)
                {
                    int i = g.Find(r.At);
                    if (i < 0) { Told.Add("The rule at \"" + r.At + "\" matches no label."); continue; }
                    float x = X(i);
                    GraphShape line = Rule(x, plot.Top, x, plot.Bottom, Look.Ink);
                    line.Grow = GraphShape.After;
                    if (r.Name.Length == 0) continue;
                    float w = pen.Width(r.Name, Label);
                    bool right = x + 0.4f * Em + w <= plot.Right;
                    GraphShape t = T(r.Name, Label, right ? x + 0.4f * Em : x - 0.4f * Em, plot.Top, right ? -1 : 1, Look.Ink);
                    t.Halo = true;
                    t.Grow = GraphShape.After;
                    taken.Add(Box(t));
                }
            }
        }

        float Flags { get { return g.Bands.Exists(delegate(GraphBand b) { return b.Name.Length > 0; }) ? pen.Line(Label) + 0.25f * Em : 0; } }

        void Bands(Func<int, float> X, float half, RectangleF plot)
        {
            List<float[]> at = new List<float[]>();
            List<string> names = new List<string>();
            foreach (GraphBand b in g.Bands)
            {
                int i = g.Find(b.From), j = b.To.Length > 0 ? g.Find(b.To) : g.Labels.Count - 1;
                if (i < 0 || j < 0) { Told.Add("The band from \"" + b.From + "\" to \"" + b.To + "\" matches no labels."); continue; }
                float a = Math.Max(plot.Left, X(Math.Min(i, j)) - half), z = Math.Min(plot.Right, X(Math.Max(i, j)) + half);
                GraphShape r = Bar(a, plot.Top, Math.Max(2, z - a), plot.Height, GraphColors.Mix(Look.Ink, Look.Ground, Look.Dark ? 0.9 : 0.945), -1, -1, -1);
                Shapes.Remove(r);
                Shapes.Insert(0, r);
                at.Add(new[] { a, z });
                names.Add(b.Name);
            }
            for (int k = 0; k < at.Count; k++)
            {
                if (names[k].Length == 0) continue;
                float a = at[k][0], z = at[k][1], pad = 0.4f * Em, w = pen.Width(names[k], Label), top = plot.Top + 0.2f * Em, x = float.NaN;
                List<float> tries = new List<float>();
                if (w > z - a - 2 * pad && z - a > 0.5f * Em) tries.Add((a + z - w) / 2);
                tries.Add(a + pad);
                tries.Add(a - pad - w);
                foreach (float q in tries)
                {
                    RectangleF r = new RectangleF(q, top, w, pen.Line(Label));
                    bool clear = q > plot.Left - 0.5f && r.Right < plot.Right + 0.5f && !taken.Exists(delegate(RectangleF o) { return o.IntersectsWith(r); });
                    for (int o = 0; o < at.Count && clear; o++) if (o != k && q < at[o][1] + 0.2f * Em && r.Right > at[o][0] - 0.2f * Em) clear = false;
                    if (clear) { x = q; break; }
                }
                string said = names[k];
                if (float.IsNaN(x))
                {
                    float next = plot.Right;
                    foreach (float[] o in at) if (o[0] > a + 1) next = Math.Min(next, o[0]);
                    x = a + pad;
                    said = Cut(said, Label, Math.Max(6 * Em, next - a - 1.5f * pad));
                }
                GraphShape t = T(said, Label, x, top, -1, Look.Soft);
                t.Halo = false;
                taken.Add(Box(t));
            }
        }

        void Above(Predicate<GraphShape> which)
        {
            List<GraphShape> l = Shapes.FindAll(which);
            Shapes.RemoveAll(which);
            foreach (GraphShape r in Shapes.FindAll(delegate(GraphShape q) { return q.Kind == GraphShape.Rule && q.Y == q.H && q.Grow == GraphShape.After; }))
            {
                List<GraphShape> cut = l.FindAll(delegate(GraphShape t) { return r.Y > t.Y + pen.Line(t.Font) * 0.18f && r.Y < t.Y + pen.Rise(t.Font) + 0.12f * Em; });
                if (cut.Count == 0) continue;
                cut.Sort(delegate(GraphShape a, GraphShape b) { return a.X.CompareTo(b.X); });
                float from = r.X;
                foreach (GraphShape t in cut)
                {
                    RectangleF b = Box(t);
                    if (b.Left - 0.35f * Em > from) Shapes.Insert(Shapes.IndexOf(r), new GraphShape { Kind = GraphShape.Rule, X = from, Y = r.Y, W = b.Left - 0.35f * Em, H = r.H, Fill = r.Fill, Thick = r.Thick, Grow = r.Grow, Dash = r.Dash });
                    from = Math.Max(from, b.Right + 0.35f * Em);
                }
                if (from >= r.W) Shapes.Remove(r); else r.X = from;
            }
            Shapes.AddRange(l);
        }

        RectangleF Free(SizeF size, PointF[] spots)
        {
            RectangleF best = new RectangleF(spots[0], size);
            double least = double.MaxValue;
            for (int k = 0; k < spots.Length; k++)
            {
                RectangleF r = new RectangleF(spots[k], size);
                double cost = Trouble(r) + k * 0.4;
                if (cost < least) { least = cost; best = r; }
            }
            return best;
        }

        double Trouble(RectangleF r)
        {
            double cost = 0;
            RectangleF wide = RectangleF.Inflate(r, 0.2f * Em, 0.05f * Em);
            foreach (RectangleF t in taken) { RectangleF c = RectangleF.Intersect(wide, t); if (c.Width > 0 && c.Height > 0) cost += 12 + 60.0 * c.Width * c.Height / Math.Max(1, wide.Width * wide.Height); }
            foreach (PointF[] l in drawn)
                for (int i = 1; i < l.Length; i++)
                    if (Crosses(l[i - 1], l[i], wide)) { cost += 8; break; }
            return cost;
        }

        static bool Crosses(PointF a, PointF b, RectangleF r)
        {
            if (Math.Max(a.X, b.X) < r.Left || Math.Min(a.X, b.X) > r.Right || Math.Max(a.Y, b.Y) < r.Top || Math.Min(a.Y, b.Y) > r.Bottom) return false;
            int n = (int)Math.Max(4, Math.Min(80, (Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y)) / 3));
            for (int i = 0; i <= n; i++) if (r.Contains(a.X + (b.X - a.X) * i / n, a.Y + (b.Y - a.Y) * i / n)) return true;
            return false;
        }

        sealed class Remark { public List<string> Lines; public float W, H; }

        int SeriesOf(GraphNote n) { return n.Series.Length > 0 ? g.Series.FindIndex(delegate(GraphSeries q) { return string.Equals(q.Name, n.Series, StringComparison.OrdinalIgnoreCase); }) : Math.Max(0, Array.IndexOf(markedSeries, true)); }

        List<Remark> Shapings(string text, float width)
        {
            List<Remark> r = new List<Remark>();
            float longest = 0;
            foreach (string word in text.Split(' ')) longest = Math.Max(longest, pen.Width(word, Label));
            foreach (float em in new[] { 15f, 11f, 8f, 6f, 4.5f })
            {
                float room = Math.Min(em * Em, width * 0.42f);
                if (r.Count > 0 && (room < longest || Broken(text, Label, room).Count > 4)) break;
                List<string> l = Wrap(text, Label, room, 4, true);
                if (r.Count > 0 && l.Count == r[r.Count - 1].Lines.Count) continue;
                Remark q = new Remark { Lines = l, H = l.Count * pen.Line(Label) };
                foreach (string s in l) q.W = Math.Max(q.W, pen.Width(s, Label));
                r.Add(q);
            }
            return r;
        }

        float Crown(Func<int, int, float> at, Func<float, float, double> tallest, Func<int, float> label, float high, float left, float right)
        {
            float most = 0;
            foreach (GraphNote n in g.Notes)
            {
                int i = g.Find(n.At), s = SeriesOf(n);
                if (n.Text.Length == 0 || i < 0 || s < 0) continue;
                float least = float.MaxValue, x = at(i, s);
                foreach (Remark q in Shapings(n.Text, right - left))
                {
                    float from = Math.Max(left, Math.Min(right - q.W, x - q.W / 2));
                    least = Math.Min(least, Math.Max(0, q.H + 0.7f * Em + label(i) - (float)(1 - tallest(from, from + q.W)) * high));
                }
                if (least < float.MaxValue) most = Math.Max(most, least);
            }
            return Math.Min(most, high * 0.34f);
        }

        static float Lead(RectangleF r, RectangleF m, float cx, float em, out PointF a, out PointF b)
        {
            float l = Math.Max(r.Left, m.Left), q = Math.Min(r.Right, m.Right), t = Math.Max(r.Top, m.Top), u = Math.Min(r.Bottom, m.Bottom), cy = m.Top + m.Height / 2;
            bool over = r.Bottom <= m.Top, under = r.Top >= m.Bottom, before = r.Right <= m.Left, after = r.Left >= m.Right;
            if (q >= l && (over || under))
            {
                float x = q - l > 0.6f * em ? Math.Max(l + 0.3f * em, Math.Min(q - 0.3f * em, cx)) : (l + q) / 2;
                a = new PointF(x, over ? r.Bottom : r.Top);
                b = new PointF(x, over ? m.Top : m.Bottom);
            }
            else if (u >= t && (before || after))
            {
                float y = Math.Max(t, Math.Min(u, r.Top + r.Height / 2));
                a = new PointF(before ? r.Right : r.Left, y);
                b = new PointF(before ? m.Left : m.Right, y);
            }
            else if (!over && !under || !before && !after) a = b = new PointF(cx, cy);
            else
            {
                a = new PointF(before ? r.Right : r.Left, over ? r.Bottom : r.Top);
                b = new PointF(before ? m.Left : m.Right, over ? m.Top : m.Bottom);
            }
            return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        }

        void Remarks(RectangleF[,] body, RectangleF[,] whole, RectangleF[] pile, RectangleF plot, bool rows)
        {
            foreach (GraphNote n in g.Notes)
            {
                if (n.Text.Length == 0) continue;
                int i = g.Find(n.At), s = SeriesOf(n);
                if (i < 0 || s < 0) { Told.Add("The note \"" + n.Text + "\" is at \"" + (i < 0 ? n.At : n.Series) + "\", which isn't in this chart."); continue; }
                RectangleF bar = body[i, s], all = whole[i, s], best = RectangleF.Empty;
                if (pile != null && n.Series.Length == 0) bar = all = pile[i];
                else if (pile != null && !rows) all = pile[i];
                if (float.IsNaN(bar.Y) || bar.Width <= 0 && !rows) continue;
                bool dot = bar.Width < Em && bar.Height < Em;
                RectangleF near = RectangleF.Inflate(all, 1.5f, 1.5f);
                List<RectangleF> others = taken.FindAll(delegate(RectangleF t) { return !near.Contains(t); });
                List<Remark> forms = Shapings(n.Text, plot.Width);
                Remark form = forms[0];
                PointF from = PointF.Empty, to = PointF.Empty;
                bool ahead = all.Right > bar.Right + 1 || all.Left > bar.Left - 1;
                float cx = !rows ? bar.Left + bar.Width / 2 : ahead ? all.Right - 0.3f * Em : all.Left + 0.3f * Em, cy = bar.Top + bar.Height / 2, long1 = 0;
                double least = double.MaxValue;
                int side = 0;
                bool bad = false;
                foreach (Remark q in forms)
                    foreach (float far in new[] { 0.45f, 1.3f, 2.4f, 3.8f, 5.4f, 7.2f })
                        for (int way = 0; way < 8; way++)
                        {
                            float d = far * Em, x = way == 0 || way == 5 ? cx - q.W / 2 : way == 1 || way == 6 ? cx - 0.3f * Em : way == 2 || way == 7 ? cx + 0.3f * Em - q.W : way == 3 ? (rows ? all.Right : bar.Right) + d + 0.1f * Em : (rows ? all.Left : bar.Left) - d - 0.1f * Em - q.W;
                            float y = way < 3 ? all.Top - d - q.H : way > 4 ? all.Bottom + d : dot || rows ? cy - q.H / 2 : bar.Top + 0.1f * Em, put = Math.Max(plot.Left, Math.Min(plot.Right - q.W, x));
                            RectangleF r = new RectangleF(put, y, q.W, q.H);
                            PointF a, b;
                            float len = Lead(r, way == 3 || way == 4 ? rows ? all : bar : all, cx, Em, out a, out b);
                            bool struck = len > 0.8f * Em && others.Exists(delegate(RectangleF t) { return Crosses(a, b, t); });
                            double trouble = Trouble(r) + (struck ? 25 : 0) + (r.Top < plot.Top - 0.2f * Em ? 40 : 0) + (r.Bottom > plot.Bottom ? 60 : 0);
                            double cost = trouble + far * 0.9 + way * 0.12 + (q.Lines.Count - forms[0].Lines.Count) * 0.8 + len / Em * 0.25 + (a.X != b.X && a.Y != b.Y ? 2.5 : 0) + (rows && way == (ahead ? 4 : 3) ? 3 : 0);
                            if (len > 0.8f * Em) foreach (PointF[] l in drawn) for (int k = 1; k < l.Length; k++) if (Meet(a, b, l[k - 1], l[k])) { cost += 1.5; break; }
                            if (cost >= least) continue;
                            least = cost;
                            best = r;
                            form = q;
                            from = a;
                            to = b;
                            long1 = len;
                            bad = trouble >= 12;
                            side = way == 1 || way == 3 || way == 6 ? -1 : way == 2 || way == 4 || way == 7 ? 1 : Math.Abs(put - x) < 0.5f * Em ? 0 : put < x ? 1 : -1;
                        }
                if (long1 > 0.8f * Em)
                {
                    float k0 = 0.12f * Em / long1, k1 = (dot ? 0.3f : 0.2f) * Em / long1;
                    GraphShape line = Rule(from.X + (to.X - from.X) * k0, from.Y + (to.Y - from.Y) * k0, to.X - (to.X - from.X) * k1, to.Y - (to.Y - from.Y) * k1, Look.Foot);
                    line.Grow = GraphShape.After;
                    drawn.Add(new[] { from, to });
                }
                for (int k = 0; k < form.Lines.Count; k++)
                {
                    GraphShape t = T(form.Lines[k], Label, side < 0 ? best.Left : side > 0 ? best.Right : best.Left + best.Width / 2, best.Top + k * pen.Line(Label), side, Look.Ink);
                    t.Halo = g.Kind != "area" || best.Bottom <= cy;
                    t.Grow = GraphShape.After;
                }
                taken.Add(best);
                if (bad) Told.Add("The note \"" + n.Text + "\" finds no free place in the chart: make it shorter, or say it in the text.");
            }
        }

        static bool Meet(PointF a, PointF b, PointF c, PointF d)
        {
            return Turn(a, b, c) * Turn(a, b, d) < 0 && Turn(c, d, a) * Turn(c, d, b) < 0;
        }

        static double Turn(PointF a, PointF b, PointF c) { return ((double)b.X - a.X) * (c.Y - a.Y) - ((double)b.Y - a.Y) * (c.X - a.X); }

        string LabelAt(int i) { return time != null ? time.Name(i, culture, true) : g.Labels[i]; }

        double Part(int i, int s, double sum) { double v = g.Series[s].At(i); return sum == 0 ? double.NaN : v / sum * 100; }

        double[] Sums(bool absolute)
        {
            double[] r = new double[g.Labels.Count];
            for (int i = 0; i < r.Length; i++) foreach (GraphSeries s in g.Series) if (!double.IsNaN(s.At(i))) r[i] += absolute ? Math.Abs(s.At(i)) : s.At(i);
            return r;
        }

        string Percent(double v) { return new GraphNumbers(lang, "%", "", v < 10 && v != Math.Floor(v) && g.Decimals != 0 ? 1 : 0, new[] { v }).Full(v); }

        float Columns(float y, float room, bool stacked, bool share)
        {
            float began = y;
            int n = g.Labels.Count, m = g.Series.Count;
            float w = x1 - x0;
            double min = 0, max = 0;
            double[] sums = Sums(true), up = new double[n], down = new double[n];
            for (int i = 0; i < n; i++)
                for (int s = 0; s < m; s++)
                {
                    double v = share ? Part(i, s, sums[i]) : g.Series[s].At(i);
                    if (double.IsNaN(v)) continue;
                    if (stacked) { if (v >= 0) up[i] += v; else down[i] += v; min = Math.Min(min, down[i]); max = Math.Max(max, up[i]); }
                    else { min = Math.Min(min, v); max = Math.Max(max, v); if (g.Series[s].Ranged(i)) { min = Math.Min(min, g.Series[s].Low[i]); max = Math.Max(max, g.Series[s].High[i]); } }
                }
            if (share) { max = 100; min = 0; }
            Rules(ref min, ref max);
            if (m > 1) { List<string> names = Names; List<Color> colors = new List<Color>(tones); y = Key(y, names, colors, false); }
            float slot = w / n, thin = m == 1 || stacked ? Math.Min(slot * (n > 30 ? 0.82f : 0.66f), (n <= 4 ? 7f : 4.8f) * Em) : Math.Min(slot * 0.8f, m * 4.2f * Em) / m;
            bool brief = false, shown = !stacked && g.Values >= 0 && (g.Values > 0 || n * m <= 18);
            if (shown)
            {
                float fit = m == 1 ? slot - 0.35f * Em : thin + 0.15f * Em;
                bool all = true, some = true;
                foreach (GraphSeries s in g.Series) foreach (double v in s.Y) if (!double.IsNaN(v)) { if (pen.Width(num.Full(v), Label) > fit) all = false; if (pen.Width(num.Brief(v), Label) > fit) some = false; }
                if (!all) { if (some) brief = true; else shown = false; }
            }
            bool axis = !shown;
            Quiet = shown && !brief && m == 1;
            double lo, hi, step;
            Range(min, max, true, free ? 4 : 5, out lo, out hi, out step);
            if (share) { lo = 0; hi = 100; step = 25; }
            if (!axis) { lo = min; hi = max; if (hi <= lo) hi = lo + 1; }
            List<double> ticks = axis ? TicksOf(lo, hi, step) : new List<double>();
            GraphNumbers keep = num;
            if (share) num = new GraphNumbers(lang, "%", "", 0, new[] { 100.0 });
            float left = axis ? x0 + Gutter(ticks, step, hi) : x0;
            slot = (x1 - left) / n;
            thin = m == 1 || stacked ? Math.Min(slot * (n > 30 ? 0.82f : 0.66f), (n <= 4 ? 7f : 4.8f) * Em) : Math.Min(slot * 0.8f, m * 4.2f * Em) / m;
            Func<int, float> X = delegate(int i) { return left + slot * (i + 0.5f); };
            List<Mark> dates = null;
            List<List<string>> names1 = null;
            float under;
            if (time != null)
            {
                dates = Dates(delegate(DateTime t) { int k = Array.FindIndex(time.At, delegate(DateTime d) { return d >= t; }); return X(k < 0 ? n - 1 : k); }, time.At[0], time.At[n - 1], 0);
                under = DatesHeight(dates);
            }
            else
            {
                float gap = g.Labels.Exists(delegate(string l) { return Torn(l, slot - 0.4f * Em); }) ? 0.15f * Em : 0.4f * Em;
                names1 = g.Labels.ConvertAll(delegate(string l) { return Wrap(l, Label, slot - gap, 3, false); });
                int most = 1;
                foreach (List<string> l in names1) most = Math.Max(most, l.Count);
                under = 0.45f * Em + most * pen.Line(Label);
            }
            bool minus = min < 0, totals = stacked && !share && g.Values >= 0 && n <= 14;
            float head = shown || totals ? pen.Line(Strong) + 0.35f * Em : axis ? 0.4f * Em + pen.Line(Label) * 0.5f : 0.3f * Em, tail = shown && minus ? pen.Line(Label) + 0.2f * Em : 0, rim = Flags == 0 ? head * 0.8f : head * (shown || totals ? 1 : 0.8f) + Flags;
            head += Flags;
            float high = free ? Math.Max(11 * Em, Math.Min(17 * Em, w * 0.36f)) : Math.Max(4 * Em, began + room - y - head - tail - under);
            Func<int, int, float> Mid = delegate(int i, int s) { return m == 1 || stacked ? X(i) : X(i) - thin * m / 2 + thin * (s + 0.5f); };
            float lift = Crown(Mid, delegate(float a, float b)
            {
                double top = 0;
                for (int i = 0; i < n; i++) for (int s = 0; s < m; s++)
                {
                    float x = Mid(i, s), wing = Math.Max(thin / 2, shown ? pen.Width(brief ? num.Brief(g.Series[s].At(i)) : num.Full(g.Series[s].At(i)), Label) / 2 : 0);
                    double v = stacked ? up[i] : g.Series[s].At(i);
                    if (!double.IsNaN(v) && x + wing > a && x - wing < b) top = Math.Max(top, (Math.Max(0, v) - lo) / (hi - lo));
                }
                return top;
            }, delegate { return 0; }, high, left, x1);
            if (!free) high -= lift;
            float t0 = y + head + lift, t1 = t0 + high;
            Func<double, float> Y = delegate(double v) { return (float)(t1 - (v - lo) / (hi - lo) * high); };
            Plot = new RectangleF(left, t0, x1 - left, high);
            Bands(X, slot / 2, new RectangleF(left, t0 - rim, x1 - left, high + rim));
            if (axis) Grid(ticks, step, hi, Y, x0, x1, true);
            float zero = Y(Math.Max(lo, Math.Min(hi, 0)));
            int fore = g.Forecast.Length > 0 ? g.Find(g.Forecast) : -1;
            RectangleF[,] body = new RectangleF[n, m], whole = new RectangleF[n, m];
            RectangleF[] pile = stacked ? new RectangleF[n] : null;
            float cut = Math.Max(1, Em * 0.09f);
            for (int i = 0; i < n; i++)
            {
                double pos = 0, neg = 0;
                GraphZone z = new GraphZone { R = new RectangleF(left + slot * i, t0 - head, slot, high + head + tail), At = i, Head = LabelAt(i) };
                int lastUp = -1, lastDown = -1;
                if (stacked) for (int s = 0; s < m; s++) { double v = share ? Part(i, s, sums[i]) : g.Series[s].At(i); if (v > 0) lastUp = s; else if (v < 0) lastDown = s; }
                for (int s = 0; s < m; s++)
                {
                    double raw = g.Series[s].At(i), v = share ? Part(i, s, sums[i]) : raw;
                    body[i, s] = whole[i, s] = new RectangleF(X(i), float.NaN, 0, 0);
                    if (double.IsNaN(v)) continue;
                    double from = stacked ? v >= 0 ? pos : neg : 0;
                    if (stacked) { if (v >= 0) pos += v; else neg += v; }
                    float a = stacked ? Y(from) : zero, b = Y(stacked ? from + v : v), bx = X(i) - (m == 1 || stacked ? thin / 2 : thin * m / 2 - thin * s), bw = m == 1 || stacked ? thin : thin - Math.Max(1, thin * 0.07f);
                    float yt = Math.Min(a, b), hh = Math.Abs(b - a);
                    if (stacked && from != 0 && hh > cut * 2) { hh -= cut; if (v < 0) yt += cut; }
                    Color c = Shade(i, s);
                    if (m == 1 && v < 0 && max > 0 && !someAt && g.Series[0].Color.IsEmpty && g.Slices.Count == 0) c = GraphColors.Mix(Look.Ink, Look.Ground, 0.45);
                    bool end = !stacked || (v >= 0 ? s == lastUp : s == lastDown);
                    GraphShape r = Bar(bx, yt, bw, v == 0 ? 0 : Math.Max(1, hh), c, end ? v >= 0 ? 1 : 3 : -1, i, s);
                    r.Grow = GraphShape.Up;
                    r.Base = zero;
                    r.Wait = i * Math.Min(30.0, 260.0 / n);
                    if (fore >= 0 && i >= fore) { r.Dash = true; r.Thick = Math.Max(1, Em * 0.1f); }
                    taken.Add(new RectangleF(bx, yt, bw, hh));
                    body[i, s] = whole[i, s] = new RectangleF(bx, yt, bw, hh);
                    z.Names.Add(g.Series[s].Name);
                    z.Values.Add(share ? num.Full(v) + "  (" + keep.Full(raw) + ")" : keep.Full(raw) + (stacked ? "" : Between(s, i)));
                    z.Colors.Add(tones[s]);
                    if (!stacked && g.Series[s].Ranged(i))
                    {
                        float hi1 = Y(g.Series[s].High[i]), lo1 = Y(g.Series[s].Low[i]);
                        Whisker(bx + bw / 2, lo1, hi1, i, s, r.Wait, false);
                        if (v >= 0) { hh += yt - Math.Min(yt, hi1); yt = Math.Min(yt, hi1); } else hh = Math.Max(yt + hh, lo1) - yt;
                    }
                    if (shown)
                    {
                        bool loud = someAt && markedAt[i] || someSeries && markedSeries[s] || !someAt && !someSeries && m == 1 && n <= 6;
                        GraphShape t = T(brief ? keep.Brief(raw) : keep.Full(raw), loud ? Strong : Label, bx + bw / 2, v >= 0 ? yt - pen.Line(Label) - 0.12f * Em : yt + hh + 0.1f * Em, 0, someAt && !markedAt[i] || someSeries && !markedSeries[s] ? Look.Soft : Look.Ink);
                        t.Grow = GraphShape.After;
                        t.Wait = r.Wait;
                        t.At = i;
                        taken.Add(Box(t));
                        whole[i, s] = RectangleF.Union(whole[i, s], Box(t));
                    }
                    else if (stacked && g.Values >= 0 && hh >= pen.Line(Label) * 1.15f)
                    {
                        string say = share ? num.Full(v) : keep.Brief(raw, 3, keep.Small);
                        if (pen.Width(say, Label) > bw - 0.3f * Em) say = share ? num.Bare(v) : keep.Brief(raw, 2, false);
                        if (pen.Width(say, Label) <= bw - 0.2f * Em) { GraphShape t = T(say, Label, bx + bw / 2, yt + (hh - pen.Line(Label)) / 2, 0, GraphColors.Upon(c, Color.White, Color.FromArgb(0x14, 0x15, 0x17))); t.Grow = GraphShape.After; t.At = i; t.Series = s; }
                    }
                }
                if (totals && m > 1)
                {
                    double sum = pos + neg;
                    string say = keep.Full(sum);
                    if (pen.Width(say, Strong) > slot - 0.2f * Em) say = keep.Brief(sum);
                    if (pen.Width(say, Strong) <= slot) { GraphShape t = T(say, Strong, X(i), Y(pos) - pen.Line(Strong) - 0.12f * Em, 0, Look.Ink); t.Grow = GraphShape.After; t.At = i; taken.Add(Box(t)); pile[i] = Box(t); }
                }
                if (stacked) for (int s = 0; s < m; s++) if (!float.IsNaN(body[i, s].Y)) pile[i] = pile[i].Height > 0 ? RectangleF.Union(pile[i], body[i, s]) : body[i, s];
                if (stacked) { z.Names.Reverse(); z.Values.Reverse(); z.Colors.Reverse(); if (!share && m > 1) { z.Names.Add(Word(3, lang)); z.Values.Add(keep.Full(pos + neg)); z.Colors.Add(Color.Empty); } }
                if (z.Values.Count > 0) Zones.Add(z);
            }
            if (!axis || lo > 0 || lo < 0) Rule(axis ? x0 : left, zero, x1, zero, Look.Foot);
            num = keep;
            Lay(Y, X, Plot, axis ? x0 : left);
            if (g.Rules.Count > 0) Above(delegate(GraphShape t) { return t.Kind == GraphShape.Text && t.Grow == GraphShape.After && t.At >= 0; });
            float ly = t1 + tail;
            if (dates != null) Write(dates, ly, left, x1);
            else for (int i = 0; i < n; i++) for (int k = 0; k < names1[i].Count; k++) { GraphShape t = T(names1[i][k], someAt && markedAt[i] ? Strong : Label, X(i), ly + 0.4f * Em + k * pen.Line(Label), 0, someAt && markedAt[i] ? Look.Ink : Look.Soft); t.At = i; }
            Remarks(body, whole, pile, new RectangleF(left, t0 - head - lift, x1 - left, high + head + lift), false);
            return ly + under;
        }

        float Rows(float y, float room, bool stacked, bool share)
        {
            int n = g.Labels.Count, m = g.Series.Count;
            float w = x1 - x0, began = y;
            double min = 0, max = 0;
            double[] sums = Sums(true), pos = new double[n], neg = new double[n];
            for (int i = 0; i < n; i++)
                for (int s = 0; s < m; s++)
                {
                    double v = share ? Part(i, s, sums[i]) : g.Series[s].At(i);
                    if (double.IsNaN(v)) continue;
                    if (stacked) { if (v >= 0) pos[i] += v; else neg[i] += v; min = Math.Min(min, neg[i]); max = Math.Max(max, pos[i]); }
                    else { min = Math.Min(min, v); max = Math.Max(max, v); if (g.Series[s].Ranged(i)) { min = Math.Min(min, g.Series[s].Low[i]); max = Math.Max(max, g.Series[s].High[i]); } }
                }
            if (share) { min = 0; max = 100; }
            Rules(ref min, ref max);
            if (max <= min) max = min + 1;
            if (m > 1) y = Key(y, Names, new List<Color>(tones), false);
            float widest = 0, line = pen.Line(Label);
            foreach (string l in g.Labels) widest = Math.Max(widest, pen.Width(l, Label));
            float left = free ? 0 : began + room - y;
            bool above = widest > w * 0.4f || !free && n <= 5 && left / n > 4.4f * Em && widest > w * 0.16f;
            int bars = m == 1 || stacked ? 1 : m;
            float name = above ? 0 : Math.Min(widest, w * 0.38f) + 0.9f * Em, thick, row;
            if (free) { thick = bars == 1 ? 1.4f * Em : 1.05f * Em; row = above ? line + 0.25f * Em + thick * bars + 1.05f * Em : thick * bars + (bars == 1 ? 0.72f * Em : 1.0f * Em); }
            else
            {
                float ruled = g.Rules.Exists(delegate(GraphRule r) { return r.At.Length == 0; }) ? line + 0.3f * Em : 0;
                row = Math.Min((left - ruled) / n, (above ? 6.4f : 4.2f) * Em * (bars > 1 ? 1.5f : 1));
                float inner = above ? row - line - 0.25f * Em : row;
                thick = Math.Max(1.5f, Math.Min(inner * (n > 20 ? 0.8f : 0.66f), 2.7f * Em * bars) / bars);
                if (row < line * 0.95f) Told.Add(n + " rows are too many for this height: the names touch each other. Leave the height out, then it grows with the rows, or show fewer.");
            }
            float valued = 0, valuedLeft = 0;
            bool shown = g.Values >= 0 && !share;
            string[,] say = new string[n, m];
            for (int i = 0; i < n; i++)
            {
                if (stacked) { if (shown) valued = Math.Max(valued, pen.Width(num.Full(pos[i] + neg[i]), Strong)); continue; }
                for (int s = 0; s < m; s++) { double v = g.Series[s].At(i); if (double.IsNaN(v)) continue; say[i, s] = num.Full(v); float q = pen.Width(say[i, s], Strong); if (v >= 0) valued = Math.Max(valued, q); else valuedLeft = Math.Max(valuedLeft, q); }
            }
            if (!shown) valued = valuedLeft = 0;
            Quiet = shown && !stacked;
            float a = x0 + name + (min < 0 ? valuedLeft + 0.4f * Em : 0), b = x1 - (valued > 0 ? valued + 0.45f * Em : 0);
            Func<double, float> X = delegate(double v) { return (float)(a + (v - min) / (max - min) * (b - a)); };
            float zero = X(0), top = y;
            bool ruling = g.Rules.Exists(delegate(GraphRule r) { return r.At.Length == 0 && !double.IsNaN(r.Value); });
            if (ruling) y += line + 0.35f * Em;
            float y1 = y;
            Plot = new RectangleF(a, y, b - a, row * n);
            RectangleF[,] body = new RectangleF[n, m], whole = new RectangleF[n, m];
            RectangleF[] pile = stacked ? new RectangleF[n] : null;
            float cut = Math.Max(1, Em * 0.09f);
            for (int i = 0; i < n; i++)
            {
                float ry = y + row * i, by = above ? ry + line + 0.25f * Em : ry + (row - thick * bars) / 2;
                bool loud = someAt && markedAt[i];
                GraphZone z = new GraphZone { R = new RectangleF(x0, ry, w, row), At = i, Head = LabelAt(i) };
                if (above) { GraphShape t = T(Cut(g.Labels[i], loud ? Strong : Label, w), loud ? Strong : Label, x0, ry, -1, Look.Ink); t.At = i; }
                else
                {
                    List<string> l = Wrap(g.Labels[i], Label, name - 0.8f * Em, row >= line * 1.9f ? 2 : 1, false);
                    if (l[l.Count - 1].EndsWith("\u2026", StringComparison.Ordinal) && !g.Labels[i].EndsWith("\u2026", StringComparison.Ordinal)) cutNames.Add(g.Labels[i]);
                    for (int k = 0; k < l.Count; k++) { GraphShape t = T(l[k], loud ? Strong : Label, x0, ry + (row - line * l.Count) / 2 + k * line, -1, Look.Ink); t.At = i; }
                }
                double p = 0, q = 0;
                int lastUp = -1, lastDown = -1;
                if (stacked) for (int s = 0; s < m; s++) { double v = g.Series[s].At(i); if (v > 0) lastUp = s; else if (v < 0) lastDown = s; }
                for (int s = 0; s < m; s++)
                {
                    double raw = g.Series[s].At(i), v = share ? Part(i, s, sums[i]) : raw;
                    body[i, s] = whole[i, s] = new RectangleF(float.NaN, float.NaN, 0, 0);
                    if (double.IsNaN(v)) continue;
                    double from = stacked ? v >= 0 ? p : q : 0;
                    if (stacked) { if (v >= 0) p += v; else q += v; }
                    float xa = X(from), xb = X(from + v), yy = by + (stacked ? 0 : thick * s), hh = bars > 1 ? thick - Math.Max(1, thick * 0.08f) : thick, xl = Math.Min(xa, xb), ww = Math.Abs(xb - xa);
                    if (stacked && from != 0 && ww > cut * 2) { ww -= cut; if (v >= 0) xl += cut; }
                    Color c = Shade(i, s);
                    if (m == 1 && v < 0 && max > 0 && !someAt && g.Series[0].Color.IsEmpty && g.Slices.Count == 0) c = GraphColors.Mix(Look.Ink, Look.Ground, 0.45);
                    bool end = !stacked || (v >= 0 ? s == lastUp : s == lastDown);
                    GraphShape r = Bar(xl, yy, v == 0 ? 0 : Math.Max(1.5f, ww), hh, c, end ? v >= 0 ? 2 : 4 : -1, i, s);
                    r.Grow = GraphShape.Across;
                    r.Base = zero;
                    r.Wait = i * Math.Min(30.0, 260.0 / n);
                    taken.Add(new RectangleF(xl, yy, ww, hh));
                    body[i, s] = whole[i, s] = new RectangleF(xl, yy, ww, hh);
                    if (stacked) pile[i] = pile[i].Height > 0 ? RectangleF.Union(pile[i], body[i, s]) : body[i, s];
                    z.Names.Add(g.Series[s].Name);
                    z.Values.Add(share ? Percent(v) + "  (" + num.Full(raw) + ")" : num.Full(raw) + (stacked ? "" : Between(s, i)));
                    z.Colors.Add(tones[s]);
                    if (!stacked && g.Series[s].Ranged(i))
                    {
                        float x2 = X(g.Series[s].High[i]), x3 = X(g.Series[s].Low[i]);
                        Whisker(yy + hh / 2, x3, x2, i, s, r.Wait, true);
                        if (v >= 0) ww = Math.Max(xl + ww, x2) - xl; else { ww += xl - Math.Min(xl, x3); xl = Math.Min(xl, x3); }
                    }
                    if (stacked)
                    {
                        string t0 = share ? Percent(v) : num.Brief(raw, 3, num.Small);
                        if (g.Values >= 0 && pen.Width(t0, Label) <= ww - 0.5f * Em && hh >= line * 0.95f) { GraphShape t = T(t0, Label, xl + ww / 2, yy + (hh - line) / 2, 0, GraphColors.Upon(c, Color.White, Color.FromArgb(0x14, 0x15, 0x17))); t.Grow = GraphShape.After; t.At = i; t.Series = s; }
                    }
                    else if (shown)
                    {
                        GraphShape t = T(say[i, s], loud || someSeries && markedSeries[s] || !someAt && !someSeries && m == 1 ? Strong : Label, v >= 0 ? xl + ww + 0.4f * Em : xl - 0.4f * Em, yy + (hh - line) / 2, v >= 0 ? -1 : 1, someAt && !loud || someSeries && !markedSeries[s] ? Look.Soft : Look.Ink);
                        t.Grow = GraphShape.After;
                        t.Wait = r.Wait;
                        t.At = i;
                        taken.Add(Box(t));
                        whole[i, s] = RectangleF.Union(whole[i, s], Box(t));
                    }
                }
                if (stacked && shown) { GraphShape t = T(num.Full(p + q), Strong, X(Math.Max(0, p)) + 0.4f * Em, by + (thick - line) / 2, -1, Look.Ink); t.Grow = GraphShape.After; t.At = i; taken.Add(Box(t)); pile[i] = pile[i].Height > 0 ? RectangleF.Union(pile[i], Box(t)) : Box(t); }
                if (stacked && !share && m > 1) { z.Names.Add(Word(3, lang)); z.Values.Add(num.Full(p + q)); z.Colors.Add(Color.Empty); }
                if (z.Values.Count > 0) Zones.Add(z);
            }
            float y2 = y + row * n;
            if (min < 0) Rule(zero, y1, zero, y2, Look.Foot);
            foreach (GraphRule r in g.Rules)
            {
                if (r.At.Length > 0 || double.IsNaN(r.Value)) continue;
                float x = X(r.Value);
                GraphShape l = Rule(x, y1 - 0.2f * Em, x, y2, Look.Ink);
                l.Grow = GraphShape.After;
                string s = (r.Name.Length > 0 ? r.Name + " " : "") + num.One(r.Value);
                float half = pen.Width(s, Strong) / 2;
                GraphShape t = T(s, Strong, Math.Max(x0 + half, Math.Min(x1 - half, x)), top, 0, Look.Ink);
                t.Grow = GraphShape.After;
            }
            Remarks(body, whole, pile, new RectangleF(a, y1, x1 - a, row * n), true);
            return free ? y2 - (above ? 0.75f : 0.3f) * Em : y2;
        }

        readonly List<string> cutNames = new List<string>();
        public List<string> CutNames { get { return cutNames; } }

        float Lines(float y, float room, bool area)
        {
            int m = g.Series.Count, n = g.Xy ? 0 : g.Labels.Count;
            float w = x1 - x0, began = y, line = pen.Line(Label);
            bool stacked = area && m > 1;
            double min = double.PositiveInfinity, max = double.NegativeInfinity, xa = double.PositiveInfinity, xb = double.NegativeInfinity;
            double[] below = new double[n];
            foreach (GraphSeries s in g.Series)
            {
                for (int i = 0; i < s.Y.Length; i++)
                {
                    double v = s.Y[i];
                    if (double.IsNaN(v)) continue;
                    if (stacked && i < n) { below[i] += v; v = below[i]; }
                    min = Math.Min(min, v);
                    max = Math.Max(max, v);
                    if (!stacked && s.Ranged(i)) { min = Math.Min(min, s.Low[i]); max = Math.Max(max, s.High[i]); }
                    if (s.X != null && i < s.X.Length && !double.IsNaN(s.X[i])) { xa = Math.Min(xa, s.X[i]); xb = Math.Max(xb, s.X[i]); }
                }
            }
            Rules(ref min, ref max);
            bool log = g.Log && min > 0;
            if (g.Log && !log) Told.Add("A log scale needs values above 0, so this axis is normal.");
            int fore = g.Forecast.Length > 0 ? g.Xy ? -1 : g.Find(g.Forecast) : -1;
            if (g.Forecast.Length > 0 && fore < 0 && !g.Xy) Told.Add("forecast \"" + g.Forecast + "\" matches no label.");
            Func<int, int, double> Vx = delegate(int s, int i) { return g.Series[s].X != null ? g.Series[s].X[i] : time != null ? time.Place(i) : i; };
            if (!g.Xy) { xa = time != null ? time.Place(0) : 0; xb = time != null ? time.Place(n - 1) : n - 1; }
            if (xb <= xa) xb = xa + 1;
            string[] tail = new string[m], amount = new string[m];
            int[] end = new int[m];
            float wide = 0;
            bool named = m > 1, key = false;
            double[] ends = new double[m];
            for (int s = 0; s < m; s++)
            {
                double[] v = g.Series[s].Y;
                end[s] = v.Length - 1;
                while (end[s] >= 0 && double.IsNaN(v[end[s]])) end[s]--;
                ends[s] = end[s] < 0 ? double.NaN : v[end[s]];
            }
            amount = num.Alike(ends, m == 1 || log || num.Small || num.Unit.Length > 8);
            bool[] early = new bool[m];
            if (m > 1 && !stacked) for (int s = 0; s < m; s++) early[s] = end[s] >= 0 && (g.Xy ? Vx(s, end[s]) < xb - 0.03 * (xb - xa) : end[s] < n - 1);
            for (int s = 0; s < m; s++)
            {
                tail[s] = m > 1 ? g.Series[s].Name : "";
                if (g.Values < 0) amount[s] = "";
                if (early[s]) continue;
                wide = Math.Max(wide, pen.Width(tail[s], Strong) + (tail[s].Length > 0 && amount[s].Length > 0 ? 0.45f * Em : 0) + pen.Width(amount[s], Label));
            }
            if (named && wide > w * 0.32f)
            {
                wide = 0;
                for (int s = 0; s < m; s++) if (!early[s]) wide = Math.Max(wide, Math.Max(pen.Width(tail[s], Strong), pen.Width(amount[s], Label)));
                if (wide > w * 0.3f) { key = true; wide = 0; for (int s = 0; s < m; s++) if (!early[s]) wide = Math.Max(wide, pen.Width(amount[s], Label)); }
                else two = true;
            }
            if (m > 9 && !someSeries) { key = true; }
            if (key) y = Key(y, tail.Length > 0 ? new List<string>(tail) : Names, new List<Color>(tones), true);
            float right = x1 - (wide > 0 ? wide + 0.95f * Em : 0.5f * Em);
            float near = (right - x0) / Math.Max(1, n - 1);
            if (time != null) for (int i = 1; i < n; i++) near = Math.Min(near, (float)((time.Place(i) - time.Place(i - 1)) / (xb - xa) * (right - x0)));
            bool direct = m == 1 && !g.Xy && !area && n <= 13 && g.Values >= 0 && g.Rules.Count == 0 && !log && double.IsNaN(g.From) && double.IsNaN(g.To), brief = false;
            if (direct)
            {
                bool all = true, some = true;
                for (int i = 0; i < n; i++) { double v = g.Series[0].At(i); if (double.IsNaN(v)) continue; if (pen.Width(num.Full(v), Strong) > near - 0.2f * Em) all = false; if (pen.Width(num.Brief(v), Strong) > near - 0.1f * Em) some = false; }
                if (!all) { if (some) brief = true; else direct = false; }
            }
            Quiet = direct && !brief;
            double lo, hi, step;
            Range(min, max, area, free ? 4 : 5, out lo, out hi, out step);
            List<double> ticks = new List<double>();
            if (log)
            {
                lo = Math.Pow(10, Math.Floor(Math.Log10(min) + 1e-9)); hi = max;
                bool few = Math.Log10(hi / lo) < 2.2;
                for (double d = lo; d <= hi * 1.0001; d *= 10) foreach (double k in few ? new[] { 1.0, 2, 5 } : new[] { 1.0 }) if (d * k <= hi * 1.0001) ticks.Add(d * k);
                if (few && min > lo * 2) { lo = ticks.FindLast(delegate(double t) { return t <= min; }); ticks.RemoveAll(delegate(double t) { return t < lo; }); }
            }
            else if (!direct) ticks = TicksOf(lo, hi, step);
            else { double by = (max - min) * 0.04; if (min > 0 && lo == 0) lo = Math.Max(0, min - (max - min) * 0.35); else lo = min - by; hi = max; if (hi <= lo) hi = lo + 1; }
            float left = x0;
            if (!direct)
            {
                if (log) { float q = 0; foreach (double t in ticks) q = Math.Max(q, pen.Width(num.Brief(t, 3, num.Small), Label)); left += q + 0.9f * Em; }
                else left += Gutter(ticks, step, hi);
            }
            else { left += pen.Width(brief ? num.Brief(g.Series[0].At(0)) : num.Full(g.Series[0].At(0)), Strong) / 2; if (wide > 0) right = x1 - Math.Max(0.4f * Em, pen.Width(amount[0], Strong) / 2 + 0.2f * Em); }
            Func<double, float> X = delegate(double v) { return (float)(left + (v - xa) / (xb - xa) * (right - left)); };
            Func<int, float> Xi = delegate(int i) { return X(time != null ? time.Place(i) : i); };
            List<Mark> dates = null;
            float under = 0;
            double xstep = 0;
            if (time != null)
            {
                DateTime a = time.At[0];
                dates = Dates(delegate(DateTime t) { return X(time.Step == 'y' ? t.Year + (t.DayOfYear - 1) / 365.25 : time.Step == 'm' || time.Step == 'q' ? t.Year * 12 + t.Month - 1 : (t - new DateTime(1970, 1, 1)).TotalDays); }, time.At[0], time.At[n - 1], 0);
                under = DatesHeight(dates);
            }
            else if (g.Xy) { xstep = Nice(xb - xa, 6, false); under = 0.45f * Em + line + (g.XName.Length > 0 ? line : 0); }
            else under = 0.45f * Em + line;
            float head = direct ? pen.Line(Strong) + 0.5f * Em : 0.4f * Em + line * 0.5f, rim = g.Xy || Flags == 0 ? head * 0.6f : head * (direct ? 1 : 0.6f) + Flags;
            if (!g.Xy) head += Flags;
            float high = free ? Math.Max(11 * Em, Math.Min(18 * Em, w * (direct ? 0.27f : 0.37f))) : Math.Max(4 * Em, began + room - y - head - under);
            float lift = g.Xy ? 0 : Crown(delegate(int i, int s) { return Xi(i); }, delegate(float a, float b)
            {
                double top = 0;
                for (int i = 0; i < n; i++)
                {
                    if (Xi(i) < a - 0.3f * Em || Xi(i) > b + 0.3f * Em) continue;
                    double all = 0;
                    foreach (GraphSeries q in g.Series)
                    {
                        double v = q.At(i);
                        if (double.IsNaN(v)) continue;
                        all += v;
                        if (stacked) v = all;
                        top = Math.Max(top, log ? Math.Log(Math.Max(v, lo) / lo) / Math.Log(hi / lo) : (v - lo) / (hi - lo));
                    }
                }
                return top;
            }, delegate(int i) { return !direct && someAt && markedAt[i] ? pen.Line(Strong) + 0.2f * Em : 0; }, high, left, right);
            if (!free) high -= lift;
            float t0 = y + head + lift, t1 = t0 + high;
            Func<double, float> Y = delegate(double v) { return log ? (float)(t1 - Math.Log(Math.Max(v, lo) / lo) / Math.Log(hi / lo) * high) : (float)(t1 - (v - lo) / (hi - lo) * high); };
            Plot = new RectangleF(left, t0, right - left, high);
            if (!g.Xy) Bands(Xi, 0, new RectangleF(left, t0 - rim, right - left, high + rim));
            if (log) foreach (double t in ticks) { Rule(x0, Y(t), right, Y(t), Look.Line); T(num.Brief(t, 3, num.Small), Label, x0, Y(t) - line - 0.06f * Em, -1, Look.Soft).Halo = true; }
            else if (!direct) Grid(ticks, step, hi, Y, x0, right, lo == 0);
            float stroke = Math.Max(1.6f, Em * 0.165f);
            double[] under1 = new double[n];
            List<int> order = new List<int>();
            for (int s = 0; s < m; s++) if (someSeries && !markedSeries[s]) order.Add(s);
            for (int s = 0; s < m; s++) if (!order.Contains(s)) order.Add(s);
            if (stacked) { order.Clear(); for (int s = 0; s < m; s++) order.Add(s); }
            PointF[][] spots = new PointF[m][];
            RectangleF[] tags = new RectangleF[n];
            int tagged = 0;
            double[] mid = new double[m];
            if (!stacked) foreach (int s in order) if ((m <= 3 || someSeries && markedSeries[s]) && !(someSeries && !markedSeries[s])) Ranges(s, Vx, X, Y, left, right);
            foreach (int s in order)
            {
                GraphSeries q = g.Series[s];
                int count = q.Y.Length;
                spots[s] = new PointF[count];
                List<int> at = new List<int>();
                for (int i = 0; i < count; i++) if (q.X == null || i < q.X.Length && !double.IsNaN(q.X[i])) at.Add(i);
                if (q.X != null) at.Sort(delegate(int i, int j) { return q.X[i].CompareTo(q.X[j]); });
                List<PointF> run = new List<PointF>(), foot = new List<PointF>();
                Color c = someSeries && !markedSeries[s] ? Look.Mute : tones[s];
                float thick = someSeries && !markedSeries[s] ? stroke * 0.8f : stroke;
                Action<bool> close = delegate(bool dash)
                {
                    if (run.Count > 1)
                    {
                        PointF[] pts = run.ToArray();
                        if (area)
                        {
                            List<PointF> poly = new List<PointF>(pts);
                            for (int k = foot.Count - 1; k >= 0; k--) poly.Add(foot[k]);
                            Shapes.Add(new GraphShape { Kind = GraphShape.Area, P = poly.ToArray(), Fill = stacked ? GraphColors.Mix(c, Look.Ground, dash ? 0.55 : 0.12) : GraphColors.Mix(c, Look.Ground, dash ? 0.93 : 0.84), X = left, W = right - left, Grow = GraphShape.Drawn, Series = s });
                        }
                        if (!stacked) Shapes.Add(new GraphShape { Kind = GraphShape.Line, P = pts, Fill = c, Thick = thick, Dash = dash, X = left, W = right - left, Grow = GraphShape.Drawn, Series = s });
                        else Shapes.Add(new GraphShape { Kind = GraphShape.Line, P = pts, Fill = Look.Ground, Thick = Math.Max(1, Em * 0.09f), X = left, W = right - left, Grow = GraphShape.Drawn, Series = s });
                        drawn.Add(pts);
                    }
                    else if (run.Count == 1 && count > 1) Dot(run[0].X, run[0].Y, thick, c, false, -1, s);
                    run.Clear();
                    foot.Clear();
                };
                for (int k = 0; k < at.Count; k++)
                {
                    int i = at[k];
                    double v = q.Y[i];
                    spots[s][i] = new PointF(X(Vx(s, i)), float.NaN);
                    if (double.IsNaN(v)) { close(fore >= 0 && i > fore); continue; }
                    double baseV = stacked ? under1[i] : Math.Max(lo, 0);
                    if (stacked) { v += under1[i]; }
                    PointF p = new PointF(X(Vx(s, i)), Y(v));
                    spots[s][i] = p;
                    run.Add(p);
                    foot.Add(new PointF(p.X, Y(baseV)));
                    if (fore >= 0 && i == fore - 1 && k < at.Count - 1) { PointF f0 = foot[foot.Count - 1]; close(false); run.Add(p); foot.Add(f0); }
                }
                close(fore >= 0 && fore < count);
                if (stacked) { mid[s] = end[s] < 0 ? 0 : under1[end[s]] + q.Y[end[s]] / 2; for (int i = 0; i < n; i++) if (!double.IsNaN(q.At(i))) under1[i] += q.At(i); }
            }
            if (fore > 0)
            {
                float from = (Xi(fore - 1) + Xi(fore)) / 2, tall = high + head * 0.6f;
                GraphShape r = Bar(from, t0 - head * 0.6f, right - from, tall, GraphColors.Mix(Look.Ink, Look.Ground, Look.Dark ? 0.9 : 0.95), -1, -1, -1);
                Shapes.Remove(r);
                Shapes.Insert(0, r);
                SizeF size = new SizeF(pen.Width(Word(0, lang), Label), line);
                List<PointF> at = new List<PointF> { new PointF(from + 0.45f * Em, t0 - head * 0.6f + 0.2f * Em) };
                foreach (double t in ticks) at.Add(new PointF(from + 0.45f * Em, Y(t) + 0.2f * Em));
                at.Sort(delegate(PointF a, PointF b) { return a.Y.CompareTo(b.Y); });
                foreach (double t in ticks) taken.Add(new RectangleF(left, Y(t) - 1, right - left, 2));
                RectangleF spot = Free(size, at.ToArray());
                taken.RemoveRange(taken.Count - ticks.Count, ticks.Count);
                T(Word(0, lang), Label, spot.X, spot.Y, -1, Look.Soft).Grow = GraphShape.After;
                taken.Add(spot);
            }
            if (direct)
            {
                GraphSeries q = g.Series[0];
                int best = -1, worst = -1;
                for (int i = 0; i < n; i++) if (!double.IsNaN(q.At(i))) { if (best < 0 || q.At(i) > q.At(best)) best = i; if (worst < 0 || q.At(i) < q.At(worst)) worst = i; }
                for (int i = 0; i < n; i++)
                {
                    double v = q.At(i);
                    if (double.IsNaN(v)) continue;
                    PointF p = spots[0][i];
                    double a = i > 0 ? q.At(i - 1) : double.NaN, b = i < n - 1 ? q.At(i + 1) : double.NaN;
                    bool dip = !(a <= v) && !(b <= v) && i > 0 && i < n - 1, loud = i == end[0] || someAt && markedAt[i];
                    if (loud) Dot(p.X, p.Y, Em * 0.36f, tones[0], true, i, 0);
                    else Dot(p.X, p.Y, stroke * 0.95f, tones[0], false, i, 0);
                    string say = brief ? num.Brief(v) : num.Full(v);
                    float upper = p.Y - pen.Line(Label) - 0.45f * Em, lower = p.Y + 0.45f * Em, broad = pen.Width(say, loud ? Strong : Label), top = dip ? lower : upper;
                    int side = 0, least = int.MaxValue;
                    foreach (int way in dip ? new[] { 2, 0, 1, -1 } : new[] { 0, 2, 1, -1 })
                    {
                        int to = way == 2 ? 0 : way;
                        float at = way == 2 ? lower : upper, from = to == 0 ? p.X - broad / 2 : to > 0 ? p.X - 0.3f * Em : p.X + 0.3f * Em - broad;
                        if (way == 2 && !dip && lower + pen.Line(Label) > t1 || to != 0 && (from < x0 || from + broad > x1)) continue;
                        int cut = Struck(spots[0], i, from - p.X - stroke, from + broad - p.X + stroke, at, pen.Line(Label));
                        if (cut < least) { least = cut; side = to; top = at; }
                    }
                    GraphShape t = T(say, loud ? Strong : Label, side == 0 ? p.X : side > 0 ? p.X - 0.3f * Em : p.X + 0.3f * Em, top, -side, loud ? Written(tones[0]) : Look.Ink);
                    t.Grow = GraphShape.After;
                    t.Halo = true;
                    t.At = i;
                    taken.Add(Box(t));
                    tags[i] = Box(t);
                }
            }
            else
            {
                List<int> l = new List<int>();
                for (int s = 0; s < m; s++) if (end[s] >= 0 && !early[s]) l.Add(s);
                float h = two ? line * 2 : line;
                l.Sort(delegate(int s, int t) { return (stacked ? Y(mid[s]) : spots[s][end[s]].Y).CompareTo(stacked ? Y(mid[t]) : spots[t][end[t]].Y); });
                float[] want = new float[m], put = new float[m];
                foreach (int s in l) want[s] = put[s] = stacked ? Y(mid[s]) : spots[s][end[s]].Y;
                Apart(l, put, h * 1.04f, t0 - 0.3f * Em, t1 - 0.25f * Em);
                foreach (int s in l)
                {
                    PointF p = spots[s][end[s]];
                    bool soft = someSeries && !markedSeries[s];
                    if (!stacked) Dot(p.X, p.Y, soft ? Em * 0.22f : Em * 0.34f, soft ? Look.Mute : tones[s], true, -1, s);
                    float tx = p.X + 0.75f * Em;
                    if (end[s] < (g.Xy ? g.Series[s].Y.Length : n) - 1) tx = Math.Min(tx, right + 0.75f * Em);
                    if (Math.Abs(put[s] - want[s]) > 0.7f * Em && !stacked) { GraphShape r = Rule(p.X + 0.45f * Em, p.Y, tx - 0.12f * Em, put[s], Look.Line); r.Grow = GraphShape.After; }
                    float ty = put[s] - h / 2;
                    Color c = soft ? Look.Soft : m == 1 ? Written(tones[s]) : Written(tones[s]);
                    if (m > 1 && !key)
                    {
                        GraphShape t = T(tail[s], soft ? Label : Strong, tx, ty, -1, c);
                        t.Grow = GraphShape.After;
                        taken.Add(Box(t));
                        if (amount[s].Length > 0) { GraphShape u = T(amount[s], Label, two ? tx : tx + t.W + 0.45f * Em, two ? ty + line : ty, -1, soft ? Look.Soft : Look.Ink); u.Grow = GraphShape.After; taken.Add(Box(u)); }
                    }
                    else if (amount[s].Length > 0) { GraphShape t = T(amount[s], Strong, tx, ty, -1, c); t.Grow = GraphShape.After; taken.Add(Box(t)); }
                }
                for (int s = 0; s < m; s++) if (early[s])
                {
                    PointF p = spots[s][end[s]];
                    float r = Em * (someSeries && !markedSeries[s] ? 0.22f : 0.34f);
                    Dot(p.X, p.Y, r, someSeries && !markedSeries[s] ? Look.Mute : tones[s], true, -1, s);
                    taken.Add(new RectangleF(p.X - r, p.Y - r, 2 * r, 2 * r));
                }
                for (int s = 0; s < m; s++) if (early[s])
                {
                    bool soft = someSeries && !markedSeries[s];
                    int bold = soft ? Label : Strong;
                    string name = key ? "" : tail[s];
                    float nw = pen.Width(name, bold), aw = pen.Width(amount[s], name.Length > 0 ? Label : bold), gap = name.Length > 0 && amount[s].Length > 0 ? 0.45f * Em : 0;
                    PointF p = spots[s][end[s]], best = p;
                    SizeF size = SizeF.Empty;
                    bool piled = false, ends2 = false;
                    double least = double.MaxValue;
                    if (nw + aw < 1) continue;
                    foreach (bool pile in gap > 0 ? new[] { false, true } : new[] { false })
                    {
                        SizeF z = new SizeF(pile ? Math.Max(nw, aw) : nw + gap + aw, pile ? line * 2 : line);
                        float up = z.Height + 0.55f * Em, down = 0.55f * Em, half = z.Width / 2;
                        List<PointF> at = new List<PointF> { new PointF(p.X + 0.75f * Em, p.Y - z.Height / 2), new PointF(p.X - 0.75f * Em - z.Width, p.Y - z.Height / 2), new PointF(p.X - half, p.Y - up), new PointF(p.X - z.Width + 0.4f * Em, p.Y - up), new PointF(p.X - 0.4f * Em, p.Y - up),
                            new PointF(p.X - half, p.Y + down), new PointF(p.X - z.Width + 0.4f * Em, p.Y + down), new PointF(p.X - 0.4f * Em, p.Y + down) };
                        for (int i = spots[s].Length - 1; i >= 0; i--)
                        {
                            PointF q = spots[s][i];
                            if (i == end[s] || float.IsNaN(q.X) || float.IsNaN(q.Y)) continue;
                            at.Add(new PointF(q.X - half, q.Y - up));
                            at.Add(new PointF(q.X - half, q.Y + down));
                        }
                        for (int k = 0; k < at.Count; k++)
                        {
                            PointF q = at[k];
                            if (q.X < left || q.X + z.Width > x1 || q.Y < t0 - head - (pile ? 0.3f * Em : 0) || q.Y + z.Height > t1) continue;
                            double cost = Trouble(new RectangleF(q, z)) + Math.Min(6, k * 0.25) + (pile ? z.Width * 2.4f > right - left ? 0.3 : 1.2 : 0);
                            if (cost < least) { least = cost; best = q; size = z; piled = pile; ends2 = k == 1 || k == 3 || k == 6; }
                        }
                    }
                    if (size.IsEmpty) { size = new SizeF(nw + gap + aw, line); best = new PointF(Math.Max(x0, Math.Min(p.X + 0.75f * Em, x1 - size.Width)), p.Y - line / 2); }
                    Color c = soft ? Look.Soft : Written(tones[s]);
                    if (name.Length > 0) { GraphShape t = T(name, bold, piled && ends2 ? best.X + size.Width - nw : best.X, best.Y, -1, c); t.Grow = GraphShape.After; t.Halo = true; }
                    if (amount[s].Length > 0) { GraphShape u = T(amount[s], name.Length > 0 ? Label : bold, name.Length == 0 ? best.X : !piled ? best.X + nw + gap : ends2 ? best.X + size.Width - aw : best.X, piled ? best.Y + line : best.Y, -1, name.Length == 0 ? c : soft ? Look.Soft : Look.Ink); u.Grow = GraphShape.After; u.Halo = true; }
                    taken.Add(new RectangleF(best, size));
                }
                if (someAt) for (int i = 0; i < n; i++) if (markedAt[i])
                {
                    int s = Math.Max(0, Array.IndexOf(markedSeries, true));
                    PointF p = spots[s][Math.Min(i, spots[s].Length - 1)];
                    if (float.IsNaN(p.Y) || i == end[s]) continue;
                    Dot(p.X, p.Y, Em * 0.34f, tones[s], true, i, s);
                    string say = num.Full(g.Series[s].At(i));
                    RectangleF spot = Free(new SizeF(pen.Width(say, Strong), pen.Line(Strong)), new[] { new PointF(p.X - pen.Width(say, Strong) / 2, p.Y - pen.Line(Strong) - 0.5f * Em), new PointF(p.X - pen.Width(say, Strong) / 2, p.Y + 0.5f * Em), new PointF(p.X + 0.6f * Em, p.Y - pen.Line(Strong) / 2), new PointF(p.X - pen.Width(say, Strong) - 0.6f * Em, p.Y - pen.Line(Strong) / 2) });
                    GraphShape t = T(say, Strong, spot.X, spot.Y, -1, Written(tones[s]));
                    t.Halo = true;
                    t.Grow = GraphShape.After;
                    taken.Add(spot);
                    tags[i] = spot;
                    tagged = s;
                }
            }
            Lay(Y, g.Xy ? (Func<int, float>)null : Xi, new RectangleF(left, t0, right - left, high), direct ? left : x0);
            if (dates != null) Write(dates, t1, x0, x1);
            else if (g.Xy)
            {
                foreach (double t in TicksOf(xa, xb, xstep)) T(xnum.Tick(t, xstep, Math.Max(Math.Abs(xa), Math.Abs(xb)), true), Label, X(t), t1 + 0.4f * Em, 0, Look.Soft);
                if (g.XName.Length > 0) T(g.XName, Label, right, t1 + 0.4f * Em + line, 1, Look.Soft);
            }
            else
            {
                float most = 0;
                foreach (string l in g.Labels) most = Math.Max(most, pen.Width(l, Label));
                int every = Math.Max(1, (int)Math.Ceiling((most + 0.7f * Em) / Math.Max(1, near)));
                for (int i = 0; i < n; i += every) { float half = pen.Width(g.Labels[i], Label) / 2; if (i > 0 && i + every >= n && i != n - 1 && every > 1 && Xi(n - 1) - Xi(i) < most) break; T(g.Labels[i], Label, Math.Max(x0 + half, Math.Min(x1 - half, Xi(i))), t1 + 0.4f * Em, 0, Look.Soft); }
            }
            RectangleF[,] body = new RectangleF[n, m], whole = new RectangleF[n, m];
            for (int i = 0; i < n; i++) for (int s = 0; s < m; s++)
            {
                int k = s;
                if (stacked) for (k = m - 1; k > 0 && double.IsNaN(g.Series[k].At(i)); k--) { }
                PointF p = i < spots[k].Length ? spots[k][i] : new PointF(0, float.NaN);
                body[i, s] = whole[i, s] = new RectangleF(p.X - 0.35f * Em, p.Y - 0.35f * Em, 0.7f * Em, 0.7f * Em);
                if (tags[i].Width > 0 && s == tagged) whole[i, s] = RectangleF.Union(whole[i, s], tags[i]);
            }
            Remarks(body, whole, null, new RectangleF(left, t0 - head - lift, right - left, high + head + lift), false);
            if (!g.Xy) for (int i = 0; i < n; i++)
            {
                float a = i == 0 ? x0 : (Xi(i - 1) + Xi(i)) / 2, b = i == n - 1 ? x1 : (Xi(i) + Xi(i + 1)) / 2;
                GraphZone z = new GraphZone { R = new RectangleF(a, t0, b - a, high), At = i, Line = Xi(i), Head = LabelAt(i) };
                List<int> l = new List<int>();
                for (int s = 0; s < m; s++) if (!double.IsNaN(g.Series[s].At(i))) l.Add(s);
                if (stacked) l.Reverse(); else l.Sort(delegate(int s, int t) { return g.Series[t].At(i).CompareTo(g.Series[s].At(i)); });
                foreach (int s in l) { z.Names.Add(g.Series[s].Name); z.Values.Add(num.Full(g.Series[s].At(i)) + (stacked ? "" : Between(s, i))); z.Colors.Add(tones[s]); if (i < spots[s].Length && !float.IsNaN(spots[s][i].Y)) z.Dots.Add(spots[s][i]); }
                if (stacked && l.Count > 1) { double sum = 0; foreach (int s in l) sum += g.Series[s].At(i); z.Names.Add(Word(3, lang)); z.Values.Add(num.Full(sum)); z.Colors.Add(Color.Empty); z.Dots.Clear(); }
                if (l.Count > 0) Zones.Add(z);
            }
            else for (int s = 0; s < m; s++) for (int i = 0; i < Math.Min(3000, g.Series[s].Y.Length); i++) if (!float.IsNaN(spots[s][i].Y)) Near(spots[s][i], i, s, xnum.Full(g.Series[s].X[i]), num.Full(g.Series[s].Y[i]));
            return t1 + under;
        }

        bool two;

        string Between(int s, int i) { return g.Series[s].Ranged(i) ? "  (" + num.Bare(g.Series[s].Low[i]) + " \u2013 " + num.Bare(g.Series[s].High[i]) + ")" : ""; }

        void Ranges(int s, Func<int, int, double> Vx, Func<double, float> X, Func<double, float> Y, float left, float right)
        {
            GraphSeries q = g.Series[s];
            if (q.Low == null || q.High == null) return;
            List<PointF> over = new List<PointF>(), under = new List<PointF>();
            for (int i = 0; i <= q.Y.Length; i++)
            {
                if (q.Ranged(i) && !double.IsNaN(q.At(i)))
                {
                    float x = X(Vx(s, i));
                    if (over.Count == 0 && i > 0 && !double.IsNaN(q.At(i - 1))) { PointF p = new PointF(X(Vx(s, i - 1)), Y(q.At(i - 1))); over.Add(p); under.Add(p); }
                    over.Add(new PointF(x, Y(q.High[i])));
                    under.Add(new PointF(x, Y(q.Low[i])));
                    continue;
                }
                if (over.Count > 1)
                {
                    under.Reverse();
                    List<PointF> poly = new List<PointF>(over);
                    poly.AddRange(under);
                    Shapes.Add(new GraphShape { Kind = GraphShape.Area, P = poly.ToArray(), Fill = GraphColors.Mix(tones[s], Look.Ground, Look.Dark ? 0.72 : 0.78), X = left, W = right - left, Grow = GraphShape.Drawn, Series = s });
                }
                over.Clear();
                under.Clear();
            }
        }

        void Whisker(float x, float lo, float hi, int at, int s, double wait, bool flat)
        {
            Color c = GraphColors.Mix(Look.Ink, Look.Ground, 0.2);
            float cap = 0.26f * Em;
            foreach (GraphShape t in flat ? new[] { Rule(lo, x, hi, x, c), Rule(lo, x - cap, lo, x + cap, c), Rule(hi, x - cap, hi, x + cap, c) } : new[] { Rule(x, lo, x, hi, c), Rule(x - cap, lo, x + cap, lo, c), Rule(x - cap, hi, x + cap, hi, c) }) { t.Thick = Math.Max(1, Em * 0.1f); t.Grow = GraphShape.After; t.Wait = wait; t.At = at; t.Series = s; }
        }

        void Near(PointF p, int i, int s, string head, string value)
        {
            float r = 0.9f * Em;
            GraphZone z = new GraphZone { R = new RectangleF(p.X - r, p.Y - r, r * 2, r * 2), At = i, Series = s, Near = true, Head = head };
            z.Names.Add(g.Series.Count > 1 ? g.Series[s].Name : "");
            z.Values.Add(value);
            z.Colors.Add(tones[s]);
            Zones.Add(z);
        }

        static void Apart(List<int> l, float[] y, float gap, float top, float bottom)
        {
            for (int turn = 0; turn < 60; turn++)
            {
                bool moved = false;
                for (int k = 1; k < l.Count; k++)
                {
                    float over = gap - (y[l[k]] - y[l[k - 1]]);
                    if (over > 0.05f) { y[l[k - 1]] -= over / 2; y[l[k]] += over / 2; moved = true; }
                }
                if (l.Count > 0)
                {
                    if (y[l[0]] < top) { y[l[0]] = top; moved = true; }
                    if (y[l[l.Count - 1]] > bottom) { y[l[l.Count - 1]] = bottom; moved = true; }
                }
                if (!moved) break;
            }
        }

        float Points(float y, float room)
        {
            int m = g.Series.Count;
            float w = x1 - x0, began = y, line = pen.Line(Label);
            double min = double.PositiveInfinity, max = double.NegativeInfinity, xa = double.PositiveInfinity, xb = double.NegativeInfinity;
            int count = 0;
            foreach (GraphSeries s in g.Series) for (int i = 0; i < Math.Min(s.X.Length, s.Y.Length); i++) if (!double.IsNaN(s.X[i]) && !double.IsNaN(s.Y[i])) { min = Math.Min(min, s.Y[i]); max = Math.Max(max, s.Y[i]); xa = Math.Min(xa, s.X[i]); xb = Math.Max(xb, s.X[i]); count++; }
            if (count == 0) return y + 2 * Em;
            Rules(ref min, ref max);
            if (m > 1) y = Key(y, Names, new List<Color>(tones), false);
            double lo, hi, step;
            Range(min, max, false, 5, out lo, out hi, out step);
            hi += (hi - lo) * 0.02;
            GraphNumbers keep = num;
            bool whole = xnum.Places == 0;
            double pad = (xb - xa) * 0.02, xstep = Nice(xb - xa, 6, whole), xlo = xa >= 0 && xa <= xb * 0.3 ? 0 : xa - pad, xhi = xb + pad;
            List<double> ticks = TicksOf(lo, hi, step);
            float left = x0 + Gutter(ticks, step, hi), right = x1 - 0.4f * Em, under = 0.45f * Em + line + (g.XName.Length > 0 ? line : 0), head = 0.4f * Em + line * 0.5f;
            if (g.YName.Length > 0) { T(g.YName, Label, x0, y, -1, Look.Soft); y += line + 0.2f * Em; }
            float high = free ? Math.Max(14 * Em, Math.Min(24 * Em, w * 0.5f)) : Math.Max(4 * Em, began + room - y - head - under), t0 = y + head, t1 = t0 + high;
            Func<double, float> Y = delegate(double v) { return (float)(t1 - (v - lo) / (hi - lo) * high); }, X = delegate(double v) { return (float)(left + (v - xlo) / (xhi - xlo) * (right - left)); };
            Plot = new RectangleF(left, t0, right - left, high);
            Grid(ticks, step, hi, Y, x0, x1, lo == 0);
            foreach (double t in TicksOf(xlo, xhi, xstep)) { Rule(X(t), t1, X(t), t1 + 0.3f * Em, Look.Foot); T(xnum.Tick(t, xstep, Math.Max(Math.Abs(xlo), Math.Abs(xhi)), xnum.Small), Label, X(t), t1 + 0.4f * Em, 0, Look.Soft); }
            if (lo != 0) Rule(left, t1, x1, t1, Look.Foot);
            if (g.XName.Length > 0) T(g.XName + (g.XUnit.Length > 3 ? ", " + g.XUnit : ""), Label, x1, t1 + 0.4f * Em + line, 1, Look.Soft);
            float r = count > 2000 ? 0.13f * Em : count > 400 ? 0.2f * Em : count > 80 ? 0.27f * Em : 0.36f * Em;
            double big = 0;
            foreach (GraphSeries s in g.Series) if (s.Size != null) foreach (double v in s.Size) if (!double.IsNaN(v)) big = Math.Max(big, v);
            bool some = g.Mark.Count > 0 && !someSeries;
            List<KeyValuePair<PointF, string>> named = new List<KeyValuePair<PointF, string>>();
            for (int s = 0; s < m; s++)
            {
                GraphSeries q = g.Series[s];
                for (int i = 0; i < Math.Min(q.X.Length, q.Y.Length); i++)
                {
                    if (double.IsNaN(q.X[i]) || double.IsNaN(q.Y[i])) continue;
                    PointF p = new PointF(X(q.X[i]), Y(q.Y[i]));
                    string name = q.Points != null && i < q.Points.Length ? q.Points[i] ?? "" : "";
                    bool on = some && name.Length > 0 && g.Mark.Exists(delegate(string k) { return string.Equals(k, name, StringComparison.OrdinalIgnoreCase); });
                    float rr = q.Size != null && i < q.Size.Length && big > 0 && !double.IsNaN(q.Size[i]) ? (float)(Math.Sqrt(Math.Max(0, q.Size[i]) / big) * 1.9 * Em) + 1 : r;
                    Color c = some && !on ? Look.Mute : count > 120 || q.Size != null ? GraphColors.Mix(tones[s], Look.Ground, 0.3) : tones[s];
                    GraphShape dot = Dot(p.X, p.Y, on ? Math.Max(rr, 0.4f * Em) : rr, c, count <= 400, i, s);
                    dot.Thick = Math.Max(1, Em * 0.07f);
                    if (count <= 300) taken.Add(new RectangleF(p.X - rr, p.Y - rr, rr * 2, rr * 2));
                    if (on || !some && name.Length > 0 && count <= 24) named.Add(new KeyValuePair<PointF, string>(p, name));
                    if (count <= 3000) Near(p, i, s, name.Length > 0 ? name : (g.XName.Length > 0 ? g.XName + " " : "") + xnum.Full(q.X[i]), name.Length > 0 ? xnum.Full(q.X[i]) + ", " + num.Full(q.Y[i]) : num.Full(q.Y[i]));
                }
                if (q.Trend != null && !double.IsNaN(q.Trend.Intercept))
                {
                    List<PointF> l = new List<PointF>();
                    for (int k = 0; k <= 48; k++) { double v = xa + (xb - xa) * k / 48, t = q.Trend.Predict(v); if (t >= lo && t <= hi) l.Add(new PointF(X(v), Y(t))); }
                    if (l.Count > 1) { Shapes.Add(new GraphShape { Kind = GraphShape.Line, P = l.ToArray(), Fill = m > 1 ? Written(tones[s]) : Look.Ink, Thick = Math.Max(1.2f, Em * 0.11f), X = left, W = right - left, Grow = GraphShape.Drawn, Series = s }); drawn.Add(l.ToArray()); }
                }
            }
            foreach (KeyValuePair<PointF, string> k in named)
            {
                PointF p = k.Key;
                string s = Cut(k.Value, some ? Strong : Label, 14 * Em);
                float tw = pen.Width(s, some ? Strong : Label), d = r + 0.3f * Em;
                RectangleF spot = Free(new SizeF(tw, line), new[] { new PointF(p.X + d, p.Y - line / 2), new PointF(p.X - d - tw, p.Y - line / 2), new PointF(p.X - tw / 2, p.Y - d - line), new PointF(p.X - tw / 2, p.Y + d), new PointF(p.X + d, p.Y - line), new PointF(p.X + d, p.Y) });
                if (spot.Right > x1) spot.X = x1 - tw;
                GraphShape t = T(s, some ? Strong : Label, spot.X, spot.Y, -1, Look.Ink);
                t.Halo = true;
                t.Grow = GraphShape.After;
                taken.Add(spot);
            }
            Lay(Y, null, Plot, left);
            return t1 + under;
        }

        float Bins(float y, float room)
        {
            Workspace.Table h = Workspace.Stats.Histogram(g.Series[0].Y, g.Bins);
            if (h.Count == 0) return y + 2 * Em;
            double[] from = h.Numbers("from"), to = h.Numbers("to"), count = h.Numbers("count");
            int n = count.Length;
            float w = x1 - x0, began = y, line = pen.Line(Label);
            double max = 0, all = 0;
            foreach (double c in count) { max = Math.Max(max, c); all += c; }
            float slot = w / n;
            GraphNumbers plain = new GraphNumbers(lang, "", "", 0, count);
            bool shown = g.Values >= 0 && n <= 20 && pen.Width(plain.Full(max), Label) <= slot - 0.15f * Em;
            double step = Nice(max, free ? 3 : 4, true), top = max;
            List<double> ticks = shown ? new List<double>() : TicksOf(0, top, step);
            GraphNumbers keep = num;
            num = plain;
            float left = shown ? x0 : x0 + Gutter(ticks, step, top), head = line + 0.35f * Em, under = 0.45f * Em + line + (g.XName.Length > 0 ? line : 0);
            double ruleMin = 0, ruleMax = 0;
            Rules(ref ruleMin, ref ruleMax);
            bool ruled = g.Rules.Exists(delegate(GraphRule r) { return !double.IsNaN(r.Value); });
            if (ruled) head += line + 0.2f * Em;
            float high = free ? Math.Max(10 * Em, Math.Min(16 * Em, w * 0.34f)) : Math.Max(4 * Em, began + room - y - head - under), t0 = y + head, t1 = t0 + high;
            double xa = from[0], xb = to[n - 1];
            Func<double, float> X = delegate(double v) { return (float)(left + (v - xa) / (xb - xa) * (x1 - left)); }, Y = delegate(double v) { return (float)(t1 - v / top * high); };
            Plot = new RectangleF(left, t0, x1 - left, high);
            if (!shown) Grid(ticks, step, top, Y, x0, x1, true); else Rule(left, t1, x1, t1, Look.Foot);
            num = keep;
            for (int i = 0; i < n; i++)
            {
                float a = X(from[i]) + Math.Max(0.5f, Em * 0.05f), b = X(to[i]) - Math.Max(0.5f, Em * 0.05f), yt = Y(count[i]);
                GraphShape r = Bar(a, yt, Math.Max(1, b - a), t1 - yt, tones[0], 1, i, 0);
                r.Grow = GraphShape.Up;
                r.Base = t1;
                r.Wait = i * Math.Min(30.0, 260.0 / n);
                if (shown && count[i] > 0) { GraphShape t = T(plain.Full(count[i]), Label, (a + b) / 2, yt - line - 0.1f * Em, 0, Look.Ink); t.Grow = GraphShape.After; t.At = i; taken.Add(Box(t)); }
                GraphZone z = new GraphZone { R = new RectangleF(X(from[i]), t0, X(to[i]) - X(from[i]), high), At = i, Head = num.Full(from[i]) + " \u2013 " + num.Full(to[i]) };
                z.Names.Add("");
                z.Values.Add(plain.Full(count[i]) + "  (" + Percent(count[i] / all * 100) + ")");
                z.Colors.Add(tones[0]);
                Zones.Add(z);
            }
            double xstep = Nice(xb - xa, 7, false);
            foreach (double t in TicksOf(xa, xb, xstep)) { string s = num.Tick(t, xstep, Math.Max(Math.Abs(xa), Math.Abs(xb)), num.Small); float half = pen.Width(s, Label) / 2; T(s, Label, Math.Max(x0 + half, Math.Min(x1 - half, X(t))), t1 + 0.4f * Em, 0, Look.Soft); }
            if (g.XName.Length > 0) T(g.XName + (g.Unit.Length > 3 ? ", " + g.Unit.Trim() : ""), Label, x1, t1 + 0.4f * Em + line, 1, Look.Soft);
            foreach (GraphRule r in g.Rules)
            {
                if (double.IsNaN(r.Value) || r.Value < xa || r.Value > xb) continue;
                float x = X(r.Value);
                GraphShape l = Rule(x, t0 - line - 0.4f * Em, x, t1, Look.Ink);
                l.Grow = GraphShape.After;
                string s = (r.Name.Length > 0 ? r.Name + " " : "") + num.One(r.Value);
                bool right = x + 0.4f * Em + pen.Width(s, Strong) <= x1;
                GraphShape t = T(s, Strong, right ? x + 0.4f * Em : x - 0.4f * Em, t0 - line * 2 - 0.45f * Em, right ? -1 : 1, Look.Ink);
                t.Halo = true;
                t.Grow = GraphShape.After;
            }
            return t1 + under;
        }

        float RowNames(int n, Func<int, string> name, out float widest)
        {
            widest = 0;
            for (int i = 0; i < n; i++) widest = Math.Max(widest, pen.Width(name(i), Label));
            return Math.Min(widest, (x1 - x0) * 0.34f) + 0.9f * Em;
        }

        float Spread(float y, float room)
        {
            int m = g.Series.Count;
            float line = pen.Line(Label), widest, left = x0 + RowNames(m, delegate(int i) { return g.Series[i].Name; }, out widest);
            if (widest == 0) left = x0;
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            foreach (GraphSeries s in g.Series) foreach (double v in s.Y) if (!double.IsNaN(v)) { min = Math.Min(min, v); max = Math.Max(max, v); }
            Rules(ref min, ref max);
            double lo, hi, step;
            Range(min, max, false, 5, out lo, out hi, out step);
            List<double> ticks = TicksOf(lo, hi, step);
            float right = x1 - pen.Width(num.Brief(max, 3, true), Label) / 2 - 0.2f * Em, under = 0.5f * Em + line, row = free ? 3.4f * Em : Math.Min(8 * Em, (room - under - 0.6f * Em) / m), t0 = y + 0.3f * Em, t1 = t0 + row * m;
            Func<double, float> X = delegate(double v) { return (float)(left + 0.6f * Em + (v - lo) / (hi - lo) * (right - left - 0.6f * Em)); };
            Plot = new RectangleF(left, t0, right - left, row * m);
            foreach (double t in ticks) { Rule(X(t), t0, X(t), t1, Look.Line); T(num.Tick(t, step, hi, num.Small || t == ticks[ticks.Count - 1]), Label, X(t), t1 + 0.35f * Em, 0, Look.Soft); }
            for (int s = 0; s < m; s++)
            {
                double[] v = Array.FindAll(g.Series[s].Y, delegate(double d) { return !double.IsNaN(d); });
                if (v.Length == 0) continue;
                float cy = t0 + row * (s + 0.5f), half = Math.Min(row * 0.28f, 1.9f * Em);
                foreach (string l in new[] { Cut(g.Series[s].Name, Label, left - x0 - 0.6f * Em) }) T(l, someSeries && markedSeries[s] ? Strong : Label, x0, cy - line / 2, -1, Look.Ink);
                double q1 = Workspace.Stats.Percentile(v, 25), q2 = Workspace.Stats.Median(v), q3 = Workspace.Stats.Percentile(v, 75);
                Color c = m > 1 && !someSeries && g.Series[s].Color.IsEmpty ? Look.Accent : tones[s];
                GraphShape band = Bar(X(q1), cy - half, Math.Max(1.5f, X(q3) - X(q1)), half * 2, GraphColors.Mix(c, Look.Ground, 0.72), 0, s, -1);
                band.Grow = GraphShape.Across;
                band.Base = X(q2);
                if (v.Length <= 400)
                {
                    float r = v.Length > 150 ? 0.16f * Em : 0.22f * Em;
                    for (int i = 0; i < v.Length; i++) { double k = (i * 0.618033988749895) % 1; Dot(X(v[i]), cy + (float)((k - 0.5) * half * 1.5), r, GraphColors.Mix(c, Look.Ground, 0.25), false, s, -1); }
                }
                else
                {
                    double p5 = Workspace.Stats.Percentile(v, 5), p95 = Workspace.Stats.Percentile(v, 95);
                    Rule(X(p5), cy, X(p95), cy, Written(c)).Thick = Math.Max(1.5f, Em * 0.12f);
                }
                GraphShape mid = Bar(X(q2) - Em * 0.11f, cy - half * 1.12f, Em * 0.22f, half * 2.24f, Look.Ink, 0, s, -1);
                mid.Grow = GraphShape.After;
                GraphShape t0s = T(num.Full(q2), Strong, X(q2), cy - half * 1.12f - line, 0, Look.Ink);
                t0s.Halo = true;
                t0s.Grow = GraphShape.After;
                GraphZone z = new GraphZone { R = new RectangleF(x0, cy - row / 2, x1 - x0, row), At = s, Head = g.Series[s].Name };
                z.Names.Add(Word(2, lang)); z.Values.Add(num.Full(q2)); z.Colors.Add(c);
                z.Names.Add("50 %"); z.Values.Add(num.Full(q1) + " \u2013 " + num.Full(q3)); z.Colors.Add(Color.Empty);
                z.Names.Add("n"); z.Values.Add(v.Length.ToString(CultureInfo.InvariantCulture)); z.Colors.Add(Color.Empty);
                Zones.Add(z);
            }
            foreach (GraphRule r in g.Rules) if (!double.IsNaN(r.Value)) { Rule(X(r.Value), t0 - 0.3f * Em, X(r.Value), t1, Look.Ink); GraphShape t = T((r.Name + " " + num.One(r.Value)).Trim(), Strong, X(r.Value) + 0.35f * Em, t0 - 0.3f * Em, -1, Look.Ink); t.Halo = true; }
            return t1 + under;
        }

        float Dots(float y, float room)
        {
            int n = g.Labels.Count, m = g.Series.Count;
            if (m < 2) return Rows(y, room, false, false);
            float line = pen.Line(Label), widest, began = y;
            y = Key(y, Names, new List<Color>(tones), false);
            float left = x0 + RowNames(n, delegate(int i) { return g.Labels[i]; }, out widest);
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            float vw = 0;
            foreach (GraphSeries s in g.Series) foreach (double v in s.Y) if (!double.IsNaN(v)) { min = Math.Min(min, v); max = Math.Max(max, v); vw = Math.Max(vw, pen.Width(num.Full(v), Label)); }
            Rules(ref min, ref max);
            if (max <= min) max = min + 1;
            float a = left + vw + 0.9f * Em, b = x1 - vw - 0.9f * Em, row = free ? 2.3f * Em : Math.Min(5.6f * Em, (began + room - y) / n);
            Func<double, float> X = delegate(double v) { return (float)(a + (v - min) / (max - min) * (b - a)); };
            Plot = new RectangleF(left, y, x1 - left, row * n);
            Quiet = m == 2 && g.Values >= 0;
            for (int i = 0; i < n; i++)
            {
                float cy = y + row * (i + 0.5f);
                bool loud = someAt && markedAt[i], soft = someAt && !loud;
                T(Cut(g.Labels[i], loud ? Strong : Label, left - x0 - 0.6f * Em), loud ? Strong : Label, x0, cy - line / 2, -1, Look.Ink);
                int least = -1, most = -1;
                for (int s = 0; s < m; s++) { double v = g.Series[s].At(i); if (double.IsNaN(v)) continue; if (least < 0 || v < g.Series[least].At(i)) least = s; if (most < 0 || v > g.Series[most].At(i)) most = s; }
                if (least < 0) continue;
                GraphShape l = Rule(X(g.Series[least].At(i)), cy, X(g.Series[most].At(i)), cy, Look.Mute);
                l.Thick = Math.Max(2, Em * 0.22f);
                GraphZone z = new GraphZone { R = new RectangleF(x0, cy - row / 2, x1 - x0, row), At = i, Head = LabelAt(i) };
                float before = float.NaN;
                for (int s = 0; s < m; s++)
                {
                    double v = g.Series[s].At(i);
                    if (double.IsNaN(v)) continue;
                    Dot(X(v), cy, 0.44f * Em, soft ? GraphColors.Mix(tones[s], Look.Ground, 0.5) : tones[s], float.IsNaN(before) || Math.Abs(X(v) - before) > 0.62f * Em, i, s);
                    before = X(v);
                    z.Names.Add(g.Series[s].Name); z.Values.Add(num.Full(v)); z.Colors.Add(tones[s]);
                }
                if (g.Values >= 0)
                {
                    GraphShape t = T(num.Full(g.Series[least].At(i)), Label, X(g.Series[least].At(i)) - 0.75f * Em, cy - line / 2, 1, soft ? Look.Soft : Look.Ink);
                    t.Grow = GraphShape.After;
                    if (most != least) { t = T(num.Full(g.Series[most].At(i)), Label, X(g.Series[most].At(i)) + 0.75f * Em, cy - line / 2, -1, soft ? Look.Soft : Look.Ink); t.Grow = GraphShape.After; }
                }
                Zones.Add(z);
            }
            return y + row * n;
        }

        float Slope(float y, float room)
        {
            int m = g.Series.Count;
            float line = pen.Line(Label), w = x1 - x0, head = line + 1.2f * Em;
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            float a0 = 0, b0 = 0;
            foreach (GraphSeries s in g.Series)
            {
                for (int i = 0; i < 2; i++) if (!double.IsNaN(s.At(i))) { min = Math.Min(min, s.At(i)); max = Math.Max(max, s.At(i)); }
                a0 = Math.Max(a0, pen.Width(num.Full(s.At(0)), Label));
                b0 = Math.Max(b0, pen.Width(num.Full(s.At(1)), Strong) + 0.45f * Em + pen.Width(s.Name, Strong));
            }
            if (max <= min) max = min + 1;
            b0 = Math.Min(b0, w * 0.45f);
            float high = free ? Math.Max(13 * Em, Math.Min(24 * Em, m * 1.7f * Em)) : room - head - 0.5f * Em, t0 = y + head, t1 = t0 + high, a = x0 + a0 + 0.8f * Em, b = x1 - b0 - 0.8f * Em;
            if (b - a > 40 * Em) b = a + 40 * Em;
            Func<double, float> Y = delegate(double v) { return (float)(t1 - (v - min) / (max - min) * high); };
            Plot = new RectangleF(a, t0, b - a, high);
            foreach (int i in new[] { 0, 1 }) { T(LabelAt(i), Strong, i == 0 ? a : b, y, 0, Look.Ink); Rule(i == 0 ? a : b, t0, i == 0 ? a : b, t1, Look.Line); }
            for (int side = 0; side < 2; side++)
            {
                List<int> l = new List<int>();
                float[] put = new float[m];
                for (int s = 0; s < m; s++) if (!double.IsNaN(g.Series[s].At(side))) { l.Add(s); put[s] = Y(g.Series[s].At(side)); }
                l.Sort(delegate(int s, int t) { return put[s].CompareTo(put[t]); });
                Apart(l, put, line * 1.02f, t0 - 0.4f * Em, t1 + 0.4f * Em);
                foreach (int s in l)
                {
                    bool soft = someSeries && !markedSeries[s];
                    Color c = soft ? Look.Soft : Look.Ink;
                    if (side == 0) T(num.Full(g.Series[s].At(0)), Label, a - 0.7f * Em, put[s] - line / 2, 1, c);
                    else { GraphShape t = T(num.Full(g.Series[s].At(1)), soft ? Label : Strong, b + 0.7f * Em, put[s] - line / 2, -1, c); T(Cut(g.Series[s].Name, soft ? Label : Strong, x1 - t.X - t.W - 0.45f * Em), soft ? Label : Strong, t.X + t.W + 0.45f * Em, put[s] - line / 2, -1, soft ? Look.Soft : Written(tones[s])); }
                }
            }
            for (int pass = 0; pass < 2; pass++)
                for (int s = 0; s < m; s++)
                {
                    bool soft = someSeries && !markedSeries[s];
                    if (soft != (pass == 0) || double.IsNaN(g.Series[s].At(0)) || double.IsNaN(g.Series[s].At(1))) continue;
                    PointF p = new PointF(a, Y(g.Series[s].At(0))), q = new PointF(b, Y(g.Series[s].At(1)));
                    Color c = soft ? Look.Mute : tones[s];
                    Shapes.Add(new GraphShape { Kind = GraphShape.Line, P = new[] { p, q }, Fill = c, Thick = Math.Max(1.6f, Em * (soft ? 0.13f : 0.18f)), X = a, W = b - a, Grow = GraphShape.Drawn, Series = s });
                    Dot(p.X, p.Y, 0.3f * Em, c, true, 0, s);
                    Dot(q.X, q.Y, 0.3f * Em, c, true, 1, s);
                    foreach (int i in new[] { 0, 1 }) Near(i == 0 ? p : q, i, s, LabelAt(i), num.Full(g.Series[s].At(i)));
                }
            return t1 + 0.5f * Em;
        }

        float Heat(float y, float room)
        {
            int n = g.Labels.Count, m = g.Series.Count;
            float line = pen.Line(Label), widest, left = x0 + RowNames(m, delegate(int i) { return g.Series[i].Name; }, out widest), w = x1 - left;
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            foreach (GraphSeries s in g.Series) foreach (double v in s.Y) if (!double.IsNaN(v)) { min = Math.Min(min, v); max = Math.Max(max, v); }
            bool both = min < 0 && max > 0;
            double most = Math.Max(Math.Abs(min), Math.Abs(max));
            float cw = w / n, ch = free ? Math.Max(1.7f * Em, Math.Min(2.6f * Em, cw)) : Math.Min(3.4f * Em, (room - line * 2.4f) / m), gap = Math.Max(1, Em * 0.1f);
            Color low = GraphColors.Mix(Look.Accent, Look.Ground, 0.92), high = Look.Dark ? GraphColors.Mix(Look.Accent, Color.White, 0.15) : GraphColors.Mix(Look.Accent, Color.Black, 0.12);
            Func<double, Color> tone = delegate(double v) { if (both) return v >= 0 ? GraphColors.Mix(GraphColors.Mix(Look.Mute, Look.Ground, 0.6), high, v / most) : GraphColors.Mix(GraphColors.Mix(Look.Mute, Look.Ground, 0.6), Look.Bad, -v / most); return GraphColors.Mix(low, high, max > min ? (v - min) / (max - min) : 1); };
            bool shown = g.Values >= 0;
            foreach (GraphSeries s in g.Series) foreach (double v in s.Y) if (!double.IsNaN(v) && pen.Width(num.Brief(v, 3, false), Label) > cw - 0.4f * Em) shown = false;
            if (g.Values == 0 && n * m > 140) shown = false;
            float ky = y;
            string a = num.Full(min), b = num.Full(max);
            float kw = 7 * Em, kx = left;
            T(a, Label, kx, ky, -1, Look.Soft);
            for (int i = 0; i < 14; i++) Bar(kx + pen.Width(a, Label) + 0.5f * Em + kw * i / 14, ky + line * 0.22f, kw / 14 + 0.6f, line * 0.56f, tone(min + (max - min) * i / 13), -1, -1, -1);
            T(b, Label, kx + pen.Width(a, Label) + kw + 1.0f * Em, ky, -1, Look.Soft);
            y += line + 0.7f * Em;
            Plot = new RectangleF(left, y, w, ch * m);
            for (int s = 0; s < m; s++)
            {
                T(Cut(g.Series[s].Name, Label, left - x0 - 0.6f * Em), Label, x0, y + ch * s + (ch - line) / 2, -1, Look.Ink);
                for (int i = 0; i < n; i++)
                {
                    double v = g.Series[s].At(i);
                    if (double.IsNaN(v)) continue;
                    Color c = tone(v);
                    GraphShape r = Bar(left + cw * i + gap / 2, y + ch * s + gap / 2, cw - gap, ch - gap, c, 0, i, s);
                    r.Round = Em * 0.12f;
                    r.Grow = GraphShape.Pop;
                    r.Wait = (i + s) * Math.Min(12.0, 200.0 / (n + m));
                    if (shown) T(num.Brief(v, 3, false), Label, left + cw * (i + 0.5f), y + ch * s + (ch - line) / 2, 0, GraphColors.Upon(c, Color.White, Color.FromArgb(0x14, 0x15, 0x17))).Grow = GraphShape.After;
                    GraphZone z = new GraphZone { R = new RectangleF(left + cw * i, y + ch * s, cw, ch), At = i, Series = s, Head = g.Series[s].Name + ", " + LabelAt(i) };
                    z.Names.Add(""); z.Values.Add(num.Full(v)); z.Colors.Add(c);
                    Zones.Add(z);
                }
            }
            float ly = y + ch * m;
            if (time != null) { List<Mark> l = Dates(delegate(DateTime t) { int k = Array.FindIndex(time.At, delegate(DateTime d) { return d >= t; }); return left + cw * ((k < 0 ? n - 1 : k) + 0.5f); }, time.At[0], time.At[n - 1], 0); Write(l, ly - 0.1f * Em, left, x1); return ly + DatesHeight(l); }
            float wide = 0;
            foreach (string l in g.Labels) wide = Math.Max(wide, pen.Width(l, Label));
            int every = Math.Max(1, (int)Math.Ceiling((wide + 0.4f * Em) / cw));
            if (every > 1 && !inOrder) { every = 1; for (int i = 0; i < n; i++) { List<string> l = Wrap(g.Labels[i], Label, cw - 0.2f * Em, 2, false); for (int k = 0; k < l.Count; k++) T(l[k], Label, left + cw * (i + 0.5f), ly + 0.3f * Em + k * line, 0, Look.Soft); } return ly + 0.4f * Em + line * 2; }
            for (int i = 0; i < n; i += every) T(g.Labels[i], Label, left + cw * (i + 0.5f), ly + 0.3f * Em, 0, Look.Soft);
            return ly + 0.4f * Em + line;
        }

        float Steps(float y, float room)
        {
            int n = g.Labels.Count;
            double[] v = g.Series[0].Y, a = new double[n], b = new double[n];
            bool[] whole = new bool[n];
            double sum = 0, min = 0, max = 0;
            for (int i = 0; i < n; i++)
            {
                double d = i < v.Length && !double.IsNaN(v[i]) ? v[i] : 0;
                whole[i] = i == 0 && d > 0 || i == n - 1 && n > 2 && Math.Abs(d - sum) <= Math.Max(1e-6, Math.Abs(sum) * 0.002) && i > 0;
                a[i] = whole[i] ? 0 : sum;
                b[i] = whole[i] ? d : sum + d;
                sum = b[i];
                min = Math.Min(min, Math.Min(a[i], b[i]));
                max = Math.Max(max, Math.Max(a[i], b[i]));
            }
            if (max <= min) max = min + 1;
            float w = x1 - x0, slot = w / n, thin = Math.Min(slot * 0.68f, 6 * Em), line = pen.Line(Label), head = line + 0.4f * Em;
            List<List<string>> names = g.Labels.ConvertAll(delegate(string l) { return Wrap(l, Label, slot - 0.4f * Em, 3, false); });
            int most = 1;
            foreach (List<string> l in names) most = Math.Max(most, l.Count);
            float under = 0.45f * Em + most * line, tail = min < 0 ? line : 0, high = free ? Math.Max(11 * Em, Math.Min(17 * Em, w * 0.36f)) : room - head - under - tail, t0 = y + head, t1 = t0 + high;
            Func<double, float> Y = delegate(double q) { return (float)(t1 - (q - min) / (max - min) * high); };
            Plot = new RectangleF(x0, t0, w, high);
            Rule(x0, Y(0), x1, Y(0), Look.Foot);
            for (int i = 0; i < n; i++)
            {
                float cx = x0 + slot * (i + 0.5f), ya = Y(a[i]), yb = Y(b[i]);
                bool plus = b[i] >= a[i];
                Color c = whole[i] ? GraphColors.Mix(Look.Ink, Look.Ground, 0.3) : plus ? Look.Accent : Look.Bad;
                if (i < g.Slices.Count && !g.Slices[i].IsEmpty) c = g.Slices[i];
                GraphShape r = Bar(cx - thin / 2, Math.Min(ya, yb), thin, Math.Max(1, Math.Abs(ya - yb)), c, plus ? 1 : 3, i, 0);
                r.Grow = GraphShape.Up;
                r.Base = ya;
                r.Wait = i * 60;
                if (i < n - 1) Rule(cx + thin / 2, yb, cx + slot - thin / 2, yb, Look.Mute).Grow = GraphShape.After;
                string s = whole[i] ? num.Full(b[i]) : (plus ? "+" : "") + num.Full(b[i] - a[i]);
                GraphShape t = T(pen.Width(s, Strong) > slot ? num.Brief(whole[i] ? b[i] : b[i] - a[i]) : s, whole[i] ? Strong : Label, cx, plus ? Math.Min(ya, yb) - line - 0.12f * Em : Math.Max(ya, yb) + 0.1f * Em, 0, Look.Ink);
                t.Grow = GraphShape.After;
                t.Wait = r.Wait;
                for (int k = 0; k < names[i].Count; k++) T(names[i][k], Label, cx, t1 + tail + 0.4f * Em + k * line, 0, Look.Soft);
                GraphZone z = new GraphZone { R = new RectangleF(cx - slot / 2, t0 - head, slot, high + head), At = i, Head = LabelAt(i) };
                z.Names.Add(""); z.Values.Add(s); z.Colors.Add(c);
                if (!whole[i]) { z.Names.Add(Word(3, lang)); z.Values.Add(num.Full(b[i])); z.Colors.Add(Color.Empty); }
                Zones.Add(z);
            }
            return t1 + tail + under;
        }

        float Pie(float y, float room)
        {
            List<int> at = new List<int>();
            double sum = 0;
            for (int i = 0; i < g.Series[0].Y.Length; i++) if (g.Series[0].Y[i] > 0) { at.Add(i); sum += g.Series[0].Y[i]; }
            if (!inOrder) at.Sort(delegate(int i, int j) { bool ri = Graph.IsRest(g.Labels[i]), rj = Graph.IsRest(g.Labels[j]); return ri != rj ? ri ? 1 : -1 : g.Series[0].Y[j].CompareTo(g.Series[0].Y[i]); });
            float w = x1 - x0, line = pen.Line(Label), size = free ? Math.Min(15 * Em, w * 0.5f) : Math.Min(room, w * 0.48f), r = size / 2, cx, cy = y + (free ? r : room / 2);
            float wide = 0;
            foreach (int i in at) wide = Math.Max(wide, Math.Max(pen.Width(g.Labels[i], Strong), pen.Width(Percent(g.Series[0].Y[i] / sum * 100) + "  " + num.Full(g.Series[0].Y[i]), Label)));
            wide = Math.Min(wide, w - size - 3.4f * Em);
            cx = x0 + r;
            Color[] tone = new Color[at.Count];
            List<Color> got = new List<Color>();
            int open = 0;
            for (int k = 0; k < at.Count; k++)
            {
                int i = at[k];
                if (i < g.Slices.Count && !g.Slices[i].IsEmpty) got.Add(tone[k] = g.Slices[i]);
                else if (someAt && !markedAt[i] || Graph.IsRest(g.Labels[i])) tone[k] = someAt ? GraphColors.Mix(Look.Ink, Look.Ground, 0.42 + 0.42 * k / Math.Max(1, at.Count)) : Look.Mute;
                else open++;
            }
            Color[] picked = GraphColors.Pick(Look.Accent, Look.Ground, Math.Max(1, open), got, true);
            int next = 0;
            for (int k = 0; k < tone.Length; k++) if (tone[k].IsEmpty) tone[k] = picked[next++];
            double from = -90, gap = Math.Max(1.2, Em * 0.12) / r * 180 / Math.PI;
            float hole = g.Kind == "donut" ? r * 0.62f : 0, tx = cx + r + 2.4f * Em;
            bool plain = g.Unit.Trim() == "%" || g.Unit.Length == 0 && Math.Abs(sum - 100) < 1;
            float names = 0, shares = 0, fulls = 0;
            foreach (int i in at) { names = Math.Max(names, pen.Width(g.Labels[i], Strong)); shares = Math.Max(shares, pen.Width(Percent(g.Series[0].Y[i] / sum * 100), Strong)); if (!plain) fulls = Math.Max(fulls, pen.Width(num.Full(g.Series[0].Y[i]), Label)); }
            float need = 1.2f * Em + names + 1.6f * Em + shares + (plain ? 0 : 1.4f * Em + fulls), end = Math.Min(x1, tx + Math.Max(need, 17 * Em));
            bool one = need <= x1 - tx;
            float tallest = free ? size + 2 * Em : room, row = one ? Math.Min(2.5f * Em, tallest / at.Count) : Math.Min(line * 2 + 0.75f * Em, tallest / at.Count), top = cy - row * at.Count / 2;
            for (int k = 0; k < at.Count; k++)
            {
                int i = at[k];
                double v = g.Series[0].Y[i], sweep = v / sum * 360;
                Shapes.Add(new GraphShape { Kind = GraphShape.Slice, X = cx, Y = cy, W = r, Base = hole, Thick = (float)(from + (at.Count > 1 ? gap / 2 : 0)), H = (float)Math.Max(0.4, sweep - (at.Count > 1 ? gap : 0)), Fill = tone[k], At = i, Grow = GraphShape.Across });
                float ty = one ? top + row * k + (row - line) / 2 : top + row * k;
                GraphShape b = Bar(tx, ty + (line - 0.72f * Em) / 2, 0.72f * Em, 0.72f * Em, tone[k], 0, i, -1);
                b.Round = 0.16f * Em;
                bool loud = !someAt || markedAt[i];
                string amount = Percent(v / sum * 100), full = num.Full(v);
                T(Cut(g.Labels[i], loud ? Strong : Label, one ? names + Em : x1 - tx - 1.2f * Em), loud ? Strong : Label, tx + 1.2f * Em, ty, -1, Look.Ink).At = i;
                if (one)
                {
                    T(amount, loud ? Strong : Label, end - (plain ? 0 : fulls + 1.4f * Em), ty, 1, loud ? Look.Ink : Look.Soft).At = i;
                    if (!plain) T(full, Label, end, ty, 1, Look.Soft).At = i;
                    if (k < at.Count - 1) Rule(tx, top + row * (k + 1), end, top + row * (k + 1), Look.Line);
                }
                else T(amount + (plain ? "" : "   " + full), Label, tx + 1.2f * Em, ty + line, -1, Look.Soft).At = i;
                if (sweep > 28 && hole == 0) { double mid = (from + sweep / 2) * Math.PI / 180; T(amount, Strong, (float)(cx + Math.Cos(mid) * r * 0.64), (float)(cy + Math.Sin(mid) * r * 0.64) - line / 2, 0, GraphColors.Upon(tone[k], Color.White, Color.FromArgb(0x14, 0x15, 0x17))).Grow = GraphShape.After; }
                double a0 = from, a1 = from + sweep;
                for (double q = a0 + 3; q < a1; q += 9)
                    for (float d = Math.Max(hole, r * 0.12f); d < r; d += 1.4f * Em)
                    {
                        GraphZone z = new GraphZone { R = new RectangleF((float)(cx + Math.Cos(q * Math.PI / 180) * d) - Em, (float)(cy + Math.Sin(q * Math.PI / 180) * d) - Em, 2 * Em, 2 * Em), At = i, Near = true, Head = g.Labels[i] };
                        z.Names.Add(""); z.Values.Add(full + "  (" + amount + ")"); z.Colors.Add(tone[k]);
                        Zones.Add(z);
                    }
                from += sweep;
            }
            if (g.Kind == "donut")
            {
                string all = num.Full(sum);
                if (pen.Width(all, Title) > hole * 1.7f) all = num.Brief(sum);
                if (pen.Width(all, Title) <= hole * 1.8f && !plain) { T(all, Title, cx, cy - pen.Line(Title) * 0.72f, 0, Look.Ink); T(Word(3, lang), Label, cx, cy + pen.Line(Title) * 0.24f, 0, Look.Soft); }
            }
            Plot = new RectangleF(x0, y, w, free ? size : room);
            return free ? Math.Max(cy + r, top + row * at.Count) : y + room;
        }

        float Panels(float y, float room)
        {
            int m = g.Series.Count, n = g.Labels.Count;
            float w = x1 - x0, line = pen.Line(Label), gap = 1.8f * Em;
            bool bars = g.Kind != "line" && g.Kind != "area";
            int cols = m <= 3 ? m : m == 4 ? 2 : m <= 9 ? 3 : 4;
            while (cols > 1 && (w - gap * (cols - 1)) / cols < 9.5f * Em) cols--;
            int rows = (m + cols - 1) / cols;
            float pw = (w - gap * (cols - 1)) / cols, ph = free ? Math.Max(7.5f * Em, Math.Min(11 * Em, pw * 0.62f)) + line * 2.6f : (room - gap * 0.7f * (rows - 1)) / rows;
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            foreach (GraphSeries s in g.Series) foreach (double v in s.Y) if (!double.IsNaN(v)) { min = Math.Min(min, v); max = Math.Max(max, v); }
            Rules(ref min, ref max);
            float end = y;
            for (int s = 0; s < m; s++)
            {
                float px = x0 + (pw + gap) * (s % cols), py = y + (ph + gap * 0.7f) * (s / cols);
                double a = min, b = max;
                if (g.Free) { a = double.PositiveInfinity; b = double.NegativeInfinity; foreach (double v in g.Series[s].Y) if (!double.IsNaN(v)) { a = Math.Min(a, v); b = Math.Max(b, v); } }
                double lo, hi, step;
                Range(a, b, bars || g.Kind == "area", 2, out lo, out hi, out step);
                List<double> ticks = TicksOf(lo, hi, step);
                bool loud = !someSeries || markedSeries[s];
                T(Cut(g.Series[s].Name, Strong, pw), Strong, px, py, -1, loud ? Look.Ink : Look.Soft);
                bool axis = g.Free || s % cols == 0;
                float gutter = Gutter(ticks, step, hi), left = px + (g.Free || cols == 1 ? gutter : gutter), right = px + pw - 0.3f * Em, t0 = py + line + 0.55f * Em + line * 0.6f, t1 = py + ph - line - 0.4f * Em;
                Func<double, float> Y = delegate(double v) { return (float)(t1 - (v - lo) / (hi - lo) * (t1 - t0)); };
                Color c = g.Series[s].Color.IsEmpty ? loud ? Look.Accent : Look.Mute : tones[s];
                foreach (double t in ticks) { Rule(px, Y(t), px + pw, Y(t), t == 0 && lo == 0 ? Look.Foot : Look.Line); T(num.Tick(t, step, hi, num.Small), Label, px, Y(t) - line - 0.04f * Em, -1, Look.Soft).Halo = true; }
                double xa = time != null ? time.Place(0) : 0, xb = time != null ? time.Place(n - 1) : n - 1;
                float slot = (right - left) / n;
                Func<int, float> X = delegate(int i) { return bars ? left + slot * (i + 0.5f) : (float)(left + ((time != null ? time.Place(i) : i) - xa) / Math.Max(1e-9, xb - xa) * (right - left)); };
                if (bars)
                    for (int i = 0; i < n; i++)
                    {
                        double v = g.Series[s].At(i);
                        if (double.IsNaN(v)) continue;
                        float thin = Math.Max(1, slot * 0.68f), yy = Y(v), z0 = Y(Math.Max(lo, 0));
                        GraphShape r = Bar(X(i) - thin / 2, Math.Min(yy, z0), thin, Math.Abs(yy - z0), someAt && !markedAt[i] ? Look.Mute : c, v >= 0 ? 1 : 3, i, s);
                        r.Grow = GraphShape.Up;
                        r.Base = z0;
                        r.Wait = s * 60;
                    }
                else
                {
                    Action<int, Color, float> pull = delegate(int q, Color tone, float thick)
                    {
                        List<PointF> run = new List<PointF>();
                        Action close = delegate
                        {
                            if (run.Count > 1)
                            {
                                if (g.Kind == "area" && q == s) { List<PointF> poly = new List<PointF>(run); poly.Add(new PointF(run[run.Count - 1].X, Y(Math.Max(lo, 0)))); poly.Add(new PointF(run[0].X, Y(Math.Max(lo, 0)))); Shapes.Add(new GraphShape { Kind = GraphShape.Area, P = poly.ToArray(), Fill = GraphColors.Mix(tone, Look.Ground, 0.84), X = left, W = right - left, Grow = GraphShape.Drawn }); }
                                Shapes.Add(new GraphShape { Kind = GraphShape.Line, P = run.ToArray(), Fill = tone, Thick = thick, X = left, W = right - left, Grow = GraphShape.Drawn, Series = q, Wait = s * 60 });
                            }
                            run.Clear();
                        };
                        for (int i = 0; i < n; i++) { double v = g.Series[q].At(i); if (double.IsNaN(v)) close(); else run.Add(new PointF(X(i), Y(v))); }
                        close();
                    };
                    if (!g.Free && m <= 12 && g.Kind == "line") for (int q = 0; q < m; q++) if (q != s) pull(q, GraphColors.Mix(Look.Mute, Look.Ground, 0.45), Math.Max(1, Em * 0.09f));
                    pull(s, c, Math.Max(1.6f, Em * 0.165f));
                    int e = n - 1;
                    while (e > 0 && double.IsNaN(g.Series[s].At(e))) e--;
                    double last = g.Series[s].At(e);
                    if (!double.IsNaN(last))
                    {
                        Dot(X(e), Y(last), 0.3f * Em, c, true, -1, s);
                        string say = num.Brief(last);
                        GraphShape t = T(say, Strong, px + pw, py, 1, Written(c));
                        if (pen.Width(g.Series[s].Name, Strong) + t.W + Em > pw) Shapes.Remove(t);
                    }
                }
                if (time != null)
                {
                    int e = n - 1;
                    T(time.Name(0, culture, true), Label, left, t1 + 0.35f * Em, -1, Look.Soft);
                    string z = time.Name(e, culture, true);
                    if (pen.Width(time.Name(0, culture, true), Label) + pen.Width(z, Label) + Em < right - left) T(z, Label, px + pw, t1 + 0.35f * Em, 1, Look.Soft);
                }
                else
                {
                    float wide = 0;
                    foreach (string l in g.Labels) wide = Math.Max(wide, pen.Width(l, Label));
                    if (bars && wide <= slot - 0.1f * Em) for (int i = 0; i < n; i++) T(g.Labels[i], Label, X(i), t1 + 0.35f * Em, 0, Look.Soft);
                    else { T(g.Labels[0], Label, left, t1 + 0.35f * Em, -1, Look.Soft); if (pen.Width(g.Labels[0], Label) + pen.Width(g.Labels[n - 1], Label) + Em < right - left) T(g.Labels[n - 1], Label, px + pw, t1 + 0.35f * Em, 1, Look.Soft); }
                }
                for (int i = 0; i < n; i++)
                {
                    double v = g.Series[s].At(i);
                    if (double.IsNaN(v)) continue;
                    float x = X(i), l = i == 0 ? px : (X(i - 1) + x) / 2, r = i == n - 1 ? px + pw : (x + X(i + 1)) / 2;
                    GraphZone z = new GraphZone { R = new RectangleF(l, t0, r - l, t1 - t0), At = i, Series = s, Line = bars ? float.NaN : x, Head = LabelAt(i) };
                    z.Names.Add(g.Series[s].Name); z.Values.Add(num.Full(v)); z.Colors.Add(c);
                    if (!bars) z.Dots.Add(new PointF(x, Y(v)));
                    Zones.Add(z);
                }
                end = Math.Max(end, py + ph);
            }
            Plot = new RectangleF(x0, y, w, end - y);
            return end;
        }

        public GraphZone Over(float x, float y)
        {
            GraphZone best = null;
            double least = double.MaxValue;
            foreach (GraphZone z in Zones)
            {
                if (!z.R.Contains(x, y)) continue;
                if (!z.Near) return z;
                double dx = z.R.X + z.R.Width / 2 - x, dy = z.R.Y + z.R.Height / 2 - y, d = dx * dx + dy * dy;
                if (d < least) { least = d; best = z; }
            }
            return best;
        }
    }
}
