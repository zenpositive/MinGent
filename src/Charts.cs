using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace MinGent
{
    class ChartSeries
    {
        public string Name = "";
        public double[] Values = new double[0];
        public Color Color = Color.Empty;
    }

    class ChartSpec
    {
        public bool Line;
        public string Title = "";
        public List<string> Labels = new List<string>();
        public List<ChartSeries> Series = new List<ChartSeries>();
        public int Points;
    }

    static class Charts
    {
        public const string Lang = "chart";
        public const int MostSeries = 8, MostBars = 40, MostPoints = 200;
        static readonly Color[] Light = { Color.FromArgb(0x4C, 0x78, 0xA8), Color.FromArgb(0x59, 0xA1, 0x4F), Color.FromArgb(0xB0, 0x7A, 0xA1), Color.FromArgb(0xE1, 0x57, 0x59), Color.FromArgb(0x79, 0x70, 0x6E), Color.FromArgb(0x2E, 0x91, 0x93), Color.FromArgb(0x9C, 0x75, 0x5F) };
        static readonly Color[] Dark = { Color.FromArgb(0x7B, 0xA7, 0xD7), Color.FromArgb(0x86, 0xC9, 0x7B), Color.FromArgb(0xD4, 0xA6, 0xC8), Color.FromArgb(0xF2, 0x8E, 0x8E), Color.FromArgb(0xB5, 0xAD, 0xAA), Color.FromArgb(0x6C, 0xC5, 0xC6), Color.FromArgb(0xC9, 0xA4, 0x8E) };

        static Color[] order;
        static Color orderAccent;
        static bool orderDark;

        public static Color Shade(Theme th, int slot)
        {
            Color[] o = order;
            if (o == null || orderAccent != th.Accent || orderDark != th.Dark)
            {
                o = Workspace.ChartColors.Order(th.Accent, th.Dark ? Dark : Light, null);
                orderAccent = th.Accent;
                orderDark = th.Dark;
                order = o;
            }
            return o[((slot % o.Length) + o.Length) % o.Length];
        }

        static int[] Slots(ChartSpec c)
        {
            int[] slots = new int[c.Series.Count];
            int k = 0;
            for (int i = 0; i < slots.Length; i++) slots[i] = c.Series[i].Color.IsEmpty ? k++ : 0;
            return slots;
        }

        public static ChartSpec Parse(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > 60000) return null;
            Dictionary<string, object> d;
            try { d = Json.Parse(json.Trim()) as Dictionary<string, object>; } catch { return null; }
            if (d == null) return null;
            string type = (Json.Str(d, "type") ?? "bar").Trim().ToLowerInvariant();
            ChartSpec c = new ChartSpec();
            if (type == "line" || type == "area") c.Line = true;
            else if (type != "bar" && type != "column") return null;
            c.Title = OneLine(Json.Str(d, "title"), 120);
            List<object> series = Json.List(d, "series");
            if (series != null)
            {
                foreach (object o in series)
                {
                    Dictionary<string, object> sd = o as Dictionary<string, object>;
                    if (sd == null) return null;
                    ChartSeries s = new ChartSeries();
                    s.Name = OneLine(Json.Str(sd, "name"), 40);
                    s.Color = Workspace.ChartColors.Parse(Json.Str(sd, "color") ?? Json.Str(sd, "colour"));
                    s.Values = Numbers(Json.List(sd, "values") ?? Json.List(sd, "data"));
                    if (s.Values == null) return null;
                    c.Series.Add(s);
                }
            }
            else
            {
                ChartSeries s = new ChartSeries();
                s.Values = Numbers(Json.List(d, "values") ?? Json.List(d, "data"));
                if (s.Values == null) return null;
                c.Series.Add(s);
            }
            if (c.Series.Count == 0 || c.Series.Count > MostSeries) return null;
            foreach (ChartSeries s in c.Series) c.Points = Math.Max(c.Points, s.Values.Length);
            if (c.Points == 0 || c.Points > (c.Line ? MostPoints : MostBars)) return null;
            if (c.Line && c.Points < 2) c.Line = false;
            List<object> labels = Json.List(d, "labels") ?? Json.List(d, "x");
            for (int i = 0; i < c.Points; i++)
            {
                object l = labels != null && i < labels.Count ? labels[i] : null;
                string text = l is string ? (string)l : l == null ? (labels == null ? (i + 1).ToString(CultureInfo.InvariantCulture) : "") : Convert.ToString(l, CultureInfo.InvariantCulture);
                c.Labels.Add(OneLine(text, 24));
            }
            return c;
        }

        static double[] Numbers(List<object> list)
        {
            if (list == null || list.Count == 0) return null;
            double[] v = new double[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                object o = list[i];
                double n;
                if (o == null) n = double.NaN;
                else if (o is string) { if (!double.TryParse(((string)o).Trim().Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) return null; }
                else if (o is bool || o is Dictionary<string, object> || o is List<object>) return null;
                else { try { n = Convert.ToDouble(o, CultureInfo.InvariantCulture); } catch { return null; } }
                if (double.IsInfinity(n)) return null;
                v[i] = n;
            }
            foreach (double n in v) if (!double.IsNaN(n)) return v;
            return null;
        }

        static string OneLine(string text, int most)
        {
            if (string.IsNullOrEmpty(text)) return "";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (char ch in text) sb.Append(char.IsControl(ch) ? ' ' : ch);
            string s = sb.ToString().Trim();
            return s.Length > most ? s.Substring(0, most - 3).TrimEnd() + "..." : s;
        }

        public static double Step(double span, int parts)
        {
            if (span <= 0 || double.IsNaN(span)) return 1;
            double raw = span / Math.Max(1, parts);
            double mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            double lead = raw / mag;
            return (lead <= 1 ? 1 : lead <= 2 ? 2 : lead <= 2.5 ? 2.5 : lead <= 5 ? 5 : 10) * mag;
        }

        public static void Range(ChartSpec c, out double lo, out double hi, out double step)
        {
            double min = double.MaxValue, max = double.MinValue;
            foreach (ChartSeries s in c.Series)
                foreach (double v in s.Values)
                {
                    if (double.IsNaN(v)) continue;
                    min = Math.Min(min, v);
                    max = Math.Max(max, v);
                }
            if (!c.Line || (min >= 0 && min <= (max - min) * 2)) min = Math.Min(min, 0);
            if (!c.Line) max = Math.Max(max, 0);
            if (max == min) { max = min + (min == 0 ? 1 : Math.Abs(min) * 0.5); if (!c.Line || min > 0) min = Math.Min(min, 0); }
            step = Step(max - min, 4);
            lo = Math.Floor(min / step + 1e-9) * step;
            hi = Math.Ceiling(max / step - 1e-9) * step;
            if (hi <= lo) hi = lo + step;
        }

        public static string Num(double v, double step) { return Num(v, step, v); }

        public static string Num(double v, double step, double top)
        {
            double a = Math.Abs(top);
            double unit = a >= 1e12 ? 1e12 : a >= 1e9 ? 1e9 : a >= 1e6 ? 1e6 : a >= 1e4 ? 1e3 : 1;
            if (unit > 1) return v == 0 ? "0" : Plain(v / unit, step / unit) + (unit == 1e12 ? "T" : unit == 1e9 ? "B" : unit == 1e6 ? "M" : "K");
            return Plain(v, step);
        }

        static string Plain(double v, double step)
        {
            int places = step >= 1 ? (Math.Abs(step - Math.Round(step)) > 1e-6 ? 1 : 0) : Math.Min(6, (int)Math.Ceiling(-Math.Log10(step) - 1e-9));
            if (step >= 1 && places == 1) return v.ToString("0.#", CultureInfo.InvariantCulture);
            if (step > 0 && step < 1 && Math.Abs(step * Math.Pow(10, places) - Math.Round(step * Math.Pow(10, places))) > 1e-6) places = Math.Min(6, places + 1);
            return v.ToString(places == 0 ? "0" : "0." + new string('0', places), CultureInfo.InvariantCulture);
        }

        static DrawOp Text(MdLayout L, string text, Font font, int role, int x, int y, int w, int h)
        {
            DrawOp t = new DrawOp();
            t.Kind = DrawOp.KText;
            t.Text = text;
            t.Font = font;
            t.Role = role;
            t.NoSelect = true;
            t.R = new Rectangle(x, y, w, h);
            L.Ops.Add(t);
            return t;
        }

        static DrawOp Mark(MdLayout L, int kind, int series, int x, int y, int w, int h, int role)
        {
            DrawOp m = new DrawOp();
            m.Kind = kind;
            m.Tag = series;
            m.Role = role;
            m.R = new Rectangle(x, y, w, h);
            L.Ops.Add(m);
            return m;
        }

        static void Mark(MdLayout L, int kind, ChartSpec c, int[] slots, int si, int x, int y, int w, int h, int role)
        {
            Mark(L, kind, slots[si], x, y, w, h, role).Fill = c.Series[si].Color;
        }

        static string Fit(Graphics g, ChatFonts f, string text, Font font, int room)
        {
            if (f.Width(g, text, font) <= room) return text;
            for (int n = text.Length - 1; n > 1; n--)
            {
                string cut = text.Substring(0, n).TrimEnd() + "...";
                if (f.Width(g, cut, font) <= room) return cut;
            }
            return "";
        }

        public const string Unfinished = "Chart, not finished yet";

        public const int ImageTag = 1 << 20, DataTag = 2 << 20;

        public static int BlockOf(int tag) { return tag & (ImageTag - 1); }

        public static int CopyKind(int tag) { return tag >= DataTag ? 2 : tag >= ImageTag ? 1 : 0; }

        static DrawOp Frame(Graphics g, string source, int width, int y, ChatFonts f, MdLayout L, out int copyWidth)
        {
            return Frame(g, source, width, y, f, L, false, out copyWidth);
        }

        static DrawOp Frame(Graphics g, string source, int width, int y, ChatFonts f, MdLayout L, bool chart, out int copyWidth)
        {
            int idx = L.CodeBlocks.Count;
            L.CodeBlocks.Add(source);
            DrawOp bg = new DrawOp();
            bg.Kind = DrawOp.KCodeBlock;
            bg.Tag = idx;
            L.Ops.Add(bg);
            if (!chart)
            {
                DrawOp copy = new DrawOp();
                copy.Kind = DrawOp.KCopy;
                copy.Tag = idx;
                copyWidth = Math.Max(f.Width(g, f.CopyWord, f.Small), f.Width(g, f.CopiedWord, f.Small)) + UI.S(26);
                copy.R = new Rectangle(width - copyWidth - UI.S(4), y + UI.S(2), copyWidth, f.SmallLineH + UI.S(4));
                L.Ops.Add(copy);
                return bg;
            }
            int copied = f.Width(g, "Copied", f.Small);
            string[] labels = { "Copy image", "Copy data" };
            int full = 0;
            foreach (string s in labels) full += Math.Max(copied, f.Width(g, s, f.Small)) + UI.S(26);
            if (width - full < UI.S(180)) labels = new string[] { "Image", "Data" };
            int x = width - UI.S(4);
            copyWidth = UI.S(4);
            for (int i = labels.Length - 1; i >= 0; i--)
            {
                int w = Math.Max(copied, f.Width(g, labels[i], f.Small)) + UI.S(26);
                x -= w;
                DrawOp b = new DrawOp();
                b.Kind = DrawOp.KCopy;
                b.Tag = (i == 0 ? ImageTag : DataTag) + idx;
                b.Text = labels[i];
                b.R = new Rectangle(x, y + UI.S(2), w, f.SmallLineH + UI.S(4));
                L.Ops.Add(b);
                copyWidth += w;
            }
            return bg;
        }

        public static string Tsv(ChartSpec c, CultureInfo culture)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int si = 0; si < c.Series.Count; si++) sb.Append('\t').Append(Clean(SeriesName(c, si)));
            sb.Append("\r\n");
            for (int i = 0; i < c.Points; i++)
            {
                sb.Append(Clean(i < c.Labels.Count ? c.Labels[i] : ""));
                foreach (ChartSeries s in c.Series) sb.Append('\t').Append(i < s.Values.Length && !double.IsNaN(s.Values[i]) ? s.Values[i].ToString("R", culture) : "");
                sb.Append("\r\n");
            }
            return sb.ToString();
        }

        public static string Html(ChartSpec c, CultureInfo culture)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder("<table>");
            if (c.Title.Length > 0) sb.Append("<caption>").Append(System.Net.WebUtility.HtmlEncode(c.Title)).Append("</caption>");
            sb.Append("<tr><th></th>");
            for (int si = 0; si < c.Series.Count; si++) sb.Append("<th>").Append(System.Net.WebUtility.HtmlEncode(SeriesName(c, si))).Append("</th>");
            sb.Append("</tr>");
            for (int i = 0; i < c.Points; i++)
            {
                sb.Append("<tr><td>").Append(System.Net.WebUtility.HtmlEncode(i < c.Labels.Count ? c.Labels[i] : "")).Append("</td>");
                foreach (ChartSeries s in c.Series) sb.Append("<td>").Append(i < s.Values.Length && !double.IsNaN(s.Values[i]) ? s.Values[i].ToString("R", culture) : "").Append("</td>");
                sb.Append("</tr>");
            }
            return sb.Append("</table>").ToString();
        }

        static string SeriesName(ChartSpec c, int si)
        {
            string n = c.Series[si].Name;
            return n.Length > 0 ? n : c.Series.Count == 1 && c.Title.Length > 0 ? c.Title : "Series " + (si + 1).ToString(CultureInfo.InvariantCulture);
        }

        static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        public static Bitmap Picture(ChartSpec c, string source, int width, ChatFonts f, Theme th)
        {
            MdLayout L = new MdLayout();
            int h;
            using (Bitmap probe = new Bitmap(1, 1))
            using (Graphics pg = Graphics.FromImage(probe)) h = Layout(pg, c, source, width, 0, f, L);
            L.Ops.RemoveAll(delegate (DrawOp op) { return op.Kind == DrawOp.KCopy; });
            L.Height = h;
            Bitmap bm = new Bitmap(Math.Max(1, width), Math.Max(1, h));
            using (Graphics g = Graphics.FromImage(bm))
            {
                g.Clear(th.Back);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                MdRenderer.Paint(g, L, 0, 0, new Rectangle(0, 0, bm.Width, bm.Height), th, false, null, -1, -1, f);
            }
            return bm;
        }

        public static int Pending(Graphics g, string source, int width, int y, ChatFonts f, MdLayout L)
        {
            int cw, top = y;
            DrawOp bg = Frame(g, source, width, y, f, L, out cw);
            y += UI.S(8);
            Text(L, Unfinished, f.SmallBold, DrawOp.RDim, UI.S(12), y, width - UI.S(24) - cw, f.SmallLineH);
            y += f.SmallLineH + UI.S(10);
            bg.R = new Rectangle(0, top, width, y - top);
            return y;
        }

        public static int Layout(Graphics g, ChartSpec c, string source, int width, int y, ChatFonts f, MdLayout L)
        {
            int cw, pad = UI.S(12), top = y;
            DrawOp bg = Frame(g, source, width, y, f, L, true, out cw);
            y += UI.S(8);
            string title = Fit(g, f, c.Title.Length > 0 ? c.Title : "Chart", f.SmallBold, width - pad * 2 - cw);
            Text(L, title, f.SmallBold, c.Title.Length > 0 ? DrawOp.RFore : DrawOp.RDim, pad, y, width - pad * 2 - cw, f.SmallLineH);
            y += f.SmallLineH + UI.S(10);

            double lo, hi, step;
            Range(c, out lo, out hi, out step);
            List<double> ticks = new List<double>();
            for (double t = lo; t <= hi + step * 0.001 && ticks.Count < 12; t += step) ticks.Add(Math.Abs(t) < step * 1e-9 ? 0 : t);
            int labelW = 0;
            double scale = Math.Max(Math.Abs(lo), Math.Abs(hi));
            foreach (double t in ticks) labelW = Math.Max(labelW, f.Width(g, Num(t, step, scale), f.Small));
            int left = pad + labelW + UI.S(8), plotW = Math.Max(UI.S(40), width - left - pad), plotH = UI.S(170), plotTop = y + f.SmallLineH / 2;
            foreach (double t in ticks)
            {
                int ty = plotTop + (int)Math.Round((hi - t) / (hi - lo) * plotH);
                Mark(L, t == 0 ? DrawOp.KTableBorder : DrawOp.KLine, t == 0 ? 1 : 0, left, ty, plotW, 1, 0);
                string label = Num(t, step, scale);
                Text(L, label, f.Small, DrawOp.RDim, left - UI.S(8) - f.Width(g, label, f.Small), ty - f.SmallLineH / 2, labelW, f.SmallLineH);
            }
            int[] slots = Slots(c);
            double floor = Math.Max(lo, Math.Min(hi, 0));
            int zeroY = plotTop + (int)Math.Round((hi - floor) / (hi - lo) * plotH);
            double slot = (double)plotW / c.Points;
            if (c.Line)
            {
                for (int si = 0; si < c.Series.Count; si++)
                {
                    double[] v = c.Series[si].Values;
                    int px = 0, py = 0;
                    bool have = false;
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (double.IsNaN(v[i])) { have = false; continue; }
                        int x = left + (int)Math.Round(slot * i + slot / 2);
                        int vy = plotTop + (int)Math.Round((hi - v[i]) / (hi - lo) * plotH);
                        if (have) Mark(L, DrawOp.KSeg, c, slots, si, px, Math.Min(py, vy), x - px, Math.Abs(vy - py), vy < py ? 1 : 0);
                        if (c.Points <= 31) Mark(L, DrawOp.KDot, c, slots, si, x - UI.S(3), vy - UI.S(3), UI.S(6), UI.S(6), 0);
                        px = x;
                        py = vy;
                        have = true;
                    }
                }
            }
            else
            {
                double group = slot * (c.Points > 20 ? 0.86 : 0.72);
                double bar = Math.Max(1, group / c.Series.Count);
                for (int si = 0; si < c.Series.Count; si++)
                {
                    double[] v = c.Series[si].Values;
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (double.IsNaN(v[i])) continue;
                        int x0 = left + (int)Math.Round(slot * i + (slot - group) / 2 + bar * si);
                        int x1 = left + (int)Math.Round(slot * i + (slot - group) / 2 + bar * (si + 1));
                        int vy = plotTop + (int)Math.Round((hi - v[i]) / (hi - lo) * plotH);
                        int gapW = c.Series.Count > 1 && x1 - x0 > UI.S(4) ? 1 : 0;
                        Mark(L, DrawOp.KBar, c, slots, si, x0, Math.Min(vy, zeroY), Math.Max(1, x1 - x0 - gapW), Math.Max(1, Math.Abs(zeroY - vy)), 0);
                    }
                }
            }
            y = plotTop + plotH + UI.S(6);
            int widest = 0;
            foreach (string l in c.Labels) widest = Math.Max(widest, f.Width(g, l, f.Small));
            int every = Math.Max(1, (int)Math.Ceiling((widest + UI.S(10)) / slot));
            bool any = false;
            for (int i = 0; i < c.Points; i += every)
            {
                string l = c.Labels[i];
                if (l.Length == 0) continue;
                int w = f.Width(g, l, f.Small);
                int x = left + (int)Math.Round(slot * i + slot / 2) - w / 2;
                x = Math.Max(left - UI.S(4), Math.Min(width - pad - w, x));
                Text(L, l, f.Small, DrawOp.RDim, x, y, w, f.SmallLineH);
                any = true;
            }
            if (any) y += f.SmallLineH;
            bool legend = c.Series.Count > 1;
            foreach (ChartSeries s in c.Series) if (s.Name.Length > 0) legend = true;
            if (legend)
            {
                y += UI.S(8);
                int x = left, sw = UI.S(10);
                for (int si = 0; si < c.Series.Count; si++)
                {
                    string name = c.Series[si].Name.Length > 0 ? c.Series[si].Name : "Series " + (si + 1).ToString(CultureInfo.InvariantCulture);
                    name = Fit(g, f, name, f.Small, Math.Max(UI.S(40), width - left - pad - sw - UI.S(6)));
                    int w = sw + UI.S(6) + f.Width(g, name, f.Small);
                    if (x > left && x + w > width - pad) { x = left; y += f.SmallLineH + UI.S(4); }
                    Mark(L, DrawOp.KBar, c, slots, si, x, y + (f.SmallLineH - sw) / 2, sw, sw, 1);
                    Text(L, name, f.Small, DrawOp.RFore, x + sw + UI.S(6), y, w - sw - UI.S(6), f.SmallLineH);
                    x += w + UI.S(16);
                }
                y += f.SmallLineH;
            }
            y += UI.S(12);
            bg.R = new Rectangle(0, top, width, y - top);
            return y;
        }
    }
}
