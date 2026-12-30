using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace MinGent
{
    sealed class PictureShown
    {
        public string Path, Name = "", Was;
        public Bitmap Ready;
        public Action Folder, Save, Other;
    }

    sealed class PictureViewer : ThemedForm
    {
        sealed class Layers : IDisposable
        {
            public readonly List<Bitmap> Steps = new List<Bitmap>();
            public readonly int W, H;
            public readonly bool Clear;

            public Layers(Bitmap b)
            {
                W = b.Width;
                H = b.Height;
                Steps.Add(b);
                while (Math.Max(Steps[Steps.Count - 1].Width, Steps[Steps.Count - 1].Height) > 700)
                {
                    Bitmap from = Steps[Steps.Count - 1], to = new Bitmap(Math.Max(1, (from.Width + 1) / 2), Math.Max(1, (from.Height + 1) / 2), PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(to))
                    using (ImageAttributes a = new ImageAttributes())
                    {
                        a.SetWrapMode(WrapMode.TileFlipXY);
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(from, new Rectangle(0, 0, to.Width, to.Height), 0, 0, from.Width, from.Height, GraphicsUnit.Pixel, a);
                    }
                    Steps.Add(to);
                }
                Bitmap least = Steps[Steps.Count - 1];
                for (int y = 0; y < least.Height && !Clear; y += 3) for (int x = 0; x < least.Width && !Clear; x += 3) Clear = least.GetPixel(x, y).A < 250;
            }

            public void Dispose() { foreach (Bitmap b in Steps) b.Dispose(); }
        }

        static readonly List<PictureViewer> open = new List<PictureViewer>();

        readonly Theme th;
        readonly List<PictureShown> all;
        readonly ThemedTip tip = new ThemedTip();
        readonly Glows glow, push;
        readonly Tween move, turn;
        readonly System.Windows.Forms.Timer settle = new System.Windows.Forms.Timer();
        int at, asked;
        Layers now, was;
        string problem;
        double z = 1, z0, z1, cx, cy, cx0, cy0, cx1, cy1;
        bool fit = true, quick, full, held, opened;
        MouseButtons drag;
        Point last;
        string hover;
        Rectangle back;

        PictureViewer(Theme th, List<PictureShown> all, int at) : base(th, all[at].Name, 900, 700)
        {
            this.th = th;
            this.all = all;
            this.at = at;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable;
            AccessibleName = "Picture " + all[at].Name;
            BackColor = th.Back;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            MinimumSize = new Size(UI.S(420), UI.S(300));
            AddClose();
            tip.Th = th;
            glow = Glows.Hover(this);
            push = Glows.Press(this);
            move = new Tween(this, 0, delegate { Glide(); });
            turn = new Tween(this, 0, delegate { Invalidate(); });
            settle.Interval = 130;
            settle.Tick += delegate { settle.Stop(); quick = false; Invalidate(); };
        }

        public static void Show(Form owner, Theme th, List<PictureShown> all, int at)
        {
            if (all == null || at < 0 || at >= all.Count) return;
            if (all[at].Path != null) foreach (PictureViewer o in open.ToArray()) if (string.Equals(o.all[o.at].Path, all[at].Path, StringComparison.OrdinalIgnoreCase)) o.Close();
            PictureViewer v = new PictureViewer(th, all, at);
            Rectangle area = owner != null ? owner.Bounds : Screen.PrimaryScreen.WorkingArea, work = Screen.FromRectangle(area).WorkingArea;
            Size s = all[at].Ready != null ? all[at].Ready.Size : Measure(all[at].Path);
            if (s.IsEmpty) s = new Size(1200, 800);
            double k = Math.Min(1, Math.Min((work.Width * 0.84 - UI.S(48)) / s.Width, (work.Height * 0.88 - HeadH - Foot) / s.Height));
            int w = Math.Max(UI.S(560), (int)Math.Round(s.Width * k) + UI.S(48)), h = Math.Max(UI.S(380), (int)Math.Round(s.Height * k) + HeadH + Foot);
            v.Bounds = new Rectangle(Math.Max(work.Left, Math.Min(work.Right - w, area.X + (area.Width - w) / 2)), Math.Max(work.Top, Math.Min(work.Bottom - h, area.Y + (area.Height - h) / 2)), w, h);
            open.Add(v);
            ChatWindows.Add(v, null);
            if (owner != null) v.Show(owner); else v.Show();
        }

        static Size Measure(string path)
        {
            try { using (FileStream f = File.OpenRead(path)) using (Image i = Image.FromStream(f, false, false)) { int o = 1; foreach (PropertyItem p in i.PropertyItems) if (p.Id == 0x112 && p.Value.Length > 1) o = p.Value[0]; return o >= 5 && o <= 8 ? new Size(i.Height, i.Width) : i.Size; } }
            catch (Exception) { return Size.Empty; }
        }

        static int Foot { get { return UI.S(60); } }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Load(); }

        protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); open.Remove(this); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                asked++;
                settle.Dispose();
                move.Dispose();
                turn.Dispose();
                glow.Dispose();
                push.Dispose();
                tip.Dispose();
                if (now != null) now.Dispose();
                if (was != null) was.Dispose();
                now = was = null;
            }
            base.Dispose(disposing);
        }

        new void Load()
        {
            PictureShown p = all[at];
            int mine = ++asked;
            Thread t = new Thread(delegate()
            {
                Layers a = null, b = null;
                string bad = null;
                try { a = new Layers(p.Ready != null ? Flat(p.Ready, false) : Open(p.Path)); }
                catch (Exception x) { bad = x is OutOfMemoryException ? "This picture is too big to show." : "Mingent can\u2019t open this picture."; }
                Give(mine, a, null, bad);
                if (a == null || p.Was == null || !File.Exists(p.Was)) return;
                try { b = new Layers(Open(p.Was)); } catch (Exception) { return; }
                Give(mine, null, b, null);
            });
            t.IsBackground = true;
            t.Start();
        }

        static Bitmap Open(string path) { using (Workspace.Picture p = Workspace.Picture.Load(path)) return Flat(p.Bitmap, false); }

        static Bitmap Flat(Bitmap from, bool white)
        {
            Bitmap b = new Bitmap(from.Width, from.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                if (white) g.Clear(Color.White); else g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(from, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
            }
            return b;
        }

        void Give(int mine, Layers a, Layers b, string bad)
        {
            Action put = delegate
            {
                if (mine != asked || IsDisposed) { if (a != null) a.Dispose(); if (b != null) b.Dispose(); return; }
                if (b != null) { if (was != null) was.Dispose(); was = b; }
                else
                {
                    if (now != null) now.Dispose();
                    if (was != null) was.Dispose();
                    was = null;
                    now = a;
                    problem = bad;
                    held = false;
                    turn.To(0, 0, false);
                    Whole(false);
                    opened = true;
                }
                Invalidate();
            };
            try { BeginInvoke(put); } catch (InvalidOperationException) { if (a != null) a.Dispose(); if (b != null) b.Dispose(); }
        }

        Rectangle Room { get { return full ? ClientRectangle : new Rectangle(0, HeadH, ClientSize.Width, Math.Max(1, ClientSize.Height - HeadH - Foot)); } }

        double Fitting(Layers l)
        {
            Rectangle r = Room;
            return Math.Min(full ? 1e9 : 1, Math.Min((r.Width - (full ? 0 : UI.S(48))) / (double)l.W, r.Height / (double)l.H));
        }

        void Whole(bool gently)
        {
            if (now == null) return;
            fit = true;
            To(Fitting(now), now.W / 2.0, now.H / 2.0, gently);
        }

        void To(double zoom, double x, double y, bool gently)
        {
            if (now == null) return;
            double min = Math.Min(Fitting(now), 0.25), max = Math.Max(8, 256.0 / Math.Max(now.W, now.H));
            z1 = Math.Max(min, Math.Min(max, zoom));
            cx1 = Held(x, now.W, Room.Width / z1);
            cy1 = Held(y, now.H, Room.Height / z1);
            if (!gently || !Motion.Allowed(this)) { move.To(0, 0, false); z = z1; cx = cx1; cy = cy1; Invalidate(); return; }
            z0 = z; cx0 = cx; cy0 = cy;
            quick = true;
            move.Value = 0;
            move.To(1, 190, true);
        }

        static double Held(double v, double all, double seen) { return seen >= all ? all / 2 : Math.Max(seen / 2, Math.Min(all - seen / 2, v)); }

        void Glide()
        {
            if (move.Target != 1) return;
            double t = move.Value;
            z = z0 * Math.Pow(z1 / z0, t);
            double k = Math.Abs(z1 - z0) < 1e-9 ? t : (1 / z0 - 1 / z) / (1 / z0 - 1 / z1);
            cx = cx0 + (cx1 - cx0) * k;
            cy = cy0 + (cy1 - cy0) * k;
            if (t >= 1) quick = false;
            Invalidate();
        }

        void Zoom(double by, Point p, bool gently)
        {
            if (now == null) return;
            Rectangle r = Room;
            double from = move.Moving ? z1 : z, to = Math.Max(Math.Min(Fitting(now), 0.25), Math.Min(8, from * by)), dx = p.X - r.X - r.Width / 2.0, dy = p.Y - r.Y - r.Height / 2.0;
            double fx = move.Moving ? cx1 : cx, fy = move.Moving ? cy1 : cy;
            fit = false;
            To(to, fx + dx / from - dx / to, fy + dy / from - dy / to, gently);
            if (!gently) { quick = true; settle.Stop(); settle.Start(); }
        }

        void Step(int by)
        {
            int to = at + by;
            if (to < 0 || to >= all.Count) return;
            at = to;
            Text = all[at].Name;
            AccessibleName = "Picture " + Text;
            Load();
            Invalidate();
        }

        void Look(bool original)
        {
            if (held == original || original && was == null) return;
            held = original;
            turn.To(held ? 1 : 0, held ? 110 : 90, Motion.Allowed(this));
            Invalidate();
        }

        List<string> Tools
        {
            get
            {
                List<string> l = new List<string>();
                PictureShown p = all[at];
                if (p.Was != null) l.Add("compare");
                l.Add("copy");
                if (p.Folder != null) l.Add("folder");
                if (p.Save != null) l.Add("download");
                if (p.Other != null) l.Add("external");
                l.Add("expand");
                return l;
            }
        }

        static string Tip(string icon)
        {
            return icon == "compare" ? "Hold to see the original (O)" : icon == "copy" ? "Copy (Ctrl+C)" : icon == "folder" ? "Show in its folder" : icon == "download" ? "Save a copy... (Ctrl+S)" : icon == "external" ? "Open in another program" : icon == "expand" ? "Full screen (F)" : icon == "left" ? "Previous picture" : "Next picture";
        }

        Rectangle IconRect(string icon)
        {
            int s = UI.S(34), y = ClientSize.Height - Foot + (Foot - s) / 2;
            if (icon == "left" || icon == "right") return new Rectangle(UI.S(16) + (icon == "right" ? s + UI.S(2) : 0), y, s, s);
            List<string> l = Tools;
            return new Rectangle(ClientSize.Width - UI.S(16) - (l.Count - l.IndexOf(icon)) * (s + UI.S(2)) + UI.S(2), y, s, s);
        }

        List<AccPart> AccParts()
        {
            List<AccPart> l = new List<AccPart>();
            if (full) return l;
            foreach (string i in Tools) { string k = i; l.Add(new AccPart(IconRect(k), Tip(k), AccessibleRole.PushButton, delegate { Do(k); })); }
            if (all.Count > 1) foreach (string i in new[] { "left", "right" }) if (Can(i)) { string k = i; l.Add(new AccPart(IconRect(k), Tip(k), AccessibleRole.PushButton, delegate { Do(k); })); }
            return l;
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new PartsAccessible(this, AccParts); }

        string IconAt(Point p)
        {
            if (full) return null;
            foreach (string i in Tools) if (IconRect(i).Contains(p)) return i;
            if (all.Count > 1) foreach (string i in new[] { "left", "right" }) if (IconRect(i).Contains(p) && Can(i)) return i;
            return null;
        }

        bool Can(string icon) { return icon == "left" ? at > 0 : icon != "right" || at < all.Count - 1; }

        void Do(string icon)
        {
            PictureShown p = all[at];
            if (icon == "copy") Copy();
            else if (icon == "folder") p.Folder();
            else if (icon == "download") p.Save();
            else if (icon == "external") p.Other();
            else if (icon == "expand") Flip();
            else if (icon == "left") Step(-1);
            else if (icon == "right") Step(1);
        }

        void Copy()
        {
            if (now == null) return;
            try
            {
                DataObject d = new DataObject();
                using (MemoryStream ms = new MemoryStream()) { now.Steps[0].Save(ms, ImageFormat.Png); d.SetData("PNG", false, new MemoryStream(ms.ToArray())); }
                using (Bitmap flat = Flat(now.Steps[0], true)) { d.SetImage(flat); Clipboard.SetDataObject(d, true); }
                tip.Show("Copied", this, PointToClient(Cursor.Position).X, IconRect("copy").Y - UI.S(34), 1200);
            }
            catch (Exception) { }
        }

        void Flip()
        {
            bool all1 = fit;
            full = !full;
            if (full)
            {
                back = Bounds;
                sheet.Bare = true;
                Shut.Visible = false;
                Bounds = Screen.FromControl(this).Bounds;
            }
            else
            {
                Shut.Visible = true;
                Bounds = back;
                sheet.Bare = false;
            }
            if (all1) Whole(false); else To(z, cx, cy, false);
        }

        Rectangle Placed(Layers l, double scale, double x, double y)
        {
            Rectangle r = Room;
            int w = Math.Max(1, (int)Math.Round(l.W * scale)), h = Math.Max(1, (int)Math.Round(l.H * scale));
            return new Rectangle((int)Math.Round(r.X + r.Width / 2.0 - x * scale), (int)Math.Round(r.Y + r.Height / 2.0 - y * scale), w, h);
        }

        void Put(Graphics g, Layers l, Rectangle to, float much, bool fast)
        {
            int step = 0;
            while (step + 1 < l.Steps.Count && l.Steps[step + 1].Width >= to.Width) step++;
            Bitmap b = l.Steps[step];
            Rectangle seen = Rectangle.Intersect(to, Room);
            if (seen.Width < 1 || seen.Height < 1) return;
            if (l.Clear && much >= 1) Checks(g, to, seen);
            float kx = b.Width / (float)to.Width, ky = b.Height / (float)to.Height;
            double big = to.Width / (double)b.Width;
            g.InterpolationMode = big >= 3 ? InterpolationMode.NearestNeighbor : fast ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (Math.Abs(big - 1) < 1e-6 && much >= 1) g.InterpolationMode = InterpolationMode.NearestNeighbor;
            using (ImageAttributes a = new ImageAttributes())
            {
                a.SetWrapMode(WrapMode.TileFlipXY);
                if (much < 1) { ColorMatrix m = new ColorMatrix(); m.Matrix33 = much; a.SetColorMatrix(m); }
                PointF[] corners = { new PointF(seen.Left, seen.Top), new PointF(seen.Right, seen.Top), new PointF(seen.Left, seen.Bottom) };
                g.DrawImage(b, corners, new RectangleF((seen.X - to.X) * kx, (seen.Y - to.Y) * ky, seen.Width * kx, seen.Height * ky), GraphicsUnit.Pixel, a);
            }
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }

        void Checks(Graphics g, Rectangle to, Rectangle seen)
        {
            int s = UI.S(8);
            using (Bitmap t = new Bitmap(s * 2, s * 2))
            {
                using (Graphics q = Graphics.FromImage(t))
                using (SolidBrush one = new SolidBrush(th.Dark ? Color.FromArgb(52, 52, 52) : Color.White)) using (SolidBrush two = new SolidBrush(th.Dark ? Color.FromArgb(66, 66, 66) : Color.FromArgb(236, 236, 236)))
                {
                    q.FillRectangle(one, 0, 0, s * 2, s * 2);
                    q.FillRectangle(two, 0, 0, s, s);
                    q.FillRectangle(two, s, s, s, s);
                }
                using (TextureBrush br = new TextureBrush(t)) { br.TranslateTransform(to.X, to.Y); g.FillRectangle(br, seen); }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(th.Back);
            const TextFormatFlags plain = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            if (problem != null) TextRenderer.DrawText(g, problem, Font, Room, th.ChromeDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
            if (now != null)
            {
                Region clip = g.Clip;
                g.SetClip(Room, CombineMode.Intersect);
                Rectangle to = Placed(now, z, cx, cy);
                float o = was == null ? 0 : turn.Value;
                bool fast = quick || drag != MouseButtons.None || turn.Moving;
                if (o < 1) { Put(g, now, to, 1, fast); Edge(g, to); }
                if (o > 0)
                {
                    bool same = Math.Abs(was.W / (double)was.H / (now.W / (double)now.H) - 1) < 0.012;
                    double k = Math.Min((Room.Width - (full ? 0 : UI.S(48))) / (double)was.W, Room.Height / (double)was.H);
                    if (!same) k = Math.Min(k, Math.Max(1, to.Height / (double)was.H));
                    Rectangle there = same ? to : Placed(was, k, was.W / 2.0, was.H / 2.0);
                    if (o >= 1) g.Clear(th.Back);
                    else if (!same) using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(o * 255), th.Back))) g.FillRectangle(b, Room);
                    Put(g, was, there, o, fast);
                    if (o >= 1) Edge(g, there);
                }
                g.Clip = clip;
                clip.Dispose();
            }
            if (full) return;
            string name = Text + (held ? " (original)" : "");
            TextRenderer.DrawText(g, name, Fonts.Semi, new Rectangle(UI.S(24), UI.S(14), Math.Max(1, ClientSize.Width - UI.S(90)), UI.S(34)), th.Fore, plain);
            int x = UI.S(24);
            if (all.Count > 1)
            {
                foreach (string i in new[] { "left", "right" }) Icon(g, i, Can(i));
                x = IconRect("right").Right + UI.S(10);
            }
            string note = all.Count > 1 ? (at + 1) + " of " + all.Count : "";
            Layers l = held && was != null ? was : now;
            if (l != null) note += (note.Length > 0 ? "     " : "") + l.W + " \u00D7 " + l.H + (fit || held ? "" : "     " + Math.Round((move.Moving ? z1 : z) * 100) + "%");
            TextRenderer.DrawText(g, note, Font, new Rectangle(x, ClientSize.Height - Foot, Math.Max(1, IconRect(Tools[0]).X - x - UI.S(10)), Foot), th.ChromeDim, plain);
            foreach (string i in Tools) Icon(g, i, i != "compare" || was != null);
        }

        void Edge(Graphics g, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.None;
            using (Pen p = new Pen(Color.FromArgb(th.Dark ? 34 : 26, th.Dark ? Color.White : Color.Black))) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
        }

        void Icon(Graphics g, string i, bool on)
        {
            Rectangle r = IconRect(i);
            if (!on) { Glyphs.Draw(i, g, r, Theme.Blend(th.Back, th.ChromeDim, 0.45f)); return; }
            Glyphs.Hover(g, th, th.ButtonHover, r, UI.S(8), glow[i], push[i]);
            Glyphs.Draw(i, g, r, th.ChromeFore);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (now == null || !opened) return;
            if (fit) Whole(false); else To(z, cx, cy, false);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            string on = IconAt(e.Location);
            if (on != null) { push.To(on); if (on == "compare") Look(true); return; }
            if (now == null || !Bigger) return;
            drag = e.Button;
            last = e.Location;
            Cursor = Cursors.SizeAll;
        }

        bool Bigger { get { return now != null && (now.W * z > Room.Width + 1 || now.H * z > Room.Height + 1); } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (drag != MouseButtons.None)
            {
                cx = Held(cx - (e.X - last.X) / z, now.W, Room.Width / z);
                cy = Held(cy - (e.Y - last.Y) / z, now.H, Room.Height / z);
                last = e.Location;
                Invalidate();
                return;
            }
            string h = IconAt(e.Location);
            if (h == hover) return;
            hover = h;
            glow.To(h);
            Cursor = h != null ? Cursors.Hand : Cursors.Default;
            tip.SetToolTip(this, h != null ? Tip(h) : null);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            push.To(null);
            if (held && e.Button == MouseButtons.Left) { Look(false); return; }
            bool was1 = drag != MouseButtons.None;
            drag = MouseButtons.None;
            string i = IconAt(e.Location);
            if (was1) { Cursor = Cursors.Default; Invalidate(); return; }
            if (i != null && i != "compare" && e.Button == MouseButtons.Left) Do(i);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            push.To(null);
            if (hover == null) return;
            hover = null;
            glow.To(null);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (now == null || e.Button != MouseButtons.Left || IconAt(e.Location) != null) return;
            drag = MouseButtons.None;
            Cursor = Cursors.Default;
            if (!fit) { Whole(true); return; }
            Zoom((Fitting(now) < 0.99 ? 1 : 2) / z, e.Location, true);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Zoom(Math.Pow(1.22, e.Delta / 120.0), PointToClient(Cursor.Position), false);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.O || e.KeyCode == Keys.Space) Look(false);
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Look(false); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Rectangle r = Room;
            Point mid = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            switch (keyData)
            {
                case Keys.Escape: if (full) Flip(); else Close(); return true;
                case Keys.F: case Keys.F11: Flip(); return true;
                case Keys.O: case Keys.Space: Look(true); return true;
                case Keys.Left: Step(-1); return true;
                case Keys.Right: Step(1); return true;
                case Keys.Add: case Keys.Oemplus: Zoom(1.4, mid, true); return true;
                case Keys.Subtract: case Keys.OemMinus: Zoom(1 / 1.4, mid, true); return true;
                case Keys.Home: case Keys.D0: Whole(true); return true;
                case Keys.D1: if (now != null) Zoom(1 / z, mid, true); return true;
                case Keys.Control | Keys.C: Copy(); return true;
                case Keys.Control | Keys.S: if (all[at].Save != null) all[at].Save(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
