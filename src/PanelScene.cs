using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace MinGent
{
    partial class AiPanel
    {
        static Bitmap Part(Bitmap b, Rectangle r) { return b.Clone(Rectangle.Intersect(r, new Rectangle(0, 0, b.Width, b.Height)), PixelFormat.Format32bppPArgb); }

        static PointF Between(PointF a, PointF b, double t) { return new PointF((float)(a.X + (b.X - a.X) * t), (float)(a.Y + (b.Y - a.Y) * t)); }

        void Transit(Action change, bool sending)
        {
            Form f = FindForm();
            bool was = EmptyLayout;
            if (holding || f == null || !IsHandleCreated || !Visible || th.HighContrast || Width < UI.S(200) || !Stage.Possible(this)) { InOneGo(change); return; }
            Stage.EndAll(f);
            Point o = f.PointToClient(PointToScreen(Point.Empty));
            Rectangle all = new Rectangle(o, ClientSize), box = composer.Bounds, bot = chat.BotAt, title = chat.TitleAt;
            Point text = new Point(composer.Left + composer.Box.Left, composer.Top + composer.Box.Top);
            bot.Offset(0, chat.Top);
            title.Offset(0, chat.Top);
            Stage cover = Stage.Open(f);
            if (cover == null) { InOneGo(change); return; }
            Native.PaintNow(this);
            Bitmap old = Stage.Grab(f, all), now = null;
            cover.Top.Add(old, all.X, all.Y);
            if (!cover.Show()) { old.Dispose(); InOneGo(change); return; }
            cover.Settled();
            int count = chat.Items.Count;
            ChatItem last = chat.LastUserItem();
            chat.Quiet = true;
            Stage s = null;
            Exception failed = null;
            try
            {
                holding = true;
                try { change(); PerformLayout(); }
                catch (Exception ex) { failed = ex; }
                finally { holding = false; }
                Native.PaintNow(this);
                ChatItem said = chat.LastUserItem();
                if (!sending || said == last || chat.Items.Count <= count) said = null;
                if (failed != null) s = null;
                else if (was || !EmptyLayout)
                {
                    now = Stage.Grab(f, all);
                    s = Stage.Open(f);
                    if (s != null) Build(s.Top.Group().At(o.X, o.Y).Clip(new RectangleF(0, 0, Width, Height), 0, 0), old, now, was, said, box, text, bot, title);
                }
                else
                {
                    now = Stage.Grab(f, all);
                    s = Stage.Open(f);
                    if (s != null) Back(s.Top.Group().At(o.X, o.Y).Clip(new RectangleF(0, 0, Width, Height), 0, 0), old, now, box);
                }
            }
            catch (System.Runtime.InteropServices.COMException) { Compositor.Break(); s = null; }
            catch (Exception ex) { Program.LogError(ex); if (s != null) s.End(); s = null; }
            finally
            {
                old.Dispose();
                if (now != null) now.Dispose();
                if (s == null) { chat.Quiet = false; cover.End(); }
            }
            if (failed != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failed).Throw();
            if (s == null) return;
            s.Play(chat.Settle);
            cover.End();
        }

        void Composing(Layer g, Bitmap now, int from, int ms, int delay, bool hide)
        {
            Rectangle b = composer.Bounds, card = new Rectangle(0, 0, b.Width, composer.CardHeight);
            int pad = Relief.Reach(Relief.Box);
            Layer l = g.Group();
            using (Bitmap s = Stage.Clear(card.Width + 2 * pad, card.Height + 2 * pad, delegate(Graphics q) { Relief.Shadow(q, new Rectangle(pad, pad, card.Width, card.Height), composer.Radius, th, Relief.Box); })) l.Add(s, b.X - pad, b.Y - pad);
            using (Bitmap p = Part(now, b)) l.Add(p, b.X, b.Y);
            if (hide)
            {
                Rectangle t = composer.Box.Bounds;
                t.Offset(b.Location);
                using (Bitmap p = Stage.Clear(8, t.Height, delegate(Graphics q)
                {
                    for (int y = 0; y < t.Height; y++) using (Pen pen = new Pen(Theme.Blend(th.InputTop, th.InputBack, (composer.Box.Top + y) / (double)Math.Max(1, card.Height)))) q.DrawLine(pen, 0, y, 8, y);
                }))
                    l.Add(p, t.X, t.Y).Sharp().Stretch(t.Width / 8f, 1).Fade(1, 0, 180, 160, Curve.Ease);
            }
            if (from != b.Y) l.Slide(0, from - b.Y, 0, 0, ms, delay, Curve.Move);
        }

        bool swelling;

        void Swell(Action change)
        {
            Form f = FindForm();
            if (holding || swelling || f == null || !IsHandleCreated || !Visible || th.HighContrast || Width < UI.S(200) || !Stage.Possible(this)) { change(); return; }
            Stage.EndAll(f);
            Point o = f.PointToClient(PointToScreen(Point.Empty));
            Rectangle all = new Rectangle(o, ClientSize), was = new Rectangle(composer.Left, composer.Top, composer.Width, composer.CardHeight), bot = chat.BotAt;
            Stage cover = Stage.Open(f), s = null;
            if (cover == null) { change(); return; }
            Bitmap old = Stage.Grab(f, all), now = null;
            Layer lid = cover.Top.Add(old, all.X, all.Y);
            if (!cover.Show()) { old.Dispose(); change(); return; }
            cover.Settled();
            swelling = composer.Held = true;
            Exception failed = null;
            try
            {
                try { change(); PerformLayout(); }
                catch (Exception ex) { failed = ex; }
                if (failed == null && composer.CardHeight != was.Height)
                {
                    Native.PaintNow(this);
                    now = Stage.Grab(f, all);
                    s = Stage.Open(f);
                    if (s != null) Reshape(s.Top.Group().At(o.X, o.Y).Clip(new RectangleF(0, 0, Width, Height), 0, 0), old, now, was, bot);
                }
            }
            catch (System.Runtime.InteropServices.COMException) { Compositor.Break(); s = null; }
            catch (Exception ex) { Program.LogError(ex); if (s != null) s.End(); s = null; }
            finally
            {
                old.Dispose();
                if (now != null) now.Dispose();
                swelling = false;
                if (s == null)
                {
                    composer.Held = false;
                    if (failed == null) { Native.PaintNow(this); lid.Fade(1, 0, 150, 0, Curve.Ease); cover.Play(); }
                    else cover.End();
                }
            }
            if (failed != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failed).Throw();
            if (s == null) { composer.Sound.Begin(); return; }
            double begun = Motion.Now;
            s.Play(delegate { composer.Held = false; composer.Sound.Begin(composer.Sound.Talk ? Math.Max(0, Motion.Now - begun - 110) : 0); });
            cover.End();
        }

        void Reshape(Layer g, Bitmap old, Bitmap now, Rectangle a, Rectangle bot)
        {
            const int ms = 300;
            Rectangle b = new Rectangle(composer.Left, composer.Top, composer.Width, composer.CardHeight), under = new Rectangle(b.X, b.Bottom, b.Width, Math.Max(1, composer.Bottom - b.Bottom));
            int r = composer.Radius, pad = Relief.Reach(Relief.Box), top = Math.Min(a.Y, b.Y), end = Math.Max(a.Bottom, b.Bottom), low = a.Bottom - b.Bottom;
            chat.Ground(g, Width, Height, 0);
            Header(g, now);
            if (EmptyLayout)
            {
                Rectangle face = chat.BotAt, title = chat.TitleAt;
                int up = bot.IsEmpty || face.IsEmpty ? 0 : bot.Y - face.Y;
                face.Offset(0, chat.Top);
                title.Offset(0, chat.Top);
                foreach (Rectangle k in new[] { face, title })
                    if (!k.IsEmpty) using (Bitmap p = Part(now, k)) g.Add(p, 0, 0).Slide(k.X, k.Y + up, k.X, k.Y, ms, 0, Curve.Move);
                Rectangle rest = new Rectangle(0, composer.Bottom + 1, Width, Math.Max(0, Height - composer.Bottom - 1));
                if (rest.Height > 1) using (Bitmap p = Part(now, rest)) g.Add(p, 0, 0).Slide(0, rest.Y + low, 0, rest.Y, ms, 0, Curve.Move);
            }
            else using (Bitmap p = Part(now, chat.Bounds)) g.Group().At(0, chat.Top).Clip(new RectangleF(0, 0, chat.Width, Math.Max(1, end - chat.Top)), 0, 0).Add(p, 0, 0).Slide(0, a.Y - b.Y, 0, 0, ms, 0, Curve.Move);
            foreach (Rectangle k in new[] { a, b })
            {
                Rectangle card = k;
                using (Bitmap p = Stage.Clear(card.Width + 2 * pad, card.Height + 2 * pad, delegate(Graphics q) { Relief.Shadow(q, new Rectangle(pad, pad, card.Width, card.Height), r, th, Relief.Box); }))
                    g.Group().Clip(new RectangleF(0, Math.Min(a.Y, b.Y), Width, end + pad - top), 0, 0).ClipEdge('t', a.Y + r, b.Y + r, ms, 0, Curve.Move).ClipEdge('b', a.Bottom + pad, b.Bottom + pad, ms, 0, Curve.Move)
                        .Add(p, card.X - pad, card.Y - pad).Fade(card == a ? 1 : 0, card == a ? 0 : 1, ms, 0, Curve.Ease);
            }
            using (Bitmap p = Part(now, under)) g.Add(p, 0, 0).Slide(under.X, under.Y + low, under.X, under.Y, ms, 0, Curve.Move);
            Layer c = g.Group().Clip(new RectangleF(b.X, b.Y, b.Width, b.Height), r, r).ClipEdge('t', a.Y, b.Y, ms, 0, Curve.Move).ClipEdge('b', a.Bottom, b.Bottom, ms, 0, Curve.Move);
            c.Plain(new Rectangle(b.X, top, b.Width, end - top), th.InputBack);
            using (Bitmap p = Part(now, b)) c.Add(p, 0, 0).Slide(b.X, b.Y + low, b.X, b.Y, ms, 0, Curve.Move).Fade(0, 1, 170, 90, Curve.Ease);
            using (Bitmap p = Part(old, a)) c.Add(p, 0, 0).Slide(a.X, a.Y, a.X, a.Y - low, ms, 0, Curve.Move).Fade(1, 0, 150, 0, Curve.Ease);
            if (!composer.Sound.Talk || !composer.Sound.Visible) return;
            Rectangle at;
            using (Bitmap p = composer.Sound.Portrait(out at))
            {
                at.Offset(composer.Sound.Left + composer.Left, composer.Sound.Top + composer.Top);
                g.Group().Scale(0.62, 1, at.X + at.Width / 2f, at.Y + at.Height * 0.6f, 300, 110, Curve.Out).Fade(0, 1, 140, 110, Curve.Ease).Add(p, at.X, at.Y);
            }
        }

        void Header(Layer g, Bitmap now) { using (Bitmap p = Part(now, new Rectangle(0, 0, Width, HeaderH))) g.Add(p, 0, 0); }

        void Build(Layer g, Bitmap old, Bitmap now, bool was, ChatItem said, Rectangle box, Point text, Rectangle bot, Rectangle title)
        {
            int w = Width, h = Height;
            chat.Ground(g, w, h, 0);
            Header(g, now);
            Layer view = g.Group().At(0, chat.Top).Clip(new RectangleF(0, 0, chat.Width, chat.Height), 0, 0);
            if (was)
            {
                if (!title.IsEmpty) using (Bitmap p = Part(old, title)) g.Add(p, 0, 0).Slide(title.X, title.Y, title.X, title.Y - UI.S(14), 170, 0, Curve.Out).Fade(1, 0, 170, 0, Curve.Out);
                Rectangle under = new Rectangle(0, box.Bottom + 1, w, Math.Max(0, h - box.Bottom - 1));
                if (under.Height > 1) using (Bitmap p = Part(old, under)) g.Add(p, under.X, under.Y).Fade(1, 0, 140, 0, Curve.Out);
                if (said == null)
                {
                    if (!bot.IsEmpty) using (Bitmap p = Part(old, bot)) g.Add(p, bot.X, bot.Y).Fade(1, 0, 140, 0, Curve.Out);
                    using (Bitmap p = Part(now, chat.Bounds)) view.Add(p, 0, 0).Fade(0, 1, 260, 120, Curve.Out);
                }
            }
            else if (said != null)
            {
                using (Bitmap p = Part(old, chat.Bounds)) chat.Compose(view, p, 0, said);
                chat.Edges(view);
            }
            else
            {
                using (Bitmap p = Part(old, chat.Bounds)) view.Add(p, 0, 0).Fade(1, 0, 90, 0, Curve.Ease);
                using (Bitmap p = Part(now, chat.Bounds)) view.Add(p, 0, 0).Fade(0, 1, 150, 40, Curve.Ease);
            }
            if (said != null) chat.Launch(view, said, was, new Point(text.X, text.Y - chat.Top), new Rectangle(bot.X, bot.Y - chat.Top, bot.Width, bot.Height), g);
            Composing(g, now, box.Y, was ? 480 : said != null ? 300 : 190, 0, said != null);
            if (said != null) chat.FlyText(g, said, text, chat.Top);
        }

        void Back(Layer g, Bitmap old, Bitmap now, Rectangle box)
        {
            chat.Ground(g, Width, Height, 0);
            Header(g, now);
            using (Bitmap p = Part(old, new Rectangle(0, HeaderH, Width, Math.Max(1, box.Y - HeaderH)))) g.Add(p, 0, HeaderH).Fade(1, 0, 140, 0, Curve.Out);
            Rectangle bot = chat.BotAt, title = chat.TitleAt;
            bot.Offset(0, chat.Top);
            title.Offset(0, chat.Top);
            if (!title.IsEmpty) using (Bitmap p = Part(now, title)) g.Add(p, 0, 0).Slide(title.X, title.Y + UI.S(10), title.X, title.Y, 300, 240, Curve.Out).Fade(0, 1, 300, 240, Curve.Out);
            if (!bot.IsEmpty) using (Bitmap p = Part(now, bot)) g.Group().Scale(0.9, 1, bot.X + bot.Width / 2f, bot.Y + bot.Height / 2f, 300, 180, Curve.Out).Fade(0, 1, 300, 180, Curve.Out).Add(p, bot.X, bot.Y);
            int low = composer.Bottom + 1;
            if (low < Height) using (Bitmap p = Part(now, new Rectangle(0, low, Width, Height - low))) g.Add(p, 0, low).Fade(0, 1, 260, 420, Curve.Out);
            Composing(g, now, box.Y, 420, 120, false);
        }
    }

    partial class ChatView
    {
        public Rectangle BotAt { get { return Items.Count == 0 ? faceRect : Rectangle.Empty; } }
        public Rectangle TitleAt { get { return Items.Count == 0 ? titleRect : Rectangle.Empty; } }
        Rectangle titleRect;

        public void Settle()
        {
            Quiet = false;
            stir = false;
            foreach (ChatItem a in Items.ToArray()) Turn(a);
        }

        Rectangle Bubble(ChatItem it)
        {
            int x = ItemX(it), y = it.Top - scrollY;
            return new Rectangle(x + it.BubbleOff, y + it.TrayH, it.BubbleW, it.H - UserRowH - it.TrayH);
        }

        public void Launch(Layer view, ChatItem said, bool first, Point text, Rectangle bot, Layer over)
        {
            Rectangle b = Bubble(said);
            int late = first ? 190 : 120;
            if (said.TrayH > 0)
            {
                Rectangle tray = new Rectangle(ItemX(said), said.Top - scrollY, ContentW, said.TrayH);
                using (Bitmap p = Pose(tray)) view.Add(p, 0, 0).Slide(tray.X, tray.Y + UI.S(8), tray.X, tray.Y, 260, late, Curve.Out).Fade(0, 1, 260, late, Curve.Out);
            }
            if (b.Width > 0)
            {
                int pad = Relief.Reach(Relief.Said);
                using (Bitmap p = Stage.Clear(b.Width + 2 * pad, b.Height + 2 * pad, delegate(Graphics q)
                {
                    Rectangle r = new Rectangle(pad, pad, b.Width, b.Height);
                    Relief.Shadow(q, r, UI.S(18), th, Relief.Said);
                    Relief.Fill(q, r, UI.S(18), UI.S(18), UI.S(5), UI.S(18), UserBack, UserBack, Color.Empty, th.Shine);
                }))
                    view.Group().Scale(0.96, 1, b.X + b.Width / 2f, b.Y + b.Height / 2f, 260, late, Curve.Out).Fade(0, 1, 260, late, Curve.Out).Add(p, b.X - pad, b.Y - pad);
            }
            ChatItem line = Items.FindLast(delegate(ChatItem x) { return x.Kind == ChatKind.Activity && !x.Hidden; });
            if (line == null || Items.IndexOf(line) < Items.IndexOf(said)) return;
            int s = UI.S(32), y = line.Top - scrollY;
            RectangleF seat = new RectangleF(ItemX(line), y + (LineRow - s) / 2, s, s);
            if (first && !bot.IsEmpty)
            {
                int big = Math.Min(bot.Width, bot.Height);
                double k = big / (double)s;
                float cx = seat.X + s / 2f, cy = seat.Y + s / 2f, dx = bot.X + bot.Width / 2f - cx, dy = bot.Y + bot.Height / 2f - cy;
                Func<double, double> size = delegate(double t) { double e = Curve.Move(t); return (e < 0.52 ? k + (1 + (k - 1) * 0.5 - k) * e / 0.52 : 1 + (k - 1) * 0.5 * (1 - (e - 0.52) / 0.48)) / k; };
                using (Bitmap p = Stage.Clear(big, big, delegate(Graphics q) { Cat.Draw(q, new Rectangle(0, 0, big, big), th, Mood.Open); }))
                    over.Group().At(0, Top).Group().Path(delegate(double t)
                    {
                        double e = Curve.Move(t);
                        PointF a = new PointF(dx, dy), m = new PointF(dx * 0.42f, dy * 0.16f - UI.S(24));
                        return e < 0.52 ? new PointF((float)(a.X + (m.X - a.X) * e / 0.52), (float)(a.Y + (m.Y - a.Y) * e / 0.52)) : new PointF((float)(m.X * (1 - (e - 0.52) / 0.48)), (float)(m.Y * (1 - (e - 0.52) / 0.48)));
                    }, 560, 0).Scale(size, cx, cy, 560, 0).Add(p, cx - big / 2f, cy - big / 2f);
            }
            else
                using (Bitmap p = Stage.Clear(s, s, delegate(Graphics q) { Cat.Draw(q, new Rectangle(0, 0, s, s), th, Mood.Open); }))
                    view.Group().Scale(0.8, 1, seat.X + s / 2f, seat.Y + s / 2f, 260, 180, Curve.Out).Fade(0, 1, 260, 180, Curve.Out).Add(p, seat.X, seat.Y);
            string label = line.Said ?? LineText(line);
            int h = RollH, wide = Math.Min(ContentW - Seat, TextRenderer.MeasureText(label, fonts.Status, Size.Empty, Bare).Width + UI.S(2)), tx = ItemX(line) + Seat, ty = y + (LineRow - h) / 2, up = (int)Math.Round(h * 0.9), wait = first ? 300 : 220;
            Layer clip = view.Group().Clip(new RectangleF(tx, ty, wide, h), 0, 0);
            using (Bitmap p = Stage.Ink(wide, h, th.Fore, delegate(Graphics q) { TextRenderer.DrawText(q, label, fonts.Status, new Rectangle(0, 0, wide, h), Color.White, OneLine); }))
                clip.Add(p, 0, 0).Slide(tx, ty + up, tx, ty, 260, wait, Curve.Out).Fade(0, 1, 260, wait, Curve.Out);
        }

        public void FlyText(Layer g, ChatItem said, Point text, int top)
        {
            Rectangle b = Bubble(said);
            if (b.Width <= 0 || said.Md == null) return;
            int x = b.X + UI.S(16), y = b.Y + UI.S(12) + top + (string.IsNullOrEmpty(said.ContextLabel) ? 0 : fonts.SmallLineH + UI.S(4)), h = Math.Min(said.Md.Height, b.Height - UI.S(24)), w = b.Width - UI.S(16);
            if (h <= 0) return;
            PointF a = new PointF(text.X - x, text.Y - y), m = new PointF(a.X * 0.3f, a.Y * 0.32f);
            using (Bitmap p = Stage.Ink(w, h, th.Fore, delegate(Graphics q)
            {
                foreach (DrawOp op in said.Md.Ops)
                    if (op.Kind == DrawOp.KText && op.R.Y < h) TextRenderer.DrawText(q, op.Text, op.Font, new Point(op.R.X, op.R.Y), Color.White, Bare);
            }))
                g.Add(p, 0, 0).Path(delegate(double t)
                {
                    double e = Curve.Move(t);
                    PointF d = e < 0.5 ? new PointF((float)(a.X + (m.X - a.X) * e * 2), (float)(a.Y + (m.Y - a.Y) * e * 2)) : new PointF((float)(m.X * (2 - 2 * e)), (float)(m.Y * (2 - 2 * e)));
                    return new PointF(x + d.X, y + d.Y);
                }, 440, 0);
        }

        readonly Timer gaze = new Timer();
        readonly CatLife life = new CatLife();
        public Func<Mood> Greeting;
        Point pointer;
        int typedAt, typedLength;

        void Gaze()
        {
            if (Items.Count > 0 || !Visible || faceRect.IsEmpty || !Native.Animations) return;
            Point p = Cursor.Position;
            Form f = FindForm();
            if (p != pointer && f != null && (f.ContainsFocus || f.Bounds.Contains(p)))
            {
                pointer = p;
                int x = PointToClient(p).X - faceRect.X - faceRect.Width / 2;
                life.Look(Math.Abs(x) < UI.S(50) ? 0 : Math.Abs(x) < UI.S(260) ? Math.Sign(x) : 2 * Math.Sign(x));
            }
            if (life.Step(typedAt != 0 && unchecked(Environment.TickCount - typedAt) < 1600)) Invalidate(faceRect);
        }

        public void Typed(string text)
        {
            if (Items.Count > 0) return;
            int was = typedLength;
            typedLength = text.Length;
            typedAt = Environment.TickCount;
            life.Sign();
            if (text.Length <= was || text.Length == 0 || char.IsLetterOrDigit(text[text.Length - 1])) return;
            string t = text.Trim();
            int at = t.Length;
            for (int words = 0; words < 3 && at > 0; words++) at = t.LastIndexOf(' ', at - 1);
            life.Show(Moods.Heard(at > 0 ? t.Substring(at) : t), 1500);
        }
    }
}
