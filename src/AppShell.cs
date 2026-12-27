using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace MinGent
{
    class AppShell : Control
    {
        public Sidebar Side;
        public Control Center, Notes, Browser;
        public bool LeftCollapsed, NotesOn, BrowserOn, AgentOn = true;
        public int NotesWidth = 520, BrowserWidth = 620;
        public int CenterMin = 360, NotesMin = 300, BrowserMin = 340;
        public WindowButtons Buttons;
        public readonly FlatButton ShowList = new FlatButton("", "sidebar", false), NewChat = new FlatButton("", "newchat", false);
        public event EventHandler WidthsChanged;
        public event Action<Control, int> CornerRoom;

        readonly ThemedTip tip = new ThemedTip();
        readonly SideShade shade = new SideShade();
        Theme th = Theme.Light(Color.SteelBlue);
        int drag = -1, over = -1, dragStart, dragNotes, dragBrowser;
        bool noRoom, peek, held;
        Size sized;

        public AppShell()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            ShowList.Visible = NewChat.Visible = false;
            tip.SetToolTip(ShowList, "Show chats");
            tip.SetToolTip(NewChat, "New chat (Ctrl+Shift+N)");
            Controls.AddRange(new Control[] { ShowList, NewChat, shade });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tip.Dispose();
            base.Dispose(disposing);
        }

        public int TopH { get { return UI.S(46); } }
        int Gap { get { return UI.S(7); } }

        public bool Cramped { get { return AgentOn && Width < CenterMin + NotesMin + BrowserMin + 2 * Gap; } }

        bool NotesShown { get { return NotesOn && Notes != null; } }
        bool BrowserShown { get { return BrowserOn && Browser != null; } }

        public bool ListAway { get { return LeftCollapsed || noRoom; } }
        public bool NoRoom { get { return noRoom; } }
        public bool Peek { get { return peek; } }

        int ListEdge { get { return !AgentOn && (NotesShown || BrowserShown) || ListAway ? 0 : Sidebar.FullWidth; } }

        public void SetTheme(Theme t)
        {
            th = t;
            tip.Th = t;
            BackColor = t.Pane;
            if (Buttons != null) Buttons.SetTheme(t, t.Pane);
            ShowList.SetTheme(t);
            NewChat.SetTheme(t);
            shade.Set(t.Dark);
            Invalidate();
        }

        IEnumerable<Control> Panes()
        {
            if (AgentOn && Center != null) yield return Center;
            if (NotesShown) yield return Notes;
            if (BrowserShown) yield return Browser;
        }

        void PlaceTop()
        {
            Control last = null;
            foreach (Control c in Panes()) last = c;
            if (last == null) return;
            bool away = AgentOn && ListAway && !peek;
            int b = UI.S(34), y = UI.S(9);
            ShowList.SetBounds(UI.S(10), y, b, b);
            NewChat.SetBounds(UI.S(10) + b + UI.S(2), y, b, b);
            ShowList.Visible = NewChat.Visible = away;
            if (peek) shade.SetBounds(Sidebar.FullWidth, 0, UI.S(34), Height);
            shade.Visible = peek;
            if (Buttons != null) Buttons.Location = new Point(Width - UI.S(8) - Buttons.Width, y);
            List<Control> front = new List<Control>();
            if (peek) { front.Add(Side); front.Add(shade); }
            if (Buttons != null) front.Add(Buttons);
            if (away) { front.Add(ShowList); front.Add(NewChat); }
            for (int i = front.Count - 1; i >= 0; i--) if (Controls.GetChildIndex(front[i], false) != i) front[i].BringToFront();
            if (CornerRoom != null) foreach (Control c in Panes()) CornerRoom(c, c == last && Buttons != null ? Buttons.Width + UI.S(22) : UI.S(8));
        }

        protected override void WndProc(ref Message m)
        {
            if (WindowFrame.Through(this, ref m, delegate(Point p) { return SplitRect(0).Contains(p) || SplitRect(1).Contains(p); })) return;
            if (m.Msg == 0x210 && peek)
            {
                int what = unchecked((int)m.WParam.ToInt64()) & 0xFFFF, at = unchecked((int)m.LParam.ToInt64());
                if ((what == 0x201 || what == 0x204) && (short)(at & 0xFFFF) >= Sidebar.FullWidth && IsHandleCreated) BeginInvoke(new Action(EndPeek));
            }
            base.WndProc(ref m);
        }

        public void StartPeek()
        {
            if (peek || !noRoom) return;
            Glide(delegate { peek = true; });
            Side.Focus();
        }

        public void EndPeek()
        {
            if (!peek) return;
            Glide(delegate { peek = false; });
        }

        public void InOneGo(Action act)
        {
            if (held || !IsHandleCreated || !Visible) { act(); return; }
            held = true;
            bool caret = Native.HideCaretNow();
            Native.HoldPainting(this, true);
            try { act(); }
            finally
            {
                held = false;
                Native.HoldPainting(this, false);
                Native.ShowAtOnce(this, BrowserShown ? Browser : null);
                if (caret) Native.ShowCaretNow();
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Center == null || Side == null || Width < 1 || Height < 1) return;
            int gap = Gap, w = Math.Max(0, Width), h = Math.Max(0, Height);
            if (!AgentOn && (NotesShown || BrowserShown))
            {
                peek = false;
                if (NotesShown && BrowserShown)
                {
                    int nb = Math.Max(Math.Min(BrowserMin, w / 2), Math.Min(BrowserWidth, w - gap - NotesMin));
                    int nn = Math.Max(0, w - gap - nb);
                    Notes.SetBounds(0, 0, nn, h);
                    Browser.SetBounds(nn + gap, 0, nb, h);
                }
                else if (NotesShown) Notes.SetBounds(0, 0, w, h);
                else Browser.SetBounds(0, 0, w, h);
                PlaceTop();
                Invalidate();
                return;
            }
            int gaps = (NotesShown ? gap : 0) + (BrowserShown ? gap : 0);
            int mins = (NotesShown ? NotesMin : 0) + (BrowserShown ? BrowserMin : 0);
            noRoom = !LeftCollapsed && w - Sidebar.FullWidth - gaps - mins < CenterMin;
            bool away = ListAway;
            if (!noRoom) peek = false;
            int side = away ? 0 : Sidebar.FullWidth;
            int avail = Math.Max(0, w - side - gaps);
            int nN = NotesShown ? NotesWidth : 0, nB = BrowserShown ? BrowserWidth : 0;
            int need = nN + nB + CenterMin - avail;
            if (need > 0 && nB > 0) { int cut = Math.Min(need, Math.Max(0, nB - BrowserMin)); nB -= cut; need -= cut; }
            if (need > 0 && nN > 0) { int cut = Math.Min(need, Math.Max(0, nN - NotesMin)); nN -= cut; need -= cut; }
            if (need > 0 && nN + nB > 0)
            {
                int allowed = Math.Max(0, avail - Math.Min(CenterMin, avail / 2));
                int total = nN + nB;
                if (total > allowed)
                {
                    int an = nB > 0 ? (int)((long)nN * allowed / total) : allowed;
                    nB = nB > 0 ? allowed - an : 0;
                    nN = nN > 0 ? an : 0;
                    if (nN == 0 && NotesShown) nN = allowed - nB;
                }
            }
            int cw = Math.Max(0, avail - nN - nB);
            Action place = delegate
            {
                Side.SetBounds(0, 0, Sidebar.FullWidth, h);
                bool listed = AgentOn && (!away || peek);
                if (Side.Visible != listed) Side.Visible = listed;
                int x = side;
                Center.SetBounds(x, 0, cw, h);
                x += cw;
                if (NotesShown) { x += gap; Notes.SetBounds(x, 0, nN, h); x += nN; }
                if (BrowserShown) { x += gap; Browser.SetBounds(x, 0, nB, h); }
                PlaceTop();
                Invalidate();
            };
            bool moved = drag < 0 && sized == Size && (Center.Left != side || Center.Width != cw);
            sized = Size;
            if (moved) InOneGo(place); else place();
        }

        static Bitmap Part(Bitmap b, Rectangle r) { return b.Clone(Rectangle.Intersect(r, new Rectangle(0, 0, b.Width, b.Height)), PixelFormat.Format32bppPArgb); }

        public void Glide(Action change)
        {
            Form f = FindForm();
            Action now = delegate { change(); PerformLayout(); };
            Stage cover = f != null && AgentOn && !th.HighContrast && !held && Center != null && Stage.Possible(f) ? Stage.Open(f) : null;
            if (cover == null) { now(); return; }
            Stage.EndAll(f);
            Point o = f.PointToClient(PointToScreen(Point.Empty));
            int right = Center.Right, h = Height, list = Sidebar.FullWidth;
            bool was = Side.Visible, over = peek;
            Rectangle area = new Rectangle(o.X, o.Y, right, h);
            Bitmap before = Stage.Grab(f, area);
            cover.Top.Add(before, area.X, area.Y);
            if (!cover.Show()) { before.Dispose(); now(); return; }
            cover.Settled();
            int width = Center.Width;
            held = true;
            try { now(); }
            finally { held = false; }
            Native.PaintNow(this);
            over |= peek;
            Stage s = Side.Visible != was && Center.Right == right ? Stage.Open(f) : null;
            if (s == null) { cover.End(); before.Dispose(); return; }
            using (before)
            using (Bitmap after = Stage.Grab(f, area))
            {
                Layer g = s.Top.Group().At(o.X, o.Y).Clip(new RectangleF(0, 0, right, h), 0, 0);
                if (over) Lift(g, was ? before : after, was ? after : before, list, h, was);
                else Slip(g, before, after, list, right, h, was, AiPanel.ColumnWidth(width) != AiPanel.ColumnWidth(Center.Width));
            }
            s.Play();
            cover.End();
        }

        void Lift(Layer g, Bitmap with, Bitmap without, int list, int h, bool leaving)
        {
            int ms = leaving ? 200 : 260, reach = shade.Width;
            g.Add(without, 0, 0);
            Layer sheet = g.Group().Slide(leaving ? 0 : -list - reach, 0, leaving ? -list - reach : 0, 0, ms, 0, Curve.Out);
            using (Bitmap l = Part(with, new Rectangle(0, 0, list, h))) sheet.Add(l, 0, 0);
            using (Bitmap s = shade.Picture(h)) sheet.Add(s, list, 0);
        }

        void Slip(Layer g, Bitmap before, Bitmap after, int list, int right, int h, bool hide, bool rewrapped)
        {
            const int Ms = 320;
            int top = AiPanel.HeaderH, from = hide ? list : 0, to = hide ? 0 : list, shift = hide ? list / 2 : -(list / 2), keys = NewChat.Right + UI.S(6), thumb = UI.S(14);
            g.Plain(new Rectangle(0, 0, list, h), th.Side);
            using (Bitmap l = Part(hide ? before : after, new Rectangle(0, 0, list, h)))
                g.Add(l, 0, 0).Slide(hide ? 0 : -UI.S(40), 0, hide ? -UI.S(40) : 0, 0, Ms, 0, Curve.Move).Fade(hide ? 1 : 0, hide ? 0 : 1, 200, 0, Curve.Ease);
            Layer pane = g.Group().Clip(new RectangleF(from, 0, right - from, h), 0, 0).ClipEdge('l', from, to, Ms, 0, Curve.Move);
            using (Bitmap ground = Stage.Clear(8, h, delegate(Graphics k) { Backdrop.Paint(k, th, new Rectangle(0, 0, 8, h), 0); }))
                pane.Add(ground, 0, 0).Sharp().Stretch(right / 8f, 1);
            using (Bitmap body = Part(after, new Rectangle(to, top, right - to - thumb, h - top)))
                pane.Add(body, 0, 0).Slide(to + shift, top, to, top, Ms, 0, Curve.Move);
            if (rewrapped)
                using (Bitmap body = Part(before, new Rectangle(from, top, right - from - thumb, h - top)))
                    pane.Add(body, 0, 0).Slide(from, top, from - shift, top, Ms, 0, Curve.Move).Fade(1, 0, 140, 0, Curve.Out);
            using (Bitmap edge = Part(after, new Rectangle(right - thumb, top, thumb, h - top))) pane.Add(edge, right - thumb, top);
            using (Bitmap head = Part(after, new Rectangle(Math.Max(to, keys), 0, right - Math.Max(to, keys), top))) pane.Add(head, Math.Max(to, keys), 0);
            using (Bitmap show = Part(hide ? after : before, new Rectangle(0, 0, keys, top)))
                pane.Add(show, 0, 0).Fade(hide ? 0 : 1, hide ? 1 : 0, 200, 100, Curve.Ease);
        }

        public void Swing(Action change)
        {
            Form f = FindForm();
            Stage cover = f != null && AgentOn && !th.HighContrast && !held && Center != null && Stage.Possible(f) ? Stage.Open(f) : null;
            if (cover == null) { InOneGo(change); return; }
            Stage.EndAll(f);
            Point o = f.PointToClient(PointToScreen(Point.Empty));
            int left = Center.Left, from = Center.Right, wide = Center.Width, w = Width, h = Height;
            Rectangle area = new Rectangle(o.X, o.Y, w, h);
            Bitmap before = Stage.Grab(f, area, true);
            cover.Top.Add(before, area.X, area.Y);
            if (!cover.Show()) { before.Dispose(); InOneGo(change); return; }
            cover.Settled();
            held = true;
            try { change(); }
            finally { held = false; }
            Native.PaintNow(this);
            Stage s = AgentOn && Center.Left == left && Center.Right != from ? Stage.Open(f) : null;
            if (s == null) { cover.End(); before.Dispose(); return; }
            using (before)
            using (Bitmap after = Stage.Grab(f, area))
                Open(s.Top.Group().At(o.X, o.Y).Clip(new RectangleF(0, 0, w, h), 0, 0), before, after, left, from, Center.Right, w, h, AiPanel.ColumnWidth(wide) != AiPanel.ColumnWidth(Center.Width));
            s.Play();
            cover.End();
        }

        void Open(Layer g, Bitmap before, Bitmap after, int left, int from, int to, int w, int h, bool rewrapped)
        {
            const int Ms = 320;
            Bitmap corner = Buttons != null ? Part(after, Buttons.Bounds) : null;
            bool opens = to < from;
            if (Buttons != null)
                foreach (Bitmap b in new[] { before, after })
                    using (Graphics k = Graphics.FromImage(b)) Backdrop.Paint(k, th, Buttons.Bounds, Buttons.Top);
            int top = AiPanel.HeaderH, shift = (from - to) / 2, edge = Math.Min(from, to), thumb = UI.S(14);
            using (Bitmap l = Part(after, new Rectangle(0, 0, Math.Max(1, left), h))) if (left > 0) g.Add(l, 0, 0);
            Layer pane = g.Group().Clip(new RectangleF(left, 0, from - left, h), 0, 0).ClipEdge('r', from, to, Ms, 0, Curve.Move);
            using (Bitmap ground = Stage.Clear(8, h, delegate(Graphics k) { Backdrop.Paint(k, th, new Rectangle(0, 0, 8, h), 0); }))
                pane.Add(ground, left, 0).Sharp().Stretch((Math.Max(from, to) - left) / 8f, 1);
            using (Bitmap body = Part(after, new Rectangle(left, top, to - left - thumb, h - top)))
            {
                Layer l = pane.Add(body, 0, 0).Slide(left + shift, top, left, top, Ms, 0, Curve.Move);
                if (rewrapped && !opens) l.Fade(0, 1, 140, 110, Curve.Ease);
            }
            if (rewrapped)
                using (Bitmap body = Part(before, new Rectangle(left, top, from - left - thumb, h - top)))
                    pane.Add(body, 0, 0).Slide(left, top, left - shift, top, Ms, 0, Curve.Move).Fade(1, 0, 140, opens ? 0 : 110, opens ? (Func<double, double>)Curve.Out : Curve.Ease);
            using (Bitmap head = Part(after, new Rectangle(left, 0, to - left, top))) pane.Add(head, 0, 0).Slide(left + from - to, 0, left, 0, Ms, 0, Curve.Move);
            Rectangle side = new Rectangle(edge, 0, w - edge, h);
            if (side.Width > 0)
                using (Bitmap p = Part(opens ? after : before, side))
                    g.Add(p, 0, 0).Slide(from, 0, to, 0, Ms, 0, Curve.Move);
            if (Buttons != null) using (corner) g.Add(corner, Buttons.Left, Buttons.Top);
        }

        Rectangle SplitRect(int which)
        {
            if (which == 0 && !AgentOn) return Rectangle.Empty;
            if (which == 0 && NotesShown) return new Rectangle(Notes.Left - Gap, 0, Gap, Height);
            if (which == 1 && BrowserShown && (AgentOn || NotesShown)) return new Rectangle(Browser.Left - Gap, 0, Gap, Height);
            return Rectangle.Empty;
        }

        public void Foot(Graphics g)
        {
            int side = Math.Max(0, ListEdge), line = Math.Max(1, UI.S(1));
            g.Clear(Backdrop.At(th, Height));
            if (side > 0) using (SolidBrush b = new SolidBrush(th.Side)) g.FillRectangle(b, 0, 0, side, 9);
            for (int i = 0; i < 2; i++)
            {
                Rectangle r = SplitRect(i);
                if (!r.IsEmpty) using (SolidBrush b = new SolidBrush(th.Dark ? th.EdgeTop : th.Edge)) g.FillRectangle(b, r.Right - line, 0, line, 9);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int side = ListEdge;
            if (side > 0) using (SolidBrush b = new SolidBrush(th.Side)) g.FillRectangle(b, 0, 0, side, Height);
            Backdrop.Paint(g, th, new Rectangle(side, 0, Math.Max(0, Width - side), Height), 0);
            for (int i = 0; i < 2; i++)
            {
                Rectangle r = SplitRect(i);
                if (r.IsEmpty) continue;
                int line = Math.Max(1, UI.S(1));
                using (SolidBrush b = new SolidBrush(th.Dark ? th.EdgeTop : th.Edge)) g.FillRectangle(b, r.Right - line, 0, line, Height);
                if (drag != i && over != i) continue;
                int lw = Math.Max(2, UI.S(3)), tall = Math.Min(UI.S(46), r.Height / 3);
                Glyphs.FillRound(g, drag == i ? th.Accent : th.ThumbHover, new Rectangle(r.X + (r.Width - line - lw) / 2, r.Y + (r.Height - tall) / 2, lw, tall), lw / 2);
            }
        }

        int AvailForPanes { get { return Math.Max(0, Width - ListEdge - (NotesShown ? Gap : 0) - (BrowserShown ? Gap : 0) - CenterMin); } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (drag >= 0)
            {
                int d = dragStart - e.X;
                if (drag == 0)
                {
                    int max = AvailForPanes - (BrowserShown ? Browser.Width : 0);
                    NotesWidth = Math.Max(NotesMin, Math.Min(Math.Max(NotesMin, max), dragNotes + d));
                }
                else if (!AgentOn)
                {
                    BrowserWidth = Math.Max(BrowserMin, Math.Min(Width - Gap - NotesMin, dragBrowser + d));
                }
                else if (NotesShown)
                {
                    int sum = dragNotes + dragBrowser;
                    int nb = Math.Max(BrowserMin, Math.Min(sum - NotesMin, dragBrowser + d));
                    BrowserWidth = nb;
                    NotesWidth = Math.Max(NotesMin, sum - nb);
                }
                else
                {
                    BrowserWidth = Math.Max(BrowserMin, Math.Min(Math.Max(BrowserMin, AvailForPanes), dragBrowser + d));
                }
                PerformLayout();
                Update();
                return;
            }
            int at = SplitRect(0).Contains(e.Location) ? 0 : SplitRect(1).Contains(e.Location) ? 1 : -1;
            Cursor = at >= 0 ? Cursors.VSplit : Cursors.Default;
            if (at != over) { over = at; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Cursor = Cursors.Default;
            if (over >= 0) { over = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < 2; i++)
            {
                Rectangle r = SplitRect(i);
                if (r.IsEmpty || !r.Contains(e.Location)) continue;
                drag = i;
                dragStart = e.X;
                dragNotes = NotesShown ? Notes.Width : NotesWidth;
                dragBrowser = BrowserShown ? Browser.Width : BrowserWidth;
                Capture = true;
                Invalidate();
                return;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (drag < 0) return;
            drag = -1;
            Capture = false;
            Invalidate();
            if (WidthsChanged != null) WidthsChanged(this, EventArgs.Empty);
        }
    }

    sealed class SideShade : Control
    {
        bool dark;

        public SideShade()
        {
            Visible = false;
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.Graphic;
        }

        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80020; return p; } }

        public void Set(bool on) { if (dark == on) return; dark = on; Draw(); }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Draw(); }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Draw(); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; }
            base.WndProc(ref m);
        }

        public Bitmap Picture(int h)
        {
            int w = Math.Max(1, Width);
            return Stage.Clear(w, h, delegate(Graphics g)
            {
                for (int x = 0; x < w; x++)
                {
                    double t = 1 - (x + 0.5) / w;
                    using (SolidBrush b = new SolidBrush(Color.FromArgb((int)Math.Round((dark ? 120 : 40) * t * t), 0, 0, 0))) g.FillRectangle(b, x, 0, 1, h);
                }
            });
        }

        void Draw()
        {
            if (!IsHandleCreated || Width < 1 || Height < 1 || !Halo.Possible) return;
            using (Bitmap b = Picture(Height)) Layered.Put(Handle, b);
        }
    }
}
