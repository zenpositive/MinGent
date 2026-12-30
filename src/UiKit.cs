using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace MinGent
{
    static partial class Glyphs
    {
        public static void Soften(Graphics g, Rectangle area, Color ground, int above, int below)
        {
            int h = UI.S(26);
            if (area.Height < h * 3) return;
            for (int side = 0; side < 2; side++)
            {
                int a = 255 * Math.Max(0, Math.Min(h, side == 0 ? above : below)) / h;
                if (a == 0) continue;
                Rectangle at = new Rectangle(area.X, side == 0 ? area.Y : area.Bottom - h, area.Width, h);
                Color full = Color.FromArgb(a, ground), none = Color.FromArgb(0, ground);
                using (System.Drawing.Drawing2D.LinearGradientBrush b = new System.Drawing.Drawing2D.LinearGradientBrush(Rectangle.Inflate(at, 0, 1), side == 0 ? full : none, side == 0 ? none : full, 90f)) { b.WrapMode = System.Drawing.Drawing2D.WrapMode.TileFlipXY; g.FillRectangle(b, at); }
            }
        }

        static Pen StrokePen(Color c, float w)
        {
            Pen p = new Pen(c, w);
            p.StartCap = p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        public static bool Draw(string name, Graphics g, Rectangle r, Color c)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (AppIcons.Draw(name, g, r, c)) return true;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(r.Width, r.Height);
            float u = Math.Min(s, UI.S(16)) / 16f;
            float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f;
            float w = Math.Max(1.25f, 1.4f * UI.Scale);
            bool done = true;
            using (Pen p = StrokePen(c, w))
            using (SolidBrush b = new SolidBrush(c))
            {
                switch (name)
                {
                    case "stop":
                        FillRound(g, c, new Rectangle((int)(cx - 4.5f * u), (int)(cy - 4.5f * u), (int)(9 * u), (int)(9 * u)), Math.Max(1, (int)(2 * u)));
                        break;
                    case "play":
                        {
                            PointF[] tri = { new PointF(cx - 3.2f * u, cy - 5f * u), new PointF(cx + 5f * u, cy), new PointF(cx - 3.2f * u, cy + 5f * u) };
                            g.FillPolygon(b, tri);
                            g.DrawPolygon(p, tri);
                            break;
                        }
                    case "pause":
                        FillRound(g, c, new Rectangle((int)Math.Round(cx - 4.6f * u), (int)Math.Round(cy - 5.5f * u), Math.Max(2, (int)Math.Round(3.2f * u)), (int)Math.Round(11f * u)), 1);
                        FillRound(g, c, new Rectangle((int)Math.Round(cx + 1.4f * u), (int)Math.Round(cy - 5.5f * u), Math.Max(2, (int)Math.Round(3.2f * u)), (int)Math.Round(11f * u)), 1);
                        break;
                    case "dot":
                        g.FillEllipse(b, cx - 2.5f * u, cy - 2.5f * u, 5f * u, 5f * u);
                        break;
                    case "more":
                        for (int i = -1; i <= 1; i++)
                            g.FillEllipse(b, cx + i * 5f * u - 1.5f * u, cy - 1.5f * u, 3f * u, 3f * u);
                        break;
                    default:
                        done = false;
                        break;
                }
            }
            g.SmoothingMode = old;
            return done;
        }

        static void DrawRoundF(Graphics g, Pen p, RectangleF r, float rad)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                float d = rad * 2;
                path.AddArc(r.Left, r.Top, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                g.DrawPath(p, path);
            }
        }

        static Icon blankIcon;

        public static Icon BlankIcon()
        {
            if (blankIcon != null) return blankIcon;
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
            {
                System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms);
                w.Write((short)0);
                w.Write((short)1);
                w.Write((short)1);
                w.Write((byte)16);
                w.Write((byte)16);
                w.Write((byte)0);
                w.Write((byte)0);
                w.Write((short)1);
                w.Write((short)32);
                w.Write(40 + 16 * 16 * 4 + 16 * 4);
                w.Write(22);
                w.Write(40);
                w.Write(16);
                w.Write(32);
                w.Write((short)1);
                w.Write((short)32);
                w.Write(0);
                w.Write(16 * 16 * 4 + 16 * 4);
                w.Write(0);
                w.Write(0);
                w.Write(0);
                w.Write(0);
                w.Write(new byte[16 * 16 * 4]);
                for (int i = 0; i < 16 * 4; i++) w.Write((byte)0xFF);
                w.Flush();
                ms.Position = 0;
                blankIcon = new Icon(ms);
            }
            return blankIcon;
        }

        public const int Still = 14;

        public static void Lit(string name, Graphics g, Rectangle r, Color ink, Color still, float t, float enter, bool moving)
        {
            if (moving && AppIcons.Play(name, g, r, ink, t, enter)) return;
            if (moving) still = Color.FromArgb((int)Math.Round(255 * (0.7 + 0.3 * Math.Cos(t * 2 * Math.PI / 1.44))), still);
            Draw(name, g, r, still);
        }

        public static void Spinner(Graphics g, Rectangle r, Color c, int phase)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(r.Width, r.Height) - UI.S(4);
            float x = r.Left + (r.Width - s) / 2f, y = r.Top + (r.Height - s) / 2f;
            using (Pen bg = new Pen(Color.FromArgb(50, c), Math.Max(1.5f, 1.6f * UI.Scale)))
                g.DrawEllipse(bg, x, y, s, s);
            using (Pen p = StrokePen(c, Math.Max(1.5f, 1.6f * UI.Scale)))
                g.DrawArc(p, x, y, s, s, (phase * 30) % 360, 100);
            g.SmoothingMode = old;
        }
    }

    class GlyphToolButton : ToolStripButton
    {
        readonly string glyph;
        Theme th;

        public GlyphToolButton(string glyph, string name, string shortcut)
        {
            this.glyph = glyph;
            DisplayStyle = ToolStripItemDisplayStyle.None;
            AutoSize = false;
            Size = new Size(UI.S(28), UI.S(22));
            ToolTipText = shortcut == null ? name : name + " (" + shortcut + ")";
            AccessibleName = name;
            AccessibleRole = AccessibleRole.PushButton;
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Color c;
            if (th == null) c = Enabled ? SystemColors.ControlText : SystemColors.GrayText;
            else if (!Enabled) c = th.MenuDisabled;
            else if (Selected && !Pressed && !th.MenuHoverFore.IsEmpty) c = th.MenuHoverFore;
            else c = th.ChromeFore;
            Glyphs.Draw(glyph, e.Graphics, new Rectangle(0, 0, Width, Height), c);
        }
    }

    sealed class AccPart
    {
        public readonly Rectangle Area;
        public readonly string Name;
        public readonly AccessibleRole Role;
        public readonly Action Press;
        public AccessibleStates State;

        public AccPart(Rectangle area, string name, AccessibleRole role, Action press) { Area = area; Name = name; Role = role; Press = press; }
    }

    sealed class PartsAccessible : Control.ControlAccessibleObject
    {
        readonly Control owner;
        readonly Func<List<AccPart>> read;
        List<AccPart> now = new List<AccPart>();

        public PartsAccessible(Control c, Func<List<AccPart>> parts) : base(c) { owner = c; read = parts; }

        public override int GetChildCount()
        {
            now = read();
            foreach (Control c in owner.Controls) if (c.Visible) { Control k = c; now.Add(new AccPart(c.Bounds, null, AccessibleRole.None, delegate { k.Focus(); })); }
            return now.Count;
        }

        public override AccessibleObject GetChild(int index)
        {
            if (now.Count == 0) GetChildCount();
            if (index < 0 || index >= now.Count) return null;
            AccPart p = now[index];
            if (p.Name != null) return new One(this, owner, p, index);
            foreach (Control c in owner.Controls) if (c.Visible && c.Bounds == p.Area) return c.AccessibilityObject;
            return null;
        }

        public override AccessibleObject HitTest(int x, int y)
        {
            Point at = owner.PointToClient(new Point(x, y));
            GetChildCount();
            for (int i = now.Count - 1; i >= 0; i--) if (now[i].Press != null && now[i].Area.Contains(at)) return GetChild(i);
            for (int i = 0; i < now.Count; i++) if (now[i].Area.Contains(at)) return GetChild(i);
            return owner.ClientRectangle.Contains(at) ? this : null;
        }

        sealed class One : AccessibleObject
        {
            readonly PartsAccessible parent;
            readonly Control owner;
            readonly AccPart part;
            readonly int index;

            public One(PartsAccessible a, Control c, AccPart p, int i) { parent = a; owner = c; part = p; index = i; }
            public override string Name { get { return part.Name; } set { } }
            public override AccessibleRole Role { get { return part.Role; } }
            public override AccessibleObject Parent { get { return parent; } }
            public override Rectangle Bounds { get { return owner.IsHandleCreated ? owner.RectangleToScreen(part.Area) : Rectangle.Empty; } }
            public override AccessibleStates State { get { return part.State | (owner.ClientRectangle.IntersectsWith(part.Area) ? 0 : AccessibleStates.Offscreen); } }
            public override string DefaultAction { get { return part.Press == null ? null : part.Role == AccessibleRole.Link ? "Open" : "Press"; } }
            public override void DoDefaultAction() { if (part.Press != null && owner.IsHandleCreated) owner.BeginInvoke(part.Press); }
            public override void Select(AccessibleSelection how) { if ((how & AccessibleSelection.TakeSelection) != 0) DoDefaultAction(); }
            public override AccessibleObject Navigate(AccessibleNavigation to)
            {
                if (to == AccessibleNavigation.Next || to == AccessibleNavigation.Down) return parent.GetChild(index + 1);
                if (to == AccessibleNavigation.Previous || to == AccessibleNavigation.Up) return parent.GetChild(index - 1);
                return base.Navigate(to);
            }
        }
    }

    static class Ready
    {
        public static void Soon()
        {
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                System.Threading.Thread.Sleep(1800);
                foreach (Type k in new[] { typeof(ThemedForm), typeof(SettingsDialog), typeof(Sheet), typeof(Halo), typeof(Veil), typeof(Stage), typeof(Layer), typeof(Compositor), typeof(Card), typeof(SwitchRow), typeof(FieldRow), typeof(Segmented), typeof(NavList), typeof(ScrollHost), typeof(EdgeFade), typeof(ThemedCombo), typeof(InputBox), typeof(CueTextBox), typeof(PillButton), typeof(ApiKeyRow), typeof(CloseButton), typeof(PageTurn), typeof(Soft), typeof(Relief), typeof(Fonts), typeof(Words), typeof(ModelLibraryDialog), typeof(RowList), typeof(PopupSkin), typeof(Menus), typeof(ChoicePopup), typeof(ChoiceList), typeof(Alert), typeof(UpdateWindow), typeof(TextPrompt) }) Prepare(k);
            });
            t.IsBackground = true;
            t.Priority = System.Threading.ThreadPriority.Lowest;
            t.Start();
        }

        static void Prepare(Type t)
        {
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            foreach (System.Reflection.MemberInfo i in t.GetMembers(all))
            {
                System.Reflection.MethodBase m = i as System.Reflection.MethodBase;
                if (m == null || m.IsAbstract || m.ContainsGenericParameters) continue;
                try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch (Exception) { }
            }
            foreach (Type n in t.GetNestedTypes(all)) if (!n.ContainsGenericParameters) Prepare(n);
        }
    }

    static class Menus
    {
        public static int Room(Control chip, int gap, bool down)
        {
            Rectangle wa = Screen.FromControl(chip).WorkingArea;
            int top = chip.PointToScreen(Point.Empty).Y, rim = UI.S(8);
            return down ? wa.Bottom - rim - top - chip.Height - gap : top - gap - wa.Top - rim;
        }

        public static int Beside(Control chip, int gap, int wide, out int x)
        {
            Rectangle wa = Screen.FromControl(chip).WorkingArea;
            int rim = UI.S(8), left = chip.PointToScreen(Point.Empty).X;
            x = left - gap - wide;
            if (x < wa.Left + rim) x = left + chip.Width + gap;
            return x + wide > wa.Right - rim ? 0 : wa.Height - 2 * rim;
        }

        public static void Open(ToolStripDropDown m, Control chip, int gap, bool down)
        {
            try
            {
                Size full = m.AutoSize ? m.GetPreferredSize(Size.Empty) : m.Size;
                int above = Room(chip, gap, false), below = Room(chip, gap, true), tall = full.Height, x, whole = tall > above && tall > below ? Beside(chip, gap, full.Width, out x) : x = 0;
                if (whole > Math.Max(above, below))
                {
                    Rectangle wa = Screen.FromControl(chip).WorkingArea;
                    int top = chip.PointToScreen(Point.Empty).Y, h = Math.Min(tall, whole), y = down ? top : top + chip.Height - h;
                    if (tall > whole && m is ThemedMenu) m.MaximumSize = new Size(m.MaximumSize.Width, whole);
                    m.Show(new Point(x, Math.Max(wa.Top + UI.S(8), Math.Min(wa.Bottom - UI.S(8) - h, y))));
                    return;
                }
                if (down ? tall > below : tall > above) down = tall <= (down ? above : below) ? !down : below > above;
                if (tall > (down ? below : above) && m is ThemedMenu) m.MaximumSize = new Size(m.MaximumSize.Width, Math.Max(UI.S(160), down ? below : above));
            }
            catch (Exception) { down = false; }
            Drop(m, chip, chip.ClientRectangle, gap, down);
        }

        public static void Drop(ToolStripDropDown m, Control host, Rectangle at, int gap, bool down)
        {
            bool right = false;
            try
            {
                Rectangle room = Screen.FromControl(host).WorkingArea, b = host.RectangleToScreen(at);
                Form f = host.FindForm();
                if (f != null) room = Rectangle.Intersect(room, f.Bounds);
                int wide = (m.AutoSize ? m.GetPreferredSize(Size.Empty) : m.Size).Width;
                right = Math.Max(0, b.Left + wide - room.Right) < Math.Max(0, room.Left - (b.Right - wide));
            }
            catch (Exception) { }
            Point p = new Point(right ? at.Left : at.Right, down ? at.Bottom + gap : at.Top - gap);
            m.Show(host, p, down ? right ? ToolStripDropDownDirection.BelowRight : ToolStripDropDownDirection.BelowLeft : right ? ToolStripDropDownDirection.AboveRight : ToolStripDropDownDirection.AboveLeft);
        }

        public static ContextMenuStrip Create(Theme t)
        {
            ContextMenuStrip m = new ThemedMenu();
            m.Renderer = new ThemedRenderer(t);
            m.BackColor = t.MenuBack;
            m.Font = UI.Font;
            m.ShowImageMargin = false;
            m.ShowCheckMargin = false;
            m.ItemAdded += delegate (object o, ToolStripItemEventArgs e)
            {
                ToolStripMenuItem mi = e.Item as ToolStripMenuItem;
                if (mi == null) return;
                if (mi.Checked) m.ShowCheckMargin = true;
                mi.CheckedChanged += delegate { if (mi.Checked) m.ShowCheckMargin = true; };
            };
            Prepare(m);
            return m;
        }

        static readonly List<ToolStripDropDown> open = new List<ToolStripDropDown>();

        public static void Drop(Control owner, ToolStripDropDown m)
        {
            if (owner.IsHandleCreated && !owner.IsDisposed) owner.BeginInvoke(new Action(delegate { m.Dispose(); }));
        }

        public static void Track(ToolStripDropDown m)
        {
            m.Opened += delegate { if (!open.Contains(m)) open.Add(m); };
            m.Closed += delegate { open.Remove(m); };
            m.Disposed += delegate { open.Remove(m); };
        }

        public static void CloseAll()
        {
            foreach (ToolStripDropDown m in open.ToArray())
            {
                try { m.Close(); } catch { }
            }
            open.Clear();
        }

        public static void Prepare(ToolStripDropDown m)
        {
            Track(m);
            new PopupSkin(m, delegate { ThemedRenderer r = m.Renderer as ThemedRenderer; return r != null ? r.Th : Theme.Light(Color.SteelBlue); });
            if (!(m is ThemedMenu)) m.Padding = new Padding(UI.S(2), UI.S(4), UI.S(2), UI.S(4));
            foreach (ToolStripItem it in m.Items) Pad(it);
            m.ItemAdded += delegate (object o, ToolStripItemEventArgs e) { Pad(e.Item); };
        }

        public static void Round(ToolStripDropDown m)
        {
            ThemedRenderer r = m.Renderer as ThemedRenderer;
            if (r != null) m.BackColor = r.Th.MenuBack;
        }

        static void Pad(ToolStripItem it)
        {
            NoteMenuItem note = it as NoteMenuItem;
            MeterMenuItem meter = it as MeterMenuItem;
            if (note != null) it.Padding = new Padding(it.Padding.Left, note.Heading ? UI.S(6) : 0, it.Padding.Right, note.Heading ? UI.S(2) : UI.S(4));
            else if (meter != null) it.Padding = new Padding(it.Padding.Left, UI.S(4), it.Padding.Right, meter.Extra);
            else if (it is ChoiceMenuItem) it.Padding = new Padding(it.Padding.Left, UI.S(7), it.Padding.Right, ((ChoiceMenuItem)it).Extra);
            else if (it is ToolStripMenuItem) it.Padding = new Padding(it.Padding.Left, UI.S(6), it.Padding.Right, UI.S(6));
            else if (it is ToolStripSeparator) it.Margin = new Padding(0, UI.S(3), 0, UI.S(3));
        }

        public static ToolStripMenuItem Item(string text, bool check, EventHandler click)
        {
            ToolStripMenuItem mi = new ToolStripMenuItem(Fonts.Dots(text));
            mi.Checked = check;
            if (click != null) mi.Click += click;
            return mi;
        }

        public static ToolStripMenuItem Detail(string text, string detail, bool check, EventHandler click)
        {
            DetailMenuItem mi = new DetailMenuItem(Fonts.Dots(text), detail);
            mi.Checked = check;
            if (click != null) mi.Click += click;
            return mi;
        }

        public static ToolStripMenuItem Choice(string text, string below, bool check, EventHandler click)
        {
            ChoiceMenuItem mi = new ChoiceMenuItem(Fonts.Dots(text), below);
            mi.Checked = check;
            if (click != null) mi.Click += click;
            return mi;
        }

        public static ToolStripItem Header(string text, Theme t)
        {
            return Header(text, "", t);
        }

        public static ToolStripItem Header(string text, string detail, Theme t)
        {
            NoteMenuItem l = new NoteMenuItem(Fonts.Dots(text), detail, true);
            l.ForeColor = t.ChromeDim;
            l.Font = Fonts.SmallSemi;
            return l;
        }

        public static ToolStripItem Hint(string text, Theme t)
        {
            NoteMenuItem l = new NoteMenuItem(text, "", false);
            l.ForeColor = t.ChromeDim;
            l.Font = Fonts.Note;
            return l;
        }
    }

    static class CopyBoard
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        static extern bool OpenClipboard(IntPtr owner);
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        static extern bool EmptyClipboard();
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetClipboardData(uint format, IntPtr data);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool CloseClipboard();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GlobalLock(IntPtr mem);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool GlobalUnlock(IntPtr mem);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GlobalFree(IntPtr mem);

        public static bool SetText(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n").Replace('\0', ' ');
            for (int i = 0; i < 40; i++)
            {
                if (Put(s)) return true;
                System.Threading.Thread.Sleep(i < 10 ? 10 : 30);
            }
            try { Clipboard.SetText(s); return true; } catch (Exception) { return false; }
        }

        static bool Put(string s)
        {
            try
            {
                Form own = Form.ActiveForm ?? (Application.OpenForms.Count > 0 ? Application.OpenForms[0] : null);
                if (!OpenClipboard(own != null && own.IsHandleCreated && !own.InvokeRequired ? own.Handle : IntPtr.Zero)) return false;
                IntPtr mem = IntPtr.Zero;
                try
                {
                    if (!EmptyClipboard()) return false;
                    byte[] raw = System.Text.Encoding.Unicode.GetBytes(s + "\0");
                    mem = GlobalAlloc(0x0002, new UIntPtr((uint)raw.Length));
                    if (mem == IntPtr.Zero) return false;
                    IntPtr at = GlobalLock(mem);
                    if (at == IntPtr.Zero) return false;
                    System.Runtime.InteropServices.Marshal.Copy(raw, 0, at, raw.Length);
                    GlobalUnlock(mem);
                    if (SetClipboardData(13, mem) == IntPtr.Zero) return false;
                    mem = IntPtr.Zero;
                    return true;
                }
                finally
                {
                    if (mem != IntPtr.Zero) GlobalFree(mem);
                    CloseClipboard();
                }
            }
            catch (Exception) { return false; }
        }
    }

    class WheelAcc
    {
        int rem;

        public int Take(int delta, int unit)
        {
            if ((rem > 0 && delta < 0) || (rem < 0 && delta > 0)) rem = 0;
            long total = (long)delta * unit + rem;
            long n = total / 120;
            rem = (int)(total - n * 120);
            return (int)n;
        }

        public int Notches(int delta) { return Take(delta, 1); }
    }

    class ThemedMenu : ContextMenuStrip
    {
        readonly Tween top, tall, seen;
        ToolStripItem lit;

        public ThemedMenu()
        {
            top = new Tween(this, 0, Invalidate);
            tall = new Tween(this, 0, Invalidate);
            seen = new Tween(this, 0, Invalidate);
        }

        protected override Padding DefaultPadding { get { return new Padding(UI.S(12), UI.S(6), UI.S(6), UI.S(6)); } }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg >= 0x200 && m.Msg <= 0x209 && Items.Count > 0)
            {
                long at = m.LParam.ToInt64();
                int x = (short)(at & 0xFFFF);
                if (x >= UI.S(6) && x < Padding.Left) m.LParam = new IntPtr((at & 0xFFFF0000L) | (uint)(Padding.Left + 1));
            }
            base.WndProc(ref m);
        }

        void Aim()
        {
            ToolStripItem on = null;
            foreach (ToolStripItem it in Items) if (it.Selected && it.CanSelect && it is ToolStripMenuItem) on = it;
            if (on == lit) return;
            bool was = lit != null && seen.Target > 0;
            lit = on;
            ThemedRenderer r = Renderer as ThemedRenderer;
            bool move = r == null || !r.Th.HighContrast;
            if (on == null) { seen.To(0, 120, move); return; }
            top.To(on.Bounds.Top, was ? 160 : 0, was && move);
            tall.To(on.Bounds.Height, was ? 160 : 0, was && move);
            seen.To(1, 90, move);
        }

        protected override void OnClosed(ToolStripDropDownClosedEventArgs e) { base.OnClosed(e); lit = null; seen.To(0, 0, false); }

        protected override void OnPaint(PaintEventArgs e) { Aim(); base.OnPaint(e); }

        public void Glow(Graphics g, Theme t)
        {
            if (seen.Value <= 0.01f || lit == null && seen.Target > 0) return;
            Rectangle r = new Rectangle(UI.S(6), (int)Math.Round(top.Value), Width - UI.S(12), (int)Math.Round(tall.Value));
            Color c = Theme.Blend(t.MenuBack, t.MenuHover, seen.Value);
            if (lit != null && !lit.Enabled) Glyphs.DrawRound(g, t.HighContrast ? t.MenuFore : t.Border, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), UI.S(9));
            else Glyphs.FillRound(g, c, r, Relief.Round);
        }

        protected override void Dispose(bool disposing) { if (disposing) { top.Dispose(); tall.Dispose(); seen.Dispose(); } base.Dispose(disposing); }
    }

    static class Dialogs
    {
        public static Button MakeButton(string text, Theme t, bool primary)
        {
            if (!t.HighContrast) return new PillButton(text, t, primary);
            Button b = new Button();
            b.Text = text;
            b.Font = UI.Font;
            b.UseMnemonic = false;
            b.BackColor = SystemColors.ButtonFace;
            b.ForeColor = SystemColors.ControlText;
            b.Height = Relief.High;
            b.Width = Math.Max(UI.S(80), TextRenderer.MeasureText(text, UI.Font).Width + UI.S(32));
            return b;
        }

        public static Label MakeLabel(string text, Theme t, bool dim)
        {
            Label l = new Words();
            l.Text = text;
            l.AutoSize = false;
            l.Font = UI.Font;
            l.ForeColor = dim ? t.ChromeDim : t.ChromeFore;
            l.BackColor = Color.Transparent;
            l.UseMnemonic = false;
            return l;
        }
    }
}

namespace MinGent
{
    class ButtonBar : Control
    {
        readonly List<FlatButton> buttons = new List<FlatButton>();
        readonly List<int> gaps = new List<int>();
        readonly ThemedTip tip = new ThemedTip();
        Theme th = Theme.Light(Color.SteelBlue);

        public ButtonBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tip.Dispose();
            base.Dispose(disposing);
        }

        public FlatButton Add(string glyph, string tipText, EventHandler click)
        {
            FlatButton b = new FlatButton("", glyph, false);
            b.Click += click;
            tip.SetToolTip(b, tipText);
            b.AccessibleName = tipText;
            buttons.Add(b);
            gaps.Add(0);
            Controls.Add(b);
            return b;
        }

        public void AddGap() { if (gaps.Count > 0) gaps[gaps.Count - 1] = UI.S(8); }

        readonly HashSet<FlatButton> hidden = new HashSet<FlatButton>();

        public void SetShown(FlatButton b, bool on)
        {
            if (on) hidden.Remove(b); else hidden.Add(b);
            b.Visible = on;
            PerformLayout();
        }

        public int PreferredWidth
        {
            get
            {
                int w = UI.S(10);
                for (int i = 0; i < buttons.Count; i++) if (!hidden.Contains(buttons[i])) w += UI.S(32) + UI.S(2) + gaps[i];
                return w;
            }
        }

        public void SetTheme(Theme t)
        {
            th = t;
            tip.Th = t;
            BackColor = t.Pane;
            foreach (FlatButton b in buttons) b.SetTheme(t);
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int b = UI.S(32), y = Math.Max(0, (Height - b) / 2);
            int x = UI.S(4);
            for (int i = 0; i < buttons.Count; i++)
            {
                if (hidden.Contains(buttons[i])) continue;
                buttons[i].SetBounds(x, y, b, b);
                x += b + UI.S(2) + gaps[i];
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Backdrop.Behind(e.Graphics, this, th);
        }

        protected override void WndProc(ref Message m)
        {
            if (WindowFrame.Through(this, ref m, null)) return;
            base.WndProc(ref m);
        }
    }

    static class FolderPicker
    {
        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
        class OpenDialog { }

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [System.Runtime.InteropServices.PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint count, IntPtr specs);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string name);
            void GetFileName([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] out string name);
            void SetTitle([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem item);
            void AddPlace(IShellItem item, int place);
            void SetDefaultExtension([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string extension);
            void Close(int result);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr filter);
        }

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid iid, out IntPtr result);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint form, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] out string name);
            void GetAttributes(uint mask, out uint attributes);
            void Compare(IShellItem other, uint hint, out int order);
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string path, IntPtr context, ref Guid iid, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Interface)] out IShellItem item);

        const int Cancelled = unchecked((int)0x800704C7);

        public static string Pick(IWin32Window owner, string title, string description, string start)
        {
            bool shown = false;
            try
            {
                IFileDialog d = (IFileDialog)new OpenDialog();
                try
                {
                    uint options;
                    d.GetOptions(out options);
                    d.SetOptions(options | 0x20 | 0x40 | 0x800);
                    if (!string.IsNullOrEmpty(title)) d.SetTitle(title);
                    try
                    {
                        if (!string.IsNullOrEmpty(start) && System.IO.Directory.Exists(start))
                        {
                            Guid iid = typeof(IShellItem).GUID;
                            IShellItem at;
                            SHCreateItemFromParsingName(start, IntPtr.Zero, ref iid, out at);
                            if (at != null) d.SetFolder(at);
                        }
                    }
                    catch { }
                    shown = true;
                    int hr = d.Show(owner != null ? owner.Handle : IntPtr.Zero);
                    if (hr == Cancelled) return null;
                    if (hr != 0) throw new System.Runtime.InteropServices.COMException("folder dialog", hr);
                    IShellItem picked;
                    d.GetResult(out picked);
                    string path;
                    picked.GetDisplayName(0x80058000, out path);
                    return string.IsNullOrEmpty(path) ? null : path;
                }
                finally { try { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(d); } catch { } }
            }
            catch
            {
                if (shown) return null;
            }
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = description ?? title ?? "";
                d.ShowNewFolderButton = true;
                try { if (!string.IsNullOrEmpty(start) && System.IO.Directory.Exists(start)) d.SelectedPath = start; } catch { }
                return d.ShowDialog(owner) == DialogResult.OK ? d.SelectedPath : null;
            }
        }
    }
}
