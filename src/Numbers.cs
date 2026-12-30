using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using MinGent.Workspace;

namespace MinGent
{
    sealed class DataShelf : IDisposable
    {
        static readonly ConditionalWeakTable<AgentSession, DataShelf> all = new ConditionalWeakTable<AgentSession, DataShelf>();
        static readonly List<DataShelf> open = new List<DataShelf>();
        static Timer sweep;

        readonly Dictionary<string, string> loaded = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, List<string>> names = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        DateTime used = DateTime.UtcNow;
        Db db;

        public static DataShelf Of(AgentSession s)
        {
            DataShelf d = s == null ? new DataShelf() : all.GetValue(s, delegate(AgentSession x) { return new DataShelf(); });
            lock (open)
            {
                if (!open.Contains(d)) open.Add(d);
                d.used = DateTime.UtcNow;
                if (sweep == null) sweep = new Timer(delegate { Sweep(3, 10); }, null, 60000, 60000);
            }
            Sweep(3, 10);
            return d;
        }

        static void Sweep(int most, double minutes)
        {
            List<DataShelf> old = new List<DataShelf>();
            lock (open)
            {
                open.Sort(delegate(DataShelf a, DataShelf b) { return b.used.CompareTo(a.used); });
                for (int i = open.Count - 1; i >= 0; i--) if (i >= most || (DateTime.UtcNow - open[i].used).TotalMinutes > minutes) { old.Add(open[i]); open.RemoveAt(i); }
            }
            foreach (DataShelf d in old) if (Monitor.TryEnter(d)) { try { d.Dispose(); } finally { Monitor.Exit(d); } }
        }

        public Db Load(List<string> files, List<string> tables, string sql, CancelToken ct)
        {
            if (ct != null) ct.Register(Halt);
            if (db == null) { db = Db.Open(); loaded.Clear(); names.Clear(); }
            foreach (string f in files)
            {
                FileInfo fi = new FileInfo(f);
                string v = fi.LastWriteTimeUtc.Ticks + "|" + fi.Length, was;
                if (!loaded.TryGetValue(f, out was) || was != v)
                {
                    string stem = Values.SqlName(Path.GetFileNameWithoutExtension(f)), name = stem;
                    for (int k = 2; Taken(f, name); k++) name = stem + "_" + k;
                    bool whole = false;
                    try { names[f] = db.Import(f, name); whole = true; }
                    catch (System.Xml.XmlException ex) { throw new InvalidDataException(Path.GetFileName(f) + " is damaged or is not what its name says (" + ex.Message + ")"); }
                    finally { if (!whole) loaded.Remove(f); if (Thread.CurrentThread.ThreadState.HasFlag(System.Threading.ThreadState.AbortRequested)) { db.Dispose(); db = null; } }
                    loaded[f] = v;
                }
            }
            if (!string.IsNullOrEmpty(sql)) foreach (string f in files) Mean(f, files, sql);
            foreach (string f in files) tables.AddRange(names[f]);
            used = DateTime.UtcNow;
            return db;
        }

        void Halt() { Db d = db; if (d != null) d.Interrupt(); }

        static bool Named(string sql, string table) { return Regex.IsMatch(sql, @"(?<!\w)" + Regex.Escape(table) + @"(?!\w)", RegexOptions.IgnoreCase); }

        static string Stem(string file) { return Values.SqlName(Path.GetFileNameWithoutExtension(file)); }

        string Owner(string table)
        {
            foreach (KeyValuePair<string, List<string>> kv in names) if (kv.Value.Count == 1 && string.Equals(kv.Value[0], table, StringComparison.OrdinalIgnoreCase)) return kv.Key;
            return null;
        }

        void Mean(string file, List<string> files, string sql)
        {
            string stem = Stem(file), mine = names[file][0], other;
            if (names[file].Count != 1 || string.Equals(mine, stem, StringComparison.OrdinalIgnoreCase) || !Named(sql, stem) || Named(sql, mine)) return;
            if ((other = Owner(stem)) == null || files.Exists(delegate(string f) { return string.Equals(f, other, StringComparison.OrdinalIgnoreCase); }) || !db.Swap(stem, mine)) return;
            names[file] = new List<string> { stem };
            names[other] = new List<string> { mine };
        }

        public string Apart(List<string> files, string workspace)
        {
            List<string> said = new List<string>(), stems = new List<string>();
            foreach (string f in files) if (!stems.Contains(Stem(f))) stems.Add(Stem(f));
            foreach (string stem in stems)
            {
                List<string> same = new List<string>();
                foreach (KeyValuePair<string, List<string>> kv in names) if (kv.Value.Count == 1 && Stem(kv.Key) == stem) same.Add(kv.Value[0] + " is " + ToolKit.Rel(kv.Key, workspace));
                if (same.Count > 1) said.AddRange(same);
            }
            return said.Count > 0 ? string.Join(", ", said.ToArray()) + "." : null;
        }

        bool Taken(string file, string name)
        {
            foreach (KeyValuePair<string, List<string>> kv in names)
                if (!string.Equals(kv.Key, file, StringComparison.OrdinalIgnoreCase) && kv.Value.Exists(delegate(string n) { return string.Equals(n, name, StringComparison.OrdinalIgnoreCase) || n.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase) && kv.Value.Count > 1; })) return true;
            return false;
        }

        public void Dispose() { if (db != null) db.Dispose(); db = null; loaded.Clear(); names.Clear(); }
    }

    static class ChartDraw
    {
        static readonly string[] Columns = { "x", "y", "by", "names", "low", "high", "files", "sql", "file", "width", "height", "guide" };

        static List<string> Words(object o)
        {
            List<string> l = new List<string>();
            List<object> many = o as List<object>;
            if (many != null) { foreach (object x in many) if (x is string) l.Add((string)x); }
            else if (o is string && ((string)o).Trim().Length > 0) l.Add(((string)o).Trim());
            return l;
        }

        static string Nice(string c)
        {
            string s = Regex.Replace((c ?? "").Replace('_', ' '), " {2,}", " ").Trim();
            return s.Length > 0 && s == s.ToLowerInvariant() && !Regex.IsMatch(s, @"\d") ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
        }

        static string Word(object o)
        {
            string s = Table.Show(o);
            return s.EndsWith(" 00:00:00", StringComparison.Ordinal) ? s.Substring(0, s.Length - 9) : s;
        }

        static bool Number(Table t, int c)
        {
            int n = 0;
            foreach (object[] r in t.Rows) { if (r[c] == null) continue; if (!(r[c] is long || r[c] is double)) return false; n++; }
            return n > 0;
        }

        static int Find(Table t, string name, out string problem)
        {
            problem = null;
            int i = Array.FindIndex(t.Columns, delegate(string c) { return string.Equals(c, name, StringComparison.OrdinalIgnoreCase); });
            if (i < 0) problem = "the result has no column \"" + name + "\". It has: " + string.Join(", ", t.Columns);
            return i;
        }

        static readonly Regex Glued = new Regex(@"^(.*\p{L}) ?((?:19|20)\d{2})$", RegexOptions.CultureInvariant);

        static List<string> Apart(List<string> names)
        {
            if (names.Count < 2) return names;
            if (names.TrueForAll(delegate(string n) { return Glued.IsMatch(n); })) names = names.ConvertAll<string>(delegate(string n) { return Glued.Replace(n, "$1 $2"); });
            List<string[]> w = names.ConvertAll<string[]>(delegate(string n) { return n.Split(' '); });
            int least = int.MaxValue, a = 0, b = 0;
            foreach (string[] n in w) least = Math.Min(least, n.Length);
            while (a < least - 1 && w.TrueForAll(delegate(string[] n) { return n[a] == w[0][a]; })) a++;
            while (b < least - 1 - a && w.TrueForAll(delegate(string[] n) { return n[n.Length - 1 - b] == w[0][w[0].Length - 1 - b]; })) b++;
            List<string> l = w.ConvertAll<string>(delegate(string[] n) { return string.Join(" ", n, a, n.Length - a - b); });
            return new HashSet<string>(l).Count == l.Count ? l : names;
        }

        public static Graph Make(Dictionary<string, object> spec, Table t, out string problem)
        {
            Dictionary<string, object> d = new Dictionary<string, object>(spec);
            if (t == null) { foreach (string k in new[] { "files", "sql", "file", "width", "height", "guide" }) d.Remove(k); return Graph.Make(d, out problem); }
            foreach (string k in Columns) d.Remove(k);
            foreach (string k in new[] { "labels", "series", "values", "data", "rows" }) d.Remove(k);
            problem = null;
            if (t.Rows.Count == 0) { problem = "the query gave no rows, so there is nothing to draw"; return null; }
            object said;
            spec.TryGetValue("type", out said);
            string kind = Graph.KindOf(said as string ?? "bar") ?? "bar";
            bool raw = kind == "histogram" || kind == "box";
            int x = -1, by = -1;
            object o;
            List<string> want = spec.TryGetValue("x", out o) ? Words(o) : new List<string>();
            if (want.Count > 0) { x = Find(t, want[0], out problem); if (x < 0) return null; }
            want = spec.TryGetValue("by", out o) ? Words(o) : new List<string>();
            if (want.Count > 0) { by = Find(t, want[0], out problem); if (by < 0) return null; }
            List<int> ys = new List<int>();
            foreach (string y in spec.TryGetValue("y", out o) ? Words(o) : new List<string>()) { int c = Find(t, y, out problem); if (c < 0) return null; ys.Add(c); }
            int low = -1, high = -1, named = -1;
            if (spec.TryGetValue("low", out o) && o is string) { low = Find(t, (string)o, out problem); if (low < 0) return null; }
            if (spec.TryGetValue("high", out o) && o is string) { high = Find(t, (string)o, out problem); if (high < 0) return null; }
            if (spec.TryGetValue("names", out o) && o is string) { named = Find(t, (string)o, out problem); if (named < 0) return null; }
            if (x < 0 && !raw) { for (int c = 0; c < t.Columns.Length && x < 0; c++) if (c != by && !ys.Contains(c) && (kind == "scatter" || !Number(t, c))) x = c; if (x < 0) x = by == 0 || ys.Contains(0) ? -1 : 0; }
            if (ys.Count == 0) for (int c = 0; c < t.Columns.Length; c++) if (c != x && c != by && c != low && c != high && c != named && Number(t, c)) ys.Add(c);
            if (ys.Count == 0) { problem = "no column of the result holds numbers to draw (columns: " + string.Join(", ", t.Columns) + ")"; return null; }
            if (by < 0 && !raw && kind != "scatter" && ys.Count == 1 && x >= 0)
            {
                HashSet<string> once = new HashSet<string>();
                if (t.Rows.Exists(delegate(object[] r) { return !once.Add(Word(r[x])); }))
                    for (int c = 0; c < t.Columns.Length && by < 0; c++)
                    {
                        if (c == x || c == ys[0] || c == low || c == high || Number(t, c)) continue;
                        HashSet<string> pair = new HashSet<string>(), own = new HashSet<string>();
                        if (t.Rows.TrueForAll(delegate(object[] r) { own.Add(Word(r[c])); return pair.Add(Word(r[x]) + "\u0001" + Word(r[c])); }) && own.Count <= Graph.MostSeries) by = c;
                    }
            }
            List<object> series = new List<object>(), labels = new List<object>();
            List<string> own1 = Apart(ys.ConvertAll<string>(delegate(int c) { return Nice(t.Columns[c]); }));
            Func<int, string> title = delegate(int c) { return ys.Count > 1 ? own1[ys.IndexOf(c)] : ""; };
            if (raw)
            {
                foreach (int y in ys)
                {
                    if (by < 0 && x >= 0 && !Number(t, x)) by = x;
                    if (by < 0) { List<object> v = new List<object>(); foreach (object[] r in t.Rows) if (r[y] != null) v.Add(Table.Num(r[y])); series.Add(Json.O("name", Nice(t.Columns[y]), "values", v)); continue; }
                    List<string> order = new List<string>();
                    Dictionary<string, List<object>> group = new Dictionary<string, List<object>>();
                    foreach (object[] r in t.Rows) { if (r[y] == null) continue; string k = Word(r[by]); List<object> v; if (!group.TryGetValue(k, out v)) { group[k] = v = new List<object>(); order.Add(k); } v.Add(Table.Num(r[y])); }
                    foreach (string k in order) series.Add(Json.O("name", k, "values", group[k]));
                }
            }
            else if (kind == "scatter" || (kind == "line" || kind == "area") && x >= 0 && Number(t, x) && !Years(t, x) && !(MonthColumn.IsMatch(t.Columns[x]) && t.Rows.TrueForAll(delegate(object[] r) { return r[x] is long && (long)r[x] >= 1 && (long)r[x] <= 12; })))
            {
                List<string> order = new List<string>();
                Dictionary<string, List<object[]>> group = new Dictionary<string, List<object[]>>();
                foreach (object[] r in t.Rows) { string k = by < 0 ? "" : Word(r[by]); List<object[]> v; if (!group.TryGetValue(k, out v)) { group[k] = v = new List<object[]>(); order.Add(k); } v.Add(r); }
                foreach (string k in order)
                    foreach (int y in ys)
                    {
                        List<object> xs = new List<object>(), vs = new List<object>(), ps = new List<object>();
                        foreach (object[] r in group[k]) { if (r[x] == null || r[y] == null) continue; xs.Add(Table.Num(r[x])); vs.Add(Table.Num(r[y])); if (named >= 0) ps.Add(Word(r[named])); }
                        Dictionary<string, object> s = Json.O("name", by < 0 ? title(y) : k, "x", xs, "values", vs);
                        if (named >= 0) s["points"] = ps;
                        series.Add(s);
                    }
                if (!d.ContainsKey("x_title")) d["x_title"] = Nice(t.Columns[x]);
                if (!d.ContainsKey("y_title") && ys.Count == 1) d["y_title"] = Nice(t.Columns[ys[0]]);
            }
            else if (by >= 0)
            {
                List<string> rows = new List<string>(), order = new List<string>();
                Dictionary<string, int> at = new Dictionary<string, int>(), who = new Dictionary<string, int>();
                foreach (object[] r in t.Rows) { string a = Word(r[x]), b = Word(r[by]); if (!at.ContainsKey(a)) { at[a] = rows.Count; rows.Add(a); } if (!who.ContainsKey(b)) { who[b] = order.Count; order.Add(b); } }
                if (order.Count > Graph.MostSeries) { problem = "\"" + t.Columns[by] + "\" has " + order.Count + " different values, too many for one chart (" + Graph.MostSeries + " at most). Keep the biggest and add the rest up as \"Other\" in the query"; return null; }
                List<string> sorted = new List<string>(rows);
                GraphTime time = null;
                sorted.Sort(string.CompareOrdinal);
                if (GraphTime.Read(rows, "en") == null) time = GraphTime.Read(sorted, "en");
                if (time != null) { rows = sorted; at.Clear(); for (int i = 0; i < rows.Count; i++) at[rows[i]] = i; }
                double[,] v = new double[order.Count, rows.Count], lo = new double[order.Count, rows.Count], hi = new double[order.Count, rows.Count];
                for (int i = 0; i < order.Count; i++) for (int j = 0; j < rows.Count; j++) v[i, j] = lo[i, j] = hi[i, j] = double.NaN;
                int doubled = 0;
                foreach (object[] r in t.Rows)
                {
                    int i = who[Word(r[by])], j = at[Word(r[x])];
                    if (!double.IsNaN(v[i, j])) doubled++;
                    v[i, j] = Table.Num(r[ys[0]]);
                    if (low >= 0) lo[i, j] = Table.Num(r[low]);
                    if (high >= 0) hi[i, j] = Table.Num(r[high]);
                }
                if (doubled > 0) { problem = "the result has several rows for the same " + t.Columns[x] + " and " + t.Columns[by] + ". Add them up in the query with group by " + t.Columns[x] + ", " + t.Columns[by]; return null; }
                for (int i = 0; i < order.Count; i++)
                {
                    List<object> vs = new List<object>(), l = new List<object>(), h = new List<object>();
                    for (int j = 0; j < rows.Count; j++) { vs.Add(v[i, j]); l.Add(lo[i, j]); h.Add(hi[i, j]); }
                    Dictionary<string, object> s = Json.O("name", order[i], "values", vs);
                    if (low >= 0) s["low"] = l;
                    if (high >= 0) s["high"] = h;
                    series.Add(s);
                }
                foreach (string r in rows) labels.Add(r);
            }
            else
            {
                HashSet<string> once = new HashSet<string>();
                for (int i = 0; i < t.Rows.Count; i++) { string l = x < 0 ? (i + 1).ToString(CultureInfo.InvariantCulture) : Word(t.Rows[i][x]); once.Add(l); labels.Add(l.Length == 0 ? "\u2013" : l); }
                if (once.Count < t.Rows.Count * 0.7 && t.Rows.Count > 6) { problem = "\"" + t.Columns[x] + "\" repeats itself in the result (" + t.Rows.Count + " rows, " + once.Count + " different). Add the rows up in the query with group by, or name the column that tells them apart in by"; return null; }
                foreach (int y in ys)
                {
                    List<object> v = new List<object>(), l = new List<object>(), h = new List<object>();
                    foreach (object[] r in t.Rows) { v.Add(Table.Num(r[y])); if (low >= 0) l.Add(Table.Num(r[low])); if (high >= 0) h.Add(Table.Num(r[high])); }
                    Dictionary<string, object> s = Json.O("name", title(y), "values", v);
                    if (low >= 0 && ys.Count == 1) s["low"] = l;
                    if (high >= 0 && ys.Count == 1) s["high"] = h;
                    series.Add(s);
                }
                if (ys.Count == 1 && !d.ContainsKey("y_title")) d["y_title"] = Nice(t.Columns[ys[0]]);
            }
            List<string> colors = spec.TryGetValue("colors", out o) ? Words(o) : new List<string>();
            if (series.Count > 1 && colors.Count > 0) { for (int i = 0; i < Math.Min(colors.Count, series.Count); i++) ((Dictionary<string, object>)series[i])["color"] = colors[i]; d.Remove("colors"); }
            d["series"] = series;
            if (labels.Count > 0) d["labels"] = labels;
            Graph g = Graph.Make(d, out problem);
            if (g != null && x >= 0 && labels.Count > 1 && labels.Count == g.Labels.Count && MonthColumn.IsMatch(t.Columns[x]) && g.Labels.TrueForAll(delegate(string l) { int m; return l.Length <= 2 && int.TryParse(l, out m) && m >= 1 && m <= 12; }))
            {
                string[] names = GraphWords.Culture(GraphWords.Detect(g, "en")).DateTimeFormat.AbbreviatedMonthNames;
                for (int i = 0; i < g.Labels.Count; i++) g.Labels[i] = names[int.Parse(g.Labels[i], CultureInfo.InvariantCulture) - 1].TrimEnd('.');
            }
            return g;
        }

        static readonly Regex MonthColumn = new Regex(@"^(?:month|mon|mm|kuukausi|kk|monat|m\u00e5nad|m\u00e5ned|maand|mois|mes|m\u00eas|mese|miesi\u0105c)(?:[_ ]?(?:no|nr|num|number|nro))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static bool Years(Table t, int c) { return t.Rows.TrueForAll(delegate(object[] r) { return r[c] is long && (long)r[c] >= 1500 && (long)r[c] <= 2200; }); }

        public static string FileFor(string title)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (title ?? "").ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) ? c : '-');
            string s = Regex.Replace(sb.ToString(), "-+", "-").Trim('-');
            if (s.Length > 48) { int cut = s.LastIndexOf('-', 48); s = s.Substring(0, cut > 16 ? cut : 48); }
            return (s.Length == 0 ? "chart" : s) + ".png";
        }

        public static string Kept(ToolContext ctx, string title)
        {
            string root = Path.Combine(Program.DataDir ?? Path.GetTempPath(), "chats"), dir = string.IsNullOrEmpty(ctx.Cfg.ChatPath) ? Path.Combine(Program.TempDir ?? Path.GetTempPath(), "charts") : Path.Combine(Path.Combine(root, "pictures"), Path.GetFileNameWithoutExtension(ctx.Cfg.ChatPath)), name = FileFor(title), file = Path.Combine(dir, name);
            Directory.CreateDirectory(dir);
            for (int i = 2; File.Exists(file); i++) file = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + "-" + i + ".png");
            return file;
        }
    }

    abstract class NumbersTool : FileJobTool
    {
        protected static double D(Dictionary<string, object> a, string k) { object o; return a.TryGetValue(k, out o) ? Graph.Number(o) : double.NaN; }

        protected static bool Draw(ToolContext ctx, Dictionary<string, object> spec, Table t, ToolOutcome o, StringBuilder sb, out ToolOutcome fail)
        {
            fail = null;
            string problem;
            Graph g = ChartDraw.Make(spec, t, out problem);
            if (g == null) { fail = ToolOutcome.Fail("The chart can't be drawn: " + problem + "."); return false; }
            string want = S(spec, "file");
            if (!string.IsNullOrEmpty(want) && Path.GetExtension(want).Length == 0) want += ".png";
            bool shown = string.IsNullOrEmpty(want);
            string file = shown ? ChartDraw.Kept(ctx, g.Title) : Output(ctx, want, null, out fail);
            if (file == null) return false;
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext != ".png" && ext != ".svg" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp") { fail = ToolOutcome.Fail("A chart is saved as .png, .svg or .jpg."); return false; }
            double w = D(spec, "width"), h = D(spec, "height");
            List<string> told = new List<string>();
            if (g.Accent.Length == 0 && !g.Dark && g.Ground.Length == 0) g.Accent = "";
            GraphFile.Save(g, file, double.IsNaN(w) && double.IsNaN(h) ? 0 : (int)(double.IsNaN(w) ? h * 1.6 : w), double.IsNaN(h) ? 0 : (int)h, "en", told);
            sb.Append("Drew ").Append(shown ? "the chart" : Rel(ctx, file)).Append(ctx.Cfg.Vision && ext != ".svg" ? " (shown below)" : "").Append(". Put it into your answer with ![").Append(g.Title.Length > 0 ? g.Title.Replace("[", "(").Replace("]", ")") : "Chart").Append("](").Append(file.IndexOf(' ') >= 0 || file.IndexOf('(') >= 0 ? "<" + file + ">" : file).Append(") on a line of its own: in the chat it is alive, with hovering, a table view and copying").Append(shown ? ", so say nothing about a file" : "").Append(". ").Append(g.Series.Count > 1 ? "Its colours follow the user's theme there: in your text call the series by their names, never by colour.\n" : "\n");
            sb.Append(GraphCheck.Report(g, told, true));
            if (!shown) sb.Append("Its colours, for what it goes into: ").Append(GraphPaint.Inks(g)).Append(".\n");
            List<ImageData> seen = ext == ".svg" ? null : Show(ctx, new List<string> { file }, 1, 900);
            if (seen != null) { if (o.Images == null) o.Images = seen; else o.Images.AddRange(seen); }
            if (shown) return true;
            if (o.Paths == null) o.Paths = new List<string>();
            o.Paths.Add(file);
            return true;
        }

        protected static Outcome Test(Dictionary<string, object> q, Table t, out string problem)
        {
            problem = null;
            Func<string, double[]> col = null;
            string bad = null;
            col = delegate(string k)
            {
                string name = S(q, k);
                int i = name == null ? -1 : Array.FindIndex(t.Columns, delegate(string c) { return string.Equals(c, name, StringComparison.OrdinalIgnoreCase); });
                if (i < 0) { bad = "test " + k + " \"" + name + "\" is no column of the result (" + string.Join(", ", t.Columns) + ")"; return new double[0]; }
                return t.Numbers(t.Columns[i]);
            };
            Outcome o = null;
            if (S(q, "value") != null && S(q, "group") != null)
            {
                double[] v = col("value");
                string by = S(q, "group");
                int gi = Array.FindIndex(t.Columns, delegate(string c) { return string.Equals(c, by, StringComparison.OrdinalIgnoreCase); });
                if (bad == null && gi < 0) bad = "test group \"" + by + "\" is no column of the result (" + string.Join(", ", t.Columns) + ")";
                if (bad != null) { problem = bad; return null; }
                List<string> names = new List<string>();
                Dictionary<string, List<double>> g = new Dictionary<string, List<double>>();
                bool yes = true;
                for (int i = 0; i < v.Length; i++)
                {
                    if (double.IsNaN(v[i]) || t.Rows[i][gi] == null) continue;
                    string k = Table.Show(t.Rows[i][gi]);
                    List<double> l;
                    if (!g.TryGetValue(k, out l)) { g[k] = l = new List<double>(); names.Add(k); }
                    l.Add(v[i]);
                    if (v[i] != 0 && v[i] != 1) yes = false;
                }
                if (names.Count < 2) { problem = "test needs at least two groups in \"" + by + "\""; return null; }
                if (names.Count > 40) { problem = "\"" + by + "\" has " + names.Count + " groups, too many to compare"; return null; }
                names.Sort(StringComparer.OrdinalIgnoreCase);
                if (yes)
                {
                    if (names.Count == 2) return Stats.Shares(names[0], Stats.Sum(g[names[0]].ToArray()), g[names[0]].Count, names[1], Stats.Sum(g[names[1]].ToArray()), g[names[1]].Count);
                    double[,] c = new double[names.Count, 2];
                    for (int i = 0; i < names.Count; i++) { c[i, 0] = Stats.Sum(g[names[i]].ToArray()); c[i, 1] = g[names[i]].Count - c[i, 0]; }
                    o = Stats.Counts(c);
                    for (int i = 0; i < names.Count; i++) o.Lines.Add(names[i] + ": " + (c[i, 0] / g[names[i]].Count * 100).ToString("0.##", CultureInfo.InvariantCulture) + " % (" + c[i, 0] + " of " + g[names[i]].Count + ")");
                    return o;
                }
                return Stats.Groups(names, names.ConvertAll(delegate(string k) { return g[k].ToArray(); }));
            }
            if (S(q, "x") != null && S(q, "y") != null) { double[] a = col("x"), b = col("y"); o = Stats.Related(a, b); }
            else if (S(q, "before") != null && S(q, "after") != null) { double[] a = col("before"), b = col("after"); o = Stats.Paired(a, b); }
            else if (S(q, "trend") != null) o = Stats.Trend(col("trend"));
            else { problem = "test takes value and group, x and y, before and after, or trend"; return null; }
            if (bad != null) { problem = bad; return null; }
            return o;
        }

        protected static Dictionary<string, object> Object(Dictionary<string, object> a, string k)
        {
            object v;
            if (!a.TryGetValue(k, out v) || v == null) return null;
            return v as Dictionary<string, object> ?? (v is string ? Json.TryParse((string)v) as Dictionary<string, object> : null);
        }
    }

    class DataTool : NumbersTool
    {
        public override string Name { get { return "query_data"; } }
        public override string Description { get { return "Look at and work out tables on the user's PC: CSV, TSV, Excel and JSON files, each a table named after its file (lowercase, _ for other characters; one table per Excel sheet: file_sheet). Without sql you get every column with its range and most common values, and what looks wrong (doubled rows, spelling variants, slipped decimals, gaps, a total row): start with that. With sql (SQLite, plus median, percentile(x, 90), stdev, regexp and maths functions) you get the rows. Put several statements into one call. Tables and views you create stay for your next calls, so clean the data once, as a view, and go on from there; the files themselves never change."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> files = P("array", "The data files");
                files["items"] = Json.O("type", "string");
                return Obj("files", files, true,
                           "sql", P("string", ""), false,
                           "test", P("object", "Real or chance? {value, group}: do the groups differ (raw rows, one per case; 0/1 values for yes/no). {x, y}: do two columns go together. {before, after}: did the same cases change. {trend}: does a column rise or fall row by row. Columns of the last result"), false,
                           "chart", P("object", "Draw the last result: the options of the chart tool, with x, y and by naming columns"), false,
                           "output", P("string", "Save the last result as .csv, .xlsx or .json. In .xlsx dates are real dates, and a column of texts that start with = becomes formulas"), false,
                           "max_rows", P("integer", "Per result (default 50, max 500)"), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            string t;
            List<string> files = Strings(a, "files");
            string from = files.Count == 0 ? "the data" : ReadFileTool.Short(files[0]) + (files.Count == 1 ? "" : files.Count == 2 ? " and " + ReadFileTool.Short(files[1]) : " and " + (files.Count - 1) + " more files");
            Dictionary<string, object> chart = Object(a, "chart");
            if (chart != null && !string.IsNullOrEmpty(t = Json.Str(chart, "title"))) return "Draw the chart \u201C" + (t.Length > 50 ? t.Substring(0, 50) + "\u2026" : t) + "\u201D";
            return (chart != null ? "Draw a chart from " : Object(a, "test") != null ? "Test a difference in " : string.IsNullOrEmpty(S(a, "sql")) ? "Look at " : "Analyze ") + from;
        }

        static string Brief(string sql)
        {
            string s = System.Text.RegularExpressions.Regex.Replace(sql, @"\s+", " ").Trim();
            return s.Length > 90 ? s.Substring(0, 89) + "\u2026" : s;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            List<string> files = Strings(a, "files"), full = new List<string>();
            if (files.Count == 0) return ToolOutcome.Fail("files is required");
            if (Sqlite.Version() == null) return ToolOutcome.Fail("SQLite is not available on this PC (Windows 10 or newer ships it). Use run_code with Table and Stats instead.");
            ToolOutcome fail;
            foreach (string f in files) { string p = Input(ctx, f, out fail); if (p == null) return fail; full.Add(p); }
            StringBuilder sb = new StringBuilder();
            ToolOutcome o = ToolOutcome.Ok("", "");
            o.Untrusted = true;
            try
            {
                DataShelf shelf = DataShelf.Of(ctx.Session);
                lock (shelf)
                {
                    List<string> names = new List<string>();
                    string sql = S(a, "sql");
                    Db db = shelf.Load(full, names, sql, ctx.Ct);
                    string apart = shelf.Apart(full, ctx.Workspace);
                    Dictionary<string, object> chart = Object(a, "chart"), test = Object(a, "test");
                    if (string.IsNullOrEmpty(sql) && (chart != null || test != null) && names.Count == 1) sql = "select * from " + Db.Name(names[0]);
                    if (string.IsNullOrEmpty(sql))
                    {
                        if (apart != null) sb.Append(apart).Append('\n');
                        foreach (string t in names)
                        {
                            if (sb.Length > 0) sb.Append('\n');
                            sb.Append(TableLook.Describe(db, t, DateTime.Now));
                            sb.Append("First rows:\n").Append(db.Query("select * from " + Db.Name(t) + " limit " + (names.Count > 3 ? 2 : 4)).ToMarkdown(5));
                        }
                        o.Text = sb.ToString();
                        o.Summary = "Looked at " + files.Count + (files.Count == 1 ? " file" : " files");
                        return o;
                    }
                    if (apart != null) sb.Append(apart).Append('\n');
                    List<Table> results = new List<Table>();
                    int silent = 0;
                    string error = null;
                    int failed = 0;
                    SortedDictionary<int, string> wrong = new SortedDictionary<int, string>();
                    foreach (string one in Db.Statements(sql))
                    {
                        try { silent += db.All(one, null, results); }
                        catch (IOException e)
                        {
                            if (error == null) error = e.Message;
                            string had;
                            if (failed++ < 4) wrong[results.Count] = (wrong.TryGetValue(results.Count, out had) ? had : "") + "\n" + Brief(one) + "\nfailed: " + e.Message + "\n";
                        }
                    }
                    if (error != null && results.Count == 0) return ToolOutcome.Fail(error + "\nTables: " + db.Describe().Trim());
                    int max = Math.Max(1, Math.Min(500, I(a, "max_rows", results.Count > 1 ? 30 : 50)));
                    for (int i = 0; i <= results.Count; i++)
                    {
                        string bad;
                        if (wrong.TryGetValue(i, out bad)) sb.Append(bad);
                        if (i == results.Count) break;
                        Table t = results[i];
                        if (results.Count > 1 || error != null) sb.Append(sb.Length > 0 ? "\n" : "").Append(Brief(t.Name)).Append('\n');
                        sb.Append(t.Count.ToString("#,0", CultureInfo.InvariantCulture)).Append(t.Count == 1 ? " row" : " rows").Append(":\n").Append(t.ToMarkdown(max));
                    }
                    if (error != null) sb.Append("\nOnly send again what failed. Tables: ").Append(db.Describe().Trim()).Append('\n');
                    if (results.Count == 0) sb.Append("Done. ").Append(silent).Append(silent == 1 ? " statement" : " statements").Append(" ran without a result of their own.\nTables now: ").Append(db.Describe().Trim()).Append('\n');
                    Table r = results.Count > 0 ? results[results.Count - 1] : null;
                    if (r != null && test != null)
                    {
                        string problem;
                        Outcome says = Test(test, r, out problem);
                        if (says == null) sb.Append("\nThe test could not run: ").Append(problem).Append(".\n");
                        else sb.Append('\n').Append(says).Append('\n');
                    }
                    string output = S(a, "output");
                    if (r != null && !string.IsNullOrEmpty(output))
                    {
                        string outFull = Output(ctx, output, null, out fail);
                        if (outFull == null) return fail;
                        string ext = Path.GetExtension(outFull).ToLowerInvariant();
                        if (ext == ".xlsx") { r.Name = Path.GetFileNameWithoutExtension(outFull); r.SaveXlsx(outFull); }
                        else if (ext == ".json") File.WriteAllText(outFull, ToJson(r), new UTF8Encoding(false));
                        else r.SaveCsv(outFull);
                        sb.Append("Saved the result as ").Append(Rel(ctx, outFull)).Append(".\n");
                        o.Paths = new List<string> { outFull };
                    }
                    if (chart != null && r != null && !Draw(ctx, chart, r, o, sb, out fail))
                    {
                        if (fail != null && fail.Denied) return fail;
                        sb.Append(fail == null ? "The chart could not be drawn." : fail.Text).Append('\n');
                    }
                    o.Summary = results.Count > 1 ? results.Count + " results" : r == null ? "Done" : r.Count.ToString("#,0", CultureInfo.InvariantCulture) + (r.Count == 1 ? " row" : " rows");
                }
            }
            catch (Exception e) { return ToolOutcome.Fail(Problem(e)); }
            o.Text = sb.ToString();
            return o;
        }

        static string ToJson(Table t)
        {
            List<object> rows = new List<object>();
            foreach (object[] r in t.Rows)
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                for (int i = 0; i < t.Columns.Length; i++) d[t.Columns[i]] = r[i] is long ? (double)(long)r[i] : r[i];
                rows.Add(d);
            }
            return Json.Write(rows);
        }
    }

    class ChartTool : NumbersTool
    {
        public override string Name { get { return "chart"; } }
        public override string Description { get { return "Draw a chart, from the rows of a file (files, sql) or from numbers you have (labels, series), and get it checked. Use it whenever numbers are easier to see than to read: how something changed, which is biggest, how a whole splits up, how two things go together, what comes next. Not for one or two numbers: a sentence is better. You get the picture, figures worked out from the data, and what to improve. In the chat it is alive: hovering, a table view, copying. The title says what came out (\"December sold twice as much as any other month\"). guide: true explains every option and which chart answers which question."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> files = P("array", "Data files to take the numbers from (CSV, TSV, Excel, JSON; tables are named as in query_data, and views you made there work here)");
                files["items"] = Json.O("type", "string");
                Dictionary<string, object> labels = P("array", "Without files: the names along the axis, or dates like 2026-03");
                labels["items"] = Json.O("type", "string");
                Dictionary<string, object> series = P("array", "Without files: [{name, values}]. For scatter also x, and points (names). low and high, or error, show a range");
                series["items"] = Json.O("type", "object");
                return Obj("type", P("string", Graph.Asked), false,
                           "title", P("string", "What came out, as a sentence"), false,
                           "note", P("string", "What is counted, where and when"), false,
                           "unit", P("string", "Goes with every number, such as €, %, kWh"), false,
                           "files", files, false,
                           "sql", P("string", "The query that gives the rows (default: the whole table)"), false,
                           "x", P("string", "Column with the names or dates"), false,
                           "y", P("string", "Column with the values, or a list of columns"), false,
                           "by", P("string", "Column that splits the rows into several series"), false,
                           "labels", labels, false,
                           "series", series, false,
                           "highlight", P("string", "The label or series that matters, or a list: it gets the colour, the rest is grey"), false,
                           "notes", P("array", "[{at: label, text, series}]: a short remark right where something happens"), false,
                           "rules", P("array", "[{at: value, label, \"median\" or \"average\", name}]: a goal, a limit, a day something changed"), false,
                           "sort", P("string", "down or up"), false,
                           "forecast", P("integer", "This many steps ahead, worked out from the past, with a range and a test of how far off the method was"), false,
                           "split", P("boolean", "A small chart for each series"), false,
                           "source", P("string", "Where the numbers are from"), false,
                           "file", P("string", "Only when the picture is needed as a file: the user asked for one, or it goes into a page, a document or slides. .png, .svg or .jpg"), false,
                           "width", P("integer", "Only for a fixed size"), false,
                           "height", P("integer", ""), false,
                           "options", P("object", "More: bands, log, trend, own_scales, values_shown, bins, decimals, from, to, colors, x_unit, x_title, y_title, names, low, high, language, dark, font, accent, ground"), false,
                           "guide", P("boolean", ""), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            string t = S(a, "title");
            return string.IsNullOrEmpty(t) ? I(a, "guide", 0) != 0 || a.ContainsKey("guide") ? "Read how to make a good chart" : "Draw a chart" : "Draw the chart \u201C" + (t.Length > 50 ? t.Substring(0, 50) + "\u2026" : t) + "\u201D";
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            Dictionary<string, object> spec = new Dictionary<string, object>(a), more = Object(a, "options");
            spec.Remove("options");
            if (more != null) foreach (KeyValuePair<string, object> kv in more) if (!spec.ContainsKey(kv.Key)) spec[kv.Key] = kv.Value;
            foreach (string k in new[] { "series", "labels", "notes", "rules", "bands", "highlight", "y" }) { object v; if (spec.TryGetValue(k, out v) && v is string && ((string)v).TrimStart().StartsWith("[", StringComparison.Ordinal)) { object p = Json.TryParse((string)v); if (p != null) spec[k] = p; } }
            object g;
            if (spec.TryGetValue("guide", out g) && (g is bool && (bool)g || g is string && (string)g == "true") && !spec.ContainsKey("series") && !spec.ContainsKey("files")) return ToolOutcome.Ok(GraphGuide.Text, "Read the guide");
            List<string> files = Strings(a, "files"), full = new List<string>();
            ToolOutcome fail, o = ToolOutcome.Ok("", "");
            StringBuilder sb = new StringBuilder();
            foreach (string f in files) { string p = Input(ctx, f, out fail); if (p == null) return fail; full.Add(p); }
            try
            {
                Table t = null;
                if (full.Count > 0)
                {
                    if (Sqlite.Version() == null) return ToolOutcome.Fail("SQLite is not available on this PC (Windows 10 or newer ships it), so give the numbers in labels and series.");
                    o.Untrusted = true;
                    DataShelf shelf = DataShelf.Of(ctx.Session);
                    lock (shelf)
                    {
                        List<string> names = new List<string>();
                        string sql = S(a, "sql");
                        Db db = shelf.Load(full, names, sql, ctx.Ct);
                        if (string.IsNullOrEmpty(sql)) { if (names.Count != 1) return ToolOutcome.Fail("Say in sql which rows to draw. Tables: " + db.Describe().Trim()); sql = "select * from " + Db.Name(names[0]); }
                        try { t = db.Query(sql); }
                        catch (IOException e) { return ToolOutcome.Fail(e.Message + "\nTables: " + db.Describe().Trim()); }
                    }
                }
                if (!Draw(ctx, spec, t, o, sb, out fail)) return fail ?? ToolOutcome.Fail("The chart could not be drawn.");
            }
            catch (Exception e) { return ToolOutcome.Fail(Problem(e)); }
            o.Text = sb.ToString();
            o.Summary = "Drew the chart";
            return o;
        }
    }
}
