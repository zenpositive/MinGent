using System;
using System.Drawing;
using System.Windows.Forms;

namespace MinGent
{
    class FlatButton : Control
    {
        public bool Toggle, Checked;
        public string Glyph;
        public bool Lit, Outlined;
        Color badge;
        Theme th = Theme.Light(Color.SteelBlue);
        readonly Glows glow, push;

        public FlatButton(string text, string glyph, bool toggle)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, false);
            TabStop = false;
            Text = text;
            Glyph = glyph;
            Toggle = toggle;
            Font = UI.Font;
            Cursor = Cursors.Hand;
            glow = Glows.Hover(this);
            push = Glows.Press(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { glow.Dispose(); push.Dispose(); }
            base.Dispose(disposing);
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        public Color Badge { set { if (badge == value) return; badge = value; Invalidate(); } }

        static string Says(string glyph)
        {
            switch (glyph)
            {
                case "x": return "Close";
                case "more": return "More";
                case "left": return "Back";
                case "right": return "Forward";
                case "up": return "Previous";
                case "down": return "Next";
                case "plus": return "Add";
                case "reload": return "Reload";
                case "external": return "Open in your browser";
                case "globe": return "Browser";
                case "notes": return "Notes";
                case "sidebar": return "Show or hide the chat list";
                case "newchat": return "New chat";
                case "search": return "Search";
                case "library": return "Models";
                case "gear": return "Settings";
                case "arrowdown": return "Update Mingent";
                case "trash": return "Clear";
                case "word": return "Whole words";
            }
            return glyph;
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Acc(this); }

        class Acc : ControlAccessibleObject
        {
            readonly FlatButton o;
            public Acc(FlatButton b) : base(b) { o = b; }
            public override AccessibleRole Role { get { return o.Toggle ? AccessibleRole.CheckButton : AccessibleRole.PushButton; } }
            public override string Name { get { return !string.IsNullOrEmpty(o.AccessibleName) ? o.AccessibleName : !string.IsNullOrEmpty(o.Text) ? o.Text : Says(o.Glyph); } set { } }
            public override AccessibleStates State { get { return base.State | (o.Toggle && o.Checked ? AccessibleStates.Checked : 0); } }
            public override string DefaultAction { get { return "Press"; } }
            public override void DoDefaultAction() { if (o.Enabled && o.IsHandleCreated) o.BeginInvoke(new Action(delegate { o.OnClick(EventArgs.Empty); })); }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); glow.On = true; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); glow.On = push.On = false; }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) push.On = true; }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); push.On = false; }

        protected override void OnClick(EventArgs e)
        {
            if (Toggle) { Checked = !Checked; Invalidate(); }
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Backdrop.Behind(e.Graphics, this, th);
            Graphics g = e.Graphics;
            Glows.Shrink(g, ClientRectangle, push.Value, delegate { Draw(g); });
        }

        void Draw(Graphics g)
        {
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            bool on = Toggle && Checked;
            float heat = Enabled ? glow.Value : 0;
            int rad = Math.Min(UI.S(9), Math.Max(UI.S(5), Height / 4 + UI.S(1)));
            if (th.HighContrast && !on)
            {
                if (heat > 0.5f) Glyphs.DrawRound(g, SystemColors.Highlight, r, rad);
                else if (Lit || Outlined) Glyphs.DrawRound(g, th.Fore, r, rad);
            }
            else
            {
                if (on) Glyphs.FillRound(g, Theme.Blend(th.ToggleOn, th.ButtonHover, 0.4 * heat), r, rad);
                else if (Lit) Glyphs.FillRound(g, Theme.Blend(th.ButtonHover, th.ButtonPressed, heat), r, rad);
                else Glyphs.Hover(g, th, th.ButtonHover, r, rad, heat);
                if (Outlined && !on) Glyphs.DrawRound(g, heat > 0.5f ? th.ChromeDim : th.WellBorder, r, rad);
            }
            if (on) Glyphs.DrawRound(g, th.Accent, r, rad);
            Color fg = Enabled ? th.ChromeFore : th.MenuDisabled;
            if (th.HighContrast && on) fg = SystemColors.HighlightText;
            switch (Glyph)
            {
                case "x": Glyphs.X(g, ClientRectangle, fg, UI.S(4)); break;
                case "plus": Glyphs.Plus(g, ClientRectangle, fg, UI.S(5)); break;
                case "left": Glyphs.ChevronH(g, ClientRectangle, fg, UI.S(5), true); break;
                case "right": Glyphs.ChevronH(g, ClientRectangle, fg, UI.S(5), false); break;
                case "more":
                    for (int i = -1; i <= 1; i++)
                        Glyphs.Dot(g, new Rectangle(Width / 2 + i * UI.S(5) - UI.S(2), Height / 2 - UI.S(2), UI.S(4), UI.S(4)), fg, UI.S(3));
                    break;
                case "up": Glyphs.Chevron(g, ClientRectangle, fg, UI.S(5), true); break;
                case "down": Glyphs.Chevron(g, ClientRectangle, fg, UI.S(5), false); break;
                case "word":
                    {
                        Rectangle tr = new Rectangle(0, -UI.S(2), Width, Height);
                        TextRenderer.DrawText(g, "ab", Font, tr, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        int cx = Width / 2, y = Height / 2 + UI.S(6), w = UI.S(8);
                        using (Pen p = new Pen(fg, Math.Max(1f, UI.Scale)))
                            g.DrawLines(p, new Point[] { new Point(cx - w, y - UI.S(3)), new Point(cx - w, y), new Point(cx + w, y), new Point(cx + w, y - UI.S(3)) });
                        break;
                    }
                default:
                    if (Glyph != null && Glyphs.Draw(Glyph, g, ClientRectangle, fg)) break;
                    TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    break;
            }
            if (badge != Color.Empty)
            {
                int d = UI.S(8);
                Rectangle at = new Rectangle(Width - d - UI.S(4), UI.S(5), d, d);
                Glyphs.Dot(g, Rectangle.Inflate(at, UI.S(2), UI.S(2)), th.Pane, d + UI.S(4));
                Glyphs.Dot(g, at, badge, d);
            }
        }
    }

    class CueTextBox : TextBox
    {
        public string Cue = "";
        public Color CueColor = SystemColors.GrayText;
        public Theme MenuTheme;
        public Func<bool> CanPasteOther;
        public Action PasteOther;

        public CueTextBox() { MaxLength = 0; }

        bool setting;

        public override string Text
        {
            get { return base.Text; }
            set
            {
                setting = true;
                try { base.Text = value; }
                finally { setting = false; }
            }
        }

        Rectangle CaretSpot
        {
            get
            {
                Point o = Native.EditTextOrigin(this);
                return new Rectangle(o.X, o.Y, Glyphs.CaretWidth, Math.Max(1, Math.Min(ClientSize.Height - o.Y, Font.Height)));
            }
        }

        bool changing, changed;

        static bool Edits(int msg) { return msg == 0x0102 || msg == 0x00C2 || msg == 0x0302 || msg == 0x0300 || msg == 0x0303 || msg == 0x0304 || msg == 0x00C7; }

        void AllAtOnce(ref Message m)
        {
            bool caret = Native.HideCaretNow();
            changing = true;
            changed = false;
            Native.HoldPainting(this, true);
            try { base.WndProc(ref m); }
            finally
            {
                changing = false;
                Native.HoldPainting(this, false);
                Invalidate();
            }
            if (changed) OnTextChanged(EventArgs.Empty);
            if (!IsDisposed) Update();
            if (caret) Native.ShowCaretNow();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            if (changing) { changed = true; return; }
            base.OnTextChanged(e);
            if (Multiline && TextLength <= 1) Invalidate();
            Look();
        }

        public event Action Scrolled;
        int seenFirst, seenLines;
        readonly WheelAcc wheel = new WheelAcc();

        public int LinesShown { get { return Math.Max(1, ClientSize.Height / Math.Max(1, Font.Height)); } }
        public int LinesAll { get { return Multiline ? Native.LineCount(this) : 1; } }

        public bool CanScroll(int delta) { return Multiline && (delta > 0 ? Native.FirstLine(this) > 0 : Native.FirstLine(this) + LinesShown < LinesAll); }

        void Look()
        {
            if (Scrolled == null || !Multiline) return;
            int first = Native.FirstLine(this), all = LinesAll;
            if (first == seenFirst && all == seenLines) return;
            seenFirst = first;
            seenLines = all;
            Scrolled();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled) return;
            if (e.KeyCode == Keys.Back && e.Modifiers == Keys.Control)
            {
                e.Handled = e.SuppressKeyPress = true;
                if (!ReadOnly) DeleteWordBack();
            }
            else if (e.KeyCode == Keys.A && e.Modifiers == Keys.Control)
            {
                e.Handled = e.SuppressKeyPress = true;
                SelectAll();
            }
            else if (e.KeyCode == Keys.Enter && !Multiline) e.SuppressKeyPress = true;
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)127) { e.Handled = true; return; }
            base.OnKeyPress(e);
        }

        void ShowEditMenu(int lp)
        {
            if (!Focused) Focus();
            Point at;
            if (lp == -1)
            {
                Point c = GetPositionFromCharIndex(Math.Max(0, Math.Min(TextLength - 1, SelectionStart)));
                at = PointToScreen(new Point(Math.Max(0, Math.Min(ClientSize.Width - 1, c.X)), Math.Min(ClientSize.Height - 1, c.Y + Font.Height)));
            }
            else at = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
            bool ro = ReadOnly, sel = SelectionLength > 0, secret = UseSystemPasswordChar || PasswordChar != '\0', paste = false;
            bool other = !ro && CanPasteOther != null && PasteOther != null && CanPasteOther();
            try { paste = other || (!ro && Clipboard.ContainsText()); } catch { }
            ContextMenuStrip m = Menus.Create(MenuTheme);
            m.ShowCheckMargin = false;
            Add(m, "Undo", "Ctrl+Z", !ro && CanUndo, delegate { Undo(); });
            m.Items.Add(new ToolStripSeparator());
            Add(m, "Cut", "Ctrl+X", sel && !ro && !secret, delegate { Cut(); });
            Add(m, "Copy", "Ctrl+C", sel && !secret, delegate { Copy(); });
            Add(m, "Paste", "Ctrl+V", paste, delegate { if (other) PasteOther(); else Paste(); });
            Add(m, "Delete", "Del", sel && !ro, delegate { SelectedText = ""; });
            m.Items.Add(new ToolStripSeparator());
            Add(m, "Select all", "Ctrl+A", TextLength > 0, delegate { SelectAll(); });
            m.Closed += delegate { BeginInvoke(new Action(delegate { m.Dispose(); })); };
            m.Show(at);
        }

        static void Add(ContextMenuStrip m, string text, string keys, bool on, EventHandler click)
        {
            ToolStripMenuItem mi = Menus.Detail(text, keys, false, click);
            mi.Enabled = on;
            m.Items.Add(mi);
        }

        public void DeleteWordBack()
        {
            if (SelectionLength > 0) { SelectedText = ""; return; }
            int pos = SelectionStart;
            if (pos == 0) return;
            int i = pos;
            if (UseSystemPasswordChar || PasswordChar != '\0') i = 0;
            else
            {
                string t = Text;
                while (i > 0 && char.IsWhiteSpace(t[i - 1])) i--;
                while (i > 0 && !char.IsWhiteSpace(t[i - 1])) i--;
            }
            Select(i, pos - i);
            SelectedText = "";
        }

        bool PasteLines()
        {
            string clip;
            try { if (!Clipboard.ContainsText()) return false; clip = Clipboard.GetText(); }
            catch (Exception) { return false; }
            if (string.IsNullOrEmpty(clip) || clip.Replace("\r\n", "").IndexOfAny(new[] { '\r', '\n' }) < 0) return false;
            string fixedText = clip.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n");
            if (MaxLength > 0 && TextLength - SelectionLength + fixedText.Length > MaxLength) return false;
            Native.ReplaceSelection(this, fixedText);
            ScrollToCaret();
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x020A && Multiline && Scrolled != null)
            {
                int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                if (CanScroll(delta)) Native.ScrollLines(this, -wheel.Take(delta, 3));
                Look();
                return;
            }
            if (m.Msg == 0x007B && MenuTheme != null && !IsDisposed)
            {
                ShowEditMenu(unchecked((int)(long)m.LParam));
                return;
            }
            if (m.Msg == 0x0302 && !ReadOnly && CanPasteOther != null && PasteOther != null && CanPasteOther())
            {
                PasteOther();
                return;
            }
            if (m.Msg == 0x0302 && !ReadOnly && Multiline && PasteLines()) return;
            if (Multiline && m.Msg == 0x0014 && Environment.OSVersion.Platform == PlatformID.Win32NT) { m.Result = (IntPtr)1; return; }
            if (Multiline && m.Msg == 0x000F && m.WParam == IntPtr.Zero && Native.PaintAtOnce(this, PrintInto, TextLength == 0 && Cue.Length > 0 ? DrawCue : (Action<Graphics>)null)) { m.Result = IntPtr.Zero; Look(); return; }
            if (Multiline && !changing && !ReadOnly && Edits(m.Msg) && Visible && Environment.OSVersion.Platform == PlatformID.Win32NT) { AllAtOnce(ref m); return; }
            base.WndProc(ref m);
            if (m.Msg == 0x000C && Multiline && !setting && Created) OnTextChanged(EventArgs.Empty);
        }

        void PrintInto(IntPtr dc)
        {
            Message p = Message.Create(Handle, 0x0318, dc, (IntPtr)4);
            DefWndProc(ref p);
        }

        void DrawCue(Graphics g)
        {
            Rectangle spot = CaretSpot;
            TextRenderer.DrawText(g, Cue, Font, new Rectangle(spot.X, spot.Y, Math.Max(1, ClientSize.Width - spot.X), Math.Max(1, ClientSize.Height - spot.Y)), CueColor,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping);
        }

        public void Change(int at, int length, string text, int select, int selectLength)
        {
            bool held = Visible && IsHandleCreated;
            if (held) Native.HoldPainting(this, true);
            changing = true;
            try
            {
                Select(at, length);
                Native.ReplaceSelection(this, text);
            }
            finally
            {
                changing = false;
                if (held) { Native.HoldPainting(this, false); Invalidate(); }
            }
            Select(select, selectLength);
            OnTextChanged(EventArgs.Empty);
        }
    }

    class InputBox : Control, IThemed
    {
        public readonly TextBox Box = new CueTextBox();
        string cue;
        Theme th = Theme.Light(Color.SteelBlue);
        public bool Field, Pill, Area;
        public string Glyph;
        bool hover;

        public InputBox(string cue)
        {
            this.cue = cue;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Cursor = Cursors.IBeam;
            Box.BorderStyle = BorderStyle.None;
            Box.Font = UI.Font;
            Controls.Add(Box);
            ((CueTextBox)Box).Cue = cue ?? "";
            ((CueTextBox)Box).Scrolled += delegate { Invalidate(Track); };
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Box.MultilineChanged += delegate { PerformLayout(); };
            Box.MouseEnter += delegate { hover = true; Invalidate(); };
            Box.MouseLeave += delegate { hover = ClientRectangle.Contains(PointToClient(Control.MousePosition)); Invalidate(); };
            Box.HandleCreated += delegate { if (!string.IsNullOrEmpty(this.cue) && !Box.Multiline) Native.SetCueBanner(Box, this.cue); };
        }

        public string Cue
        {
            get { return cue ?? ""; }
            set
            {
                cue = value ?? "";
                ((CueTextBox)Box).Cue = cue;
                if (Box.IsHandleCreated && !Box.Multiline) Native.SetCueBanner(Box, cue);
                Box.Invalidate();
            }
        }

        public void SetTheme(Theme t)
        {
            th = t;
            Box.BackColor = Area ? t.Card : Field ? t.Well : t.InputBack;
            Box.ForeColor = t.Fore;
            ((CueTextBox)Box).CueColor = t.ChromeDim;
            ((CueTextBox)Box).MenuTheme = t;
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Box.Multiline)
            {
                int px = UI.S(Area ? 13 : 10), py = UI.S(Area ? 12 : 8);
                Box.SetBounds(px, py, Math.Max(10, Width - px * 2), Math.Max(10, Height - py * 2));
                return;
            }
            int h = Box.PreferredHeight;
            int sx = Pill ? UI.S(14) : Field ? UI.S(11) : UI.S(8);
            int gx = Glyph != null ? UI.S(24) : 0;
            Box.SetBounds(sx + gx, Math.Max(0, (Height - h) / 2), Math.Max(10, Width - sx * 2 - gx), h);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = Box.ClientRectangle.Contains(Box.PointToClient(Control.MousePosition)); onBar = false; Invalidate(); }

        Rectangle Track { get { return new Rectangle(Width - UI.S(12), UI.S(6), UI.S(12), Math.Max(1, Height - UI.S(12))); } }

        bool onBar, dragging;
        int grab;

        Rectangle Thumb()
        {
            if (!Box.Multiline) return Rectangle.Empty;
            CueTextBox b = (CueTextBox)Box;
            int all = b.LinesAll, shown = b.LinesShown;
            if (all <= shown) return Rectangle.Empty;
            Rectangle t = Track;
            int len = Math.Max(UI.S(24), t.Height * shown / all);
            return new Rectangle(t.X, t.Y + (t.Height - len) * Math.Min(all - shown, Native.FirstLine(b)) / (all - shown), t.Width, len);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Rectangle t = Thumb();
            if (dragging && !t.IsEmpty)
            {
                CueTextBox b = (CueTextBox)Box;
                int room = Math.Max(1, Track.Height - t.Height), over = b.LinesAll - b.LinesShown;
                int want = Math.Max(0, Math.Min(over, (int)Math.Round((e.Y - grab - Track.Y) * (double)over / room)));
                Native.ScrollLines(b, want - Native.FirstLine(b));
                Invalidate(Track);
                return;
            }
            bool on = !t.IsEmpty && Track.Contains(e.Location);
            if (on == onBar) return;
            onBar = on;
            Cursor = on ? Cursors.Default : Cursors.IBeam;
            Invalidate(Track);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging) return;
            dragging = Capture = false;
            Invalidate(Track);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Rectangle t = Thumb();
            if (e.Button == MouseButtons.Left && !t.IsEmpty && Track.Contains(e.Location))
            {
                if (t.Contains(e.Location)) { dragging = Capture = true; grab = e.Y - t.Y; }
                else Native.ScrollLines(Box, (e.Y < t.Y ? -1 : 1) * Math.Max(1, ((CueTextBox)Box).LinesShown - 1));
                Invalidate(Track);
                return;
            }
            Box.Focus();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Box.Focus();
        }

        Color Rim()
        {
            if (th.HighContrast) return Box.Focused ? SystemColors.Highlight : th.Fore;
            return Box.Focused ? Theme.Blend(th.Accent, th.Fore, 0.12) : Theme.Blend(th.InputBorder, th.Fore, hover && Enabled ? 0.3 : 0.12);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintField(g);
            Rectangle t = Thumb();
            if (t.IsEmpty) return;
            int wide = UI.S(onBar || dragging ? 6 : 4);
            Glyphs.FillRound(g, onBar || dragging ? th.ThumbHover : th.Thumb, new Rectangle(Width - UI.S(5) - wide, t.Y, wide, t.Height), wide / 2);
        }

        void PaintField(Graphics g)
        {
            Backdrop.Behind(g, this, th);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Area)
            {
                Relief.Fill(g, new Rectangle(0, 0, Width, Height), Card.Radius, th.Card, th.Card, Rim(), Color.Empty);
                return;
            }
            if (Field)
            {
                Relief.Fill(g, new Rectangle(0, 0, Width, Height), Pill ? Height / 2f : UI.S(9), th.Well, th.Well, Rim(), Color.Empty);
                if (Glyph != null) Glyphs.Draw(Glyph, g, new Rectangle(UI.S(11), (Height - UI.S(16)) / 2, UI.S(16), UI.S(16)), th.ChromeDim);
                return;
            }
            int radius = Box.Multiline ? UI.S(10) : UI.S(4);
            Glyphs.FillRound(g, th.InputBack, r, radius);
            Glyphs.DrawRound(g, Box.Focused && Box.Multiline ? th.Accent : th.InputBorder, r, radius);
            if (Box.Multiline) return;
            if (Box.Focused)
            {
                int lw = Math.Max(2, UI.S(2));
                using (SolidBrush b = new SolidBrush(th.Accent))
                    g.FillRectangle(b, UI.S(3), Height - lw, Width - UI.S(6), lw);
            }
        }
    }

    class FindBar : Control
    {
        public readonly InputBox FindIn = new InputBox("Find");
        public readonly InputBox ReplIn = new InputBox("Replace with");
        readonly FlatButton bCase = new FlatButton("Aa", null, true);
        readonly FlatButton bWord = new FlatButton("", "word", true);
        readonly FlatButton bPrev = new FlatButton("", "up", false);
        readonly FlatButton bNext = new FlatButton("", "down", false);
        readonly FlatButton bClose = new FlatButton("", "x", false);
        readonly FlatButton bRepl = new FlatButton("Replace", null, false);
        readonly FlatButton bReplAll = new FlatButton("Replace all", null, false);
        readonly ThemedTip tip = new ThemedTip();
        Theme th = Theme.Light(Color.SteelBlue);
        bool replaceMode, suppress;
        string info = "";
        bool infoErr;
        int infoX;

        public event EventHandler TermChanged, OptionsChanged, CloseRequested, ReplaceRequested, ReplaceAllRequested;
        public event Action<bool> FindRequested;

        public FindBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Font = UI.Font;
            Controls.AddRange(new Control[] { FindIn, bCase, bWord, bPrev, bNext, bClose, ReplIn, bRepl, bReplAll });
            FindIn.TabIndex = 0;
            ReplIn.TabIndex = 1;
            FindIn.Field = ReplIn.Field = true;
            bRepl.Outlined = bReplAll.Outlined = true;

            tip.SetToolTip(bCase, "Match case (Alt+C)");
            tip.SetToolTip(bWord, "Whole word (Alt+W)");
            tip.SetToolTip(bPrev, "Previous match (Shift+Enter)");
            tip.SetToolTip(bNext, "Next match (Enter)");
            tip.SetToolTip(bClose, "Close (Esc)");
            tip.SetToolTip(bRepl, "Replace next (Enter in the replace box)");
            tip.SetToolTip(bReplAll, "Replace all (Ctrl+Alt+Enter)");

            FindIn.Box.TextChanged += delegate { if (!suppress && TermChanged != null) TermChanged(this, EventArgs.Empty); };
            FindIn.Box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    if (FindRequested != null) FindRequested(e.Shift);
                    e.Handled = e.SuppressKeyPress = true;
                }
            };
            ReplIn.Box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    if (e.Control && e.Alt) { if (ReplaceAllRequested != null) ReplaceAllRequested(this, EventArgs.Empty); }
                    else if (ReplaceRequested != null) ReplaceRequested(this, EventArgs.Empty);
                    e.Handled = e.SuppressKeyPress = true;
                }
            };
            bCase.Click += delegate { RaiseOptions(); };
            bWord.Click += delegate { RaiseOptions(); };
            bPrev.Click += delegate { if (FindRequested != null) FindRequested(true); };
            bNext.Click += delegate { if (FindRequested != null) FindRequested(false); };
            bClose.Click += delegate { if (CloseRequested != null) CloseRequested(this, EventArgs.Empty); };
            bRepl.Click += delegate { if (ReplaceRequested != null) ReplaceRequested(this, EventArgs.Empty); };
            bReplAll.Click += delegate { if (ReplaceAllRequested != null) ReplaceAllRequested(this, EventArgs.Empty); };
            ReplaceMode = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tip.Dispose();
            base.Dispose(disposing);
        }

        void RaiseOptions() { if (OptionsChanged != null) OptionsChanged(this, EventArgs.Empty); }

        public string Term { get { return FindIn.Box.Text; } }
        public string Replacement { get { return ReplIn.Box.Text; } }

        public void SetTerm(string s)
        {
            suppress = true;
            FindIn.Box.Text = s;
            suppress = false;
        }

        public bool MatchCase { get { return bCase.Checked; } set { bCase.Checked = value; bCase.Invalidate(); } }
        public bool WholeWord { get { return bWord.Checked; } set { bWord.Checked = value; bWord.Invalidate(); } }

        public bool ReplaceMode
        {
            get { return replaceMode; }
            set
            {
                replaceMode = value;
                ReplIn.Visible = bRepl.Visible = bReplAll.Visible = value;
                Height = value ? UI.S(76) : UI.S(42);
                PerformLayout();
                Invalidate();
            }
        }

        public void SetInfo(string text, bool error)
        {
            if (text == info && error == infoErr) return;
            info = text;
            infoErr = error;
            Invalidate(new Rectangle(infoX, 0, Math.Max(1, bClose.Left - infoX), UI.S(42)));
        }

        public void FocusFind()
        {
            FindIn.Box.Focus();
            FindIn.Box.SelectAll();
        }

        public void SetTheme(Theme t)
        {
            th = t;
            tip.Th = t;
            BackColor = t.Pane;
            FindIn.SetTheme(t);
            ReplIn.SetTheme(t);
            foreach (Control c in Controls)
            {
                FlatButton fb = c as FlatButton;
                if (fb != null) fb.SetTheme(t);
            }
            Invalidate(true);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Alt | Keys.C)) { MatchCase = !MatchCase; RaiseOptions(); return true; }
            if (keyData == (Keys.Alt | Keys.W)) { WholeWord = !WholeWord; RaiseOptions(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int pad = UI.S(8), h = UI.S(28), gap = UI.S(4), bw = UI.S(30), y = UI.S(7);
            int boxW = Math.Max(UI.S(140), Math.Min(UI.S(340), Width - UI.S(400)));
            int x = pad;
            FindIn.SetBounds(x, y, boxW, h); x += boxW + gap;
            bCase.SetBounds(x, y, bw, h); x += bw + UI.S(2);
            bWord.SetBounds(x, y, bw, h); x += bw + gap * 2;
            bPrev.SetBounds(x, y, bw, h); x += bw + UI.S(2);
            bNext.SetBounds(x, y, bw, h); x += bw + gap * 3;
            infoX = x;
            bClose.SetBounds(Width - pad - bw, y, bw, h);
            if (replaceMode)
            {
                int y2 = y + h + UI.S(6);
                ReplIn.SetBounds(pad, y2, boxW, h);
                int rx = pad + boxW + gap;
                int w1 = TextRenderer.MeasureText("Replace", Font).Width + UI.S(24);
                int w2 = TextRenderer.MeasureText("Replace all", Font).Width + UI.S(24);
                bRepl.SetBounds(rx, y2, w1, h);
                bReplAll.SetBounds(rx + w1 + UI.S(6), y2, w2, h);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(th.Pane)) g.FillRectangle(b, ClientRectangle);
            using (Pen p = new Pen(th.Border)) g.DrawLine(p, 0, 0, Width, 0);
            if (info.Length > 0)
            {
                Rectangle r = new Rectangle(infoX, UI.S(7), Math.Max(0, bClose.Left - infoX - UI.S(8)), UI.S(28));
                TextRenderer.DrawText(g, info, Font, r, infoErr ? th.Error : th.ChromeDim,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }
    }

    class GoToDialog : ThemedForm
    {
        readonly InputBox input;
        readonly int max;
        public int Line;

        public GoToDialog(Theme t, int current, int max) : base(t, "Go to line", 340, 164)
        {
            this.max = max;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            Label lbl = Dialogs.MakeLabel("Line number (1-" + max + ")", Th, false);
            lbl.ForeColor = Th.Fore;
            lbl.SetBounds(UI.S(22), UI.S(18), ClientSize.Width - UI.S(44), UI.S(22));
            input = MakeField(current.ToString(), false, false);
            input.SetBounds(UI.S(20), UI.S(46), ClientSize.Width - UI.S(40), UI.S(34));
            Button ok = Dialogs.MakeButton("Go", Th, true);
            Button cancel = Dialogs.MakeButton("Cancel", Th, false);
            cancel.Location = new Point(ClientSize.Width - UI.S(20) - cancel.Width, ClientSize.Height - UI.S(18) - cancel.Height);
            ok.Location = new Point(cancel.Left - UI.S(8) - ok.Width, cancel.Top);
            ok.Click += delegate { Accept(); };
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.AddRange(new Control[] { lbl, input, ok, cancel });
            Shown += delegate { input.Box.Focus(); input.Box.SelectAll(); };
        }

        void Accept()
        {
            int n;
            if (int.TryParse(input.Box.Text.Trim(), out n) && n >= 1)
            {
                Line = Math.Min(n, max);
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                input.Box.Focus();
                input.Box.SelectAll();
            }
        }
    }
}
