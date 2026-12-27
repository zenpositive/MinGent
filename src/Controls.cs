using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace MinGent
{
    static class Fonts
    {
        static Font note, small, semi, smallSemi, heading, title, question;

        public static Font Note { get { return note ?? (note = new Font(UI.Font.FontFamily, UI.Font.Size * 0.93f)); } }
        public static Font Small { get { return small ?? (small = new Font(UI.Font.FontFamily, UI.Font.Size * 0.86f)); } }
        public static Font Semi { get { return semi ?? (semi = Semibold(UI.Font.Size)); } }
        public static Font SmallSemi { get { return smallSemi ?? (smallSemi = Semibold(UI.Font.Size * 0.86f)); } }
        public static Font Heading { get { return heading ?? (heading = Semibold(UI.Font.Size * 1.08f)); } }
        public static Font Question { get { return question ?? (question = Semibold(UI.Font.Size * 1.3f)); } }
        public static Font Title { get { return title ?? (title = Semibold(UI.Font.Size * 1.6f)); } }

        public static Font Semibold(float size)
        {
            try
            {
                Font f = new Font("Segoe UI Semibold", size);
                if (string.Equals(f.Name, "Segoe UI Semibold", StringComparison.OrdinalIgnoreCase)) return f;
                f.Dispose();
            }
            catch { }
            return new Font(UI.Font.FontFamily, size, FontStyle.Bold);
        }

        public const TextFormatFlags Line = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.Left;

        static readonly Dictionary<Font, Dictionary<string, int>> spans = new Dictionary<Font, Dictionary<string, int>>();
        static readonly Dictionary<string, string> folded = new Dictionary<string, string>();
        const TextFormatFlags One = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        public static string Dots(string text) { return string.IsNullOrEmpty(text) || text.IndexOf("...", StringComparison.Ordinal) < 0 ? text : text.Replace("...", "\u2026"); }

        static Graphics ruler;

        static int Span(string s, Font f)
        {
            if (s.Length == 0) return 0;
            Dictionary<string, int> d;
            int w;
            lock (spans)
            {
                if (!spans.TryGetValue(f, out d)) { if (spans.Count > 40) spans.Clear(); spans[f] = d = new Dictionary<string, int>(); }
                if (d.TryGetValue(s, out w)) return w;
                if (d.Count > 4000) d.Clear();
            }
            lock (spans)
            {
                if (ruler == null) ruler = Graphics.FromHwnd(IntPtr.Zero);
                d[s] = w = TextRenderer.MeasureText(ruler, s, f, new Size(int.MaxValue, int.MaxValue), One).Width;
            }
            return w;
        }

        public static int LineH(Font f) { return Span("Ag", f) > 0 ? HeightOf(f) : f.Height; }

        static int HeightOf(Font f)
        {
            Dictionary<string, int> d;
            int h;
            lock (spans) if (spans.TryGetValue(f, out d) && d.TryGetValue("\n", out h)) return h;
            h = TextRenderer.MeasureText("Ag", f, new Size(int.MaxValue, int.MaxValue), One).Height;
            lock (spans) if (spans.TryGetValue(f, out d)) d["\n"] = h;
            return h;
        }

        static IEnumerable<string> Pieces(string word)
        {
            bool path = word.Length > 12 && (word.IndexOf('\\') >= 0 || word.IndexOf('/') >= 0), any = path;
            for (int i = 0; !any && i < word.Length; i++) any = word[i] >= 0x2E80;
            if (!any) { yield return word; yield break; }
            int from = 0;
            for (int i = 0; i < word.Length - 1; i++)
            {
                char c = word[i], n = word[i + 1];
                bool wide = c >= 0x2E80 && !char.IsHighSurrogate(c) && n >= 0x2E80 && !char.IsPunctuation(n) && !char.IsLowSurrogate(n);
                if (!(path && (c == '\\' || c == '/') && n != c || wide)) continue;
                yield return word.Substring(from, i + 1 - from);
                from = i + 1;
            }
            yield return word.Substring(from);
        }

        public static string Fold(string text, Font f, int width)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = Dots(text);
            string key = width + "|" + f.Size.ToString(System.Globalization.CultureInfo.InvariantCulture) + f.Name + (int)f.Style + "|" + text, got;
            lock (folded) if (folded.TryGetValue(key, out got)) return got;
            int space = Span("a a", f) - Span("aa", f);
            StringBuilder all = new StringBuilder();
            foreach (string para in text.Replace("\r\n", "\n").Split('\n'))
            {
                List<List<KeyValuePair<string, int>>> lines = new List<List<KeyValuePair<string, int>>>();
                List<KeyValuePair<string, int>> line = new List<KeyValuePair<string, int>>();
                int w = 0;
                foreach (string word in para.Split(' '))
                {
                    bool first = true;
                    foreach (string piece in Pieces(word))
                    {
                        string p = piece;
                        int gap = first && line.Count > 0 ? space : 0, n = Span(p, f);
                        if (line.Count > 0 && w + gap + n > width) { lines.Add(line); line = new List<KeyValuePair<string, int>>(); w = gap = 0; }
                        while (n > width && p.Length > 1)
                        {
                            int k = p.Length - 1;
                            while (k > 1 && Span(p.Substring(0, k), f) > width) k--;
                            line.Add(new KeyValuePair<string, int>(p.Substring(0, k), 0));
                            lines.Add(line);
                            line = new List<KeyValuePair<string, int>>();
                            p = p.Substring(k);
                            n = Span(p, f);
                        }
                        line.Add(new KeyValuePair<string, int>(p, gap));
                        w += gap + n;
                        first = false;
                    }
                }
                lines.Add(line);
                if (lines.Count > 1 && line.Count == 1 && w < width / 3)
                {
                    List<KeyValuePair<string, int>> above = lines[lines.Count - 2];
                    KeyValuePair<string, int> last = above[above.Count - 1];
                    if (above.Count > 2 && last.Value > 0 && Span(last.Key, f) + space + w <= width)
                    {
                        above.RemoveAt(above.Count - 1);
                        line[0] = new KeyValuePair<string, int>(line[0].Key, space);
                        line.Insert(0, new KeyValuePair<string, int>(last.Key, 0));
                    }
                }
                foreach (List<KeyValuePair<string, int>> l in lines)
                {
                    if (all.Length > 0) all.Append('\n');
                    for (int i = 0; i < l.Count; i++) { if (i > 0 && l[i].Value > 0) all.Append(' '); all.Append(l[i].Key); }
                }
            }
            got = all.ToString();
            lock (folded) { if (folded.Count > 800) folded.Clear(); folded[key] = got; }
            return got;
        }

        public static int Lines(string text, Font f, int width)
        {
            int n = 1;
            foreach (char c in Fold(text, f, width)) if (c == '\n') n++;
            return n;
        }

        public static int Height(string text, Font f, int width) { return string.IsNullOrEmpty(text) ? 0 : Lines(text, f, Math.Max(1, width)) * LineH(f); }

        public const TextFormatFlags Two = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl | TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis;
        public const TextFormatFlags Set = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.Top, Mid = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter;

        public static void Draw(Graphics g, string text, Font f, Rectangle r, Color c) { Draw(g, text, f, r, c, Set); }

        public static void Draw(Graphics g, string text, Font f, Rectangle r, Color c, TextFormatFlags how) { if (!string.IsNullOrEmpty(text)) TextRenderer.DrawText(g, Fold(text, f, r.Width), f, r, c, how); }

        public static Size Measure(string text, Font f, int width)
        {
            if (string.IsNullOrEmpty(text)) return Size.Empty;
            int w = 0, n = 0;
            foreach (string l in Fold(text, f, Math.Max(1, width)).Split('\n')) { w = Math.Max(w, Span(l, f)); n++; }
            return new Size(w, n * LineH(f));
        }

        public static Rectangle Even(string text, Font f, Rectangle r)
        {
            if (string.IsNullOrEmpty(text) || r.Width < 40) return r;
            int lines = Lines(text, f, r.Width), lo = r.Width / 2, hi = r.Width;
            if (lines < 2) return r;
            while (hi - lo > 4)
            {
                int m = (lo + hi) / 2;
                if (Lines(text, f, m) > lines) lo = m; else hi = m;
            }
            return new Rectangle(r.X + (r.Width - hi) / 2, r.Y, hi, r.Height);
        }

        public static int Width(string text, Font f)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return TextRenderer.MeasureText(text, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
        }
    }

    class Words : Label
    {
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84 && Parent is ThemedForm) { m.Result = (IntPtr)(-1); return; }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (AutoSize || Image != null) { base.OnPaint(e); return; }
            TextFormatFlags f = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            int a = (int)TextAlign;
            if ((a & 0x222) != 0) f |= TextFormatFlags.HorizontalCenter; else if ((a & 0x444) != 0) f |= TextFormatFlags.Right;
            Rectangle r = ClientRectangle;
            int h = Fonts.Height(Text, Font, r.Width);
            if (h < r.Height) { r.Y += (a & 0x070) != 0 ? (r.Height - h) / 2 : (a & 0x700) != 0 ? r.Height - h : 0; r.Height = h; }
            Fonts.Draw(e.Graphics, Text, Font, r, Enabled ? ForeColor : SystemColors.GrayText, f);
        }
    }

    static partial class Glyphs
    {
        public static GraphicsPath Pill(RectangleF r)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(r.Width, r.Height);
            if (d <= 0) return p;
            p.AddArc(r.X, r.Y, d, d, 90, 180);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 180);
            p.CloseFigure();
            return p;
        }

        public static GraphicsPath RoundF(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRoundF(Graphics g, Color c, RectangleF r, float rad)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = RoundF(r, rad))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, p);
            g.SmoothingMode = old;
        }

        public static void Ring(Graphics g, Color c, Rectangle outer, int radius, float width)
        {
            if (outer.Width <= 0 || outer.Height <= 0) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float hw = width / 2f;
            using (GraphicsPath p = RoundF(new RectangleF(outer.X + hw, outer.Y + hw, outer.Width - width, outer.Height - width), Math.Max(0f, radius - hw)))
            using (Pen pen = new Pen(c, width))
                g.DrawPath(pen, p);
            g.SmoothingMode = old;
        }

        public static float FocusWidth { get { return Math.Max(2f, 2f * UI.Scale); } }

        public static int CaretWidth { get { return Math.Max(1, SystemInformation.CaretWidth); } }

        public static void StepMark(Graphics g, Rectangle r, int state, Theme th)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float d = Math.Min(r.Width, r.Height) - 1;
            RectangleF c = new RectangleF(r.X + (r.Width - d) / 2f, r.Y + (r.Height - d) / 2f, d, d);
            float w = Math.Max(1.2f, 1.3f * UI.Scale);
            if (state == 2)
            {
                using (Pen p = new Pen(th.HighContrast ? th.Fore : th.Accent, Math.Max(1.5f, 1.6f * UI.Scale)))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new PointF[] {
                        new PointF(c.X + d * 0.16f, c.Y + d * 0.53f),
                        new PointF(c.X + d * 0.39f, c.Y + d * 0.76f),
                        new PointF(c.X + d * 0.86f, c.Y + d * 0.26f) });
                }
            }
            else if (state == 1)
            {
                using (Pen p = new Pen(th.Accent, w)) g.DrawEllipse(p, c.X + w / 2, c.Y + w / 2, d - w, d - w);
                float i = d * 0.46f;
                using (SolidBrush b = new SolidBrush(th.Accent)) g.FillEllipse(b, c.X + (d - i) / 2f, c.Y + (d - i) / 2f, i, i);
            }
            else
                using (Pen p = new Pen(th.HighContrast ? th.ChromeDim : Theme.Blend(th.InputBack, th.Fore, 0.32), w)) g.DrawEllipse(p, c.X + w / 2, c.Y + w / 2, d - w, d - w);
            g.SmoothingMode = old;
        }

        public static void Cap(Graphics g, Theme th, Rectangle r, string text, Font f)
        {
            Color fill = th.HighContrast ? th.Back : th.Ctl;
            Color line = th.HighContrast ? th.Fore : th.CtlBorder;
            Color under = th.HighContrast ? th.Fore : Theme.Blend(th.CtlBorder, Color.Black, th.Dark ? 0.35 : 0.12);
            int rad = UI.S(5);
            FillRound(g, under, new Rectangle(r.X, r.Y + UI.S(1), r.Width, r.Height), rad);
            FillRound(g, fill, new Rectangle(r.X, r.Y, r.Width, r.Height - UI.S(1)), rad);
            DrawRound(g, line, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), rad);
            TextRenderer.DrawText(g, text, f, new Rectangle(r.X, r.Y, r.Width, r.Height - UI.S(1)), th.Fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    static class SwitchPaint
    {
        public static Size Size { get { return new Size(UI.S(44), UI.S(26)); } }

        public static void Draw(Graphics g, Rectangle track, float t, float press, float hot, bool enabled, Theme th)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            t = Math.Max(0f, Math.Min(1f, t));
            Color off = th.HighContrast ? th.Back : th.Dark ? Color.FromArgb(0x4C, 0x4C, 0x4C) : Color.FromArgb(0xC6, 0xC6, 0xC6), on = th.HighContrast ? SystemColors.Highlight : th.Accent;
            if (enabled && !th.HighContrast) { off = Theme.Blend(off, th.Fore, 0.1 * hot); on = Relief.Lift(on, 0.1 * hot); }
            if (!enabled) { off = Theme.Blend(th.Card, off, 0.5); on = Theme.Blend(th.Card, on, 0.45); }
            RectangleF tr = new RectangleF(track.X, track.Y, track.Width, track.Height);
            using (GraphicsPath p = Glyphs.Pill(tr))
            {
                using (SolidBrush b = new SolidBrush(Theme.Blend(off, on, t))) g.FillPath(b, p);
                if (th.HighContrast) using (Pen pen = new Pen(th.Fore)) g.DrawPath(pen, p);
            }
            float gap = UI.S(3), d = track.Height - 2 * gap, w = d + UI.S(4) * press, x = track.X + gap + (track.Width - 2 * gap - w) * t;
            Color knob = th.HighContrast ? (t > 0.5f ? SystemColors.HighlightText : th.Fore) : enabled ? Color.White : Theme.Blend(th.Card, Color.White, th.Dark ? 0.55 : 0.9);
            using (GraphicsPath p = Glyphs.Pill(new RectangleF(x, track.Y + gap, w, d)))
            using (SolidBrush b = new SolidBrush(knob)) g.FillPath(b, p);
            g.SmoothingMode = old;
        }
    }

    class PillButton : Button, IThemed
    {
        Theme th;
        bool primary;
        public bool Danger;
        readonly Glows glow, push;

        public bool Primary { set { primary = value; Invalidate(); } }

        public void SetTheme(Theme t) { th = t; Invalidate(true); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { glow.Dispose(); push.Dispose(); }
            base.Dispose(disposing);
        }

        public PillButton(string text, Theme t, bool primary)
        {
            th = t;
            this.primary = primary;
            glow = Glows.Hover(this);
            push = Glows.Press(this);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            UseMnemonic = false;
            Font = UI.Font;
            Text = text;
            Size = new Size(PreferredWidth, Relief.High);
        }

        public bool Chevron, ChevronUp, PathText;
        public string Glyph;
        public Color Ground = Color.Empty;

        public int PreferredWidth { get { return Math.Max(UI.S(80), Fonts.Width(Fonts.Dots(Text), primary ? Fonts.Semi : Font) + UI.S(32) + (Chevron ? UI.S(18) : 0) + (Glyph != null ? UI.S(22) : 0)); } }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); glow.On = true; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); glow.On = push.On = false; }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) push.On = true; }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); push.On = false; }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color bg = !Ground.IsEmpty ? Ground : Parent != null ? Parent.BackColor : th.Chrome;
            Draw(e.Graphics, bg);
        }

        public static void Face(Graphics g, Rectangle r, Theme th, bool primary, float hot, float down)
        {
            int rad = Relief.Round;
            if (primary && !th.HighContrast) { Relief.Button(g, r, rad, th.Accent, th, hot, down); return; }
            Color fill = primary ? Theme.Blend(th.Accent, th.Dark ? Color.White : Color.Black, 0.1 * hot) : Relief.Quiet(th, hot, down);
            Glows.Shrink(g, r, down, delegate { Plate(g, r, th, fill, primary); });
        }

        static void Plate(Graphics g, Rectangle r, Theme th, Color fill, bool primary)
        {
            int rad = Relief.Round;
            Rectangle line = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            Glyphs.FillRound(g, fill, line, rad);
            if (primary) return;
            if (th.HighContrast || !th.Dark) Glyphs.DrawRound(g, th.CtlBorder, line, rad);
            else Relief.Fill(g, r, rad, fill, fill, Color.Empty, th.Shine);
        }

        void Draw(Graphics g, Color bg)
        {
            g.Clear(bg);
            float hot = Enabled ? glow.Value : 0, down = Enabled ? push.Value : 0;
            Rectangle whole = new Rectangle(0, 0, Width, Height), r = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = Relief.Round;
            Color text = primary ? th.OnAccent : th.Fore;
            if (!Enabled)
            {
                Color fill = primary ? Theme.Blend(bg, th.Accent, 0.35) : Theme.Blend(bg, th.Ctl, 0.6);
                Glyphs.FillRound(g, fill, r, rad);
                if (!primary) Glyphs.DrawRound(g, Theme.Blend(bg, th.CtlBorder, 0.6), r, rad);
                text = primary ? Theme.Blend(fill, th.OnAccent, 0.55) : th.MenuDisabled;
            }
            else if (Danger)
            {
                Color fill = Theme.Blend(Theme.Blend(th.Ctl, th.Error, 0.16 * hot), Color.Black, th.HighContrast ? 0 : 0.14 * down);
                Glows.Shrink(g, whole, down, delegate { Plate(g, whole, th, fill, false); });
                text = th.Dark && !th.HighContrast ? Theme.Blend(th.Error, Color.White, 0.35 * hot) : th.Error;
            }
            else Face(g, whole, th, primary, hot, down);
            if (Focused && ShowFocusCues) Glyphs.Ring(g, primary ? th.Fore : th.Accent, whole, rad, Glyphs.FocusWidth);
            Rectangle tr = r;
            if (Chevron)
            {
                tr = new Rectangle(r.X + UI.S(4), r.Y, r.Width - UI.S(22), r.Height);
                Glyphs.Chevron(g, new Rectangle(r.Right - UI.S(26), r.Y, UI.S(20), r.Height), Enabled ? th.ChromeDim : th.MenuDisabled, UI.S(4), ChevronUp);
            }
            string say = Fonts.Dots(Text);
            if (Glyph != null)
            {
                int tw = Math.Min(Fonts.Width(say, primary ? Fonts.Semi : Font), Math.Max(0, tr.Width - UI.S(40)));
                int gx = tr.X + (tr.Width - tw - UI.S(22)) / 2;
                Glyphs.Draw(Glyph, g, new Rectangle(gx, r.Y + (r.Height - UI.S(16)) / 2, UI.S(16), UI.S(16)), primary ? text : th.ChromeDim);
                tr = new Rectangle(gx + UI.S(22), r.Y, tw + UI.S(4), r.Height);
                TextRenderer.DrawText(g, say, primary ? Fonts.Semi : Font, tr, text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                return;
            }
            TextRenderer.DrawText(g, say, primary ? Fonts.Semi : Font, Rectangle.Inflate(tr, -UI.S(10), 0), text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                                  (PathText ? TextFormatFlags.PathEllipsis : TextFormatFlags.EndEllipsis));
        }
    }

    interface IRow
    {
        int MeasureHeight(int width);
    }

    class Card : Control, IThemed
    {
        public static int RowH { get { return UI.S(56); } }
        Theme th;
        readonly List<Control> rows = new List<Control>();
        public bool Dividers = true, Flat;
        public event Action Grew;

        public void Grow() { if (Grew != null) Grew(); }

        public void SetTheme(Theme t) { th = t; BackColor = t.Card; Invalidate(true); }

        public Card(Theme t)
        {
            th = t;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = t.Card;
            Font = UI.Font;
        }

        public static int Pad { get { return UI.S(4); } }
        public static int Radius { get { return UI.S(12); } }

        public T Add<T>(T row) where T : Control
        {
            rows.Add(row);
            Controls.Add(row);
            return row;
        }

        readonly HashSet<Control> away = new HashSet<Control>();

        public bool Show(bool on, params Control[] which)
        {
            bool moved = false;
            foreach (Control c in which) if (on ? away.Remove(c) : away.Add(c)) moved = true;
            return moved;
        }

        List<Control> Seen { get { return away.Count == 0 ? rows : rows.FindAll(delegate (Control c) { return !away.Contains(c); }); } }

        public int Arrange(int width)
        {
            int y = Pad;
            List<Control> seen = Seen;
            foreach (Control c in rows) c.Visible = !away.Contains(c);
            for (int i = 0; i < seen.Count; i++)
            {
                Control c = seen[i];
                IRow r = c as IRow;
                int h = r != null ? r.MeasureHeight(width - Pad * 2) : c.Height;
                c.SetBounds(Pad, y, width - Pad * 2, h);
                y += h;
                if (Dividers && !Flat && i < seen.Count - 1) y += UI.S(10);
            }
            Size = new Size(width, y + Pad);
            Invalidate();
            return Height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : th.Chrome);
            if (Flat) return;
            List<Control> rows = Seen;
            if (!Dividers || rows.Count < 2 || th.HighContrast)
            {
                Relief.Fill(g, new Rectangle(0, 0, Width, Height), Radius, th.Card, th.Card, th.HighContrast || !th.Dark ? th.CardBorder : Color.Empty, th.Shine);
                if (Dividers) using (Pen p = new Pen(th.CardBorder)) for (int i = 0; i < rows.Count - 1; i++) g.DrawLine(p, UI.S(18), rows[i].Bottom + UI.S(5), Width - UI.S(18), rows[i].Bottom + UI.S(5));
                return;
            }
            int near = UI.S(3);
            for (int i = 0; i < rows.Count; i++)
            {
                int top = i == 0 ? 0 : rows[i].Top - UI.S(4), end = i == rows.Count - 1 ? Height : rows[i].Bottom + UI.S(4);
                int a = i == 0 ? Radius : near, z = i == rows.Count - 1 ? Radius : near;
                Relief.Fill(g, new Rectangle(0, top, Width, end - top), a, a, z, z, th.Card, th.Card, th.Dark ? Color.Empty : th.CardBorder, th.Shine);
            }
        }
    }

    class OneOf : Control
    {
        readonly Control[] all;
        int at;

        public OneOf(params Control[] controls)
        {
            all = controls;
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            foreach (Control c in all) { c.Visible = c == all[0]; Controls.Add(c); }
        }

        public void Pick(int i)
        {
            if (i == at) return;
            Control was = all[at], now = all[at = i];
            now.Bounds = ClientRectangle;
            now.Visible = true;
            ThemedCombo a = was as ThemedCombo, b = now as ThemedCombo;
            if (a != null && b != null) b.TakeOver(a);
            was.Visible = false;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            foreach (Control c in all) c.Bounds = ClientRectangle;
        }
    }

    class SwitchRow : Control, IRow, IThemed, ITipPlace
    {
        Theme th;
        readonly Tween knob, press;
        string note;
        bool on;
        readonly Glows glow;
        public event EventHandler CheckedChanged;

        public void SetTheme(Theme t) { th = t; Invalidate(true); }

        public SwitchRow(Theme t, string title, string note, bool value)
        {
            th = t;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = UI.Font;
            Text = title;
            this.note = note ?? "";
            on = value;
            knob = new Tween(this, on ? 1f : 0f, Invalidate);
            press = new Tween(this, 0, Invalidate);
            glow = Glows.Hover(this);
            AccessibleRole = AccessibleRole.CheckButton;
        }

        public string Note { get { return note; } set { note = value ?? ""; Invalidate(); } }
        public string Hint = "";

        public bool Checked
        {
            get { return on; }
            set { Set(value, false); }
        }

        void Set(bool v, bool animate)
        {
            if (on == v) return;
            on = v;
            knob.To(on ? 1f : 0f, 240, animate && IsHandleCreated && Visible);
            AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
        }

        public void Toggle() { if (Enabled) Set(!on, true); }

        static int PadX { get { return UI.S(14); } }

        int TextWidth(int width) { return Math.Max(UI.S(60), width - PadX * 2 - SwitchPaint.Size.Width - UI.S(20)); }

        int TextBlock(int tw)
        {
            int h = Fonts.Height(Text, Font, tw);
            if (note.Length > 0) h += UI.S(2) + Fonts.Height(note, Fonts.Note, tw);
            return h;
        }

        public Point TipAt { get { int tb = TextBlock(TextWidth(Width)); return new Point(PadX, (Height - tb) / 2 + tb); } }

        public int MeasureHeight(int width) { return Math.Max(Card.RowH, TextBlock(TextWidth(width)) + UI.S(24)); }

        Rectangle Track
        {
            get
            {
                Size s = SwitchPaint.Size;
                return new Rectangle(Width - PadX - s.Width, (Height - s.Height) / 2, s.Width, s.Height);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); glow.On = true; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); glow.On = false; }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { Focus(); press.To(1, 120); }
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); press.To(0, 200); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Toggle();
        }

        bool spaceDown;

        protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Space || base.IsInputKey(keyData); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space && e.Modifiers == Keys.None) { spaceDown = true; e.Handled = e.SuppressKeyPress = true; }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Space && spaceDown) { spaceDown = false; Toggle(); e.Handled = true; }
        }

        protected override void OnLeave(EventArgs e) { base.OnLeave(e); spaceDown = false; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : th.Card);
            int tw = TextWidth(Width);
            int block = TextBlock(tw);
            int y = (Height - block) / 2;
            int th1 = Fonts.Height(Text, Font, tw);
            Fonts.Draw(g, Text, Font, new Rectangle(PadX, y, tw, th1), Enabled ? th.Fore : th.MenuDisabled);
            if (note.Length > 0)
                Fonts.Draw(g, note, Fonts.Note, new Rectangle(PadX, y + th1 + UI.S(2), tw, Height), th.ChromeDim);
            Rectangle tr = Track;
            SwitchPaint.Draw(g, tr, knob.Value, press.Value, glow.Value, Enabled, th);
            if (Focused && ShowFocusCues)
            {
                Rectangle ring = Rectangle.Inflate(tr, UI.S(4), UI.S(4));
                Glyphs.Ring(g, th.Accent, ring, ring.Height / 2, Glyphs.FocusWidth);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { knob.Dispose(); press.Dispose(); glow.Dispose(); }
            base.Dispose(disposing);
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Acc(this); }

        class Acc : ControlAccessibleObject
        {
            readonly SwitchRow o;
            public Acc(SwitchRow r) : base(r) { o = r; }
            public override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }
            public override string Name { get { return o.Text; } set { } }
            public override string Description { get { return o.note.Length > 0 ? o.note : o.Hint ?? ""; } }
            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates s = base.State;
                    if (o.on) s |= AccessibleStates.Checked;
                    return s;
                }
            }
            public override string DefaultAction { get { return o.on ? "Turn off" : "Turn on"; } }
            public override void DoDefaultAction() { o.Toggle(); }
        }
    }

    class FieldRow : Control, IRow, IThemed, ITipPlace
    {
        Theme th;
        string note;
        public readonly Control Field;
        readonly Control extra;
        readonly bool stacked;
        readonly int fieldW, fieldH;

        public void SetTheme(Theme t) { th = t; Invalidate(true); }

        Drum said;

        static readonly System.Text.RegularExpressions.Regex Figures = new System.Text.RegularExpressions.Regex("[0-9]+");

        float Block(object t) { return Block((string)t, TextWidth(Width)); }

        public void SetNote(string text)
        {
            text = text ?? "";
            if (note == text) return;
            if (said == null) { said = new Drum(this, Invalidate); said.Turn(note, 1, false); }
            bool counting = Figures.Replace(note, "0") == Figures.Replace(text, "0");
            note = text;
            said.Turn(note, 1, !counting);
            Card c = Parent as Card;
            if (c != null && MeasureHeight(Width) != Height) c.Grow();
        }

        public void Describe(string hint)
        {
            InputBox ib = Field as InputBox;
            Control target = ib != null ? (Control)ib.Box : Field;
            if (target == null) AccessibleDescription = hint;
            else if (target is ButtonBase) target.AccessibleDescription = Text + ". " + hint;
            else target.AccessibleDescription = hint;
        }

        public FieldRow Fits(params string[] notes) { room = notes; return this; }

        string[] room = { };

        public FieldRow(Theme t, string title, string note, Control field, int fieldWidth, int fieldHeight, bool stacked, Control extra)
        {
            th = t;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Font = UI.Font;
            Text = title ?? "";
            this.note = note ?? "";
            Field = field;
            this.extra = extra;
            this.stacked = stacked;
            fieldW = fieldWidth;
            fieldH = fieldHeight > 0 ? fieldHeight : Relief.High;
            if (field != null)
            {
                Controls.Add(field);
                InputBox ib = field as InputBox;
                Control target = ib != null ? (Control)ib.Box : field;
                if (target is ButtonBase)
                {
                    if (string.IsNullOrEmpty(target.AccessibleDescription) && Text.Length > 0) target.AccessibleDescription = Text + (this.note.Length > 0 ? ". " + this.note : "");
                }
                else
                {
                    if (string.IsNullOrEmpty(target.AccessibleName) && Text.Length > 0) target.AccessibleName = Text;
                    if (string.IsNullOrEmpty(target.AccessibleDescription) && this.note.Length > 0) target.AccessibleDescription = this.note;
                }
            }
            if (extra != null) Controls.Add(extra);
        }

        static int PadX { get { return UI.S(14); } }
        static int PadY { get { return UI.S(12); } }

        int TextWidth(int width) { return stacked ? Math.Max(UI.S(60), width - PadX * 2) : Math.Max(UI.S(80), width - PadX * 2 - fieldW - UI.S(20)); }

        int TitleH(int tw) { return Text.Length > 0 ? Fonts.Height(Text, Font, tw) : 0; }

        int TextBlock(int tw) { return Block(note, tw); }

        public Point TipAt { get { int tb = TextBlock(TextWidth(Width)); return new Point(PadX, (stacked ? PadY : (Height - tb) / 2) + tb); } }

        int Block(string t, int tw)
        {
            int h = TitleH(tw);
            if (t.Length > 0) h += (h > 0 ? UI.S(2) : 0) + Fonts.Height(t, Fonts.Note, tw);
            return h;
        }

        public int MeasureHeight(int width)
        {
            int tw = TextWidth(width), tb = TextBlock(tw);
            foreach (string s in room) if (s.Length > 0) tb = Math.Max(tb, TitleH(tw) + UI.S(2) + Fonts.Height(s, Fonts.Note, tw));
            if (stacked) return PadY + tb + (tb > 0 ? UI.S(10) : 0) + fieldH + PadY + UI.S(2);
            return Math.Max(Card.RowH, Math.Max(tb + PadY * 2, fieldH + UI.S(20)));
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Field == null) return;
            if (stacked)
            {
                int tb = TextBlock(TextWidth(Width));
                int y = PadY + tb + (tb > 0 ? UI.S(10) : 0);
                int ew = extra != null ? extra.Width : 0;
                int fw = Width - PadX * 2 - (extra != null ? ew + UI.S(8) : 0);
                Field.SetBounds(PadX, y, Math.Max(UI.S(40), fw), fieldH);
                if (extra != null) extra.SetBounds(PadX + fw + UI.S(8), y, ew, extra.Height);
            }
            else Field.SetBounds(Width - PadX - fieldW, (Height - fieldH) / 2, fieldW, fieldH);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : th.Card);
            int tw = TextWidth(Width);
            bool still = said == null || said.Still;
            int tb = still ? TextBlock(tw) : (int)Math.Round(said.Size(Block, false));
            int y = stacked ? PadY : (Height - tb) / 2;
            int h1 = TitleH(tw), at = y + h1 + (h1 > 0 ? UI.S(2) : 0);
            if (h1 > 0) Fonts.Draw(g, Text, Font, new Rectangle(PadX, y, tw, h1), Enabled ? th.Fore : th.MenuDisabled);
            if (still) { if (note.Length > 0) Fonts.Draw(g, note, Fonts.Note, new Rectangle(PadX, at, tw, Height), th.ChromeDim); return; }
            Color ground = Parent != null ? Parent.BackColor : th.Card;
            said.Paint(delegate(object o, float d)
            {
                float a = 1 - 2 * Math.Abs(d);
                if (a > 0 && ((string)o).Length > 0) Fonts.Draw(g, (string)o, Fonts.Note, new Rectangle(PadX, at + (int)Math.Round(d * UI.S(8)), tw, Height), Theme.Blend(ground, th.ChromeDim, a));
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && said != null) said.Dispose();
            base.Dispose(disposing);
        }
    }

    class KeysRow : Control, IRow, IThemed
    {
        Theme th;
        readonly List<string[]> combos = new List<string[]>();

        public void SetTheme(Theme t) { th = t; Invalidate(true); }

        public KeysRow(Theme t, string title, params string[] keys)
        {
            th = t;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Font = UI.Font;
            Text = title;
            foreach (string k in keys) combos.Add(k.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            AccessibleRole = AccessibleRole.StaticText;
            AccessibleName = title + ": " + string.Join(", ", keys).Replace(' ', '+');
        }

        public int MeasureHeight(int width) { return UI.S(40); }

        static int CapW(string k) { return Math.Max(UI.S(24), Fonts.Width(k, Fonts.Small) + UI.S(12)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : th.Card);
            int capH = UI.S(22);
            int total = 0;
            for (int c = 0; c < combos.Count; c++)
            {
                if (c > 0) total += UI.S(14);
                for (int k = 0; k < combos[c].Length; k++) total += CapW(combos[c][k]) + (k > 0 ? UI.S(4) : 0);
            }
            int x = Width - UI.S(14) - total;
            int y = (Height - capH) / 2;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(UI.S(14), 0, Math.Max(10, x - UI.S(26)), Height), th.Fore, Fonts.Line);
            for (int c = 0; c < combos.Count; c++)
            {
                if (c > 0) x += UI.S(14);
                for (int k = 0; k < combos[c].Length; k++)
                {
                    if (k > 0) x += UI.S(4);
                    int w = CapW(combos[c][k]);
                    Glyphs.Cap(g, th, new Rectangle(x, y, w, capH), combos[c][k], Fonts.Small);
                    x += w;
                }
            }
        }
    }

    class BulletRow : Control, IRow, IThemed
    {
        Theme th;
        readonly string glyph;

        public void SetTheme(Theme t) { th = t; Invalidate(true); }

        public BulletRow(Theme t, string glyph, string text)
        {
            th = t;
            this.glyph = glyph;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Font = UI.Font;
            Text = text;
            AccessibleRole = AccessibleRole.StaticText;
            AccessibleName = text;
        }

        static int TextX { get { return UI.S(42); } }

        public int MeasureHeight(int width) { return Math.Max(UI.S(34), Fonts.Height(Text, Font, width - TextX - UI.S(14)) + UI.S(14)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : th.Card);
            int tw = Width - TextX - UI.S(14);
            int h = Fonts.Height(Text, Font, tw);
            int y = (Height - h) / 2;
            int line = Fonts.Height("Ag", Font, 1000);
            Glyphs.Draw(glyph, g, new Rectangle(UI.S(14), y + (line - UI.S(16)) / 2, UI.S(16), UI.S(16)), th.Good);
            Fonts.Draw(g, Text, Font, new Rectangle(TextX, y, tw, h), th.Fore);
        }
    }

    class Segmented : Control, IThemed
    {
        Theme th;
        readonly string[] items;
        readonly Tween slide;
        int sel, hot = -1;
        readonly Glows glow;
        public event EventHandler SelectedIndexChanged;

        public void SetTheme(Theme t) { th = t; Invalidate(true); }

        public Segmented(Theme t, string[] list, int selected)
        {
            th = t;
            items = list;
            sel = Math.Max(0, Math.Min(list.Length - 1, selected));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Font = UI.Font;
            slide = new Tween(this, sel, Invalidate);
            glow = Glows.Hover(this);
        }

        public int SelectedIndex
        {
            get { return sel; }
            set { Pick(value, false); }
        }

        void Pick(int i, bool animate)
        {
            i = Math.Max(0, Math.Min(items.Length - 1, i));
            if (i == sel) return;
            sel = i;
            slide.To(sel, 240, animate && IsHandleCreated && Visible);
            AccessibilityNotifyClients(AccessibleEvents.Selection, sel);
            if (Focused) AccessibilityNotifyClients(AccessibleEvents.Focus, sel);
            if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }

        static int Inner { get { return UI.S(3); } }

        int SegW(int i) { return Fonts.Width(items[i], Fonts.Semi) + UI.S(30); }

        public int PreferredWidth
        {
            get
            {
                int w = Inner * 2;
                for (int i = 0; i < items.Length; i++) w += SegW(i);
                return w;
            }
        }

        Rectangle Seg(int i)
        {
            int extra = Math.Max(0, Width - PreferredWidth) / Math.Max(1, items.Length);
            int x = Inner;
            for (int k = 0; k < i; k++) x += SegW(k) + extra;
            return new Rectangle(x, Inner, SegW(i) + extra, Height - Inner * 2);
        }

        int IndexAt(Point p)
        {
            for (int i = 0; i < items.Length; i++)
            {
                Rectangle r = Seg(i);
                if (p.X >= r.Left && p.X < r.Right && p.Y >= 0 && p.Y < Height) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = IndexAt(e.Location);
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            if (h == hot) return;
            hot = h;
            glow.To(h < 0 ? null : items[h]);
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = -1; glow.To(null); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            int i = IndexAt(e.Location);
            if (i >= 0) Pick(i, true);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Left || k == Keys.Right || k == Keys.Home || k == Keys.End) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int n = sel;
            if (e.KeyCode == Keys.Left) n = sel - 1;
            else if (e.KeyCode == Keys.Right) n = sel + 1;
            else if (e.KeyCode == Keys.Home) n = 0;
            else if (e.KeyCode == Keys.End) n = items.Length - 1;
            else return;
            e.Handled = true;
            Pick(n, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : th.Card);
            int rad = UI.S(10);
            Glyphs.FillRound(g, th.Track, new Rectangle(0, 0, Width, Height), rad);
            if (th.HighContrast) Glyphs.DrawRound(g, th.Fore, new Rectangle(0, 0, Width - 1, Height - 1), rad);
            float pos = Math.Max(0f, Math.Min(items.Length - 1, slide.Value));
            int a = (int)Math.Floor(pos), b = Math.Min(items.Length - 1, a + 1);
            float f = pos - a;
            Rectangle ra = Seg(a), rb = Seg(b);
            RectangleF thumb = new RectangleF(ra.X + (rb.X - ra.X) * f, ra.Y, ra.Width + (rb.Width - ra.Width) * f, ra.Height);
            Color tf = th.HighContrast ? SystemColors.Highlight : th.Dark ? th.CtlHover : Color.White;
            if (th.Dark && !th.HighContrast) Relief.Fill(g, thumb, UI.S(7), tf, tf, Color.Empty, th.Shine);
            else Glyphs.FillRoundF(g, tf, thumb, UI.S(7));
            if (!th.Dark && !th.HighContrast)
            {
                SmoothingMode old = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath p = Glyphs.RoundF(new RectangleF(thumb.X + 0.5f, thumb.Y + 0.5f, thumb.Width - 1f, thumb.Height - 1f), UI.S(6)))
                using (Pen pen = new Pen(th.CtlBorder))
                    g.DrawPath(pen, p);
                g.SmoothingMode = old;
            }
            for (int i = 0; i < items.Length; i++)
            {
                bool s = i == sel;
                Color c = th.HighContrast ? (s ? SystemColors.HighlightText : th.Fore) : s ? th.Fore : Theme.Blend(th.ChromeDim, th.Fore, glow[items[i]]);
                TextRenderer.DrawText(g, items[i], s ? Fonts.Semi : Font, Seg(i), c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
            if (Focused && ShowFocusCues) Glyphs.Ring(g, th.Accent, new Rectangle(0, 0, Width, Height), rad, Glyphs.FocusWidth);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { slide.Dispose(); glow.Dispose(); }
            base.Dispose(disposing);
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Acc(this); }

        class Acc : ControlAccessibleObject
        {
            readonly Segmented o;
            public Acc(Segmented s) : base(s) { o = s; }
            public override AccessibleRole Role { get { return AccessibleRole.Grouping; } }
            public override string Value { get { return o.items[o.sel]; } set { } }
            public override int GetChildCount() { return o.items.Length; }
            public override AccessibleObject GetChild(int index) { return index >= 0 && index < o.items.Length ? new Part(o, this, index) : null; }
            public override AccessibleObject GetFocused() { return o.Focused ? GetChild(o.sel) : null; }
        }

        class Part : AccessibleObject
        {
            readonly Segmented o;
            readonly AccessibleObject parent;
            readonly int i;
            public Part(Segmented s, AccessibleObject p, int index) { o = s; parent = p; i = index; }
            public override string Name { get { return o.items[i]; } set { } }
            public override AccessibleRole Role { get { return AccessibleRole.RadioButton; } }
            public override AccessibleObject Parent { get { return parent; } }
            public override Rectangle Bounds { get { return o.RectangleToScreen(o.Seg(i)); } }
            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates s = AccessibleStates.Focusable | AccessibleStates.Selectable;
                    if (i == o.sel) s |= AccessibleStates.Checked | AccessibleStates.Selected | (o.Focused ? AccessibleStates.Focused : 0);
                    return s;
                }
            }
            public override string DefaultAction { get { return "Select"; } }
            public override void DoDefaultAction() { o.Pick(i, true); }
            public override void Select(AccessibleSelection how) { if ((how & AccessibleSelection.TakeSelection) != 0) DoDefaultAction(); }
        }
    }

    class NavList : Control, IThemed
    {
        Theme th;
        readonly List<string> titles = new List<string>();
        readonly List<string> glyphs = new List<string>();
        readonly Tween bar;
        readonly Glows glow;
        int sel = -1, hot = -1;
        public event EventHandler SelectedIndexChanged;

        public void SetTheme(Theme t) { th = t; BackColor = t.Chrome; Invalidate(true); }

        public NavList(Theme t)
        {
            th = t;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Font = UI.Font;
            BackColor = t.Chrome;
            bar = new Tween(this, 0f, Invalidate);
            glow = Glows.Hover(this);
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "Settings pages";
        }

        public void Add(string title, string glyph)
        {
            titles.Add(title);
            glyphs.Add(glyph);
            Invalidate();
        }

        public int SelectedIndex
        {
            get { return sel; }
            set { Pick(value, false); }
        }

        void Pick(int i, bool animate)
        {
            if (i < 0 || i >= titles.Count || i == sel) return;
            bool first = sel < 0;
            sel = i;
            bar.To(i, 260, animate && !first && IsHandleCreated && Visible);
            AccessibilityNotifyClients(AccessibleEvents.Selection, sel);
            if (Focused) AccessibilityNotifyClients(AccessibleEvents.Focus, sel);
            if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }

        static int ItemH { get { return UI.S(38); } }
        static int Gap { get { return UI.S(2); } }
        static int TopPad { get { return UI.S(12); } }

        Rectangle Item(int i) { return new Rectangle(UI.S(10), TopPad + i * (ItemH + Gap), Width - UI.S(20), ItemH); }

        int IndexAt(Point p)
        {
            for (int i = 0; i < titles.Count; i++) if (Item(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = IndexAt(e.Location);
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            if (h == hot) return;
            hot = h;
            glow.To(h < 0 ? null : titles[h]);
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = -1; glow.To(null); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int i = IndexAt(e.Location);
            if (i < 0) return;
            Focus();
            Pick(i, true);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Up || k == Keys.Down || k == Keys.Home || k == Keys.End) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int n;
            if (e.KeyCode == Keys.Up) n = Math.Max(0, sel - 1);
            else if (e.KeyCode == Keys.Down) n = Math.Min(titles.Count - 1, sel + 1);
            else if (e.KeyCode == Keys.Home) n = 0;
            else if (e.KeyCode == Keys.End) n = titles.Count - 1;
            else return;
            e.Handled = true;
            Pick(n, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            int rad = Relief.Round;
            if (sel >= 0)
            {
                Rectangle at = Item(0);
                at.Y = TopPad + (int)Math.Round(bar.Value * (ItemH + Gap));
                Relief.Fill(g, at, rad, th.SideSel, th.SideSel, th.Dark || th.HighContrast ? Color.Empty : th.Edge, th.Shine);
            }
            for (int i = 0; i < titles.Count; i++)
            {
                Rectangle r = Item(i);
                bool s = i == sel;
                if (!s) Glyphs.Hover(g, th, th.SideHover, r, rad, glow[titles[i]]);
                Color fg = th.HighContrast && s ? SystemColors.HighlightText : s ? th.Fore : th.ChromeFore;
                Rectangle gr = new Rectangle(r.X + UI.S(13), r.Y + (r.Height - UI.S(18)) / 2, UI.S(18), UI.S(18));
                Glyphs.Draw(glyphs[i], g, gr, th.HighContrast && s ? SystemColors.HighlightText : s ? th.Fore : th.ChromeDim);
                TextRenderer.DrawText(g, titles[i], s ? Fonts.Semi : Font, new Rectangle(r.X + UI.S(42), r.Y, r.Width - UI.S(48), r.Height), fg, Fonts.Line);
            }
            if (Focused && ShowFocusCues && sel >= 0) Glyphs.Ring(g, th.HighContrast ? SystemColors.HighlightText : th.Accent, Item(sel), rad, Glyphs.FocusWidth);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { bar.Dispose(); glow.Dispose(); }
            base.Dispose(disposing);
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Acc(this); }

        class Acc : ControlAccessibleObject
        {
            readonly NavList o;
            public Acc(NavList n) : base(n) { o = n; }
            public override AccessibleRole Role { get { return AccessibleRole.List; } }
            public override int GetChildCount() { return o.titles.Count; }
            public override AccessibleObject GetChild(int index) { return index >= 0 && index < o.titles.Count ? new Tab(o, this, index) : null; }
            public override AccessibleObject GetFocused() { return o.Focused && o.sel >= 0 ? GetChild(o.sel) : null; }
        }

        class Tab : AccessibleObject
        {
            readonly NavList o;
            readonly AccessibleObject parent;
            readonly int i;
            public Tab(NavList n, AccessibleObject p, int index) { o = n; parent = p; i = index; }
            public override string Name { get { return o.titles[i]; } set { } }
            public override AccessibleRole Role { get { return AccessibleRole.ListItem; } }
            public override AccessibleObject Parent { get { return parent; } }
            public override Rectangle Bounds { get { return o.RectangleToScreen(o.Item(i)); } }
            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates s = AccessibleStates.Focusable | AccessibleStates.Selectable;
                    if (i == o.sel) s |= AccessibleStates.Selected | (o.Focused ? AccessibleStates.Focused : 0);
                    return s;
                }
            }
            public override string DefaultAction { get { return "Switch"; } }
            public override void DoDefaultAction() { o.Pick(i, true); }
            public override void Select(AccessibleSelection how) { if ((how & AccessibleSelection.TakeSelection) != 0) DoDefaultAction(); }
        }
    }

    interface IThemed
    {
        void SetTheme(Theme t);
    }

    sealed class WheelRouter : IMessageFilter
    {
        static WheelRouter installed;

        public static void Install()
        {
            if (installed != null) return;
            installed = new WheelRouter();
            try { Application.AddMessageFilter(installed); } catch { }
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x020A) return false;
            TextBox box = Control.FromHandle(m.HWnd) as TextBox;
            if (box == null) return false;
            ScrollHost host = null;
            for (Control p = box.Parent; p != null && host == null; p = p.Parent) host = p as ScrollHost;
            if (host == null) return false;
            int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
            CueTextBox own = box as CueTextBox;
            if (own != null && own.CanScroll(delta)) return false;
            host.Wheel(delta);
            return true;
        }
    }

    sealed class FontCare : IMessageFilter
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        sealed class Shape
        {
            public int Height, Width, Escapement, Orientation, Weight;
            public byte Italic, Underline, StrikeOut, CharSet, OutPrecision, ClipPrecision, Quality, PitchAndFamily;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 32)] public string Face;
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "GetObjectW")] static extern int GetObject(IntPtr h, int size, [System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] Shape shape);

        static readonly Type store = typeof(TextRenderer).Assembly.GetType("System.Windows.Forms.Internal.WindowsGraphicsCacheManager");
        static readonly System.Reflection.FieldInfo kept = store == null ? null : store.GetField("windowsFontCache", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        static System.Reflection.PropertyInfo font, handle, face, height;
        static readonly Shape shape = new Shape();
        static bool installed, mended, off;
        static int last;

        public static void Install()
        {
            if (installed || kept == null) return;
            installed = true;
            try { Application.AddMessageFilter(new FontCare()); } catch (Exception) { }
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg == 0x000F) Mend();
            return false;
        }

        public static int Lost()
        {
            System.Collections.IList l = kept == null ? null : kept.GetValue(null) as System.Collections.IList;
            int n = 0;
            for (int i = 0; l != null && i < l.Count; i++)
            {
                object pair = l[i];
                if (font == null) font = pair.GetType().GetProperty("Value");
                object one = font.GetValue(pair, null);
                if (one == null) continue;
                if (handle == null)
                {
                    face = one.GetType().GetProperty("Name");
                    height = one.GetType().GetProperty("LogFontHeight");
                    handle = one.GetType().GetProperty("Hfont");
                }
                if (GetObject((IntPtr)handle.GetValue(one, null), 92, shape) == 0 || shape.Height != (int)height.GetValue(one, null) || shape.Face != (string)face.GetValue(one, null)) n++;
            }
            return n;
        }

        public static void Mend()
        {
            if (off || mended && unchecked(Environment.TickCount - last) < 1000) return;
            try
            {
                if (Lost() == 0) return;
                kept.SetValue(null, null);
                mended = true;
                last = Environment.TickCount;
                foreach (Form f in new List<Form>(System.Linq.Enumerable.Cast<Form>(Application.OpenForms))) if (!f.InvokeRequired) f.Invalidate(true);
            }
            catch (Exception) { off = true; }
        }
    }

    class ScrollHost : Control, IThemed
    {
        Theme th;
        public readonly Panel Content = new Panel();
        readonly Tween glide;
        int contentH, target;
        bool dragging, barHover;
        int dragOffset;

        public void SetTheme(Theme t) { th = t; BackColor = t.Chrome; Content.BackColor = t.Chrome; Fade(); Invalidate(true); }

        readonly EdgeFade high = Halo.Possible ? new EdgeFade(true) : null, low = Halo.Possible ? new EdgeFade(false) : null;

        void Fade()
        {
            if (low == null || th.HighContrast) return;
            int h = UI.S(26), w = Math.Max(1, Width - BarW);
            bool above = Offset > 0, below = Offset < Max;
            if (above) high.Set(BackColor, new Rectangle(0, 0, w, h));
            if (below) low.Set(BackColor, new Rectangle(0, Height - h, w, h));
            if (high.Visible != above) high.Visible = above;
            if (low.Visible != below) low.Visible = below;
        }

        public ScrollHost(Theme t)
        {
            th = t;
            glide = new Tween(this, 0f, Apply);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = t.Chrome;
            Content.BackColor = t.Chrome;
            if (low != null) { Controls.Add(high); Controls.Add(low); }
            Controls.Add(Content);
            WheelRouter.Install();
        }

        public static int BarW { get { return UI.S(12); } }

        public int ContentHeight
        {
            get { return contentH; }
            set { contentH = Math.Max(0, value); target = Clamp(target); glide.To(target, 0, false); }
        }

        int Max { get { return Math.Max(0, contentH - Height); } }
        int Clamp(int y) { return Math.Max(0, Math.Min(Max, y)); }
        public int Offset { get { return (int)Math.Round(glide.Value); } }

        void Apply()
        {
            Content.SetBounds(0, -Offset, Math.Max(1, Width - BarW), Math.Max(Height, contentH));
            Fade();
            Invalidate(new Rectangle(Width - BarW, 0, BarW, Height));
        }

        public void ScrollTo(int y, bool animate)
        {
            target = Clamp(y);
            glide.To(target, 140, animate);
        }

        public void Reveal(Control c)
        {
            if (c == null || !Content.Contains(c)) return;
            Rectangle r = Content.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
            int margin = UI.S(16);
            int y = target;
            if (r.Top - margin < y) y = r.Top - margin;
            else if (r.Bottom + margin > y + Height) y = Math.Min(r.Top - margin, r.Bottom + margin - Height);
            if (y != target) ScrollTo(y, true);
        }

        public void Watch(Control root)
        {
            foreach (Control c in root.Controls)
            {
                if (c.TabStop || c is TextBoxBase) c.Enter += delegate (object o, EventArgs e) { if (Control.MouseButtons == MouseButtons.None) Reveal((Control)o); };
                if (c.HasChildren) Watch(c);
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (glide == null) return;
            target = Clamp(target);
            glide.To(target, 0, false);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Wheel(e.Delta);
        }

        readonly WheelAcc wheel = new WheelAcc();

        public void Wheel(int delta)
        {
            if (Max == 0) return;
            int px = wheel.Take(delta, UI.S(56));
            if (px != 0) ScrollTo(target - px, true);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (dragging && !Capture) { dragging = false; barHover = false; Invalidate(); }
        }

        Rectangle Thumb()
        {
            if (Max == 0 || Height <= 0) return Rectangle.Empty;
            int len = Math.Max(UI.S(28), (int)((long)Height * Height / Math.Max(1, contentH)));
            int y = (int)((long)(Height - len) * Offset / Math.Max(1, Max));
            return new Rectangle(Width - BarW, y, BarW, len);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
            {
                Rectangle t = Thumb();
                int range = Math.Max(1, Height - t.Height);
                ScrollTo((int)((long)(e.Y - dragOffset) * Max / range), false);
                return;
            }
            bool h = e.X >= Width - BarW && Max > 0;
            if (h != barHover) { barHover = h; Invalidate(new Rectangle(Width - BarW, 0, BarW, Height)); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!dragging && barHover) { barHover = false; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || e.X < Width - BarW || Max == 0) return;
            Rectangle t = Thumb();
            if (t.Contains(e.Location)) { dragging = true; dragOffset = e.Y - t.Y; Capture = true; }
            else ScrollTo(target + (e.Y < t.Y ? -Height : Height) * 9 / 10, true);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging) return;
            dragging = false;
            Capture = false;
            barHover = e.X >= Width - BarW;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Rectangle t = Thumb();
            if (t.IsEmpty) return;
            bool wide = barHover || dragging;
            int w = wide ? UI.S(8) : UI.S(4);
            Rectangle r = new Rectangle(Width - UI.S(3) - w, t.Y + UI.S(2), w, t.Height - UI.S(4));
            Glyphs.FillRound(g, wide ? th.ThumbHover : th.Thumb, r, w / 2);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) glide.Dispose();
            base.Dispose(disposing);
        }
    }

    class Choice
    {
        public string Title = "", Note = "", Badge = "";
    }

    class ThemedCombo : Control, IThemed
    {
        readonly List<Choice> items = new List<Choice>();
        Theme th;
        int sel = -1;
        readonly Glows glow;
        readonly Drum drum;
        ChoicePopup popup;
        int closedTick = Environment.TickCount - 100000;
        public bool NotesBelow;
        public event EventHandler SelectedIndexChanged;

        public void SetTheme(Theme t) { th = t; Invalidate(true); }

        public ThemedCombo(Theme t, string[] list, int selected)
        {
            th = t;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = UI.Font;
            glow = Glows.Hover(this);
            AccessibleRole = AccessibleRole.ComboBox;
            if (list != null)
                foreach (string s in list)
                {
                    Choice c = new Choice();
                    c.Title = s ?? "";
                    items.Add(c);
                }
            if (selected >= 0 && selected < items.Count) sel = selected;
            drum = new Drum(this, Invalidate);
            drum.Turn(SelectedText, 1, false);
        }

        public void TakeOver(ThemedCombo from) { drum.Take(from.drum); drum.Turn(SelectedText, 1, true); }

        public void SetItems(string[] list, int selected)
        {
            string had = SelectedText;
            items.Clear();
            foreach (string name in list)
            {
                Choice c = new Choice();
                c.Title = name ?? "";
                items.Add(c);
            }
            sel = selected >= 0 && selected < items.Count ? selected : -1;
            if (SelectedText != had) drum.Turn(SelectedText, 1, true);
        }

        public void SetNote(int i, string note) { if (i >= 0 && i < items.Count) items[i].Note = note ?? ""; }
        public void SetBadge(int i, string badge) { if (i >= 0 && i < items.Count) items[i].Badge = badge ?? ""; }

        public int SelectedIndex
        {
            get { return sel; }
            set
            {
                int v = value >= 0 && value < items.Count ? value : -1;
                if (v == sel) return;
                int way = v - sel;
                sel = v;
                drum.Turn(SelectedText, way, true);
                AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public string SelectedText { get { return sel >= 0 ? items[sel].Title : ""; } }

        public int PreferredWidth
        {
            get
            {
                int w = 0;
                foreach (Choice c in items) w = Math.Max(w, Fonts.Width(c.Title, Font));
                return w + UI.S(12) + UI.S(38);
            }
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new ComboAccessible(this); }

        class ComboAccessible : Control.ControlAccessibleObject
        {
            readonly ThemedCombo c;
            public ComboAccessible(ThemedCombo owner) : base(owner) { c = owner; }
            public override AccessibleRole Role { get { return AccessibleRole.ComboBox; } }
            public override string Value { get { return c.SelectedText; } set { } }
            public override string DefaultAction { get { return "Open"; } }
            public override void DoDefaultAction() { c.ShowList(); }
            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates s = base.State | AccessibleStates.HasPopup;
                    s |= c.popup != null ? AccessibleStates.Expanded : AccessibleStates.Collapsed;
                    return s;
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); glow.On = true; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); glow.On = false; }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            if (popup != null) { popup.Close(); return; }
            if (unchecked(Environment.TickCount - closedTick) < 300) return;
            ShowList();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if ((keyData & Keys.Control) != 0) return base.IsInputKey(keyData);
            if ((keyData & Keys.Alt) != 0) return k == Keys.Down || k == Keys.Up || base.IsInputKey(keyData);
            if (k == Keys.Up || k == Keys.Down || k == Keys.Home || k == Keys.End || k == Keys.PageUp || k == Keys.PageDown || k == Keys.Space || k == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (items.Count == 0 || e.Control) return;
            if (e.Alt)
            {
                if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up) { ShowList(); e.Handled = e.SuppressKeyPress = true; }
                return;
            }
            if (e.Shift && e.KeyCode != Keys.Down && e.KeyCode != Keys.Up) return;
            if (e.KeyCode == Keys.F4 || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { ShowList(); e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.PageDown) { SelectedIndex = Math.Min(items.Count - 1, sel + 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.PageUp) { SelectedIndex = Math.Max(0, sel - 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Home) { SelectedIndex = 0; e.Handled = true; }
            else if (e.KeyCode == Keys.End) { SelectedIndex = items.Count - 1; e.Handled = true; }
        }

        public void ShowList()
        {
            if (items.Count == 0 || !Enabled || popup != null) return;
            ChoicePopup p = new ChoicePopup(th, items, sel, NotesBelow, Width);
            popup = p;
            p.Picked += delegate (int i) { SelectedIndex = i; };
            p.Closed += delegate (object o, ToolStripDropDownClosedEventArgs e)
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked && IsHandleCreated && ClientRectangle.Contains(PointToClient(Control.MousePosition)))
                    closedTick = Environment.TickCount;
                popup = null;
                Invalidate();
                AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
                if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(delegate { p.Dispose(); }));
            };
            Invalidate();
            bool wide = p.Width > Width;
            int gap = UI.S(4), below = int.MaxValue, above = 0;
            try
            {
                Rectangle wa = Screen.FromControl(this).WorkingArea;
                below = wa.Bottom - PointToScreen(new Point(0, Height + gap)).Y;
                above = PointToScreen(Point.Empty).Y - gap - wa.Top;
            }
            catch { }
            bool up = p.Height > below && above > below;
            p.LimitHeight(Math.Max(UI.S(120), (up ? above : below) - UI.S(8)));
            if (up) p.Show(this, new Point(wide ? Width : 0, -gap), wide ? ToolStripDropDownDirection.AboveLeft : ToolStripDropDownDirection.AboveRight);
            else if (wide) p.Show(this, new Point(Width, Height + gap), ToolStripDropDownDirection.BelowLeft);
            else p.Show(this, new Point(0, Height + gap));
            AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color bg = Parent != null ? Parent.BackColor : th.Card;
            g.Clear(bg);
            int rad = Relief.Round;
            bool open = popup != null;
            Color fill = !Enabled ? Theme.Blend(bg, th.Ctl, 0.5) : open ? th.CtlHover : Theme.Blend(th.Ctl, th.CtlHover, glow.Value);
            Color line = !Enabled ? Theme.Blend(bg, th.CtlBorder, 0.6) : open ? th.Accent : th.CtlBorder;
            Relief.Fill(g, new Rectangle(0, 0, Width, Height), rad, fill, fill, th.HighContrast || !th.Dark ? line : Color.Empty, th.Shine);
            int arrowW = UI.S(34);
            Rectangle tr = new Rectangle(UI.S(12), 0, Math.Max(1, Width - UI.S(12) - arrowW), Height);
            Color ink = Enabled ? th.Fore : th.MenuDisabled;
            if (drum.Still) TextRenderer.DrawText(g, SelectedText, Font, tr, ink, Fonts.Line);
            else
            {
                Rectangle inner = new Rectangle(tr.X, UI.S(2), tr.Width, Height - UI.S(4));
                g.SetClip(inner);
                drum.Paint(delegate(object o, float d)
                {
                    TextRenderer.DrawText(g, (string)o, Font, new Rectangle(tr.X, (int)Math.Round(d * (Font.Height + UI.S(4))), tr.Width, Height), Theme.Blend(fill, ink, 1 - Math.Abs(d)), Fonts.Line | TextFormatFlags.PreserveGraphicsClipping);
                });
                Drum.Edges(g, inner, (inner.Height - Font.Height) / 2, fill);
                g.ResetClip();
            }
            Glyphs.Chevron(g, new Rectangle(Width - arrowW, 0, arrowW - UI.S(6), Height), Enabled ? th.ChromeDim : th.MenuDisabled, UI.S(4), open);
            if (Focused && ShowFocusCues && !open) Glyphs.Ring(g, th.Accent, new Rectangle(0, 0, Width, Height), rad, Glyphs.FocusWidth);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { glow.Dispose(); drum.Dispose(); }
            if (disposing && popup != null)
            {
                ChoicePopup p = popup;
                popup = null;
                try { p.Close(); } catch { }
                try { p.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }

    class ChoicePopup : ToolStripDropDown
    {
        readonly ChoiceList list;
        public event Action<int> Picked;

        public ChoicePopup(Theme t, List<Choice> items, int selected, bool below, int minWidth)
        {
            list = new ChoiceList(t, items, selected, below);
            Menus.Track(this);
            Func<Theme> now = delegate { return t; };
            new PopupSkin(this, now);
            AutoSize = false;
            Padding = Padding.Empty;
            Margin = Padding.Empty;
            BackColor = t.MenuBack;
            Size sz = list.Measure(minWidth);
            list.Size = sz;
            ToolStripControlHost host = new ToolStripControlHost(list);
            host.AutoSize = false;
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            host.Size = sz;
            Items.Add(host);
            Size = sz;
            list.Picked += delegate (int i)
            {
                Close();
                if (Picked != null) Picked(i);
            };
            list.Cancelled += delegate { Close(); };
        }

        protected override void OnClosing(ToolStripDropDownClosingEventArgs e)
        {
            if (e.CloseReason == ToolStripDropDownCloseReason.Keyboard && list.Filterable && list.ClearFilter()) { e.Cancel = true; return; }
            base.OnClosing(e);
        }

        public void MakeFilterable(int minWidth)
        {
            list.Filterable = true;
            Size sz = list.Measure(minWidth);
            list.Size = sz;
            foreach (ToolStripItem it in Items) it.Size = sz;
            Size = sz;
        }

        public void LimitHeight(int h)
        {
            if (h <= 0 || h >= Height) return;
            list.Height = h;
            foreach (ToolStripItem it in Items) it.Size = new Size(it.Width, h);
            Size = new Size(Width, h);
            list.CenterHot();
        }

        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            list.Focus();
        }
    }

    class ChoiceList : Control
    {
        readonly Theme th;
        readonly List<Choice> items;
        readonly bool below;
        readonly int sel;
        int hot, scroll;
        public event Action<int> Picked;
        public event EventHandler Cancelled;
        Tween slide;
        bool filterable;
        string query = "";
        List<int> view;
        readonly Timer blink = new Timer();
        bool caretOn = true;

        public ChoiceList(Theme t, List<Choice> list, int selected, bool notesBelow)
        {
            th = t;
            items = list;
            sel = selected;
            hot = selected >= 0 ? selected : 0;
            below = notesBelow;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Font = UI.Font;
            BackColor = t.MenuBack;
            blink.Interval = Math.Max(200, SystemInformation.CaretBlinkTime);
            blink.Tick += delegate { caretOn = !caretOn; Invalidate(SearchRect()); };
        }

        Rectangle SearchRect() { return new Rectangle(0, 0, Width, ListTop); }

        int Bare(string s) { return TextRenderer.MeasureText(s, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width; }

        void Blink()
        {
            caretOn = true;
            blink.Stop();
            if (filterable && Focused && SystemInformation.CaretBlinkTime > 0) blink.Start();
            if (filterable) Invalidate(SearchRect());
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Blink(); }

        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Blink(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { blink.Dispose(); if (bar != null) bar.Dispose(); }
            base.Dispose(disposing);
        }

        public bool Filterable
        {
            get { return filterable; }
            set { filterable = value; Blink(); Invalidate(); }
        }

        static int Pad { get { return UI.S(6); } }
        static int SearchH { get { return UI.S(40); } }
        int ListTop { get { return Pad + (filterable ? SearchH : 0); } }

        int Count { get { return view == null ? items.Count : view.Count; } }
        int ItemAt(int pos) { return view == null ? pos : view[pos]; }

        int RowH(int pos) { return below && items[ItemAt(pos)].Note.Length > 0 ? UI.S(50) : UI.S(34); }

        int ContentH
        {
            get
            {
                int h = ListTop + Pad;
                for (int i = 0; i < Count; i++) h += RowH(i);
                return h;
            }
        }

        int FullH
        {
            get
            {
                int h = Pad * 2 + (filterable ? SearchH : 0);
                for (int i = 0; i < items.Count; i++) h += below && items[i].Note.Length > 0 ? UI.S(50) : UI.S(34);
                return h;
            }
        }

        int MaxScroll { get { return Math.Max(0, ContentH - Height); } }

        Grip bar;

        Grip Bar
        {
            get
            {
                if (bar == null) bar = new Grip(this, delegate { return new Rectangle(Width - UI.S(10), ListTop, UI.S(10), Math.Max(0, Height - ListTop - Pad)); }, delegate { return MaxScroll; }, delegate { return Height - ListTop; }, delegate { return scroll; }, delegate(int y) { scroll = Math.Max(0, Math.Min(MaxScroll, y)); }) { Slim = true };
                return bar;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Bar.Down(e); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Bar.Leave(); }

        static int BadgeW(string b) { return Fonts.Width(b, Fonts.Small) + UI.S(12); }

        public Size Measure(int minWidth)
        {
            int w = 0;
            for (int i = 0; i < items.Count; i++)
            {
                Choice c = items[i];
                int line = Fonts.Width(c.Title, i == sel ? Fonts.Semi : Font) + (c.Badge.Length > 0 ? UI.S(8) + BadgeW(c.Badge) : 0);
                if (c.Note.Length > 0)
                {
                    int nw = Fonts.Width(c.Note, Fonts.Note);
                    line = below ? Math.Max(line, nw) : line + UI.S(28) + nw;
                }
                w = Math.Max(w, line);
            }
            w += Pad * 2 + UI.S(18) + UI.S(16);
            int maxW = UI.S(filterable ? 600 : 520);
            int maxH = UI.S(420);
            try { maxH = Math.Max(UI.S(200), Screen.FromPoint(Control.MousePosition).WorkingArea.Height * 6 / 10); } catch { }
            return new Size(Math.Min(maxW, Math.Max(minWidth, w)), Math.Min(maxH, FullH));
        }

        Rectangle RowRect(int pos)
        {
            int y = ListTop - scroll;
            for (int k = 0; k < pos; k++) y += RowH(k);
            return new Rectangle(Pad, y, Width - Pad * 2, RowH(pos));
        }

        int IndexAt(Point p)
        {
            if (p.Y < ListTop) return -1;
            for (int i = 0; i < Count; i++) if (RowRect(i).Contains(p)) return i;
            return -1;
        }

        void SetHot(int i)
        {
            if (i < 0 || i >= Count || i == hot) return;
            hot = i;
            Rectangle r = RowRect(i);
            if (r.Top < ListTop) scroll = Math.Max(0, scroll - (ListTop - r.Top));
            else if (r.Bottom > Height - Pad) scroll = Math.Min(MaxScroll, scroll + r.Bottom - (Height - Pad));
            Invalidate();
            AccessibilityNotifyClients(AccessibleEvents.Focus, hot);
            AccessibilityNotifyClients(AccessibleEvents.Selection, hot);
        }

        public void Pick(int pos)
        {
            if (pos >= 0 && pos < Count && Picked != null) Picked(ItemAt(pos));
        }

        public static bool Matches(Choice c, string query)
        {
            string hay = (c.Title + " " + c.Note + " " + c.Badge).ToLowerInvariant();
            foreach (string w in (query ?? "").ToLowerInvariant().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (hay.IndexOf(w, StringComparison.Ordinal) < 0) return false;
            return true;
        }

        int clearedAt = Environment.TickCount - 100000;
        bool clearEcho;

        public bool ClearFilter()
        {
            bool echo = clearEcho;
            clearEcho = false;
            if (echo && filterable && query.Length == 0 && unchecked(Environment.TickCount - clearedAt) < 400) return true;
            if (!filterable || query.Length == 0) return false;
            SetQuery("");
            clearedAt = Environment.TickCount;
            clearEcho = true;
            return true;
        }

        void SetQuery(string q)
        {
            query = q ?? "";
            if (query.Trim().Length == 0) view = null;
            else
            {
                view = new List<int>();
                for (int i = 0; i < items.Count; i++) if (Matches(items[i], query)) view.Add(i);
            }
            hot = 0;
            if (view == null && sel >= 0) hot = sel;
            else if (view != null) { int at = view.IndexOf(sel); if (at >= 0) hot = at; }
            scroll = 0;
            CenterHot();
            Blink();
            Invalidate();
            AccessibilityNotifyClients(AccessibleEvents.Reorder, -1);
        }

        bool revealed;

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (revealed) return;
            CenterHot();
        }

        public void CenterHot()
        {
            if (Height <= 0 || hot < 0 || hot >= Count) return;
            revealed = true;
            int y = 0;
            for (int k = 0; k < hot; k++) y += RowH(k);
            scroll = Math.Max(0, Math.Min(MaxScroll, y - (Height - ListTop - RowH(hot)) / 2));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Bar.Move(e)) { Cursor = Cursors.Default; return; }
            int i = IndexAt(e.Location);
            Cursor = i >= 0 ? Cursors.Hand : SearchRect().Contains(e.Location) ? Cursors.IBeam : Cursors.Default;
            if (i >= 0 && i != hot) { hot = i; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (Bar.Up() || e.Button != MouseButtons.Left) return;
            int i = IndexAt(e.Location);
            if (i >= 0) Pick(i);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (MaxScroll == 0) return;
            scroll = Math.Max(0, Math.Min(MaxScroll, scroll - wheel.Take(e.Delta, UI.S(34))));
            Invalidate();
        }

        readonly WheelAcc wheel = new WheelAcc();

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if ((keyData & Keys.Alt) != 0) return k == Keys.F4 || k == Keys.Up || k == Keys.Down || base.IsInputKey(keyData);
            if ((keyData & Keys.Control) != 0) return base.IsInputKey(keyData);
            if (k == Keys.Up || k == Keys.Down || k == Keys.Home || k == Keys.End || k == Keys.PageUp || k == Keys.PageDown || k == Keys.Enter || k == Keys.Space || k == Keys.Escape || k == Keys.Tab || k == Keys.Back) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Alt)
            {
                if (e.KeyCode == Keys.F4 || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
                {
                    if (Cancelled != null) Cancelled(this, EventArgs.Empty);
                    e.Handled = e.SuppressKeyPress = true;
                }
                return;
            }
            if (e.Control)
            {
                if (filterable && e.KeyCode == Keys.V)
                {
                    string clip = "";
                    try { clip = Clipboard.GetText(); } catch { }
                    clip = clip.Replace("\r", " ").Replace("\n", " ").Trim();
                    if (clip.Length > 0) SetQuery((query + clip).Substring(0, Math.Min(80, (query + clip).Length)));
                    e.Handled = e.SuppressKeyPress = true;
                }
                else if (filterable && e.KeyCode == Keys.Back && query.Length > 0) { SetQuery(""); e.Handled = e.SuppressKeyPress = true; }
                return;
            }
            switch (e.KeyCode)
            {
                case Keys.Down: SetHot(Math.Min(Count - 1, hot + 1)); break;
                case Keys.Up: SetHot(Math.Max(0, hot - 1)); break;
                case Keys.PageDown: case Keys.End: SetHot(Count - 1); break;
                case Keys.PageUp: case Keys.Home: SetHot(0); break;
                case Keys.Enter: case Keys.Tab: Pick(hot); break;
                case Keys.Space:
                    if (filterable && query.Length > 0) return;
                    Pick(hot);
                    break;
                case Keys.Back:
                    if (!filterable || query.Length == 0) return;
                    SetQuery(query.Substring(0, query.Length - 1));
                    break;
                case Keys.Escape:
                    if (ClearFilter()) break;
                    if (Cancelled != null) Cancelled(this, EventArgs.Empty);
                    break;
                default: return;
            }
            e.Handled = e.SuppressKeyPress = true;
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (char.IsControl(e.KeyChar)) return;
            if (filterable)
            {
                if (query.Length < 80 && !(e.KeyChar == ' ' && query.Length == 0)) SetQuery(query + e.KeyChar);
                e.Handled = true;
                return;
            }
            if (items.Count == 0) return;
            string k = e.KeyChar.ToString();
            for (int n = 1; n <= items.Count; n++)
            {
                int i = (hot + n) % items.Count;
                if (Program.Regional.CompareInfo.IsPrefix(items[i].Title, k, System.Globalization.CompareOptions.IgnoreCase)) { SetHot(i); break; }
            }
            e.Handled = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(th.MenuBack);
            if (hot >= 0 && hot < Count)
            {
                Rectangle on = RowRect(hot);
                int want = on.Y + scroll;
                if (slide == null) slide = new Tween(this, want, Invalidate);
                else if (slide.Target != want) slide.To(want, 160, !th.HighContrast);
                on.Y = (int)Math.Round(slide.Value) - scroll;
                Glyphs.FillRound(g, th.MenuHover, on, Relief.Round);
            }
            for (int pos = 0; pos < Count; pos++)
            {
                Rectangle r = RowRect(pos);
                if (r.Bottom < ListTop || r.Top > Height) continue;
                int i = ItemAt(pos);
                Choice c = items[i];
                bool hc = th.HighContrast && pos == hot;
                if (i == sel && !th.HighContrast)
                {
                    Glyphs.Draw("check", g, new Rectangle(r.Right - UI.S(28), r.Y, UI.S(18), r.Height), th.Dark ? th.Good : th.Accent);
                }
                Color fore = hc ? th.MenuHoverFore : th.MenuFore;
                Color dim = hc ? th.MenuHoverFore : th.ChromeDim;
                int x = r.X + UI.S(14);
                int titleH = Fonts.Height("Ag", Font, 1000);
                int noteH = Fonts.Height("Ag", Fonts.Note, 1000);
                bool twoLine = below && c.Note.Length > 0;
                int ty = twoLine ? r.Y + (r.Height - titleH - noteH - UI.S(2)) / 2 : r.Y + (r.Height - titleH) / 2;
                int right = r.Right - UI.S(i == sel ? 34 : 12);
                int noteW = 0;
                if (!twoLine && c.Note.Length > 0)
                {
                    int want = Fonts.Width(c.Note, Fonts.Note);
                    int room = right - x - Fonts.Width(c.Title, i == sel ? Fonts.Semi : Font) - UI.S(20) - (c.Badge.Length > 0 ? BadgeW(c.Badge) + UI.S(8) : 0);
                    noteW = Math.Min(want, Math.Max(room, (right - x) / 2));
                }
                int titleMax = right - x - (noteW > 0 ? noteW + UI.S(20) : 0) - (c.Badge.Length > 0 ? BadgeW(c.Badge) + UI.S(8) : 0);
                int tw = Math.Min(Fonts.Width(c.Title, i == sel ? Fonts.Semi : Font), Math.Max(UI.S(20), titleMax));
                TextRenderer.DrawText(g, c.Title, i == sel ? Fonts.Semi : Font, new Rectangle(x, ty, tw + UI.S(2), titleH), fore, Fonts.Line);
                if (c.Badge.Length > 0)
                {
                    int bw = BadgeW(c.Badge), bh = UI.S(18);
                    Rectangle br = new Rectangle(x + tw + UI.S(8), ty + (titleH - bh) / 2, bw, bh);
                    Color bf = th.HighContrast ? th.MenuBack : Theme.Blend(th.MenuBack, th.Accent, th.Dark ? 0.24 : 0.12);
                    Color bt = th.HighContrast ? fore : th.Dark ? Theme.Blend(th.Accent, Color.White, 0.35) : Theme.Blend(th.Accent, Color.Black, 0.2);
                    Glyphs.FillRound(g, bf, br, bh / 2);
                    if (th.HighContrast) Glyphs.DrawRound(g, fore, new Rectangle(br.X, br.Y, br.Width - 1, br.Height - 1), bh / 2);
                    TextRenderer.DrawText(g, c.Badge, Fonts.Small, br, bt, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }
                if (twoLine)
                    TextRenderer.DrawText(g, c.Note, Fonts.Note, new Rectangle(x, ty + titleH + UI.S(2), right - x, noteH), dim, Fonts.Line);
                else if (noteW > 0)
                    TextRenderer.DrawText(g, c.Note, Fonts.Note, new Rectangle(right - noteW, r.Y, noteW, r.Height), dim, Fonts.Line | TextFormatFlags.Right);
            }
            if (filterable)
            {
                using (SolidBrush b = new SolidBrush(th.MenuBack)) g.FillRectangle(b, 0, 0, Width, ListTop);
                Rectangle box = new Rectangle(Pad, Pad, Width - Pad * 2, SearchH - UI.S(8));
                bool focused = Focused;
                Glyphs.FillRound(g, th.Well, box, UI.S(8));
                Glyphs.DrawRound(g, focused ? th.Accent : th.WellBorder, new Rectangle(box.X, box.Y, box.Width - 1, box.Height - 1), UI.S(8));
                Glyphs.Draw("search", g, new Rectangle(box.X + UI.S(10), box.Y + (box.Height - UI.S(16)) / 2, UI.S(16), UI.S(16)), th.ChromeDim);
                Rectangle tr = new Rectangle(box.X + UI.S(34), box.Y, box.Width - UI.S(44), box.Height);
                Rectangle tt = new Rectangle(tr.X + UI.S(3), tr.Y, tr.Width - UI.S(3), tr.Height);
                int caretX = tt.X;
                if (query.Length == 0) TextRenderer.DrawText(g, "Type to filter " + items.Count + " models", Font, tt, th.ChromeDim, Fonts.Line | TextFormatFlags.NoPadding);
                else
                {
                    TextRenderer.DrawText(g, query, Font, tt, th.Fore, Fonts.Line | TextFormatFlags.NoPadding);
                    caretX = tt.X + Math.Min(Bare(query + "x") - Bare("x"), tt.Width - UI.S(2));
                }
                if (focused && caretOn)
                {
                    int ch = Fonts.Height("Ag", Font, 1000);
                    using (SolidBrush cb = new SolidBrush(th.Fore)) g.FillRectangle(cb, caretX, box.Y + (box.Height - ch) / 2, Glyphs.CaretWidth, ch);
                }
                if (Count == 0) Fonts.Draw(g, "No model matches “" + query.Trim() + "”. Backspace changes the filter.", Fonts.Note, new Rectangle(Pad + UI.S(14), ListTop + UI.S(8), Width - Pad * 2 - UI.S(28), UI.S(40)), th.ChromeDim);
            }
            Bar.Paint(g, th, true);
            if (!Halo.Possible)
                using (Pen p = new Pen(th.Border))
                    g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new ListAcc(this); }

        class ListAcc : ControlAccessibleObject
        {
            readonly ChoiceList o;
            public ListAcc(ChoiceList l) : base(l) { o = l; }
            public override AccessibleRole Role { get { return AccessibleRole.List; } }
            public override string Name { get { return o.filterable ? (o.query.Length > 0 ? "Models matching " + o.query : "Models, type to filter") : base.Name; } set { } }
            public override int GetChildCount() { return o.Count; }
            public override AccessibleObject GetChild(int index) { return index >= 0 && index < o.Count ? new ItemAcc(o, this, index) : null; }
            public override AccessibleObject GetFocused() { return o.hot >= 0 && o.hot < o.Count ? GetChild(o.hot) : null; }
            public override AccessibleObject GetSelected() { return GetFocused(); }
        }

        class ItemAcc : AccessibleObject
        {
            readonly ChoiceList o;
            readonly AccessibleObject parent;
            readonly int pos;
            public ItemAcc(ChoiceList l, AccessibleObject p, int index) { o = l; parent = p; pos = index; }
            public override string Name
            {
                get
                {
                    if (pos >= o.Count) return "";
                    Choice c = o.items[o.ItemAt(pos)];
                    string s = c.Title;
                    if (c.Badge.Length > 0) s += ", " + c.Badge;
                    if (c.Note.Length > 0) s += ", " + c.Note;
                    return s;
                }
                set { }
            }
            public override AccessibleRole Role { get { return AccessibleRole.ListItem; } }
            public override AccessibleObject Parent { get { return parent; } }
            public override Rectangle Bounds { get { return pos < o.Count ? o.RectangleToScreen(o.RowRect(pos)) : Rectangle.Empty; } }
            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates s = AccessibleStates.Focusable | AccessibleStates.Selectable;
                    if (pos == o.hot) s |= AccessibleStates.Focused | AccessibleStates.Selected;
                    if (pos < o.Count && o.ItemAt(pos) == o.sel) s |= AccessibleStates.Checked;
                    return s;
                }
            }
            public override string DefaultAction { get { return "Choose"; } }
            public override void DoDefaultAction() { o.Pick(pos); }
            public override void Select(AccessibleSelection how) { if ((how & AccessibleSelection.TakeSelection) != 0) DoDefaultAction(); }
        }
    }
}

namespace MinGent
{
    class Alert : ThemedForm
    {
        readonly string message;
        readonly MessageBoxIcon icon;

        Alert(Theme t, string text, string caption, MessageBoxIcon icon, string[] labels, DialogResult[] results, int def, int danger, int cancel, Action[] keep)
            : base(t, string.IsNullOrEmpty(caption) ? Program.AppName : caption, 460, 200)
        {
            message = text ?? "";
            this.icon = icon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            int pad = UI.S(24), textW = ClientSize.Width - pad * 2, y = pad - UI.S(4);
            List<string> paras = Parts(message);
            bool titled = paras.Count > 0 && paras[0].Length <= 90 && paras[0].IndexOf('\n') < 0;
            for (int i = 0; i < paras.Count; i++) y = Write(paras[i], i == 0 && titled ? Fonts.Question : UI.Font, false, pad, y, textW) + UI.S(i == 0 && titled && paras.Count > 1 ? 10 : 12);
            y += UI.S(10);
            int x = ClientSize.Width - pad;
            Button[] bs = new Button[labels.Length];
            for (int i = labels.Length - 1; i >= 0; i--)
            {
                Button b = Dialogs.MakeButton(labels[i], Th, i == def && danger < 0);
                PillButton pb = b as PillButton;
                if (pb != null && i == danger) pb.Danger = true;
                Action stay = keep != null && i < keep.Length ? keep[i] : null;
                b.DialogResult = stay != null ? DialogResult.None : results[i];
                if (stay != null) b.Click += delegate { stay(); };
                b.TabIndex = 100 + i;
                x -= b.Width;
                b.Location = new Point(x, y);
                x -= UI.S(8);
                Controls.Add(b);
                bs[i] = b;
            }
            AcceptButton = bs[def];
            CancelButton = bs[cancel];
            if (labels.Length == 1 && (icon == MessageBoxIcon.Error || icon == MessageBoxIcon.Warning))
            {
                Button copy = Dialogs.MakeButton("Copy", Th, false);
                copy.TabIndex = 99;
                copy.Location = new Point(pad, y);
                copy.Click += delegate
                {
                    copy.Text = CopyBoard.SetText(CopyText()) ? "Copied" : "Not copied";
                };
                Controls.Add(copy);
            }
            ClientSize = new Size(ClientSize.Width, y + bs[0].Height + pad);
            Shown += delegate { bs[def].Focus(); };
            buttons = bs;
            dangerIndex = danger;
            AccessibleRole = AccessibleRole.Dialog;
            AccessibleDescription = message.Length > 1000 ? message.Substring(0, 1000) : message;
        }

        static readonly System.Text.RegularExpressions.Regex Because = new System.Text.RegularExpressions.Regex(@"^([^\n:]{8,80}):\s+(\S[\s\S]*)$"), Sentence = new System.Text.RegularExpressions.Regex(@"^([^\n]{8,80}?[.?!])\s+(\S[\s\S]*)$");

        static List<string> Parts(string text)
        {
            List<string> l = new List<string>();
            foreach (string s in text.Replace("\r\n", "\n").Split(new[] { "\n\n" }, StringSplitOptions.None)) if (s.Trim('\n', ' ').Length > 0) l.Add(s.Trim('\n', ' '));
            if (l.Count == 0) return l;
            System.Text.RegularExpressions.Match m = Because.Match(l[0]);
            if (!m.Success) m = Sentence.Match(l[0]);
            if (m.Success)
            {
                string rest = m.Groups[2].Value;
                if (rest.IndexOf(' ') > 0) rest = char.ToUpper(rest[0], Program.Regional) + rest.Substring(1) + (".?!:)\u2026\u201D\"".IndexOf(rest[rest.Length - 1]) < 0 ? "." : "");
                l[0] = m.Groups[1].Value;
                l.Insert(1, rest);
            }
            if (l[0].Length <= 91) l[0] = l[0].TrimEnd('.', ':');
            return l;
        }

        Button[] buttons;
        int dangerIndex = -1;

        protected override bool ProcessDialogChar(char charCode)
        {
            if (buttons != null && !char.IsControl(charCode) && (Control.ModifierKeys & (Keys.Control | Keys.Alt)) == Keys.Alt)
            {
                char want = char.ToUpperInvariant(charCode);
                int hit = -1, count = 0;
                for (int i = 0; i < buttons.Length; i++)
                {
                    string t = buttons[i].Text ?? "";
                    if (t.Length > 0 && char.ToUpperInvariant(t[0]) == want) { hit = i; count++; }
                }
                if (count == 1 && hit != dangerIndex) { buttons[hit].PerformClick(); return true; }
            }
            return base.ProcessDialogChar(charCode);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                if (icon == MessageBoxIcon.Warning) System.Media.SystemSounds.Exclamation.Play();
                else if (icon == MessageBoxIcon.Error) System.Media.SystemSounds.Hand.Play();
                else if (icon == MessageBoxIcon.Information) System.Media.SystemSounds.Asterisk.Play();
            }
            catch { }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.C))
            {
                try { CopyBoard.SetText(CopyText()); } catch { }
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        string CopyText() { return Text + "\r\n\r\n" + message.Replace("\r\n", "\n").Replace("\n", "\r\n"); }

        static IWin32Window OwnerOf(IWin32Window owner)
        {
            Control c = owner as Control;
            if (c != null && c.IsDisposed) return null;
            if (c != null) return c.FindForm() ?? c;
            return owner;
        }

        public static DialogResult Show(IWin32Window owner, Theme t, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return Show(owner, t, text, caption, buttons, icon, MessageBoxDefaultButton.Button1);
        }

        public static DialogResult Show(IWin32Window owner, Theme t, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton def)
        {
            string[] labels;
            DialogResult[] results;
            int cancel;
            switch (buttons)
            {
                case MessageBoxButtons.OKCancel: labels = new string[] { "OK", "Cancel" }; results = new DialogResult[] { DialogResult.OK, DialogResult.Cancel }; cancel = 1; break;
                case MessageBoxButtons.YesNo: labels = new string[] { "Yes", "No" }; results = new DialogResult[] { DialogResult.Yes, DialogResult.No }; cancel = 1; break;
                case MessageBoxButtons.YesNoCancel: labels = new string[] { "Yes", "No", "Cancel" }; results = new DialogResult[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel }; cancel = 2; break;
                case MessageBoxButtons.RetryCancel: labels = new string[] { "Try again", "Cancel" }; results = new DialogResult[] { DialogResult.Retry, DialogResult.Cancel }; cancel = 1; break;
                default: labels = new string[] { "OK" }; results = new DialogResult[] { DialogResult.OK }; cancel = 0; break;
            }
            int d = def == MessageBoxDefaultButton.Button2 ? 1 : def == MessageBoxDefaultButton.Button3 ? 2 : 0;
            if (d >= labels.Length) d = 0;
            return Run(owner, t, text, caption, icon, labels, results, d, -1, cancel);
        }

        public static DialogResult Choose(IWin32Window owner, Theme t, string text, string caption, MessageBoxIcon icon, string[] labels, DialogResult[] results, int def, int cancel)
        {
            return Run(owner, t, text, caption, icon, labels, results, def, -1, cancel);
        }

        public static DialogResult Choose(IWin32Window owner, Theme t, string text, string caption, MessageBoxIcon icon, string[] labels, DialogResult[] results, int def, int cancel, int danger)
        {
            return Run(owner, t, text, caption, icon, labels, results, def, danger, cancel);
        }

        public static DialogResult Choose(IWin32Window owner, Theme t, string text, string caption, MessageBoxIcon icon, string[] labels, DialogResult[] results, int def, int cancel, Action[] keep)
        {
            return Run(owner, t, text, caption, icon, labels, results, def, -1, cancel, keep);
        }

        public static bool Ask(IWin32Window owner, Theme t, string text, string caption, string action)
        {
            DialogResult r = Run(owner, t, text, caption, MessageBoxIcon.Question,
                new string[] { action, "Cancel" }, new DialogResult[] { DialogResult.OK, DialogResult.Cancel }, 1, -1, 1);
            return r == DialogResult.OK;
        }

        public static bool Confirm(IWin32Window owner, Theme t, string text, string caption, string action, bool danger)
        {
            DialogResult r = Run(owner, t, text, caption, danger ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
                new string[] { action, "Cancel" }, new DialogResult[] { DialogResult.OK, DialogResult.Cancel }, danger ? 1 : 0, danger ? 0 : -1, 1);
            return r == DialogResult.OK;
        }

        static DialogResult Run(IWin32Window owner, Theme t, string text, string caption, MessageBoxIcon icon, string[] labels, DialogResult[] results, int def, int danger, int cancel)
        {
            return Run(owner, t, text, caption, icon, labels, results, def, danger, cancel, null);
        }

        static DialogResult Run(IWin32Window owner, Theme t, string text, string caption, MessageBoxIcon icon, string[] labels, DialogResult[] results, int def, int danger, int cancel, Action[] keep)
        {
            if (t == null) t = Theme.Light(Theme.SystemAccent(false));
            using (Alert a = new Alert(t, text, caption, icon, labels, results, def, danger, cancel, keep))
            {
                IWin32Window o = OwnerOf(owner);
                if (o == null) a.StartPosition = FormStartPosition.CenterScreen;
                DialogResult r = o != null ? a.ShowDialog(o) : a.ShowDialog();
                return r == DialogResult.None ? results[cancel] : r;
            }
        }
    }
}
