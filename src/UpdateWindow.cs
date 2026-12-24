using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace MinGent
{
    static class UpdateFlow
    {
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
        string title = "Looking for a new version", text = "", step = "", link, linkText = "";
        readonly List<string> news = new List<string>();
        readonly List<Button> buttons = new List<Button>();
        readonly CancelToken ct = new CancelToken();
        readonly Random dice = new Random();
        UpdateOffer offer;
        double shown, goal, last, born, blink = 1800, joy = -1, building = -1, stepped;
        bool linkHot, over;
        Motion clock;
        public string Installed;

        public UpdateWindow(Theme t) : base(t, "Update", 440, 440)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AddClose();
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Shown += delegate { born = last = Motion.Now; Beat(); Look(); };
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
            if (building >= 0) goal = Math.Max(goal, 0.45 + 0.45 * (1 - Math.Exp(-(now - building) / 9000)));
            shown += (goal - shown) * (1 - Math.Exp(-dt / 220));
            if (now - born > blink + 130) blink = now - born + 2400 + dice.Next(3600);
            Rectangle r = Rectangle.Inflate(Robot, UI.S(4), UI.S(14));
            Invalidate(r);
            if (page == Page.Look || page == Page.Work) Invalidate(new Rectangle(0, Below, ClientSize.Width, UI.S(80)));
        }

        Rectangle Robot { get { int s = 32 * Math.Max(1, (int)Math.Round(3 * UI.Scale)); return new Rectangle((ClientSize.Width - s) / 2, UI.S(44), s, s); } }
        int TitleTop { get { return UI.S(160); } }
        int Below { get { return TitleTop + UI.S(48); } }
        int Side { get { return UI.S(44); } }

        void Turn(Action change)
        {
            if (IsDisposed) return;
            int top = Robot.Bottom + UI.S(8);
            Action all = delegate
            {
                foreach (Button b in buttons) { Controls.Remove(b); b.Dispose(); }
                buttons.Clear();
                news.Clear();
                text = "";
                link = null;
                change();
                Place();
                Invalidate(true);
                AccessibleDescription = (title + "\n" + string.Join("\n", news.ToArray()) + "\n" + text).Trim();
            };
            PageTurn.Go(this, new Rectangle(0, top, ClientSize.Width, ClientSize.Height - top), null, 1, all);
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
            if (err != null) { Say("Couldn\u2019t check for updates", err, null); return; }
            if (found == null) { joy = Motion.Now; Say("You have the newest version", "Mingent " + ReleaseVersion.Display(Updater.Current), null); return; }
            if (found.Problem != null) { Say("Don\u2019t install the new release", "There is a newer release on GitHub, but it isn\u2019t clear that it comes from the developer: " + found.Problem + ". If that was a mistake, a fixed release will show up here.", null); return; }
            if (found.Blocked != null) { Say("Mingent " + found.Version + " can\u2019t install itself here", Sentence(found.Blocked) + ".", "Open the release page"); return; }
            joy = Motion.Now;
            Turn(delegate
            {
                page = Page.News;
                title = "Mingent " + ReleaseVersion.Display(found.Version) + " is here";
                news.AddRange(found.News);
                if (news.Count == 0) text = "Your chats, notes and settings stay as they are.";
                link = found.Page;
                linkText = "All changes";
                Add("Later", false, Close);
                Add("Update now", true, Install);
            });
        }

        static string Sentence(string s) { return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s; }

        void Say(string head, string body, string open)
        {
            Turn(delegate
            {
                page = Page.Text;
                title = head;
                text = body;
                if (open != null) Add(open, false, delegate { OpenPage(offer.Page); });
                Add(open == null ? "OK" : "Close", true, Close);
            });
        }

        void Install()
        {
            Turn(delegate
            {
                page = Page.Work;
                title = "Updating Mingent";
                step = "Downloading";
                shown = goal = 0;
                Add("Cancel", false, Close);
            });
            Later(delegate
            {
                string err;
                try { err = Updater.Prepare(offer, Now, ct); }
                catch (Exception ex) { err = ex.Message; }
                Back(delegate { Done(err); });
            });
        }

        void Now(string what, double part)
        {
            Back(delegate
            {
                if (step != what) { step = what; stepped = Motion.Now; }
                if (part >= 0) goal = Math.Max(goal, 0.4 * Math.Min(1, part));
                else if (what == Updater.Building) { if (building < 0) building = Motion.Now; }
                else { building = -1; goal = Math.Max(goal, what == Updater.Testing ? 0.95 : 0.45); }
            });
        }

        void Done(string err)
        {
            over = true;
            building = -1;
            if (ct.IsCancelled || err == "Cancelled.") { Close(); return; }
            if (err != null) { Say("The update didn\u2019t work", err + "\n\nYour Mingent is unchanged.", null); return; }
            goal = 1;
            joy = Motion.Now;
            Turn(delegate
            {
                page = Page.Ready;
                title = "Done";
                text = "Mingent opens again in a moment.";
            });
            Motion.Run(this, 1500, Curve.Flat, delegate { }, delegate { Installed = offer.Version; Close(); });
        }

        static void OpenPage(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            ct.Cancel();
            if (page != Page.Work || over) return;
            e.Cancel = true;
            step = "Stopping";
            foreach (Button b in buttons) b.Enabled = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { slow.Dispose(); if (clock != null) clock.Stop(); }
            base.Dispose(disposing);
        }

        const TextFormatFlags Middle = TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix, Wrapped = Middle | TextFormatFlags.WordBreak;

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            double now = Motion.Now, age = now - born;
            Rectangle r = Robot;
            int eyes = age > blink ? 1 : 0, dx = 0;
            if (page == Page.Look) dx = (int)Math.Round(2 * Math.Sin(age / 520));
            if (joy >= 0 && now - joy < 1100)
            {
                double k = Math.Min(1, (now - joy) / 420);
                r.Y -= (int)Math.Round(UI.S(9) * Math.Sin(Math.PI * k));
                eyes = 2;
                dx = 0;
            }
            Glyphs.Bot(g, r, Th, dx, 0, eyes, 0, page == Page.Work && (int)(age / 620) % 2 == 0);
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
            if (news.Count > 0)
            {
                int room = w - 2 * Side - UI.S(20), wide = 0;
                foreach (string s in news) wide = Math.Max(wide, TextRenderer.MeasureText(s, Font, new Size(room, 1000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width);
                int x = (w - wide - UI.S(20)) / 2;
                foreach (string s in news)
                {
                    int h = Fonts.Height(s, Font, room), d = UI.S(5);
                    Glyphs.Dot(g, new Rectangle(x, y + (Font.Height - d) / 2, d, d), Th.Accent, d);
                    TextRenderer.DrawText(g, s, Font, new Rectangle(x + UI.S(20), y, room, h + 2), Th.Fore, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    y += h + UI.S(9);
                }
            }
            if (text.Length > 0) TextRenderer.DrawText(g, text, Font, new Rectangle(Side, y, w - 2 * Side, ClientSize.Height - y - UI.S(80)), Th.ChromeDim, Wrapped | TextFormatFlags.EndEllipsis);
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

        public static List<string> Highlights(string body)
        {
            List<string> l = new List<string>();
            foreach (string raw in (body ?? "").Replace("\r", "").Split('\n'))
            {
                string t = raw.Trim();
                if (!t.StartsWith("- ", StringComparison.Ordinal) && !t.StartsWith("* ", StringComparison.Ordinal)) continue;
                t = Regex.Replace(t.Substring(2).Trim(), "\\[([^\\]]*)\\]\\([^)]*\\)", "$1").Replace("**", "").Replace("`", "");
                int end = t.IndexOf(". ", StringComparison.Ordinal);
                if (end > 0) t = t.Substring(0, end);
                t = t.TrimEnd('.');
                if (t.Length > 90) { int sp = t.LastIndexOf(' ', 86); t = t.Substring(0, sp > 40 ? sp : 86).TrimEnd(',', ' ') + "\u2026"; }
                if (t.Length > 0) l.Add(t);
                if (l.Count == 4) break;
            }
            return l;
        }
    }
}
