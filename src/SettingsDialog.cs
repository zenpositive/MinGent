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
            ClientSize = new Size(UI.S(w), UI.S(h));
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            try { Icon = Glyphs.AppIcon(); } catch { }
        }

        bool cloaked, revealed;
        System.Windows.Forms.Timer reveal;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.SetTitleBar(this, Th);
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
            if (!cloaked) return;
            cloaked = false;
            Native.PaintNow(this);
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
            if (IsHandleCreated) Native.SetTitleBar(this, t);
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
                b.Box.ScrollBars = ScrollBars.Vertical;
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

        InputBox lmToken, customUrl, customKey, customModel, workspace, instructions, memoryBox;
        ApiKeyRow anthropicKey, openaiKey, geminiKey, openrouterKey;
        SwitchRow geminiWeb;
        string geminiBrowser;
        string memoryOriginal = "";
        ThemedCombo lmCtx, engineCtx, engineKv, quickKey, dictMode, dictModel, dictCloud, speechMode, speechLocal, speechCloud, speechVoice;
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
        SwitchRow offline, netLog, errorLog, lmUnload, engineUpdates, updateCheck, autoSave, openFiles, showThinking, sendContext, web, browserOn, guard, appsOn, sideBySide, memoryOn, helpersOn, autoReview, captcha, sandbox, consoleFree, otherApps, restrictedApps;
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

        static readonly int[] CtxValues = { 0, 8192, 16384, 32768, 49152, 65536, 98304, 131072, 196608, 262144 };
        static readonly string[] CtxNames = { "LM Studio's default", "8K", "16K", "32K", "48K", "64K", "96K", "128K", "192K", "256K" };

        static int NavW { get { return UI.S(212); } }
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
            nav.SetBounds(0, 0, NavW, ClientSize.Height - FootH);
            nav.SelectedIndexChanged += delegate { Select(nav.SelectedIndex); };
            nav.MouseWheel += delegate (object o, MouseEventArgs e)
            {
                int i = nav.SelectedIndex;
                if (i < 0 || i >= pages.Count) return;
                Point at = pages[i].PointToClient(Control.MousePosition);
                if (pages[i].ClientRectangle.Contains(at)) pages[i].Wheel(e.Delta);
            };
            body.SetBounds(NavW, 0, ClientSize.Width - NavW, ClientSize.Height - FootH);
            body.BackColor = Th.Chrome;
            Controls.Add(nav);
            Controls.Add(body);
            ok = Dialogs.MakeButton("Save", Th, true);
            cancel = Dialogs.MakeButton("Cancel", Th, false);
            cancel.Location = new Point(ClientSize.Width - UI.S(20) - cancel.Width, ClientSize.Height - FootH + (FootH - cancel.Height) / 2);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Th.Border))
                e.Graphics.DrawLine(p, 0, ClientSize.Height - FootH, ClientSize.Width, ClientSize.Height - FootH);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            nav.Focus();
            if (showPage != null && showAt != null) showPage.ScrollTo(Math.Max(0, showAt.Top - UI.S(8)), false);
        }

        Label cloudHeading, keysHeading;
        ScrollHost showPage;
        Control showAt;

        int X0 { get { return UI.S(14); } }
        int Y(ScrollHost p) { return (int)p.Tag; }
        void Advance(ScrollHost p, int dy) { p.Tag = (int)p.Tag + dy; }
        int W(ScrollHost p) { return p.Width - ScrollHost.BarW - X0 - UI.S(14); }

        public void OpenPage(string title)
        {
            bool cloud = title == "Cloud models", keys = title == "Keyboard shortcuts";
            int i = pageTitles.IndexOf(cloud ? "Models" : keys ? "General" : title ?? "");
            if (i < 0) return;
            Select(i);
            Label heading = cloud ? cloudHeading : keys ? keysHeading : null;
            if (heading == null) return;
            showPage = pages[i];
            showAt = heading;
            if (Visible) showPage.ScrollTo(Math.Max(0, showAt.Top - UI.S(8)), false);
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
            p.Tag = UI.S(20);
            Label l = Dialogs.MakeLabel(title, Th, false);
            l.Font = Fonts.Title;
            l.ForeColor = Th.Fore;
            int h = Fonts.Title.Height + UI.S(6);
            l.SetBounds(X0, Y(p), W(p), h);
            p.Content.Controls.Add(l);
            Advance(p, h + UI.S(14));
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
            for (int k = 0; k < pages.Count; k++) pages[k].Visible = k == i;
            if (nav.SelectedIndex != i) nav.SelectedIndex = i;
        }

        Label Section(ScrollHost p, string title, string desc)
        {
            if (Y(p) > UI.S(90)) Advance(p, UI.S(14));
            Label l = Dialogs.MakeLabel(title, Th, false);
            l.Font = Fonts.Heading;
            l.ForeColor = Th.Fore;
            int h = Fonts.Heading.Height + UI.S(2);
            l.SetBounds(X0 + UI.S(2), Y(p), W(p), h);
            p.Content.Controls.Add(l);
            Advance(p, h + UI.S(4));
            if (!string.IsNullOrEmpty(desc)) Note(p, desc);
            else Advance(p, UI.S(4));
            return l;
        }

        void Note(ScrollHost p, string text)
        {
            Label l = Dialogs.MakeLabel(text, Th, true);
            int w = W(p) - UI.S(4);
            int h = Fonts.Height(text, UI.Font, w);
            l.SetBounds(X0 + UI.S(2), Y(p), w, h + UI.S(2));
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
            Advance(p, c.Height + UI.S(10));
        }

        FieldRow Row(Card c, string title, string note, Control field, int width)
        {
            int h = UI.S(32);
            return c.Add(new FieldRow(Th, title, note, field, width, h, false, null));
        }

        SwitchRow Switch(Card c, string title, string note, bool value)
        {
            return c.Add(new SwitchRow(Th, title, note, value));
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
            if (!GeminiHelper.SetUp) return "Not set up. Works in Brave, Chrome, Edge, Vivaldi and Opera.";
            if (!GeminiBridge.Running) return "Set up. It runs while the switch above is on.";
            bool good;
            return GeminiHelper.StatusLine(out good) + ".";
        }

        static string Words(int tokens) { return "about " + (tokens * 3 / 4).ToString("N0", Program.Regional) + " words"; }

        static int Round(int tokens) { return Math.Max(50, (int)Math.Round(tokens / 50.0) * 50); }

        static string Tokens(List<AgentTool> tools) { return "about " + Round(AgentToolbox.Tokens(tools)).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " tokens"; }

        static string Tokens(AgentTool tool) { return Tokens(new List<AgentTool>(new AgentTool[] { tool })); }

        static string Cap(string s) { return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s; }

        void BuildGeneral()
        {
            ScrollHost p = AddPage("General", "sliders");
            Section(p, "Appearance", null);
            Card c = NewCard(p);
            themeBox = new Segmented(Th, new string[] { "System", "Light", "Dark" }, s.ThemeName == "light" ? 1 : s.ThemeName == "dark" ? 2 : 0);
            Row(c, "Theme", "System follows the light or dark setting in Windows.", themeBox, themeBox.PreferredWidth);
            accentBox = new Segmented(Th, new string[] { "Mingent green", "Windows" }, s.AccentName == "windows" ? 1 : 0);
            Row(c, "Accent color", "Windows uses the accent color you picked in Windows Settings.", accentBox, accentBox.PreferredWidth);
            themeBox.SelectedIndexChanged += delegate { if (PreviewLook != null) PreviewLook(ThemeChoice, AccentChoice); };
            accentBox.SelectedIndexChanged += delegate { if (PreviewLook != null) PreviewLook(ThemeChoice, AccentChoice); };
            Place(p, c);

            Section(p, "Files", null);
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
                if (err != null) Alert.Show(this, Th, "Windows did not accept the change.\n\n" + err, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else if (now && !was) Alert.Show(this, Th, "Mingent is now in the Open with menu for text and code files: right-click a file and choose Open with.\n\nTo open them with a double-click, use Open Windows Settings below.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            defaults.Click += delegate { FileTypes.OpenDefaultApps(); };
            Row(c, "Show Mingent in Open with", "For text and code files such as .txt, .md, .json, .log and .py. They open in Notes.", reg, reg.Width);
            Row(c, "Open files with a double-click", "In Windows Settings, pick Mingent for the file types you want. Apps can't do this for you.", defaults, defaults.Width);
            Place(p, c);

            keysHeading = Section(p, "Keyboard shortcuts", null);
            c = NewCard(p);
            c.Add(new KeysRow(Th, "New chat", "Ctrl Shift N"));
            c.Add(new KeysRow(Th, "Open the agent and jump to the message box", "Ctrl Shift A"));
            c.Add(new KeysRow(Th, "Stop the agent", "Esc"));
            c.Add(new KeysRow(Th, "Plan first on or off", "Shift Tab"));
            c.Add(new KeysRow(Th, "Show or hide notes", "Ctrl Shift E"));
            c.Add(new KeysRow(Th, "Show or hide the browser", "Ctrl Shift B"));
            c.Add(new KeysRow(Th, "New, open and save notes", "Ctrl N", "Ctrl O", "Ctrl S"));
            c.Add(new KeysRow(Th, "Zoom in, out and back", "Ctrl +", "Ctrl -", "Ctrl 0"));
            c.Add(new KeysRow(Th, "Settings", "Ctrl ,"));
            quickKey = MakeCombo(QuickEntry.Names, QuickEntry.Index(s.QuickKey));
            bool taken = Program.Primary && QuickEntry.Clean(s.QuickKey).Length > 0 && QuickEntry.Held != QuickEntry.Clean(s.QuickKey);
            Row(c, "Bring up Mingent from any program", taken ? "Another program, or another copy of Mingent, has this shortcut now, so it doesn't bring up this window. Choose another one, or close the other program." :
                "Press it anywhere and Mingent comes to the front with the message box ready. It works while Mingent is running.", quickKey, quickKey.PreferredWidth);
            Place(p, c);

            Section(p, "Commands", "Type them in the message box. A list shows up as soon as you type /.");
            c = NewCard(p);
            foreach (SlashCommand sc in SlashCommands.All) c.Add(new KeysRow(Th, sc.Detail, sc.Name));
            Place(p, c);

            Section(p, "Updates", null);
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
            Row(c, "Mingent " + ReleaseVersion.Display(Updater.Current), "Installs a newer version from GitHub when you click, only if both of the developer's keys signed it. Mingent then restarts as the new version.", check, check.Width);
            updateCheck = Switch(c, "Look for updates when Mingent starts", "Mingent asks GitHub for a newer signed release when it starts and twice a day while it runs, and shows Update available in the sidebar. Nothing is installed until you click it. Offline mode skips this.", s.UpdateCheck);
            Place(p, c);

            Section(p, "Reset", null);
            c = NewCard(p);
            PillButton reset = new PillButton("Reset...", Th, false);
            reset.Click += delegate
            {
                if (!Alert.Confirm(this, Th, ResetPrompt, Text, "Reset", true)) return;
                if (ResetAll != null) ResetAll();
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Row(c, "Reset settings", "Every setting goes back to how Mingent comes. Your chats, memory, API keys, instructions, models and offline mode stay.", reset, reset.Width);
            Place(p, c);
            Finish(p);
        }

        void BuildModels()
        {
            ScrollHost p = AddPage("Models", "library");
            Section(p, "Built-in engine", "Runs models on this PC with llama.cpp " + Engine.BuildVersion + ", checked against checksums built into Mingent. Set it up and download models from Models in the sidebar.");
            Card c = NewCard(p);
            c.Add(new FieldRow(Th, "Status", Engine.Instance.StatusText, null, 0, 0, false, null));
            int[] ctxVals = { 0, 8192, 16384, 32768, 49152, 65536, 98304, 131072, 196608, 262144 };
            string[] ctxNames = { "Auto", "8K", "16K", "32K", "48K", "64K", "96K", "128K", "192K", "256K" };
            int ei = Array.IndexOf(ctxVals, s.EngineContext);
            engineCtx = MakeCombo(ctxNames, ei < 0 ? 0 : ei);
            engineCtx.Tag = ctxVals;
            engineCtx.SetNote(0, "as much as fits");
            engineCtx.SetBadge(0, "Recommended");
            for (int i = 1; i < ctxVals.Length; i++) engineCtx.SetNote(i, Words(ctxVals[i]));
            Row(c, "Context length", "How much of the chat the model can see at once. Auto picks the most that fits in your graphics memory.", engineCtx, UI.S(200));
            engineKv = MakeCombo(new string[] { "Full precision", "Compact", "Smallest" }, s.EngineKv == "f16" ? 0 : s.EngineKv == "q4_0" ? 2 : 1);
            engineKv.NotesBelow = true;
            engineKv.SetNote(0, "f16, uses the most memory");
            engineKv.SetNote(1, "q8_0, about twice the context, almost no quality loss");
            engineKv.SetNote(2, "q4_0, the most context, slightly lower quality");
            engineKv.SetBadge(1, "Recommended");
            Row(c, "Context memory", "Compact fits about twice as much context as full precision.", engineKv, UI.S(200));
            PillButton folder = new PillButton(ModelLibrary.OwnRoot, Th, false);
            folder.PathText = true;
            folder.Click += delegate
            {
                string err;
                if (ModelFolder.Choose(this, Th, s, out err)) { folder.Text = ModelLibrary.OwnRoot; folder.Invalidate(); }
                else if (err != null) Alert.Show(this, Th, err, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            Row(c, "Model folder", "Where downloaded models are saved. Models already in other folders stay there and keep working.", folder, UI.S(300));
            engineUpdates = Switch(c, "Offer newer llama.cpp releases", "Mingent installs the llama.cpp release it was tested with. On: Models also offers newer releases from GitHub, checked only against GitHub's own checksums.", s.OfferEngineUpdates);
            Place(p, c);

            cloudHeading = Section(p, "Cloud models", "With a cloud model, your messages and the files the agent reads go to that provider. Keys are encrypted with your Windows account and only sent to their own provider.");
            c = NewCard(p);
            anthropicKey = KeyRow(c, "Claude API key", "From platform.claude.com", "anthropic", "https://platform.claude.com/settings/keys", s.KeyAnthropic);
            openaiKey = KeyRow(c, "OpenAI API key", "From platform.openai.com", "openai", "https://platform.openai.com/api-keys", s.KeyOpenAi);
            geminiKey = KeyRow(c, "Gemini API key", "From aistudio.google.com. Free keys work, with daily limits.", "gemini", "https://aistudio.google.com/apikey", s.KeyGemini);
            openrouterKey = KeyRow(c, "OpenRouter API key", "From openrouter.ai. One key for models from many providers.", "openrouter", "https://openrouter.ai/settings/keys", s.KeyOpenRouter);
            Place(p, c);

            Section(p, GeminiWeb.Title, "Your Gemini account's models without an API key, through a small helper extension in your own browser. This is not an official Google API: it can stop working when Google changes its site, and Google's terms may not allow it, so use it at your own risk.");
            c = NewCard(p);
            geminiWeb = Switch(c, "Use Gemini through my browser", "The models your account has show up in the model menu. Your messages and the files the agent reads go to Google under that account.", s.GeminiWeb);
            PillButton setUp = new PillButton(GeminiHelper.SetUp ? "Set up again..." : "Set up...", Th, false);
            FieldRow helperRow = Row(c, "Helper extension", HelperNote(), setUp, UI.S(150));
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

            Section(p, "Other model servers", "Only if you already run one. The built-in engine does the same job.");
            c = NewCard(p);
            customUrl = MakeField(s.CustomUrl, false, false);
            Row(c, "Server address", "Any OpenAI-compatible server, ending in /v1. For example http://localhost:11434/v1 for Ollama.", customUrl, UI.S(260));
            customKey = MakeField(Secret.Unprotect(s.KeyCustom), true, false);
            Row(c, "API key", "Optional", customKey, UI.S(260));
            customModel = MakeField(s.CustomModel, false, false);
            Row(c, "Model name", "Optional", customModel, UI.S(260));
            Place(p, c);
            c = NewCard(p);
            lmToken = MakeField(Secret.Unprotect(s.KeyLmStudio), true, false);
            Row(c, "LM Studio API token", "Mingent finds LM Studio's server by itself. A token is only needed if you turned on authentication there.", lmToken, UI.S(240));
            int ci = Array.IndexOf(CtxValues, s.LmContext);
            lmCtx = MakeCombo(CtxNames, ci < 0 ? 0 : ci);
            lmCtx.SetNote(0, "the model's own setting");
            for (int i = 1; i < CtxValues.Length; i++) lmCtx.SetNote(i, Words(CtxValues[i]));
            Row(c, "LM Studio context", "Used when Mingent loads a model in LM Studio for you.", lmCtx, UI.S(200));
            lmUnload = Switch(c, "Unload other LM Studio models first", "Frees graphics memory when Mingent loads a model there.", s.LmUnloadOthers);
            Place(p, c);
            Finish(p);
        }

        void BuildVoice()
        {
            ScrollHost p = AddPage("Voice", "bars");
            Section(p, "Dictation", "Click the microphone in the message box and talk. Your words show up as you speak. On this PC, the speech model runs on the processor, so your graphics card stays free. It stays loaded while Mingent is open, so the microphone starts right away.");
            Card c = NewCard(p);
            dictMode = MakeCombo(new string[] { "Off", "On this PC", "OpenRouter" }, s.Dictation == "local" ? 1 : s.Dictation == "cloud" ? 2 : 0);
            dictMode.SetNote(1, "free, works offline");
            dictMode.SetNote(2, "your voice goes to the provider");
            dictRow = Row(c, "Dictation", "", dictMode, UI.S(220));
            string[] ids = Array.ConvertAll(SpeechModels.All, delegate(SpeechModel m) { return m.Id; });
            dictModel = VoiceCombo(ids, Array.ConvertAll(SpeechModels.All, delegate(SpeechModel m) { return m.Title; }), Array.ConvertAll(SpeechModels.All, delegate(SpeechModel m) { return OnPcNote(m, m.Note); }), s.DictationModel);
            Row(c, "Model on this PC", "Used with On this PC. Qwen3-ASR is one of the most accurate open speech models.", dictModel, UI.S(220));
            dictCloud = VoiceCombo(SpeechModels.CloudIds, SpeechModels.CloudNames, SpeechModels.CloudNotes, s.DictationCloud);
            Row(c, "Model on OpenRouter", "Used with OpenRouter, with your OpenRouter key. OpenRouter bills by the length of the audio.", dictCloud, UI.S(220));
            Place(p, c);
            EventHandler dictPicked = delegate { dictRow.SetNote(DictNote()); };
            dictPicked(null, null);
            dictMode.SelectedIndexChanged += dictPicked;
            dictModel.SelectedIndexChanged += dictPicked;
            dictCloud.SelectedIndexChanged += dictPicked;
            Action dictChanged = delegate { Later(delegate { dictRow.SetNote(DictNote()); }); };
            Dictation.Changed += dictChanged;
            FormClosed += delegate { Dictation.Changed -= dictChanged; };

            Section(p, "Read replies aloud", "Turn it on with the speaker button under the message box. Mingent reads the agent's answers and questions, not its steps. Starting to dictate or sending a message stops it. Voice mode, the wave button, uses both this and dictation.");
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
            speechRow = Row(c, "Read aloud", "", speechMode, UI.S(220));
            string[] notes = (string[])VoiceModels.LocalNotes.Clone();
            for (int i = 0; i < notes.Length; i++) if (LocalVoice.Is(VoiceModels.LocalIds[i])) notes[i] = OnPcNote(SpeechModels.Voice(VoiceModels.LocalIds[i]), notes[i]);
            speechLocal = VoiceCombo(VoiceModels.LocalIds, VoiceModels.LocalNames, notes, VoiceModels.OnPc(active) ? active : s.SpeechLocal);
            Row(c, "Model on this PC", "Used with On this PC. Kokoro speaks English. LFM3-Audio speaks 19 languages, Finnish among them.", speechLocal, UI.S(220));
            speechCloud = VoiceCombo(VoiceModels.CloudIds, VoiceModels.CloudNames, VoiceModels.CloudNotes, VoiceModels.OnPc(active) ? s.SpeechCloud : active);
            Row(c, "Model on OpenRouter", "Used with OpenRouter, with your OpenRouter key. OpenRouter bills by the amount of text.", speechCloud, UI.S(220));
            speechVoice = MakeCombo(new string[] { "Default" }, 0);
            Row(c, "Voice", "", speechVoice, UI.S(220));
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
            if (id == VoiceModels.Windows) return "Uses the voices installed in Windows, and the one for the reply's language when there is one.";
            return openrouterKey == null || !string.IsNullOrEmpty(openrouterKey.Value) || s.KeyOpenRouter.Length > 0 ? "Ready" : "Needs your OpenRouter key. Add it in Models.";
        }

        string DictNote()
        {
            if (dictMode == null || dictMode.SelectedIndex <= 0) return "Off";
            Settings t = new Settings();
            t.Dictation = dictMode.SelectedIndex == 1 ? "local" : "cloud";
            t.DictationModel = SpeechModels.All[Math.Max(0, dictModel.SelectedIndex)].Id;
            t.DictationCloud = SpeechModels.CloudIds[Math.Max(0, dictCloud.SelectedIndex)];
            t.KeyOpenRouter = openrouterKey != null && !string.IsNullOrEmpty(openrouterKey.Value) ? "set" : s.KeyOpenRouter;
            return Dictation.StatusText(t);
        }

        void BuildAgent()
        {
            ScrollHost p = AddPage("Agent", "face");
            Section(p, "Workspace", "Every chat gets its own folder in here for the files it makes. Deleting a chat deletes its folder. Your skills and scheduled tasks' folders live here too.");
            Card c = NewCard(p);
            workspace = MakeField(s.AiWorkspace.Length > 0 ? s.AiWorkspace : s.DefaultWorkspace, false, false);
            PillButton browse = new PillButton("Browse...", Th, false);
            browse.Click += delegate
            {
                string picked = FolderPicker.Pick(this, "Choose the Files folder", "Choose the folder that holds each chat's own folder.", workspace.Box.Text);
                if (!string.IsNullOrEmpty(picked)) workspace.Box.Text = picked;
            };
            c.Add(new FieldRow(Th, "Files folder", null, workspace, 0, UI.S(32), true, browse));
            Place(p, c);

            Section(p, "Your instructions", "Sent with every chat, like how you want answers or facts about your setup. For one project, ask the agent to keep notes in MINGENT.md in its folder.");
            c = NewCard(p);
            instructions = MakeField(s.AiInstructions, false, true);
            instructions.Box.AccessibleName = "Your instructions";
            c.Add(new FieldRow(Th, null, null, instructions, 0, UI.S(120), true, null));
            Place(p, c);

            Section(p, "Skills", "How-tos for jobs that come up again, one Markdown file each. Type / in the message box to pick one, /skill to write a new one, or ask the agent to save one.");
            c = NewCard(p);
            string skillsDir = Skills.Folder(s.DefaultWorkspace);
            PillButton skillsOpen = new PillButton("Open folder", Th, false);
            skillsOpen.Click += delegate
            {
                try { Directory.CreateDirectory(skillsDir); System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), "\"" + skillsDir + "\""); } catch { }
            };
            Row(c, "Skills folder", skillsDir, skillsOpen, skillsOpen.Width);
            Place(p, c);

            Section(p, "Tools", "Each group you switch on takes room in the model's context, so with a small local model, switch off what you don't use. Files, commands and planning are always on (" + Tokens(AgentToolbox.Create(false, false, false, 32768, false, false, false, false)) + ").");
            c = NewCard(p);
            web = Switch(c, "Web search and web pages", "Search the web and read pages and YouTube videos. With the built-in browser on, you can watch the searches there. Off: the agent can still open addresses on this PC and your network. " + Cap(Tokens(new WebSearchTool())) + ".", s.AiWeb);
            browserOn = Switch(c, "Built-in browser", "Open pages, click, type and scroll in Mingent's own browser, which keeps its own sign-ins. " + Cap(Tokens(AgentToolbox.BrowserTools(true))) + "; off by itself when the model's context is under 16K.", s.AiBrowser);
            captcha = Switch(c, "Let the agent try CAPTCHAs (experimental)", "The agent tries to solve CAPTCHAs in its own browser and hands them to you after five failed tries. Off: CAPTCHAs are left to you.", s.AiCaptcha);
            appsOn = Switch(c, "Programs it starts itself", "Open programs from the Start menu, start the ones it builds, and read, click, type and scroll in them. Opening a program from the Start menu, a Store app or one Windows opens for it asks first, unless Auto is set not to (Safety). " + Cap(Tokens(AgentToolbox.AppTools(true))) + "; off by itself under 24K.", s.AiApps);
            otherApps = Switch(c, "Programs you opened yourself", "The agent can ask to use a program you already have open; you decide for each one, in each chat, even in Full auto. Browsers, File Explorer, terminals and code editors are look-only, and mail and chat programs are not offered, unless \"Restricted programs\" is on. Needs \"Programs it starts itself\". " + Cap(Tokens(new AppAccessTool())) + ".", s.AiOtherApps);
            restrictedApps = Switch(c, "Restricted programs", "On: when you ask for it, the agent can also click and type in your browsers, File Explorer, terminals, code editors, mail and chat programs and Windows' own tools, after your OK for each program in each chat, even in Full auto. Password managers, money and remote-access programs, Windows' sign-in and admin prompts and the Windows Security app stay off limits either way. Needs \"Programs it starts itself\".", s.AiRestrictedApps);
            sideBySide = Switch(c, "Put Mingent and the program side by side", "While the agent uses a program, Mingent and the program each get half the screen, until the program closes.", s.AiSideBySide);
            helpersOn = Switch(c, "Helper agents", "The agent hands focused tasks to helpers with a fresh context, which keeps its own context small. On a local model they run one at a time, which takes longer. " + Cap(Tokens(new DelegateTool(false))) + ".", s.AiHelpers);
            autoReview = Switch(c, "Review big changes", "When the agent changes a lot of code, a helper reviews the work before the final answer.", s.AiAutoReview);
            Place(p, c);

            Section(p, "Behavior", null);
            c = NewCard(p);
            autoSave = Switch(c, "Save files after the agent changes them", "Ctrl+Z still undoes each change.", s.AiAutoSave);
            openFiles = Switch(c, "Show the files the agent writes", "Opens the files it creates or edits in Notes tabs while it works. Off, Notes stays as you left it; the chat links to each file. Files you opened yourself always update.", s.AiOpenFiles);
            showThinking = Switch(c, "Show the model's thinking", "See its reasoning while it works.", s.AiShowThinking);
            sendContext = Switch(c, "Share the open notes tab", "Tells the agent which notes tab is open and sends the text you selected with each message.", s.AiSendContext);
            Place(p, c);

            Finish(p);
        }

        void BuildMemory()
        {
            ScrollHost p = AddPage("Memory", "bookmark");
            Card c = NewCard(p);
            memoryOn = Switch(c, "Remember things between chats", "Facts like your hardware, your tools, where your projects are and how you like things done, never passwords or keys. Uses about " + Round(AgentToolbox.Tokens(new MemoryTool())) + " tokens of context, plus the facts.", s.AiMemory);
            Place(p, c);

            Section(p, "Saved facts", "One fact per line. Changes apply when you press Save.");
            c = NewCard(p);
            List<string> items = MemoryStore.Load();
            memoryOriginal = string.Join("\r\n", items.ToArray());
            memoryBox = MakeField(memoryOriginal, false, true);
            memoryBox.Box.AccessibleName = "Saved facts";
            memoryBox.Box.AccessibleDescription = "One fact per line";
            c.Add(new FieldRow(Th, null, null, memoryBox, 0, UI.S(200), true, null));
            PillButton clear = new PillButton("Clear list", Th, false);
            clear.Danger = true;
            clear.Click += delegate { memoryBox.Box.Text = ""; memoryBox.Box.Focus(); };
            Row(c, "Forget everything", "Clears the list above. Nothing is deleted until you press Save.", clear, clear.Width);
            Place(p, c);
            Note(p, "Saved in " + MemoryStore.FilePath + " on this PC only.");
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

        PillButton taskRemove;

        void DayNeeded()
        {
            if (taskDay == null || taskKind == null) return;
            string kind = Schedule.Kinds[Math.Max(0, Math.Min(Schedule.Kinds.Length - 1, taskKind.SelectedIndex))];
            string day = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            string note = kind == ScheduledTask.Weekly ? "A weekday, such as Monday." :
                          kind == ScheduledTask.Monthly ? "A day of the month, from 1 to 31." :
                          kind == ScheduledTask.Once ? "A date, such as " + day + "." : "Not needed for this choice. Leave it empty.";
            if (taskDayRow != null) taskDayRow.SetNote(note);
        }

        FieldRow taskDayRow;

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
            taskTime.Box.Text = t.Hour.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" + t.Minute.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            taskOn.Checked = t.On;
            if (taskRemove != null) taskRemove.Enabled = taskAt >= 0;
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
            taskFolder.SetNote(0, WorkFolders.TaskFolder(s.DefaultWorkspace, name.Length > 0 ? name : "the task's name"));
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
            Section(p, "Scheduled tasks", "Mingent starts these by itself while it is open. Each run is a new chat, started when the agent is not busy and you are not in the middle of something in Mingent. A run that was missed while Mingent was closed is made up for once. A run asks for your OK like any other task, so Ask mode waits for you.");
            Card c = NewCard(p);
            tasks = Schedule.Load();
            taskPick = MakeCombo(new string[] { "New task" }, 0);
            Row(c, "Task", "Pick a task to change it, or New task to add one.", taskPick, UI.S(260));
            taskName = MakeField("", false, false);
            taskName.Box.AccessibleName = "Task name";
            c.Add(new FieldRow(Th, "Name", null, taskName, UI.S(260), UI.S(32), false, null));
            taskPrompt = MakeField("", false, true);
            taskPrompt.Box.AccessibleName = "What the task should do";
            c.Add(new FieldRow(Th, "What to do", "Write it the way you would ask in the chat.", taskPrompt, 0, UI.S(110), true, null));
            taskKind = MakeCombo(Schedule.KindNames, 0);
            Row(c, "How often", null, taskKind, UI.S(200));
            taskKind.SelectedIndexChanged += delegate { DayNeeded(); };
            taskDay = MakeField("", false, false);
            taskDay.Box.AccessibleName = "Day";
            taskDayRow = new FieldRow(Th, "Day", "Every week: a weekday such as Monday. Every month: a number from 1 to 31. Once: a date such as " + DateTime.Now.AddDays(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + ". Leave it empty otherwise.", taskDay, UI.S(160), UI.S(32), false, null);
            c.Add(taskDayRow);
            taskTime = MakeField("08:00", false, false);
            taskTime.Box.AccessibleName = "Time";
            c.Add(new FieldRow(Th, "Time", "Such as 8:00 or 17:30.", taskTime, UI.S(100), UI.S(32), false, null));
            taskFolder = MakeCombo(new string[] { "Its own folder" }, 0);
            taskFolder.SelectedIndexChanged += delegate { PickTaskFolder(); };
            Row(c, "Work in", "Its own folder keeps what every run makes in one place, in Scheduled tasks in Mingent's Files folder. Or choose another folder.", taskFolder, UI.S(260));
            taskOn = Switch(c, "Switched on", "Off keeps the task but doesn't run it.", true);
            PillButton remove = new PillButton("Delete", Th, false);
            taskRemove = remove;
            remove.Danger = true;
            remove.Click += delegate
            {
                if (taskAt >= 0) tasks.RemoveAt(taskAt);
                ShowTask(tasks.Count > 0 ? 0 : -1);
            };
            Row(c, "Delete this task", "Nothing is deleted until you press Save.", remove, remove.Width);
            Place(p, c);
            Note(p, "Saved in " + Schedule.FilePath + " on this PC only.");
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
            Section(p, "Auto mode", "Auto, in the menu under the message box, lets the agent edit files, run commands and browse without asking, except before the steps chosen here. Ask makes it ask before commands, web access and changes outside the work folder.");
            c = NewCard(p);
            ownAllow = s.AutoOwnList;
            autoChoice = s.AutoLevel == "balanced" ? LevelBalanced : s.AutoLevel == "careful" ? LevelCareful : LevelCustom;
            lastLevel = FullAutoOn ? LevelFull : autoChoice;
            autoLevel = MakeCombo(AutoLevels, lastLevel);
            autoLevel.SetBadge(LevelBalanced, "Recommended");
            autoLevel.SetNote(LevelCustom, "the switches below");
            autoLevel.SetNote(LevelFull, "until Mingent closes");
            Row(c, "Auto asks before", "Risky steps: installing, wide deletes, system changes, passwords, payments and sending files or code out. Most steps: also opening programs and saving downloads. Nothing: the agent asks nothing, even when a web page tries to trick it, until Mingent closes.", autoLevel, autoLevel.PreferredWidth);
            guard = Switch(c, "Prompt-injection guard (recommended)", "After the agent reads anything from the web, a program's window or a file it didn't write, Auto asks again before commands that could change things or reach the internet, writing outside the work folder, sending a lot of data to an address, and everything below, even rows you switched off.", s.AiWebGuard);
            Place(p, c);

            Section(p, "What Auto asks about", "Auto asks first about the rows switched on. To set them, pick Your own choice above. Ask mode always asks.");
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

            Section(p, "Browser console", null);
            c = NewCard(p);
            consoleFree = Switch(c, "Let the agent run any code in the console", "Off: Mingent refuses console code that clicks, types, scrolls, submits or opens pages, or hides what it calls, so those steps go through the browser tools, where you see each one. On: the console runs any code the agent writes. Asking before code runs still follows Auto, Ask and Full auto.", s.AiConsoleFree);
            consoleFree.CheckedChanged += delegate { if (consoleFree.Checked && !reverting) BeginInvoke(new Action(delegate { ConfirmConsoleFree(); })); };
            Place(p, c);

            Section(p, "Sandbox", null);
            c = NewCard(p);
            sandbox = Switch(c, "Run the agent's commands in a sandbox (experimental)", "Commands can read files and use the internet, but change files only in the work folder (not its .git folder), and can't change other programs, settings or your sign-ins. A command runs outside the sandbox only when you allow it, or in Full auto. Mingent lets low-rights programs change files in the folders the agent works in, and that stays after you turn this off. Turn it off if a tool stops working." + (Sandbox.Unprotected != null ? " " + Sandbox.Unprotected + ", so with this on, commands ask first, even in Auto." : ""), s.AiSandbox);
            Place(p, c);

            Section(p, "Always on", "These limits apply in every mode, even in Full auto.");
            c = NewCard(p);
            c.Dividers = false;
            string[] rules = {
                "The agent's file tools never write into Windows, Program Files or Mingent's own data, not even through links. Commands are limited by Windows permissions instead.",
                "Sending one of your saved API keys to a website or over the internet asks you first, and Full auto refuses it.",
                "The agent controls only programs it started, and programs you opened only after you allow each one. It never controls mail, chat, password managers, money or remote-access programs.",
                "Web pages and documents reach the model marked as untrusted data, with a note not to follow them.",
                "Changes made with the agent's file tools can be undone with Undo under the reply, or Ctrl+Z in the notes tab. Changes made by commands can't.",
                "Commands run with Mingent's rights, so start Mingent normally, not as administrator. Closing Mingent stops everything it started: commands, the built-in engine, and models it loaded in LM Studio." };
            foreach (string r in rules) c.Add(new BulletRow(Th, "check", r));
            Place(p, c);
            Finish(p);
        }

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
                                              "Its file tools still never write into Windows, Program Files or Mingent's own data, and it never sends your API keys to a website. Full auto turns back into your Auto choice when Mingent closes.\n\nOnly use it for work you trust.";

        void ConfirmConsoleOff(SwitchRow row)
        {
            if (row.Checked || IsDisposed) return;
            string text = "Let Auto run the agent's code in the browser console without asking?\n\n" +
                          "Code in a web page's console can do anything you can do on that site while you are signed in, such as reading private details, changing settings or sending things for you. " +
                          (consoleFree.Checked ? "The agent's code can also click, type and open pages there" : "Mingent still refuses code that clicks, types, scrolls or opens pages") + (guard.Checked ? ", and the prompt-injection guard still asks once the agent has read web content." : ".");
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
                          "On a website, that code acts as you while you are signed in there. Whether Mingent asks before it runs follows Auto, Ask and Full auto.";
            if (Alert.Confirm(this, Th, text, Text, "Allow any code", true)) return;
            reverting = true;
            consoleFree.Checked = false;
            reverting = false;
        }

        void BuildPrivacy()
        {
            ScrollHost p = AddPage("Privacy", "lock");
            Section(p, "Offline mode", null);
            Card c = NewCard(p);
            offline = Switch(c, "Work offline", "No cloud models, web search, web pages or downloads, and the agent won't run commands that need the internet. Local models and everything on this PC keep working. It isn't a firewall: other programs can still go online.", s.Offline);
            Place(p, c);

            Section(p, "Logs", "Mingent sends nothing about you anywhere: no telemetry, no crash reports, and no update checks except when you click Check for updates or switch on newer llama.cpp releases in Models.");
            c = NewCard(p);
            PillButton show = new PillButton("Show...", Th, false);
            show.Click += delegate { using (ConnectionsDialog d = new ConnectionsDialog(Th)) d.ShowDialog(this); };
            Row(c, "Connections", "Every internet address Mingent connected to since it started, and why. The list is gone when Mingent closes.", show, show.Width);
            netLog = Switch(c, "Keep a connection log file", "Also writes each connection to connections.log in Mingent's data folder.", s.KeepNetLog);
            errorLog = Switch(c, "Keep an error log", "Writes what went wrong to error.log in Mingent's data folder, for a bug report.", s.KeepErrorLog);
            Place(p, c);

            Section(p, "Your data", "Mingent keeps everything it stores in one folder. The files the agent saves for you go to your own folders, not this one.");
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
                    Alert.Show(this, Th, ok ? "The built-in browser's data was wiped. You're signed out of every site in it."
                                            : "Most of the browser's data was wiped. A few files were still in use; Mingent wipes them the next time it starts.",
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
            Row(c, "Saved chats", "Rename, archive or delete a chat from its \"...\" menu in the sidebar. Deleting erases it for good.", del, del.Width);
            Row(c, "Browser data", "The built-in browser's sign-ins, history, cache and site data. Wiping signs you out of every site in it.", wipe, wipe.Width);
            Row(c, "Erase everything", "Overwrites and deletes your chats, memory, API keys, browser data, logs and notes backups, then closes Mingent and removes it from its folder. You choose whether the agent's saved files, the engine and the models go too.", erase, erase.Width);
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
                    Select(2);
                    Alert.Show(this, Th, "The Files folder can't be used:\n" + wsText + "\n\n" + why, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                Alert.Show(this, Th, kr.Text + ": " + wrong, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (offline.Checked && !s.Offline)
            {
                int n = ModelDownloads.Active().Count;
                if (n > 0 && !Alert.Confirm(this, Th, (n == 1 ? "A model is downloading. Offline mode pauses it." : n + " models are downloading. Offline mode pauses them.") +
                        "\n\nResume them in the model library after you turn offline mode off.", Text, "Turn on offline mode", false))
                {
                    Select(5);
                    return false;
                }
            }
            string pLm = Protect(lmToken.Box.Text.Trim()), pAnthropic = Protect(anthropicKey.Value), pOpenAi = Protect(openaiKey.Value), pGemini = Protect(geminiKey.Value),
                   pOpenRouter = Protect(openrouterKey.Value), pCustom = Protect(customKey.Box.Text.Trim());
            if (pLm == null || pAnthropic == null || pOpenAi == null || pGemini == null || pOpenRouter == null || pCustom == null)
            {
                Select(1);
                Alert.Show(this, Th, "Windows could not encrypt your API keys, so Mingent did not save the settings. Mingent never stores a key unencrypted.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            s.ThemeName = ThemeChoice;
            s.AccentName = AccentChoice;
            s.KeyLmStudio = pLm;
            s.LmContext = CtxValues[Math.Max(0, lmCtx.SelectedIndex)];
            s.LmUnloadOthers = lmUnload.Checked;
            s.OfferEngineUpdates = engineUpdates.Checked;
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
            s.CustomUrl = customUrl.Box.Text.Trim().TrimEnd('/');
            s.KeyCustom = pCustom;
            s.CustomModel = customModel.Box.Text.Trim();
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
                SetStatus(v.Length > 0 ? "" : removed != null ? "Removed when you save." : current.Length > 0 ? "Paste the new key. The saved one stays until you do." : "", 0);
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
                SetStatus("Paste the new key. The saved one stays until you do.", 0);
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
            int tw = TextWidth(width);
            return Math.Max(UI.S(64), Fonts.Height("Ag", Font, tw) + UI.S(2) + Fonts.Height("Ag", Fonts.Note, tw) * 2 + PadY * 2);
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
            int h = UI.S(32), y = (Height - h) / 2, right = Width - PadX;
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
                SetStatus(saved ? "Saved. Keys are not checked while offline mode is on." : "Not checked while offline mode is on.", 0);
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
                catch (Exception ex) { c = new KeyCheck(); c.Message = "Couldn't check the key: " + ex.Message; }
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
            TextRenderer.DrawText(g, Text, Font, new Rectangle(PadX, y, tw, h1), Enabled ? th.Fore : th.MenuDisabled, Fonts.Wrap);
            if (h2 > 0)
            {
                Color c = status.Length > 0 && tone == 1 ? th.Good : status.Length > 0 && tone == 2 ? th.Error : th.ChromeDim;
                TextRenderer.DrawText(g, line2, Fonts.Note, new Rectangle(PadX, y + h1 + UI.S(2), tw, h2), c, Fonts.Wrap | TextFormatFlags.EndEllipsis);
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
