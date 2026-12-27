using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;
using MinGent.Workspace;

namespace MinGent
{
    sealed class ModelViewer : ThemedForm
    {
        static readonly List<ModelViewer> open = new List<ModelViewer>();

        readonly Theme th;
        readonly string path;
        readonly Action[] actions;
        static readonly string[] Few = { "undo", "folder", "download", "external" }, More = { "apart", "undo", "folder", "download", "external" };
        static readonly string[] Tips = { "Back to the first view (double-click)", "Show in its folder", "Save a copy...", "Open in another program" };
        ModelParts parts;
        double apart;
        bool pulled;
        Motion pulling;
        readonly ThemedTip tip = new ThemedTip();
        readonly object gate = new object();
        ModelScene scene;
        string problem, size = "";
        ModelView view = ModelView.Start;
        Bitmap shown, next, before;
        bool nextBlends;
        DateTime blendFrom;
        readonly System.Windows.Forms.Timer fade = new System.Windows.Forms.Timer();
        int want = 1, hover = -1;
        readonly Glows glow, push;
        bool closed, moved;
        Point last;
        MouseButtons drag;

        ModelViewer(Theme th, string path, string name, Action folder, Action save, Action other) : base(th, name, 900, 700)
        {
            this.th = th;
            this.path = path;
            actions = new Action[] { Reset, folder, save, other };
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable;
            AccessibleName = "3D view of " + name;
            BackColor = th.Back;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            MinimumSize = new Size(UI.S(360), UI.S(300));
            AddClose();
            tip.Th = th;
            glow = Glows.Hover(this);
            push = Glows.Press(this);
            fade.Interval = 15;
            fade.Tick += delegate { Invalidate(); };
        }

        string[] Icons { get { return parts != null ? More : Few; } }

        string TipOf(int i) { return parts == null ? Tips[i] : i == 0 ? pulled ? "Put it together" : "Take it apart" : Tips[i - 1]; }

        void Do(int i)
        {
            if (parts != null && i == 0) { Pull(); return; }
            Action a = actions[parts == null ? i : i - 1];
            if (a != null) a();
        }

        void Pull()
        {
            pulled = !pulled;
            if (pulling != null) pulling.Stop();
            pulling = null;
            tip.SetToolTip(this, hover == 0 ? TipOf(0) : null);
            double from = apart, to = pulled ? 1 : 0;
            if (!Motion.Allowed(this)) { apart = to; Ask(); return; }
            pulling = Motion.Run(this, 620, Curve.Move, delegate(double k) { lock (gate) apart = from + (to - from) * k; Ask(); }, delegate { lock (gate) apart = to; Ask(); });
        }

        public static void Show(Form owner, Theme th, string path, string name, Action folder, Action save, Action other)
        {
            foreach (ModelViewer o in open)
                if (string.Equals(o.path, path, StringComparison.OrdinalIgnoreCase)) { o.Close(); break; }
            ModelViewer v = new ModelViewer(th, path, name, folder, save, other);
            Rectangle area = owner != null ? owner.Bounds : Screen.PrimaryScreen.WorkingArea;
            Rectangle work = Screen.FromRectangle(area).WorkingArea;
            int w = Math.Min(UI.S(900), work.Width * 9 / 10), h = Math.Min(UI.S(700), work.Height * 9 / 10);
            v.Bounds = new Rectangle(Math.Max(work.Left, Math.Min(work.Right - w, area.X + (area.Width - w) / 2)), Math.Max(work.Top, Math.Min(work.Bottom - h, area.Y + (area.Height - h) / 2)), w, h);
            open.Add(v);
            ChatWindows.Add(v, null);
            if (owner != null) v.Show(owner); else v.Show();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Thread t = new Thread(Work);
            t.IsBackground = true;
            t.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            open.Remove(this);
            lock (gate) { closed = true; Monitor.PulseAll(gate); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                lock (gate) { closed = true; Monitor.PulseAll(gate); if (next != null) { next.Dispose(); next = null; } }
                if (shown != null) { shown.Dispose(); shown = null; }
                Forget();
                fade.Dispose();
                tip.Dispose();
                glow.Dispose();
                push.Dispose();
            }
            base.Dispose(disposing);
        }

        void Find(Mesh m)
        {
            ModelParts p = null;
            try { p = ModelParts.Of(m); }
            catch (Exception) { }
            if (p == null) return;
            lock (gate) { if (closed) return; parts = p; }
            try { BeginInvoke(new Action(delegate { hover = -1; glow.To(null); Invalidate(); })); } catch (Exception) { }
        }

        void Name(Bitmap b, ModelView v, ModelParts p, double much, int shrink)
        {
            if (p == null || p.Names.Count == 0 || much < 0.55) return;
            int a = (int)(255 * Math.Min(1, (much - 0.55) / 0.45));
            using (Graphics g = Graphics.FromImage(b))
            using (Font f = new Font(Fonts.Semi.FontFamily, Math.Max(6, Fonts.Semi.SizeInPoints * 96f / 72f * UI.S(100) / 100f / shrink), Fonts.Semi.Style, GraphicsUnit.Pixel))
            using (SolidBrush ink = new SolidBrush(Color.FromArgb(a, th.Fore)))
            using (SolidBrush plate = new SolidBrush(Color.FromArgb(a * 200 / 255, th.Back)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                List<RectangleF> taken = new List<RectangleF>();
                float padX = UI.S(8) / (float)shrink, padY = UI.S(3) / (float)shrink;
                foreach (KeyValuePair<string, List<Vec3>> n in p.Names)
                {
                    PointF at = scene.Spot(v, b.Width, b.Height, n.Value);
                    SizeF s = g.MeasureString(n.Key, f);
                    RectangleF r = new RectangleF(at.X - s.Width / 2 - padX, at.Y - s.Height / 2 - padY, s.Width + 2 * padX, s.Height + 2 * padY);
                    for (int i = 0; i < 24 && taken.Exists(delegate(RectangleF o) { return o.IntersectsWith(r); }); i++) r.Y += r.Height * 0.55f;
                    taken.Add(r);
                    using (GraphicsPath gp = Glyphs.RoundF(r, UI.S(6) / shrink)) g.FillPath(plate, gp);
                    g.DrawString(n.Key, f, ink, r.X + padX, r.Y + padY);
                }
            }
        }

        void Work()
        {
            try
            {
                Mesh m = ModelShot.Read(path);
                if (m == null || m.Triangles.Count == 0) problem = "There is no 3D shape in this file.";
                else
                {
                    ModelScene s = new ModelScene(m);
                    Vec3 b = s.Box.Size;
                    size = ModelCheck.Mm(b.X) + " \u00D7 " + ModelCheck.Mm(b.Y) + " \u00D7 " + ModelCheck.Mm(b.Z) + " mm";
                    ModelView v = s.First;
                    lock (gate) { if (!moved) view = v; scene = s; }
                    Thread t0 = new Thread(delegate() { Find(m); });
                    t0.IsBackground = true;
                    t0.Priority = ThreadPriority.BelowNormal;
                    t0.Start();
                }
            }
            catch (Exception ex) { problem = "Mingent can\u2019t show this model: " + ex.Message; }
            if (scene == null) { Post(null, false); return; }
            Color tone = ModelShot.Tone(th.Accent);
            int seen = 0, level = Smooth, late = 0;
            bool still = false, warm = false, drawn = false;
            double plain = 0;
            while (true)
            {
                ModelView v;
                Size area;
                bool rest;
                ModelParts bits;
                double much;
                lock (gate)
                {
                    while (!closed && want == seen && still) Monitor.Wait(gate);
                    if (!closed && want == seen) Monitor.Wait(gate, 170);
                    if (closed) return;
                    rest = !drawn || want == seen;
                    if (!rest && still) { late = 0; level = plain * 3 <= 34 ? Smooth : plain <= 45 ? Plain : Half; }
                    still = rest;
                    seen = want;
                    v = view;
                    area = canvas;
                    bits = parts;
                    much = apart;
                }
                if (area.Width < 8 || area.Height < 8) { still = true; continue; }
                int most = (long)area.Width * area.Height < 3000000 ? Smooth : Plain, was = level, now = Math.Min(most, rest ? Smooth : level);
                if (rest && drawn && was >= most) continue;
                int shrink = now == Half ? 2 : 1;
                v.X /= shrink;
                v.Y /= shrink;
                DateTime t = DateTime.UtcNow;
                Bitmap b = null;
                scene.Take(bits, much);
                try { b = scene.Live(v, area.Width / shrink, area.Height / shrink, now == Smooth, tone, th.Back); Name(b, v, bits, much, shrink); }
                catch (Exception ex) { problem = "Mingent can\u2019t show this model: " + ex.Message; Post(null, false); return; }
                double ms = (DateTime.UtcNow - t).TotalMilliseconds, one = now == Smooth ? ms / 3 : now == Half ? ms * 3.2 : ms;
                plain = plain == 0 || rest ? one : plain * 0.7 + one * 0.3;
                if (!rest && level > Half && ms > 65 && ++late >= 3) { level--; late = 0; }
                Post(b, rest && was < now);
                drawn = true;
                if (warm) continue;
                warm = true;
                t = DateTime.UtcNow;
                scene.Live(v, area.Width, area.Height, now == Smooth, tone, th.Back).Dispose();
                plain = (DateTime.UtcNow - t).TotalMilliseconds / (now == Smooth ? 3 : 1);
            }
        }

        const int Half = 0, Plain = 1, Smooth = 2;

        Size canvas;

        void Post(Bitmap b, bool blend)
        {
            lock (gate)
            {
                if (closed) { if (b != null) b.Dispose(); return; }
                if (next != null) next.Dispose();
                next = b;
                nextBlends = blend;
            }
            try { BeginInvoke(new Action(delegate { Invalidate(); Update(); })); } catch (Exception) { }
        }

        void Forget() { if (before != null) { before.Dispose(); before = null; } fade.Stop(); }

        void DrawFrame(Graphics g, Bitmap b, float much)
        {
            Rectangle to = ClientRectangle;
            if (much >= 1 && b.Size == to.Size) { g.DrawImageUnscaled(b, 0, 0); return; }
            if (Math.Abs(b.Width * 2 - to.Width) > 1 || Math.Abs(b.Height * 2 - to.Height) > 1)
            {
                double k = Math.Min(to.Width / (double)b.Width, to.Height / (double)b.Height);
                int w = (int)Math.Round(b.Width * k), h = (int)Math.Round(b.Height * k);
                to = new Rectangle((to.Width - w) / 2, (to.Height - h) / 2, w, h);
            }
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (ImageAttributes a = new ImageAttributes())
            {
                a.SetWrapMode(WrapMode.TileFlipXY);
                if (much < 1) { ColorMatrix m = new ColorMatrix(); m.Matrix33 = much; a.SetColorMatrix(m); }
                g.DrawImage(b, to, 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, a);
            }
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }

        void Ask()
        {
            lock (gate) { want++; canvas = ClientSize; Monitor.PulseAll(gate); }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Ask(); }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Ask(); }

        void Reset()
        {
            view = scene != null ? scene.First : ModelView.Start;
            Ask();
        }

        Rectangle IconRect(int i)
        {
            int s = UI.S(32);
            return new Rectangle(ClientSize.Width - UI.S(14) - (Icons.Length - i) * (s + UI.S(2)), ClientSize.Height - s - UI.S(14), s, s);
        }

        int IconAt(Point p)
        {
            for (int i = 0; i < Icons.Length; i++) if (IconRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            lock (gate)
            {
                if (next != null)
                {
                    Forget();
                    if (nextBlends && shown != null) { before = shown; blendFrom = DateTime.UtcNow; fade.Start(); }
                    else if (shown != null) shown.Dispose();
                    shown = next;
                    next = null;
                }
            }
            if (shown == null || shown.Size != ClientSize) g.Clear(th.Back);
            if (shown != null) DrawFrame(g, shown, 1);
            if (before != null)
            {
                double gone = (DateTime.UtcNow - blendFrom).TotalMilliseconds / 150;
                if (gone >= 1) Forget(); else DrawFrame(g, before, (float)(1 - gone));
            }
            const TextFormatFlags middle = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
            if (shown == null || problem != null) TextRenderer.DrawText(g, problem ?? "Opening the model", Font, new Rectangle(UI.S(30), 0, Math.Max(1, ClientSize.Width - UI.S(60)), ClientSize.Height), th.ChromeDim, middle);
            TextRenderer.DrawText(g, Text, Fonts.Semi, new Rectangle(UI.S(24), UI.S(14), Math.Max(1, ClientSize.Width - UI.S(90)), UI.S(34)), th.Fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            Rectangle row = new Rectangle(UI.S(24), IconRect(0).Y, Math.Max(1, IconRect(0).X - UI.S(24)), IconRect(0).Height);
            string note = size.Length == 0 ? "" : moved ? size : size + "     Drag to spin, scroll to zoom, right-drag to move";
            using (SolidBrush shade = new SolidBrush(Color.FromArgb(200, th.Back)))
            {
                SmoothingMode sm = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (note.Length > 0)
                    using (GraphicsPath gp = Glyphs.RoundF(new RectangleF(row.X - UI.S(8), row.Y, Math.Min(row.Width, TextRenderer.MeasureText(note, Font, Size.Empty, TextFormatFlags.NoPrefix).Width) + UI.S(14), row.Height), UI.S(8))) g.FillPath(shade, gp);
                Rectangle all = Rectangle.Union(IconRect(0), IconRect(Icons.Length - 1));
                using (GraphicsPath gp = Glyphs.RoundF(all, UI.S(8))) g.FillPath(shade, gp);
                g.SmoothingMode = sm;
            }
            TextRenderer.DrawText(g, note, Font, row, th.ChromeDim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            for (int i = 0; i < Icons.Length; i++)
            {
                Rectangle r = IconRect(i);
                Glyphs.Hover(g, th, th.ButtonHover, r, UI.S(8), glow[Icons[i]], push[Icons[i]]);
                Glyphs.Draw(Icons[i], g, r, Theme.Blend(th.ChromeDim, th.Fore, glow[Icons[i]]));
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int on = IconAt(e.Location);
            if (on >= 0) { if (e.Button == MouseButtons.Left) push.To(Icons[on]); return; }
            drag = e.Button;
            last = e.Location;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (drag == MouseButtons.None)
            {
                int h = IconAt(e.Location);
                if (h == hover) return;
                hover = h;
                glow.To(h < 0 ? null : Icons[h]);
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                tip.SetToolTip(this, h >= 0 ? TipOf(h) : null);
                return;
            }
            int dx = e.X - last.X, dy = e.Y - last.Y;
            if (dx == 0 && dy == 0) return;
            last = e.Location;
            if (drag == MouseButtons.Left && (ModifierKeys & Keys.Shift) == 0) Turn(-dx * 0.45, dy * 0.45);
            else { view.X += dx; view.Y += dy; moved = true; Ask(); }
        }

        void Turn(double yaw, double pitch)
        {
            view.Yaw += yaw;
            view.Pitch = Math.Max(-90, Math.Min(90, view.Pitch + pitch));
            moved = true;
            Ask();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            push.To(null);
            bool was = drag != MouseButtons.None;
            drag = MouseButtons.None;
            int i = IconAt(e.Location);
            if (!was && i >= 0 && e.Button == MouseButtons.Left) Do(i);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            push.To(null);
            if (hover < 0) return;
            hover = -1;
            glow.To(null);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (IconAt(e.Location) < 0) Reset();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Zoom(Math.Pow(1.18, e.Delta / 120.0), PointToClient(Cursor.Position));
        }

        void Zoom(double by, Point at)
        {
            double z = Math.Max(0.2, Math.Min(60, view.Zoom * by)), k = z / view.Zoom;
            double mx = at.X - ClientSize.Width / 2.0, my = at.Y - ClientSize.Height / 2.0;
            view.X = (view.X - mx) * k + mx;
            view.Y = (view.Y - my) * k + my;
            view.Zoom = z;
            moved = true;
            Ask();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Point mid = new Point(ClientSize.Width / 2, ClientSize.Height / 2);
            switch (keyData)
            {
                case Keys.Escape: Close(); return true;
                case Keys.Left: Turn(15, 0); return true;
                case Keys.Right: Turn(-15, 0); return true;
                case Keys.Up: Turn(0, -15); return true;
                case Keys.Down: Turn(0, 15); return true;
                case Keys.Add: case Keys.Oemplus: Zoom(1.2, mid); return true;
                case Keys.Subtract: case Keys.OemMinus: Zoom(1 / 1.2, mid); return true;
                case Keys.Home: case Keys.D0: Reset(); return true;
                case Keys.E: case Keys.Space: if (parts != null) Pull(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
