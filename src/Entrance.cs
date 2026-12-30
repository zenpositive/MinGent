using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MinGent
{
    sealed class Entrance
    {
        [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int what, ref int value, int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w, int what, out Box value, int size);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

        const int Still = 3, Bounds = 9, Cloak = 13;

        readonly Form form;
        readonly Func<Theme> theme;
        readonly IntPtr window;
        readonly System.Threading.Timer guard;
        bool hidden;

        static bool Set(IntPtr w, int what, bool on)
        {
            int v = on ? 1 : 0;
            try { return DwmSetWindowAttribute(w, what, ref v, 4) == 0; } catch (Exception) { return false; }
        }

        public Entrance(Form f, Func<Theme> t)
        {
            form = f;
            theme = t;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            window = f.Handle;
            Set(window, Still, true);
            hidden = Set(window, Cloak, true);
            if (hidden) guard = new System.Threading.Timer(delegate { Set(window, Cloak, false); }, null, 4000, Timeout.Infinite);
            else Set(window, Still, false);
        }

        void Show()
        {
            if (!hidden) return;
            hidden = false;
            guard.Dispose();
            Set(window, Cloak, false);
            Set(window, Still, false);
        }

        public void Play()
        {
            if (!hidden) return;
            try
            {
                Native.PaintNow(form);
                if (form.WindowState != FormWindowState.Minimized && GetForegroundWindow() == window && Stage.Possible(form) && Rise()) return;
            }
            catch (Exception ex) { Program.LogError(ex); }
            Show();
        }

        static Color Border(Theme th)
        {
            if (!th.WindowBorder.IsEmpty) return th.WindowBorder;
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                    if (k != null && k.GetValue("ColorPrevalence") is int && (int)k.GetValue("ColorPrevalence") == 1 && k.GetValue("AccentColor") is int)
                    {
                        int c = (int)k.GetValue("AccentColor");
                        return Color.FromArgb(c & 255, (c >> 8) & 255, (c >> 16) & 255);
                    }
            }
            catch (Exception) { }
            return Color.FromArgb(0x66, 0x75, 0x75, 0x75);
        }

        bool Rise()
        {
            Box b;
            if (DwmGetWindowAttribute(window, Bounds, out b, 16) != 0) return false;
            Rectangle seen = Rectangle.FromLTRB(b.Left, b.Top, b.Right, b.Bottom);
            bool full = form.WindowState == FormWindowState.Maximized;
            if (full) seen = Rectangle.Intersect(seen, Screen.FromControl(form).WorkingArea);
            if (seen.Width < 40 || seen.Height < 40) return false;
            Theme th = theme();
            int radius = full || Environment.OSVersion.Version.Build < 22000 ? 0 : UI.S(8), pad = full ? 0 : Relief.Reach(Relief.Window);
            using (Bitmap whole = Halo.Face(form))
            using (Bitmap look = new Bitmap(seen.Width + 2 * pad, seen.Height + 2 * pad, PixelFormat.Format32bppPArgb))
            {
                if (whole == null) return false;
                Rectangle inside = form.RectangleToScreen(form.ClientRectangle), at = new Rectangle(pad, pad, seen.Width, seen.Height);
                using (Graphics g = Graphics.FromImage(look))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    if (!full) Relief.Shadow(g, at, radius, th, Relief.Window);
                    Rectangle body = Rectangle.Intersect(inside, full ? seen : Rectangle.Inflate(seen, -1, -1));
                    if (body.Width < 10 || body.Height < 10) return false;
                    using (Bitmap solid = Stage.Solid(whole.Clone(new Rectangle(body.X - form.Left, body.Y - form.Top, body.Width, body.Height), PixelFormat.Format32bppRgb)))
                    using (TextureBrush k = new TextureBrush(solid, WrapMode.Clamp))
                    {
                        Rectangle to = new Rectangle(pad + body.X - seen.X, pad + body.Y - seen.Y, body.Width, body.Height);
                        k.TranslateTransform(to.X, to.Y);
                        int inner = Math.Max(0, radius - 1);
                        using (GraphicsPath p = Relief.Shape(to, inner, inner, inner, inner)) g.FillPath(k, p);
                    }
                    if (!full)
                        using (GraphicsPath p = Relief.Shape(at, radius, radius, radius, radius))
                        using (Pen k = new Pen(Border(th), 2))
                        {
                            g.SetClip(p);
                            g.DrawPath(k, p);
                            g.ResetClip();
                        }
                }
                Rectangle area = new Rectangle(seen.X - pad, seen.Y - pad, look.Width, look.Height);
                float cx = look.Width / 2f, cy = look.Height / 2f;
                return Veil.Play(area, delegate(Layer top)
                {
                    top.Add(look, 0, 0).Scale(full ? 0.985 : 0.965, 1, cx, cy, 260, 0, Curve.Out).Fade(0, 1, 200, 0, Curve.Out);
                }, null, Show, null);
            }
        }
    }
}
