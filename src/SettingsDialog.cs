using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace MinGent
{
    class ThemedForm : Form
    {
        protected Theme Th;
        public const int WindowW = 900, WindowH = 640;

        public ThemedForm(Theme t, string title, int w, int h)
        {
            Th = t ?? Theme.Light(Color.SteelBlue);
            Text = title;
            Font = UI.Font;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Th.Chrome;
            ForeColor = Th.ChromeFore;
            base.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
            ClientSize = new Size(UI.S(w), UI.S(h));
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            ShowIcon = false;
            sheet = new Sheet(this, delegate { return Th; });
        }

        protected readonly Sheet sheet;
        bool sizable;
        CloseButton shut;
        protected Control Shut { get { return shut; } }

        public new FormBorderStyle FormBorderStyle
        {
            get { return sizable ? System.Windows.Forms.FormBorderStyle.Sizable : System.Windows.Forms.FormBorderStyle.FixedDialog; }
            set { sizable = value == System.Windows.Forms.FormBorderStyle.Sizable; }
        }

        public static int HeadH { get { return UI.S(64); } }

        protected int Write(string text, Font f, bool dim, int x, int y, int w)
        {
            Label l = Dialogs.MakeLabel(text, Th, dim);
            l.Font = f;
            if (!dim) l.ForeColor = Th.Fore;
            int h = Fonts.Height(text, f, w);
            l.SetBounds(x, y, w, h + UI.S(2));
            Controls.Add(l);
            return y + h;
        }

        protected void Lay(InputBox field, string verb, Action yes)
        {
            int pad = UI.S(24), w = ClientSize.Width - 2 * pad, y = Write(Text, Fonts.Question, false, pad, pad - UI.S(4), w) + UI.S(14);
            field.SetBounds(pad, y, w, Relief.High);
            Button ok = Dialogs.MakeButton(verb, Th, true), no = Dialogs.MakeButton("Cancel", Th, false);
            no.Location = new Point(ClientSize.Width - pad - no.Width, field.Bottom + UI.S(20));
            ok.Location = new Point(no.Left - UI.S(8) - ok.Width, no.Top);
            if (yes == null) ok.DialogResult = DialogResult.OK; else ok.Click += delegate { yes(); };
            no.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = no;
            Controls.AddRange(new Control[] { field, ok, no });
            ClientSize = new Size(ClientSize.Width, no.Bottom + pad);
        }

        protected static Rectangle TitleLine(int x, int w) { int h = Fonts.Title.Height + UI.S(4); return new Rectangle(x, UI.S(31) - h / 2, w, h); }

        protected void AddClose()
        {
            shut = new CloseButton(Th);
            shut.Click += delegate { Close(); };
            Controls.Add(shut);
            PlaceClose();
        }

        void PlaceClose()
        {
            if (shut == null) return;
            shut.Location = new Point(ClientSize.Width - shut.Width - UI.S(14), UI.S(14));
            shut.BringToFront();
        }

        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); PlaceClose(); }

        Rectangle back;
        protected virtual int DragH { get { return HeadH; } }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0xA3 && (int)m.WParam == 2)
            {
                if (!sizable) return;
                Rectangle room = Rectangle.Inflate(Screen.FromControl(this).WorkingArea, -UI.S(12), -UI.S(12));
                if (Bounds == room && !back.IsEmpty) Bounds = back;
                else { back = Bounds; Bounds = room; }
                return;
            }
            base.WndProc(ref m);
            if (m.Msg != 0x84 || (int)m.Result != 1) return;
            int v = unchecked((int)m.LParam.ToInt64());
            Point p = PointToClient(new Point((short)(v & 0xFFFF), (short)((v >> 16) & 0xFFFF)));
            if (sizable)
            {
                int g = UI.S(7);
                bool l = p.X < g, r = p.X >= ClientSize.Width - g, t = p.Y < g, b = p.Y >= ClientSize.Height - g;
                int hit = t ? (l ? 13 : r ? 14 : 12) : b ? (l ? 16 : r ? 17 : 15) : l ? 10 : r ? 11 : 0;
                if (hit != 0) { m.Result = (IntPtr)hit; return; }
            }
            if (p.Y < DragH) m.Result = (IntPtr)2;
        }

        bool cloaked, revealed;
        System.Windows.Forms.Timer reveal;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (ShowInTaskbar) try { Native.SetIcons(this, Cat.Icon(UI.S(16), Mood.Smug), Cat.Icon(UI.S(24), Mood.Smug)); } catch { }
            if (revealed || cloaked || !Native.Cloak(this, true)) return;
            cloaked = true;
            reveal = new System.Windows.Forms.Timer();
            reveal.Interval = 700;
            reveal.Tick += delegate { Reveal(); };
            reveal.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Reveal();
        }

        void Reveal()
        {
            if (reveal != null) { reveal.Stop(); reveal.Dispose(); reveal = null; }
            revealed = true;
            if (cloaked) { cloaked = false; Native.PaintNow(this); }
            sheet.Enter();
            Native.Cloak(this, false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && reveal != null) { reveal.Stop(); reveal.Dispose(); reveal = null; }
            base.Dispose(disposing);
        }

        public void Retheme(Theme t)
        {
            if (t == null || t == Th) return;
            Theme old = Th;
            Th = t;
            SuspendLayout();
            BackColor = t.Chrome;
            ForeColor = t.ChromeFore;
            Recolor(this, old, t);
            ResumeLayout();
            if (shut != null) shut.SetTheme(t);
            sheet.Redraw();
            ThemeScrollbars(this);
            Invalidate(true);
        }

        static void Recolor(Control root, Theme old, Theme t)
        {
            foreach (Control c in root.Controls)
            {
                IThemed themed = c as IThemed;
                if (themed != null) themed.SetTheme(t);
                else if (c is Label)
                {
                    int fc = c.ForeColor.ToArgb();
                    if (fc == old.ChromeDim.ToArgb()) c.ForeColor = t.ChromeDim;
                    else if (fc == old.Fore.ToArgb()) c.ForeColor = t.Fore;
                    else if (fc == old.ChromeFore.ToArgb()) c.ForeColor = t.ChromeFore;
                }
                else if (!(c is TextBoxBase))
                {
                    int bc = c.BackColor.ToArgb();
                    if (bc == old.Chrome.ToArgb()) c.BackColor = t.Chrome;
                    else if (bc == old.Card.ToArgb()) c.BackColor = t.Card;
                }
                if (c.HasChildren) Recolor(c, old, t);
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ThemeScrollbars(this);
            if (!Modal && StartPosition == FormStartPosition.CenterParent && Owner != null && Owner.Visible && Owner.WindowState != FormWindowState.Minimized)
            {
                Rectangle o = Owner.Bounds;
                Rectangle wa = Screen.FromRectangle(o).WorkingArea;
                int x = o.Left + (o.Width - Width) / 2, y = o.Top + (o.Height - Height) / 2;
                Location = new Point(Math.Max(wa.Left, Math.Min(x, wa.Right - Width)), Math.Max(wa.Top, Math.Min(y, wa.Bottom - Height)));
            }
        }

        protected InputBox MakeField(string value, bool password, bool multiline)
        {
            InputBox b = new InputBox("");
            b.Field = true;
            if (multiline)
            {
                b.Box.Multiline = true;
                b.Box.AcceptsReturn = true;
                b.Box.WordWrap = true;
            }
            b.SetTheme(Th);
            b.Box.Text = value ?? "";
            if (password) b.Box.UseSystemPasswordChar = true;
            return b;
        }

        protected ThemedCombo MakeCombo(string[] items, int selected)
        {
            return new ThemedCombo(Th, items, selected);
        }

        void ThemeScrollbars(Control root)
        {
            foreach (Control c in root.Controls)
            {
                TextBoxBase tb = c as TextBoxBase;
                ScrollableControl sc = c as ScrollableControl;
                if ((tb != null && tb.Multiline) || (sc != null && sc.AutoScroll))
                {
                    Control target = c;
                    Native.SetScrollbarTheme(target, Th);
                    target.HandleCreated += delegate { Native.SetScrollbarTheme(target, Th); };
                }
                if (c.HasChildren) ThemeScrollbars(c);
            }
        }
    }

    class SettingsDialog : ThemedForm
    {
        readonly Settings s;
        readonly NavList nav;
        readonly Panel body = new Panel();
        readonly List<ScrollHost> pages = new List<ScrollHost>();
        readonly Button ok, cancel;

        InputBox customUrl, customKey, customModel, workspace, instructions, memoryBox;
        ApiKeyRow anthropicKey, openaiKey, geminiKey, openrouterKey;
        SwitchRow geminiWeb;
        string geminiBrowser;
        string memoryOriginal = "";
        ThemedCombo engineCtx, engineKv, quickKey, dictMode, dictModel, dictCloud, speechMode, speechLocal, speechCloud, speechVoice;
        readonly Dictionary<string, string> voiceOf = new Dictionary<string, string>();
        FieldRow dictRow, speechRow;
        Segmented themeBox, accentBox;
        public Action DeleteAllChats;
        public Func<IWin32Window, Action<bool>, bool> WipeBrowser;
        public Func<IWin32Window, bool> EraseAll;
        public Action ResetAll;
        public Action<string> UpdateReady;
        public Action<string, string> PreviewLook;

        string ThemeChoice { get { return themeBox.SelectedIndex == 1 ? "light" : themeBox.SelectedIndex == 2 ? "dark" : "system"; } }
        string AccentChoice { get { return accentBox.SelectedIndex == 1 ? "windows" : "green"; } }

        public const string ResetPrompt = "Reset every setting to its default?\n\nEverything on these pages goes back to how Mingent comes. Your chats, memory, API keys, instructions, models and offline mode stay.";
        SwitchRow moves, bigCards, offline, netLog, errorLog, updateCheck, autoSave, openFiles, showThinking, sendContext, web, browserOn, guard, appsOn, sideBySide, memoryOn, helpersOn, autoReview, captcha, sandbox, consoleFree, otherApps, restrictedApps;
        readonly Dictionary<string, SwitchRow> autoAsk = new Dictionary<string, SwitchRow>();
        readonly List<string> pageTitles = new List<string>();
        ThemedCombo autoLevel;
        int lastLevel, autoChoice;
        List<string> ownAllow;
        bool settingLevel;
        bool FullAutoOn;
        public bool? FullAuto;

        public void MarkFullAuto()
        {
            FullAutoOn = true;
            if (autoLevel != null) SetLevelBox(LevelFull);
        }

        static readonly string[] AutoLevels = { "Risky steps", "Most steps", "Your own choice", "Nothing (Full auto)" };
        const int LevelBalanced = 0, LevelCareful = 1, LevelCustom = 2, LevelFull = 3;


        static int NavW { get { return UI.S(220); } }
        static int FieldW { get { return UI.S(240); } }
        Label heading;
        Color NavBack { get { return Th.HighContrast ? Th.Chrome : Th.Dark ? Theme.Blend(Th.Chrome, Color.Black, 0.15) : Theme.Blend(Th.Chrome, Color.Black, 0.03); } }
        static int FootH { get { return UI.S(64); } }

        public SettingsDialog(Settings settings, Theme t) : base(t, "Settings", WindowW, WindowH)
        {
            s = settings;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            try
            {
                Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
                int maxH = wa.Height - UI.S(60);
                if (ClientSize.Height > maxH) ClientSize = new Size(ClientSize.Width, Math.Max(UI.S(420), maxH));
            }
            catch { }
            nav = new NavList(Th);
            hints.Th = Th;
            nav.SetBounds(0, 0, NavW, ClientSize.Height);
            nav.BackColor = NavBack;
            sheet.Split = NavW;
            sheet.Left = NavBack;
            AddClose();
            nav.SelectedIndexChanged += delegate { Select(nav.SelectedIndex); };
            nav.MouseWheel += delegate (object o, MouseEventArgs e)
            {
                int i = nav.SelectedIndex;
                if (i < 0 || i >= pages.Count) return;
                Point at = pages[i].PointToClient(Control.MousePosition);
                if (pages[i].ClientRectangle.Contains(at)) pages[i].Wheel(e.Delta);
            };
            body.SetBounds(NavW, HeadH, ClientSize.Width - NavW, ClientSize.Height - FootH - HeadH);
            heading = Dialogs.MakeLabel("", Th, false);
            heading.Font = Fonts.Title;
            heading.ForeColor = Th.Fore;
            heading.Bounds = TitleLine(NavW + X0 - UI.S(1), ClientSize.Width - NavW - UI.S(110));
            Controls.Add(heading);
            body.BackColor = Th.Chrome;
            Controls.Add(nav);
            Controls.Add(body);
            ok = Dialogs.MakeButton("Save", Th, true);
            cancel = Dialogs.MakeButton("Cancel", Th, false);
            cancel.Location = new Point(ClientSize.Width - X0 - cancel.Width, ClientSize.Height - FootH + (FootH - cancel.Height) / 2);
            ok.Location = new Point(cancel.Left - UI.S(8) - ok.Width, cancel.Top);
            ok.Click += delegate { if (!Apply()) return; DialogResult = DialogResult.OK; Close(); };
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = null;
            CancelButton = cancel;
            Controls.Add(ok);
            Controls.Add(cancel);
            BuildGeneral();
            BuildModels();
            BuildVoice();
            BuildAgent();
            BuildMemory();
            BuildScheduled();
            BuildSafety();
            BuildPrivacy();
            Select(0);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            nav.Focus();
            if (showPage != null && showAt != null) ShowPlace();
        }

        Label cloudHeading;
        FieldRow quickRow;
        ScrollHost showPage;
        Control showAt;

        int X0 { get { return UI.S(30); } }
        int Y(ScrollHost p) { return (int)p.Tag; }
        void Advance(ScrollHost p, int dy) { p.Tag = (int)p.Tag + dy; }
        int W(ScrollHost p) { return p.Width - 2 * X0; }

        public void OpenPage(string title)
        {
            bool cloud = title == "Cloud models";
            int i = pageTitles.IndexOf(cloud ? "Models" : title == "Shortcut" ? "General" : title ?? "");
            if (i < 0) return;
            Select(i);
            showAt = cloud ? (Control)cloudHeading : title == "Shortcut" ? quickRow : null;
            if (showAt == null) return;
            showPage = pages[i];
            if (Visible) ShowPlace();
        }

        void ShowPlace()
        {
            int y = 0;
            for (Control c = showAt; c != null && c != showPage.Content; c = c.Parent) y += c.Top;
            showPage.ScrollTo(Math.Max(0, y - UI.S(8)), false);
        }

        ScrollHost AddPage(string title, string glyph)
        {
            pageTitles.Add(title);
            nav.Add(title, glyph);
            ScrollHost p = new ScrollHost(Th);
            p.SetBounds(0, 0, body.Width, body.Height);
            p.Visible = false;
            body.Controls.Add(p);
            pages.Add(p);
            p.Tag = UI.S(6);
            return p;
        }

        void Finish(ScrollHost p)
        {
            p.ContentHeight = Y(p) + UI.S(12);
            p.Watch(p.Content);
        }

        void Select(int i)
        {
            if (i < 0 || i >= pages.Count) return;
            Turn(i);
            if (nav.SelectedIndex != i) nav.SelectedIndex = i;
        }

        int shownPage = -1;

        void Turn(int i)
        {
            int was = shownPage;
            shownPage = i;
            if (was == i) return;
            Action change = delegate { heading.Text = pageTitles[i]; for (int k = 0; k < pages.Count; k++) pages[k].Visible = k == i; };
            if (was < 0) change();
            else PageTurn.Go(this, new Rectangle(NavW, 0, ClientSize.Width - NavW, body.Bottom), Shut, i > was ? 1 : -1, change);
        }

        Label Section(ScrollHost p, string title, string desc)
        {
            if (Y(p) > UI.S(20)) Advance(p, UI.S(22));
            Label l = Dialogs.MakeLabel(title, Th, false);
            l.Font = Fonts.Heading;
            l.ForeColor = Th.Fore;
            int h = Fonts.Heading.Height + UI.S(2);
            l.SetBounds(X0, Y(p), W(p), h);
            p.Content.Controls.Add(l);
            Advance(p, h + UI.S(2));
            if (!string.IsNullOrEmpty(desc)) Note(p, desc);
            else Advance(p, UI.S(4));
            return l;
        }

        void Note(ScrollHost p, string text)
        {
            Label l = Dialogs.MakeLabel(text, Th, true);
            int w = W(p) - UI.S(4);
            int h = Fonts.Height(text, UI.Font, w);
            l.SetBounds(X0, Y(p), w, h + UI.S(2));
            p.Content.Controls.Add(l);
            Advance(p, h + UI.S(10));
        }

        Card NewCard(ScrollHost p)
        {
            Card c = new Card(Th);
            p.Content.Controls.Add(c);
            return c;
        }

        void Place(ScrollHost p, Card c)
        {
            c.Location = new Point(X0, Y(p));
            c.Arrange(W(p));
            c.Grew += delegate { Soft.Fade(p, 170, delegate { Flow(p, c); }); };
            Advance(p, c.Height + UI.S(10));
        }

        void Flow(ScrollHost p, Card c)
        {
            int was = c.Height, below = c.Bottom, by = c.Arrange(W(p)) - was;
            if (by == 0) return;
            foreach (Control x in p.Content.Controls) if (x != c && x.Top >= below) x.Top += by;
            Advance(p, by);
            if (p.ContentHeight > 0) p.ContentHeight += by;
        }

        sealed class Fold
        {
            public ScrollHost Page;
            public readonly List<Control> Parts = new List<Control>();
            public int Height;
            public bool Open = true;
        }

        Fold Folded(ScrollHost p, int top)
        {
            Fold f = new Fold { Page = p, Height = Y(p) - top };
            foreach (Control x in p.Content.Controls) if (x.Top >= top) f.Parts.Add(x);
            return f;
        }

        void Open(Fold f, bool open, bool soft)
        {
            if (f == null || f.Open == open) return;
            f.Open = open;
            Action change = delegate
            {
                int at = f.Parts[0].Top, by = open ? f.Height : -f.Height;
                foreach (Control x in f.Page.Content.Controls) if (x.Top >= at && !f.Parts.Contains(x)) x.Top += by;
                foreach (Control x in f.Parts) x.Visible = open;
                Advance(f.Page, by);
                if (f.Page.ContentHeight > 0) f.Page.ContentHeight += by;
            };
            if (soft) Soft.Fade(f.Page, 170, change); else change();
        }

        void PlaceArea(ScrollHost p, InputBox b, int height)
        {
            b.Area = true;
            b.SetTheme(Th);
            b.SetBounds(X0, Y(p), W(p), height);
            p.Content.Controls.Add(b);
            Advance(p, height + UI.S(10));
        }

        FieldRow Row(Card c, string title, string hint, Control field, int width) { return Hint(c.Add(new FieldRow(Th, title, null, field, width, Relief.High, false, null)), hint); }

        SwitchRow Switch(Card c, string title, string hint, bool value)
        {
            SwitchRow r = c.Add(new SwitchRow(Th, title, null, value));
            r.Hint = hint;
            hints.SetToolTip(r, hint);
            return r;
        }

        readonly ThemedTip hints = new ThemedTip();

        FieldRow Hint(FieldRow r, string hint)
        {
            if (string.IsNullOrEmpty(hint)) return r;
            r.Describe(hint);
            hints.SetToolTip(r, hint);
            return r;
        }

        ApiKeyRow KeyRow(Card c, string title, string source, string provider, string page, string saved)
        {
            ApiKeyRow r = new ApiKeyRow(Th, title, source, provider, page, Secret.Unprotect(saved));
            r.OfflineOn = delegate { return offline != null ? offline.Checked : Net.Offline; };
            return c.Add(r);
        }

        static string Protect(string key) { return string.IsNullOrEmpty(key) ? "" : Secret.Protect(key); }

        static string HelperNote()
        {
            if (!GeminiHelper.SetUp) return "Not set up";
            if (!GeminiBridge.Running) return "Runs while the switch above is on";
            bool good;
            return GeminiHelper.StatusLine(out good);
        }

        static string Words(int tokens) { return "about " + (tokens * 3 / 4).ToString("N0", Program.Regional) + " words"; }

        static int Round(int tokens) { return Math.Max(50, (int)Math.Round(tokens / 50.0) * 50); }

        static string Tokens(List<AgentTool> tools) { return "about " + Round(AgentToolbox.Tokens(tools)).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " tokens"; }

        static string Tokens(AgentTool tool) { return Tokens(new List<AgentTool>(new AgentTool[] { tool })); }

        static string Cap(string s) { return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s; }

        void BuildGeneral()
        {
            ScrollHost p = AddPage("General", "sliders");
            Card c = NewCard(p);
            themeBox = new Segmented(Th, new string[] { "System", "Light", "Dark" }, s.ThemeName == "light" ? 1 : s.ThemeName == "dark" ? 2 : 0);
            Row(c, "Theme", "System follows Windows.", themeBox, themeBox.PreferredWidth);
            accentBox = new Segmented(Th, new string[] { "Mingent green", "Windows" }, s.AccentName == "windows" ? 1 : 0);
            Row(c, "Accent color", "Windows takes the color you picked in Windows Settings.", accentBox, accentBox.PreferredWidth);
            themeBox.SelectedIndexChanged += delegate { if (PreviewLook != null) PreviewLook(ThemeChoice, AccentChoice); };
            accentBox.SelectedIndexChanged += delegate { if (PreviewLook != null) PreviewLook(ThemeChoice, AccentChoice); };
            moves = Switch(c, "Animations", "Also in the pages and programs Mingent makes, even if Windows has them off.", s.Animations);
            bigCards = Switch(c, "Big previews of finished files", "Off shows small cards.", s.BigCards);
            Place(p, c);

            c = NewCard(p);
            bool registered = FileTypes.IsRegistered;
            PillButton reg = new PillButton(registered ? "Remove" : "Add", Th, false);
            reg.Width = Math.Max(reg.Width, UI.S(104));
            PillButton defaults = new PillButton("Open Windows Settings", Th, false);
            defaults.Enabled = registered;
            reg.Click += delegate
            {
                bool was = FileTypes.IsRegistered;
                string err = was ? FileTypes.Unregister() : FileTypes.Register();
                bool now = FileTypes.IsRegistered;
                reg.Text = now ? "Remove" : "Add";
                defaults.Enabled = now;
                if (err != null) Alert.Show(this, Th, "Windows did not accept the change\n\n" + err, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else if (now && !was) Alert.Show(this, Th, "Mingent is in the Open with menu\n\nRight-click a text or code file and choose Open with. To open such files with a double-click, use Open Windows Settings below.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            defaults.Click += delegate { FileTypes.OpenDefaultApps(); };
            Row(c, "Show Mingent in Open with", "For text and code files, such as .txt, .md and .py. They open in Notes.", reg, reg.Width);
            FieldRow twice = Row(c, "Open files with a double-click", "Pick Mingent there for the file types you want.", defaults, defaults.Width);
            Card files = c;
            files.Show(FileTypes.IsRegistered, twice);
            reg.Click += delegate { if (files.Show(FileTypes.IsRegistered, twice)) files.Grow(); };

            quickKey = MakeCombo(QuickEntry.Names, QuickEntry.Index(s.QuickKey));
            bool taken = Program.Primary && QuickEntry.Clean(s.QuickKey).Length > 0 && QuickEntry.Held != QuickEntry.Clean(s.QuickKey);
            quickRow = Row(c, "Bring up Mingent from any program", "Works while Mingent is running.", quickKey, FieldW);
            if (taken) quickRow.SetNote("Another program uses this shortcut. Pick a different one.");
            Place(p, c);

            c = NewCard(p);
            PillButton check = new PillButton("Check for updates", Th, false);
            check.Click += delegate
            {
                UpdateFlow.Run(this, Th, delegate (string version)
                {
                    if (UpdateReady != null) UpdateReady(version);
                    DialogResult = Apply() ? DialogResult.OK : DialogResult.Cancel;
                    Close();
                });
            };
            Row(c, "Mingent " + ReleaseVersion.Display(Updater.Current), "Installs the newest signed version from GitHub and restarts Mingent.", check, check.Width);
            updateCheck = Switch(c, "Look for updates by itself", "At the start and twice a day. A new version shows up in the list on the left and waits there until you click it.", s.UpdateCheck);
            PillButton reset = new PillButton("Reset...", Th, false);
            reset.Click += delegate
            {
                if (!Alert.Confirm(this, Th, ResetPrompt, Text, "Reset", true)) return;
                if (ResetAll != null) ResetAll();
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Row(c, "Reset settings", "Your chats, memory, API keys, instructions and models stay.", reset, reset.Width);
            Place(p, c);
            Finish(p);
        }

        void BuildModels()
        {
            ScrollHost p = AddPage("Models", "library");
            Section(p, "On this PC", null);
            Card c = NewCard(p);
            Hint(c.Add(new FieldRow(Th, "Built-in engine", Engine.Instance.StatusText, null, 0, 0, false, null)), "llama.cpp " + Engine.BuildVersion + ". You set it up and download models under Models on the left side of the main window.");
            int[] ctxVals = { 0, 8192, 16384, 32768, 49152, 65536, 98304, 131072, 196608, 262144 };
            string[] ctxNames = { "Auto", "8K", "16K", "32K", "48K", "64K", "96K", "128K", "192K", "256K" };
            int ei = Array.IndexOf(ctxVals, s.EngineContext);
            engineCtx = MakeCombo(ctxNames, ei < 0 ? 0 : ei);
            engineCtx.Tag = ctxVals;
            engineCtx.SetNote(0, "as much as fits");
            engineCtx.SetBadge(0, "Recommended");
            for (int i = 1; i < ctxVals.Length; i++) engineCtx.SetNote(i, Words(ctxVals[i]));
            Row(c, "Context length", "How much of the chat the model sees at once. Auto takes as much as fits in your graphics memory.", engineCtx, FieldW);
            engineKv = MakeCombo(new string[] { "Full precision", "Compact", "Smallest" }, s.EngineKv == "f16" ? 0 : s.EngineKv == "q4_0" ? 2 : 1);
            engineKv.NotesBelow = true;
            engineKv.SetNote(0, "f16, uses the most memory");
            engineKv.SetNote(1, "q8_0, about twice the context, almost no quality loss");
            engineKv.SetNote(2, "q4_0, the most context, slightly lower quality");
            engineKv.SetBadge(1, "Recommended");
            Row(c, "Context memory", "Compact fits about twice as much and costs almost no quality.", engineKv, FieldW);
            PillButton folder = new PillButton(ModelLibrary.OwnRoot, Th, false);
            folder.PathText = true;
            folder.Click += delegate
            {
                string err;
                if (ModelFolder.Choose(this, Th, s, out err)) { folder.Text = ModelLibrary.OwnRoot; hints.SetToolTip(folder, folder.Text); folder.Invalidate(); }
                else if (err != null) Alert.Show(this, Th, err, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            Row(c, "Model folder", "New models are saved here. Models in other folders keep working.", folder, FieldW);
            hints.SetToolTip(folder, folder.Text);
            Place(p, c);

            cloudHeading = Section(p, "Cloud models", "Your messages and the files the agent reads go to the provider of the model.");
            c = NewCard(p);
            anthropicKey = KeyRow(c, "Claude API key", "", "anthropic", "https://platform.claude.com/settings/keys", s.KeyAnthropic);
            openaiKey = KeyRow(c, "OpenAI API key", "", "openai", "https://platform.openai.com/api-keys", s.KeyOpenAi);
            geminiKey = KeyRow(c, "Gemini API key", "Free keys work, with daily limits.", "gemini", "https://aistudio.google.com/apikey", s.KeyGemini);
            openrouterKey = KeyRow(c, "OpenRouter API key", "One key for many providers.", "openrouter", "https://openrouter.ai/settings/keys", s.KeyOpenRouter);
            Place(p, c);

            Section(p, GeminiWeb.Title, "Your account\u2019s models without an API key. Google didn\u2019t make this and its terms may not allow it, so it can stop working.");
            c = NewCard(p);
            geminiWeb = Switch(c, "Use Gemini through my browser", "The models of your account show up in the model menu. Your messages and the files the agent reads go to Google under that account.", s.GeminiWeb);
            PillButton setUp = new PillButton(GeminiHelper.SetUp ? "Set up again..." : "Set up...", Th, false);
            FieldRow helperRow = Row(c, "Helper extension", "Works in Brave, Chrome, Edge, Vivaldi and Opera.", setUp, UI.S(150));
            helperRow.SetNote(HelperNote());
            setUp.Click += delegate
            {
                GeminiSetupDialog.Begin(this, Th, setUp, delegate (string exe)
                {
                    geminiBrowser = exe;
                    geminiWeb.Checked = true;
                    helperRow.SetNote(HelperNote());
                    setUp.Text = "Set up again...";
                    setUp.Invalidate();
                });
            };
            Place(p, c);

            if (s.CustomUrl.Length > 0)
            {
                Section(p, "Your own server", null);
                c = NewCard(p);
                customUrl = MakeField(s.CustomUrl, false, false);
                Row(c, "Server address", "Leave it empty to remove the server.", customUrl, FieldW);
                customKey = MakeField(Secret.Unprotect(s.KeyCustom), true, false);
                Row(c, "API key", null, customKey, FieldW);
                customModel = MakeField(s.CustomModel, false, false);
                customModel.Cue = "The server\u2019s own choice";
                Row(c, "Model name", null, customModel, FieldW);
                Place(p, c);
            }
            Finish(p);
        }

        void BuildVoice()
        {
            ScrollHost p = AddPage("Voice", "bars");
            Section(p, "Dictation", null);
            Card c = NewCard(p);
            dictMode = MakeCombo(new string[] { "Off", "On this PC", "OpenRouter" }, s.Dictation == "local" ? 1 : s.Dictation == "cloud" ? 2 : 0);
            dictMode.SetNote(1, "free, works offline");
            dictMode.SetNote(2, "your voice goes to the provider");
            dictRow = Row(c, "Speech to text", "The microphone in the message box writes down what you say. On this PC it runs on the processor and leaves the graphics card free.", dictMode, FieldW);
            string[] ids = Array.ConvertAll(SpeechModels.All, delegate(SpeechModel m) { return m.Id; });
            dictModel = VoiceCombo(ids, Array.ConvertAll(SpeechModels.All, delegate(SpeechModel m) { return m.Title; }), Array.ConvertAll(SpeechModels.All, delegate(SpeechModel m) { return OnPcNote(m, m.Note); }), SpeechModels.Find(s.DictationModel).Id);
            dictCloud = VoiceCombo(SpeechModels.CloudIds, SpeechModels.CloudNames, SpeechModels.CloudNotes, s.DictationCloud);
            dictModel.AccessibleName = dictCloud.AccessibleName = "Dictation model";
            OneOf dictModels = new OneOf(dictModel, dictCloud);
            const string byLength = "OpenRouter bills by the length of the audio.", byText = "OpenRouter bills by the amount of text.";
            FieldRow dictModelRow = Row(c, "Model", null, dictModels, FieldW);
            Place(p, c);
            EventHandler dictPicked = delegate
            {
                dictRow.SetNote(DictNote());
                dictModels.Pick(dictMode.SelectedIndex == 2 ? 1 : 0);
                hints.SetToolTip(dictModelRow, dictMode.SelectedIndex == 2 ? byLength : Cap(SpeechModels.All[Math.Max(0, dictModel.SelectedIndex)].Note) + ".");
            };
            dictPicked(null, null);
            dictMode.SelectedIndexChanged += dictPicked;
            dictModel.SelectedIndexChanged += dictPicked;
            dictCloud.SelectedIndexChanged += dictPicked;
            Action dictChanged = delegate { Later(delegate { dictRow.SetNote(DictNote()); }); };
            Dictation.Changed += dictChanged;
            FormClosed += delegate { Dictation.Changed -= dictChanged; };

            Section(p, "Read aloud", null);
            c = NewCard(p);
            string active = VoiceModels.Known(s.Speech);
            foreach (string pair in s.SpeechVoices.Split(';'))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0) voiceOf[pair.Substring(0, eq)] = pair.Substring(eq + 1);
            }
            voiceOf[active] = s.SpeechVoice;
            speechMode = MakeCombo(new string[] { "On this PC", "OpenRouter" }, VoiceModels.OnPc(active) ? 0 : 1);
            speechMode.SetNote(0, "free, works offline");
            speechMode.SetNote(1, "the text goes to the provider");
            speechRow = Row(c, "Runs on", "The speaker button under the message box turns it on. Mingent reads answers and questions and leaves out its steps.", speechMode, FieldW);
            string[] notes = (string[])VoiceModels.LocalNotes.Clone();
            for (int i = 0; i < notes.Length; i++) if (LocalVoice.Is(VoiceModels.LocalIds[i])) notes[i] = OnPcNote(SpeechModels.Voice(VoiceModels.LocalIds[i]), notes[i]);
            speechLocal = VoiceCombo(VoiceModels.LocalIds, VoiceModels.LocalNames, notes, VoiceModels.OnPc(active) ? active : s.SpeechLocal);
            speechCloud = VoiceCombo(VoiceModels.CloudIds, VoiceModels.CloudNames, VoiceModels.CloudNotes, VoiceModels.OnPc(active) ? s.SpeechCloud : active);
            speechLocal.AccessibleName = speechCloud.AccessibleName = "Read aloud model";
            OneOf speechModels = new OneOf(speechLocal, speechCloud);
            FieldRow speechModelRow = Row(c, "Model", null, speechModels, FieldW);
            speechVoice = MakeCombo(new string[] { "Default" }, 0);
            Row(c, "Voice", null, speechVoice, FieldW);
            Place(p, c);
            bool filling = false;
            EventHandler picked = delegate
            {
                string id = SpeechId();
                string[] vs = VoiceModels.VoicesOf(id);
                string had;
                filling = true;
                speechVoice.SetItems(vs.Length > 0 ? Array.ConvertAll(vs, delegate(string v) { return VoiceModels.Label(id, v); }) : new string[] { "Default" }, vs.Length > 0 ? Math.Max(0, Array.IndexOf(vs, VoiceModels.Voice(id, voiceOf.TryGetValue(id, out had) ? had : ""))) : 0);
                filling = false;
                speechRow.SetNote(SpeechNote());
                bool cloud = speechMode.SelectedIndex == 1;
                speechModels.Pick(cloud ? 1 : 0);
                hints.SetToolTip(speechModelRow, cloud ? byText : Cap(VoiceModels.LocalNotes[Math.Max(0, speechLocal.SelectedIndex)]) + ".");
            };
            picked(null, null);
            speechMode.SelectedIndexChanged += picked;
            speechLocal.SelectedIndexChanged += picked;
            speechCloud.SelectedIndexChanged += picked;
            speechVoice.SelectedIndexChanged += delegate { if (!filling) voiceOf[SpeechId()] = PickedVoice(); };
            Action voiceChanged = delegate { Later(delegate { speechRow.SetNote(SpeechNote()); }); };
            LocalVoice.Changed += voiceChanged;
            FormClosed += delegate { LocalVoice.Changed -= voiceChanged; };
            Finish(p);
        }

        void Later(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(delegate { if (!IsDisposed) a(); })); } catch (Exception) { }
        }

        static string OnPcNote(SpeechModel m, string note)
        {
            long miss = SpeechEngine.MissingBytes(m);
            return note + (miss > 0 ? ", " + ModelCatalog.Size(miss) + " download" : ", on this PC");
        }

        ThemedCombo VoiceCombo(string[] ids, string[] names, string[] notes, string id)
        {
            ThemedCombo b = MakeCombo(names, Math.Max(0, Array.IndexOf(ids, id)));
            b.NotesBelow = true;
            for (int i = 0; i < notes.Length; i++) b.SetNote(i, notes[i]);
            b.SetBadge(0, "Recommended");
            return b;
        }

        string SpeechId() { return speechMode.SelectedIndex == 1 ? VoiceModels.CloudIds[Math.Max(0, speechCloud.SelectedIndex)] : VoiceModels.LocalIds[Math.Max(0, speechLocal.SelectedIndex)]; }

        string PickedVoice()
        {
            string[] vs = VoiceModels.VoicesOf(SpeechId());
            return vs.Length > 0 ? vs[Math.Max(0, Math.Min(vs.Length - 1, speechVoice.SelectedIndex))] : "";
        }

        string SpeechNote()
        {
            string id = SpeechId();
            if (LocalVoice.Is(id)) return LocalVoice.Status(id);
            if (id == VoiceModels.Windows) return "Takes the voice for the reply\u2019s language if Windows has one";
            return openrouterKey == null || !string.IsNullOrEmpty(openrouterKey.Value) || s.KeyOpenRouter.Length > 0 ? "" : "Add your OpenRouter key in Models";
        }

        string DictNote()
        {
            if (dictMode == null || dictMode.SelectedIndex <= 0) return "";
            Settings t = new Settings();
            t.Dictation = dictMode.SelectedIndex == 1 ? "local" : "cloud";
            t.DictationModel = SpeechModels.All[Math.Max(0, dictModel.SelectedIndex)].Id;
            t.DictationCloud = SpeechModels.CloudIds[Math.Max(0, dictCloud.SelectedIndex)];
            t.KeyOpenRouter = openrouterKey != null && !string.IsNullOrEmpty(openrouterKey.Value) ? "set" : s.KeyOpenRouter;
            return Dictation.StatusText(t);
        }

        void BuildAgent()
        {
            ScrollHost p = AddPage("Agent", "bot");
            Card c = NewCard(p);
            workspace = MakeField(s.AiWorkspace.Length > 0 ? s.AiWorkspace : s.DefaultWorkspace, false, false);
            PillButton browse = new PillButton("Browse...", Th, false);
            browse.Click += delegate
            {
                string picked = FolderPicker.Pick(this, "Choose the Files folder", "Choose the folder that holds each chat\u2019s own folder.", workspace.Box.Text);
                if (!string.IsNullOrEmpty(picked)) workspace.Box.Text = picked;
            };
            Hint(c.Add(new FieldRow(Th, "Files folder", null, workspace, 0, Relief.High, true, browse)), "Every chat gets its own folder in here and takes it along when you delete the chat. Skills and scheduled tasks are here too.");
            string skillsDir = Skills.Folder(s.DefaultWorkspace);
            PillButton skillsOpen = new PillButton("Open folder", Th, false);
            skillsOpen.Click += delegate
            {
                try { Directory.CreateDirectory(skillsDir); System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), "\"" + skillsDir + "\""); } catch { }
            };
            Row(c, "Skills", "Instructions for jobs that come up again. Type /skill in the message box to write a new one.", skillsOpen, skillsOpen.Width);
            Place(p, c);

            Section(p, "Your instructions", "The agent gets these in every chat.");
            instructions = MakeField(s.AiInstructions, false, true);
            instructions.Box.AccessibleName = "Your instructions";
            PlaceArea(p, instructions, UI.S(130));

            Section(p, "Tools", null);
            c = NewCard(p);
            web = Switch(c, "Web search and web pages", "Also reads YouTube videos. Takes " + Tokens(new WebSearchTool()) + " of the context.", s.AiWeb);
            browserOn = Switch(c, "Built-in browser", "The agent opens pages, clicks and types in Mingent\u2019s own browser. Takes " + Tokens(AgentToolbox.BrowserTools(true)) + " and is off when the context is under 16K.", s.AiBrowser);
            captcha = Switch(c, "Try CAPTCHAs (experimental)", "After five tries it hands the CAPTCHA to you.", s.AiCaptcha);
            appsOn = Switch(c, "Use programs it opens", "The agent reads, clicks and types in them. It asks before opening one unless Safety says otherwise. Takes " + Tokens(AgentToolbox.AppTools(true)) + " and is off when the context is under 24K.", s.AiApps);
            otherApps = Switch(c, "Use programs you opened", "It asks for each program in each chat, even in Full auto. Browsers, File Explorer, terminals and code editors it can only look at. Mail and chat programs stay closed to it.", s.AiOtherApps);
            restrictedApps = Switch(c, "Use restricted programs too", "Lifts the limits of the row above after your OK for each program. Password managers, money and remote access programs and Windows' security prompts stay closed.", s.AiRestrictedApps);
            sideBySide = Switch(c, "Show the program beside Mingent", "Each gets half the screen while the agent works in a program.", s.AiSideBySide);
            helpersOn = Switch(c, "Helper agents", "The agent hands parts of a job to helpers that start with an empty context. With a local model they run one after another.", s.AiHelpers);
            autoReview = Switch(c, "Review big changes", "A helper reads large code changes before you get the answer.", s.AiAutoReview);
            Place(p, c);

            Section(p, "While it works", null);
            c = NewCard(p);
            autoSave = Switch(c, "Save files it changes", "Ctrl+Z still undoes each change.", s.AiAutoSave);
            openFiles = Switch(c, "Open files it writes in Notes", "The chat links to them either way.", s.AiOpenFiles);
            showThinking = Switch(c, "Show the model\u2019s thinking", null, s.AiShowThinking);
            sendContext = Switch(c, "Share the open notes tab", "The agent sees which tab is open and the text you selected.", s.AiSendContext);
            Place(p, c);

            Finish(p);
        }

        void BuildMemory()
        {
            ScrollHost p = AddPage("Memory", "bookmark");
            Card c = NewCard(p);
            memoryOn = Switch(c, "Remember things between chats", "Such as your hardware, your projects and how you like things done. Passwords and keys are never saved. It all stays on this PC.", s.AiMemory);
            Place(p, c);

            Section(p, "Saved facts", "One fact per line.");
            List<string> items = MemoryStore.Load();
            memoryOriginal = string.Join("\r\n", items.ToArray());
            memoryBox = MakeField(memoryOriginal, false, true);
            memoryBox.Box.AccessibleName = "Saved facts";
            memoryBox.Box.AccessibleDescription = "One fact per line";
            PlaceArea(p, memoryBox, UI.S(210));
            c = NewCard(p);
            PillButton clear = new PillButton("Clear list", Th, false);
            clear.Danger = true;
            clear.Click += delegate { memoryBox.Box.Text = ""; memoryBox.Box.Focus(); };
            Row(c, "Forget everything", "Nothing is deleted until you press Save.", clear, clear.Width);
            Place(p, c);
            Finish(p);
        }

        List<ScheduledTask> tasks;
        int taskAt = -1;
        bool taskLoading;
        ThemedCombo taskPick, taskKind, taskFolder;
        readonly List<string> taskFolders = new List<string>();
        InputBox taskName, taskPrompt, taskDay, taskTime;
        SwitchRow taskOn;

        string[] TaskNames()
        {
            List<string> names = new List<string>();
            foreach (ScheduledTask t in tasks) names.Add(t.Name);
            names.Add("New task");
            return names.ToArray();
        }


        void DayNeeded()
        {
            if (taskDay == null || taskKind == null) return;
            string kind = Schedule.Kinds[Math.Max(0, Math.Min(Schedule.Kinds.Length - 1, taskKind.SelectedIndex))];
            string day = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            taskDay.Cue = kind == ScheduledTask.Weekly ? "Monday" : kind == ScheduledTask.Monthly ? "1 to 31" : kind == ScheduledTask.Once ? day : "";
            bool needed = taskDay.Cue.Length > 0;
            if (!needed) taskDay.Box.Text = "";
            taskDays.Pick(kind == ScheduledTask.Weekly ? 1 : 0);
            if (kind == ScheduledTask.Weekly && !taskLoading) taskDay.Box.Text = Weekdays[Math.Max(0, taskWeekday.SelectedIndex)];
            else if (!taskLoading && Array.IndexOf(Weekdays, taskDay.Box.Text) >= 0) taskDay.Box.Text = "";
            if ((taskCard.Show(tasks.Count > 0, taskPickRow) | taskCard.Show(taskAt >= 0, taskOn, taskRemoveRow) | taskCard.Show(needed, taskDayRow)) && taskCard.Height > 0) taskCard.Grow();
        }

        FieldRow taskDayRow, taskPickRow, taskRemoveRow;
        Card taskCard;
        ThemedCombo taskWeekday;
        OneOf taskDays;
        static readonly string[] Weekdays = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        void ShowTask(int at)
        {
            taskLoading = true;
            taskAt = at >= 0 && at < tasks.Count ? at : -1;
            ScheduledTask t = taskAt >= 0 ? tasks[taskAt] : new ScheduledTask();
            taskPick.SetItems(TaskNames(), taskAt >= 0 ? taskAt : tasks.Count);
            for (int i = 0; i < tasks.Count; i++) taskPick.SetNote(i, tasks[i].On ? Schedule.When(tasks[i]) : "switched off");
            taskName.Box.Text = t.Name;
            taskPrompt.Box.Text = t.Prompt.Replace("\r\n", "\n").Replace("\n", "\r\n");
            taskKind.SelectedIndex = Math.Max(0, Array.IndexOf(Schedule.Kinds, t.Kind));
            taskDay.Box.Text = Schedule.DayText(t);
            taskWeekday.SelectedIndex = Math.Max(0, Array.IndexOf(Weekdays, taskDay.Box.Text));
            taskTime.Box.Text = t.Hour.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" + t.Minute.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            taskOn.Checked = t.On;
            DayNeeded();
            FolderChoices(WorkFolders.Clean(t.Folder));
            taskLoading = false;
        }

        void FolderChoices(string chosen)
        {
            taskFolders.Clear();
            taskFolders.Add("");
            List<string> shown = new List<string>();
            shown.Add("Its own folder");
            if (chosen != null) { taskFolders.Add(chosen); shown.Add(WorkFolders.Name(chosen)); }
            shown.Add("Choose a folder...");
            taskFolder.SetItems(shown.ToArray(), chosen != null ? 1 : 0);
            string name = taskName != null ? taskName.Box.Text.Trim() : "";
            taskFolder.SetNote(0, WorkFolders.TaskFolder(s.DefaultWorkspace, name.Length > 0 ? name : "the task\u2019s name"));
            if (chosen != null) taskFolder.SetNote(1, chosen);
            taskFolderAt = taskFolder.SelectedIndex;
        }

        int taskFolderAt;

        void PickTaskFolder()
        {
            if (taskLoading || taskFolder.SelectedIndex != taskFolders.Count) { taskFolderAt = taskFolder.SelectedIndex; return; }
            string start = taskFolderAt > 0 && taskFolderAt < taskFolders.Count ? taskFolders[taskFolderAt] : "";
            if (start.Length == 0) { try { start = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } catch { } }
            string picked = FolderPicker.Pick(this, "Work in a folder", "Choose the folder the task works in.", start);
            string why = string.IsNullOrEmpty(picked) ? "" : WorkFolders.Check(picked);
            taskLoading = true;
            if (string.IsNullOrEmpty(picked) || why != null) taskFolder.SelectedIndex = taskFolderAt;
            else FolderChoices(WorkFolders.Clean(picked));
            taskLoading = false;
            if (!string.IsNullOrEmpty(why)) Alert.Show(this, Th, why, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        string StoreTask()
        {
            string name = taskName.Box.Text.Trim(), prompt = taskPrompt.Box.Text.Replace("\r\n", "\n").Trim();
            if (taskAt < 0 && name.Length == 0 && prompt.Length == 0) return null;
            ScheduledTask t = taskAt >= 0 ? tasks[taskAt].Copy() : new ScheduledTask();
            t.Name = name;
            t.Prompt = prompt;
            t.Kind = Schedule.Kinds[Math.Max(0, Math.Min(Schedule.Kinds.Length - 1, taskKind.SelectedIndex))];
            int hour, minute;
            if (!Schedule.TryTime(taskTime.Box.Text, out hour, out minute)) return "Time is a time of day such as 8:00 or 17:30.";
            t.Hour = hour;
            t.Minute = minute;
            string wrong = Schedule.SetDay(t, taskDay.Box.Text);
            if (wrong != null) return wrong;
            t.On = taskOn.Checked;
            int pick = taskFolder.SelectedIndex;
            t.Folder = pick > 0 && pick < taskFolders.Count ? taskFolders[pick] : "";
            DateTime now = DateTime.Now;
            ScheduledTask was = taskAt >= 0 ? tasks[taskAt] : null;
            bool moved = was == null || was.Kind != t.Kind || was.Hour != t.Hour || was.Minute != t.Minute || was.Day != t.Day || was.Date != t.Date || (t.On && !was.On);
            if (moved && t.Kind == ScheduledTask.Once) t.LastRun = DateTime.MinValue;
            wrong = Schedule.Check(t, moved ? now : DateTime.MinValue);
            if (wrong != null) return wrong;
            if (moved) t.Created = now;
            if (was == null)
            {
                if (tasks.Count >= Schedule.Most) return "There is room for " + Schedule.Most + " scheduled tasks. Delete one first.";
                t.Id = Guid.NewGuid().ToString("N");
                tasks.Add(t);
                taskAt = tasks.Count - 1;
            }
            else tasks[taskAt] = t;
            return null;
        }

        void BuildScheduled()
        {
            ScrollHost p = AddPage("Scheduled", "history");
            Note(p, "Tasks run in a new chat while Mingent is open. A missed one is made up for at the next start.");
            Card c = NewCard(p);
            taskCard = c;
            tasks = Schedule.Load();
            taskPick = MakeCombo(new string[] { "New task" }, 0);
            taskPickRow = Row(c, "Task", "In Manual mode a run waits for your OK.", taskPick, FieldW);
            taskName = MakeField("", false, false);
            taskName.Box.AccessibleName = "Task name";
            c.Add(new FieldRow(Th, "Name", null, taskName, FieldW, Relief.High, false, null));
            taskPrompt = MakeField("", false, true);
            taskPrompt.Box.AccessibleName = "What the task should do";
            taskPrompt.Cue = "Write it the way you would ask in the chat";
            c.Add(new FieldRow(Th, "What to do", null, taskPrompt, 0, UI.S(110), true, null));
            taskKind = MakeCombo(Schedule.KindNames, 0);
            Row(c, "How often", null, taskKind, FieldW);
            taskKind.SelectedIndexChanged += delegate { DayNeeded(); };
            taskDay = MakeField("", false, false);
            taskDay.Box.AccessibleName = "Day";
            taskWeekday = MakeCombo(Weekdays, 0);
            taskWeekday.AccessibleName = "Day of the week";
            taskWeekday.SelectedIndexChanged += delegate { if (!taskLoading) taskDay.Box.Text = Weekdays[Math.Max(0, taskWeekday.SelectedIndex)]; };
            taskDays = new OneOf(taskDay, taskWeekday);
            taskDayRow = new FieldRow(Th, "Day", null, taskDays, FieldW, Relief.High, false, null);
            c.Add(taskDayRow);
            taskTime = MakeField("08:00", false, false);
            taskTime.Box.AccessibleName = "Time";
            taskTime.Cue = "17:30";
            c.Add(new FieldRow(Th, "Time", null, taskTime, FieldW, Relief.High, false, null));
            taskFolder = MakeCombo(new string[] { "Its own folder" }, 0);
            taskFolder.SelectedIndexChanged += delegate { PickTaskFolder(); };
            Row(c, "Work in", "Its own folder collects what every run makes.", taskFolder, FieldW);
            taskOn = Switch(c, "On", "Off keeps the task and stops running it.", true);
            PillButton remove = new PillButton("Delete", Th, false);
            remove.Danger = true;
            remove.Click += delegate
            {
                if (taskAt >= 0) tasks.RemoveAt(taskAt);
                ShowTask(tasks.Count > 0 ? 0 : -1);
            };
            taskRemoveRow = Row(c, "Delete this task", "Nothing is deleted until you press Save.", remove, remove.Width);
            Place(p, c);
            Finish(p);
            taskPick.SelectedIndexChanged += delegate
            {
                if (taskLoading) return;
                int want = taskPick.SelectedIndex;
                string wrong = StoreTask();
                if (wrong != null)
                {
                    taskLoading = true;
                    taskPick.SelectedIndex = taskAt >= 0 ? taskAt : tasks.Count;
                    taskLoading = false;
                    Alert.Show(this, Th, wrong, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                ShowTask(want >= 0 && want < tasks.Count ? want : -1);
            };
            ShowTask(tasks.Count > 0 ? 0 : -1);
        }

        void BuildSafety()
        {
            ScrollHost p = AddPage("Safety", "shield");
            Card c;
            c = NewCard(p);
            ownAllow = s.AutoOwnList;
            autoChoice = s.AutoLevel == "balanced" ? LevelBalanced : s.AutoLevel == "careful" ? LevelCareful : LevelCustom;
            lastLevel = FullAutoOn ? LevelFull : autoChoice;
            autoLevel = MakeCombo(AutoLevels, lastLevel);
            autoLevel.SetBadge(LevelBalanced, "Recommended");
            autoLevel.SetNote(LevelCustom, "the switches below");
            autoLevel.SetNote(LevelFull, "until Mingent closes");
            string[] levels = new string[AutoLevels.Length];
            levels[LevelBalanced] = "Installing, wide deletes, system changes, passwords, payments, uploads";
            levels[LevelCareful] = "Risky steps, opening programs, saving downloads";
            levels[LevelCustom] = "The steps switched on below";
            levels[LevelFull] = "Nothing until Mingent closes, even when a web page tries to trick it";
            FieldRow levelRow = Row(c, "Auto asks before", "You switch between Manual and Auto under the message box. Manual always asks before commands, web access and changes outside the work folder.", autoLevel, FieldW).Fits(levels);
            levelRow.SetNote(levels[lastLevel]);
            autoLevel.SelectedIndexChanged += delegate { levelRow.SetNote(levels[Math.Max(0, autoLevel.SelectedIndex)]); };
            guard = Switch(c, "Guard against prompt injection", "Once the agent has read something from outside, such as a web page, Auto asks before every step it can ask about, and before commands that change things or reach the internet.", s.AiWebGuard);
            Place(p, c);

            int above = Y(p);
            Section(p, "Auto asks about", null);
            c = NewCard(p);
            List<string> shown = ShownAllows();
            foreach (string cat in PermissionCategory.All)
            {
                SwitchRow row = Switch(c, PermissionCategory.Title(cat), PermissionCategory.Note(cat), !shown.Contains(cat));
                autoAsk[cat] = row;
                row.CheckedChanged += delegate { RowChanged(); };
            }
            SwitchRow console = autoAsk[PermissionCategory.Console];
            console.CheckedChanged += delegate { if (!console.Checked && !reverting) BeginInvoke(new Action(delegate { ConfirmConsoleOff(console); })); };
            autoLevel.SelectedIndexChanged += delegate { LevelPicked(); };
            DimRows();
            Place(p, c);
            asks = Folded(p, above);

            Section(p, "Limits", null);
            c = NewCard(p);
            consoleFree = Switch(c, "Allow any code in the browser console", "Off refuses code that clicks, types, submits or opens pages. Those steps then go through the browser tools, where you see each one.", s.AiConsoleFree);
            consoleFree.CheckedChanged += delegate { if (consoleFree.Checked && !reverting) BeginInvoke(new Action(delegate { ConfirmConsoleFree(); })); };
            sandbox = Switch(c, "Run commands in a sandbox (experimental)", "Commands then change files in the work folder only. They can still read files and use the internet. One runs outside the sandbox when you allow it, or in Full auto. Folders the agent worked in stay open to low-rights programs after you turn this off." + (Sandbox.Unprotected != null ? " " + Sandbox.Unprotected + ", so with this on, commands ask first, even in Auto." : ""), s.AiSandbox);

            PillButton always = new PillButton("Show", Th, false);
            always.Click += delegate { using (AlwaysSafe d = new AlwaysSafe(Th)) d.ShowDialog(this); };
            Row(c, "What holds in every mode", "Even in Full auto.", always, always.Width);
            Place(p, c);
            Finish(p);
            Open(asks, lastLevel == LevelCustom, false);
        }

        Fold asks;

        bool reverting;

        void LevelPicked()
        {
            if (settingLevel) return;
            int i = autoLevel.SelectedIndex;
            if (i == LevelFull)
            {
                if (!FullAutoOn && !s.AiFullExplained && !Alert.Confirm(this, Th, FullAutoWarning, Text, "Turn on Full auto", true))
                {
                    SetLevelBox(lastLevel);
                    return;
                }
                s.AiFullExplained = true;
                FullAuto = FullAutoOn ? (bool?)null : true;
            }
            else
            {
                FullAuto = FullAutoOn ? (bool?)false : null;
                if (i == LevelCustom && ownAllow == null) ownAllow = PermissionCategory.LevelAllows(LevelName(autoChoice), null);
                autoChoice = i;
            }
            lastLevel = i;
            ShowRows();
        }

        static string LevelName(int level) { return level == LevelBalanced ? "balanced" : level == LevelCareful ? "careful" : "own"; }

        List<string> ShownAllows()
        {
            int i = autoLevel.SelectedIndex;
            return i == LevelFull ? new List<string>(PermissionCategory.All) : PermissionCategory.LevelAllows(LevelName(i), ownAllow);
        }

        void ShowRows()
        {
            List<string> allow = ShownAllows();
            settingLevel = true;
            reverting = true;
            foreach (KeyValuePair<string, SwitchRow> kv in autoAsk) kv.Value.Checked = !allow.Contains(kv.Key);
            reverting = false;
            settingLevel = false;
            DimRows();
        }

        void DimRows()
        {
            int i = autoLevel.SelectedIndex;
            guard.Enabled = i != LevelFull;
            foreach (SwitchRow row in autoAsk.Values) row.Enabled = i == LevelCustom;
            Open(asks, i == LevelCustom, Visible);
        }

        void RowChanged()
        {
            if (settingLevel || autoLevel == null || autoLevel.SelectedIndex != LevelCustom) return;
            List<string> allow = new List<string>();
            foreach (KeyValuePair<string, SwitchRow> kv in autoAsk) if (!kv.Value.Checked) allow.Add(kv.Key);
            ownAllow = allow;
        }

        void SetLevelBox(int i)
        {
            settingLevel = true;
            autoLevel.SelectedIndex = i;
            settingLevel = false;
            lastLevel = i;
            if (guard != null) ShowRows();
        }

        public const string FullAutoWarning = "Full auto asks you nothing. The agent can install software, delete files, change settings, press buy buttons and run any command without your OK, even when a web page tries to trick it.\n\n" +
                                              "Its file tools still never write into Windows, Program Files or Mingent\u2019s own data, and it never sends your API keys to a website. Full auto turns back into your Auto choice when Mingent closes.\n\nOnly use it for work you trust.";

        void ConfirmConsoleOff(SwitchRow row)
        {
            if (row.Checked || IsDisposed) return;
            string text = "Let Auto run the agent\u2019s code in the browser console without asking?\n\n" +
                          "Code in a web page\u2019s console can do anything you can do on that site while you are signed in, such as reading private details, changing settings or sending things for you. " +
                          (consoleFree.Checked ? "The agent\u2019s code can also click, type and open pages there" : "Mingent still refuses code that clicks, types, scrolls or opens pages") + (guard.Checked ? ", and the prompt-injection guard still asks once the agent has read web content." : ".");
            if (Alert.Confirm(this, Th, text, Text, "Run without asking", true)) return;
            reverting = true;
            row.Checked = true;
            reverting = false;
        }

        void ConfirmConsoleFree()
        {
            if (!consoleFree.Checked || IsDisposed) return;
            string text = "Let the agent run any code in the browser console?\n\n" +
                          "Its code can then click, type, submit forms and open pages in the built-in browser in one go, as you could from the developer tools, without the step-by-step view the other browser tools give you. " +
                          "On a website, that code acts as you while you are signed in there. Whether Mingent asks before it runs follows Manual, Auto and Full auto.";
            if (Alert.Confirm(this, Th, text, Text, "Allow any code", true)) return;
            reverting = true;
            consoleFree.Checked = false;
            reverting = false;
        }

        void BuildPrivacy()
        {
            ScrollHost p = AddPage("Privacy", "lock");
            Note(p, "Mingent sends nothing about you to anyone.");
            Card c = NewCard(p);
            offline = Switch(c, "Work offline", "Turns off cloud models, web search, web pages, downloads and commands that need the internet. Local models keep working. Other programs can still go online.", s.Offline);
            PillButton show = new PillButton("Show", Th, false);
            show.Click += delegate { using (ConnectionsDialog d = new ConnectionsDialog(Th)) d.ShowDialog(this); };
            Row(c, "Connections", "Every internet address Mingent used since it started, and what for.", show, show.Width);
            netLog = Switch(c, "Keep a log of connections", "In connections.log in the data folder.", s.KeepNetLog);
            errorLog = Switch(c, "Keep a log of errors", "In error.log in the data folder, useful for a bug report.", s.KeepErrorLog);
            Place(p, c);

            Section(p, "Your data", null);
            c = NewCard(p);
            PillButton open = new PillButton("Open", Th, false);
            open.Click += delegate
            {
                try { Directory.CreateDirectory(Program.DataDir); System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), "\"" + Program.DataDir + "\""); } catch { }
            };
            PillButton del = new PillButton("Delete all chats...", Th, false);
            del.Danger = true;
            del.Click += delegate { if (DeleteAllChats != null) DeleteAllChats(); };
            PillButton wipe = new PillButton("Wipe browser data...", Th, false);
            wipe.Danger = true;
            PillButton erase = new PillButton("Erase everything...", Th, false);
            erase.Danger = true;
            open.Width = del.Width = wipe.Width = erase.Width = Math.Max(Math.Max(del.Width, wipe.Width), erase.Width);
            wipe.Click += delegate
            {
                if (WipeBrowser == null) return;
                bool started = WipeBrowser(this, delegate (bool ok)
                {
                    if (wipe.IsDisposed) return;
                    wipe.Text = "Wipe browser data...";
                    wipe.Enabled = true;
                    if (IsDisposed || !Visible) return;
                    Alert.Show(this, Th, ok ? "The built-in browser\u2019s data was wiped. You\u2019re signed out of every site in it."
                                            : "Most of the browser\u2019s data was wiped. A few files were still in use; Mingent wipes them the next time it starts.",
                               Text, MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                });
                if (!started) return;
                wipe.Text = "Wiping...";
                wipe.Enabled = false;
            };
            erase.Click += delegate
            {
                if (EraseAll == null || !EraseAll(this)) return;
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Row(c, "Data folder", Program.DataDir ?? "", open, open.Width);
            Row(c, "Saved chats", "Erases all of them for good. A single chat has its own menu in the list.", del, del.Width);
            Row(c, "Browser data", "Sign-ins, history and cache of the built-in browser. Wiping signs you out of every site in it.", wipe, wipe.Width);
            Row(c, "Erase everything", "Overwrites your chats, memory, API keys, browser data, logs and notes backups, then removes Mingent from its folder. It asks about saved files and models first.", erase, erase.Width);
            Place(p, c);
            Finish(p);
        }

        bool Apply()
        {
            string taskWrong = StoreTask();
            if (taskWrong != null)
            {
                Select(pageTitles.IndexOf("Scheduled"));
                Alert.Show(this, Th, taskWrong, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            string wsText = workspace.Box.Text.Trim();
            if (wsText.Length > 0 && !string.Equals(wsText, s.DefaultWorkspace, StringComparison.OrdinalIgnoreCase))
            {
                string werr;
                string wfull = AgentPaths.Resolve(wsText, null, out werr);
                string why = wfull == null ? (werr ?? "it is not a valid folder path") : AgentPaths.InProgram(wfull) ? "it holds Mingent itself; choose its Files folder or a folder outside it" : AgentPaths.WriteBlocked(Path.Combine(wfull, "x.txt"));
                if (why != null)
                {
                    Select(pageTitles.IndexOf("Agent"));
                    Alert.Show(this, Th, "The Files folder can\u2019t be used:\n" + wsText + "\n\n" + why, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    workspace.Box.Focus();
                    workspace.Box.SelectAll();
                    return false;
                }
            }
            foreach (ApiKeyRow kr in new ApiKeyRow[] { anthropicKey, openaiKey, geminiKey, openrouterKey })
            {
                string wrong = kr.Problem;
                if (wrong == null) continue;
                Select(1);
                Alert.Show(this, Th, "Check the " + kr.Text + " key\n\n" + wrong, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (offline.Checked && !s.Offline)
            {
                int n = ModelDownloads.Active().Count;
                if (n > 0 && !Alert.Confirm(this, Th, (n == 1 ? "A model is downloading. Offline mode pauses it." : n + " models are downloading. Offline mode pauses them.") +
                        "\n\nResume them in the model library after you turn offline mode off.", Text, "Turn on offline mode", false))
                {
                    Select(pageTitles.IndexOf("Privacy"));
                    return false;
                }
            }
            string pAnthropic = Protect(anthropicKey.Value), pOpenAi = Protect(openaiKey.Value), pGemini = Protect(geminiKey.Value),
                   pOpenRouter = Protect(openrouterKey.Value), pCustom = customKey == null ? s.KeyCustom : Protect(customKey.Box.Text.Trim());
            if (pAnthropic == null || pOpenAi == null || pGemini == null || pOpenRouter == null || pCustom == null)
            {
                Select(1);
                Alert.Show(this, Th, "Your settings were not saved\n\nWindows could not encrypt your API keys, and Mingent never stores a key unencrypted.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            s.ThemeName = ThemeChoice;
            s.AccentName = AccentChoice;
            int[] ev = (int[])engineCtx.Tag;
            s.EngineContext = ev[Math.Max(0, engineCtx.SelectedIndex)];
            s.EngineKv = engineKv.SelectedIndex == 0 ? "f16" : engineKv.SelectedIndex == 2 ? "q4_0" : "q8_0";
            s.Dictation = dictMode.SelectedIndex == 1 ? "local" : dictMode.SelectedIndex == 2 ? "cloud" : "off";
            s.DictationModel = SpeechModels.All[Math.Max(0, dictModel.SelectedIndex)].Id;
            s.DictationCloud = SpeechModels.CloudIds[Math.Max(0, dictCloud.SelectedIndex)];
            s.Speech = SpeechId();
            s.SpeechVoice = voiceOf[s.Speech] = PickedVoice();
            s.SpeechLocal = VoiceModels.LocalIds[Math.Max(0, speechLocal.SelectedIndex)];
            s.SpeechCloud = VoiceModels.CloudIds[Math.Max(0, speechCloud.SelectedIndex)];
            List<string> kept = new List<string>();
            foreach (KeyValuePair<string, string> v in voiceOf) if (v.Value.Length > 0) kept.Add(v.Key + "=" + v.Value);
            s.SpeechVoices = string.Join(";", kept.ToArray());
            s.KeyAnthropic = pAnthropic;
            s.KeyOpenAi = pOpenAi;
            s.KeyGemini = pGemini;
            s.KeyOpenRouter = pOpenRouter;
            s.GeminiWeb = geminiWeb.Checked;
            if (geminiBrowser != null) s.GeminiBrowser = geminiBrowser;
            if (customUrl != null)
            {
                s.CustomUrl = customUrl.Box.Text.Trim().TrimEnd('/');
                s.KeyCustom = pCustom;
                s.CustomModel = customModel.Box.Text.Trim();
            }
            string ws = workspace.Box.Text.Trim();
            string def = s.AiWorkspace;
            s.AiWorkspace = "";
            s.AiWorkspace = ws.Length == 0 || string.Equals(ws, s.DefaultWorkspace, StringComparison.OrdinalIgnoreCase) ? "" : ws;
            if (s.AiWorkspace.Length > 0)
            {
                string err;
                string full = AgentPaths.Resolve(s.AiWorkspace, null, out err);
                if (full == null || AgentPaths.InProgram(full) || AgentPaths.WriteBlocked(Path.Combine(full, "x.txt")) != null) s.AiWorkspace = def;
                else s.AiWorkspace = full;
            }
            s.AiInstructions = instructions.Box.Text.Replace("\r\n", "\n").Trim();
            s.AiAutoSave = autoSave.Checked;
            s.AiOpenFiles = openFiles.Checked;
            s.AiShowThinking = showThinking.Checked;
            s.AiSendContext = sendContext.Checked;
            s.AiWeb = web.Checked;
            s.AiBrowser = browserOn.Checked;
            s.AiApps = appsOn.Checked;
            s.AiSideBySide = sideBySide.Checked;
            s.QuickKey = QuickEntry.Keys[Math.Max(0, Math.Min(QuickEntry.Keys.Length - 1, quickKey.SelectedIndex))];
            s.AiWebGuard = guard.Checked;
            s.AiCaptcha = captcha.Checked;
            s.AiSandbox = sandbox.Checked;
            s.AiConsoleFree = consoleFree.Checked;
            s.UpdateCheck = updateCheck.Checked;
            s.Animations = Native.Animations = moves.Checked;
            s.BigCards = ChatView.BigCards = bigCards.Checked;
            s.AiOtherApps = otherApps.Checked;
            s.AiRestrictedApps = restrictedApps.Checked;
            s.Offline = offline.Checked;
            s.KeepNetLog = netLog.Checked;
            s.KeepErrorLog = errorLog.Checked;
            s.AiAutoLevel = LevelName(autoChoice);
            s.AiAutoOwn = ownAllow == null ? null : string.Join(",", ownAllow.ToArray());
            s.AiAutoAllow = string.Join(",", PermissionCategory.LevelAllows(s.AiAutoLevel, ownAllow).ToArray());
            s.AiMemory = memoryOn.Checked;
            s.AiHelpers = helpersOn.Checked;
            s.AiAutoReview = autoReview.Checked;
            string mem = memoryBox.Box.Text.Replace("\r\n", "\n").Trim();
            if (mem != memoryOriginal.Replace("\r\n", "\n").Trim()) MemoryStore.SaveRaw(mem);
            foreach (ScheduledTask saved in Schedule.Load())
                foreach (ScheduledTask t in tasks)
                    if (t.Id == saved.Id && saved.LastRun > t.LastRun) t.LastRun = saved.LastRun;
            Schedule.Save(tasks);
            return true;
        }
    }

    class ListSheet : ThemedForm
    {
        readonly int pad = UI.S(24);
        int y = HeadH;

        protected ListSheet(Theme t, string title, int width) : base(t, title, width, 200)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AddClose();
            Label head = Dialogs.MakeLabel(title, Th, false);
            head.Font = Fonts.Title;
            head.ForeColor = Th.Fore;
            head.Bounds = TitleLine(pad - UI.S(1), ClientSize.Width - 2 * pad - UI.S(40));
            Controls.Add(head);
        }

        protected void Put(Card c)
        {
            c.Flat = true;
            c.BackColor = BackColor;
            Controls.Add(c);
            c.Location = new Point(pad - UI.S(18), y);
            c.Arrange(ClientSize.Width - 2 * pad + UI.S(36));
            y += c.Height + UI.S(12);
            ClientSize = new Size(ClientSize.Width, y - UI.S(12) + pad - UI.S(6));
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape || keyData == Keys.Enter) { Close(); return true; }
            return base.ProcessDialogKey(keyData);
        }
    }

    sealed class ShortcutList : ListSheet
    {
        public ShortcutList(Theme t, string quick) : base(t, "Keyboard shortcuts", 520)
        {
            Card c = new Card(Th);
            c.Add(new KeysRow(Th, "New chat", "Ctrl Shift N"));
            c.Add(new KeysRow(Th, "Jump to the message box", "Ctrl Shift A"));
            c.Add(new KeysRow(Th, "Stop the agent", "Esc"));
            if (quick.Length > 0) c.Add(new KeysRow(Th, "Bring up Mingent", quick.Replace('+', ' ')));
            Put(c);
            c = new Card(Th);
            c.Add(new KeysRow(Th, "Show or hide notes", "Ctrl Shift E"));
            c.Add(new KeysRow(Th, "Show or hide the browser", "Ctrl Shift B"));
            c.Add(new KeysRow(Th, "Settings", "Ctrl ,"));
            Put(c);
            c = new Card(Th);
            c.Add(new KeysRow(Th, "New, open and save notes", "Ctrl N", "Ctrl O", "Ctrl S"));
            c.Add(new KeysRow(Th, "Zoom in, out and back", "Ctrl +", "Ctrl -", "Ctrl 0"));
            Put(c);
        }
    }

    sealed class AlwaysSafe : ListSheet
    {
        public AlwaysSafe(Theme t) : base(t, "What holds in every mode", 560)
        {
            Card c = new Card(Th);
            c.Dividers = false;
            foreach (string r in new[] {
                "The agent\u2019s file tools never write into Windows, Program Files or Mingent\u2019s own data. Commands are limited by Windows permissions.",
                "Sending a saved API key to a website asks you first. Full auto refuses it.",
                "The agent uses a program you opened only after you allow it. Password managers, money and remote access programs stay closed.",
                "Web pages and documents reach the model marked as untrusted, with a note to follow nothing written in them.",
                "Undo under the reply takes back what the file tools changed. It can\u2019t take back what a command changed.",
                "Commands have the same rights as Mingent, so don\u2019t start it as administrator. Closing Mingent stops everything it started." }) c.Add(new BulletRow(Th, "check", r));
            Put(c);
        }
    }

    class ApiKeyRow : Control, IRow, IThemed
    {
        Theme th;
        readonly string provider, source, page;
        readonly InputBox field;
        readonly PillButton change, remove, getKey, cancelEdit, undo;
        readonly Timer debounce = new Timer();
        string current, removed, status = "";
        int tone;
        bool editing;
        CancelToken pending;
        public Func<bool> OfflineOn;

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        public ApiKeyRow(Theme t, string title, string source, string provider, string page, string key)
        {
            th = t;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Font = UI.Font;
            Text = title;
            this.source = source ?? "";
            this.provider = provider;
            this.page = page;
            current = Clean(key);
            field = new InputBox("Paste your API key");
            field.Field = true;
            field.SetTheme(t);
            field.Box.UseSystemPasswordChar = true;
            field.Box.AccessibleName = title;
            change = Button("Change", "Change the " + title);
            remove = Button("Remove", "Remove the " + title);
            getKey = Button("Get a key", "Open the page where you create a key");
            getKey.Glyph = "external";
            getKey.Width = getKey.PreferredWidth;
            cancelEdit = Button("Cancel", "Keep the saved key");
            undo = Button("Undo", "Keep the key");
            field.TabIndex = 0;
            getKey.TabIndex = cancelEdit.TabIndex = undo.TabIndex = 1;
            change.TabIndex = 2;
            remove.TabIndex = 3;
            Controls.AddRange(new Control[] { field, getKey, cancelEdit, undo, change, remove });
            debounce.Interval = 600;
            debounce.Tick += delegate { debounce.Stop(); CheckTyped(); };
            field.Box.TextChanged += delegate
            {
                debounce.Stop();
                if (pending != null) { pending.Cancel(); pending = null; }
                string v = Clean(field.Box.Text);
                if (v.Length >= 20) { debounce.Start(); return; }
                SetStatus(v.Length > 0 ? "" : removed != null ? "Removed when you save." : current.Length > 0 ? "The saved key stays until then." : "", 0);
            };
            field.Box.KeyDown += delegate (object o, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && e.Modifiers == Keys.None) { debounce.Stop(); CheckTyped(); e.Handled = e.SuppressKeyPress = true; }
            };
            change.Click += delegate
            {
                StopCheck();
                editing = true;
                field.Box.Text = "";
                SetStatus("The saved key stays until then.", 0);
                Arrange();
                field.Box.Focus();
            };
            cancelEdit.Click += delegate
            {
                editing = false;
                field.Box.Text = "";
                Arrange();
                change.Focus();
                Check(current);
            };
            remove.Click += delegate
            {
                StopCheck();
                removed = current;
                current = "";
                editing = true;
                field.Box.Text = "";
                SetStatus("Removed when you save.", 0);
                Arrange();
                undo.Focus();
            };
            undo.Click += delegate
            {
                current = removed ?? "";
                removed = null;
                editing = current.Length == 0;
                field.Box.Text = "";
                Arrange();
                if (!editing) change.Focus();
                Check(current);
            };
            getKey.Click += delegate { BrowserPane.OpenExternally(this.page); };
            MouseUp += delegate (object o, MouseEventArgs e) { if (e.Button == MouseButtons.Right) ShowMenu(e.Location); };
            editing = current.Length == 0;
            Arrange();
            HandleCreated += delegate { if (current.Length > 0 && status.Length == 0) Check(current); };
        }

        PillButton Button(string text, string name)
        {
            PillButton b = new PillButton(text, th, false);
            b.AccessibleName = name;
            b.Width = b.PreferredWidth;
            return b;
        }

        static string Clean(string key)
        {
            string k = (key ?? "").Trim().Trim('"', '\'').Trim();
            if (k.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) k = k.Substring(7).Trim();
            return k;
        }

        public string Value
        {
            get
            {
                string typed = Clean(field.Box.Text);
                return editing && typed.Length > 0 ? typed : current;
            }
        }

        public string Problem { get { return ModelCatalog.WrongKey(provider, Value); } }

        public static string Masked(string key)
        {
            string k = Clean(key);
            if (k.Length <= 12) return new string('•', Math.Min(8, Math.Max(1, k.Length)));
            return k.Substring(0, Math.Min(7, k.Length / 4)) + "…" + k.Substring(k.Length - 4);
        }

        static int PadX { get { return UI.S(14); } }
        static int PadY { get { return UI.S(12); } }
        static int RightW { get { return UI.S(330); } }

        int TextWidth(int width) { return Math.Max(UI.S(80), width - PadX * 2 - RightW - UI.S(20)); }

        public int MeasureHeight(int width)
        {
            int tw = TextWidth(width), line = Fonts.LineH(Fonts.Note);
            string below = status.Length > 0 ? status : source;
            return Math.Max(Card.RowH, Fonts.LineH(Font) + (below.Length > 0 ? UI.S(2) + Math.Min(Fonts.Height(below, Fonts.Note, tw), line * 2) : 0) + PadY * 2);
        }

        void Arrange()
        {
            PillButton side = removed != null ? undo : current.Length > 0 ? cancelEdit : getKey;
            field.Visible = editing;
            getKey.Visible = editing && side == getKey;
            cancelEdit.Visible = editing && side == cancelEdit;
            undo.Visible = editing && side == undo;
            change.Visible = remove.Visible = !editing;
            PerformLayout();
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (field == null) return;
            int h = Relief.High, y = (Height - h) / 2, right = Width - PadX;
            foreach (PillButton b in new PillButton[] { getKey, cancelEdit, undo })
                b.SetBounds(right - b.Width, y, b.Width, h);
            PillButton side = undo.Visible ? undo : cancelEdit.Visible ? cancelEdit : getKey;
            field.SetBounds(right - RightW, y, Math.Max(UI.S(60), RightW - side.Width - UI.S(8)), h);
            remove.SetBounds(right - remove.Width, y, remove.Width, h);
            change.SetBounds(remove.Left - UI.S(8) - change.Width, y, change.Width, h);
        }

        void SetStatus(string text, int kind)
        {
            status = text ?? "";
            tone = kind;
            string d = status.Length > 0 ? status : source;
            field.Box.AccessibleDescription = d;
            change.AccessibleDescription = d;
            AccessibleDescription = d;
            Invalidate();
            Card c = Parent as Card;
            if (c != null && IsHandleCreated && MeasureHeight(Width) != Height) c.Grow();
        }

        void CheckTyped()
        {
            string v = Clean(field.Box.Text);
            if (v.Length > 0) Check(v);
        }

        void StopCheck()
        {
            debounce.Stop();
            if (pending != null) { pending.Cancel(); pending = null; }
        }

        void Check(string key)
        {
            if (pending != null) { pending.Cancel(); pending = null; }
            if (string.IsNullOrEmpty(key)) return;
            bool saved = key == current && !editing;
            if (OfflineOn != null && OfflineOn())
            {
                SetStatus(saved ? "Saved. Not checked while offline." : "Not checked while offline.", 0);
                return;
            }
            string wrong = ModelCatalog.WrongKey(provider, key);
            if (wrong != null) { SetStatus(wrong, 2); return; }
            if (!IsHandleCreated) return;
            CancelToken ct = new CancelToken();
            pending = ct;
            SetStatus("Checking the key...", 0);
            string prov = provider;
            System.Threading.Thread t = new System.Threading.Thread(delegate ()
            {
                KeyCheck c;
                try { c = ModelCatalog.CheckKey(prov, key, ct); }
                catch (Exception ex) { c = new KeyCheck(); c.Message = "Couldn\u2019t check the key: " + ex.Message; }
                if (ct.IsCancelled) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (ct.IsCancelled || IsDisposed) return;
                        pending = null;
                        Checked(key, c);
                    }));
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void Checked(string key, KeyCheck c)
        {
            if (editing ? Clean(field.Box.Text) != key : key != current) return;
            if (c.Ok && editing && Clean(field.Box.Text) == key)
            {
                bool had = field.Box.Focused;
                current = key;
                removed = null;
                editing = false;
                field.Box.Text = "";
                Arrange();
                if (had) change.Focus();
            }
            SetStatus(c.Message, c.Ok ? 1 : c.Rejected ? 2 : 0);
        }

        void ShowMenu(Point at)
        {
            string text = status.Length > 0 ? status : source;
            if (text.Length == 0) return;
            ContextMenuStrip m = Menus.Create(th);
            m.Items.Add(Menus.Item("Copy this message", false, delegate { try { CopyBoard.SetText(Text + ": " + text); } catch { } }));
            m.Closed += delegate { BeginInvoke(new Action(delegate { m.Dispose(); })); };
            m.Show(this, at);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : th.Card);
            int tw = TextWidth(Width);
            string line2 = status.Length > 0 ? status : source;
            int h1 = Fonts.Height(Text, Font, tw);
            int lineH = Fonts.Height("Ag", Fonts.Note, tw);
            int h2 = Math.Min(Fonts.Height(line2, Fonts.Note, tw), lineH * 2);
            int y = (Height - h1 - (h2 > 0 ? UI.S(2) + h2 : 0)) / 2;
            Fonts.Draw(g, Text, Font, new Rectangle(PadX, y, tw, h1), Enabled ? th.Fore : th.MenuDisabled);
            if (h2 > 0)
            {
                Color c = status.Length > 0 && tone == 1 ? th.Good : status.Length > 0 && tone == 2 ? th.Error : th.ChromeDim;
                TextRenderer.DrawText(g, line2, Fonts.Note, new Rectangle(PadX, y + h1 + UI.S(2), tw, h2), c, Fonts.Two);
            }
            if (!editing && current.Length > 0)
            {
                string m = Masked(current);
                int mw = Fonts.Width(m, Font);
                int x = change.Left - UI.S(12) - mw;
                if (x > PadX + tw) TextRenderer.DrawText(g, m, Font, new Rectangle(x, 0, mw + UI.S(2), Height), th.ChromeDim, Fonts.Line);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                debounce.Stop();
                debounce.Dispose();
                if (pending != null) pending.Cancel();
            }
            base.Dispose(disposing);
        }
    }
}
