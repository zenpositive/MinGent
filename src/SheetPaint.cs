using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Text;

namespace MinGent
{
    sealed class SheetFonts : IDisposable
    {
        readonly double scale;
        readonly Dictionary<string, Font> all = new Dictionary<string, Font>();
        static readonly Dictionary<string, string> real = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly StringFormat Set, Cut;

        public SheetFonts(double scale)
        {
            this.scale = scale;
            Set = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip };
            Cut = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces, Trimming = StringTrimming.None };
        }

        public static string Real(string name)
        {
            lock (real)
            {
                string r;
                if (real.TryGetValue(name, out r)) return r;
                foreach (string n in new[] { name, name.StartsWith("Aptos", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Carlito", StringComparison.OrdinalIgnoreCase) ? "Calibri" : name.IndexOf("Mono", StringComparison.OrdinalIgnoreCase) >= 0 ? "Consolas" : "Segoe UI", "Calibri", "Segoe UI" })
                    try { using (FontFamily f = new FontFamily(n)) { r = n; break; } } catch (ArgumentException) { }
                return real[name] = r ?? "Arial";
            }
        }

        public Font Of(SheetFace f, bool bold, bool italic)
        {
            string key = f.Name + "|" + f.Size.ToString("R", CultureInfo.InvariantCulture) + "|" + bold + italic + f.Underline + f.Strike;
            Font r;
            if (all.TryGetValue(key, out r)) return r;
            FontStyle s = (bold ? FontStyle.Bold : 0) | (italic ? FontStyle.Italic : 0) | (f.Underline ? FontStyle.Underline : 0) | (f.Strike ? FontStyle.Strikeout : 0);
            float px = (float)Math.Max(1, f.Size * 96 / 72 * scale);
            string name = Real(f.Name);
            try { r = new Font(name, px, s, GraphicsUnit.Pixel); } catch (ArgumentException) { r = new Font(name, px, FontStyle.Regular, GraphicsUnit.Pixel); }
            return all[key] = r;
        }

        public float Width(Graphics g, string s, Font f) { return s.Length == 0 ? 0 : g.MeasureString(s, f, int.MaxValue, Set).Width; }

        public List<string> Lines(Graphics g, string text, SheetFace face, float width) { return Lines(g, text, Of(face, face.Bold, face.Italic), width); }

        public List<string> Lines(Graphics g, string text, Font f, float width)
        {
            List<string> l = new List<string>();
            foreach (string part in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (Width(g, part, f) <= width) { l.Add(part); continue; }
                string now = "";
                foreach (string word in part.Split(' '))
                {
                    string next = now.Length == 0 ? word : now + " " + word;
                    if (Width(g, next, f) <= width) { now = next; continue; }
                    if (now.Length > 0) l.Add(now);
                    now = word;
                    while (now.Length > 1 && Width(g, now, f) > width)
                    {
                        int n = now.Length - 1;
                        while (n > 1 && Width(g, now.Substring(0, n), f) > width) n--;
                        l.Add(now.Substring(0, n));
                        now = now.Substring(n);
                    }
                    if (l.Count > 400) return l;
                }
                l.Add(now);
            }
            return l;
        }

        public void Dispose() { foreach (Font f in all.Values) f.Dispose(); all.Clear(); Set.Dispose(); Cut.Dispose(); }
    }

    sealed class SheetPaint : IDisposable
    {
        public readonly SheetLook Look;
        public readonly SheetPage Page;
        public readonly double Scale;
        readonly SheetFonts fonts;
        readonly Dictionary<SheetThing, Bitmap> drawn = new Dictionary<SheetThing, Bitmap>();
        public CultureInfo Culture = CultureInfo.CurrentCulture;
        public Color Paper = Color.White, Lines = Color.FromArgb(0xE1, 0xE4, 0xE8), HeadBack = Color.FromArgb(0xF5, 0xF6, 0xF8), HeadInk = Color.FromArgb(0x57, 0x60, 0x6A), HeadLine = Color.FromArgb(0xD4, 0xD8, 0xDE), Accent = Color.FromArgb(0x16, 0xA3, 0x4A);
        public string HeadFont = "Segoe UI";
        public TextRenderingHint Hint = TextRenderingHint.ClearTypeGridFit;

        public SheetPaint(SheetLook look, SheetPage page, double scale) { Look = look; Page = page; Scale = scale; fonts = new SheetFonts(scale); }

        public void Dispose() { fonts.Dispose(); foreach (Bitmap b in drawn.Values) b.Dispose(); drawn.Clear(); }

        public int HeadH { get { return (int)Math.Round(22 * Scale); } }
        public int HeadW { get { return (int)Math.Round((Math.Max(3, Page.Rows.ToString(CultureInfo.InvariantCulture).Length) * 7 + 14) * Scale); } }

        sealed class Dress
        {
            public Color Fill, Ink = Color.Empty, Bar = Color.Empty;
            public bool Bold, Italic, Alone;
            public string Format;
            public double Part = double.NaN;
            public int Icon = -1, Icons;
            public string Set;
            public SheetEdge Left, Right, Top, Bottom;
        }

        static bool In(List<SheetJoin> l, int c, int r) { foreach (SheetJoin j in l) if (c >= j.C1 && c <= j.C2 && r >= j.R1 && r <= j.R2) return true; return false; }

        void Ready(SheetRule x)
        {
            if (x.Values != null) return;
            x.Values = new List<double>();
            x.Seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (SheetJoin j in x.At)
                for (int r = j.R1; r <= Math.Min(j.R2, Page.Cells.Rows); r++)
                    for (int c = j.C1; c <= Math.Min(j.C2, Page.Cells.Cols); c++)
                    {
                        SheetCell s = Page.Cells.At(c, r);
                        if (s == null || s.Value == null) continue;
                        if (s.Value is double) x.Values.Add((double)s.Value);
                        string t = Convert.ToString(s.Value, CultureInfo.InvariantCulture);
                        int n;
                        x.Seen.TryGetValue(t, out n);
                        x.Seen[t] = n + 1;
                    }
            x.Values.Sort();
            if (x.Marks.Count > 0) { x.Low = Mark(x, 0, true); x.High = Mark(x, x.Marks.Count - 1, false); if (x.Marks.Count > 2) x.Mid = Mark(x, 1, false); }
        }

        double Mark(SheetRule x, int i, bool low)
        {
            string kind = x.Marks[i][0], val = x.Marks[i][1];
            List<double> v = x.Values;
            if (v.Count == 0) return double.NaN;
            double min = v[0], max = v[v.Count - 1], d = 0;
            if (kind == "min" || kind == "autoMin") return kind == "autoMin" ? Math.Min(0, min) : min;
            if (kind == "max" || kind == "autoMax") return kind == "autoMax" ? Math.Max(0, max) : max;
            if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
            {
                object o = null;
                try { o = Look.Book.Calc.Try(Page.Cells, x.At[0].C1, x.At[0].R1, SheetParser.Parse(val ?? "", x.At[0].C1, x.At[0].R1)); } catch (FormulaException) { }
                if (!(o is double)) return low ? min : max;
                d = (double)o;
            }
            if (kind == "percent") return min + (max - min) * d / 100;
            if (kind == "percentile") { double at = (v.Count - 1) * d / 100; int k = (int)Math.Floor(at); return k + 1 < v.Count ? v[k] + (v[k + 1] - v[k]) * (at - k) : v[k]; }
            return d;
        }

        bool Holds(SheetRule x, int col, int row, object v)
        {
            Ready(x);
            Func<int, object> f = delegate(int i) { return i < x.Formulas.Count && x.Formulas[i] != null ? Look.Book.Calc.Try(Page.Cells, col, row, x.Formulas[i]) : null; };
            string t = v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
            switch (x.Type)
            {
                case "cellIs":
                    {
                        if (v is XlError || v == null && x.Op != "equal" && x.Op != "notEqual") return false;
                        object a = f(0);
                        if (a is XlError || a == null && x.Formulas.Count > 0 && x.Formulas[0] == null) return false;
                        int o = SheetCalc.Order(v ?? 0.0, a ?? 0.0);
                        switch (x.Op)
                        {
                            case "greaterThan": return o > 0;
                            case "lessThan": return o < 0;
                            case "greaterThanOrEqual": return o >= 0;
                            case "lessThanOrEqual": return o <= 0;
                            case "equal": return o == 0;
                            case "notEqual": return o != 0;
                            case "between": case "notBetween": { object b = f(1); if (b is XlError || b == null) return false; int lo = o, hi = SheetCalc.Order(v ?? 0.0, b); if (SheetCalc.Order(a ?? 0.0, b) > 0) { int q = lo; lo = hi; hi = q; } return x.Op == "between" == (lo >= 0 && hi <= 0); }
                        }
                        return false;
                    }
                case "expression": { object a = f(0); return a is bool ? (bool)a : a is double && (double)a != 0; }
                case "containsText": return x.Text.Length > 0 && t.IndexOf(x.Text, StringComparison.OrdinalIgnoreCase) >= 0;
                case "notContainsText": return x.Text.Length > 0 && t.IndexOf(x.Text, StringComparison.OrdinalIgnoreCase) < 0;
                case "beginsWith": return x.Text.Length > 0 && t.StartsWith(x.Text, StringComparison.OrdinalIgnoreCase);
                case "endsWith": return x.Text.Length > 0 && t.EndsWith(x.Text, StringComparison.OrdinalIgnoreCase);
                case "containsBlanks": return t.Trim().Length == 0;
                case "notContainsBlanks": return t.Trim().Length > 0;
                case "containsErrors": return v is XlError;
                case "notContainsErrors": return !(v is XlError);
                case "duplicateValues": { int n; return v != null && x.Seen.TryGetValue(t, out n) && n > 1; }
                case "uniqueValues": { int n; return v != null && x.Seen.TryGetValue(t, out n) && n == 1; }
                case "top10":
                    {
                        if (!(v is double) || x.Values.Count == 0) return false;
                        int n = Math.Max(1, Math.Min(x.Values.Count, x.Percent ? (int)Math.Floor(x.Values.Count * x.Rank / 100.0) : x.Rank));
                        return x.Bottom ? (double)v <= x.Values[n - 1] : (double)v >= x.Values[x.Values.Count - n];
                    }
                case "aboveAverage":
                    {
                        if (!(v is double) || x.Values.Count == 0) return false;
                        double sum = 0;
                        foreach (double d in x.Values) sum += d;
                        double mean = sum / x.Values.Count;
                        return x.Above ? (double)v > mean || x.Equal && (double)v == mean : (double)v < mean || x.Equal && (double)v == mean;
                    }
            }
            return false;
        }

        Dress Of(int col, int row, SheetCell c, SheetStyle s)
        {
            Dress d = new Dress { Fill = s.Fill, Ink = s.Face.Color, Bold = s.Face.Bold, Italic = s.Face.Italic, Format = s.Format, Left = s.Left, Right = s.Right, Top = s.Top, Bottom = s.Bottom };
            foreach (SheetTable t in Page.Tables)
            {
                if (col < t.C1 || col > t.C2 || row < t.R1 || row > t.R2) continue;
                string style;
                if (!Page.Looks.TryGetValue(t, out style) || style.Length == 0) continue;
                int n = 0;
                foreach (char ch in style) if (char.IsDigit(ch)) n = n * 10 + ch - '0';
                bool medium = style.IndexOf("Light", StringComparison.Ordinal) < 0, stripes = style.EndsWith("+", StringComparison.Ordinal);
                Color a = n == 0 || n % 7 == 1 ? Color.FromArgb(0x40, 0x40, 0x40) : Look.Accents[(n + 5) % 7 % 6];
                bool head = t.Head > 0 && row == t.R1, foot = t.Foot > 0 && row == t.R2;
                if (head)
                {
                    if (d.Fill.IsEmpty && medium) { d.Fill = a; if (d.Ink.IsEmpty || d.Ink.ToArgb() == Color.Black.ToArgb()) d.Ink = Color.White; }
                    if (!medium && d.Bottom == null) d.Bottom = new SheetEdge { Color = a };
                    d.Bold = true;
                }
                else if (foot) { d.Bold = true; if (d.Top == null) d.Top = new SheetEdge { Color = a }; }
                else if (stripes && d.Fill.IsEmpty && (row - t.R1 - t.Head) % 2 == 0) d.Fill = GraphColors.Mix(a, Color.White, .82);
            }
            object v = c == null ? null : c.Value;
            bool filled = false, inked = false;
            foreach (SheetRule x in Page.Rules)
            {
                if (!In(x.At, col, row)) continue;
                if (x.Type == "colorScale")
                {
                    if (!(v is double) || filled) continue;
                    Ready(x);
                    if (x.Colors.Count < 2 || double.IsNaN(x.Low)) continue;
                    double w = (double)v, lo = x.Low, hi = x.High;
                    if (x.Colors.Count > 2 && !double.IsNaN(x.Mid)) d.Fill = w <= x.Mid ? GraphColors.Mix(x.Colors[0], x.Colors[1], Share(w, lo, x.Mid)) : GraphColors.Mix(x.Colors[1], x.Colors[2], Share(w, x.Mid, hi));
                    else d.Fill = GraphColors.Mix(x.Colors[0], x.Colors[x.Colors.Count - 1], Share(w, lo, hi));
                    filled = true;
                    continue;
                }
                if (x.Type == "dataBar")
                {
                    if (!(v is double)) continue;
                    Ready(x);
                    if (double.IsNaN(x.Low)) continue;
                    d.Bar = x.Colors.Count > 0 ? x.Colors[0] : Color.SteelBlue;
                    d.Part = Share((double)v, x.Low, x.High);
                    d.Alone = x.Alone;
                    continue;
                }
                if (x.Type == "iconSet")
                {
                    if (!(v is double) || x.Marks.Count < 3) continue;
                    Ready(x);
                    int at = 0;
                    for (int i = 1; i < x.Marks.Count; i++) if ((double)v >= Mark(x, i, false)) at = i;
                    d.Icon = x.Flip ? x.Marks.Count - 1 - at : at;
                    d.Icons = x.Marks.Count;
                    d.Set = x.Icons;
                    d.Alone = x.Alone;
                    continue;
                }
                if (!Holds(x, col, row, v)) continue;
                if (x.Extra >= 0 && x.Extra < Look.Extras.Count)
                {
                    SheetStyle e = Look.Extras[x.Extra];
                    if (!filled && !e.Fill.IsEmpty) { d.Fill = e.Fill; filled = true; }
                    if (!inked && e.HasFace) { if (!e.Face.Color.IsEmpty) d.Ink = e.Face.Color; d.Bold |= e.Face.Bold; d.Italic |= e.Face.Italic; inked = true; }
                    if (e.Format.Length > 0) d.Format = e.Format;
                    d.Left = e.Left ?? d.Left; d.Right = e.Right ?? d.Right; d.Top = e.Top ?? d.Top; d.Bottom = e.Bottom ?? d.Bottom;
                }
                if (x.Stop) break;
            }
            return d;
        }

        static double Share(double v, double a, double b) { return b <= a ? v >= b ? 1 : 0 : Math.Max(0, Math.Min(1, (v - a) / (b - a))); }

        SheetStyle StyleOf(int col, int row, SheetCell c)
        {
            if (c != null) return Look.Of(c.Style);
            int s;
            if (Page.RowStyles.TryGetValue(row, out s) || Page.ColStyles.TryGetValue(col, out s)) return Look.Of(s);
            return Look.Of(0);
        }

        static bool Empty(SheetCell c) { return c == null || c.Value == null || c.Value is string && ((string)c.Value).Length == 0; }

        public void Draw(Graphics g, Rectangle r, double sx, double sy, bool heads, SheetJoin sel)
        {
            GraphicsState st = g.Save();
            TextRenderingHint hint = g.TextRenderingHint;
            g.TextRenderingHint = Hint;
            g.SetClip(r, CombineMode.Intersect);
            int hw = heads ? HeadW : 0, hh = heads ? HeadH : 0;
            float ox = r.X + hw, oy = r.Y + hh, fw = (float)(Page.X[Page.FixCols] * Scale), fh = (float)(Page.Y[Page.FixRows] * Scale);
            using (SolidBrush b = new SolidBrush(Paper)) g.FillRectangle(b, r);
            double left = Page.X[Page.FixCols] + sx, top = Page.Y[Page.FixRows] + sy;
            RectangleF body = new RectangleF(ox + fw, oy + fh, Math.Max(0, r.Right - ox - fw), Math.Max(0, r.Bottom - oy - fh));
            Pane(g, body, left, top, sel);
            if (Page.FixRows > 0) Pane(g, new RectangleF(ox + fw, oy, body.Width, Math.Min(fh, r.Bottom - oy)), left, 0, sel);
            if (Page.FixCols > 0) Pane(g, new RectangleF(ox, oy + fh, Math.Min(fw, r.Right - ox), body.Height), 0, top, sel);
            if (Page.FixCols > 0 && Page.FixRows > 0) Pane(g, new RectangleF(ox, oy, Math.Min(fw, r.Right - ox), Math.Min(fh, r.Bottom - oy)), 0, 0, sel);
            using (Pen p = new Pen(Color.FromArgb(0x9A, 0xA2, 0xAC)))
            {
                if (Page.FixCols > 0 && fw < r.Right - ox) g.DrawLine(p, ox + fw - 1, r.Y, ox + fw - 1, r.Bottom);
                if (Page.FixRows > 0 && fh < r.Bottom - oy) g.DrawLine(p, r.X, oy + fh - 1, r.Right, oy + fh - 1);
            }
            if (heads) Heads(g, r, ox, oy, fw, fh, left, top, sel);
            g.TextRenderingHint = hint;
            g.Restore(st);
        }

        void Heads(Graphics g, Rectangle r, float ox, float oy, float fw, float fh, double left, double top, SheetJoin sel)
        {
            using (SolidBrush back = new SolidBrush(HeadBack), ink = new SolidBrush(HeadInk), on = new SolidBrush(GraphColors.Mix(HeadBack, Accent, .16)), strong = new SolidBrush(GraphColors.Mix(HeadInk, GraphColors.Strong(Accent, HeadBack, 4.5), .8)))
            using (Pen line = new Pen(HeadLine))
            using (Font f = new Font(SheetFonts.Real(HeadFont), (float)(12 * Scale), FontStyle.Regular, GraphicsUnit.Pixel))
            using (StringFormat mid = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.FillRectangle(back, r.X, r.Y, r.Width, oy - r.Y);
                g.FillRectangle(back, r.X, r.Y, ox - r.X, r.Height);
                for (int part = 0; part < 2; part++)
                {
                    int from = part == 0 ? 0 : Math.Max(Page.FixCols, Page.ColAt(left)), to = part == 0 ? Page.FixCols : Page.Cols;
                    GraphicsState st = g.Save();
                    g.SetClip(part == 0 ? new RectangleF(ox, r.Y, fw, oy - r.Y) : new RectangleF(ox + fw, r.Y, Math.Max(0, r.Right - ox - fw), oy - r.Y), CombineMode.Intersect);
                    for (int c = from; c < to; c++)
                    {
                        float x = ox + (part == 0 ? 0 : fw) + (float)((Page.X[c] - (part == 0 ? 0 : left)) * Scale), w = (float)((Page.X[c + 1] - Page.X[c]) * Scale);
                        if (x > r.Right) break;
                        if (w <= 0) continue;
                        bool hot = sel != null && c >= sel.C1 && c <= sel.C2;
                        if (hot) g.FillRectangle(on, x, r.Y, w, oy - r.Y);
                        g.DrawLine(line, x + w - 1, r.Y + (float)(5 * Scale), x + w - 1, oy - (float)(5 * Scale));
                        g.DrawString(OfficeChart.Col(c), f, hot ? strong : ink, new RectangleF(x, r.Y, w, oy - r.Y), mid);
                    }
                    g.Restore(st);
                    from = part == 0 ? 1 : Math.Max(Page.FixRows + 1, Page.RowAt(top) + 1);
                    to = part == 0 ? Page.FixRows : Page.Rows;
                    st = g.Save();
                    g.SetClip(part == 0 ? new RectangleF(r.X, oy, ox - r.X, fh) : new RectangleF(r.X, oy + fh, ox - r.X, Math.Max(0, r.Bottom - oy - fh)), CombineMode.Intersect);
                    for (int i = from; i <= to; i++)
                    {
                        float y = oy + (part == 0 ? 0 : fh) + (float)((Page.Y[i - 1] - (part == 0 ? 0 : top)) * Scale), h = (float)((Page.Y[i] - Page.Y[i - 1]) * Scale);
                        if (y > r.Bottom) break;
                        if (h <= 0) continue;
                        bool hot = sel != null && i >= sel.R1 && i <= sel.R2;
                        if (hot) g.FillRectangle(on, r.X, y, ox - r.X, h);
                        g.DrawString(i.ToString(CultureInfo.InvariantCulture), f, hot ? strong : ink, new RectangleF(r.X, y, ox - r.X, h), mid);
                    }
                    g.Restore(st);
                }
                g.DrawLine(line, r.X, oy - 1, r.Right, oy - 1);
                g.DrawLine(line, ox - 1, r.Y, ox - 1, r.Bottom);
            }
        }

        static float Snap(double v) { return (float)Math.Round(v); }

        void Pane(Graphics g, RectangleF clip, double left, double top, SheetJoin sel)
        {
            if (clip.Width <= 0 || clip.Height <= 0) return;
            GraphicsState st = g.Save();
            g.SetClip(clip, CombineMode.Intersect);
            int c0 = Page.ColAt(left), c1 = Page.ColAt(left + clip.Width / Scale), r0 = Page.RowAt(top) + 1, r1 = Page.RowAt(top + clip.Height / Scale) + 1;
            Func<int, float> X = delegate(int c) { return clip.X + Snap((Page.X[c] - left) * Scale); }, Y = delegate(int r) { return clip.Y + Snap((Page.Y[r - 1] - top) * Scale); };
            using (Pen grid = new Pen(Lines))
                if (Page.Grid)
                {
                    float end = Math.Min(clip.Bottom, Y(Page.Rows + 1)), far = Math.Min(clip.Right, X(Page.Cols));
                    for (int c = c0; c <= c1; c++) if (Page.X[c + 1] > Page.X[c]) g.DrawLine(grid, X(c + 1) - 1, clip.Y, X(c + 1) - 1, end);
                    for (int r = r0; r <= r1; r++) if (Page.Y[r] > Page.Y[r - 1]) g.DrawLine(grid, clip.X, Y(r + 1) - 1, far, Y(r + 1) - 1);
                }
            Dictionary<long, Dress> dress = new Dictionary<long, Dress>(MinGent.Workspace.LongKeys.Mixed);
            HashSet<SheetJoin> done = new HashSet<SheetJoin>();
            List<KeyValuePair<RectangleF, KeyValuePair<long, long>>> cells = new List<KeyValuePair<RectangleF, KeyValuePair<long, long>>>();
            for (int r = r0; r <= r1; r++)
            {
                if (Page.Y[r] <= Page.Y[r - 1]) continue;
                for (int c = c0; c <= c1; c++)
                {
                    if (Page.X[c + 1] <= Page.X[c]) continue;
                    long key = SheetGrid.Key(c, r);
                    SheetJoin j;
                    RectangleF box;
                    int col = c, row = r;
                    if (Page.Joined.TryGetValue(key, out j))
                    {
                        if (!done.Add(j)) continue;
                        col = j.C1; row = j.R1;
                        key = SheetGrid.Key(col, row);
                        box = RectangleF.FromLTRB(X(Math.Min(j.C1, Page.Cols - 1)), Y(Math.Min(j.R1, Page.Rows)), X(Math.Min(j.C2 + 1, Page.Cols)), Y(Math.Min(j.R2 + 1, Page.Rows + 1)));
                    }
                    else box = RectangleF.FromLTRB(X(c), Y(r), X(c + 1), Y(r + 1));
                    SheetCell cell = Page.Cells.At(col, row);
                    Dress d = Of(col, row, cell, StyleOf(col, row, cell));
                    dress[key] = d;
                    Color fill = d.Fill.IsEmpty && j != null ? Paper : d.Fill;
                    if (!fill.IsEmpty) using (SolidBrush b = new SolidBrush(fill)) g.FillRectangle(b, box.X - 1, box.Y - 1, box.Width + (j != null && d.Fill.IsEmpty ? 0 : 1), box.Height + (j != null && d.Fill.IsEmpty ? 0 : 1));
                    if (!double.IsNaN(d.Part) && d.Part > 0) using (SolidBrush b = new SolidBrush(d.Bar)) g.FillRectangle(b, box.X + (float)(2 * Scale), box.Y + (float)(2 * Scale), (float)Math.Max(1, (box.Width - 5 * Scale) * d.Part), box.Height - (float)(5 * Scale));
                    if (j != null && Page.Grid && d.Fill.IsEmpty) using (Pen p = new Pen(Lines)) { g.DrawLine(p, box.Right - 1, box.Y, box.Right - 1, box.Bottom - 1); g.DrawLine(p, box.X, box.Bottom - 1, box.Right - 1, box.Bottom - 1); }
                    if (!Empty(cell) || d.Icon >= 0) cells.Add(new KeyValuePair<RectangleF, KeyValuePair<long, long>>(box, new KeyValuePair<long, long>(key, j != null ? 1 : 0)));
                }
                for (int c = c0 - 1; c >= Math.Max(0, c0 - 40); c--)
                {
                    SheetCell cell = Page.Cells.At(c, r);
                    if (Empty(cell)) continue;
                    SheetJoin j;
                    long key = SheetGrid.Key(c, r);
                    if (!(cell.Value is string) || Page.Joined.TryGetValue(key, out j) || Look.Of(cell.Style).Wrap) break;
                    dress[key] = Of(c, r, cell, Look.Of(cell.Style));
                    cells.Add(new KeyValuePair<RectangleF, KeyValuePair<long, long>>(RectangleF.FromLTRB(X(c), Y(r), X(c + 1), Y(r + 1)), new KeyValuePair<long, long>(key, 0)));
                    break;
                }
            }
            foreach (KeyValuePair<RectangleF, KeyValuePair<long, long>> k in cells)
            {
                int col = (int)(k.Value.Key & 0xFFFFF), row = (int)(k.Value.Key >> 20);
                SheetCell cell = Page.Cells.At(col, row);
                Write(g, k.Key, col, row, cell, StyleOf(col, row, cell), dress[k.Value.Key], k.Value.Value == 1, X);
            }
            for (int r = Math.Max(1, r0 - 1); r <= r1; r++)
                for (int c = Math.Max(0, c0 - 1); c <= c1; c++)
                {
                    SheetCell cell = Page.Cells.At(c, r);
                    SheetStyle s = StyleOf(c, r, cell);
                    Dress d;
                    if (!dress.TryGetValue(SheetGrid.Key(c, r), out d)) d = new Dress { Left = s.Left, Right = s.Right, Top = s.Top, Bottom = s.Bottom };
                    if (d.Left == null && d.Right == null && d.Top == null && d.Bottom == null) continue;
                    float x = X(c), y = Y(r), x2 = X(c + 1), y2 = Y(r + 1);
                    if (x2 <= x || y2 <= y) continue;
                    SheetJoin j;
                    bool inside = Page.Joined.TryGetValue(SheetGrid.Key(c, r), out j);
                    if (!inside || c == j.C1) Edge(g, d.Left, x - 1, y - 1, x - 1, y2 - 1);
                    if (!inside || c == j.C2) Edge(g, d.Right, x2 - 1, y - 1, x2 - 1, y2 - 1);
                    if (!inside || r == j.R1) Edge(g, d.Top, x - 1, y - 1, x2 - 1, y - 1);
                    if (!inside || r == j.R2) Edge(g, d.Bottom, x - 1, y2 - 1, x2 - 1, y2 - 1);
                }
            foreach (SheetThing t in Page.Things)
            {
                RectangleF at = new RectangleF(clip.X + Snap((t.At.X - left) * Scale), clip.Y + Snap((t.At.Y - top) * Scale), (float)(t.At.Width * Scale), (float)(t.At.Height * Scale));
                if (!at.IntersectsWith(clip)) continue;
                Thing(g, t, at);
            }
            if (sel != null)
            {
                SheetJoin j;
                RectangleF q = Page.Span(sel.C1, sel.R1, sel.C2, sel.R2);
                RectangleF at = RectangleF.FromLTRB(clip.X + Snap((q.X - left) * Scale), clip.Y + Snap((q.Y - top) * Scale), clip.X + Snap((q.Right - left) * Scale), clip.Y + Snap((q.Bottom - top) * Scale));
                bool one = sel.C1 == sel.C2 && sel.R1 == sel.R2 || Page.Joined.TryGetValue(SheetGrid.Key(sel.C1, sel.R1), out j) && j.C2 == sel.C2 && j.R2 == sel.R2;
                if (!one) using (SolidBrush b = new SolidBrush(Color.FromArgb(30, Accent))) g.FillRectangle(b, at.X, at.Y, at.Width - 1, at.Height - 1);
                float w = Math.Max(2, Snap(2 * Scale));
                using (Pen p = new Pen(Accent, w) { Alignment = PenAlignment.Center }) g.DrawRectangle(p, at.X - 1 + w / 2 - 1, at.Y - 1 + w / 2 - 1, at.Width - w + 2, at.Height - w + 2);
            }
            g.Restore(st);
        }

        void Edge(Graphics g, SheetEdge e, float x1, float y1, float x2, float y2)
        {
            if (e == null) return;
            float w = e.Line == "thick" ? 3 : e.Line.StartsWith("medium", StringComparison.Ordinal) || e.Line == "slantDashDot" ? 2 : 1;
            w = Math.Max(1, Snap(w * Math.Min(Scale, 2)));
            Color c = e.Line == "hair" ? GraphColors.Mix(e.Color, Paper, .5) : e.Color;
            using (Pen p = new Pen(c, w))
            {
                if (e.Line.IndexOf("ash", StringComparison.Ordinal) >= 0) p.DashPattern = new[] { 3f, 2f };
                else if (e.Line == "dotted" || e.Line == "hair") p.DashPattern = new[] { 1f, 1f };
                if (e.Line == "double")
                {
                    if (y1 == y2) { g.DrawLine(p, x1, y1 - 1, x2, y2 - 1); g.DrawLine(p, x1, y1 + 1, x2, y2 + 1); } else { g.DrawLine(p, x1 - 1, y1, x2 - 1, y2); g.DrawLine(p, x1 + 1, y1, x2 + 1, y2); }
                    return;
                }
                g.DrawLine(p, x1, y1, x2, y2);
            }
        }

        void Thing(Graphics g, SheetThing t, RectangleF at)
        {
            Bitmap b;
            int w = Math.Max(1, (int)Math.Round(at.Width)), h = Math.Max(1, (int)Math.Round(at.Height));
            if (!drawn.TryGetValue(t, out b))
            {
                if (t.Graph != null)
                    try
                    {
                        b = GraphPaint.Picture(t.Graph, Math.Max(240, (int)Math.Round(t.At.Width)), Math.Max(160, (int)Math.Round(t.At.Height)), (float)Scale, "en", null);
                    }
                    catch (Exception) { b = null; }
                drawn[t] = b = b ?? (t.Picture != null ? new Bitmap(t.Picture) : null);
            }
            if (b == null)
            {
                using (SolidBrush s = new SolidBrush(HeadBack)) g.FillRectangle(s, at);
                using (SolidBrush s = new SolidBrush(HeadInk)) using (Font f = new Font(SheetFonts.Real(HeadFont), (float)(12 * Scale), GraphicsUnit.Pixel)) using (StringFormat m = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(t.Problem ?? t.Name, f, s, at, m);
                return;
            }
            if (Math.Abs(b.Width - w) <= 1 && Math.Abs(b.Height - h) <= 1) { g.DrawImage(b, (int)at.X, (int)at.Y, b.Width, b.Height); return; }
            InterpolationMode was = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(b, at);
            g.InterpolationMode = was;
        }

        static readonly Color[] Signs = { Color.FromArgb(0xD1, 0x43, 0x43), Color.FromArgb(0xE0, 0xA8, 0x00), Color.FromArgb(0x2E, 0x9E, 0x5B) };

        void Icon(Graphics g, Dress d, RectangleF box)
        {
            float s = (float)(11 * Scale), x = box.X + (float)(4 * Scale), y = box.Y + (box.Height - s) / 2;
            double part = d.Icon / (double)Math.Max(1, d.Icons - 1);
            Color c = d.Set.IndexOf("Gray", StringComparison.Ordinal) >= 0 ? Color.Gray : Signs[part < .34 ? 0 : part < .67 ? 1 : 2];
            SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(c))
            {
                if (d.Set.IndexOf("Arrow", StringComparison.Ordinal) >= 0 || d.Set.IndexOf("Triangle", StringComparison.Ordinal) >= 0)
                {
                    GraphicsState st = g.Save();
                    g.TranslateTransform(x + s / 2, y + s / 2);
                    g.RotateTransform((float)(180 - 180 * part));
                    float k = s / 2;
                    g.FillPolygon(b, new[] { new PointF(0, -k), new PointF(k * .95f, k * .1f), new PointF(k * .35f, k * .1f), new PointF(k * .35f, k), new PointF(-k * .35f, k), new PointF(-k * .35f, k * .1f), new PointF(-k * .95f, k * .1f) });
                    g.Restore(st);
                }
                else g.FillEllipse(b, x, y, s, s);
            }
            g.SmoothingMode = was;
        }

        string Short(Graphics g, double v, Font f, float room)
        {
            for (int n = 9; n >= 0; n--)
            {
                string s = Math.Round(v, n).ToString("0." + new string('#', n), Culture);
                if (fonts.Width(g, s, f) <= room && (n > 0 || Math.Round(v) != 0 || v == 0)) return s;
            }
            for (int n = 5; n >= 0; n--)
            {
                string s = v.ToString("0" + (n > 0 ? "." + new string('#', n) : "") + "E+00", Culture);
                if (fonts.Width(g, s, f) <= room) return s;
            }
            return null;
        }

        void Write(Graphics g, RectangleF box, int col, int row, SheetCell c, SheetStyle s, Dress d, bool joined, Func<int, float> X)
        {
            if (d.Icon >= 0) Icon(g, d, box);
            if (c == null || c.Value == null || d.Alone && c.Value is double) return;
            string color, text = CellFormat.Show(c.Value, d.Format, Culture, out color);
            if (text.Length == 0) return;
            if (d.Icon >= 0) { float by = (float)(17 * Scale); box = new RectangleF(box.X + by, box.Y, Math.Max(1, box.Width - by), box.Height); joined = true; }
            Font f = fonts.Of(s.Face, d.Bold, d.Italic);
            Color ink = color != null ? Named(color) : d.Ink.IsEmpty ? Color.Black : d.Ink;
            bool number = c.Value is double;
            float pad = (float)(3 * Scale), indent = (float)(s.Indent * 9 * Scale), high = f.GetHeight(g);
            string align = s.Align == "center" || s.Align == "centerContinuous" || s.Align == "distributed" ? "center" : s.Align == "right" ? "right" : s.Align == "left" || s.Align == "justify" || s.Align == "fill" ? "left" : number ? "right" : c.Value is bool || c.Value is XlError ? "center" : "left";
            using (SolidBrush b = new SolidBrush(ink))
            {
                if (s.Turn != 0 && s.Turn != 255)
                {
                    GraphicsState st = g.Save();
                    g.SetClip(box, CombineMode.Intersect);
                    float w = fonts.Width(g, text, f);
                    double deg = s.Turn > 90 ? s.Turn - 90 : -s.Turn, a = Math.Abs(deg) * Math.PI / 180;
                    float th = (float)(w * Math.Sin(a) + high * Math.Cos(a)), tw = (float)(w * Math.Cos(a) + high * Math.Sin(a));
                    float cx = align == "center" ? box.X + box.Width / 2 : align == "right" ? box.Right - pad - tw / 2 : box.X + pad + tw / 2, cy = s.Up == "top" ? box.Y + pad + th / 2 : s.Up == "center" ? box.Y + box.Height / 2 : box.Bottom - pad - th / 2;
                    g.TranslateTransform(cx, cy);
                    g.RotateTransform((float)deg);
                    g.DrawString(text, f, b, -w / 2, -high / 2, fonts.Set);
                    g.Restore(st);
                    return;
                }
                int fill = text.IndexOf('\u0002');
                if (fill >= 0)
                {
                    string head = text.Substring(0, fill), tail = text.Substring(fill + 1);
                    float y0 = Top(box, s, high);
                    g.DrawString(head, f, b, box.X + pad, y0, fonts.Set);
                    g.DrawString(tail, f, b, box.Right - pad - fonts.Width(g, tail, f), y0, fonts.Set);
                    return;
                }
                float room = box.Width - 2 * pad + 1 - indent;
                if (s.Wrap && !number)
                {
                    List<string> l = fonts.Lines(g, text, f, Math.Max(4, room));
                    float all = l.Count * high, y0 = s.Up == "top" ? box.Y + 1 : s.Up == "center" ? box.Y + (box.Height - all) / 2 : box.Bottom - all - 1;
                    if (y0 < box.Y) y0 = box.Y;
                    GraphicsState st = g.Save();
                    g.SetClip(box, CombineMode.Intersect);
                    foreach (string line in l)
                    {
                        float lw = fonts.Width(g, line, f), lx = align == "center" ? box.X + (box.Width - lw) / 2 : align == "right" ? box.Right - pad - indent - lw : box.X + pad + indent;
                        g.DrawString(line, f, b, Snap(lx), Snap(y0), fonts.Set);
                        y0 += high;
                        if (y0 > box.Bottom) break;
                    }
                    g.Restore(st);
                    return;
                }
                text = text.Replace("\r", "").Replace('\n', ' ');
                float wide = fonts.Width(g, text, f), y = Top(box, s, high);
                if (wide > room && number)
                {
                    text = d.Format == "General" ? Short(g, (double)c.Value, f, room) : null;
                    if (text == null) { float one = Math.Max(1, fonts.Width(g, "#", f)); text = new string('#', Math.Max(1, (int)(room / one))); }
                    wide = fonts.Width(g, text, f);
                }
                if (wide > room && s.Shrink)
                {
                    using (Font small = new Font(f.FontFamily, Math.Max(1, f.Size * room / wide), f.Style, GraphicsUnit.Pixel)) g.DrawString(text, small, b, box.X + pad, Top(box, s, small.GetHeight(g)), fonts.Set);
                    return;
                }
                float x = align == "center" ? box.X + (box.Width - wide) / 2 : align == "right" ? box.Right - pad - indent - wide : box.X + pad + indent;
                if (wide <= room) { g.DrawString(text, f, b, Snap(x), Snap(y), fonts.Set); return; }
                float from = box.X, to = box.Right;
                if (!joined)
                {
                    int cc = col;
                    while (x + wide > to - pad && cc + 1 < Page.Cols && Empty(Page.Cells.At(cc + 1, row)) && !Page.Joined.ContainsKey(SheetGrid.Key(cc + 1, row))) { cc++; Over(g, X(cc), box, row, cc - 1, cc); to = X(cc + 1); }
                    cc = col;
                    while (x < from + pad && cc > 0 && Empty(Page.Cells.At(cc - 1, row)) && !Page.Joined.ContainsKey(SheetGrid.Key(cc - 1, row))) { Over(g, X(cc), box, row, cc - 1, cc); cc--; from = X(cc); }
                }
                if (x >= from && x + wide <= to) { g.DrawString(text, f, b, Snap(x), Snap(y), fonts.Set); return; }
                GraphicsState keep = g.Save();
                g.SetClip(RectangleF.FromLTRB(from, box.Y, to - 1, box.Bottom), CombineMode.Intersect);
                g.DrawString(text, f, b, Snap(x), Snap(y), fonts.Set);
                g.Restore(keep);
            }
        }

        void Over(Graphics g, float x, RectangleF box, int row, int a, int b)
        {
            if (!Page.Grid || !StyleOf(a, row, Page.Cells.At(a, row)).Fill.IsEmpty || !StyleOf(b, row, Page.Cells.At(b, row)).Fill.IsEmpty) return;
            using (Pen p = new Pen(Paper)) g.DrawLine(p, x - 1, box.Y, x - 1, box.Bottom - 2);
        }

        float Top(RectangleF box, SheetStyle s, float high) { return s.Up == "top" ? box.Y + (float)Scale : s.Up == "center" ? box.Y + (box.Height - high) / 2 : box.Bottom - high - (float)Scale; }

        static Color Named(string c)
        {
            switch (c.ToLowerInvariant())
            {
                case "red": return Color.FromArgb(0xD0, 0x1C, 0x1C);
                case "blue": return Color.Blue;
                case "green": return Color.FromArgb(0, 0x80, 0);
                case "cyan": return Color.DarkCyan;
                case "magenta": return Color.Magenta;
                case "yellow": return Color.Goldenrod;
                case "white": return Color.White;
            }
            return Color.Black;
        }

        public static void Reach(SheetPage p, out int cols, out int rows)
        {
            cols = 1;
            rows = 1;
            foreach (KeyValuePair<long, SheetCell> kv in p.Cells.Cells) if (!Empty(kv.Value)) { cols = Math.Max(cols, (int)(kv.Key & 0xFFFFF) + 1); rows = Math.Max(rows, (int)(kv.Key >> 20)); }
            foreach (SheetJoin j in p.Joins) if (!Empty(p.Cells.At(j.C1, j.R1))) { cols = Math.Max(cols, Math.Min(j.C2 + 1, p.Cols)); rows = Math.Max(rows, Math.Min(j.R2, p.Rows)); }
            foreach (SheetThing t in p.Things) { cols = Math.Max(cols, p.ColAt(t.At.Right - 1) + 1); rows = Math.Max(rows, p.RowAt(t.At.Bottom - 1) + 1); }
            cols = Math.Min(cols, p.Cols);
            rows = Math.Min(rows, p.Rows);
        }

        public static Bitmap Picture(SheetLook k, SheetPage p, int c1, int r1, int c2, int r2, int maxW, int maxH, double most, bool heads, out int lastCol, out int lastRow)
        {
            c2 = Math.Min(c2, p.Cols - 1);
            r2 = Math.Min(r2, p.Rows);
            double w = p.X[c2 + 1] - p.X[c1], h = p.Y[r2] - p.Y[r1 - 1], scale = Math.Max(.62, Math.Min(most, Math.Min(maxW / (w + 40), maxH / (h + 24))));
            while (c2 > c1 && (p.X[c2 + 1] - p.X[c1] + 40) * scale > maxW) c2--;
            while (r2 > r1 && (p.Y[r2] - p.Y[r1 - 1] + 24) * scale > maxH) r2--;
            lastCol = c2;
            lastRow = r2;
            int fc = p.FixCols, fr = p.FixRows;
            p.FixCols = p.FixRows = 0;
            try
            {
                using (SheetPaint q = new SheetPaint(k, p, scale) { Culture = CultureInfo.InvariantCulture, Hint = TextRenderingHint.AntiAlias })
                {
                    int bw = (int)Math.Round((p.X[c2 + 1] - p.X[c1]) * scale) + (heads ? q.HeadW : 0) + 1, bh = (int)Math.Round((p.Y[r2] - p.Y[r1 - 1]) * scale) + (heads ? q.HeadH : 0) + 1;
                    Bitmap b = new Bitmap(Math.Max(8, bw), Math.Max(8, bh), PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(b)) q.Draw(g, new Rectangle(0, 0, b.Width, b.Height), p.X[c1], p.Y[r1 - 1], heads, null);
                    return b;
                }
            }
            finally { p.FixCols = fc; p.FixRows = fr; }
        }
    }
}
