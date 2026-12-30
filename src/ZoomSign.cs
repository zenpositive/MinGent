using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace MinGent
{
    static class ZoomSign
    {
        static Halo halo;
        static IntPtr owner;
        static Timer rest;

        public static void Show(Control over, Theme theme, double percent)
        {
            Form form = over == null ? null : over.FindForm();
            if (form == null || theme == null || !Halo.Possible || !over.IsHandleCreated || !over.Visible || !form.Visible) return;
            string text = Math.Round(percent).ToString(CultureInfo.InvariantCulture) + "%";
            Size t = TextRenderer.MeasureText(text, UI.Font, Size.Empty, TextFormatFlags.NoPadding), box = new Size(t.Width + UI.S(30), t.Height + UI.S(14));
            Rectangle at = new Rectangle(over.PointToScreen(new Point((over.ClientSize.Width - box.Width) / 2, UI.S(14))), box);
            if (halo != null && owner != form.Handle) { halo.Dispose(); halo = null; }
            if (halo == null) { owner = form.Handle; halo = new Halo(owner); }
            using (Bitmap face = new Bitmap(box.Width, box.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(face))
                {
                    g.Clear(theme.MenuBack);
                    TextRenderer.DrawText(g, text, UI.Font, new Rectangle(Point.Empty, box), theme.MenuFore, theme.MenuBack, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                halo.Card(at, UI.S(10), theme, theme.MenuBack, 0, theme.MenuBack, Relief.Pop, 1, face);
            }
            halo.ShowBelow(IntPtr.Zero);
            if (rest == null)
            {
                rest = new Timer { Interval = 1100 };
                rest.Tick += delegate { rest.Stop(); if (halo != null) halo.Hide(); };
            }
            rest.Stop();
            rest.Start();
        }
    }
}
