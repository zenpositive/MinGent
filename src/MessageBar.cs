using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace MinGent
{
    class TextChip : Control
    {
        bool hover;
        Theme th = Theme.Light(Color.SteelBlue);
        public Color Surface = Color.Empty;
        public bool Alarm;

        public TextChip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Font = UI.Font;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.ButtonDropDown;
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        public int PreferredWidth { get { return TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + UI.S(16); } }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Surface.IsEmpty ? th.Back : Surface);
            if (hover) Glyphs.Hover(e.Graphics, th, th.ButtonHover, new Rectangle(0, 0, Width - 1, Height - 1), UI.S(7));
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Alarm && !th.HighContrast ? th.Error : hover ? th.Fore : th.ChromeFore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    class Composer : Control
    {
        const int None = 0, OnAttach = 1, OnMic = 2, OnVoice = 3, OnSend = 4, OnSpeak = 5, OnMeter = 6, OnUsage = 7, OnPlan = 8, OnContext = 9, OnEnd = 10;

        public readonly CueTextBox Box = new CueTextBox();
        public readonly ModelChip Model = new ModelChip();
        readonly TextChip levelChip = new TextChip();
        readonly ThemedTip tip = new ThemedTip();
        readonly System.Windows.Forms.Timer beat = new System.Windows.Forms.Timer();
        Theme th = Theme.Light(Color.SteelBlue);

        bool running, plan, speakOn, speaking, handsFree, micVisible, contextOff, tall, menuClosed;
        int hover, micState, usedTok, ctxTok, hoverTile = -1, hiddenTiles, lastH;
        bool hoverRemove;
        double sendRing = -1;
        string level = "ask", contextLabel, prompt;
        GeminiUsage geminiUsage;
        Color backdrop = Color.Empty;
        readonly List<Attachment> attachments = new List<Attachment>();
        readonly List<Rectangle> tiles = new List<Rectangle>();
        readonly Dictionary<Attachment, Bitmap> thumbs = new Dictionary<Attachment, Bitmap>();
        readonly float[] wave = new float[96], told = new float[96];
        int waveAt;

        Rectangle attachAt, micAt, waveAtRect, voiceAt, sendAt, endAt, speakAt, meterAt, usageAt, planAt;
        bool meterText, usageText;

        public Func<double> MicLevel, MicProgress;
        public Func<bool> MicOpen;
        public Func<string> MicTip;
        public Func<Keys, bool> KeyFilter;
        public bool Dictating;

        public event EventHandler SendRequested, StopRequested, HeightChanged, ContextCleared, AttachClicked, ModelClicked, MicClicked, SpeakClicked, VoiceClicked, MeterClicked, UsageClicked, CustomizeAuto, EditLastRequested;
        public event Action<bool> PlanChanged;
        public event Action<string> LevelChosen, Refused;
        public event Action<string[]> FilesDropped;

        const string IdleCue = "Ask anything, or describe a task";
        const string PlanCue = "Describe the task, and the agent shows you a plan first";
        const string BusyCue = "Send a message, and the agent reads it at its next step";

        public Composer()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            beat.Interval = 40;
            beat.Tick += delegate { UpdateMicTimer(); };
            Font = UI.Font;
            Box.Multiline = true;
            Box.BorderStyle = BorderStyle.None;
            Box.AcceptsReturn = true;
            Box.WordWrap = true;
            Box.ScrollBars = ScrollBars.None;
            Box.Font = new Font(UI.Font.FontFamily, 10.5f);
            Box.Cue = IdleCue;
            levelChip.AccessibleName = "Permission mode";
            levelChip.Text = "Ask";
            Controls.Add(Box);
            Controls.Add(Model);
            Controls.Add(levelChip);
            tip.SetToolTip(Model, "Choose the model and how much it thinks");
            tip.SetToolTip(levelChip, LevelTip);
            levelChip.Click += delegate { ShowLevelMenu(); };
            Model.Click += delegate { Raise(ModelClicked); };
            Box.KeyDown += OnBoxKey;
            Box.CanPasteOther = CanPasteAttachment;
            Box.PasteOther = PasteAttachment;
            Box.TextChanged += delegate { Relayout(); };
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { beat.Dispose(); tip.Dispose(); DropThumbs(); }
            base.Dispose(disposing);
        }

        void Raise(EventHandler h) { if (h != null) h(this, EventArgs.Empty); }

        bool CanPasteAttachment() { return Attachments.ClipboardFiles() != null || Attachments.ClipboardHasPicture(); }

        void PasteAttachment()
        {
            string[] files = Attachments.ClipboardFiles();
            if (files != null) { if (FilesDropped != null) FilesDropped(files); return; }
            if (PictureCount >= Attachments.MaxPictures) { if (Refused != null) Refused("A message can carry up to " + Attachments.MaxPictures + " pictures."); return; }
            using (Image img = Attachments.ClipboardPicture())
            {
                if (img == null) return;
                ImageData d;
                try { d = ImageTools.Encode(img, 1568); } catch (Exception) { d = null; }
                if (d != null) Add(Attachments.FromImage(d, "Pasted image"));
                else if (Refused != null) Refused("Could not read the picture on the clipboard.");
            }
        }

        public bool SpeakOn { get { return speakOn; } set { if (speakOn == value) return; speakOn = value; RefreshTip(); Invalidate(); } }

        public bool Speaking
        {
            get { return speaking; }
            set { if (speaking == value) return; speaking = value; if (value) Array.Clear(told, 0, told.Length); RefreshTip(); UpdateCue(); UpdateMicTimer(); Invalidate(); }
        }

        public bool HandsFree
        {
            get { return handsFree; }
            set { if (handsFree == value) return; handsFree = value; Array.Clear(wave, 0, wave.Length); RefreshTip(); UpdateCue(); UpdateMicTimer(); Relayout(); }
        }

        public double SendRing
        {
            get { return sendRing; }
            set
            {
                double v = value < 0 ? -1 : Math.Min(1, value);
                if (Math.Abs(v - sendRing) < 0.01) return;
                sendRing = v;
                Invalidate(Rectangle.Inflate(sendAt, UI.S(4), UI.S(4)));
            }
        }

        public bool MicVisible { get { return micVisible; } set { if (micVisible == value) return; micVisible = value; Relayout(); } }

        public int MicState
        {
            get { return micState; }
            set
            {
                if (micState != value)
                {
                    if (micState == 0) Array.Clear(wave, 0, wave.Length);
                    micState = value;
                    UpdateCue();
                    Relayout();
                }
                UpdateMicTimer();
            }
        }

        public void UpdateMicTimer()
        {
            bool on = handsFree || speaking || (micVisible && (micState != 0 || (MicProgress != null && MicProgress() >= 0)));
            if (on && !beat.Enabled) beat.Start();
            else if (!on && beat.Enabled) beat.Stop();
            double v = MicLevel != null && (handsFree || micState == 1) && Hears ? MicLevel() : 0;
            waveAt = (waveAt + 1) % wave.Length;
            wave[waveAt] = (float)Math.Max(0, Math.Min(1, v));
            told[waveAt] = speaking ? (float)Math.Max(0, Math.Min(1, ReadAloud.Level)) : 0f;
            if (handsFree && hears != Hears) { hears = !hears; UpdateCue(); Invalidate(Rectangle.Inflate(voiceAt, UI.S(2), UI.S(2))); }
            if (!on) return;
            Invalidate(Rectangle.Inflate(waveAtRect, UI.S(2), UI.S(2)));
            Invalidate(Rectangle.Inflate(micAt, UI.S(2), UI.S(2)));
            if (handsFree) Invalidate(Rectangle.Inflate(voiceAt, UI.S(2), UI.S(2)));
            if (speaking) Invalidate(speakAt);
        }

        bool hears = true;

        bool Hears { get { return MicOpen == null || MicOpen(); } }

        public bool Running
        {
            get { return running; }
            set
            {
                running = value;
                if (!value) prompt = null;
                UpdateCue();
                Relayout();
            }
        }

        public string Prompt { get { return prompt; } set { prompt = value; UpdateCue(); } }

        void UpdateCue()
        {
            string cue = handsFree ? (speaking ? (hears ? "Speaking. Talk to interrupt" : "Speaking. Click the speaker to stop it") : running ? "Working on it" : "Listening. It sends when you pause")
                : micState == 1 ? "Listening" : prompt ?? (running ? BusyCue : plan ? PlanCue : IdleCue);
            if (Box.Cue != cue) { Box.Cue = cue; Box.Invalidate(); }
        }

        public bool Auto { get { return level != "ask"; } }

        public string Level
        {
            get { return level; }
            set
            {
                level = value == "auto" || value == "full" ? value : "ask";
                levelChip.Text = level == "full" ? "Full auto" : level == "auto" ? "Auto" : "Ask";
                levelChip.Alarm = level == "full";
                tip.SetToolTip(levelChip, LevelTip);
                PerformLayout();
            }
        }

        string LevelTip
        {
            get
            {
                return level == "full" ? "Full auto: the agent asks nothing until Mingent closes" : level == "auto" ? "Auto: the agent works without asking, except before the steps you chose in Settings > Safety"
                    : "Ask: the agent asks before commands, web access and changes outside the work folder";
            }
        }

        void ShowLevelMenu()
        {
            if (menuClosed) { menuClosed = false; return; }
            ContextMenuStrip m = Menus.Create(th);
            m.Items.Add(Menus.Detail("Ask", "asks before commands, web and outside changes", level == "ask", delegate { if (LevelChosen != null) LevelChosen("ask"); }));
            m.Items.Add(Menus.Detail("Auto", "asks only before the steps you chose", level == "auto", delegate { if (LevelChosen != null) LevelChosen("auto"); }));
            if (level == "full")
            {
                ToolStripMenuItem full = Menus.Detail("Full auto", "asks nothing until Mingent closes", true, delegate { });
                full.ForeColor = th.HighContrast ? th.Fore : th.Error;
                m.Items.Add(full);
            }
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Menus.Item("Choose what Auto asks about...", false, delegate { Raise(CustomizeAuto); }));
            m.Closed += delegate(object o, ToolStripDropDownClosedEventArgs ce)
            {
                bool over = false;
                try { over = levelChip.ClientRectangle.Contains(levelChip.PointToClient(Control.MousePosition)); } catch (Exception) { }
                menuClosed = ce.CloseReason == ToolStripDropDownCloseReason.AppClicked && over && (Control.MouseButtons & MouseButtons.Left) != MouseButtons.None;
                BeginInvoke(new Action(delegate { m.Dispose(); }));
            };
            m.Show(levelChip, new Point(levelChip.Width, -UI.S(2)), ToolStripDropDownDirection.AboveLeft);
        }

        public bool Plan { get { return plan; } set { if (plan == value) return; plan = value; UpdateCue(); Relayout(); } }

        public void FlipPlan()
        {
            Plan = !plan;
            if (PlanChanged != null) PlanChanged(plan);
        }

        public override string Text { get { return Box.Text; } set { Box.Text = value ?? ""; } }
        public bool ContextEnabled { get { return !contextOff; } }

        public string ContextLabel
        {
            get { return contextLabel; }
            set
            {
                if (value == contextLabel) return;
                contextLabel = value;
                contextOff = false;
                Relayout();
            }
        }

        bool ShowContextLine { get { return !string.IsNullOrEmpty(contextLabel) && !contextOff; } }

        public Color Backdrop
        {
            get { return backdrop; }
            set { if (backdrop == value) return; backdrop = value; Surfaces(); Invalidate(true); }
        }

        Color Around { get { return backdrop != Color.Empty ? backdrop : Parent != null ? Parent.BackColor : th.Back; } }

        void Surfaces()
        {
            Model.Surface = levelChip.Surface = Around;
        }

        public void SetTheme(Theme t)
        {
            th = t;
            tip.Th = t;
            Box.BackColor = t.InputBack;
            Box.ForeColor = t.Fore;
            Box.CueColor = t.ChromeDim;
            Box.MenuTheme = t;
            Surfaces();
            Model.SetTheme(t);
            levelChip.SetTheme(t);
            Invalidate(true);
        }

        protected override void OnParentBackColorChanged(EventArgs e) { base.OnParentBackColorChanged(e); Surfaces(); Invalidate(true); }

        public void FocusInput() { Box.Focus(); }

        public void Paste()
        {
            FocusInput();
            if (CanPasteAttachment()) PasteAttachment(); else Box.Paste();
        }
        public void MoveCaretToEnd() { Box.SelectionStart = Box.TextLength; Box.ScrollToCaret(); }

        public void SetUsage(int used, int ctx)
        {
            used = Math.Max(0, used);
            ctx = Math.Max(0, ctx);
            if (used == usedTok && ctx == ctxTok) return;
            usedTok = used;
            ctxTok = ctx;
            PerformLayout();
            Invalidate();
        }

        public void ClearUsage() { SetUsage(0, 0); }

        public void SetGeminiUsage(GeminiUsage u)
        {
            if (u == geminiUsage) return;
            geminiUsage = u;
            PerformLayout();
            Invalidate();
        }

        public GeminiUsage GeminiUsageShown { get { return geminiUsage; } }
        public int UsedTokens { get { return usedTok; } }
        public int ContextTokens { get { return ctxTok; } }
        public double UsageFraction { get { return ctxTok > 0 && usedTok > 0 ? Math.Min(1.0, usedTok / (double)ctxTok) : -1; } }
        string UsageText { get { return geminiUsage == null ? "" : Math.Round(geminiUsage.Top(DateTime.UtcNow)).ToString(CultureInfo.InvariantCulture) + "%"; } }

        string PercentText
        {
            get
            {
                double f = UsageFraction;
                return f < 0 ? "" : Math.Max(1, (int)Math.Round(f * 100)).ToString(CultureInfo.InvariantCulture) + "%";
            }
        }

        public static string Tokens(int n) { return n.ToString("N0", CultureInfo.InvariantCulture); }

        public string MeterTip
        {
            get
            {
                if (UsageFraction < 0) return null;
                return "Context: " + Tokens(usedTok) + " of " + Tokens(ctxTok) + " tokens (" + PercentText + ")\nOlder messages are summarized automatically when it fills up.\nClick to compact now, or type /compact.";
            }
        }

        public Point AttachAnchor { get { return new Point(attachAt.X, attachAt.Y - UI.S(4)); } }
        public Point MeterAnchor { get { return meterAt.IsEmpty ? new Point(UI.S(8), UnderY) : new Point(meterAt.X, meterAt.Y - UI.S(2)); } }
        public Point UsageAnchor { get { return usageAt.IsEmpty ? MeterAnchor : new Point(usageAt.X, usageAt.Y - UI.S(2)); } }

        public bool HasAttachments { get { return attachments.Count > 0; } }
        public bool HasPictures { get { return PictureCount > 0; } }
        public int PictureCount { get { return Attachments.Pictures(attachments); } }
        public int FileCount { get { return attachments.Count - PictureCount; } }

        public bool Add(Attachment a)
        {
            if (a == null) return false;
            foreach (Attachment o in attachments) if (a.Path != null && string.Equals(o.Path, a.Path, StringComparison.OrdinalIgnoreCase)) return false;
            attachments.Add(a);
            Relayout();
            return true;
        }

        public List<Attachment> TakeAttachments()
        {
            List<Attachment> l = new List<Attachment>(attachments);
            attachments.Clear();
            DropThumbs();
            Relayout();
            return l;
        }

        public void RemoveAttachment(int i)
        {
            if (i < 0 || i >= attachments.Count) return;
            Attachment a = attachments[i];
            attachments.RemoveAt(i);
            Bitmap b;
            if (thumbs.TryGetValue(a, out b)) { thumbs.Remove(a); if (b != null) b.Dispose(); }
            hoverTile = -1;
            hoverRemove = false;
            tip.Hide(this);
            Relayout();
        }

        void DropThumbs()
        {
            foreach (Bitmap b in thumbs.Values) if (b != null) b.Dispose();
            thumbs.Clear();
            hoverTile = -1;
            hoverRemove = false;
        }

        public void Relook(Attachment a)
        {
            if (!attachments.Contains(a)) return;
            Bitmap b;
            if (thumbs.TryGetValue(a, out b)) { if (b != null) b.Dispose(); thumbs.Remove(a); }
            Relayout();
        }

        Bitmap Thumb(Attachment a, Size size)
        {
            Bitmap b;
            if (thumbs.TryGetValue(a, out b) && (b == null || b.Size == size)) return b;
            if (b != null) b.Dispose();
            b = Attachments.Cover(a.Shown, size.Width, size.Height);
            thumbs[a] = b;
            return b;
        }

        int TileH { get { return UI.S(48); } }

        int LayoutTiles(int width, List<Rectangle> into)
        {
            if (into != null) { into.Clear(); hiddenTiles = 0; }
            if (attachments.Count == 0) return 0;
            int left = UI.S(12), right = width - UI.S(12), gap = UI.S(6), top = UI.S(12) + (ShowContextLine ? UI.S(30) : 0);
            int x = left, row = 0, shown = 0;
            for (int i = 0; i < attachments.Count; i++)
            {
                Attachment a = attachments[i];
                int w = a.Picture ? TileH : Attachments.FileWidth(null, a, Font, Fonts.Small, UI.S(22), Math.Max(UI.S(60), right - left));
                if (x > left && x + w > right) { row++; x = left; }
                if (row >= 2) break;
                if (into != null) into.Add(new Rectangle(x, top + row * (TileH + gap), w, TileH));
                x += w + gap;
                shown++;
            }
            if (into != null) hiddenTiles = attachments.Count - shown;
            int rows = Math.Min(2, row + 1);
            return rows * TileH + (rows - 1) * gap + UI.S(8);
        }

        int LineH { get { return (int)Math.Ceiling(Box.Font.GetHeight()) + UI.S(1); } }
        int Ctl { get { return UI.S(32); } }
        int RowH { get { return UI.S(50); } }
        int UnderH { get { return UI.S(32); } }
        int UnderY { get { return Height - UnderH + UI.S(5); } }
        int CardH { get { return Height - UnderH; } }

        bool HasContent { get { return Box.TextLength > 0 || attachments.Count > 0; } }
        bool StopMode { get { return running && !HasContent; } }

        int WaveW(int width) { return width >= UI.S(520) ? UI.S(132) : width >= UI.S(380) ? UI.S(76) : UI.S(44); }

        int Place(int width, int cardH)
        {
            int gap = UI.S(4), y = cardH - RowH + (RowH - Ctl) / 2, x = width - UI.S(9);
            attachAt = new Rectangle(UI.S(9), y, Ctl, Ctl);
            sendAt = voiceAt = micAt = endAt = waveAtRect = Rectangle.Empty;
            Rectangle last = new Rectangle(x - Ctl, y, Ctl, Ctl);
            x -= Ctl + gap;
            bool idle = !HasContent && micState == 0 && !handsFree && micVisible;
            if (idle && !running) voiceAt = last; else sendAt = last;
            if (!micVisible) return x - UI.S(4);
            x -= Ctl;
            if (handsFree)
            {
                endAt = new Rectangle(x, y, Ctl, Ctl);
                int w = Math.Min(UI.S(96), WaveW(width) + UI.S(20));
                x -= gap + w;
                voiceAt = new Rectangle(x, y, w, Ctl);
                return x - UI.S(8);
            }
            micAt = new Rectangle(x, y, Ctl, Ctl);
            if (idle && running) { x -= gap + Ctl; voiceAt = new Rectangle(x, y, Ctl, Ctl); }
            if (micState == 1)
            {
                int w = WaveW(width);
                x -= UI.S(8) + w;
                waveAtRect = new Rectangle(x, y + UI.S(5), w, Ctl - UI.S(10));
            }
            return x - UI.S(8);
        }

        bool NeedsRoom(int width)
        {
            string t = Box.Text;
            if (t.Length == 0) return false;
            if (t.Length > 600 || t.IndexOf('\n') >= 0) return true;
            int room = Place(width, RowH) - (attachAt.Right + UI.S(6));
            Place(Width, CardH);
            return TextRenderer.MeasureText(t, Box.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width > room - UI.S(14);
        }

        int TextLines(int width)
        {
            string t = Box.Text;
            if (width <= 0 || t.Length == 0) return 1;
            if (Math.Abs(Box.Width - width) <= 1)
            {
                int n = Native.LineCount(Box);
                if (n > 0) return n;
            }
            if (t.Length > 6000) t = t.Substring(0, 6000);
            Size s = TextRenderer.MeasureText(t.EndsWith("\n") ? t + " " : t, Box.Font, new Size(width - UI.S(4), 10000), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
            return Math.Max(1, (int)Math.Ceiling(s.Height / (double)Box.Font.GetHeight()));
        }

        public int PreferredHeight(int width)
        {
            int h = RowH + UnderH;
            if (NeedsRoom(width)) h += UI.S(14) + Math.Min(12, Math.Max(1, TextLines(width - UI.S(34)))) * LineH - UI.S(2);
            if (ShowContextLine) h += UI.S(32);
            int t = LayoutTiles(width, null);
            return h + t + (t > 0 ? UI.S(4) : 0);
        }

        void Relayout()
        {
            int h = PreferredHeight(Width);
            if (h != lastH) { lastH = h; if (HeightChanged != null) HeightChanged(this, EventArgs.Empty); }
            PerformLayout();
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Width < 10 || Height < 10) return;
            tall = NeedsRoom(Width);
            int tile = LayoutTiles(Width, tiles), right = Place(Width, CardH);
            if (tall)
            {
                int top = UI.S(14) + (ShowContextLine ? UI.S(30) : 0) + tile;
                Box.SetBounds(UI.S(17), top, Width - UI.S(34), Math.Max(LineH, CardH - RowH - top + UI.S(2)));
            }
            else
            {
                int left = attachAt.Right + UI.S(6);
                Box.SetBounds(left, attachAt.Y + (Ctl - LineH) / 2 + UI.S(1), Math.Max(UI.S(20), right - left), LineH);
            }
            Under();
        }

        void Under()
        {
            int y = UnderY, h = UI.S(26), x, end = Width - UI.S(2);
            int lw = levelChip.PreferredWidth;
            levelChip.SetBounds(end - lw, y, lw, h);
            end -= lw + UI.S(2);
            speakAt = new Rectangle(attachAt.X + (attachAt.Width - UI.S(28)) / 2, y, UI.S(28), h);
            x = speakAt.Right;
            meterAt = usageAt = planAt = Rectangle.Empty;
            meterText = usageText = false;
            int want = Math.Min(Model.PreferredWidth, UI.S(300)), room = end - x - Math.Min(want, UI.S(110));
            int bare = UI.S(28);
            if (plan)
            {
                int w = TextRenderer.MeasureText("Plan first", Font, Size.Empty, TextFormatFlags.NoPadding).Width + UI.S(48);
                if (w <= room) { planAt = new Rectangle(x, y, w, h); x += w + UI.S(2); room -= w + UI.S(2); }
            }
            if (UsageFraction >= 0 && bare <= room)
            {
                int t = TextRenderer.MeasureText(PercentText, Font, Size.Empty, TextFormatFlags.NoPadding).Width + UI.S(7);
                meterText = bare + t <= room;
                int w = bare + (meterText ? t : 0);
                meterAt = new Rectangle(x, y, w, h);
                x += w;
                room -= w;
            }
            if (geminiUsage != null && bare <= room)
            {
                int t = TextRenderer.MeasureText(UsageText, Font, Size.Empty, TextFormatFlags.NoPadding).Width + UI.S(7);
                usageText = bare + t <= room;
                int w = bare + (usageText ? t : 0);
                usageAt = new Rectangle(x, y, w, h);
                x += w;
            }
            int mw = Math.Max(UI.S(40), Math.Min(want, end - x - UI.S(4)));
            Model.Visible = end - x >= UI.S(44);
            Model.SetBounds(end - mw, y, mw, h);
            string modelTip = mw < Model.PreferredWidth && !string.IsNullOrEmpty(Model.AccessibleDescription) ? Model.AccessibleDescription : "Choose the model and how much it thinks";
            if (tip.GetToolTip(Model) != modelTip) tip.SetToolTip(Model, modelTip);
        }

        Rectangle ContextRect
        {
            get
            {
                int w = Math.Min(Width - UI.S(24), TextRenderer.MeasureText(contextLabel ?? "", Font).Width + UI.S(52));
                return new Rectangle(UI.S(12), UI.S(12), w, UI.S(24));
            }
        }

        Rectangle ContextCloseRect { get { if (!ShowContextLine) return Rectangle.Empty; Rectangle r = ContextRect; return new Rectangle(r.Right - UI.S(23), r.Y + UI.S(2), UI.S(20), UI.S(20)); } }

        Color OnAccent { get { return th.HighContrast ? SystemColors.HighlightText : th.Dark ? Color.Black : Color.White; } }

        Color Lift(Color c, bool hot) { return hot ? Theme.Blend(c, th.Dark ? Color.White : Color.Black, 0.12) : c; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Around);
            Rectangle card = new Rectangle(0, 0, Width - 1, CardH - 1);
            Glyphs.FillRound(g, th.InputBack, card, UI.S(20));
            Glyphs.DrawRound(g, Box.Focused ? Theme.Blend(th.InputBorder, th.Fore, 0.3) : th.InputBorder, card, UI.S(20));
            if (ShowContextLine)
            {
                Rectangle chip = ContextRect;
                Glyphs.FillRound(g, hover == OnContext ? th.ButtonHover : th.Chrome, chip, UI.S(8));
                Glyphs.Draw("file", g, new Rectangle(chip.X + UI.S(6), chip.Y, UI.S(14), chip.Height), th.ChromeDim);
                TextRenderer.DrawText(g, contextLabel, Font, new Rectangle(chip.X + UI.S(24), chip.Y, chip.Width - UI.S(48), chip.Height), th.ChromeFore, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                Glyphs.X(g, ContextCloseRect, th.ChromeDim, UI.S(3));
            }
            for (int i = 0; i < tiles.Count && i < attachments.Count; i++)
            {
                Attachment a = attachments[i];
                Rectangle tr = tiles[i];
                if (a.Picture) Attachments.DrawPicture(g, th, tr, Thumb(a, tr.Size));
                else Attachments.DrawFile(g, th, tr, a, Font, Fonts.Small, th.Chrome, UI.S(22));
                if (hoverTile == i) Attachments.DrawRemove(g, th, Attachments.RemoveRect(tr), hoverRemove);
            }
            if (hiddenTiles > 0 && tiles.Count > 0)
            {
                Rectangle last = tiles[tiles.Count - 1];
                string more = "+" + hiddenTiles.ToString(CultureInfo.InvariantCulture);
                int mw = TextRenderer.MeasureText(more, Font).Width + UI.S(8);
                if (last.Right + UI.S(6) + mw <= Width - UI.S(12))
                    TextRenderer.DrawText(g, more, Font, new Rectangle(last.Right + UI.S(6), last.Y, mw, last.Height), th.ChromeDim, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            Icon(g, "attach", attachAt, OnAttach, th.ChromeFore);
            PaintMic(g);
            PaintVoice(g);
            PaintSend(g);
            PaintUnder(g);
        }

        void Icon(Graphics g, string name, Rectangle r, int id, Color c)
        {
            if (r.IsEmpty) return;
            if (hover == id) Glyphs.Hover(g, th, th.ButtonHover, r, r.Height / 2);
            Glyphs.Draw(name, g, r, c);
        }

        void Disc(Graphics g, Rectangle r, Color c)
        {
            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, RectangleF.Inflate(r, -0.5f, -0.5f));
            g.SmoothingMode = sm;
        }

        void Arc(Graphics g, Rectangle r, Color track, Color c, float from, float sweep, float inset, float weight = 2f)
        {
            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float pw = Math.Max(1.5f, weight * UI.Scale);
            RectangleF a = RectangleF.Inflate(r, -inset - pw / 2, -inset - pw / 2);
            if (track != Color.Empty) using (Pen p = new Pen(track, pw)) g.DrawEllipse(p, a);
            using (Pen p = new Pen(c, pw)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, a, from, sweep); }
            g.SmoothingMode = sm;
        }

        void Bars(Graphics g, float[] level, Rectangle r, Color strong, Color faint, bool fade)
        {
            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float bw = Math.Max(2f, 2.5f * UI.Scale), step = bw + Math.Max(2f, 2.5f * UI.Scale);
            int n = Math.Min(level.Length, (int)((r.Width + step - bw) / step));
            float x0 = r.X + (r.Width - (n * step - (step - bw))) / 2f;
            for (int i = 0; i < n; i++)
            {
                float v = level[((waveAt - (n - 1 - i)) % level.Length + level.Length) % level.Length];
                float h = Math.Max(bw, (float)Math.Pow(v, 0.8) * r.Height), y = r.Y + (r.Height - h) / 2f;
                Color c = fade ? Theme.Blend(strong, faint, Math.Max(0, 0.75 - 1.1 * i / Math.Max(1.0, n - 1))) : strong;
                if (v < 0.04f && fade) c = Theme.Blend(c, faint, 0.5);
                using (GraphicsPath p = Glyphs.RoundF(new RectangleF(x0 + i * step, y, bw, h), bw / 2f))
                using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
            }
            g.SmoothingMode = sm;
        }

        void PaintMic(Graphics g)
        {
            if (micAt.IsEmpty) return;
            if (micState == 1)
            {
                Bars(g, wave, waveAtRect, th.Accent, th.InputBack, true);
                Disc(g, micAt, Lift(th.Accent, hover == OnMic));
                Glyphs.Draw("stop", g, micAt, OnAccent);
                return;
            }
            if (micState == 2)
            {
                Disc(g, micAt, th.ButtonHover);
                Glyphs.Draw("mic", g, micAt, th.ChromeDim);
                Arc(g, micAt, Color.Empty, th.Accent, (Environment.TickCount / 3) % 360, 90, 0);
                return;
            }
            Icon(g, "mic", micAt, OnMic, th.ChromeFore);
            double pr = MicProgress != null ? MicProgress() : -1;
            if (pr >= 0) Arc(g, micAt, Theme.Blend(th.ChromeDim, th.InputBack, th.Dark ? 0.62 : 0.7), th.Accent, -90, (float)Math.Max(6, 360 * Math.Min(1, pr)), 0);
        }

        void PaintVoice(Graphics g)
        {
            if (voiceAt.IsEmpty) return;
            if (!handsFree) { Icon(g, "voice", voiceAt, OnVoice, th.ChromeFore); return; }
            Color pill = hears ? th.Accent : th.ButtonHover;
            Glyphs.FillRound(g, Lift(pill, hover == OnVoice), voiceAt, voiceAt.Height / 2);
            Bars(g, wave, Rectangle.Inflate(voiceAt, -UI.S(14), -UI.S(8)), hears ? OnAccent : th.ChromeDim, pill, false);
            Disc(g, endAt, hover == OnEnd ? Theme.Blend(th.ButtonHover, th.Fore, 0.12) : th.ButtonHover);
            Glyphs.Draw("cross", g, endAt, th.Fore);
        }

        void PaintSend(Graphics g)
        {
            if (sendAt.IsEmpty) return;
            bool stop = StopMode, can = stop || HasContent;
            Color fill = stop ? th.Fore : can ? th.Accent : th.ButtonHover;
            Disc(g, sendAt, can ? Lift(fill, hover == OnSend) : fill);
            if (sendRing >= 0) Arc(g, sendAt, Theme.Blend(th.Accent, th.InputBack, 0.65), th.Fore, -90, (float)Math.Max(4, 360 * sendRing), -UI.S(3));
            Glyphs.Draw(stop ? "stop" : "send", g, sendAt, stop ? th.Back : can ? OnAccent : th.ChromeDim);
        }

        void PaintUnder(Graphics g)
        {
            Color track = th.HighContrast ? th.ChromeDim : Theme.Blend(th.ChromeDim, Around, th.Dark ? 0.62 : 0.7);
            if (hover == OnSpeak) Glyphs.Hover(g, th, th.ButtonHover, speakAt, UI.S(7));
            if (speaking)
            {
                int h = UI.S(14);
                Bars(g, told, new Rectangle(speakAt.X + UI.S(5), speakAt.Y + (speakAt.Height - h) / 2, speakAt.Width - UI.S(10), h), th.Accent, Around, false);
            }
            else Glyphs.Draw(speakOn || handsFree ? "speaker" : "speakeroff", g, speakAt, speakOn || handsFree ? th.Accent : hover == OnSpeak ? th.Fore : th.ChromeDim);
            const TextFormatFlags side = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            if (!planAt.IsEmpty)
            {
                Glyphs.FillRound(g, hover == OnPlan ? th.ButtonHover : Theme.Blend(th.Accent, Around, 0.84), planAt, UI.S(7));
                Glyphs.Draw("map", g, new Rectangle(planAt.X + UI.S(6), planAt.Y, UI.S(16), planAt.Height), th.Accent);
                TextRenderer.DrawText(g, "Plan first", Font, new Rectangle(planAt.X + UI.S(26), planAt.Y, planAt.Width - UI.S(44), planAt.Height), th.Accent, side);
                Glyphs.X(g, new Rectangle(planAt.Right - UI.S(20), planAt.Y, UI.S(16), planAt.Height), hover == OnPlan ? th.Fore : th.ChromeDim, UI.S(3));
            }
            if (!meterAt.IsEmpty)
            {
                double f = UsageFraction;
                if (hover == OnMeter) Glyphs.Hover(g, th, th.ButtonHover, meterAt, UI.S(7));
                Color c = LevelColor(f, th.ChromeDim);
                int ring = UI.S(14);
                Rectangle at = new Rectangle(meterAt.X + UI.S(7), meterAt.Y + (meterAt.Height - ring) / 2, ring, ring);
                Arc(g, at, track, c, -90, (float)Math.Max(6, 360 * f), 0, 1.5f);
                if (meterText) TextRenderer.DrawText(g, PercentText, Font, new Rectangle(at.Right + UI.S(6), meterAt.Y, meterAt.Width, meterAt.Height), f >= 0.7 ? c : th.ChromeDim, side);
            }
            if (!usageAt.IsEmpty)
            {
                DateTime now = DateTime.UtcNow;
                if (hover == OnUsage) Glyphs.Hover(g, th, th.ButtonHover, usageAt, UI.S(7));
                int bw = UI.S(15), bh = Math.Max(3, UI.S(4)), gap = Math.Max(2, UI.S(3)), bx = usageAt.X + UI.S(6), by = usageAt.Y + (usageAt.Height - bh * 2 - gap) / 2;
                SmoothingMode sm = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                UsageBar(g, new Rectangle(bx, by, bw, bh), geminiUsage.Short, now, track);
                UsageBar(g, new Rectangle(bx, by + bh + gap, bw, bh), geminiUsage.Weekly, now, track);
                g.SmoothingMode = sm;
                double top = geminiUsage.Top(now) / 100.0;
                if (usageText) TextRenderer.DrawText(g, UsageText, Font, new Rectangle(bx + bw + UI.S(6), usageAt.Y, usageAt.Width, usageAt.Height), LevelColor(top, th.ChromeDim), side);
            }
        }

        Color LevelColor(double fraction, Color normal)
        {
            Color warn = th.Dark ? Color.FromArgb(0xF5, 0x9E, 0x0B) : Color.FromArgb(0xB4, 0x53, 0x09);
            return th.HighContrast ? th.Fore : fraction >= 0.9 ? th.Error : fraction >= 0.7 ? warn : normal;
        }

        void UsageBar(Graphics g, Rectangle r, GeminiWindow w, DateTime now, Color track)
        {
            Glyphs.FillRound(g, track, r, r.Height / 2);
            double f = w == null ? 0 : w.Now(now) / 100.0;
            if (f <= 0) return;
            int fw = Math.Max(r.Height, (int)Math.Round(r.Width * Math.Min(1.0, f)));
            Glyphs.FillRound(g, LevelColor(f, th.ChromeDim), new Rectangle(r.X, r.Y, fw, r.Height), r.Height / 2);
        }

        int At(Point p)
        {
            if (sendAt.Contains(p)) return OnSend;
            if (endAt.Contains(p)) return OnEnd;
            if (voiceAt.Contains(p)) return OnVoice;
            if (micAt.Contains(p) || waveAtRect.Contains(p)) return OnMic;
            if (attachAt.Contains(p)) return OnAttach;
            if (speakAt.Contains(p)) return OnSpeak;
            if (planAt.Contains(p)) return OnPlan;
            if (meterAt.Contains(p)) return OnMeter;
            if (usageAt.Contains(p)) return OnUsage;
            if (ContextCloseRect.Contains(p)) return OnContext;
            return None;
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new PartsAccessible(this, AccParts); }

        List<AccPart> AccParts()
        {
            List<AccPart> l = new List<AccPart>();
            KeyValuePair<int, Rectangle>[] all = { new KeyValuePair<int, Rectangle>(OnAttach, attachAt), new KeyValuePair<int, Rectangle>(OnMic, micAt), new KeyValuePair<int, Rectangle>(OnVoice, voiceAt), new KeyValuePair<int, Rectangle>(OnSend, sendAt),
                new KeyValuePair<int, Rectangle>(OnEnd, endAt), new KeyValuePair<int, Rectangle>(OnSpeak, speakAt), new KeyValuePair<int, Rectangle>(OnMeter, meterAt), new KeyValuePair<int, Rectangle>(OnUsage, usageAt), new KeyValuePair<int, Rectangle>(OnPlan, planAt), new KeyValuePair<int, Rectangle>(OnContext, ContextCloseRect) };
            foreach (KeyValuePair<int, Rectangle> z in all)
            {
                string name = z.Value.IsEmpty ? null : TipOf(z.Key);
                int zone = z.Key;
                if (!string.IsNullOrEmpty(name)) l.Add(new AccPart(z.Value, name, AccessibleRole.PushButton, delegate { Press(zone); }));
            }
            return l;
        }

        string TipOf(int id)
        {
            switch (id)
            {
                case OnSend: return !StopMode && !HasContent ? null : StopMode ? "Stop (Esc)" : running ? "Send to the agent while it works" : "Send (Enter)";
                case OnEnd: return "End voice mode";
                case OnVoice: return !handsFree ? "Voice mode: talk with the agent" : speaking ? "Stop talking" : "End voice mode";
                case OnMic:
                    if (micState == 1) return "Stop dictating (Esc)";
                    if (micState == 2) return Dictating ? "Writing down the last words..." : "Getting ready...";
                    return MicTip != null ? MicTip() : "Dictate";
                case OnAttach: return "Attach files, plan first and more";
                case OnSpeak: return speaking ? "Stop reading aloud" : handsFree ? "Replies are read aloud in voice mode" : speakOn ? "Replies are read aloud. Click to turn it off" : "Read replies aloud";
                case OnPlan: return "The agent shows you a plan before it changes anything. Click to turn it off (Shift+Tab)";
                case OnMeter: return MeterTip;
                case OnUsage: return geminiUsage == null ? null : geminiUsage.Tip(DateTime.UtcNow);
                case OnContext: return "Don't send this";
            }
            return null;
        }

        void RefreshTip() { if (hover != None) tip.SetToolTip(this, TipOf(hover)); }

        int TileAt(Point p, out bool remove)
        {
            remove = false;
            for (int i = 0; i < tiles.Count; i++)
                if (tiles[i].Contains(p)) { remove = Attachments.RemoveRect(tiles[i]).Contains(p); return i; }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool rm;
            int id = At(e.Location), ti = TileAt(e.Location, out rm);
            if (id == hover && ti == hoverTile && rm == hoverRemove) return;
            hover = id;
            hoverTile = ti;
            hoverRemove = rm;
            Cursor = id != None || rm ? Cursors.Hand : ti >= 0 || e.Y >= CardH ? Cursors.Default : Cursors.IBeam;
            tip.Hide(this);
            tip.SetToolTip(this, id != None ? TipOf(id) : rm ? "Remove" : ti >= 0 ? Attachments.Tip(attachments[ti]) : null);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = None;
            hoverRemove = false;
            hoverTile = -1;
            tip.SetToolTip(this, null);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || Press(At(e.Location))) return;
            bool rm;
            int ti = TileAt(e.Location, out rm);
            if (ti >= 0 && rm) { RemoveAttachment(ti); return; }
            Box.Focus();
        }

        bool Press(int zone)
        {
            switch (zone)
            {
                case OnSend: if (StopMode) Raise(StopRequested); else if (HasContent) Raise(SendRequested); return true;
                case OnEnd: Raise(VoiceClicked); return true;
                case OnVoice: if (handsFree && speaking) ReadAloud.Stop(); else Raise(VoiceClicked); return true;
                case OnMic: Raise(MicClicked); return true;
                case OnAttach: Raise(AttachClicked); return true;
                case OnSpeak: if (speaking) ReadAloud.Stop(); else if (!handsFree) Raise(SpeakClicked); return true;
                case OnPlan: FlipPlan(); return true;
                case OnMeter: Raise(MeterClicked); return true;
                case OnUsage: Raise(UsageClicked); return true;
                case OnContext: contextOff = true; Relayout(); Raise(ContextCleared); return true;
            }
            return false;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Shift | Keys.Tab) && Box.Focused)
            {
                FlipPlan();
                return true;
            }
            if (keyData == Keys.Tab && Box.Focused && KeyFilter != null && KeyFilter(Keys.Tab)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void OnBoxKey(object sender, KeyEventArgs e)
        {
            bool bare = !e.Shift && !e.Control && !e.Alt;
            if (KeyFilter != null && bare && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape) && KeyFilter(e.KeyCode))
            {
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
            if (e.KeyCode == Keys.Enter && bare)
            {
                e.Handled = e.SuppressKeyPress = true;
                Raise(SendRequested);
            }
            else if (e.KeyCode == Keys.Escape && handsFree)
            {
                e.Handled = e.SuppressKeyPress = true;
                Raise(VoiceClicked);
            }
            else if (e.KeyCode == Keys.Escape && Dictating)
            {
                e.Handled = e.SuppressKeyPress = true;
                Raise(MicClicked);
            }
            else if (e.KeyCode == Keys.Escape && running)
            {
                e.Handled = e.SuppressKeyPress = true;
                Raise(StopRequested);
            }
            else if (e.KeyCode == Keys.Up && bare && !HasContent && EditLastRequested != null)
            {
                e.Handled = e.SuppressKeyPress = true;
                Raise(EditLastRequested);
            }
            else if (((e.KeyCode == Keys.V && e.Modifiers == Keys.Control) || (e.KeyCode == Keys.Insert && e.Modifiers == Keys.Shift)) && CanPasteAttachment())
            {
                e.Handled = e.SuppressKeyPress = true;
                PasteAttachment();
            }
        }
    }
}
