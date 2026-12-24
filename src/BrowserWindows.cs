using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace MinGent
{
    class PageDialog : ThemedForm
    {
        readonly InputBox input;

        public string Value { get { return input == null ? null : input.Box.Text; } }

        public PageDialog(Theme t, int kind, string origin, string message, string defaultText)
            : base(t, kind == 3 ? "Leave this page?" : string.IsNullOrEmpty(origin) ? "This page says" : origin + " says", 460, 200)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            int pad = UI.S(22), w = ClientSize.Width, inner = w - pad * 2, y = pad;
            Label head = Dialogs.MakeLabel(Text, Th, false);
            head.Font = Fonts.Heading;
            head.ForeColor = Th.Fore;
            head.AutoEllipsis = true;
            head.SetBounds(pad, y, inner, Fonts.Heading.Height + UI.S(2));
            Controls.Add(head);
            y += head.Height + UI.S(10);
            string msg = kind == 3 ? "Changes you made on this page may not be saved." : (message ?? "");
            if (msg.Length > 6000) msg = msg.Substring(0, 6000) + "...";
            msg = msg.Replace("\r\n", "\n");
            int need = Fonts.Height(msg.Length == 0 ? " " : msg, UI.Font, inner), most = UI.S(300);
            if (need <= most)
            {
                Label l = Dialogs.MakeLabel(msg, Th, false);
                l.ForeColor = Th.Fore;
                l.SetBounds(pad, y, inner, need + UI.S(2));
                Controls.Add(l);
                y += need + UI.S(18);
            }
            else
            {
                InputBox box = MakeField(msg.Replace("\n", "\r\n"), false, true);
                box.Area = true;
                box.Box.ReadOnly = true;
                box.Box.BackColor = Th.Card;
                box.SetBounds(pad, y, inner, most);
                Controls.Add(box);
                y += most + UI.S(18);
            }
            if (kind == 2)
            {
                input = MakeField(defaultText, false, false);
                input.SetBounds(pad, y, inner, UI.S(34));
                Controls.Add(input);
                y += UI.S(34) + UI.S(18);
            }
            Button ok = Dialogs.MakeButton(kind == 3 ? "Leave" : "OK", Th, true);
            ok.DialogResult = DialogResult.OK;
            ok.Location = new Point(w - pad - ok.Width, y);
            CancelButton = ok;
            if (kind != 0)
            {
                Button cancel = Dialogs.MakeButton(kind == 3 ? "Stay" : "Cancel", Th, false);
                cancel.DialogResult = DialogResult.Cancel;
                cancel.Location = ok.Location = new Point(w - pad - cancel.Width, y);
                ok.Location = new Point(cancel.Left - UI.S(8) - ok.Width, y);
                Controls.Add(cancel);
                CancelButton = cancel;
            }
            Controls.Add(ok);
            AcceptButton = ok;
            ClientSize = new Size(w, y + ok.Height + pad);
            Shown += delegate
            {
                if (input != null) { input.Box.Focus(); input.Box.SelectAll(); }
                else ok.Focus();
            };
        }
    }

    sealed class HeadStrip : Control
    {
        public HeadStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; }
            base.WndProc(ref m);
        }
    }

    class BrowserPopup : ThemedForm
    {
        public readonly Panel Host = new Panel();
        public readonly List<object> Keep = new List<object>();
        public ICoreWebView2Controller2 Ctl;
        public ICoreWebView2_4 View;
        readonly Theme th;
        readonly HeadStrip strip = new HeadStrip();
        string url = "", title = "";

        public BrowserPopup(Theme t, Rectangle bounds, Size client) : base(t, "Loading...", 600, 500)
        {
            th = Th;
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable;
            ShowInTaskbar = true;
            MinimizeBox = true;
            StartPosition = FormStartPosition.Manual;
            strip.Dock = DockStyle.Top;
            strip.Height = HeadH;
            strip.Paint += PaintStrip;
            Host.Dock = DockStyle.Fill;
            Host.BackColor = th.Back;
            Controls.Add(Host);
            Controls.Add(strip);
            AddClose();
            Location = bounds.Location;
            ClientSize = new Size(client.Width, client.Height + strip.Height);
            Host.Resize += delegate { Fit(); };
            Move += delegate { if (Ctl != null) { try { Ctl.NotifyParentWindowPositionChanged(); } catch { } } };
        }

        public void Attach(ICoreWebView2Controller2 c, ICoreWebView2_4 v)
        {
            Ctl = c;
            View = v;
            try { WvColor col = new WvColor(); col.A = 255; col.R = 255; col.G = 255; col.B = 255; c.SetDefaultBackgroundColor(col); } catch { }
            Fit();
            try { c.SetIsVisible(1); } catch { }
        }

        void Fit()
        {
            if (Ctl == null) return;
            try
            {
                WvRect r = new WvRect();
                r.Right = Host.ClientSize.Width;
                r.Bottom = Host.ClientSize.Height;
                Ctl.SetBounds(r);
            }
            catch { }
        }

        public string Url { get { return url; } }

        public void SetAddress(string u)
        {
            url = u ?? "";
            UpdateTitle();
            strip.Invalidate();
        }

        public void SetTitle(string t)
        {
            title = t ?? "";
            UpdateTitle();
        }

        void UpdateTitle()
        {
            string host = BrowserPane.HostOf(url);
            Text = title.Length > 0 ? title + (host.Length > 0 ? " - " + host : "") : host.Length > 0 ? host : "Pop-up";
        }

        void PaintStrip(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(th.Chrome)) g.FillRectangle(b, strip.ClientRectangle);
            Uri u;
            string scheme = "", host = "", rest = "";
            if (Uri.TryCreate(url, UriKind.Absolute, out u))
            {
                scheme = u.Scheme;
                host = u.Host + (u.IsDefaultPort ? "" : ":" + u.Port);
                rest = u.PathAndQuery == "/" ? "" : u.PathAndQuery;
            }
            else rest = url;
            int x = UI.S(24);
            Rectangle r = new Rectangle(x, 0, strip.Width - x - UI.S(66), strip.Height - UI.S(2));
            const TextFormatFlags f = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            if (scheme == "http")
            {
                string warn = "Not secure  ";
                TextRenderer.DrawText(g, warn, UI.Font, r, th.Error, f);
                int ww = TextRenderer.MeasureText(g, warn, UI.Font, Size.Empty, f).Width;
                r.X += ww; r.Width -= ww;
            }
            if (host.Length > 0)
            {
                TextRenderer.DrawText(g, host, UI.Font, r, th.ChromeFore, f);
                int hw = TextRenderer.MeasureText(g, host, UI.Font, Size.Empty, f).Width;
                r.X += hw; r.Width -= hw;
            }
            if (r.Width > 0 && rest.Length > 0)
                TextRenderer.DrawText(g, rest, UI.Font, r, th.ChromeDim, f | TextFormatFlags.EndEllipsis);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { if (Ctl != null) Ctl.Close(); } catch { }
            Ctl = null;
            View = null;
            base.OnFormClosed(e);
        }
    }
}
