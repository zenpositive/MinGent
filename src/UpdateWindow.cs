using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace MinGent
{
    sealed class UpdateJob
    {
        public static UpdateJob OfApp { get; private set; }
        public static UpdateJob OfEngine { get; private set; }
        public static event Action Changed;

        public readonly EngineRelease Release;
        public readonly UpdateOffer Offer;
        readonly Func<Action<string, double>, CancelToken, string> work;
        readonly CancelToken ct = new CancelToken();
        readonly object gate = new object();
        Thread thread;
        string step = "Downloading", error;
        double goal, building = -1;
        int told;
        bool over;

        UpdateJob(EngineRelease r, UpdateOffer o, Func<Action<string, double>, CancelToken, string> how)
        {
            Release = r;
            Offer = o;
            work = how;
        }

        public static UpdateJob Start(EngineRelease r)
        {
            return OfEngine = Begin(new UpdateJob(r, null, delegate(Action<string, double> say, CancelToken c)
            {
                return Engine.Instance.Install(r, delegate(string what, long done, long total)
                {
                    if (what.StartsWith("Downloading", StringComparison.Ordinal)) say("Downloading", total > 0 ? 0.92 * Math.Min(1, done / (double)total) : 0);
                    else say(what.StartsWith("Unpacking", StringComparison.Ordinal) ? "Unpacking" : what, 0.94);
                }, c);
            }));
        }

        public static UpdateJob Start(UpdateOffer o)
        {
            return OfApp = Begin(new UpdateJob(null, o, delegate(Action<string, double> say, CancelToken c)
            {
                return Updater.Prepare(o, delegate(string what, double part) { say(what, part >= 0 ? 0.4 * Math.Min(1, part) : what == Updater.Building ? -1 : what == Updater.Testing ? 0.95 : 0.45); }, c);
            }));
        }

        static UpdateJob Begin(UpdateJob j)
        {
            j.thread = new Thread(j.Go);
            j.thread.IsBackground = true;
            j.thread.Name = "Mingent update";
            j.thread.Start();
            Fire();
            return j;
        }

        public bool Over { get { lock (gate) return over; } }
        public bool Stopped { get { return ct.IsCancelled; } }
        public string Error { get { lock (gate) return error; } }
        public string Step { get { lock (gate) return step; } }
        public bool Ready { get { lock (gate) return over && error == null && !ct.IsCancelled; } }
        public double Goal { get { lock (gate) return over && error == null ? 1 : building < 0 ? goal : Math.Max(goal, 0.45 + 0.45 * (1 - Math.Exp(-(Motion.Now - building) / 9000))); } }
        public int Percent { get { return (int)(100 * Goal); } }

        void Go()
        {
            string err;
            try { err = work(Say, ct); }
            catch (Exception ex) { err = ex.Message; }
            lock (gate)
            {
                over = true;
                building = -1;
                error = ct.IsCancelled || err == "Cancelled." ? null : err;
                if (err != null && error == null) ct.Cancel();
            }
            if (Stopped || Release != null && error == null) Drop(this);
            Fire();
        }

        void Say(string what, double part)
        {
            bool tell;
            lock (gate)
            {
                tell = step != what;
                step = what;
                if (part < 0) { if (building < 0) building = Motion.Now; }
                else { building = -1; goal = Math.Max(goal, part); }
                int now = (int)(100 * goal);
                if (now != told) { told = now; tell = true; }
            }
            if (tell) Fire();
        }

        static void Fire() { Action c = Changed; if (c != null) try { c(); } catch (Exception) { } }

        public void Cancel() { ct.Cancel(); }

        public static void Drop(UpdateJob j)
        {
            if (OfApp == j) OfApp = null;
            if (OfEngine == j) OfEngine = null;
            Fire();
        }

        public static void Quit()
        {
            foreach (UpdateJob j in new[] { OfApp, OfEngine })
            {
                if (j == null || j.Over) continue;
                j.Cancel();
                j.thread.Join(1500);
            }
        }
    }

    static class UpdateFlow
    {
        public static bool Engine(IWin32Window owner, Theme th, EngineRelease r)
        {
            using (UpdateWindow w = new UpdateWindow(th, r)) { w.ShowDialog(owner); return w.Installed != null; }
        }

        public static void Run(IWin32Window owner, Theme th, Action<string> ready)
        {
            string version;
            using (UpdateWindow w = new UpdateWindow(th)) { w.ShowDialog(owner); version = w.Installed; }
            if (version != null && ready != null) ready(version);
        }
    }

    sealed class UpdateWindow : ThemedForm
    {
        enum Page { Look, News, Work, Ready, Text }

        Page page = Page.Look;
        bool sad;
        string title = "Looking for a new version", text = "", step = "", lead = "", link, linkText = "";
        int drop;
        readonly List<string> news = new List<string>();
        readonly List<Button> buttons = new List<Button>();
        readonly CancelToken ct = new CancelToken();
        readonly Random dice = new Random();
        UpdateOffer offer;
        double shown, goal, last, born, blink = 1800, joy = -1, stepped;
        bool linkHot, over;
        Motion clock;
        public string Installed;

        readonly EngineRelease engine;
        UpdateJob job;
        bool stopping;

        public UpdateWindow(Theme t) : this(t, null) { }

        public UpdateWindow(Theme t, EngineRelease release) : base(t, "Update", 440, release == null ? 480 : 400)
        {
            job = release == null ? UpdateJob.OfApp : UpdateJob.OfEngine;
            engine = job != null ? job.Release : release;
            offer = job != null ? job.Offer : null;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AddClose();
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            if (job != null) Rejoin(); else if (engine != null) Offer();
            Shown += delegate { born = last = Motion.Now; if (engine != null && job == null) joy = born; Beat(); if (engine == null && job == null) Look(); };
        }

        string Working { get { return engine != null ? "Updating the engine" : "Updating Mingent"; } }

        void Rejoin()
        {
            page = Page.Work;
            title = Working;
            step = job.Step;
            shown = goal = job.Goal;
            Add("Cancel", false, Stop);
            drop = Lower(page, "");
            Place();
            AccessibleDescription = title;
        }

        void Stop()
        {
            if (stopping) return;
            stopping = true;
            job.Cancel();
            step = "Stopping";
            stepped = Motion.Now;
            foreach (Button b in buttons) b.Enabled = false;
        }

        readonly System.Windows.Forms.Timer slow = new System.Windows.Forms.Timer();

        void Beat()
        {
            if (!Motion.Allowed(this))
            {
                slow.Interval = 100;
                slow.Tick += delegate { Step(); };
                slow.Start();
                return;
            }
            clock = Motion.Run(this, 60000, Curve.Flat, delegate { Step(); }, delegate { if (!IsDisposed && Visible) Beat(); });
        }

        void Step()
        {
            double now = Motion.Now, dt = Math.Min(100, now - last);
            last = now;
            if (page == Page.Work && job != null && !over)
            {
                goal = Math.Max(goal, job.Goal);
                string at = job.Step;
                if (!stopping && step != at) { step = at; stepped = now; }
                if (job.Over) { Done(job.Error); if (IsDisposed || !Visible) return; }
            }
            shown += (goal - shown) * (1 - Math.Exp(-dt / 220));
            if (now - born > blink + 130) blink = now - born + 2400 + dice.Next(3600);
            Rectangle r = Rectangle.Inflate(Robot, UI.S(4), UI.S(14));
            Invalidate(r);
            if (page == Page.Look || page == Page.Work) Invalidate(new Rectangle(0, Below, ClientSize.Width, UI.S(80)));
        }

        Rectangle Robot { get { int s = 32 * Math.Max(1, (int)Math.Round(3 * UI.Scale)); return new Rectangle((ClientSize.Width - s) / 2, UI.S(44) + drop, s, s); } }
        int TitleTop { get { return UI.S(160) + drop; } }
        int Below { get { return TitleTop + UI.S(48); } }
        int Side { get { return UI.S(44); } }

        int Lower(Page to, string words)
        {
            if (to == Page.Look || to == Page.News) return 0;
            int h = to == Page.Work ? UI.S(52) : words.Length > 0 ? Fonts.Height(words, Font, ClientSize.Width - 2 * Side) : 0;
            int room = ClientSize.Height - (to == Page.Ready ? UI.S(44) : UI.S(28) + UI.S(36) + UI.S(24)) - UI.S(208) - h;
            return Math.Max(0, Math.Min(UI.S(56), room / 2));
        }

        void Turn(Page to, string words, Action change)
        {
            if (IsDisposed) return;
            int low = Lower(to, words), top = low == drop ? Robot.Bottom + UI.S(8) : 0;
            if (top == 0 && joy >= 0) joy = Motion.Now + 300;
            Action all = delegate
            {
                foreach (Button b in buttons) { Controls.Remove(b); b.Dispose(); }
                buttons.Clear();
                news.Clear();
                text = lead = "";
                link = null;
                page = to;
                drop = low;
                change();
                Place();
                Invalidate(true);
                AccessibleDescription = (title + "\n" + lead + "\n" + string.Join("\n", news.ToArray()) + "\n" + text).Trim();
            };
            PageTurn.Go(this, new Rectangle(0, top, ClientSize.Width, ClientSize.Height - top), top == 0 ? Shut : null, 1, all);
        }

        Button Add(string name, bool primary, Action act)
        {
            Button b = Dialogs.MakeButton(name, Th, primary);
            b.Height = UI.S(36);
            b.Width = Math.Max(UI.S(112), b.Width);
            b.Click += delegate { act(); };
            buttons.Add(b);
            Controls.Add(b);
            if (primary) { AcceptButton = b; if (Visible) b.Focus(); }
            return b;
        }

        void Place()
        {
            int w = 0;
            foreach (Button b in buttons) w += b.Width;
            w += UI.S(10) * Math.Max(0, buttons.Count - 1);
            int x = (ClientSize.Width - w) / 2, y = ClientSize.Height - UI.S(28) - UI.S(36);
            foreach (Button b in buttons) { b.Location = new Point(x, y); x += b.Width + UI.S(10); }
        }

        void Later(ThreadStart work) { Thread t = new Thread(work); t.IsBackground = true; t.Name = "Mingent update"; t.Start(); }

        void Back(Action a) { try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch { } }

        void Look()
        {
            Later(delegate
            {
                string err;
                UpdateOffer found = null;
                double from = Motion.Now;
                try { err = Updater.Check(ct, out found); }
                catch (Exception ex) { err = ex.Message; }
                int left = 700 - (int)(Motion.Now - from);
                if (left > 0) Thread.Sleep(left);
                Back(delegate { if (!ct.IsCancelled) Answer(err, found); });
            });
        }

        void Answer(string err, UpdateOffer found)
        {
            offer = found;
            if (err != null)
            {
                Turn(Page.Text, err, delegate
                {
                    title = "Couldn\u2019t check for updates";
                    text = err;
                    Add("Close", false, Close);
                    Add("Try again", true, delegate { Turn(Page.Look, "", delegate { title = "Looking for a new version"; }); Look(); });
                });
                return;
            }
            if (found == null)
            {
                joy = Motion.Now;
                UpdateOffer mine = Updater.Mine;
                string name = "Mingent " + ReleaseVersion.Display(Updater.Current);
                if (mine == null || mine.News.Count == 0) { Say("You have the newest version", name, null); return; }
                Turn(Page.News, "", delegate
                {
                    title = "You have the newest version";
                    lead = "New in " + name;
                    news.AddRange(mine.News);
                    link = mine.Page;
                    linkText = "All changes";
                    Add("OK", true, Close);
                });
                return;
            }
            if (found.Problem != null) { Say("Don\u2019t install the new release", "There is a newer release on GitHub, but it isn\u2019t clear that it comes from the developer: " + found.Problem + ". If that was a mistake, a fixed release will show up here.", null); return; }
            if (found.Blocked != null) { Say("Mingent " + found.Version + " can\u2019t install itself here", Sentence(found.Blocked) + ".", "Open the release page"); return; }
            joy = Motion.Now;
            Turn(Page.News, "", delegate
            {
                title = "Mingent " + ReleaseVersion.Display(found.Version) + " is here";
                news.AddRange(found.News);
                if (news.Count == 0) text = "Your chats, notes and settings stay as they are.";
                link = found.Page;
                linkText = "All changes";
                Add("Later", false, Close);
                Add("Update now", true, Install);
            });
        }

        void Offer()
        {
            page = Page.News;
            title = engine.Daily ? "A newer engine is here" : "llama.cpp " + engine.Version + " is here";
            text = (engine.Daily ? "llama.cpp " + engine.Version + ", " + ModelCatalog.Size(engine.Bytes) + ". It\u2019s a daily build: your model needs something the last release doesn\u2019t have yet." : "The new engine for the models on this PC, " + ModelCatalog.Size(engine.Bytes) + ".") + (MinGent.Engine.Held() ? " It waits until the answer it is writing is finished." : "") + "\n\nIf it runs worse, you can go back in Models.";
            link = "https://github.com/ggml-org/llama.cpp/releases/tag/" + (engine.Daily ? "" : "v") + engine.Version;
            linkText = "All changes";
            Add("Later", false, Close);
            Add("Update now", true, Install);
            Place();
            AccessibleDescription = title + "\n" + text;
        }

        static string Sentence(string s) { return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s; }

        void Say(string head, string body, string open)
        {
            Turn(Page.Text, body, delegate
            {
                title = head;
                text = body;
                sad = !head.StartsWith("You have", StringComparison.Ordinal);
                if (open != null) Add(open, false, delegate { OpenPage(offer.Page); });
                Add(open == null ? "OK" : "Close", true, Close);
            });
        }

        void Install()
        {
            job = engine != null ? UpdateJob.Start(engine) : UpdateJob.Start(offer);
            Turn(Page.Work, "", delegate
            {
                title = Working;
                step = job.Step;
                shown = goal = 0;
                Add("Cancel", false, Stop);
            });
        }

        void Done(string err)
        {
            over = true;
            if (job.Stopped) { Close(); return; }
            if (err != null) { Say("The update didn\u2019t work", err + (engine != null ? "\n\nThe engine you had still works." : "\n\nYour Mingent is unchanged."), null); return; }
            goal = 1;
            joy = Motion.Now;
            string soon = engine != null ? "Your next message uses the new engine." : "Mingent opens again in a moment.";
            Turn(Page.Ready, soon, delegate
            {
                title = "Done";
                text = soon;
            });
            Motion.Run(this, engine != null ? 1900 : 1500, Curve.Flat, delegate { }, delegate { Installed = engine != null ? engine.Version : offer.Version; Close(); });
        }

        static void OpenPage(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            ct.Cancel();
            if (stopping && !job.Over) e.Cancel = true;
            else if (job != null && job.Error != null) UpdateJob.Drop(job);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { slow.Dispose(); if (clock != null) clock.Stop(); }
            base.Dispose(disposing);
        }

        const TextFormatFlags Middle = TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix;

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            double now = Motion.Now, age = now - born;
            Rectangle r = Robot;
            Pose face = page == Page.Look ? new Pose(Mood.Open, (int)Math.Round(2 * Math.Sin(age / 520))) : page == Page.Work ? new Pose(Mood.Focused, new[] { 0, 1, 0, -1 }[(int)(age / 700) % 4]) : new Pose(page == Page.News ? Mood.Curious : page == Page.Ready ? Mood.Cool : sad ? Mood.Sorry : Mood.Smug);
            face.Shut = age > blink;
            if (joy >= 0 && now - joy < 1100)
            {
                double k = Math.Min(1, (now - joy) / 420);
                r.Y -= (int)Math.Round(UI.S(9) * Math.Sin(Math.PI * k));
                face = new Pose(Mood.Happy);
            }
            Cat.Draw(g, r, Th, face);
            int w = ClientSize.Width;
            TextRenderer.DrawText(g, title, Fonts.Title, new Rectangle(UI.S(20), TitleTop, w - UI.S(40), Fonts.Title.Height + UI.S(4)), Th.Fore, Middle | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            int y = Below;
            if (page == Page.Look) Dots(g, new Point(w / 2, y + UI.S(14)), age);
            if (page == Page.Work)
            {
                Rectangle bar = new Rectangle(UI.S(90), y + UI.S(8), w - UI.S(180), UI.S(6));
                Glyphs.FillRoundF(g, Th.Track, bar, bar.Height / 2f);
                float full = (float)Math.Max(bar.Height, bar.Width * shown);
                Glyphs.FillRoundF(g, Th.Accent, new RectangleF(bar.X, bar.Y, full, bar.Height), bar.Height / 2f);
                double fresh = Math.Min(1, (now - stepped) / 240);
                TextRenderer.DrawText(g, step, Font, new Rectangle(0, bar.Bottom + UI.S(14) + (int)Math.Round(UI.S(5) * (1 - Curve.Out(fresh))), w, Font.Height + UI.S(4)), Theme.Blend(BackColor, Th.ChromeDim, fresh), Middle | TextFormatFlags.SingleLine);
            }
            if (lead.Length > 0)
            {
                TextRenderer.DrawText(g, lead, Font, new Rectangle(Side, y - UI.S(6), w - 2 * Side, Font.Height + UI.S(4)), Th.ChromeDim, Middle | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                y += UI.S(30);
            }
            if (news.Count > 0)
            {
                int room = w - 2 * Side - UI.S(20), wide = 0;
                foreach (string s in news) wide = Math.Max(wide, Fonts.Measure(s, Font, room).Width);
                int x = (w - wide - UI.S(20)) / 2, end = LinkAt.Top - UI.S(6);
                foreach (string s in news)
                {
                    int h = Fonts.Height(s, Font, room), d = UI.S(5);
                    if (y + h > end) break;
                    Glyphs.Dot(g, new Rectangle(x, y + (Font.Height - d) / 2, d, d), Th.Accent, d);
                    Fonts.Draw(g, s, Font, new Rectangle(x + UI.S(20), y, room, h + 2), Th.Fore);
                    y += h + UI.S(9);
                }
            }
            if (text.Length > 0) Fonts.Draw(g, text, Font, Fonts.Even(text, Font, new Rectangle(Side, y, w - 2 * Side, ClientSize.Height - y - UI.S(80))), Th.ChromeDim, Fonts.Mid);
            if (link != null) TextRenderer.DrawText(g, linkText, Font, LinkAt, linkHot ? Th.Fore : Th.ChromeDim, Middle | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        Rectangle LinkAt { get { int w = Fonts.Width(linkText, Font) + UI.S(16); return new Rectangle((ClientSize.Width - w) / 2, ClientSize.Height - UI.S(28) - UI.S(36) - UI.S(36), w, UI.S(28)); } }

        void Dots(Graphics g, Point at, double age)
        {
            int d = UI.S(6), gap = UI.S(14);
            for (int i = 0; i < 3; i++)
            {
                double k = 0.5 + 0.5 * Math.Sin(age / 190 - i * 0.9);
                Glyphs.Dot(g, new Rectangle(at.X + (i - 1) * gap - d / 2, at.Y - d / 2, d, d), Theme.Blend(Theme.Blend(BackColor, Th.Fore, 0.18), Th.Accent, k), d);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hot = link != null && LinkAt.Contains(e.Location);
            if (hot == linkHot) return;
            linkHot = hot;
            Cursor = hot ? Cursors.Hand : Cursors.Default;
            Invalidate(LinkAt);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && link != null && LinkAt.Contains(e.Location)) OpenPage(link);
        }

        protected override int DragH { get { return UI.S(40); } }

        static string Brief(string t)
        {
            Match m = Regex.Match(t, "[.;](?=\\s)");
            if (m.Success) t = t.Substring(0, m.Index);
            t = t.TrimEnd('.');
            if (t.Length <= 52) return t;
            m = Regex.Match(t, "^[^:]{20,}?(?=, | \\(|: | so that | which | because )");
            if (m.Success && m.Length <= 90) return m.Value;
            if (t.Length <= 90) return t;
            int sp = t.LastIndexOf(' ', 86);
            return Regex.Replace(t.Substring(0, sp > 40 ? sp : 86), "([, ]+(and|or|with|the|a|of|in|to|for))*[, ]*$", "") + "\u2026";
        }

        public static List<string> Highlights(string body)
        {
            List<string> l = new List<string>();
            foreach (string raw in (body ?? "").Replace("\r", "").Split('\n'))
            {
                string t = raw.Trim();
                if (!t.StartsWith("- ", StringComparison.Ordinal) && !t.StartsWith("* ", StringComparison.Ordinal)) continue;
                t = Regex.Replace(t.Substring(2).Trim(), "\\[([^\\]]*)\\]\\([^)]*\\)", "$1").Replace("**", "").Replace("`", "");
                t = Brief(t);
                if (t.Length > 0) l.Add(t);
                if (l.Count == 4) break;
            }
            return l;
        }
    }
}
