using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace MinGent
{
    partial class ChatView
    {
        public static bool BigCards = true;

        int LineRow { get { return Math.Max(UI.S(40), fonts.StatusH + UI.S(14)); } }
        int StepRow { get { return Math.Max(UI.S(34), fonts.StepH + UI.S(14)); } }
        int Seat { get { return UI.S(46); } }
        int TextIn { get { return UI.S(28); } }
        int IndentOf(ChatItem it) { return (it.Group != null ? Seat : 0) + (it.Under != null ? TextIn : 0); }
        int CardPad { get { return UI.S(18); } }
        int OptionGap { get { return UI.S(8); } }
        int OptionRow { get { return Math.Max(UI.S(44), fonts.Body.Height + UI.S(22)); } }
        int OptionIn { get { return UI.S(38); } }
        int ButtonH { get { return Math.Max(UI.S(36), fonts.Body.Height + UI.S(14)); } }

        Color CardBack { get { return th.HighContrast ? th.Back : th.Dark ? Color.FromArgb(0x29, 0x29, 0x29) : Color.FromArgb(0xF7, 0xF7, 0xF7); } }
        Color RowBack(bool hot) { return RowBack(hot ? 1 : 0); }
        Color RowBack(double heat) { return th.HighContrast ? (heat > 0.5 ? th.ButtonHover : th.Back) : th.Dark ? Theme.Blend(Color.FromArgb(0x36, 0x36, 0x36), Color.FromArgb(0x3E, 0x3E, 0x3E), heat) : Theme.Blend(Color.White, Color.FromArgb(0xEE, 0xEE, 0xEE), heat); }

        const int CopyBase = 1000000;
        readonly Dictionary<string, Tween> heats = new Dictionary<string, Tween>();
        string heatAt;

        void Warm()
        {
            string key = hoverAction >= 0 ? "-1:" + hoverAction : hoverItem < 0 || hoverItem >= Items.Count ? null : hoverButton >= 0 ? hoverItem + ":" + hoverButton : hoverCopy >= 0 ? hoverItem + ":" + (CopyBase + hoverCopy) : null;
            if (key == heatAt) return;
            string was = heatAt;
            heatAt = key;
            if (was != null) Heat(was).To(0, 120, true, Curve.Ease);
            if (key != null) Heat(key).To(1, 120, true, Curve.Ease);
            if (heats.Count > 24) foreach (string k in new List<string>(heats.Keys)) if (k != key && !heats[k].Moving) { heats[k].Dispose(); heats.Remove(k); }
        }

        Tween Heat(string key)
        {
            Tween t;
            if (heats.TryGetValue(key, out t)) return t;
            return heats[key] = new Tween(this, 0, delegate { Touch(key); });
        }

        float HeatOf(int idx, int button) { Tween t; return heats.Count > 0 && heats.TryGetValue(idx + ":" + button, out t) ? t.Value : 0; }

        Glows push;

        float Down(int idx, int button) { return push == null ? 0 : push[idx + ":" + button]; }

        void Hold(Hit h, bool on)
        {
            if (push == null) push = Glows.Press(this, Touch);
            push.To(!on ? null : h.Act >= 0 ? "-1:" + h.Act : h.Item < 0 ? null : h.Button >= 0 ? h.Item + ":" + h.Button : h.Copy >= 0 ? h.Item + ":" + (CopyBase + h.Copy) : null);
        }

        void Touch(string key)
        {
            int item = int.Parse(key.Substring(0, key.IndexOf(':')), CultureInfo.InvariantCulture);
            if (item < 0) Invalidate();
            else if (item < Items.Count) InvalidateItem(Items[item]);
        }

        static readonly int[] Lines = { -2, -1, 0, 1, 2, 2, -2 }, Sideways = { 0, 1, 0, -1 };
        int waitedFrom, turnedAt;
        ChatItem turned;

        void PaintFace(Graphics g, ChatItem it, Rectangle r)
        {
            int now = Environment.TickCount;
            if (it.Running) { Cat.Draw(g, r, th, Acting(it)); faceRect = r; return; }
            Mood rest = Resting(it);
            if (it.JoyTill == 0 || unchecked(it.JoyTill - now) <= 0) { Cat.Draw(g, r, th, rest); return; }
            if (rest != Mood.Cool) { Cat.Draw(g, r, th, Mood.Happy); return; }
            int fell = unchecked(now - (it.JoyTill - Joy));
            Cat.Draw(g, r, th, new Pose(Mood.Cool) { Drop = Math.Max(0, 18 - 2 * (fell / 90)) });
        }

        const int Joy = 2600;

        Mood Resting(ChatItem it)
        {
            if (it.Part && !it.Stopped) return Mood.Smug;
            if (it.Rest >= 0) return (Mood)it.Rest;
            string text = null;
            bool failed = false;
            for (int i = Items.IndexOf(it) + 1; i > 0 && i < Items.Count && Items[i].Kind != ChatKind.User; i++)
            {
                if (Items[i].Kind == ChatKind.Error) failed = true;
                if (Items[i].Kind == ChatKind.Assistant && Items[i].Under == null) text = Items[i].Text;
            }
            Mood m = failed ? Mood.Sorry : it.Stopped ? Mood.Bored : it.Seconds >= Moods.Long ? Mood.Cool : Moods.Said(text);
            it.Rest = (int)m;
            return m;
        }

        Pose Acting(ChatItem it)
        {
            int now = Environment.TickCount & int.MaxValue;
            string step;
            bool shut = Blink;
            if (FaceMood(it, out step) == Waits)
            {
                if (waitedFrom == 0) waitedFrom = now;
                int secs = moving ? (now - waitedFrom) / 1000 : 0;
                if (secs >= 180) return new Pose(Mood.Asleep) { Beat = now / 700 % 4 };
                return secs >= 50 ? new Pose(Mood.Bored, now / 1400 % 5 == 0 ? 2 : 0) { Shut = shut } : new Pose(Mood.Waiting, moving && now / 1700 % 4 == 3 ? -1 : 0) { Shut = shut };
            }
            waitedFrom = 0;
            ChatItem last = it.Members == null ? null : it.Members.FindLast(delegate(ChatItem m) { return m.Kind == ChatKind.Tool && m.Status != 0; });
            if (last != turned) { turned = last; turnedAt = now; }
            if (last != null && last.Status == 2 && now - turnedAt < 2200) return new Pose(Mood.Sorry) { Shut = shut };
            ChatItem doing = Current(it);
            string icon = doing == null ? "" : doing.Icon;
            if (!moving) return new Pose(icon.Length > 0 ? Mood.Focused : Mood.Open);
            switch (icon)
            {
                case "":
                    int t = now / 900 % 9;
                    return t == 4 || t == 5 ? new Pose(Mood.Tongue, 1) { Shut = shut } : new Pose(Mood.Open, t < 4 ? -Math.Min(2, t) : 8 - t > 2 ? 2 : 8 - t) { Shut = shut };
                case "file": case "folder": case "pdf": case "notes": case "bookmark": case "office":
                    return new Pose(Mood.Reading, Lines[now / 260 % Lines.Length]) { Shut = shut };
                case "search": case "globe": case "cursor": case "app": case "image": case "console":
                    int s = now / 700 % 6;
                    return s < 3 ? new Pose(Mood.Curious) { Shut = shut } : new Pose(Mood.Open, s == 3 ? -2 : s == 4 ? 0 : 2) { Shut = shut };
                default:
                    return new Pose(Mood.Focused, Sideways[now / 650 % 4]) { Shut = shut };
            }
        }

        string LineText(ChatItem it)
        {
            if (it.Label.Length > 0) return it.Label;
            if (!it.Running)
            {
                string t = it.Part && !it.Stopped ? Phrases.Get(Lang, Phrases.WorkedFor, Secs(Math.Max(1, it.Seconds))) : Phrases.Get(Lang, it.Stopped ? Phrases.Stopped : Phrases.Finished);
                return char.ToUpper(t[0]) + t.Substring(1);
            }
            string step;
            FaceMood(it, out step);
            return step;
        }

        string LineTime(ChatItem it)
        {
            double s = it.Seconds + (it.Running ? (DateTime.UtcNow - it.Started).TotalSeconds : 0);
            return s >= 1 && !(it.Part && !it.Running && !it.Stopped) ? Secs(s) : "";
        }

        List<string> Marks(ChatItem a)
        {
            List<string> l = new List<string>();
            if (a.Members == null) return l;
            foreach (ChatItem m in a.Members)
            {
                if (m.Kind != ChatKind.Tool || m.Status == 0) continue;
                string icon = DrawnIcon(m.Icon);
                if (icon != "dot" && icon != "checklist" && (l.Count == 0 || l[l.Count - 1] != icon)) l.Add(icon);
            }
            return l;
        }

        int MarkStep { get { return UI.S(26); } }

        Rectangle MarkAt(int fromRight, int x, int y, int w) { return new Rectangle(x + w - UI.S(18) - fromRight * MarkStep, y, UI.S(18), LineRow); }

        int LineWide(Graphics g, ChatItem it, string label, int time, int marks, out int shown, out int now)
        {
            int w = ContentW - IndentOf(it) - Seat, full = Wide(g, label, fonts.Status) + UI.S(2), slots = Math.Max(0, Math.Min(5, (w - full - time - UI.S(60)) / MarkStep));
            now = it.Running && slots > 0 ? 1 : 0;
            shown = Math.Min(marks, slots - now);
            return Math.Max(UI.S(20), Math.Min(full, w - (shown + now) * MarkStep - (time > 0 ? time + UI.S(10) : 0) - UI.S(26)));
        }

        void PaintActivity(Graphics g, ChatItem it, int idx, int x, int y, int w)
        {
            bool can = it.Members != null && it.Members.Count > 0, hot = can && hoverItem == idx;
            int h = LineRow, seat = UI.S(32);
            PaintFace(g, it, new Rectangle(x, y + (h - seat) / 2, seat, seat));
            List<string> marks = Marks(it);
            string label = it.Said ?? LineText(it), time = LineTime(it);
            int tx = x + Seat, tw = Wide(g, time, fonts.Time), now, shown, lw = LineWide(g, it, label, tw, marks.Count, out shown, out now);
            TextRenderer.DrawText(g, label, fonts.Status, new Rectangle(tx, y, lw, h), it.Running || it.Expanded || hot || LastLine(it) ? th.Fore : Theme.Blend(th.ChromeDim, th.Fore, 0.6), OneLine);
            int ex = tx + lw;
            if (tw > 0)
            {
                TextRenderer.DrawText(g, time, fonts.Time, new Rectangle(ex + UI.S(10), y + UI.S(1), tw + UI.S(4), h), th.ChromeDim, OneLine);
                ex += UI.S(10) + tw;
            }
            if (hot || (can && it.Expanded)) Glyphs.Draw(it.Expanded ? "down" : "right", g, new Rectangle(ex + UI.S(6), y, UI.S(14), h), th.ChromeFore);
            for (int i = 0; i < shown; i++) Glyphs.Draw(marks[marks.Count - 1 - i], g, MarkAt(i + now, x, y, w), th.ChromeFore);
            it.Acting = now == 1;
            if (now == 1) PaintLive(g, it);
        }

        string nowName = "";
        int nowFrom;
        Bitmap spot;

        static float Since(ChatItem it) { return (float)Math.Max(0, (DateTime.UtcNow - it.Started).TotalSeconds); }

        string NowIcon(ChatItem a, out ChatItem who)
        {
            string step;
            who = Current(a);
            if (FaceMood(a, out step) == Waits) return "ask";
            string icon = who == null ? "thought" : DrawnIcon(who.Icon);
            if (who == null && a.Members != null) who = a.Members.FindLast(delegate(ChatItem m) { return m.Kind == ChatKind.Thinking && m.Streaming; });
            return icon == "dot" ? "thought" : icon;
        }

        bool LiveIcon(ChatItem it, out Rectangle at, out string name, out float t, out float enter)
        {
            at = Rectangle.Empty;
            name = null;
            t = 0;
            enter = 1;
            if (it.Hidden) return false;
            int x = ItemX(it), y = it.Top - scrollY;
            if (it.Kind == ChatKind.Tool && it.Status == 0) name = DrawnIcon(it.Icon);
            else if (it.Kind == ChatKind.Thinking && it.Streaming) name = "thought";
            else if (it.Kind == ChatKind.Activity && it.Running && it.Acting)
            {
                ChatItem who;
                name = NowIcon(it, out who);
                int now = Environment.TickCount;
                if (name != nowName) { nowName = name; nowFrom = now; }
                enter = Math.Max(0, Math.Min(1, (now - nowFrom) / 200f));
                t = Since(who ?? it);
                at = MarkAt(0, x, y, ContentW - IndentOf(it));
                return true;
            }
            else return false;
            t = Since(it);
            at = new Rectangle(x - UI.S(1), y, UI.S(18), StepRow);
            return true;
        }

        void PaintLive(Graphics g, ChatItem it)
        {
            Rectangle at;
            string name;
            float t, enter;
            if (LiveIcon(it, out at, out name, out t, out enter)) Glyphs.Lit(name, g, at, th.ChromeFore, th.Mark, t, enter, moving);
        }

        void PlayIcons()
        {
            Form f = FindForm();
            if (!moving || !Visible || !IsHandleCreated || f == null || f.WindowState == FormWindowState.Minimized || Items.Count == 0) { play.Stop(); return; }
            if (playing != null || owed || stir || layoutPending || dropHint) return;
            int band = UI.S(30), far = Math.Max(0, contentH - ClientSize.Height);
            for (int i = 0; i < Items.Count; i++)
            {
                Rectangle at;
                string name;
                float t, enter;
                if (!LiveIcon(Items[i], out at, out name, out t, out enter)) continue;
                at.Inflate(UI.S(3), 0);
                if (at.Bottom <= 0 || at.Top >= ClientSize.Height) continue;
                if (at.Top < band && scrollY > 0 || at.Bottom > ClientSize.Height - band && far > scrollY) { Invalidate(at); continue; }
                if (spot == null || spot.Size != at.Size) { if (spot != null) spot.Dispose(); spot = new Bitmap(at.Width, at.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); }
                using (Graphics g = Graphics.FromImage(spot))
                {
                    g.TranslateTransform(-at.X, -at.Y);
                    Backdrop.Paint(g, th, at, Top);
                    Glyphs.Lit(name, g, Rectangle.Inflate(at, -UI.S(3), 0), th.ChromeFore, th.Mark, t, enter, true);
                }
                using (Graphics g = CreateGraphics()) g.DrawImage(spot, at);
            }
        }

        bool LastLine(ChatItem it)
        {
            for (int i = Items.Count - 1; i >= 0; i--) if (Items[i].Kind == ChatKind.Activity) return Items[i] == it;
            return false;
        }

        int StepText(Graphics g, string label, string note, string right, int x, int y, int w, Color ink, Color noteInk, bool chevron, bool open)
        {
            int h = StepRow, tx = x + TextIn, end = x + w;
            if (right.Length > 0)
            {
                int rw = Wide(g, right, fonts.Tiny);
                TextRenderer.DrawText(g, right, fonts.Tiny, new Rectangle(end - rw, y, rw + UI.S(2), h), th.ChromeDim, OneLine);
                end -= rw + UI.S(14);
            }
            int room = Math.Max(UI.S(40), end - tx - UI.S(20)), nw = Wide(g, note, fonts.Tiny), full = Wide(g, label, fonts.Step) + UI.S(2);
            int lw = nw == 0 ? Math.Min(full, room) : Math.Min(full, Math.Max(room * 3 / 5, room - nw - UI.S(10)));
            TextRenderer.DrawText(g, label, fonts.Step, new Rectangle(tx, y, lw, h), ink, OneLine);
            int ex = tx + lw, left = tx + room - ex - UI.S(10);
            if (nw > 0 && left >= UI.S(50))
            {
                int shown = Math.Min(nw + UI.S(2), left);
                TextRenderer.DrawText(g, note, fonts.Tiny, new Rectangle(ex + UI.S(10), y, shown, h), noteInk, OneLine);
                ex += UI.S(10) + shown;
            }
            if (chevron) Glyphs.Draw(open ? "down" : "right", g, new Rectangle(ex + UI.S(4), y, UI.S(14), h), th.ChromeFore);
            return ex;
        }

        void StepIcon(Graphics g, string name, int x, int y, Color c) { Glyphs.Draw(name, g, new Rectangle(x - UI.S(1), y, UI.S(18), StepRow), c); }

        void PaintThinking(Graphics g, ChatItem it, int idx, int x, int y, int w, Rectangle clip)
        {
            bool hot = hoverItem == idx && hoverButton == BtnExpand, has = it.Text.Trim().Length > 0;
            double live = (DateTime.UtcNow - it.Started).TotalSeconds;
            string about = ThoughtTitle(it.Text), took = it.Streaming ? (live >= 2 ? Secs(live) : "") : it.Seconds >= 1 ? Secs(it.Seconds) : "";
            string label = about ?? (it.Streaming ? "Working" : Phrases.Get(Lang, Phrases.Briefly));
            if (it.Streaming) PaintLive(g, it); else StepIcon(g, "thought", x, y, th.ChromeFore);
            StepText(g, label, "", took, x, y, w, hot ? th.Fore : Theme.Blend(th.ChromeDim, th.Fore, 0.75), th.ChromeDim, has && !it.Streaming && (hot || it.Expanded), it.Expanded);
            if (it.Md != null) PaintMd(g, it, idx, x, y, x + TextIn, y + StepRow, clip, true, -1, -1);
        }

        void PaintTool(Graphics g, ChatItem it, int idx, int x, int y, int w)
        {
            bool hot = hoverItem == idx && hoverButton == BtnExpand, failed = it.Status == 2, live = it.Status == 0;
            if (live) PaintLive(g, it); else StepIcon(g, DrawnIcon(it.Icon), x, y, failed ? th.Error : th.ChromeFore);
            string note = !live ? it.Summary ?? "" : it.Icon == "branch" ? LastLine(it.Live) : "";
            int openW = it.Action != null && it.Status == 1 && !string.IsNullOrEmpty(it.ActionLabel) ? Wide(g, it.ActionLabel, fonts.Tiny) + UI.S(14) : 0;
            StepText(g, it.Label, note, it.Seconds >= 1 && !live ? Secs(it.Seconds) : "", x, y, w - openW, it.Status == 3 ? th.ChromeDim : hot ? th.Fore : Theme.Blend(th.ChromeDim, th.Fore, 0.85), failed ? th.Error : th.ChromeDim, Expandable(it) && (hot || it.Expanded), it.Expanded);
            if (openW > 0)
            {
                Rectangle r = new Rectangle(x + w - openW + UI.S(14), y, openW - UI.S(14), StepRow);
                using (Font u = hoverItem == idx && hoverButton == BtnAction ? new Font(fonts.Tiny, FontStyle.Underline) : null) TextRenderer.DrawText(g, it.ActionLabel, u ?? fonts.Tiny, r, RoleLink(), OneLine);
                SetButton(it, new Rectangle(r.X - UI.S(6), y + UI.S(3), r.Width + UI.S(8), StepRow - UI.S(6)), BtnAction, y);
            }
            if (it.Md == null) return;
            int top = y + StepRow;
            if (!live && it.Report.Length > 0)
            {
                Rectangle box = new Rectangle(x + TextIn, top + it.ReportTop, w - TextIn, it.ReportH + UI.S(24));
                Relief.Fill(g, box, UI.S(10), CardBack, CardBack, th.HighContrast || !th.Dark ? th.Edge : Color.Empty, Color.Empty);
                PaintMd(g, it, idx, x, y, x + TextIn, top, ClientRectangle, false, -1, -1);
                return;
            }
            Rectangle code = new Rectangle(x + TextIn, top, w - TextIn, it.Md.Height);
            Relief.Fill(g, code, UI.S(10), MdRenderer.CodeBack(th), MdRenderer.CodeBack(th), th.HighContrast || !th.Dark ? MdRenderer.CodeBorder(th) : Color.Empty, Color.Empty);
            Region old = g.Clip;
            g.SetClip(new Rectangle(code.X + UI.S(8), code.Y, code.Width - UI.S(16), code.Height), CombineMode.Intersect);
            PaintMd(g, it, idx, x, y, code.X, code.Y, ClientRectangle, false, -1, -1);
            g.Clip = old;
            old.Dispose();
        }

        void PaintCard(Graphics g, Rectangle box, Color edge)
        {
            Relief.Shadow(g, box, UI.S(18), th, Relief.Card);
            Relief.Fill(g, box, UI.S(18), CardBack, CardBack, !edge.IsEmpty ? edge : th.HighContrast ? th.Border : th.Edge, th.Shine);
        }

        const int CardWhole = 0, CardBare = 1;
        int cardParts;

        int MeasureQuestion(Graphics g, ChatItem it, int w)
        {
            UserQuestion q = it.Question;
            if (it.Decision >= 0 || q == null) return StepRow;
            int inner = w - 2 * CardPad, h = CardPad + Fonts.Height(QTitle(q), fonts.Title, inner);
            if (q.Detail.Length > 0) h += UI.S(6) + Fonts.Height(QDetail(q), fonts.Step, inner);
            h += UI.S(14);
            if (q.Wait) return h + QuestionButtonRows(g, q, inner) * (ButtonH + UI.S(8)) - UI.S(8) + CardPad;
            for (int i = 0; i < q.Options.Count; i++) h += OptionRowH(g, QOption(q, i), inner) + OptionGap;
            if (q.FreeText) { it.AnswerY = h; h += AnswerRowH; }
            else if (q.Options.Count > 0) h -= OptionGap;
            return h + CardPad;
        }

        int OptionTextW(int inner) { return Math.Max(UI.S(40), inner - OptionIn - UI.S(14)); }

        int OptionRowH(Graphics g, string label, int inner)
        {
            return Math.Max(OptionRow, Fonts.Height(label, fonts.Body, OptionTextW(inner)) + UI.S(22));
        }

        void PaintPicked(Graphics g, string icon, string head, string answer, bool dim, int x, int y, int w)
        {
            StepIcon(g, icon, x, y, th.ChromeFore);
            int tx = x + TextIn, room = w - TextIn, gap = UI.S(12);
            if (head.Length == 0 || answer.Length == 0) { TextRenderer.DrawText(g, head.Length > 0 ? head : answer, fonts.Step, new Rectangle(tx, y, room, StepRow), th.ChromeDim, OneLine); return; }
            int aw = Math.Min(room * 2 / 3, Wide(g, answer, fonts.Step) + UI.S(4)), hw = Math.Min(Math.Max(UI.S(40), room - aw - gap), Wide(g, head, fonts.Step) + UI.S(2));
            TextRenderer.DrawText(g, head, fonts.Step, new Rectangle(tx, y, hw, StepRow), th.ChromeDim, OneLine);
            TextRenderer.DrawText(g, answer, fonts.Step, new Rectangle(tx + hw + gap, y, Math.Max(0, room - hw - gap), StepRow), dim ? th.ChromeDim : th.Fore, OneLine);
        }

        void PaintOption(Graphics g, Rectangle r, string number, string text, double heat, bool chosen, float down = 0)
        {
            Color back = !chosen ? Theme.Blend(RowBack(heat), Color.Black, th.HighContrast ? 0 : (th.Dark ? 0.22 : 0.05) * down) : th.HighContrast ? th.Accent : Theme.Blend(RowBack(heat), th.Accent, th.Dark ? 0.24 : 0.16), ink = chosen && th.HighContrast ? th.OnAccent : th.Fore;
            Glows.Shrink(g, r, down, delegate { Relief.Fill(g, r, UI.S(10), back, back, th.HighContrast ? (heat > 0.5 ? SystemColors.Highlight : th.Border) : th.Dark ? Color.Empty : th.Edge, chosen ? Color.Empty : th.Shine); });
            if (chosen)
            {
                int side = UI.S(18);
                Glyphs.Draw("check", g, new Rectangle(r.X + UI.S(12), r.Y + (r.Height - side) / 2, side, side), th.HighContrast ? ink : th.Good);
            }
            int lw = Math.Max(UI.S(40), r.Width - OptionIn - UI.S(14));
            int high = Fonts.Height(text, fonts.Body, lw), y = r.Y + (r.Height - high) / 2;
            if (number != null) TextRenderer.DrawText(g, number, fonts.Body, new Rectangle(r.X + UI.S(14), y, UI.S(20), high + 2), chosen ? ink : th.ChromeDim, Bare);
            Fonts.Draw(g, text, fonts.Body, new Rectangle(r.X + OptionIn, y, lw, high + 2), ink);
        }

        void PaintQuestion(Graphics g, ChatItem it, int idx, int x, int y, int w)
        {
            UserQuestion q = it.Question;
            if (it.Decision >= 0 || q == null)
            {
                bool declined = it.Decision >= 2;
                PaintPicked(g, declined ? "cross" : q != null && q.Wait ? "check" : "ask", q != null && !q.Wait ? QTitle(q).Replace('\n', ' ') : "", it.Text, declined, x, y, w);
                return;
            }
            PaintCard(g, new Rectangle(x, y, w, it.H), Color.Empty);
            int ix = x + CardPad, iy = y + CardPad, inner = w - 2 * CardPad;
            int high = Fonts.Height(QTitle(q), fonts.Title, inner);
            Fonts.Draw(g, QTitle(q), fonts.Title, new Rectangle(ix, iy, inner, high + 2), th.Fore);
            iy += high;
            if (q.Detail.Length > 0)
            {
                high = Fonts.Height(QDetail(q), fonts.Step, inner);
                Fonts.Draw(g, QDetail(q), fonts.Step, new Rectangle(ix, iy + UI.S(6), inner, high + 2), th.ChromeDim);
                iy += UI.S(6) + high;
            }
            iy += UI.S(14);
            if (q.Wait)
            {
                int bx = ix, first = iy;
                for (int i = 0; i < q.Options.Count; i++)
                {
                    int bw = Math.Min(inner, TextRenderer.MeasureText(g, QOption(q, i), fonts.Body).Width + UI.S(30));
                    if (bx + bw > ix + inner && bx > ix) { bx = ix; iy += ButtonH + UI.S(8); }
                    CardButton(g, it, idx, new Rectangle(bx, iy, bw, ButtonH), QOption(q, i), BtnOption + i, i == 0, false, y);
                    bx += bw + UI.S(8);
                }
                if (q.DoneWhen != null && iy == first)
                {
                    string watch = AskWords.Title(lang, "Watching the page");
                    int ww = Wide(g, watch, fonts.Step), wx = ix + inner - ww - UI.S(26);
                    if (wx > bx + UI.S(8))
                    {
                        Glyphs.Lit("globe", g, new Rectangle(wx, iy, UI.S(18), ButtonH), th.ChromeFore, th.Mark, Since(it), 1, moving);
                        TextRenderer.DrawText(g, watch, fonts.Step, new Rectangle(wx + UI.S(26), iy, ww + UI.S(4), ButtonH), th.ChromeDim, OneLine);
                    }
                }
                return;
            }
            for (int i = 0; i < q.Options.Count; i++)
            {
                Rectangle r = new Rectangle(ix, iy, inner, OptionRowH(g, QOption(q, i), inner));
                int n = i;
                SetButton(it, r, BtnOption + i, y);
                if (cardParts == CardWhole) PaintOption(g, r, (n + 1).ToString(CultureInfo.InvariantCulture), QOption(q, n), HeatOf(idx, BtnOption + n), false, Down(idx, BtnOption + n));
                iy += r.Height + OptionGap;
            }
            if (!q.FreeText) return;
            Rectangle a = new Rectangle(ix, y + it.AnswerY, inner, AnswerRowH);
            SetButton(it, a, BtnAnswer, y);
            if (cardParts == CardWhole) PaintAnswerRow(g, it, idx, a, y);
        }

        void PaintAnswerRow(Graphics g, ChatItem it, int idx, Rectangle r, int y)
        {
            bool focused = answering == it && answerBox.Focused, ready = answering == it && answerBox.Text.Trim().Length > 0;
            Color back = AnswerBack;
            Relief.Fill(g, r, UI.S(10), back, back, focused ? Theme.Blend(back, th.Fore, 0.35) : th.HighContrast ? th.Border : th.Dark ? Color.Empty : th.Edge, th.Shine);
            Glyphs.Draw("pencil", g, new Rectangle(r.X + UI.S(11), r.Y, UI.S(18), OptionRow), th.ChromeFore);
            if (posing || answering != it) TextRenderer.DrawText(g, AnswerCue(it.Question), fonts.Body, new Rectangle(r.X + OptionIn, r.Y, r.Width - OptionIn - UI.S(50), OptionRow), th.ChromeDim, OneLine);
            if (!ready) return;
            int s = UI.S(30);
            Rectangle b = new Rectangle(r.Right - UI.S(7) - s, r.Bottom - (OptionRow - s) / 2 - s, s, s);
            SetButton(it, b, BtnAnswerSend, y);
            Relief.Disc(g, b, th.Accent, th, HeatOf(idx, BtnAnswerSend), false, Down(idx, BtnAnswerSend));
            Glyphs.Draw("send", g, b, th.OnAccent);
        }

        string AnswerCue(UserQuestion q) { return q.PlanApproval ? AskWords.Title(lang, "Or type what to change in the plan") : q.Options.Count > 0 ? Phrases.Get(Lang, Phrases.OwnAnswer) : AskWords.Title(lang, "Type your answer"); }

        void CardButton(Graphics g, ChatItem it, int idx, Rectangle r, string text, int id, bool primary, bool danger, int y)
        {
            SetButton(it, r, id, y);
            DrawButton(g, r, text, primary, HeatOf(idx, id), danger, Down(idx, id));
        }

        static readonly string[] Answers = { "Allow", "Allow for this chat", "Deny" };
        static readonly int[] AnswerIds = { BtnAllow, BtnAlways, BtnDeny };

        string Decided(ChatItem it) { return AskWords.Title(lang, (it.Decision == (int)PermissionDecision.Deny ? "Denied: " : it.Decision == (int)PermissionDecision.AllowAlways ? "Allowed in this chat: " : "Allowed: ") + it.Ask.Title); }

        List<Rectangle> PermissionButtons(Graphics g, PermissionAsk a, int inner)
        {
            List<Rectangle> l = new List<Rectangle>();
            int x = 0, y = 0;
            for (int i = 0; i < 3; i++)
            {
                if (i == 1 && (!a.AllowRemember || string.IsNullOrEmpty(a.Key))) { l.Add(Rectangle.Empty); continue; }
                int bw = Math.Min(inner, TextRenderer.MeasureText(g, AskWords.Title(lang, Answers[i]), fonts.Body).Width + UI.S(30));
                if (x + bw > inner && x > 0) { x = 0; y += ButtonH + UI.S(8); }
                l.Add(new Rectangle(x, y, bw, ButtonH));
                x += bw + UI.S(8);
            }
            return l;
        }

        string Worded(Graphics g, string text, int w)
        {
            const string many = "00000000000000000000000000000000000000000000000000";
            double one = Math.Max(1, TextRenderer.MeasureText(g, many, fonts.Mono, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width / 50.0);
            int most = Math.Max(20, (int)(w / one));
            List<string> l = new List<string>();
            foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
            {
                string left = line;
                while (left.Length > most)
                {
                    int cut = left.LastIndexOf(' ', most);
                    if (cut <= 0) break;
                    l.Add(left.Substring(0, cut));
                    left = left.Substring(cut + 1);
                }
                l.Add(left);
            }
            return string.Join("\n", l.ToArray());
        }

        int MeasurePermission(Graphics g, ChatItem it, int w)
        {
            it.Md = null;
            if (it.Decision >= 0) return StepRow;
            PermissionAsk a = AskOf(it);
            int inner = w - 2 * CardPad, h = CardPad + fonts.Title.Height + UI.S(8);
            foreach (string t in new[] { a.Summary, a.About, a.Reading }) if (!string.IsNullOrEmpty(t)) h += Fonts.Height(t, fonts.Body, inner) + UI.S(8);
            if (!string.IsNullOrEmpty(a.Detail))
            {
                it.Md = MdRenderer.PlainBox(g, a.Prose ? Worded(g, a.Detail, inner - UI.S(34)) : a.Detail, inner, fonts, it.Expanded ? 600 : 14);
                h += it.Md.Height + UI.S(8);
                if (it.Md.Hidden > 0 || it.Expanded) h += fonts.SmallLineH + UI.S(8);
            }
            if (!string.IsNullOrEmpty(a.Where)) h += fonts.SmallLineH + UI.S(8);
            if (!string.IsNullOrEmpty(a.Reason)) h += Fonts.Height(a.Reason, fonts.Step, inner) + UI.S(8);
            List<Rectangle> b = PermissionButtons(g, a, inner);
            return h + UI.S(8) + b[2].Bottom + CardPad;
        }

        void PaintPermission(Graphics g, ChatItem it, int idx, int x, int y, int w)
        {
            PermissionAsk a = AskOf(it);
            if (it.Decision >= 0)
            {
                PaintPicked(g, it.Decision != (int)PermissionDecision.Deny ? "check" : "cross", Decided(it), a.Summary ?? "", true, x, y, w);
                return;
            }
            PaintCard(g, new Rectangle(x, y, w, it.H), a.High ? Theme.Blend(CardBack, th.Error, 0.55) : Color.Empty);
            int ix = x + CardPad, iy = y + CardPad, inner = w - 2 * CardPad, lead = a.High ? UI.S(26) : 0;
            if (a.High) Glyphs.Draw("warning", g, new Rectangle(ix, iy, UI.S(18), fonts.Title.Height), th.Error);
            TextRenderer.DrawText(g, a.Title, fonts.Title, new Rectangle(ix + lead, iy, inner - lead, fonts.Title.Height), th.Fore, OneLine);
            iy += fonts.Title.Height + UI.S(8);
            foreach (string t in new[] { a.Summary, a.About, a.Reading })
            {
                if (string.IsNullOrEmpty(t)) continue;
                Size s = Fonts.Measure(t, fonts.Body, inner);
                Fonts.Draw(g, t, fonts.Body, new Rectangle(ix, iy, inner, s.Height + 2), ReferenceEquals(t, a.About) && !th.HighContrast ? Theme.Blend(th.ChromeDim, th.Fore, 0.55) : th.Fore);
                iy += s.Height + UI.S(8);
            }
            if (it.Md != null)
            {
                PaintMd(g, it, idx, x, y, ix, iy, ClientRectangle, false, -1, -1);
                iy += it.Md.Height + UI.S(8);
                if (it.Md.Hidden > 0 || it.Expanded)
                {
                    string more = it.Expanded ? Phrases.Get(Lang, Phrases.ShowLess) : AskWords.Title(lang, "Show all of it first");
                    Rectangle mr = new Rectangle(ix, iy, Wide(g, more, fonts.Step), fonts.SmallLineH);
                    using (Font u = hoverItem == idx && hoverButton == BtnExpand ? new Font(fonts.Step, FontStyle.Underline) : null) TextRenderer.DrawText(g, more, u ?? fonts.Step, mr.Location, RoleLink(), Bare);
                    SetButton(it, mr, BtnExpand, y);
                    iy += fonts.SmallLineH + UI.S(8);
                }
            }
            if (!string.IsNullOrEmpty(a.Where))
            {
                TextRenderer.DrawText(g, a.Where, fonts.Step, new Rectangle(ix, iy, inner, fonts.SmallLineH), th.ChromeDim, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PathEllipsis | TextFormatFlags.NoPadding);
                iy += fonts.SmallLineH + UI.S(8);
            }
            if (!string.IsNullOrEmpty(a.Reason))
            {
                Size s = Fonts.Measure(a.Reason, fonts.Step, inner);
                Fonts.Draw(g, a.Reason, fonts.Step, new Rectangle(ix, iy, inner, s.Height + 2), a.High ? th.Error : th.ChromeDim);
                iy += s.Height + UI.S(8);
            }
            iy += UI.S(8);
            List<Rectangle> b = PermissionButtons(g, a, inner);
            for (int i = 0; i < 3; i++)
            {
                if (b[i].IsEmpty) continue;
                Rectangle r = b[i];
                r.Offset(ix, iy);
                if (cardParts == CardWhole) CardButton(g, it, idx, r, AskWords.Title(lang, Answers[i]), AnswerIds[i], i == 0 && !a.High, i == 0 && a.High, y);
                else SetButton(it, r, AnswerIds[i], y);
            }
        }

        int QuestionButtonRows(Graphics g, UserQuestion q, int inner)
        {
            int rows = 1, x = 0;
            for (int i = 0; i < q.Options.Count; i++)
            {
                int bw = Math.Min(inner, TextRenderer.MeasureText(g, QOption(q, i), fonts.Body).Width + UI.S(30));
                if (x + bw > inner && x > 0) { rows++; x = 0; }
                x += bw + UI.S(8);
            }
            return rows;
        }

        void DrawButton(Graphics g, Rectangle r, string text, bool primary, float heat, bool danger, float down)
        {
            const TextFormatFlags mid = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            PillButton.Face(g, r, th, primary, heat, down);
            TextRenderer.DrawText(g, text, primary ? fonts.Semi : fonts.Body, r, primary ? th.OnAccent : danger ? th.Error : th.Fore, mid);
        }

        void PaintActs(Graphics g, ChatItem it, int idx, int x, int y, int w)
        {
            bool copied = copiedMsg == idx;
            int top = y + it.H - UI.S(32), at = x - UI.S(10);
            string copy = Phrases.Get(Lang, Phrases.Copy), done = Phrases.Get(Lang, Phrases.Copied);
            at = Act(g, it, idx, copied ? "check" : "copy", copied ? done : copy, BtnCopyMsg, at, top, y, Math.Max(Wide(g, copy, fonts.Time), Wide(g, done, fonts.Time)));
            if (RetryRequested != null && LastAnswer(it) && Changeable && editing == null) at = Act(g, it, idx, "reload", Phrases.Get(Lang, Phrases.Retry), BtnRetry, at + UI.S(2), top, y, 0);
            if (it.Speed <= 0 || hoverItem != idx || at + UI.S(50) > x + w) return;
            TextRenderer.DrawText(g, SpeedText(it), fonts.Time, new Rectangle(at + UI.S(10), top, x + w - at - UI.S(10), UI.S(32)), th.ChromeDim, OneLine);
        }

        int Act(Graphics g, ChatItem it, int idx, string icon, string text, int id, int x, int top, int y, int least)
        {
            float heat = HeatOf(idx, id);
            Rectangle r = new Rectangle(x, top, Math.Max(least, Wide(g, text, fonts.Time)) + UI.S(44), UI.S(32));
            SetButton(it, r, id, y);
            Color ink = th.ChromeFore;
            Glyphs.Hover(g, th, th.ButtonHover, r, UI.S(8), heat, Down(idx, id));
            Glyphs.Draw(icon, g, new Rectangle(r.X + UI.S(9), r.Y, UI.S(16), r.Height), ink);
            TextRenderer.DrawText(g, text, fonts.Time, new Rectangle(r.X + UI.S(33), r.Y, r.Width - UI.S(33), r.Height), ink, OneLine);
            return r.Right;
        }

        static bool Card(OutFile f) { return f.Shot != null || f.Busy; }

        int IconSize { get { return UI.S(36); } }
        int FootH { get { return UI.S(60); } }
        int TileGap { get { return UI.S(12); } }

        static bool OnlyCard(ChatItem it) { int n = 0; foreach (OutFile f in it.Files) if (Card(f)) n++; return n == 1; }

        bool Big(ChatItem it) { return BigCards && (it.Host != null ? it.Cards == 1 : OnlyCard(it)); }

        static bool Page(OutFile f) { string x = Path.GetExtension(f.Path ?? "").ToLowerInvariant(); return x == ".html" || x == ".htm"; }

        int ShotH(OutFile f, int w, bool big)
        {
            Size s = f.Shot != null ? ChatPictures.Measure(f.Shot) : Size.Empty;
            if (!big) return (int)(w * 0.64);
            if (s.IsEmpty) return UI.S(240);
            double k = Page(f) || f.Video || f.Model ? w / (double)s.Width : Math.Min(1, w / (double)s.Width);
            return Math.Max(UI.S(140), Math.Min(UI.S(430), (int)Math.Round(s.Height * k)));
        }

        void Pair(ChatItem it, int i)
        {
            ChatItem foot = null;
            if (!it.Streaming && it.Group == null && it.Text.Trim().Length > 0)
                for (int j = i + 1; j < Items.Count; j++)
                {
                    ChatItem x = Items[j];
                    if (x.Hidden) continue;
                    if (x.Kind == ChatKind.Footer && !x.Undone && x.Files != null && x.Files.Count > 0) foot = x;
                    break;
                }
            int key = foot == null ? 0 : (foot.Version * 31 + foot.Files.Count * 7 + (BigCards ? 3 : 0)) | 1;
            if (foot == it.Tray && key == it.TrayKey) return;
            if (it.Tray != null && it.Tray != foot && it.Tray.Host == it) { it.Tray.Host = null; it.Tray.LayoutW = -1; }
            it.Tray = foot;
            it.TrayKey = key;
            it.LayoutW = -1;
            if (foot != null) { foot.Host = it; foot.LayoutW = -1; }
        }

        List<KeyValuePair<int, List<Rectangle>>> Rooms(Graphics g, ChatItem foot, List<MdBlock> blocks, int w)
        {
            SortedDictionary<int, List<int>> spots = new SortedDictionary<int, List<int>>();
            int n = foot.Files.Count, chips = 0;
            int[] at = new int[n];
            bool[] linked = new bool[n], twin = new bool[n];
            bool any = false, good = false;
            for (int i = 0; i < n; i++)
            {
                OutFile f = foot.Files[i];
                twin[i] = foot.Files.FindIndex(delegate(OutFile x) { return x.Size == f.Size && string.Equals(x.Name, f.Name, StringComparison.OrdinalIgnoreCase); }) < i;
                at[i] = OutFiles.Spot(blocks, f, out linked[i]);
                if (twin[i] || at[i] < 0) continue;
                any = true;
                if (linked[i] || Card(f)) good = true;
                if (linked[i] && !Card(f)) chips++;
            }
            foot.Unnamed = 0;
            for (int i = 0; i < n; i++)
            {
                OutFile f = foot.Files[i];
                if (twin[i]) continue;
                int put = at[i];
                if (!any) put = OutFiles.Last(blocks);
                else if (put >= 0) { if (!Card(f) && (linked[i] ? chips > 2 : good)) continue; }
                else
                {
                    for (int k = 0; k < n; k++) if (at[k] >= 0 && !twin[k] && Card(foot.Files[k]) == Card(f) && OutFiles.Kin(f, foot.Files[k])) put = Math.Max(put, at[k]);
                    bool lone = Card(f) && OutFiles.Sort(f) != 3;
                    for (int k = 0; k < n && lone; k++) lone = !(at[k] >= 0 && !twin[k] && OutFiles.Sort(foot.Files[k]) == OutFiles.Sort(f));
                    if (put < 0 && lone) put = OutFiles.Last(blocks);
                    if (put < 0) { foot.Unnamed++; continue; }
                }
                List<int> l;
                if (!spots.TryGetValue(put, out l)) spots[put] = l = new List<int>();
                l.Add(i);
            }
            foot.Cards = 0;
            foreach (List<int> l in spots.Values) foreach (int i in l) if (Card(foot.Files[i])) foot.Cards++;
            List<KeyValuePair<int, List<Rectangle>>> rooms = new List<KeyValuePair<int, List<Rectangle>>>();
            int added = 0, pad = UI.S(5);
            foreach (KeyValuePair<int, List<int>> s in spots)
            {
                List<Rectangle> tiles = new List<Rectangle>();
                int h = Tray(g, foot, s.Value, w, tiles) - TileGap;
                for (int i = 0; i < tiles.Count; i++) if (!tiles[i].IsEmpty) tiles[i] = new Rectangle(tiles[i].X, tiles[i].Y + pad, tiles[i].Width, tiles[i].Height);
                blocks.Insert(s.Key + 1 + added++, new MdBlock { Kind = MdKind.Room, Level = h + 2 * pad });
                rooms.Add(new KeyValuePair<int, List<Rectangle>>(s.Key, tiles));
            }
            return rooms;
        }

        static void Fill(ChatItem foot, List<KeyValuePair<int, List<Rectangle>>> rooms, List<Rectangle> at)
        {
            List<Rectangle> tiles = new List<Rectangle>();
            for (int i = 0; i < foot.Files.Count; i++) tiles.Add(Rectangle.Empty);
            for (int k = 0; k < rooms.Count && k < at.Count; k++)
                for (int i = 0; i < tiles.Count; i++)
                {
                    Rectangle r = rooms[k].Value[i];
                    if (!r.IsEmpty) tiles[i] = new Rectangle(r.X, at[k].Y + r.Y, r.Width, r.Height);
                }
            foot.Tiles = tiles;
        }

        Point Away(ChatItem it) { return it.Host == null ? Point.Empty : new Point(ItemX(it.Host) - ItemX(it), it.Host.Top - it.Top); }

        void Span(ChatItem it, out int top, out int low)
        {
            top = it.Top;
            low = it.Top + it.H;
            if (it.Host == null || it.Tiles == null) return;
            foreach (Rectangle r in it.Tiles) if (!r.IsEmpty) { top = Math.Min(top, it.Host.Top + r.Y); low = Math.Max(low, it.Host.Top + r.Bottom); }
        }

        bool Near(ChatItem it, int from, int to)
        {
            int top, low;
            Span(it, out top, out low);
            return top - scrollY <= to && low - scrollY >= from;
        }

        bool OnCard(ChatItem it, Point p)
        {
            if (it.Host == null || it.Tiles == null) return false;
            foreach (Rectangle r in it.Tiles) if (!r.IsEmpty && new Rectangle(ItemX(it.Host) + r.X, it.Host.Top + r.Y, r.Width, r.Height).Contains(p)) return true;
            return false;
        }

        int MeasureFiles(Graphics g, ChatItem it, int w)
        {
            if (it.Host != null) return it.TrayH = it.MoreFiles + it.Unnamed > 0 ? fonts.SmallLineH + UI.S(4) : 0;
            it.Tiles = null;
            it.TrayH = 0;
            if (it.Undone || it.Files == null || it.Files.Count == 0) return 0;
            List<Rectangle> tiles = new List<Rectangle>();
            List<int> all = new List<int>();
            for (int i = 0; i < it.Files.Count; i++) all.Add(i);
            int y = Tray(g, it, all, w, tiles);
            if (it.MoreFiles > 0) y += fonts.SmallLineH + UI.S(4);
            it.Tiles = tiles;
            it.TrayH = y;
            return y;
        }

        int Tray(Graphics g, ChatItem it, List<int> some, int w, List<Rectangle> tiles)
        {
            List<int> cards = new List<int>(), rest = new List<int>();
            for (int i = 0; i < it.Files.Count; i++) { tiles.Add(Rectangle.Empty); if (some.Contains(i)) (Card(it.Files[i]) ? cards : rest).Add(i); }
            int y = 0;
            if (Big(it) && cards.Count > 0)
            {
                int h = ShotH(it.Files[cards[0]], w, true) + FootH;
                tiles[cards[0]] = new Rectangle(0, 0, w, h);
                y = h + TileGap;
            }
            else if (cards.Count > 0)
            {
                int cols = Math.Max(1, Math.Min(cards.Count == 1 ? 1 : cards.Count == 2 || cards.Count == 4 ? 2 : 3, w / UI.S(220)));
                int cw = cards.Count == 1 ? Math.Min(w, UI.S(360)) : (w - (cols - 1) * TileGap) / cols, ch = (int)(cw * 0.64) + FootH;
                int full = it.MoreFiles > 0 && cards.Count > cols && rest.Count == 0 && some.Count == it.Files.Count ? cards.Count - cards.Count % cols : cards.Count;
                for (int k = 0; k < full; k++) tiles[cards[k]] = new Rectangle(k % cols * (cw + TileGap), y + k / cols * (ch + TileGap), cw, ch);
                y += ((full + cols - 1) / cols) * (ch + TileGap);
            }
            int x = 0, rowH = UI.S(56);
            foreach (int i in rest)
            {
                int tw = Math.Min(Math.Min(w, UI.S(380)), Math.Max(Wide(g, it.Files[i].Name, fonts.Semi), Wide(g, it.Files[i].Note, fonts.Tiny)) + UI.S(48 + 6 + 12 + 4) + 2 * IconSize);
                if (x > 0 && x + tw > w) { x = 0; y += rowH + UI.S(8); }
                tiles[i] = new Rectangle(x, y, tw, rowH);
                x += tw + UI.S(8);
            }
            if (rest.Count > 0) y += rowH + UI.S(8);
            return y;
        }

        bool UndoInCard(ChatItem it) { return it.Files != null && it.Tiles != null && !it.Undone && it.Text.Length > 0 && Big(it) && it.Files.Count == 1; }

        void PaintFiles(Graphics g, ChatItem it, int idx, int x, int y)
        {
            if (it.Tiles == null || it.Files == null) return;
            bool big = Big(it);
            Point away = Away(it);
            for (int i = 0; i < it.Tiles.Count && i < it.Files.Count; i++)
            {
                OutFile f = it.Files[i];
                if (it.Tiles[i].IsEmpty) continue;
                Rectangle r = new Rectangle(x + away.X + it.Tiles[i].X, y + away.Y + it.Tiles[i].Y, it.Tiles[i].Width, it.Tiles[i].Height), low = r;
                SetButton(it, r, BtnFile + i, y);
                bool card = Card(f), whole = big && card;
                Color back = th.HighContrast ? th.Back : th.Dark ? Color.FromArgb(0x29, 0x29, 0x29) : Color.White;
                int rad = UI.S(card ? 16 : 14);
                if (card)
                {
                    Relief.Shadow(g, r, rad, th, Relief.Card);
                    Relief.Fill(g, r, rad, back, back, th.Edge, th.Shine);
                    int sh = r.Height - FootH;
                    PaintShot(g, f, new Rectangle(r.X, r.Y, r.Width, sh), rad, whole);
                    f.At = new Rectangle(shotAt.X, shotAt.Y - y, shotAt.Width, shotAt.Height);
                    Relief.Fill(g, r, rad, Color.Empty, Color.Empty, Relief.Rim(th), Color.Empty);
                    low = new Rectangle(r.X, r.Y + sh, r.Width, FootH);
                }
                else
                {
                    Relief.Fill(g, r, rad, back, back, th.Edge, th.Shine);
                    Glyphs.Draw(Attachments.Glyph(f.Tile), g, new Rectangle(r.X + UI.S(16), r.Y, UI.S(20), r.Height), th.ChromeFore);
                }
                int bx = low.Right - UI.S(12), by = low.Y + (low.Height - IconSize) / 2;
                if (whole)
                {
                    string open = Phrases.Get(Lang, Phrases.Open);
                    int ow = Math.Max(UI.S(76), Wide(g, open, fonts.Semi) + UI.S(36));
                    Rectangle o = new Rectangle(bx - ow, by, ow, IconSize);
                    CardButton(g, it, idx, o, open, BtnFileOpen + i, true, false, y);
                    bx = o.X - UI.S(4);
                }
                bx = CardIcon(g, it, idx, "download", BtnFileSave + i, bx, by, y);
                bx = CardIcon(g, it, idx, "folder", BtnFileFolder + i, bx, by, y);
                if (whole && f.Was != null) bx = CardIcon(g, it, idx, "compare", BtnFileWas + i, bx, by, y);
                if (whole && UndoInCard(it) && it.Action != null) bx = CardIcon(g, it, idx, "undo", BtnUndo, bx, by, y);
                int tx = low.X + (card ? UI.S(18) : UI.S(48)), tw = bx - tx - UI.S(6);
                string title = !string.IsNullOrEmpty(f.Title) ? f.Title : f.Name, note = f == peek && peekT.Target > 0 ? "Original" : f.Note;
                int nh = fonts.Semi.Height, mh = fonts.Tiny.Height, ty = low.Y + (low.Height - nh - mh - UI.S(1)) / 2;
                TextRenderer.DrawText(g, Middle(g, title, fonts.Semi, tw), fonts.Semi, new Rectangle(tx, ty, tw, nh), th.Fore, OneLine);
                TextRenderer.DrawText(g, note, fonts.Tiny, new Rectangle(tx, ty + nh + UI.S(1), tw, mh), th.ChromeDim, OneLine);
            }
            if (it.MoreFiles + (it.Host == null ? 0 : it.Unnamed) <= 0) return;
            string more = Phrases.Get(Lang, Phrases.ShowAll) + " (" + (it.Files.Count + it.MoreFiles).ToString(CultureInfo.InvariantCulture) + ")";
            Rectangle mr = new Rectangle(x, y + it.TrayH - fonts.SmallLineH - UI.S(4), Wide(g, more, fonts.Small), fonts.SmallLineH);
            SetButton(it, mr, BtnFilesMore, y);
            TextRenderer.DrawText(g, more, fonts.Small, mr.Location, RoleLink(), Bare);
        }

        static string Middle(Graphics g, string name, Font f, int room)
        {
            if (Wide(g, name, f) <= room || name.Length < 12) return name;
            string end = name.Substring(name.Length - Math.Min(9, name.Length / 2));
            int n = name.Length - end.Length;
            while (n > 2 && Wide(g, name.Substring(0, n) + "\u2026" + end, f) > room) n--;
            return name.Substring(0, n) + "\u2026" + end;
        }

        int CardIcon(Graphics g, ChatItem it, int idx, string icon, int id, int right, int top, int y)
        {
            Rectangle b = new Rectangle(right - IconSize, top, IconSize, IconSize);
            SetButton(it, b, id, y);
            Glyphs.Hover(g, th, th.ButtonHover, b, Relief.Round, HeatOf(idx, id), Down(idx, id));
            Glyphs.Draw(icon, g, b, th.ChromeFore);
            return b.X;
        }

        Rectangle shotAt;
        OutFile peek;
        Bitmap peekPic;
        string peekOf;
        Tween peekT;

        void Peek(OutFile f)
        {
            if (peekT == null) peekT = new Tween(this, 0, delegate { Invalidate(); });
            if (f == null) { if (peek != null) peekT.To(0, 90, Motion.Allowed(this)); return; }
            Fetch(f);
            peek = f;
            peekT.To(1, 110, Motion.Allowed(this));
        }

        void Fetch(OutFile f)
        {
            if (f.Was == null || peekOf == f.Was) return;
            string path = peekOf = f.Was;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap b = null;
                try
                {
                    using (Workspace.Picture p = Workspace.Picture.Load(path))
                    {
                        double k = Math.Min(1, Math.Min(1800.0 / p.Width, 1000.0 / p.Height));
                        b = new Bitmap(Math.Max(1, (int)Math.Round(p.Width * k)), Math.Max(1, (int)Math.Round(p.Height * k)), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(p.Bitmap, new Rectangle(0, 0, b.Width, b.Height), 0, 0, p.Width, p.Height, GraphicsUnit.Pixel); }
                    }
                }
                catch (Exception) { }
                if (b == null) return;
                Action put = delegate
                {
                    if (IsDisposed || peekOf != path) { b.Dispose(); return; }
                    if (peekPic != null) peekPic.Dispose();
                    peekPic = b;
                    Invalidate();
                };
                try { BeginInvoke(put); } catch (InvalidOperationException) { b.Dispose(); }
            });
        }

        void PaintPeek(Graphics g, OutFile f, GraphicsPath room, Rectangle r, Color ground)
        {
            if (f != peek || peekPic == null || peekOf != f.Was || peekT.Value <= 0) return;
            bool same = Math.Abs(peekPic.Width / (double)peekPic.Height / (shotAt.Width / (double)shotAt.Height) - 1) < 0.015;
            double k = Math.Min(1, Math.Min(r.Width / (double)peekPic.Width, r.Height / (double)peekPic.Height));
            Rectangle to = shotAt;
            if (!same) { to.Size = new Size(Math.Max(1, (int)Math.Round(peekPic.Width * k)), Math.Max(1, (int)Math.Round(peekPic.Height * k))); to.Location = new Point(r.X + (r.Width - to.Width) / 2, r.Y + (r.Height - to.Height) / 2); }
            GraphicsState st = g.Save();
            g.SetClip(room, CombineMode.Intersect);
            using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(peekT.Value * 255), ground))) g.FillRectangle(b, r);
            g.InterpolationMode = peekT.Moving ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBicubic;
            using (System.Drawing.Imaging.ImageAttributes a = new System.Drawing.Imaging.ImageAttributes())
            {
                a.SetWrapMode(WrapMode.TileFlipXY);
                if (peekT.Value < 1) { System.Drawing.Imaging.ColorMatrix m = new System.Drawing.Imaging.ColorMatrix(); m.Matrix33 = peekT.Value; a.SetColorMatrix(m); }
                g.DrawImage(peekPic, to, 0, 0, peekPic.Width, peekPic.Height, GraphicsUnit.Pixel, a);
            }
            g.Restore(st);
        }

        static GraphicsPath TopRound(Rectangle r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = 2 * rad;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
            p.CloseFigure();
            return p;
        }

        void PaintShot(Graphics g, OutFile f, Rectangle r, int rad, bool big)
        {
            shotAt = r;
            Size s = f.Shot != null ? ChatPictures.Measure(f.Shot) : Size.Empty;
            SmoothingMode was = g.SmoothingMode;
            PixelOffsetMode off = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (GraphicsPath p = TopRound(r, rad))
            {
                if (s.IsEmpty)
                {
                    using (SolidBrush b = new SolidBrush(Theme.Blend(CardBack, th.Back, 0.6))) g.FillPath(b, p);
                    g.SmoothingMode = was;
                    g.PixelOffsetMode = off;
                    int ic = UI.S(f.Busy ? 26 : 40);
                    Rectangle mid = new Rectangle(r.X + (r.Width - ic) / 2, r.Y + (r.Height - ic) / 2, ic, ic);
                    if (f.Busy) Glyphs.Spinner(g, mid, th.ChromeDim, phase); else Glyphs.Draw(Attachments.Glyph(f.Tile), g, mid, th.ChromeFore);
                    return;
                }
                bool page = Page(f) || SheetViewer.Shows(f.Name) || (f.Name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || OfficePages.Shows(f.Name)) && s.Height > s.Width, fills = page || f.Model;
                double k = page ? r.Width / (double)s.Width : f.Model ? Math.Min(r.Width / (double)s.Width, r.Height / (double)s.Height) * (big ? 1 : 0.94) : Math.Min(f.Video ? 9 : 1, Math.Min(r.Width / (double)s.Width, r.Height / (double)s.Height));
                Size want = new Size(Math.Max(1, (int)Math.Round(s.Width * k)), Math.Max(1, (int)Math.Round(s.Height * k)));
                Image pic = ChatPictures.Get(f.Shot, want, th.Accent);
                if (pic == null) { g.SmoothingMode = was; g.PixelOffsetMode = off; return; }
                Point at = new Point(r.X + (r.Width - want.Width) / 2, page ? r.Y - (int)Math.Round(f.Pan * Math.Max(0, want.Height - r.Height)) : r.Y + (r.Height - want.Height) / 2);
                if (!fills)
                {
                    using (SolidBrush b = new SolidBrush(th.Dark ? Color.FromArgb(0x1B, 0x1B, 0x1B) : Color.FromArgb(0xF0, 0xF0, 0xF0))) g.FillPath(b, p);
                    shotAt = new Rectangle(at, want);
                }
                GraphicsState st = g.Save();
                g.SetClip(new Rectangle(at.X, r.Y, want.Width, r.Height), CombineMode.Intersect);
                using (TextureBrush tb = new TextureBrush(pic, WrapMode.Clamp)) { tb.TranslateTransform(at.X, at.Y); g.FillPath(tb, p); }
                g.Restore(st);
                if (page && want.Height > r.Height)
                    using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(r.X, r.Bottom - UI.S(40) - 1, r.Width, UI.S(40) + 1), Color.FromArgb(0, 20, 20, 20), Color.FromArgb(89, 20, 20, 20), 90f))
                        g.FillRectangle(b, r.X, r.Bottom - UI.S(40), r.Width, UI.S(40));
                f.Runs = page && want.Height > r.Height;
                PaintPeek(g, f, p, r, th.Dark ? Color.FromArgb(0x1B, 0x1B, 0x1B) : Color.FromArgb(0xF0, 0xF0, 0xF0));
            }
            g.SmoothingMode = was;
            g.PixelOffsetMode = off;
            if (!f.Video || f == clipFile) return;
            Rectangle v = shotAt;
            VideoShots.Badge(g, v, Math.Min(UI.S(54), v.Height * 0.5f));
            if (f.Seconds <= 0) return;
            string time = VideoShots.Clock(f.Seconds);
            Size ts = TextRenderer.MeasureText(g, time, fonts.Small, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            Rectangle tr = new Rectangle(v.Right - ts.Width - UI.S(22), v.Bottom - ts.Height - UI.S(14), ts.Width + UI.S(12), ts.Height + UI.S(4));
            Glyphs.FillRound(g, Color.FromArgb(24, 24, 24), tr, UI.S(6));
            TextRenderer.DrawText(g, time, fonts.Small, tr, Color.FromArgb(240, 240, 240), Color.FromArgb(24, 24, 24), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        OutFile panned;
        Motion panRun;

        void PanTo(OutFile f)
        {
            if (f == panned) return;
            OutFile was = panned;
            panned = f;
            if (panRun != null) { panRun.Stop(); panRun = null; }
            if (was != null) Glide(was, 0, 700, Curve.Out);
            if (f != null) Glide(f, 1, 7000, Curve.Drift);
        }

        void Glide(OutFile f, double to, int ms, Func<double, double> curve)
        {
            double from = f.Pan;
            Motion m = Motion.Run(this, ms, curve, delegate(double t)
            {
                f.Pan = from + (to - from) * t;
                foreach (ChatItem it in Items) if (it.Files != null && it.Files.Contains(f)) { InvalidateItem(it); break; }
            }, null);
            if (f == panned) panRun = m;
        }
    }
}
