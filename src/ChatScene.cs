using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MinGent
{
    partial class ChatView
    {
        sealed class Seen
        {
            public int X, Y, W, H;
            public bool Open;
            public List<KeyValuePair<Rectangle, int>> Parts;
        }

        sealed class Mini { public Stage S; public Layer Body; public ChatItem It; public int Y, Moved; }

        [DllImport("user32.dll")] static extern bool ValidateRect(IntPtr w, IntPtr r);

        readonly Dictionary<ChatItem, Seen> seen = new Dictionary<ChatItem, Seen>();
        readonly List<Mini> minis = new List<Mini>();
        bool stir, posing, owed;
        ChatItem toggled;
        Stage playing;
        public bool Quiet;

        static bool Asking(ChatItem it) { return (it.Kind == ChatKind.Question || it.Kind == ChatKind.Permission) && it.Decision < 0; }

        void Remember()
        {
            seen.Clear();
            foreach (ChatItem it in Items)
            {
                if (it.Hidden) continue;
                Seen s = new Seen { X = ItemX(it), Y = it.Top - scrollY, W = ContentW - IndentOf(it), H = it.H, Open = Asking(it) };
                if (s.Open) s.Parts = new List<KeyValuePair<Rectangle, int>>(it.Buttons);
                seen[it] = s;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0F && (playing != null || Holding()))
            {
                ValidateRect(Handle, IntPtr.Zero);
                owed = true;
                return;
            }
            base.WndProc(ref m);
        }

        int heldAt;

        bool Holding()
        {
            if (!stir || Quiet || minis.Count == 0) { heldAt = 0; return false; }
            int now = Environment.TickCount;
            if (heldAt == 0)
            {
                heldAt = now == 0 ? 1 : now;
                Timer t = new Timer { Interval = 240 };
                t.Tick += delegate { t.Dispose(); Catch(); };
                t.Start();
            }
            return unchecked(now - heldAt) < 232;
        }

        void Catch()
        {
            if (!owed || playing != null || IsDisposed) return;
            owed = false;
            Refresh();
        }

        void EndScene() { if (playing != null) playing.End(); }

        void SceneOver()
        {
            playing = null;
            if (!owed || IsDisposed) return;
            owed = false;
            Refresh();
        }

        Bitmap Pose(int y, int h) { return Pose(new Rectangle(0, y, ClientSize.Width, h)); }

        Bitmap Pose(Rectangle r)
        {
            int w = Math.Max(1, ClientSize.Width), h = Math.Max(1, r.Height);
            Bitmap b;
            posing = true;
            try
            {
                b = Stage.Paint(w, h, delegate(Graphics g)
                {
                    Backdrop.Paint(g, th, new Rectangle(0, 0, w, h), Top + r.Y);
                    for (int i = 0; i < Items.Count; i++)
                    {
                        ChatItem it = Items[i];
                        int y = it.Top - scrollY;
                        if (it.Hidden || !Near(it, r.Y - UI.S(60), r.Bottom + UI.S(40))) continue;
                        System.Drawing.Drawing2D.GraphicsState s = g.Save();
                        try { PaintItem(g, it, i, ItemX(it), y - r.Y, ContentW - IndentOf(it), new Rectangle(0, 0, w, h)); }
                        finally { g.Restore(s); }
                    }
                });
            }
            finally { posing = false; }
            if (r.X == 0 && r.Width >= w) return b;
            using (b) return b.Clone(Rectangle.Intersect(new Rectangle(r.X, 0, Math.Max(1, r.Width), h), new Rectangle(0, 0, w, h)), PixelFormat.Format32bppPArgb);
        }

        public void Ground(Layer g, int w, int h, int top)
        {
            using (Bitmap b = Stage.Clear(8, h, delegate(Graphics q) { Backdrop.Paint(q, th, new Rectangle(0, 0, 8, h), top); })) g.Add(b, 0, 0).Sharp().Stretch(w / 8f, 1);
        }

        public void Edges(Layer g)
        {
            int w = ClientSize.Width, h = ClientSize.Height, band = UI.S(30), far = Math.Max(0, contentH - h);
            double up = Math.Min(1, scrollY / (double)band), down = Math.Min(1, (far - scrollY) / (double)band);
            if (up > 0.02) using (Bitmap b = Stage.Clear(8, band, delegate(Graphics q) { Relief.Fade(q, new Rectangle(0, 0, 8, band), th, Top, true, up); })) g.Add(b, 0, 0).Sharp().Stretch(w / 8f, 1);
            if (down > 0.02) using (Bitmap b = Stage.Clear(8, band, delegate(Graphics q) { Relief.Fade(q, new Rectangle(0, 0, 8, band), th, Top + h - band, false, down); })) g.Add(b, 0, h - band).Sharp().Stretch(w / 8f, 1);
            Rectangle t = ThumbRect();
            if (!t.IsEmpty) using (Bitmap b = Stage.Clear(t.Width, h, delegate(Graphics q) { q.TranslateTransform(-t.X, 0); PaintScrollbar(q); })) g.Add(b, t.X, 0);
        }

        bool Differs()
        {
            foreach (KeyValuePair<ChatItem, Seen> k in seen)
            {
                if (k.Value.Y >= ClientSize.Height || k.Value.Y + k.Value.H <= 0) continue;
                if (k.Key.Hidden || !Items.Contains(k.Key) || k.Key.Top - scrollY != k.Value.Y || k.Key.H != k.Value.H || k.Value.Open != Asking(k.Key)) return true;
            }
            foreach (ChatItem it in Items) if (!it.Hidden && !seen.ContainsKey(it) && it.Top - scrollY < ClientSize.Height && it.Top + it.H > scrollY && !(it.Streaming && it.Text.Length == 0)) return true;
            return false;
        }

        bool Act()
        {
            Form f = FindForm();
            Size v = ClientSize;
            heldAt = 0;
            if (f == null || v.Width < UI.S(120) || v.Height < UI.S(80) || !Stage.Possible(this) || !Differs()) { EndMinis(); return false; }
            Point o = f.PointToClient(PointToScreen(Point.Empty));
            Stage s = null;
            try
            {
                using (Bitmap old = Stage.Grab(f, new Rectangle(o, v)))
                {
                    s = Stage.Open(f);
                    if (s == null) return false;
                    Layer g = s.Top.Group().At(o.X, o.Y).Clip(new RectangleF(0, 0, v.Width, v.Height), 0, 0);
                    Ground(g, v.Width, v.Height, Top);
                    Compose(g, old, 0, null);
                    Edges(g);
                }
            }
            catch (Exception) { Compositor.Break(); return false; }
            playing = s;
            s.Play(SceneOver);
            if (playing != null) s.Settled();
            EndMinis();
            return true;
        }

        void Carry(Layer g, int from, int to, int d, int ms, int delay, Func<double, double> curve)
        {
            int h = ClientSize.Height, a = Math.Max(from, Math.Min(0, -d)), b = Math.Min(to, Math.Max(h, h - d));
            if (b <= a) return;
            using (Bitmap p = Pose(a, b - a)) g.Add(p, 0, a).Slide(0, a + d, 0, a, ms, delay, curve);
        }

        public void Compose(Layer g, Bitmap old, int drop, ChatItem skip)
        {
            int h = ClientSize.Height, w = ClientSize.Width;
            ChatItem fold = null, grown = null;
            foreach (KeyValuePair<ChatItem, Seen> k in seen) if (k.Value.Open && k.Key.Decision >= 0 && !k.Key.Hidden) fold = k.Key;
            List<ChatItem> fresh = new List<ChatItem>(), gone = new List<ChatItem>();
            foreach (ChatItem it in Items)
                if (!it.Hidden && !seen.ContainsKey(it)) { fresh.Add(it); if (it.Kind == ChatKind.Footer && it.Tiles != null && it.Files != null && Big(it)) grown = it; }
            foreach (ChatItem it in seen.Keys) if (it.Hidden || !Items.Contains(it)) gone.Add(it);
            int ms = grown != null ? 520 : fold != null ? 260 : 300, delay = fold != null ? 200 : 0;
            Func<double, double> curve = fold != null ? (Func<double, double>)Curve.Move : Curve.Out;
            bool closing = toggled != null && !toggled.Expanded, opening = toggled != null && toggled.Expanded;
            List<Rectangle> cards = new List<Rectangle>();
            if (gone.Count > 0 && old != null)
            {
                List<Seen> rows = gone.ConvertAll<Seen>(delegate(ChatItem x) { return seen[x]; });
                rows.Sort(delegate(Seen a, Seen b) { return a.Y.CompareTo(b.Y); });
                int n = 0;
                while (n < rows.Count)
                {
                    int top = rows[n].Y, low = rows[n].Y + rows[n].H, k = n + 1;
                    while (k < rows.Count && rows[k].Y <= low + UI.S(30) && !Between(low, rows[k].Y)) { low = rows[k].Y + rows[k].H; k++; }
                    bool whole = n == 0 && k == rows.Count;
                    n = k;
                    top = Math.Max(0, top);
                    low = Math.Min(h, low);
                    if (low <= top) continue;
                    if (low - top >= UI.S(56) && !(closing && whole))
                    {
                        cards.Add(Rectangle.FromLTRB(0, Math.Max(0, top - UI.S(22)), w, Math.Min(Math.Min(h, old.Height), low + UI.S(30))));
                        delay = Math.Max(delay, 90);
                        continue;
                    }
                    using (Bitmap p = old.Clone(new Rectangle(0, top, w, low - top), PixelFormat.Format32bppPArgb))
                    {
                        Layer l = g.Add(p, 0, top + drop);
                        if (closing && whole) l.Clip(new RectangleF(0, 0, w, low - top), 0, 0).ClipEdge('b', low - top, 0, ms, delay, curve);
                        else l.Fade(1, 0, 110, 0, Curve.Out);
                    }
                }
            }
            Dictionary<ChatItem, int> push = new Dictionary<ChatItem, int>();
            int flow = 0;
            int from = 0, to = 0, shift = 0, last = int.MinValue;
            bool run = false;
            List<ChatItem> list = Items.FindAll(delegate(ChatItem x) { return !x.Hidden; });
            for (int i = 0; i <= list.Count; i++)
            {
                ChatItem it = i < list.Count ? list[i] : null;
                Seen was = null;
                bool stays = it != null && it != fold && seen.TryGetValue(it, out was) && was.H == it.H;
                int y = it != null ? it.Top - scrollY : 0, d = stays ? was.Y + drop - y : 0;
                if (stays) flow = d; else if (it != null) push[it] = flow;
                if (run && (!stays || d != shift))
                {
                    Carry(g, from, it != null ? Math.Min(to + UI.S(24), Math.Max(to, (to + y) / 2)) : to + UI.S(24), shift, ms, delay, curve);
                    run = false;
                }
                if (stays)
                {
                    if (!run) { from = last == int.MinValue ? y - UI.S(20) : Math.Max(y - UI.S(20), (last + y) / 2); shift = d; run = true; }
                    to = y + it.H;
                }
                if (it != null) last = y + it.H;
            }
            foreach (KeyValuePair<ChatItem, Seen> k in seen)
            {
                ChatItem it = k.Key;
                if (it == fold || it.Hidden || k.Value.H == it.H || !Items.Contains(it)) continue;
                if (it.Tray != null && !seen.ContainsKey(it.Tray) && it.Md != null && it.Md.Rooms.Count > 0) { Open(g, it, k.Value.Y + drop, it.Tray == grown ? 520 : 420); continue; }
                int y = it.Top - scrollY, y0 = k.Value.Y + drop, full = Math.Max(it.H, k.Value.H);
                bool less = it.H < k.Value.H;
                int a = Math.Max(0, less ? -k.Value.Y : -Math.Max(y, y0)), b = Math.Min(full, less ? h - k.Value.Y : h - Math.Min(y, y0));
                if (b <= a) continue;
                Bitmap p = less && old != null ? old.Clone(new Rectangle(0, k.Value.Y + a, w, b - a), PixelFormat.Format32bppPArgb) : Pose(y + a, b - a);
                using (p) g.Add(p, 0, 0).Slide(0, y0 + a, 0, y + a, ms, delay, curve).Clip(new RectangleF(0, 0, w, b - a), 0, 0).ClipEdge('b', k.Value.H - a, it.H - a, ms, delay, curve);
            }
            if (opening && toggled.Kind == ChatKind.Activity && fresh.Count > 0) Unroll(g, fresh, ms);
            else foreach (ChatItem it in fresh)
                {
                    int p;
                    if (it == skip || it.Host != null && it.H == 0) continue;
                    Layer with = push.TryGetValue(it, out p) && p != 0 && Math.Abs(p) < 2 * h ? g.Group().Slide(0, p, 0, 0, ms, delay, curve) : g;
                    Come(with, it, it == grown && it.Host == null, fold != null ? 460 : cards.Count > 0 ? 80 : 0);
                }
            foreach (Rectangle r in cards) using (Bitmap p = old.Clone(r, PixelFormat.Format32bppPArgb)) g.Add(p, 0, r.Y + drop).Fade(1, 0, 130, 0, Curve.Out);
            if (fold != null && old != null) Fold(g, fold, old, drop);
        }

        bool Between(int from, int to)
        {
            foreach (KeyValuePair<ChatItem, Seen> k in seen) if (!k.Key.Hidden && k.Value.Y >= from && k.Value.Y + k.Value.H <= to && Items.Contains(k.Key)) return true;
            return false;
        }

        void Unroll(Layer g, List<ChatItem> rows, int ms)
        {
            int top = int.MaxValue, low = int.MinValue, h = ClientSize.Height, w = ClientSize.Width;
            foreach (ChatItem it in rows) { top = Math.Min(top, it.Top - scrollY); low = Math.Max(low, it.Top + it.H - scrollY); }
            Layer box = g.Group().Clip(new RectangleF(0, top, w, low - top), 0, 0).ClipEdge('b', top, low, ms, 0, Curve.Out);
            int n = 0;
            foreach (ChatItem it in rows)
            {
                int y = it.Top - scrollY, a = Math.Max(0, -y), b = Math.Min(it.H, h - y);
                if (b <= a) continue;
                int wait = 40 + 30 * Math.Min(n++, 14);
                using (Bitmap p = Pose(y + a, b - a)) box.Add(p, 0, 0).Slide(0, y + a - UI.S(6), 0, y + a, 220, wait, Curve.Out).Fade(0, 1, 220, wait, Curve.Out);
            }
        }

        List<KeyValuePair<Rectangle, int>> CardParts(ChatItem it)
        {
            List<KeyValuePair<Rectangle, int>> l = it.Buttons.FindAll(delegate(KeyValuePair<Rectangle, int> k) { return k.Value >= BtnOption || k.Value == BtnAnswer || k.Value == BtnAllow || k.Value == BtnAlways || k.Value == BtnDeny; });
            l.Sort(delegate(KeyValuePair<Rectangle, int> a, KeyValuePair<Rectangle, int> b) { return a.Key.Y != b.Key.Y ? a.Key.Y.CompareTo(b.Key.Y) : a.Key.X.CompareTo(b.Key.X); });
            return l;
        }

        void Come(Layer g, ChatItem it, bool grows, int wait)
        {
            int y = it.Top - scrollY, h = ClientSize.Height, x = ItemX(it);
            if (y >= h || y + it.H <= 0 || (it.Streaming && it.Text.Trim().Length == 0)) return;
            if (grows) { Grow(g, it, x, y); return; }
            if (Asking(it))
            {
                int above = UI.S(6), below = UI.S(40);
                Layer c = g.Group().Slide(0, -UI.S(6), 0, 0, 240, wait, Curve.Out).Scale(0.97, 1, x + UI.S(16), y, 240, wait, Curve.Out).Fade(0, 1, 240, wait, Curve.Out);
                cardParts = CardBare;
                try { using (Bitmap p = Pose(y - above, it.H + above + below)) c.Add(p, 0, y - above); }
                finally { cardParts = CardWhole; }
                int n = 0;
                foreach (KeyValuePair<Rectangle, int> k in CardParts(it))
                {
                    Rectangle r = k.Key;
                    r.Offset(0, y);
                    int late = wait + 70 + 35 * n++;
                    using (Bitmap p = Pose(r)) c.Add(p, r.X, r.Y).Slide(r.X, r.Y + UI.S(8), r.X, r.Y, 240, late, Curve.Out).Fade(0, 1, 240, late, Curve.Out);
                }
                return;
            }
            int a = Math.Max(-UI.S(8), -y), b = Math.Min(it.H + UI.S(20), h - y);
            if (it.Kind == ChatKind.User)
            {
                float cx = x + it.BubbleOff + it.BubbleW / 2f, cy = y + (it.H - UserRowH) / 2f;
                using (Bitmap p = Pose(y + a, b - a)) g.Group().Scale(0.96, 1, cx, cy, 260, wait, Curve.Out).Fade(0, 1, 260, wait, Curve.Out).Add(p, 0, y + a);
                return;
            }
            using (Bitmap p = Pose(y + a, b - a)) g.Add(p, 0, 0).Slide(0, y + a + UI.S(8), 0, y + a, 240, wait, Curve.Out).Fade(0, 1, 240, wait, Curve.Out);
        }

        void Open(Layer g, ChatItem it, int was, int ms)
        {
            int y = it.Top - scrollY, h = ClientSize.Height, w = ClientSize.Width, gap = (int)(fonts.LineH * 0.55), from = 0, lower = 0;
            List<Rectangle> rooms = new List<Rectangle>(it.Md.Rooms);
            for (int k = 0; k <= rooms.Count; k++)
            {
                int to = k < rooms.Count ? rooms[k].Y : it.H, a = Math.Max(from, Math.Min(-y, lower - was)), b = Math.Min(to, Math.Max(h - y, h + lower - was));
                if (b > a) using (Bitmap p = Pose(y + a, b - a)) g.Add(p, 0, 0).Slide(0, was + a - lower, 0, y + a, ms, 0, Curve.Move);
                if (k == rooms.Count) break;
                Rectangle r = rooms[k];
                a = Math.Max(r.Y, -y); b = Math.Min(r.Bottom, h - y);
                if (b > a) using (Bitmap p = Pose(y + a, b - a)) g.Add(p, 0, 0).Slide(0, was + a - lower, 0, y + a, ms, 0, Curve.Move).Fade(0, 1, ms / 2, 40, Curve.Out).Clip(new RectangleF(0, 0, w, b - a), 0, 0).ClipEdge('b', 1, b - a, ms, 0, Curve.Move);
                from = r.Bottom;
                lower += r.Height + gap;
            }
        }

        void Grow(Layer g, ChatItem it, int x, int y)
        {
            int pad = Relief.Reach(Relief.Card), round = UI.S(16);
            Rectangle r = it.Tiles[it.Tiles.FindIndex(delegate(Rectangle t) { return !t.IsEmpty; })];
            r.Offset(x, y);
            Layer c = g.Group().Scale(0.95, 1, r.X + UI.S(24), r.Y, 520, 0, Curve.Out).Fade(0, 1, 520, 0, Curve.Out);
            using (Bitmap s = Stage.Clear(r.Width + 2 * pad, r.Height + 2 * pad, delegate(Graphics q) { Relief.Shadow(q, new Rectangle(pad, pad, r.Width, r.Height), round, th, Relief.Card); }))
                c.Add(s, r.X - pad, r.Y - pad).Fade(0, 1, 220, 300, Curve.Out);
            using (Bitmap p = Pose(r)) c.Add(p, r.X, r.Y).Clip(new RectangleF(0, 0, r.Width, r.Height), round, round).ClipEdge('b', 1, r.Height, 520, 0, Curve.Out);
            int low = y + it.H;
            if (low > r.Bottom + UI.S(2)) using (Bitmap p = Pose(r.Bottom + UI.S(2), low - r.Bottom)) g.Add(p, 0, r.Bottom + UI.S(2)).Fade(0, 1, 260, 260, Curve.Out);
        }

        void Fold(Layer g, ChatItem it, Bitmap old, int drop)
        {
            Seen s = seen[it];
            int y0 = Math.Max(0, s.Y), y1 = Math.Min(ClientSize.Height, s.Y + s.H), round = UI.S(18);
            if (y1 > y0)
                using (Bitmap p = old.Clone(new Rectangle(s.X, y0, Math.Min(s.W, old.Width - s.X), y1 - y0), PixelFormat.Format32bppPArgb))
                {
                    int pad = Relief.Reach(Relief.Card);
                    using (Bitmap b = Stage.Clear(s.W + 2 * pad, s.H + 2 * pad, delegate(Graphics q) { Relief.Shadow(q, new Rectangle(pad, pad, s.W, s.H), round, th, Relief.Card); }))
                        g.Add(b, s.X - pad, s.Y + drop - pad).Fade(1, 0, 180, 40, Curve.Out);
                    Layer c = g.Group().Clip(new RectangleF(s.X, s.Y + drop, s.W, s.H), round, round).ClipEdge('b', s.Y + drop + s.H, s.Y + drop + StepRow, 260, 200, Curve.Move).Fade(1, 0, 260, 200, Curve.Move);
                    c.Add(p, s.X, y0 + drop);
                    int chosen = it.Kind == ChatKind.Permission ? AnswerIds[Math.Max(0, Math.Min(2, it.Decision))] : it.Decision >= 2 ? -1 : it.Picked >= 0 ? BtnOption + it.Picked : BtnAnswer;
                    int first = s.H;
                    Rectangle pick = Rectangle.Empty;
                    foreach (KeyValuePair<Rectangle, int> k in s.Parts)
                    {
                        if (k.Value == BtnExpand || k.Value == BtnAnswerSend) continue;
                        first = Math.Min(first, k.Key.Y);
                        if (k.Value == chosen) { pick = k.Key; continue; }
                        c.Plain(new Rectangle(k.Key.X, k.Key.Y + s.Y + drop, k.Key.Width, k.Key.Height), CardBack).Fade(0, 1, 120, 0, Curve.Out);
                    }
                    c.Plain(new Rectangle(s.X + UI.S(8), s.Y + drop + UI.S(6), s.W - UI.S(16), Math.Max(1, first - UI.S(8))), CardBack).Fade(0, 1, 120, 0, Curve.Out);
                    if (!pick.IsEmpty && it.Kind != ChatKind.Permission && !it.Question.Wait)
                        using (Bitmap b = Stage.Paint(pick.Width, pick.Height, delegate(Graphics q)
                        {
                            q.Clear(CardBack);
                            PaintOption(q, new Rectangle(0, 0, pick.Width, pick.Height), null, it.Text, 1, true);
                        }))
                            c.Add(b, pick.X, pick.Y + s.Y + drop).Fade(0, 1, 120, 0, Curve.Out);
                }
            int y = it.Top - scrollY;
            if (it.Hidden || y >= ClientSize.Height || y + it.H <= 0) return;
            using (Bitmap p = Pose(y, it.H)) g.Add(p, 0, 0).Slide(0, y + UI.S(6), 0, y, 200, 460, Curve.Out).Fade(0, 1, 200, 460, Curve.Out);
        }

        Motion scrolling, arriving;
        int scrollGoal;

        void Glide(int goal, int ms)
        {
            if (scrolling != null && goal == scrollGoal && ms > 0) return;
            if (scrolling != null) { scrolling.Stop(); scrolling = null; }
            scrollGoal = goal;
            int from = scrollY;
            if (ms <= 0 || playing != null || Math.Abs(goal - from) < 2 || Math.Abs(goal - from) > 2 * ClientSize.Height || !Motion.Allowed(this))
            {
                if (scrollY != goal) { scrollY = goal; PositionEditor(); Invalidate(); RefreshHover(); }
                return;
            }
            scrolling = Motion.Run(this, ms, Curve.Out, delegate(double t)
            {
                int at = Math.Max(0, Math.Min(Math.Max(0, contentH - ClientSize.Height), from + (int)Math.Round((goal - from) * t)));
                if (at == scrollY) return;
                scrollY = at;
                PositionEditor();
                Invalidate();
            }, delegate { scrolling = null; RefreshHover(); });
        }

        void Arrive(ChatItem it)
        {
            if (it.Arrives == null && (!it.Streaming || it.Group != null || !Motion.Allowed(this))) return;
            if (it.Arrives == null) it.Arrives = new Arrivals();
            it.Arrives.Add(it.Md);
            if (arriving != null) return;
            arriving = Motion.Run(this, 1000000, Curve.Flat, delegate
            {
                bool any = false;
                foreach (ChatItem x in Items)
                {
                    if (x.Arrives == null) continue;
                    bool more = x.Arrives.Step() | (x.Md != null && Charts.Moving(x.Md));
                    any |= more;
                    if (!more && !x.Streaming) x.Arrives = null;
                    if (x.Md == null || x.Hidden) continue;
                    int n = 0, top = x.Md.Height;
                    foreach (DrawOp op in x.Md.Ops) { if (op.Kind == DrawOp.KGraph && op.Card.Moving) { top = op.R.Y; break; } n += Arrivals.Count(op); if (x.Arrives != null && n > x.Arrives.Settled) { top = op.R.Y; break; } }
                    int y = x.Top - scrollY + Math.Max(0, top - UI.S(40));
                    Invalidate(new Rectangle(0, y, ClientSize.Width, Math.Max(UI.S(60), x.Top - scrollY + x.H - y + UI.S(8))));
                }
                if (any || arriving == null) return;
                arriving.Stop();
                arriving = null;
            }, null);
        }

        void EndMinis() { foreach (Mini m in minis.ToArray()) m.S.End(); }

        void FollowMinis()
        {
            bool any = false;
            foreach (Mini m in minis)
            {
                int d = m.It.Top - scrollY - m.Y;
                if (d == m.Moved) continue;
                m.Moved = d;
                m.Body.At(0, d);
                any = true;
            }
            if (any) try { Compositor.Device.Commit(); } catch (Exception) { }
        }

        void Small(ChatItem it, Rectangle patch, Action<Layer> build)
        {
            Form f = FindForm();
            if (f == null || playing != null || Quiet || !Stage.Possible(this) || patch.Bottom <= 0 || patch.Y >= ClientSize.Height || patch.Width <= 0) return;
            Stage s = Stage.Open(f);
            if (s == null) return;
            Mini m = new Mini { S = s, It = it, Y = it.Top - scrollY };
            try
            {
                Point o = f.PointToClient(PointToScreen(Point.Empty));
                m.Body = s.Top.Group().At(o.X, o.Y).Clip(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 0, 0).Group();
                using (Bitmap b = Stage.Clear(8, patch.Height, delegate(Graphics q) { Backdrop.Paint(q, th, new Rectangle(0, 0, 8, patch.Height), Top + patch.Y); })) m.Body.Add(b, patch.X, patch.Y).Sharp().Stretch(patch.Width / 8f, 1);
                build(m.Body);
            }
            catch (Exception) { Compositor.Break(); return; }
            minis.Add(m);
            s.Play(delegate { minis.Remove(m); if (minis.Count == 0 && stir) Catch(); });
        }

        int RollH { get { return Math.Max(UI.S(26), fonts.StatusH + UI.S(4)); } }

        void Roll(ChatItem a, string was, string now, string time)
        {
            int h = RollH, x = ItemX(a) + Seat, y = a.Top - scrollY + (LineRow - h) / 2, up = (int)Math.Round(h * 0.9);
            using (Graphics g = CreateGraphics())
            {
                int marks = Marks(a).Count, n, m, tw = Wide(g, time, fonts.Time), w0 = was == null ? 0 : LineWide(g, a, was, tw, marks, out n, out m), w1 = LineWide(g, a, now, tw, marks, out n, out m), room = ContentW - IndentOf(a) - Seat, gap = UI.S(10);
                Color ink = th.Fore;
                Rectangle patch = new Rectangle(x, y, Math.Min(room, Math.Max(w0, w1) + gap + tw + UI.S(4)), h);
                Small(a, patch, delegate(Layer body)
                {
                    Layer clip = body.Group().Clip(new RectangleF(x, y, w0 > 0 ? w0 : w1, h), 0, 0);
                    if (w0 > 0) clip.ClipEdge('r', x + w0, x + w1, 240, 0, Curve.Out);
                    if (w0 > 0) using (Bitmap b = Stage.Ink(w0, h, ink, delegate(Graphics q) { TextRenderer.DrawText(q, was, fonts.Status, new Rectangle(0, 0, w0, h), Color.White, OneLine); }))
                        clip.Add(b, x, y).Slide(x, y, x, y - up, 190, 0, Curve.Out).Fade(1, 0, 190, 0, Curve.Out);
                    using (Bitmap b = Stage.Ink(w1, h, ink, delegate(Graphics q) { TextRenderer.DrawText(q, now, fonts.Status, new Rectangle(0, 0, w1, h), Color.White, OneLine); }))
                        clip.Add(b, x, y).Slide(x, y + up, x, y, 260, w0 > 0 ? 50 : 0, Curve.Out).Fade(0, 1, 260, w0 > 0 ? 50 : 0, Curve.Out);
                    if (tw > 0) using (Bitmap b = Stage.Ink(tw + UI.S(2), h, th.ChromeDim, delegate(Graphics q) { TextRenderer.DrawText(q, time, fonts.Time, new Rectangle(0, UI.S(1), tw + UI.S(2), h), Color.White, OneLine); }))
                        body.Add(b, 0, 0).Slide(x + (w0 > 0 ? w0 : w1) + gap, y, x + w1 + gap, y, 240, 0, Curve.Out);
                });
            }
        }

        void Pop(ChatItem a, string icon)
        {
            Rectangle r = MarkAt(0, ItemX(a), a.Top - scrollY, ContentW - IndentOf(a));
            int s = r.Width + UI.S(4);
            Rectangle at = new Rectangle(r.X - UI.S(2), r.Y + (r.Height - s) / 2, s, s);
            Small(a, at, delegate(Layer body)
            {
                using (Bitmap b = Stage.Clear(s, s, delegate(Graphics q) { Glyphs.Draw(icon, q, new Rectangle(0, 0, s, s), th.ChromeFore); }))
                    body.Group().Slide(0, UI.S(5), 0, 0, 260, 0, Curve.Out).Scale(0.6, 1, at.X + s / 2f, at.Y + s / 2f, 260, 0, Curve.Out).Fade(0, 1, 260, 0, Curve.Out).Add(b, at.X, at.Y);
            });
        }

        void Hop(ChatItem a)
        {
            int s = UI.S(32), rise = UI.S(9);
            Rectangle at = new Rectangle(ItemX(a), a.Top - scrollY + (LineRow - s) / 2, s, s);
            Small(a, new Rectangle(at.X, at.Y, s, s), delegate(Layer body)
            {
                using (Bitmap b = Stage.Clear(s, s, delegate(Graphics q) { Cat.Draw(q, new Rectangle(0, 0, s, s), th, Mood.Happy); }))
                    body.Add(b, at.X, at.Y).Path(delegate(double t)
                    {
                        double e = Curve.Out(t);
                        return new PointF(at.X, (float)(at.Y - rise * (e < 0.4 ? e / 0.4 : 1 - (e - 0.4) / 0.6)));
                    }, 420, 0);
            });
        }

        bool Folds()
        {
            foreach (KeyValuePair<ChatItem, Seen> k in seen) if (k.Value.Open && k.Key.Decision >= 0 && !k.Key.Hidden) return true;
            return false;
        }

        public void Settle(ChatItem line)
        {
            line.Said = LineText(line);
            line.SaidAt = Environment.TickCount;
        }

        void Turn(ChatItem a)
        {
            if (a.Kind != ChatKind.Activity || a.Hidden || a.Label.Length > 0) return;
            bool ends = !a.Running && a.Said != null && a.JoyTill == 0;
            if (!a.Running && !ends) return;
            if (Quiet && a.Said != null || stir && Folds()) return;
            string want = LineText(a);
            int now = Environment.TickCount;
            List<string> marks = Marks(a);
            if (marks.Count > a.MarkCount) { a.MarkCount = marks.Count; InvalidateItem(a); Pop(a, marks[marks.Count - 1]); }
            if (want != a.Said && (ends || a.Said == null || unchecked(now - a.SaidAt) >= 700))
            {
                string was = a.Said;
                a.Said = want;
                a.SaidAt = now;
                InvalidateItem(a);
                if (!Quiet && playing == null) Roll(a, was, want, LineTime(a));
            }
            if (!ends) return;
            a.Rest = -1;
            Mood rest = Resting(a);
            bool glad = !a.Part && rest != Mood.Bored && rest != Mood.Sorry && rest != Mood.Waiting;
            a.JoyTill = glad ? now + Joy : now - 1;
            if (a.JoyTill == 0) a.JoyTill = 1;
            if (!glad) return;
            if (rest == Mood.Cool && moving) Motion.Run(this, 1000, Curve.Flat, delegate { if (!IsDisposed) InvalidateItem(a); }, delegate { });
            else Hop(a);
            Timer t = new Timer { Interval = 2650 };
            t.Tick += delegate { t.Dispose(); if (!IsDisposed) InvalidateItem(a); };
            t.Start();
        }
    }
}
