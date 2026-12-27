using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MinGent
{
    abstract class WordChip : Control
    {
        protected readonly Glows glow, push;
        protected Theme th = Theme.Light(Color.SteelBlue);
        public Color Surface = Color.Empty;
        public event Action Turning;

        protected WordChip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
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

        public abstract bool Settled { get; }

        protected void Turned() { Invalidate(); if (Turning != null) Turning(); }

        protected int Band { get { return Math.Max(0, (Height - Font.Height) / 2); } }

        protected int Lines(float d) { return (int)Math.Round(d * (Font.Height + UI.S(4))); }

        protected Color Ground(Graphics g, Color plain)
        {
            Color c = Surface.IsEmpty ? plain : Surface;
            Composer.Behind(g, this, c);
            return c;
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != 0x46) return;
            int at = IntPtr.Size * 2 + 16, how = Marshal.ReadInt32(m.LParam, at);
            if ((how & 1) == 0) Marshal.WriteInt32(m.LParam, at, how | 0x100);
        }
    }

    class TextChip : WordChip
    {
        struct Said { public string Text; public bool Warn; }

        readonly Drum drum;
        bool alarm;

        public TextChip()
        {
            AccessibleRole = AccessibleRole.ButtonDropDown;
            drum = new Drum(this, Turned);
        }

        protected override void Dispose(bool disposing) { if (disposing) drum.Dispose(); base.Dispose(disposing); }

        public void Say(string text, bool warn)
        {
            if (text == Text && warn == alarm) return;
            bool first = Text.Length == 0;
            alarm = warn;
            Text = text;
            drum.Turn(new Said { Text = text, Warn = warn }, 1, !first);
        }

        public override bool Settled { get { return drum.Still; } }

        int Need(string t) { return TextRenderer.MeasureText(t, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + UI.S(16); }

        public int PreferredWidth { get { return drum.Still ? Need(Text) : (int)Math.Round(drum.Size(delegate(object o) { return Need(((Said)o).Text); }, true)); } }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); glow.On = true; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); glow.On = push.On = false; }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) push.On = true; }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); push.On = false; }

        void Word(Graphics g, string t, bool warn, Color ground, float a, int y)
        {
            if (a <= 0 || t.Length == 0) return;
            Color c = warn && !th.HighContrast ? th.Error : Theme.Blend(th.ChromeFore, th.Fore, glow.Value);
            int need = Need(t);
            TextRenderer.DrawText(g, t, Font, new Rectangle(Width - need, y, need, Height), a >= 1 ? c : Theme.Blend(ground, c, a),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | (drum.Still ? 0 : TextFormatFlags.PreserveGraphicsClipping));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color ground = Ground(g, th.Back);
            Glyphs.Hover(g, th, th.ButtonHover, new Rectangle(0, 0, Width - 1, Height - 1), UI.S(8), glow.Value, push.Value);
            ground = Theme.Blend(ground, th.ButtonHover, glow.Value);
            if (drum.Still) Word(g, Text, alarm, ground, 1, 0);
            else Drum.Slices(g, ClientRectangle, Band, delegate(float k) { drum.Paint(delegate(object o, float d) { Said s = (Said)o; Word(g, s.Text, s.Warn, ground, k * (1 - Math.Abs(d)), Lines(d)); }); });
        }
    }

    class Composer : Control
    {
        const int None = 0, OnAttach = 1, OnMic = 2, OnVoice = 3, OnSend = 4, OnSpeak = 5, OnMeter = 6, OnUsage = 7, OnContext = 9, OnEnd = 10;

        public readonly CueTextBox Box = new CueTextBox();
        public readonly ModelChip Model = new ModelChip();
        readonly TextChip levelChip = new TextChip();
        readonly ThemedTip tip = new ThemedTip();
        readonly System.Windows.Forms.Timer beat = new System.Windows.Forms.Timer();
        Theme th = Theme.Light(Color.SteelBlue);

        bool running, plan, speakOn, speaking, handsFree, micVisible, contextOff, tall;
        int menuShut = Environment.TickCount - 100000;
        int hover, micState, usedTok, ctxTok, hoverTile = -1, hiddenTiles, lastH;
        bool hoverRemove;
        double sendRing = -1;
        string level = "manual", contextLabel, prompt;
        GeminiUsage geminiUsage;
        Color backdrop = Color.Empty;
        readonly List<Attachment> attachments = new List<Attachment>();
        readonly List<Rectangle> tiles = new List<Rectangle>();
        readonly Dictionary<Attachment, Bitmap> thumbs = new Dictionary<Attachment, Bitmap>();
        readonly float[] told = new float[96];
        readonly SoundView sound = new SoundView();
        int waveAt;

        Rectangle attachAt, micAt, soundAt, voiceAt, sendAt, endAt, speakAt, meterAt, usageAt;
        bool meterText, usageText;

        public Func<double> MicLevel, MicProgress;
        public Func<bool> MicOpen;
        public Func<string> MicTip;
        public Func<Keys, bool> KeyFilter;
        bool dictating;
        int keptLines;

        public bool Dictating
        {
            get { return dictating; }
            set { if (dictating == value) return; dictating = value; sending = false; keptLines = 0; Relayout(); }
        }

        bool sending;

        public bool Sending { set { if (sending == value) return; sending = value; Invalidate(); } }

        public event EventHandler SendRequested, StopRequested, HeightChanged, ContextCleared, AttachClicked, ModelClicked, MicClicked, SpeakClicked, VoiceClicked, MeterClicked, UsageClicked, CustomizeAuto, EditLastRequested;
        public event Action<string> LevelChosen, Refused;
        public event Action<string[]> FilesDropped;

        const string IdleCue = "Ask anything, or describe a task";
        const string BusyCue = "Send a message, and the agent reads it at its next step";

        string Cue(string whole, string brief) { return Box.Width > 40 && TextRenderer.MeasureText(whole, Box.Font, Size.Empty, TextFormatFlags.NoPadding).Width > Box.Width - 8 ? brief : whole; }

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
            Box.Font = new Font(UI.Font.FontFamily, Settings.ChatSize * UI.Grow);
            Box.Cue = IdleCue;
            levelChip.AccessibleName = "Permission mode";
            levelChip.Say("Manual", false);
            Controls.Add(Box);
            Controls.Add(Model);
            Controls.Add(levelChip);
            sound.Visible = false;
            sound.Heard = delegate { return MicLevel != null && Hears ? MicLevel() : 0; };
            sound.Told = delegate { return ReadAloud.Level; };
            sound.FaceClicked += delegate { if (speaking) ReadAloud.Stop(); };
            Controls.Add(sound);
            levelChip.Turning += Under;
            Model.Turning += delegate { if (Model.Settled) Under(); };
            Model.ZoneChanged += delegate { ModelTip(); };
            ModelTip();
            tip.SetToolTip(levelChip, LevelTip);
            levelChip.Click += delegate { ShowLevelMenu(); };
            Model.Click += delegate { Raise(ModelClicked); };
            Box.KeyDown += OnBoxKey;
            Box.CanPasteOther = CanPasteAttachment;
            Box.PasteOther = PasteAttachment;
            Box.TextChanged += delegate { Relayout(); };
            lit = new Tween(this, 0, Invalidate);
            Box.GotFocus += delegate { lit.To(1, 180); };
            Box.LostFocus += delegate { lit.To(0, 180); };
            glow = Glows.Hover(this, Fresh);
            push = Glows.Press(this, Fresh);
        }

        readonly Tween lit;
        readonly Glows glow, push;

        float Heat(int zone) { return glow[zone.ToString(CultureInfo.InvariantCulture)]; }
        float Pushed(int zone) { return push[zone.ToString(CultureInfo.InvariantCulture)]; }

        void Fresh(string zone)
        {
            Rectangle r = Spot(int.Parse(zone, CultureInfo.InvariantCulture));
            if (r.IsEmpty) Invalidate(); else Invalidate(Rectangle.Inflate(r, UI.S(4), UI.S(4)));
        }

        Rectangle Spot(int zone)
        {
            switch (zone)
            {
                case OnAttach: return attachAt;
                case OnMic: return micAt;
                case OnVoice: return voiceAt;
                case OnSend: return sendAt;
                case OnSpeak: return speakAt;
                case OnMeter: return meterAt;
                case OnUsage: return usageAt;
                case OnEnd: return endAt;
            }
            return Rectangle.Empty;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { glow.Dispose(); push.Dispose(); lit.Dispose(); beat.Dispose(); tip.Dispose(); DropThumbs(); }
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
            set { if (handsFree == value) return; handsFree = value; RefreshTip(); UpdateCue(); UpdateMicTimer(); Relayout(); }
        }

        public double SendRing
        {
            get { return sendRing; }
            set
            {
                double v = value < 0 ? -1 : Math.Min(1, value);
                if (Math.Abs(v - sendRing) < 0.01) return;
                sendRing = v;
                sound.Due = handsFree ? v : -1;
                if (!handsFree) Invalidate(Rectangle.Inflate(sendAt, UI.S(4), UI.S(4)));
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
            Hear();
            waveAt = (waveAt + 1) % told.Length;
            told[waveAt] = speaking ? (float)Math.Max(0, Math.Min(1, ReadAloud.Level)) : 0f;
            if (handsFree && hears != Hears) { hears = !hears; UpdateCue(); }
            if (!on) return;
            Invalidate(Rectangle.Inflate(micAt, UI.S(2), UI.S(2)));
            if (sending) Invalidate(sendAt);
            if (speaking && !handsFree) Invalidate(speakAt);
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
            string cue = handsFree ? (speaking ? (hears ? "Speaking. Talk to interrupt" : "Speaking. Click the cat to stop it") : running ? "Working on it" : "Listening. It sends when you pause")
                : micState == 1 ? "Listening" : prompt ?? (running ? Cue(BusyCue, "Send a message") : Cue(IdleCue, "Ask anything"));
            if (Box.Cue != cue) { Box.Cue = cue; Box.Invalidate(); }
        }

        public bool Auto { get { return level != "manual"; } }

        public string Level
        {
            get { return level; }
            set
            {
                level = value == "auto" || value == "full" ? value : "manual";
                levelChip.Say(level == "full" ? "Full auto" : level == "auto" ? "Auto" : "Manual", level == "full");
                tip.SetToolTip(levelChip, LevelTip);
                PerformLayout();
            }
        }

        string LevelTip
        {
            get
            {
                return level == "full" ? "Full auto: the agent asks nothing in this chat until Mingent closes" : level == "auto" ? "Auto: the agent works on its own and asks " + Asks
                    : "Manual: the agent asks before commands, web access and changes outside the work folder";
            }
        }

        public string AutoLevel = "balanced";
        string Asks { get { return AutoLevel == "own" ? "only before the steps you chose" : AutoLevel == "careful" ? "before most steps" : "before risky steps"; } }

        void ShowLevelMenu()
        {
            if (unchecked(Environment.TickCount - menuShut) < 300) return;
            ContextMenuStrip m = Menus.Create(th);
            m.Items.Add(Menus.Choice("Manual", "Asks before commands, web access and changes outside the work folder", level == "manual", delegate { if (LevelChosen != null) LevelChosen("manual"); }));
            m.Items.Add(Menus.Choice("Auto", "Works on its own and asks " + Asks, level == "auto", delegate { if (LevelChosen != null) LevelChosen("auto"); }));
            ToolStripMenuItem full = Menus.Choice("Full auto", "Asks nothing in this chat until Mingent closes", level == "full", delegate { if (LevelChosen != null) LevelChosen("full"); });
            if (!th.HighContrast) full.ForeColor = th.Error;
            m.Items.Add(full);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Menus.Item("Choose what Auto asks about...", false, delegate { Raise(CustomizeAuto); }));
            m.Closed += delegate(object o, ToolStripDropDownClosedEventArgs ce)
            {
                bool over = false;
                try { over = levelChip.ClientRectangle.Contains(levelChip.PointToClient(Control.MousePosition)); } catch (Exception) { }
                if (ce.CloseReason == ToolStripDropDownCloseReason.AppClicked && over) menuShut = Environment.TickCount;
                BeginInvoke(new Action(delegate { m.Dispose(); }));
            };
            Menus.Open(m, levelChip, UI.S(2), Down);
        }

        public bool Plan { get { return plan; } set { plan = value; } }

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
            sound.SetTheme(t);
            Invalidate(true);
        }

        protected override void OnParentBackColorChanged(EventArgs e) { base.OnParentBackColorChanged(e); Surfaces(); Invalidate(true); }

        public static void Behind(Graphics g, Control child, Color ground)
        {
            g.Clear(ground);
            Composer c = child.Parent as Composer;
            if (c != null) Relief.Shadow(g, new Rectangle(-child.Left, -child.Top, c.Width, c.CardH), c.Radius, c.th, Relief.Box);
        }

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
                return "Context: " + Tokens(usedTok) + " of " + Tokens(ctxTok) + " tokens (" + PercentText + ")\nWhen it is full, older messages are summarized.\nClick to compact now, or type /compact.";
            }
        }

        public Point AttachAnchor { get { return new Point(attachAt.X, -UI.S(6)); } }
        public Point AttachBelow { get { return new Point(attachAt.X, CardH + UI.S(6)); } }
        public bool Down;
        public Point MeterAnchor { get { return meterAt.IsEmpty ? new Point(UI.S(8), UnderY) : new Point(meterAt.X, meterAt.Y - UI.S(2)); } }
        public Point UsageAnchor { get { return usageAt.IsEmpty ? MeterAnchor : new Point(usageAt.X, usageAt.Y - UI.S(2)); } }

        public Action<Action> Smooth;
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
        int Ctl { get { return UI.S(36); } }
        int RowH { get { return UI.S(52); } }
        public int Radius { get { return UI.S(26); } }
        public int CardHeight { get { return CardH; } }
        int UnderH { get { return UI.S(32); } }
        int Row { get { return handsFree ? UI.S(116) : RowH; } }
        int UnderY { get { return Height - UnderH + UI.S(5); } }
        int CardH { get { return Height - UnderH; } }

        bool HasContent { get { return Box.TextLength > 0 || attachments.Count > 0; } }
        bool StopMode { get { return running && !HasContent && !dictating; } }
        bool Sendable { get { return HasContent || dictating; } }

        int Place(int width, int cardH)
        {
            int gap = UI.S(4), y = cardH - Row + (Row - Ctl) / 2, x = width - UI.S(8);
            attachAt = new Rectangle(UI.S(8), y, Ctl, Ctl);
            sendAt = voiceAt = micAt = endAt = soundAt = Rectangle.Empty;
            Rectangle last = new Rectangle(x - Ctl, y, Ctl, Ctl);
            if (handsFree)
            {
                endAt = last;
                if (HasContent) sendAt = new Rectangle(last.X - gap - Ctl, y, Ctl, Ctl);
                int side = UI.S(8) + 2 * Ctl + gap + UI.S(8);
                if (width < UI.S(420)) side = UI.S(8) + Ctl + UI.S(6);
                soundAt = new Rectangle(side, cardH - Row, Math.Max(1, width - 2 * side), Row - UI.S(2));
                return x - UI.S(8);
            }
            x -= Ctl + gap;
            bool idle = !HasContent && micState == 0 && micVisible;
            if (idle && !running) voiceAt = last; else sendAt = last;
            if (!micVisible) return x - UI.S(4);
            x -= Ctl;
            micAt = new Rectangle(x, y, Ctl, Ctl);
            if (idle && running) { x -= gap + Ctl; voiceAt = new Rectangle(x, y, Ctl, Ctl); }
            if (dictating && micState != 0)
            {
                int left = attachAt.Right + UI.S(12);
                soundAt = new Rectangle(left, y + UI.S(1), Math.Max(1, micAt.X - UI.S(12) - left), Ctl - UI.S(2));
            }
            return x - UI.S(8);
        }

        bool NeedsRoom(int width)
        {
            if (dictating || handsFree) return true;
            string t = Box.Text;
            if (t.Length == 0) return false;
            if (t.Length > 600 || t.IndexOf('\n') >= 0) return true;
            int room = Place(width, Row) - (attachAt.Right + UI.S(6));
            Place(Width, CardH);
            return TextRenderer.MeasureText(t, Box.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width > (room - UI.S(14)) * (tall ? 0.75 : 1.0);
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
            int one = Math.Max(1, TextRenderer.MeasureText("Ag", Box.Font, new Size(10000, 10000), TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height);
            return Math.Max(1, (int)Math.Round(s.Height / (double)one));
        }

        public int LeastHeight { get { return RowH + UnderH; } }
        public SoundView Sound { get { return sound; } }

        public int PreferredHeight(int width)
        {
            int h = Row + UnderH;
            if (NeedsRoom(width)) h += UI.S(14) + Math.Min(12, Math.Max(dictating ? Math.Max(1, keptLines) : 1, TextLines(width - UI.S(34)))) * LineH - UI.S(2);
            if (ShowContextLine) h += UI.S(32);
            int t = LayoutTiles(width, null);
            return h + t + (t > 0 ? UI.S(4) : 0);
        }

        bool again;

        void Relayout()
        {
            if (Box.TextLength == 0) keptLines = 0;
            else if (dictating && tall) keptLines = Math.Max(keptLines, TextLines(Width - UI.S(34)));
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
                Box.SetBounds(UI.S(17), top, Width - UI.S(34), Math.Max(LineH, CardH - Row - top + UI.S(2)));
                if (Box.LinesAll <= Box.LinesShown) Native.ScrollLines(Box, -Native.FirstLine(Box));
                if (!again && PreferredHeight(Width) != lastH)
                {
                    again = true;
                    try { Relayout(); }
                    finally { again = false; }
                }
            }
            else
            {
                int left = attachAt.Right + UI.S(6);
                Box.SetBounds(left, attachAt.Y + (Ctl - LineH) / 2 + UI.S(1), Math.Max(UI.S(20), right - left), LineH);
                UpdateCue();
            }
            bool heard = !soundAt.IsEmpty && soundAt.Width > UI.S(30);
            if (heard) sound.Bounds = soundAt;
            sound.Visible = heard;
            Under();
        }

        void Hear()
        {
            sound.Talk = handsFree;
            sound.Due = handsFree ? sendRing : -1;
            sound.Mode = handsFree ? speaking ? ReadAloud.Audible ? SoundView.Speaking : SoundView.Working : running || micState == 2 ? SoundView.Working : SoundView.Listening : !dictating || micState == 0 ? SoundView.Off : micState == 2 ? SoundView.Working : SoundView.Listening;
            if (!Held && sound.Mode != SoundView.Off) sound.Begin();
        }

        public bool Held;

        void Under()
        {
            int y = UnderY, h = UI.S(26), x, end = Width - UI.S(2);
            int lw = levelChip.PreferredWidth;
            levelChip.SetBounds(end - lw, y, lw, h);
            end -= lw + UI.S(2);
            speakAt = new Rectangle(attachAt.X + (attachAt.Width - UI.S(28)) / 2, y, UI.S(28), h);
            x = speakAt.Right;
            meterAt = usageAt = Rectangle.Empty;
            meterText = usageText = false;
            int want = Math.Min(Model.PreferredWidth, UI.S(300)), room = end - x - Math.Min(want, UI.S(110));
            int bare = UI.S(28);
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
            ModelTip();
        }

        void ModelTip()
        {
            string t = Model.Zone == 2 ? "How much the model thinks before it answers" : Model.Width < Model.PreferredWidth && !string.IsNullOrEmpty(Model.AccessibleDescription) ? Model.AccessibleDescription : "Choose the model";
            if (tip.GetToolTip(Model) != t) tip.SetToolTip(Model, t);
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

        Color OnAccent { get { return th.OnAccent; } }

        Color Lift(Color c, bool hot) { return hot ? Theme.Blend(c, th.Dark ? Color.White : Color.Black, 0.12) : c; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Around);
            Rectangle card = new Rectangle(0, 0, Width, CardH);
            Relief.Shadow(g, card, Radius, th, Relief.Box);
            Relief.Fill(g, card, Radius, th.InputTop, th.InputBack, Theme.Blend(th.InputBorder, th.Fore, 0.28 * lit.Value), th.Shine);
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
            Glyphs.Hover(g, th, th.ButtonHover, r, r.Height / 2, Heat(id), Pushed(id));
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
                Relief.Disc(g, micAt, th.Fore, th, Heat(OnMic), true, Pushed(OnMic));
                Glyphs.Draw("stop", g, micAt, th.Back);
                return;
            }
            if (micState == 2)
            {
                Disc(g, micAt, th.ButtonHover);
                Glyphs.Draw("mic", g, micAt, th.ChromeDim);
                if (!dictating) Arc(g, micAt, Color.Empty, th.Accent, (Environment.TickCount / 3) % 360, 90, 0);
                return;
            }
            Icon(g, "mic", micAt, OnMic, th.ChromeFore);
            double pr = MicProgress != null ? MicProgress() : -1;
            if (pr >= 0) Arc(g, micAt, Theme.Blend(th.ChromeDim, th.InputBack, th.Dark ? 0.62 : 0.7), th.Accent, -90, (float)Math.Max(6, 360 * Math.Min(1, pr)), 0);
        }

        void PaintVoice(Graphics g)
        {
            if (!handsFree) { if (!voiceAt.IsEmpty) Icon(g, "voice", voiceAt, OnVoice, th.ChromeFore); return; }
            Glows.Shrink(g, endAt, Pushed(OnEnd), delegate { Disc(g, endAt, Theme.Blend(th.ButtonHover, th.Fore, 0.12 * Heat(OnEnd) + 0.05 * Pushed(OnEnd))); });
            Glyphs.Draw("cross", g, endAt, th.Fore);
        }

        void PaintSend(Graphics g)
        {
            if (sendAt.IsEmpty) return;
            bool stop = StopMode, can = stop || Sendable;
            Color fill = stop ? th.Fore : can ? th.Accent : th.ButtonHover;
            Relief.Disc(g, sendAt, fill, th, can ? Heat(OnSend) : 0, stop || !can, can ? Pushed(OnSend) : 0);
            if (sendRing >= 0 && !handsFree) Arc(g, sendAt, Theme.Blend(th.Accent, th.InputBack, 0.65), th.Fore, -90, (float)Math.Max(4, 360 * sendRing), -UI.S(3));
            if (sending) { Arc(g, sendAt, Color.Empty, OnAccent, (Environment.TickCount / 3) % 360, 100, UI.S(9)); return; }
            Glyphs.Draw(stop ? "stop" : "send", g, sendAt, stop ? th.Back : can ? OnAccent : th.ChromeDim);
        }

        void PaintUnder(Graphics g)
        {
            Color track = th.HighContrast ? th.ChromeDim : Theme.Blend(th.ChromeDim, Around, th.Dark ? 0.62 : 0.7);
            Glyphs.Hover(g, th, th.ButtonHover, speakAt, UI.S(8), Heat(OnSpeak), Pushed(OnSpeak));
            if (speaking && !handsFree)
            {
                int h = UI.S(14);
                Bars(g, told, new Rectangle(speakAt.X + UI.S(5), speakAt.Y + (speakAt.Height - h) / 2, speakAt.Width - UI.S(10), h), th.Accent, Around, false);
            }
            else Glyphs.Draw(speakOn || handsFree ? "speaker" : "speakeroff", g, speakAt, speakOn || handsFree ? th.Accent : Theme.Blend(th.ChromeDim, th.Fore, Heat(OnSpeak)));
            const TextFormatFlags side = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            if (!meterAt.IsEmpty)
            {
                double f = UsageFraction;
                Glyphs.Hover(g, th, th.ButtonHover, meterAt, UI.S(8), Heat(OnMeter), Pushed(OnMeter));
                Color c = LevelColor(f, th.ChromeDim);
                int ring = UI.S(14);
                Rectangle at = new Rectangle(meterAt.X + UI.S(7), meterAt.Y + (meterAt.Height - ring) / 2, ring, ring);
                Arc(g, at, track, c, -90, (float)Math.Max(6, 360 * f), 0, 1.5f);
                if (meterText) TextRenderer.DrawText(g, PercentText, Font, new Rectangle(at.Right + UI.S(6), meterAt.Y, meterAt.Width, meterAt.Height), f >= 0.7 ? c : th.ChromeDim, side);
            }
            if (!usageAt.IsEmpty)
            {
                DateTime now = DateTime.UtcNow;
                Glyphs.Hover(g, th, th.ButtonHover, usageAt, UI.S(8), Heat(OnUsage), Pushed(OnUsage));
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
            if (micAt.Contains(p)) return OnMic;
            if (attachAt.Contains(p)) return OnAttach;
            if (speakAt.Contains(p)) return OnSpeak;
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
                new KeyValuePair<int, Rectangle>(OnEnd, endAt), new KeyValuePair<int, Rectangle>(OnSpeak, speakAt), new KeyValuePair<int, Rectangle>(OnMeter, meterAt), new KeyValuePair<int, Rectangle>(OnUsage, usageAt), new KeyValuePair<int, Rectangle>(OnContext, ContextCloseRect) };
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
                case OnAttach: return "Attach files and more";
                case OnSpeak: return speaking ? "Stop reading aloud" : handsFree ? "Replies are read aloud in voice mode" : speakOn ? "Replies are read aloud. Click to turn it off" : "Read replies aloud";
                case OnMeter: return MeterTip;
                case OnUsage: return geminiUsage == null ? null : geminiUsage.Tip(DateTime.UtcNow);
                case OnContext: return "Don\u2019t send this";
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
            glow.To(id == None ? null : id.ToString(CultureInfo.InvariantCulture));
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = None;
            hoverRemove = false;
            hoverTile = -1;
            tip.SetToolTip(this, null);
            glow.To(null);
            push.To(null);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int id = e.Button == MouseButtons.Left ? At(e.Location) : None;
            if (id != None) push.To(id.ToString(CultureInfo.InvariantCulture));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            push.To(null);
            if (e.Button != MouseButtons.Left || Press(At(e.Location))) return;
            bool rm;
            int ti = TileAt(e.Location, out rm);
            if (ti >= 0 && rm) { if (Smooth != null) Smooth(delegate { RemoveAttachment(ti); }); else RemoveAttachment(ti); return; }
            Box.Focus();
        }

        bool Press(int zone)
        {
            switch (zone)
            {
                case OnSend: if (StopMode) Raise(StopRequested); else if (Sendable && !sending) Raise(SendRequested); return true;
                case OnEnd: Raise(VoiceClicked); return true;
                case OnVoice: if (handsFree && speaking) ReadAloud.Stop(); else Raise(VoiceClicked); return true;
                case OnMic: Raise(MicClicked); return true;
                case OnAttach: Raise(AttachClicked); return true;
                case OnSpeak: if (speaking) ReadAloud.Stop(); else if (!handsFree) Raise(SpeakClicked); return true;
                case OnMeter: Raise(MeterClicked); return true;
                case OnUsage: Raise(UsageClicked); return true;
                case OnContext: contextOff = true; Relayout(); Raise(ContextCleared); return true;
            }
            return false;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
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
