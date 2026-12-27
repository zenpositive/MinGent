using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MinGent
{
    sealed class WindowFrame
    {
        const int Hittest = 0x84, CalcSize = 0x83, Move = 0xA0, Down = 0xA1, Up = 0xA2, Double = 0xA3, Leave = 0x2A2, Pointer = 0x20;
        const int HtCaption = 2, HtMin = 8, HtTop = 12, HtTopLeft = 13, HtTopRight = 14, HtMax = 18, HtClose = 20;

        [StructLayout(LayoutKind.Sequential)]
        struct Box { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct Track { public int Size, Flags; public IntPtr Window; public int Hover; }

        [StructLayout(LayoutKind.Sequential)]
        struct Bar { public int Size; public IntPtr Window; public uint Message, Edge; public Box Rect; public IntPtr Param; }

        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr w);
        [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref Track t);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, int flags);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w, int msg, IntPtr a, IntPtr b);
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(int msg, ref Bar b);

        static readonly List<WindowFrame> all = new List<WindowFrame>();

        readonly Form form;
        readonly AppShell shell;
        public readonly WindowButtons Buttons;
        int pressed;
        bool tracking;

        bool open;
        FloorLine floor;
        static Func<bool> hides = HidesItself;

        public WindowFrame(Form f, AppShell s)
        {
            form = f;
            shell = s;
            f.SizeChanged += delegate { Floor(); };
            f.LocationChanged += delegate { Floor(); };
            f.VisibleChanged += delegate { Floor(); };
            s.Layout += delegate { Floor(); };
            Buttons = new WindowButtons();
            shell.Buttons = Buttons;
            shell.Controls.Add(Buttons);
            Buttons.Chosen += delegate(int which) { Act(which == 0 ? HtMin : which == 1 ? HtMax : HtClose); };
            all.Add(this);
            f.Disposed += delegate { all.Remove(this); if (floor != null) floor.Dispose(); };
            f.HandleCreated += delegate { Refresh(); };
            f.Activated += delegate { Buttons.Awake = true; Floor(); };
            f.Deactivate += delegate { Buttons.Awake = false; Buttons.Hot = -1; if (open && f.IsHandleCreated) f.BeginInvoke(new Action(Floor)); };
        }

        public static Rectangle Real(IntPtr w) { return Possible ? FloorLine.Place(w) : Rectangle.Empty; }

        public static bool Possible { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

        void Refresh() { if (Possible) SetWindowPos(form.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37); }

        public static bool Through(Control c, ref Message m, Func<Point, bool> busy)
        {
            if (m.Msg != Hittest && m.Msg != Pointer || all.Count == 0) return false;
            Form f = c.FindForm();
            foreach (WindowFrame w in all)
            {
                if (w.form != f) continue;
                Point p = m.Msg == Pointer ? Cursor.Position : At(m.LParam);
                int hit = w.Hit(p);
                if (hit == 0 || (hit == HtCaption && busy != null && busy(c.PointToClient(p)))) return false;
                if (m.Msg == Pointer) return Arrow(hit, ref m);
                m.Result = (IntPtr)(-1);
                return true;
            }
            return false;
        }

        static bool Arrow(int hit, ref Message m)
        {
            if (hit != HtCaption && hit != HtMin && hit != HtMax && hit != HtClose) return false;
            Cursor.Current = Cursors.Default;
            m.Result = (IntPtr)1;
            return true;
        }

        static Point At(IntPtr l) { int v = unchecked((int)l.ToInt64()); return new Point((short)(v & 0xFFFF), (short)((v >> 16) & 0xFFFF)); }

        int Hit(Point screen)
        {
            bool full = IsZoomed(form.Handle);
            Point p = shell.PointToClient(screen);
            if (p.Y < 0 || p.X < 0 || p.X >= shell.Width) return 0;
            if (!full && p.Y < UI.S(5)) return p.X < UI.S(10) ? HtTopLeft : p.X >= shell.Width - UI.S(10) ? HtTopRight : HtTop;
            int k = Buttons.At(new Point(p.X - Buttons.Left, p.Y - Buttons.Top), full);
            if (k >= 0) return k == 0 ? HtMin : k == 1 ? HtMax : HtClose;
            return p.Y < shell.TopH ? HtCaption : 0;
        }

        public bool Before(ref Message m)
        {
            if (!Possible) return false;
            switch (m.Msg)
            {
                case CalcSize: return m.WParam != IntPtr.Zero && Calc(ref m);
                case Hittest:
                    int hit = Hit(At(m.LParam));
                    if (hit == 0) return false;
                    m.Result = (IntPtr)hit;
                    return true;
                case Pointer: return Arrow(unchecked((int)m.LParam.ToInt64()) & 0xFFFF, ref m);
                case Move:
                    int over = Which(m.WParam);
                    Buttons.Hot = over;
                    if (over >= 0 && !tracking)
                    {
                        Track t = new Track { Size = Marshal.SizeOf(typeof(Track)), Flags = 0x12, Window = form.Handle };
                        tracking = TrackMouseEvent(ref t);
                    }
                    return false;
                case Leave:
                    tracking = false;
                    Buttons.Hot = Buttons.Pressed = -1;
                    return false;
                case Down:
                case Double:
                    if (Which(m.WParam) < 0) return false;
                    pressed = (int)m.WParam;
                    Buttons.Pressed = Which(m.WParam);
                    m.Result = IntPtr.Zero;
                    return true;
                case Up:
                    int was = pressed;
                    pressed = 0;
                    Buttons.Pressed = -1;
                    if (Which(m.WParam) < 0) return false;
                    if (was == (int)m.WParam) Act(was);
                    m.Result = IntPtr.Zero;
                    return true;
            }
            return false;
        }

        static int Which(IntPtr hit) { int h = (int)hit; return h == HtMin ? 0 : h == HtMax ? 1 : h == HtClose ? 2 : -1; }

        void Act(int what)
        {
            Buttons.Hot = -1;
            int c = what == HtMin ? 0xF020 : what == HtClose ? 0xF060 : IsZoomed(form.Handle) ? 0xF120 : 0xF030;
            form.BeginInvoke(new Action(delegate { SendMessage(form.Handle, 0x112, (IntPtr)c, IntPtr.Zero); }));
        }

        bool Calc(ref Message m)
        {
            Box before = (Box)Marshal.PtrToStructure(m.LParam, typeof(Box));
            Message n = m;
            Inner(ref n);
            Box after = (Box)Marshal.PtrToStructure(m.LParam, typeof(Box));
            bool full = IsZoomed(form.Handle);
            after.Top = before.Top + (full ? after.Left - before.Left : 0);
            open = full && hides();
            if (open) after.Bottom -= 1;
            Marshal.StructureToPtr(after, m.LParam, false);
            m.Result = IntPtr.Zero;
            return true;
        }

        public void Floor()
        {
            if (!open || !form.Visible || form.WindowState != FormWindowState.Maximized || shell.Width < 1)
            {
                if (floor != null) floor.Leave();
                return;
            }
            if (floor == null) floor = new FloorLine(Floor);
            Rectangle r = form.RectangleToScreen(form.ClientRectangle), s = Screen.FromControl(form).Bounds;
            Form front = Form.ActiveForm;
            bool over = front != null && (front == form || front.Modal);
            int bar = floor.Seen(s), rows = Math.Max(s.Bottom - r.Bottom, bar);
            floor.Lie(form, new Rectangle(r.X, bar > 0 ? s.Bottom - rows : r.Bottom, r.Width, bar > 0 ? rows : 1), over && bar > 0, delegate(Graphics g)
            {
                shell.Foot(g);
                if (over && front != form && front.Owner == form) using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(255 * Sheet.Dark), Color.Black))) g.FillRectangle(b, 0, 0, r.Width, rows);
            });
        }

        [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] static extern IntPtr DefWindowProc(IntPtr w, int msg, IntPtr a, IntPtr b);

        void Inner(ref Message m) { m.Result = DefWindowProc(m.HWnd, m.Msg, m.WParam, m.LParam); }

        static bool HidesItself()
        {
            try
            {
                Bar b = new Bar();
                b.Size = Marshal.SizeOf(typeof(Bar));
                return ((int)SHAppBarMessage(4, ref b) & 1) != 0;
            }
            catch (Exception) { return false; }
        }
    }

    sealed class FloorLine : Form
    {
        delegate void Moved(IntPtr hook, uint what, IntPtr window, int item, int child, uint thread, uint time);

        [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr on, IntPtr after, string kind, string name);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out Box r);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w, out int process);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint from, uint to, IntPtr module, Moved go, int process, int thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, int flags);

        const int Most = 4;
        readonly Action again;
        readonly Moved moved;
        readonly Timer later = new Timer { Interval = 350 };
        IntPtr hook, bar;

        public FloorLine(Action look)
        {
            again = look;
            moved = delegate(IntPtr h, uint what, IntPtr w, int item, int child, uint thread, uint time) { if (w == bar && item == 0 && !IsDisposed) again(); };
            later.Tick += delegate { later.Stop(); if (Visible) Raise(); };
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AccessibleRole = AccessibleRole.Graphic;
        }

        void Raise() { SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x213); }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80800A0; return p; } }

        public static Rectangle Place(IntPtr w) { Box r; return w != IntPtr.Zero && IsWindowVisible(w) && GetWindowRect(w, out r) ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty; }

        static IntPtr On(Rectangle screen)
        {
            foreach (string kind in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
                for (IntPtr w = IntPtr.Zero; (w = FindWindowEx(IntPtr.Zero, w, kind, null)) != IntPtr.Zero; )
                    if (Place(w).IntersectsWith(screen)) return w;
            return IntPtr.Zero;
        }

        public int Seen(Rectangle screen)
        {
            IntPtr w = On(screen);
            if (w != bar && w != IntPtr.Zero)
            {
                Unhook();
                bar = w;
                int process, thread = GetWindowThreadProcessId(w, out process);
                hook = SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, moved, process, thread, 0);
            }
            Rectangle r = Rectangle.Intersect(Place(w), screen);
            return r.Width >= screen.Width / 2 && r.Bottom == screen.Bottom && r.Height <= Most ? r.Height : 0;
        }

        void Unhook() { if (hook != IntPtr.Zero) UnhookWinEvent(hook); hook = bar = IntPtr.Zero; }

        public void Leave() { Unhook(); later.Stop(); if (Visible) Hide(); }

        protected override void Dispose(bool disposing) { Unhook(); if (disposing) later.Dispose(); base.Dispose(disposing); }

        public void Lie(Form on, Rectangle at, bool over, Action<Graphics> paint)
        {
            if (Bounds != at) Bounds = at;
            using (Bitmap b = new Bitmap(at.Width, at.Height, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(b)) paint(g);
                Layered.Put(Handle, b);
            }
            if (!Visible) Show(on);
            later.Stop();
            if (over) { Raise(); later.Start(); } else SetWindowPos(Handle, (IntPtr)(-2), 0, 0, 0, 0, 0x213);
        }
    }

    sealed class WindowButtons : Control
    {
        static readonly string[] Names = { "Minimize", "Maximize", "Close" };
        Theme th = Theme.Light(Color.SteelBlue);
        int hot = -1, pressed = -1;
        bool awake = true;
        public event Action<int> Chosen;

        public WindowButtons()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleName = "Window";
            AccessibleRole = AccessibleRole.TitleBar;
            Size = Wanted;
            glow = Glows.Hover(this);
            push = Glows.Press(this);
        }

        readonly Glows glow, push;

        protected override void Dispose(bool disposing)
        {
            if (disposing) { glow.Dispose(); push.Dispose(); }
            base.Dispose(disposing);
        }

        static string Key(int i) { return i < 0 ? null : Names[i]; }

        public static Size Wanted { get { return new Size(UI.S(42) * 3, UI.S(34)); } }

        public int Hot { get { return hot; } set { if (hot == value) return; hot = value; glow.To(Key(value)); } }
        public int Pressed { get { return pressed; } set { if (pressed == value) return; pressed = value; push.To(Key(value)); } }
        public bool Awake { set { if (awake == value) return; awake = value; Invalidate(); } }

        public void SetTheme(Theme t, Color on) { th = t; BackColor = on; Invalidate(); }

        Rectangle Spot(int i) { int w = UI.S(42); return new Rectangle(i * w, 0, w, Height); }

        public int At(Point p, bool full)
        {
            if (!Visible) return -1;
            if (full) { if (p.Y < 0) p.Y = 0; if (p.X >= Width && p.X < Width + UI.S(16)) p.X = Width - 1; }
            for (int i = 0; i < 3; i++) if (Spot(i).Contains(p)) return i;
            return -1;
        }

        int down = -1;

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Hot = At(e.Location, false); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hot = -1; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Pressed = down = e.Button == MouseButtons.Left ? At(e.Location, false) : -1;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int was = down;
            Pressed = down = -1;
            if (was >= 0 && At(e.Location, false) == was && Chosen != null) Chosen(was);
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new PartsAccessible(this, Parts); }

        List<AccPart> Parts()
        {
            List<AccPart> l = new List<AccPart>();
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                Form f = FindForm();
                l.Add(new AccPart(Spot(i), i == 1 && f != null && f.WindowState == FormWindowState.Maximized ? "Restore" : Names[i], AccessibleRole.PushButton, delegate { if (Chosen != null) Chosen(k); }));
            }
            return l;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Backdrop.Behind(g, this, th);
            Form f = FindForm();
            bool full = f != null && f.WindowState == FormWindowState.Maximized;
            for (int i = 0; i < 3; i++)
            {
                Rectangle r = Spot(i);
                float heat = glow[Key(i)], press = push[Key(i)];
                bool close = i == 2 && !th.HighContrast;
                Color ink = Theme.Blend(awake ? Theme.Blend(th.ChromeFore, th.Pane, 0.22) : th.ChromeDim, close ? Color.White : th.ChromeFore, heat);
                if (close) Glows.Shrink(g, r, press, delegate { Glyphs.Hover(g, th, Theme.Blend(Color.FromArgb(0xD1, 0x34, 0x38), Color.Black, 0.16 * press), r, Relief.Round, heat); });
                else Glyphs.Hover(g, th, th.TabHover, r, Relief.Round, heat, press);
                int s = UI.S(10), x = r.X + (r.Width - s) / 2, y = r.Y + (r.Height - s) / 2;
                float line = Math.Max(1f, UI.Scale);
                using (Pen p = new Pen(ink, line))
                {
                    if (i == 0) g.DrawLine(p, x, y + s / 2, x + s, y + s / 2);
                    else if (i == 1)
                    {
                        if (!full) g.DrawRectangle(p, x, y, s, s);
                        else
                        {
                            int d = Math.Max(2, UI.S(2));
                            g.DrawRectangle(p, x, y + d, s - d, s - d);
                            g.DrawLines(p, new[] { new Point(x + d, y + d), new Point(x + d, y), new Point(x + s, y), new Point(x + s, y + s - d), new Point(x + s - d, y + s - d) });
                        }
                    }
                    else
                    {
                        SmoothingMode sm = g.SmoothingMode;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.DrawLine(p, x, y, x + s, y + s);
                        g.DrawLine(p, x + s, y, x, y + s);
                        g.SmoothingMode = sm;
                    }
                }
            }
        }
    }

    static class Layered
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Blend { public byte Op, Flags, Alpha, Format; }

        [StructLayout(LayoutKind.Sequential)]
        struct Pair { public int X, Y; }

        [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr w, IntPtr screen, IntPtr at, ref Pair size, IntPtr from, ref Pair start, int key, ref Blend b, int flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

        public static void Put(IntPtr window, Bitmap b)
        {
            IntPtr dc = CreateCompatibleDC(IntPtr.Zero), bits = b.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, bits);
            Pair size = new Pair { X = b.Width, Y = b.Height }, zero = new Pair();
            Blend how = new Blend { Alpha = 255, Format = 1 };
            UpdateLayeredWindow(window, IntPtr.Zero, IntPtr.Zero, ref size, dc, ref zero, 0, ref how, 2);
            SelectObject(dc, old);
            DeleteObject(bits);
            DeleteDC(dc);
        }
    }

    sealed class EdgeFade : Control
    {
        readonly bool top;
        Color back;

        public EdgeFade(bool top)
        {
            this.top = top;
            Visible = false;
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.Graphic;
        }

        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80020; return p; } }

        public void Set(Color c, Rectangle at)
        {
            if (c == back && at == Bounds) return;
            back = c;
            Bounds = at;
            Draw();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Draw(); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; }
            base.WndProc(ref m);
        }

        void Draw()
        {
            if (!IsHandleCreated || Width < 1 || Height < 1 || !Halo.Possible) return;
            using (Bitmap b = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(b)) Onto(g, new Rectangle(0, 0, Width, Height));
                Layered.Put(Handle, b);
            }
        }

        public void Onto(Graphics g, Rectangle at)
        {
            for (int y = 0; y < at.Height; y++)
            {
                double t = (y + 0.5) / at.Height;
                if (top) t = 1 - t;
                using (SolidBrush k = new SolidBrush(Color.FromArgb((int)Math.Round(255 * t * t * (3 - 2 * t)), back))) g.FillRectangle(k, at.X, at.Y + y, at.Width, 1);
            }
        }
    }
}
