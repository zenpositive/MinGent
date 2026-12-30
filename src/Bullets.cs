using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MinGent
{
    sealed class Bullets : NativeWindow
    {
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w, int m, IntPtr a, IntPtr b);

        readonly TextBox box;
        readonly Theme th;
        bool drawing;

        static int Room { get { return UI.S(16); } }

        public Bullets(TextBox box, Theme th)
        {
            this.box = box;
            this.th = th;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            box.HandleCreated += delegate { Begin(); };
            box.HandleDestroyed += delegate { ReleaseHandle(); };
            box.TextChanged += delegate { Draw(); };
            if (box.IsHandleCreated) Begin();
        }

        void Begin()
        {
            AssignHandle(box.Handle);
            SendMessage(box.Handle, 0xD3, (IntPtr)1, (IntPtr)Room);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x30) SendMessage(box.Handle, 0xD3, (IntPtr)1, (IntPtr)Room);
            if (m.Msg == 0x0F || m.Msg == 0x115 || m.Msg == 0x20A || m.Msg == 0x100 || m.Msg == 0x102 || m.Msg == 0x14) Draw();
        }

        void Draw()
        {
            if (drawing || !box.IsHandleCreated || !box.Visible) return;
            drawing = true;
            try
            {
                int high = box.Font.Height, r = Math.Max(2, UI.S(2)), x = UI.S(4);
                using (Graphics g = Graphics.FromHwnd(box.Handle))
                using (SolidBrush back = new SolidBrush(box.BackColor))
                using (SolidBrush ink = new SolidBrush(th.HighContrast ? th.Fore : th.ChromeDim))
                {
                    g.FillRectangle(back, 0, 0, Room, box.ClientSize.Height);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    string t = box.Text;
                    for (int i = 0; i >= 0 && i <= t.Length;)
                    {
                        int y = i < t.Length ? box.GetPositionFromCharIndex(i).Y : i == 0 ? 0 : box.GetPositionFromCharIndex(i - 1).Y + high, end = t.IndexOf('\n', i);
                        if (y > box.ClientSize.Height) break;
                        bool empty = i >= t.Length || t[i] == '\r' || t[i] == '\n';
                        if (y > -high && (!empty || box.Focused && box.SelectionStart == i)) g.FillEllipse(ink, x, y + high / 2f - r + UI.S(1), 2 * r, 2 * r);
                        if (end < 0) break;
                        i = end + 1;
                    }
                }
            }
            catch (Exception) { }
            finally { drawing = false; }
        }
    }
}
