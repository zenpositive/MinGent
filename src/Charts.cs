using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace MinGent
{
    sealed class GraphCard
    {
        public readonly Graph G;
        public readonly string Problem;
        public bool Table, All;
        public double Born = -1;
        public GraphZone Over;
        GraphPlan plan;
        string key;

        public GraphCard(string source) { G = Graph.Parse(source, out Problem); }

        public GraphPlan Plan(Graphics g, ChatFonts f, Theme th, int width, string lang)
        {
            GraphLook look = GraphLook.In(th);
            string k = look.Key + "|" + width + "|" + f.PointSize + "|" + lang;
            if (plan != null && k == key) return plan;
            Over = null;
            plan = GraphPlan.Make(G, new ScreenPen(g, f), look, width, 0, 0, lang);
            key = k;
            return plan;
        }

        public GraphZone Find(Point p) { return plan == null || Born >= 0 ? null : plan.Over(p.X, p.Y); }

        public bool Moving { get { return Born == 0 || Born > 0 && Motion.Now - Born < GraphPaint.Length; } }

        public void Paint(Graphics g, Rectangle r, ChatFonts f, Theme th, string lang, bool head)
        {
            GraphPlan p = Plan(g, f, th, r.Width, lang);
            if (head) { GraphPaint.Draw(g, p, new ScreenPen(g, f), r.X, r.Y, -1, null, p.Heads); return; }
            double t = -1;
            if (Born == 0) Born = Motion.Now;
            if (Born > 0) { t = Motion.Now - Born; if (t >= GraphPaint.Length) { Born = -1; t = -1; } }
            GraphPaint.Draw(g, p, new ScreenPen(g, f), r.X, r.Y, t, Over);
            if (Over != null && (!p.Quiet || Over.Near) && Over.Values.Count > 0) Say(g, r, p, f, th);
        }

        void Say(Graphics g, Rectangle r, GraphPlan p, ChatFonts f, Theme th)
        {
            int pad = UI.S(10), names = 0, values = 0, line = f.SmallLineH + UI.S(1), dot = UI.S(8);
            bool named = Over.Names.Exists(delegate(string s) { return s.Length > 0; });
            foreach (string s in Over.Names) names = Math.Max(names, f.Width(g, s, f.Small));
            foreach (string s in Over.Values) values = Math.Max(values, f.Width(g, s, f.SmallBold));
            int swatch = named && Over.Names.Count > 1 ? dot + UI.S(7) : 0, w = Math.Max(f.Width(g, Over.Head, f.Small), swatch + names + (named ? UI.S(14) : 0) + values) + pad * 2, h = (Over.Head.Length > 0 ? line + UI.S(2) : 0) + line * Over.Values.Count + pad * 2 - UI.S(4);
            float ax = float.IsNaN(Over.Line) ? Over.R.X + Over.R.Width / 2 : Over.Line, half = float.IsNaN(Over.Line) ? Math.Min(Over.R.Width / 2, UI.S(26)) : 0;
            int x = r.X + (int)(ax + half) + UI.S(12), y = r.Y + (int)Math.Max(0, Over.R.Y + (Over.R.Height > UI.S(90) ? UI.S(4) : (Over.R.Height - h) / 2));
            if (x + w > r.Right) x = Math.Max(r.X, r.X + (int)(ax - half) - UI.S(12) - w);
            y = Math.Max(r.Y, Math.Min(r.Bottom - h, y));
            Rectangle box = new Rectangle(x, y, w, h);
            for (int i = 3; i > 0; i--) { Rectangle s = box; s.Offset(0, UI.S(2)); s.Inflate(i, i); using (SolidBrush b = new SolidBrush(Color.FromArgb(th.Dark ? 34 : 10, 0, 0, 0))) using (GraphicsPath path = Glyphs.RoundF(s, UI.S(8) + i)) { SmoothingMode was = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(b, path); g.SmoothingMode = was; } }
            Relief.Fill(g, box, UI.S(8), th.MenuBack, th.MenuBack, th.Border, Color.Empty);
            const TextFormatFlags flat = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping;
            int ty = y + pad - UI.S(2);
            if (Over.Head.Length > 0) { TextRenderer.DrawText(g, Over.Head, f.Small, new Point(x + pad, ty), th.ChromeDim, flat); ty += line + UI.S(2); }
            for (int i = 0; i < Over.Values.Count; i++)
            {
                if (swatch > 0 && !Over.Colors[i].IsEmpty) Glyphs.Dot(g, new Rectangle(x + pad, ty + (line - dot) / 2, dot, dot), Over.Colors[i], dot);
                if (named) TextRenderer.DrawText(g, Over.Names[i], f.Small, new Point(x + pad + swatch, ty), th.MenuFore, flat);
                int vw = f.Width(g, Over.Values[i], f.SmallBold);
                TextRenderer.DrawText(g, Over.Values[i], f.SmallBold, new Point(named ? x + w - pad - vw : x + pad, ty), th.MenuFore, flat);
                ty += line;
            }
        }
    }

    static class Charts
    {
        public const string Lang = "chart";
        public const int ImageTag = 1 << 20, DataTag = 2 << 20, TableTag = 3 << 20, AllTag = 4 << 20;
        const int Short = 16;
        public static string Tongue = "en";
        public static bool Fresh;

        static readonly Dictionary<string, GraphCard> cards = new Dictionary<string, GraphCard>();

        public static GraphCard Card(string source)
        {
            source = source ?? "";
            GraphCard c;
            if (cards.TryGetValue(source, out c)) return c;
            if (cards.Count > 300) cards.Clear();
            c = new GraphCard(source);
            if (c.G != null) cards[source] = c;
            return c;
        }

        public static int BlockOf(int tag) { return tag & (ImageTag - 1); }

        public static int CopyKind(int tag) { return tag >> 20; }

        public static double Step(double span, int parts)
        {
            if (span <= 0 || double.IsNaN(span)) return 1;
            double raw = span / Math.Max(1, parts);
            double mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            double lead = raw / mag;
            return (lead <= 1 ? 1 : lead <= 2 ? 2 : lead <= 2.5 ? 2.5 : lead <= 5 ? 5 : 10) * mag;
        }

        public static int Width(int room) { return Math.Min(room, UI.S(780)); }

        public static int Layout(Graphics g, GraphCard card, string source, int width, int y, ChatFonts f, Theme th, MdLayout L)
        {
            int w = Width(width), block = L.CodeBlocks.Count;
            L.CodeBlocks.Add(source);
            int rows = 0;
            if (card.Table)
            {
                GraphPlan p = card.Plan(g, f, th, w, Tongue);
                if (p.Heads > 0) { L.Ops.Add(new DrawOp { Kind = DrawOp.KGraph, Card = card, Tag = block, Base = 1, NoSelect = true, R = new Rectangle(0, y, w, (int)Math.Ceiling(p.HeadH)) }); y += (int)Math.Ceiling(p.HeadH); }
                MdBlock b = Block(card.G);
                TableOrder.Arrange(b);
                rows = b.Rows.Count - 1;
                if (rows > Short + 6 && !card.All) b.Rows.RemoveRange(Short + 1, rows - Short);
                y = MdRenderer.Rows(g, b, w, y, f, L);
            }
            else
            {
                if (Fresh && card.Born < 0 && !card.Moving && !born.Contains(card)) { born.Add(card); card.Born = 0; }
                GraphPlan p = card.Plan(g, f, th, w, Tongue);
                L.Ops.Add(new DrawOp { Kind = DrawOp.KGraph, Card = card, Tag = block, NoSelect = true, R = new Rectangle(0, y, w, (int)Math.Ceiling(p.H)) });
                y += (int)Math.Ceiling(p.H);
            }
            y += UI.S(8);
            int x = -UI.S(6), h = f.SmallLineH + UI.S(6);
            List<string> words = new List<string> { card.Table ? "Chart" : "Table", "Copy picture", "Copy data" };
            List<int> tags = new List<int> { TableTag, ImageTag, DataTag };
            if (rows > Short + 6) { words.Insert(1, card.All ? "Fewer rows" : "All " + rows.ToString("#,0", CultureInfo.InvariantCulture) + " rows"); tags.Insert(1, AllTag); }
            for (int i = 0; i < words.Count; i++)
            {
                int bw = Math.Max(i == 0 ? Math.Max(f.Width(g, "Chart", f.Small), f.Width(g, "Table", f.Small)) : f.Width(g, f.CopiedWord, f.Small), f.Width(g, words[i], f.Small)) + UI.S(32);
                if (x + bw > width) break;
                L.Ops.Add(new DrawOp { Kind = DrawOp.KCopy, Tag = tags[i] + block, Text = words[i], R = new Rectangle(x, y, bw, h) });
                x += bw + UI.S(2);
            }
            return y + h;
        }

        static readonly HashSet<GraphCard> born = new HashSet<GraphCard>();

        public static bool Moving(MdLayout L)
        {
            foreach (DrawOp op in L.Ops) if (op.Kind == DrawOp.KGraph && op.Card.Moving) return true;
            return false;
        }

        static readonly Regex Head = new Regex("\"title\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.CultureInvariant);

        public static int Pending(Graphics g, string source, int width, int y, ChatFonts f, MdLayout L)
        {
            Match m = Head.Match(source);
            string title = m.Success ? Json.TryParse("\"" + m.Groups[1].Value + "\"") as string ?? "" : "";
            int w = Width(width), line = f.Chart.Height;
            if (title.Length > 0) L.Ops.Add(new DrawOp { Kind = DrawOp.KText, Text = Fit(g, f, title, f.Chart, w), Font = f.Chart, Role = DrawOp.RFore, NoSelect = true, R = new Rectangle(0, y, w, line) });
            y += line + UI.S(26);
            for (int i = 0; i < 4; i++) { L.Ops.Add(new DrawOp { Kind = DrawOp.KLine, NoSelect = true, R = new Rectangle(0, y, w, 1) }); if (i < 3) y += UI.S(58); }
            return y + UI.S(34);
        }

        static string Fit(Graphics g, ChatFonts f, string text, Font font, int room)
        {
            if (f.Width(g, text, font) <= room) return text;
            for (int n = text.Length - 1; n > 1; n--) { string cut = text.Substring(0, n).TrimEnd() + "\u2026"; if (f.Width(g, cut, font) <= room) return cut; }
            return "";
        }

        static List<List<string>> Cells(Graph g, bool raw, CultureInfo culture)
        {
            List<List<string>> rows = new List<List<string>>();
            string lang = GraphWords.Detect(g, Tongue);
            GraphNumbers num = GraphTable.Numbers(g, Tongue);
            Func<double, string> say = delegate(double v) { return double.IsNaN(v) ? "" : raw ? v.ToString("R", culture) : num.Full(v); };
            List<string> head = new List<string>();
            if (g.Xy)
            {
                bool named = g.Series.Count > 1, points = g.Series.Exists(delegate(GraphSeries s) { return s.Points != null; });
                if (named) head.Add("");
                if (points) head.Add("");
                head.Add(g.XName.Length > 0 ? g.XName : "x");
                head.Add(g.YName.Length > 0 ? g.YName : "y");
                rows.Add(head);
                GraphNumbers xn = new GraphNumbers(lang, g.XUnit, "", -1, g.Series[0].X);
                foreach (GraphSeries s in g.Series)
                    for (int i = 0; i < Math.Min(s.X.Length, s.Y.Length); i++)
                    {
                        if (!raw && rows.Count > 200) return rows;
                        List<string> r = new List<string>();
                        if (named) r.Add(s.Name);
                        if (points) r.Add(s.Points != null && i < s.Points.Length ? s.Points[i] ?? "" : "");
                        r.Add(double.IsNaN(s.X[i]) ? "" : raw ? s.X[i].ToString("R", culture) : xn.Full(s.X[i]));
                        r.Add(say(s.Y[i]));
                        rows.Add(r);
                    }
                return rows;
            }
            if (g.Kind == "histogram" || g.Kind == "box")
            {
                foreach (GraphSeries s in g.Series) head.Add(s.Name);
                rows.Add(head);
                for (int i = 0; i < g.Count && (raw || i < 200); i++) { List<string> r = new List<string>(); foreach (GraphSeries s in g.Series) r.Add(say(s.At(i))); rows.Add(r); }
                return rows;
            }
            Graph o = g.Copy();
            o.Language = lang;
            o.Order();
            head.Add("");
            foreach (GraphSeries s in o.Series) head.Add(s.Name.Length > 0 ? s.Name : o.Series.Count == 1 && o.YName.Length > 0 ? o.YName : "");
            rows.Add(head);
            for (int i = 0; i < o.Labels.Count; i++)
            {
                List<string> r = new List<string> { o.Labels[i] };
                foreach (GraphSeries s in o.Series) r.Add(say(s.At(i)));
                rows.Add(r);
            }
            return rows;
        }

        static MdBlock Block(Graph g)
        {
            List<List<string>> rows = Cells(g, false, CultureInfo.InvariantCulture);
            MdBlock b = new MdBlock { Kind = MdKind.Table, Rows = rows.ConvertAll(delegate(List<string> r) { return r.ConvertAll(Plain); }), Align = new List<char>() };
            int words = g.Xy ? rows[0].Count - 2 : g.Kind == "histogram" || g.Kind == "box" ? 0 : 1;
            for (int i = 0; i < rows[0].Count; i++) b.Align.Add(i < words ? 'l' : 'r');
            return b;
        }

        static string Plain(string s) { return Regex.Replace(s ?? "", @"([\\`*_\[\]<>$~|])", "\\$1"); }

        static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        public static string Tsv(Graph g, CultureInfo culture)
        {
            StringBuilder sb = new StringBuilder();
            foreach (List<string> r in Cells(g, true, culture)) sb.Append(string.Join("\t", r.ConvertAll(Clean).ToArray())).Append("\r\n");
            return sb.ToString();
        }

        public static string Html(Graph g, CultureInfo culture)
        {
            StringBuilder sb = new StringBuilder("<table>");
            if (g.Title.Length > 0) sb.Append("<caption>").Append(System.Net.WebUtility.HtmlEncode(g.Title)).Append("</caption>");
            bool first = true;
            foreach (List<string> r in Cells(g, true, culture))
            {
                sb.Append("<tr>");
                foreach (string c in r) sb.Append(first ? "<th>" : "<td>").Append(System.Net.WebUtility.HtmlEncode(c)).Append(first ? "</th>" : "</td>");
                sb.Append("</tr>");
                first = false;
            }
            return sb.Append("</table>").ToString();
        }

        public static Bitmap Picture(Graph g, Theme th)
        {
            Graph c = g.Copy();
            c.Dark = false;
            if (c.Accent.Length == 0) c.Accent = ColorTranslator.ToHtml(GraphColors.Strong(th.Accent, Color.White, 3));
            return GraphPaint.Picture(c, 1000, 0, 2, Tongue, null);
        }
    }
}
