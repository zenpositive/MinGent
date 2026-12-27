using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MinGent
{
    sealed class Halo : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Pair { public int X, Y; public Pair(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] struct Mix { public byte Op, Flags, Alpha, Format; }

        [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr w, IntPtr screen, ref Pair at, ref Pair size, IntPtr from, ref Pair start, int key, ref Mix how, int flags);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "UpdateLayeredWindow")] static extern bool MoveLayered(IntPtr w, IntPtr screen, ref Pair at, IntPtr size, IntPtr from, IntPtr start, int key, ref Mix how, int flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, int flags);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w, int how);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr w, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr to, IntPtr a, IntPtr b, int how);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

        int pad;
        bool shown;

        public static bool Possible { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

        public Halo(IntPtr owner)
        {
            CreateParams p = new CreateParams();
            p.Caption = "";
            p.Style = unchecked((int)0x80000000);
            p.ExStyle = 0x080800A0;
            p.Parent = owner;
            CreateHandle(p);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; }
            if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }
            base.WndProc(ref m);
        }

        public void Card(Rectangle at, int radius, Theme th, Color fill, int kind, double alpha) { Card(at, radius, th, fill, 0, fill, kind, alpha, null); }

        public void Card(Rectangle at, int radius, Theme th, Color fill, int split, Color left, int kind, double alpha, Bitmap face)
        {
            if (at.Width < 4 || at.Height < 4) return;
            using (Bitmap b = Make(at.Size, radius, th, fill, split, left, kind, face, out pad)) Put(b, at.X - pad, at.Y - pad, alpha);
        }

        public static Bitmap Make(Size at, int radius, Theme th, Color fill, int split, Color left, int kind, Bitmap face, out int pad)
        {
            pad = Relief.Reach(kind);
            Bitmap b = new Bitmap(at.Width + 2 * pad, at.Height + 2 * pad, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                Rectangle r = new Rectangle(pad, pad, at.Width, at.Height);
                Relief.Shadow(g, r, radius, th, kind);
                Color edge = th.HighContrast ? th.Fore : th.Dark ? Theme.Blend(fill, Color.White, 0.1) : Theme.Blend(fill, Color.Black, 0.1);
                Relief.Fill(g, r, radius, fill, fill, split > 0 ? Color.Empty : edge, split > 0 ? Color.Empty : th.Shine);
                if (split > 0)
                {
                    using (GraphicsPath p = Relief.Shape(r, radius, radius, radius, radius))
                    using (Bitmap side = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics s = Graphics.FromImage(side)) { s.SmoothingMode = SmoothingMode.AntiAlias; s.PixelOffsetMode = PixelOffsetMode.Half; using (SolidBrush k = new SolidBrush(left)) s.FillPath(k, p); }
                        g.DrawImage(side, new Rectangle(0, 0, pad + split, b.Height), 0, 0, pad + split, b.Height, GraphicsUnit.Pixel);
                    }
                    Relief.Fill(g, r, radius, Color.Transparent, Color.Transparent, edge, th.Shine);
                }
                if (face != null)
                {
                    IntPtr shape = CreateRoundRectRgn(pad + 1, pad + 1, pad + at.Width, pad + at.Height, 2 * radius - 1, 2 * radius - 1);
                    using (Region cut = Region.FromHrgn(shape)) g.SetClip(cut, CombineMode.Replace);
                    DeleteObject(shape);
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(face, new Rectangle(pad, pad, at.Width, at.Height), 0, 0, at.Width, at.Height, GraphicsUnit.Pixel);
                    g.ResetClip();
                }
            }
            return b;
        }

        [DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr w);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int sx, int sy, int rop);

        public static Bitmap Face(Control window)
        {
            int w = window.Width, h = window.Height;
            if (!Possible || w < 1 || h < 1) return null;
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                IntPtr to = g.GetHdc(), from = GetWindowDC(window.Handle);
                BitBlt(to, 0, 0, w, h, from, 0, 0, 0x00CC0020);
                ReleaseDC(window.Handle, from);
                g.ReleaseHdc(to);
                Stage.Edges(window, window, new Rectangle(0, 0, w, h), g, false);
            }
            return b;
        }

        public void Dim(Rectangle at, int radius, double alpha)
        {
            pad = 0;
            using (Bitmap b = new Bitmap(at.Width, at.Height, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(b)) Relief.Fill(g, new Rectangle(0, 0, at.Width, at.Height), radius, Color.Black, Color.Black, Color.Empty, Color.Empty);
                Put(b, at.X, at.Y, alpha);
            }
        }

        static Mix How(double alpha) { return new Mix { Alpha = (byte)Math.Max(0, Math.Min(255, Math.Round(alpha * 255))), Format = 1 }; }

        void Put(Bitmap b, int x, int y, double alpha)
        {
            IntPtr dc = CreateCompatibleDC(IntPtr.Zero), bits = b.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, bits);
            Pair at = new Pair(x, y), size = new Pair(b.Width, b.Height), zero = new Pair();
            Mix how = How(alpha);
            UpdateLayeredWindow(Handle, IntPtr.Zero, ref at, ref size, dc, ref zero, 0, ref how, 2);
            SelectObject(dc, old);
            DeleteObject(bits);
            DeleteDC(dc);
        }

        public void Move(int x, int y, double alpha)
        {
            Pair at = new Pair(x - pad, y - pad);
            Mix how = How(alpha);
            MoveLayered(Handle, IntPtr.Zero, ref at, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref how, 2);
        }

        public void ShowBelow(IntPtr above)
        {
            SetWindowPos(Handle, above, 0, 0, 0, 0, 0x13 | (shown ? 0 : 0x40));
            shown = true;
        }

        public void Hide() { if (shown) ShowWindow(Handle, 0); shown = false; }

        public void Dispose() { if (Handle != IntPtr.Zero) DestroyHandle(); }

        public static void Uncut(IntPtr window) { if (Possible) SetWindowRgn(window, IntPtr.Zero, true); }

        public static void Cut(IntPtr window, Rectangle r, int radius) { if (Possible) SetWindowRgn(window, CreateRoundRectRgn(r.X + 1, r.Y + 1, r.Right, r.Bottom, 2 * radius - 1, 2 * radius - 1), true); }
    }

    sealed class PopupSkin
    {
        readonly ToolStripDropDown menu;
        readonly Func<Theme> theme;
        Halo halo;
        bool live, opening;
        Point origin;
        readonly System.Windows.Forms.Timer late = new System.Windows.Forms.Timer { Interval = 420 };

        public static int Radius { get { return UI.S(14); } }

        static bool Moving { get { return Native.Animations && Compositor.Ready; } }

        public PopupSkin(ToolStripDropDown m, Func<Theme> th)
        {
            menu = m;
            theme = th;
            if (!Halo.Possible) return;
            m.DropShadowEnabled = false;
            m.Opening += delegate { if (Moving && !live) try { m.Opacity = 0.01; } catch (Exception) { } };
            m.Opened += delegate { Enter(); };
            m.Closing += delegate(object o, ToolStripDropDownClosingEventArgs e) { if (!e.Cancel) Leave(); };
            m.Closed += delegate { Leave(); };
            m.SizeChanged += delegate { if (live) Lay(1); };
            m.LocationChanged += delegate { if (live && !opening) Lay(1); };
            late.Tick += delegate { late.Stop(); if (opening) { Arrived(); Deepen(); } };
            m.Disposed += delegate { live = false; late.Dispose(); if (halo != null) { halo.Dispose(); halo = null; } };
        }

        void Lay(double alpha)
        {
            Halo.Cut(menu.Handle, new Rectangle(0, 0, menu.Width, menu.Height), Radius);
            if (halo != null) halo.Card(menu.Bounds, Radius, theme(), menu.BackColor, Relief.Pop, alpha);
        }

        Bitmap Whole(Bitmap f, out int pad) { return Halo.Make(menu.Size, Radius, theme(), menu.BackColor, 0, menu.BackColor, Relief.Pop, f, out pad); }

        void Enter()
        {
            if (live || !menu.IsHandleCreated) return;
            live = true;
            Point p = Control.MousePosition;
            Rectangle b = menu.Bounds;
            if (!Rectangle.Inflate(b, UI.S(80), UI.S(80)).Contains(p))
            {
                ContextMenuStrip c = menu as ContextMenuStrip;
                Control from = c != null ? c.SourceControl : null;
                p = from != null ? from.PointToScreen(new Point(from.Width / 2, from.Height / 2)) : b.Location;
            }
            origin = new Point(Math.Max(0, Math.Min(b.Width, p.X - b.X)), p.Y > b.Top + b.Height / 2 ? b.Height : 0);
            Form host = Form.ActiveForm ?? Program.MainWindow;
            halo = new Halo(host != null && host.IsHandleCreated ? host.Handle : IntPtr.Zero);
            bool move = Moving;
            Lay(move ? 0 : 1);
            halo.ShowBelow(menu.Handle);
            if (!move) { menu.Opacity = 1; return; }
            menu.Refresh();
            opening = true;
            late.Start();
            int pad;
            bool plays;
            using (Bitmap f = Halo.Face(menu))
            using (Bitmap w = Whole(f, out pad))
                plays = Veil.Play(Rectangle.Inflate(b, pad, pad), delegate(Layer top)
                {
                    top.Add(w, 0, 0).Scale(0.95, 1, pad + origin.X, pad + origin.Y, 190, 0, Curve.Out).Fade(0, 1, 190, 0, Curve.Out);
                }, null, Arrived, Deepen);
            if (!plays) { Arrived(); Deepen(); }
        }

        void Deepen() { if (live && halo != null && !menu.IsDisposed) halo.Move(menu.Left, menu.Top, 1); }

        void Arrived()
        {
            late.Stop();
            opening = false;
            if (!live || menu.IsDisposed) return;
            menu.Opacity = 1;
        }

        void Leave()
        {
            if (!live) return;
            live = false;
            Halo below = halo;
            halo = null;
            Action done = delegate { if (below != null) below.Dispose(); below = null; };
            if (Moving && !opening && menu.Visible && !menu.IsDisposed)
            {
                int pad;
                using (Bitmap f = Halo.Face(menu))
                using (Bitmap w = Whole(f, out pad))
                    Veil.Play(Rectangle.Inflate(menu.Bounds, pad, pad), delegate(Layer top)
                    {
                        top.Add(w, 0, 0).Scale(1, 0.97, pad + origin.X, pad + origin.Y, 130, 0, Curve.Out).Fade(1, 0, 130, 0, Curve.Out);
                    }, done, null, null);
            }
            done();
        }
    }

    sealed class Sheet
    {
        readonly Form form;
        readonly Func<Theme> theme;
        Halo halo, shade;
        Stage dusk;
        Layer gloom;
        bool live, entering, closed;
        public const double Dark = 0.42;

        public static int Radius { get { return UI.S(18); } }

        static bool Moving { get { return Native.Animations && Compositor.Ready; } }

        public Sheet(Form f, Func<Theme> th)
        {
            form = f;
            theme = th;
            f.HandleCreated += delegate { Cut(); };
            f.SizeChanged += delegate { Cut(); if (live) Draw(1); };
            f.LocationChanged += delegate { if (live && !entering && halo != null) halo.Move(form.Left, form.Top, 1); };
            f.VisibleChanged += delegate { if (!f.Visible) Drop(); };
            f.Disposed += delegate { Drop(); };
            f.FormClosed += delegate { if (live && Moving && f.WindowState == FormWindowState.Normal) Farewell(); };
            f.Activated += delegate { if (live && halo != null && !bare) halo.ShowBelow(form.Handle); };
        }

        public int Split;
        public Color Left;

        bool bare;

        public bool Bare
        {
            set
            {
                if (bare == value) return;
                bare = value;
                Cut();
                if (halo == null) return;
                if (bare) halo.Hide(); else { Draw(1); halo.ShowBelow(form.Handle); }
            }
        }

        void Cut() { if (form.IsHandleCreated) if (bare) Halo.Uncut(form.Handle); else Halo.Cut(form.Handle, new Rectangle(0, 0, form.Width, form.Height), Radius); }

        void Draw(double alpha) { if (halo != null && !bare) halo.Card(form.Bounds, Radius, theme(), form.BackColor, Split, Left, Relief.Card, alpha, null); }

        public void Redraw() { if (live) Draw(1); }

        bool Darkens { get { Form over = form.Owner; return form.Modal && over != null && over.Visible && over.WindowState != FormWindowState.Minimized; } }

        Rectangle Under(out int radius)
        {
            Form over = form.Owner;
            bool full = over.WindowState == FormWindowState.Maximized;
            radius = over is ThemedForm ? Radius : full ? 0 : UI.S(8);
            if (full) return Rectangle.Intersect(over.Bounds, Screen.FromControl(over).WorkingArea);
            return over is ThemedForm ? over.Bounds : over.RectangleToScreen(over.ClientRectangle);
        }

        Bitmap Whole(Bitmap f, out int pad) { return Halo.Make(form.Size, Radius, theme(), form.BackColor, Split, Left, Relief.Card, f, out pad); }

        public void Enter()
        {
            if (!Halo.Possible || live) return;
            live = true;
            Form over = form.Owner;
            IntPtr owner = over != null && over.IsHandleCreated ? over.Handle : IntPtr.Zero;
            bool move = Moving;
            int round = 0;
            Rectangle dark = Rectangle.Empty;
            if (Darkens)
            {
                dark = Under(out round);
                if (move) dusk = Veil.Hold(owner, form.Handle, dark, delegate(Layer top)
                {
                    Rectangle d = new Rectangle(0, 0, dark.Width, dark.Height);
                    gloom = top.Group().Clip(d, round, round);
                    gloom.Plain(d, Color.Black);
                    gloom.Fade(0, Dark, 200, 0, Curve.Out);
                });
                if (dusk == null)
                {
                    shade = new Halo(owner);
                    shade.Dim(dark, round, Dark);
                    shade.ShowBelow(form.Handle);
                }
            }
            halo = new Halo(owner);
            Draw(move ? 0 : 1);
            halo.ShowBelow(form.Handle);
            if (!move) return;
            entering = true;
            Rectangle at = form.Bounds;
            int pad;
            bool plays;
            using (Bitmap f = Halo.Face(form))
            using (Bitmap w = Whole(f, out pad))
            {
                Rectangle area = Rectangle.Inflate(at, pad, pad + UI.S(12));
                form.Opacity = 0.004;
                plays = Veil.Play(area, delegate(Layer top)
                {
                    float x = at.X - pad - area.X, y = at.Y - pad - area.Y;
                    top.Add(w, x, y).Scale(0.96, 1, w.Width / 2f, w.Height / 2f, 240, 0, Curve.Out).Slide(x, y + UI.S(10), x, y, 240, 0, Curve.Out).Fade(0, 1, 240, 0, Curve.Out);
                }, null, Arrived, Deepen);
            }
            if (!plays) { Arrived(); Deepen(); }
        }

        void Arrived()
        {
            entering = false;
            if (live && !form.IsDisposed) form.Opacity = 1;
        }

        void Deepen() { if (live && !form.IsDisposed && halo != null) halo.Move(form.Left, form.Top, 1); }

        void Farewell()
        {
            if (closed) return;
            closed = true;
            if (dusk != null)
            {
                gloom.Fade(Dark, 0, 140, 0, Curve.Out);
                dusk.Play(null);
                dusk = null;
            }
            Rectangle at = form.Bounds;
            int pad;
            using (Bitmap f = Halo.Face(form))
            using (Bitmap w = Whole(f, out pad))
            {
                Rectangle area = Rectangle.Inflate(at, pad, pad);
                bool plays = Veil.Play(area, delegate(Layer top)
                {
                    top.Add(w, 0, 0).Scale(1, 0.98, w.Width / 2f, w.Height / 2f, 140, 0, Curve.Out).Fade(1, 0, 140, 0, Curve.Out);
                }, Release, null, null);
                if (plays) form.Opacity = 0;
            }
        }

        void Release()
        {
            if (halo != null) { halo.Dispose(); halo = null; }
            if (shade != null) { shade.Dispose(); shade = null; }
            if (dusk != null) { dusk.End(); dusk = null; }
        }

        void Drop()
        {
            if (!live) return;
            live = closed = false;
            Release();
        }
    }

    static class PageTurn
    {
        public static void Go(Form f, Rectangle area, Control still, int way, Action change)
        {
            Stage cover = Stage.Possible(f) ? Stage.Open(f) : null;
            if (cover == null) { change(); return; }
            Bitmap before = Stage.Grab(f, area);
            cover.Top.Add(before, area.X, area.Y);
            if (!cover.Show()) { before.Dispose(); change(); return; }
            cover.Settled();
            change();
            Native.PaintNow(f);
            Stage s = Stage.Open(f);
            if (s == null) { cover.End(); before.Dispose(); return; }
            using (before)
            using (Bitmap after = Stage.Grab(f, area))
            {
                Layer g = s.Top.Group().Clip(area, 0, 0);
                g.Plain(area, f.BackColor);
                g.Add(before, 0, 0).Slide(area.X, area.Y, area.X, area.Y - way * UI.S(10), 90, 0, Curve.Out).Fade(1, 0, 90, 0, Curve.Out);
                g.Add(after, 0, 0).Slide(area.X, area.Y + way * UI.S(16), area.X, area.Y, 240, 90, Curve.Out).Fade(0, 1, 240, 90, Curve.Out);
                if (still != null) using (Bitmap b = Stage.Grab(f, still.Bounds)) g.Add(b, still.Left, still.Top);
            }
            s.Play();
            cover.End();
        }
    }

    static class Soft
    {
        public static void Fade(Control host, Rectangle area, int ms, Action change)
        {
            Form f = host.FindForm();
            Stage s = f != null && area.Width > 0 && area.Height > 0 && Stage.Possible(f) && host.Visible ? Stage.Open(f) : null;
            if (s == null) { change(); return; }
            Rectangle r = Rectangle.Intersect(f.RectangleToClient(host.RectangleToScreen(area)), f.ClientRectangle);
            s.Beneath = true;
            using (Bitmap b = Stage.Grab(f, r))
            {
                Layer l = s.Top.Add(b, r.X, r.Y);
                if (!s.Show()) { change(); return; }
                s.Settled();
                try { change(); Native.PaintNow(host); }
                finally { l.Fade(1, 0, ms, 0, Curve.Ease); s.Play(); }
            }
        }

        public static void Fade(Control host, int ms, Action change) { Fade(host, host.ClientRectangle, ms, change); }

        public static void Swap(Control host, int ms, Action change) { Swap(host, host.ClientRectangle, ms, change); }

        public static void Swap(Control host, Rectangle area, int ms, Action change)
        {
            Form f = host.FindForm();
            Stage cover = f != null && area.Width > 0 && area.Height > 0 && Stage.Possible(f) && host.Visible ? Stage.Open(f) : null;
            if (cover == null) { change(); return; }
            Rectangle r = Rectangle.Intersect(f.RectangleToClient(host.RectangleToScreen(area)), f.ClientRectangle);
            Bitmap before = Stage.Grab(f, r);
            cover.Beneath = true;
            cover.Top.Add(before, r.X, r.Y);
            if (!cover.Show()) { before.Dispose(); change(); return; }
            cover.Settled();
            Stage s = null;
            try
            {
                change();
                Native.PaintNow(host);
                if ((s = Stage.Open(f)) != null)
                {
                    s.Beneath = true;
                    using (Bitmap after = Stage.Grab(f, r))
                    using (Bitmap both = Stage.Shared(before, after))
                    {
                        s.Top.Add(both, r.X, r.Y).Fade(1, 0, ms * 7 / 10, ms * 3 / 10, Curve.Out);
                        s.Top.Add(before, r.X, r.Y).Fade(1, 0, ms * 2 / 5, 0, Curve.Out);
                    }
                }
            }
            finally
            {
                before.Dispose();
                if (s != null) s.Play();
                cover.End();
            }
        }

        public static void Rise(Control host, Func<Rectangle> part, int by, int ms, Action change)
        {
            Form f = host.FindForm();
            Stage cover = f != null && Stage.Possible(f) && host.Visible ? Stage.Open(f) : null;
            if (cover == null) { change(); return; }
            Rectangle all = f.RectangleToClient(host.RectangleToScreen(host.ClientRectangle));
            Bitmap before = Stage.Grab(f, all);
            cover.Top.Add(before, all.X, all.Y);
            if (!cover.Show()) { before.Dispose(); change(); return; }
            cover.Settled();
            Stage s = null;
            try
            {
                change();
                Native.PaintNow(host);
                Rectangle r = Rectangle.Intersect(f.RectangleToClient(host.RectangleToScreen(part())), all);
                if (r.Width > 0 && r.Height > 0 && (s = Stage.Open(f)) != null)
                {
                    Rectangle here = r;
                    here.Offset(-all.X, -all.Y);
                    using (Bitmap b = before.Clone(here, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) s.Top.Add(b, r.X, r.Y);
                    using (Bitmap b = Stage.Grab(f, r)) s.Top.Group().Clip(r, UI.S(10), UI.S(10)).Add(b, 0, 0).Slide(r.X, r.Y + by, r.X, r.Y, ms, 0, Curve.Out).Fade(0, 1, ms, 0, Curve.Out);
                }
            }
            finally
            {
                before.Dispose();
                if (s != null) s.Play();
                cover.End();
            }
        }
    }

    sealed class CloseButton : Control
    {
        Theme th;
        readonly Glows glow, push;

        public CloseButton(Theme t)
        {
            th = t;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, false);
            TabStop = false;
            Size = new Size(UI.S(34), UI.S(34));
            Cursor = Cursors.Hand;
            AccessibleName = "Close";
            AccessibleRole = AccessibleRole.PushButton;
            glow = Glows.Hover(this);
            push = Glows.Press(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { glow.Dispose(); push.Dispose(); }
            base.Dispose(disposing);
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Acc(this); }

        sealed class Acc : ControlAccessibleObject
        {
            readonly CloseButton o;
            public Acc(CloseButton b) : base(b) { o = b; }
            public override string DefaultAction { get { return "Press"; } }
            public override void DoDefaultAction() { if (o.Enabled) o.OnClick(EventArgs.Empty); }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); glow.On = true; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); glow.On = push.On = false; }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); push.On = true; }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); push.On = false; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : th.Chrome);
            Glyphs.Hover(g, th, th.ButtonHover, ClientRectangle, Height / 2, glow.Value, push.Value);
            Glyphs.X(g, ClientRectangle, Theme.Blend(th.ChromeDim, th.Fore, glow.Value), UI.S(5));
        }
    }
}
