using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml;

namespace MinGent
{
    sealed class SheetViewer : ThemedForm
    {
        static readonly List<SheetViewer> open = new List<SheetViewer>();
        static readonly string[] Tools = { "copy", "folder", "download", "external" };
        static readonly string[] Books = { ".xlsx", ".xlsm", ".xltx" }, Texts = { ".csv", ".tsv" };

        readonly Theme th;
        readonly string path;
        readonly Action folder, save, other;
        readonly ThemedTip tip = new ThemedTip();
        readonly Glows glow, push;
        readonly Tween sx, sy, fade;
        readonly WheelAcc wheel = new WheelAcc(), side = new WheelAcc();
        readonly System.Windows.Forms.Timer pull = new System.Windows.Forms.Timer();
        SheetLook look;
        SheetPaint paint;
        SheetPage page;
        Bitmap before;
        string problem, hover;
        double zoom = 1;
        int ac, ar = 1, cc, cr = 1, tabsAt, pick;
        bool ready;
        int offset;
        Point last;
        readonly Dictionary<SheetPage, int[]> places = new Dictionary<SheetPage, int[]>();

        public static bool Shows(string file) { string x = (Path.GetExtension(file ?? "") ?? "").ToLowerInvariant(); return Array.IndexOf(Books, x) >= 0 || Array.IndexOf(Texts, x) >= 0; }

        public static bool Book(string file) { return Array.IndexOf(Books, (Path.GetExtension(file ?? "") ?? "").ToLowerInvariant()) >= 0; }

        SheetViewer(Theme th, string path, string name, Action folder, Action save, Action other) : base(th, name, 1100, 760)
        {
            this.th = th;
            this.path = path;
            this.folder = folder;
            this.save = save;
            this.other = other;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable;
            AccessibleName = "Sheets of " + name;
            BackColor = th.Back;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            MinimumSize = new Size(UI.S(460), UI.S(340));
            AddClose();
            tip.Th = th;
            glow = Glows.Hover(this);
            push = Glows.Press(this);
            sx = new Tween(this, 0, Redraw);
            sy = new Tween(this, 0, Redraw);
            fade = new Tween(this, 0, Redraw);
            pull.Interval = 30;
            pull.Tick += delegate { Pull(); };
        }

        void Redraw() { Invalidate(); }

        public static void Show(Form owner, Theme th, string path, string name, Action folder, Action save, Action other)
        {
            foreach (SheetViewer o in open)
                if (string.Equals(o.path, path, StringComparison.OrdinalIgnoreCase)) { o.Close(); break; }
            SheetViewer v = new SheetViewer(th, path, name, folder, save, other);
            Rectangle area = owner != null ? owner.Bounds : Screen.PrimaryScreen.WorkingArea, work = Screen.FromRectangle(area).WorkingArea;
            int w = Math.Min(UI.S(1100), work.Width * 9 / 10), h = Math.Min(UI.S(760), work.Height * 9 / 10);
            v.Bounds = new Rectangle(Math.Max(work.Left, Math.Min(work.Right - w, area.X + (area.Width - w) / 2)), Math.Max(work.Top, Math.Min(work.Bottom - h, area.Y + (area.Height - h) / 2)), w, h);
            open.Add(v);
            ChatWindows.Add(v, null);
            if (owner != null) v.Show(owner); else v.Show();
        }

        public static SheetLook Read(string file)
        {
            byte[] data = ToolKit.ReadShared(file);
            if (!Book(file))
            {
                List<string> odd = new List<string>();
                string wrong;
                List<XlsxSheet> l = XlsxWriter.Parse(Workspace.Values.ReadText(file), odd, out wrong);
                if (l == null) throw new OfficeException("there is no table in it");
                l[0].Name = Path.GetFileNameWithoutExtension(file).Length > 0 ? XlsxWriter.SheetName(Path.GetFileNameWithoutExtension(file), new List<XlsxSheet>()) : l[0].Name;
                string check;
                data = SheetMaker.Finish(XlsxWriter.Build(l, l[0].Name), l, odd, out check);
            }
            SheetBook b = new SheetBook(new OfficePackage(data));
            if (b.Missing) { b.Calc.All(); b.Trust(); }
            return new SheetLook(b);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (ready) return;
            ready = true;
            Thread t = new Thread(delegate()
            {
                SheetLook k = null;
                string bad = null;
                try { k = Read(path); if (k.Pages.Count == 0) bad = "This workbook has no sheets."; }
                catch (OfficeException x) { bad = "Mingent can\u2019t show this file: " + x.Message + "."; }
                catch (Exception) { bad = "Mingent can\u2019t open this file."; }
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (IsDisposed) { if (k != null) k.Dispose(); return; }
                        problem = bad;
                        look = k;
                        if (k != null && bad == null) { int first = k.Pages.FindIndex(delegate(SheetPage p) { return !p.Hidden; }); Turn(Math.Max(0, first), false); }
                        Invalidate();
                    }));
                }
                catch (InvalidOperationException) { if (k != null) k.Dispose(); }
            }, 16 * 1024 * 1024);
            t.IsBackground = true;
            t.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); open.Remove(this); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                pull.Dispose();
                sx.Dispose();
                sy.Dispose();
                fade.Dispose();
                glow.Dispose();
                push.Dispose();
                tip.Dispose();
                if (before != null) before.Dispose();
                if (paint != null) paint.Dispose();
                if (look != null) look.Dispose();
                before = null;
                paint = null;
                look = null;
            }
            base.Dispose(disposing);
        }

        static int Foot { get { return UI.S(60); } }
        static int Line { get { return UI.S(36); } }
        static int Bar { get { return UI.S(12); } }

        Rectangle Room { get { return new Rectangle(0, HeadH + Line, ClientSize.Width, Math.Max(1, ClientSize.Height - HeadH - Line - Foot)); } }

        List<SheetPage> Seen { get { return look == null ? new List<SheetPage>() : look.Pages.FindAll(delegate(SheetPage p) { return !p.Hidden; }); } }

        void Turn(int i, bool gently)
        {
            if (look == null || i < 0 || i >= look.Pages.Count || look.Pages[i] == page) return;
            if (gently && page != null && Motion.Allowed(this))
            {
                if (before != null) before.Dispose();
                Rectangle r = Room;
                before = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height), PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(before)) Sheet(g, new Rectangle(Point.Empty, r.Size));
                fade.To(1, 0, false);
                fade.To(0, 150, true);
            }
            if (page != null) places[page] = new[] { ac, ar, cc, cr, (int)sx.Target, (int)sy.Target };
            page = look.Pages[i];
            pick = i;
            if (paint != null) paint.Dispose();
            paint = null;
            int[] was;
            if (!places.TryGetValue(page, out was)) was = new[] { 0, 1, 0, 1, 0, 0 };
            ac = was[0]; ar = was[1]; cc = was[2]; cr = was[3];
            sx.To(was[4], 0, false);
            sy.To(was[5], 0, false);
            Fresh();
        }

        void Fresh()
        {
            if (page == null) return;
            if (paint != null) paint.Dispose();
            paint = new SheetPaint(look, page, zoom * UI.Scale) { Accent = th.Accent, HeadBack = Theme.Blend(th.Back, th.Fore, th.Dark ? .07 : .035), HeadInk = th.ChromeDim, HeadLine = Theme.Blend(th.Back, th.Fore, .14), HeadFont = Font.Name };
            To(sx.Target, sy.Target, false);
            Invalidate();
        }

        double Wide { get { Rectangle r = Room; return Math.Max(1, (r.Width - paint.HeadW) / paint.Scale - page.X[page.FixCols]); } }
        double High { get { Rectangle r = Room; return Math.Max(1, (r.Height - paint.HeadH) / paint.Scale - page.Y[page.FixRows]); } }
        double MostX { get { return Math.Max(0, page.X[page.Cols] - page.X[page.FixCols] - Wide); } }
        double MostY { get { return Math.Max(0, page.Y[page.Rows] - page.Y[page.FixRows] - High); } }

        void To(double x, double y, bool gently)
        {
            if (page == null) return;
            x = Math.Max(0, Math.Min(MostX, x));
            y = Math.Max(0, Math.Min(MostY, y));
            if (x != sx.Target || !gently) sx.To((float)x, 140, gently && Motion.Allowed(this));
            if (y != sy.Target || !gently) sy.To((float)y, 140, gently && Motion.Allowed(this));
        }

        SheetJoin Picked
        {
            get
            {
                SheetJoin s = new SheetJoin { C1 = Math.Min(ac, cc), C2 = Math.Max(ac, cc), R1 = Math.Min(ar, cr), R2 = Math.Max(ar, cr) }, j;
                for (int k = 0; k < 4; k++)
                {
                    bool grew = false;
                    foreach (SheetJoin m in page.Joins)
                    {
                        if (m.C1 > s.C2 || m.C2 < s.C1 || m.R1 > s.R2 || m.R2 < s.R1) continue;
                        if (m.C1 < s.C1) { s.C1 = m.C1; grew = true; }
                        if (m.C2 > s.C2) { s.C2 = m.C2; grew = true; }
                        if (m.R1 < s.R1) { s.R1 = m.R1; grew = true; }
                        if (m.R2 > s.R2) { s.R2 = m.R2; grew = true; }
                    }
                    if (!grew) break;
                }
                j = s;
                return j;
            }
        }

        void Sheet(Graphics g, Rectangle r) { paint.Draw(g, r, sx.Value, sy.Value, true, Picked); }

        Rectangle Down()
        {
            if (page == null || MostY <= 0) return Rectangle.Empty;
            Rectangle r = Room;
            int top = r.Y + paint.HeadH, all = r.Bottom - top - (MostX > 0 ? Bar : 0), len = Math.Max(UI.S(28), (int)(all * High / (High + MostY)));
            return new Rectangle(r.Right - Bar, top + (int)((all - len) * (sy.Value / MostY)), Bar, len);
        }

        Rectangle Across()
        {
            if (page == null || MostX <= 0) return Rectangle.Empty;
            Rectangle r = Room;
            int left = r.X + paint.HeadW, all = r.Right - left - (MostY > 0 ? Bar : 0), len = Math.Max(UI.S(28), (int)(all * Wide / (Wide + MostX)));
            return new Rectangle(left + (int)((all - len) * (sx.Value / MostX)), r.Bottom - Bar, len, Bar);
        }

        Rectangle IconRect(string icon)
        {
            int s = UI.S(34), y = ClientSize.Height - Foot + (Foot - s) / 2;
            return new Rectangle(ClientSize.Width - UI.S(16) - (Tools.Length - Array.IndexOf(Tools, icon)) * (s + UI.S(2)) + UI.S(2), y, s, s);
        }

        List<Rectangle> Tabs()
        {
            List<Rectangle> l = new List<Rectangle>();
            int x = UI.S(16) - tabsAt, h = UI.S(32), y = ClientSize.Height - Foot + (Foot - h) / 2;
            foreach (SheetPage p in Seen)
            {
                int w = TextRenderer.MeasureText(p.Name, p == page ? Fonts.Semi : Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width + UI.S(24);
                l.Add(new Rectangle(x, y, w, h));
                x += w + UI.S(4);
            }
            return l;
        }

        int TabsEnd { get { return Math.Max(UI.S(120), IconRect("copy").X - UI.S(20) - (stats.Length > 0 ? Math.Min(StatsW, (IconRect("copy").X - UI.S(20)) / 2) + UI.S(20) : 0)); } }

        string stats = "";
        int StatsW { get { return TextRenderer.MeasureText(stats, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width; } }

        string On(Point p)
        {
            foreach (string i in Tools) if (IconRect(i).Contains(p)) return i;
            if (p.Y > ClientSize.Height - Foot && p.X < TabsEnd) { List<Rectangle> l = Tabs(); for (int i = 0; i < l.Count; i++) if (l[i].Contains(p)) return "tab" + i; }
            return null;
        }

        static string Tip(string i) { return i == "copy" ? "Copy the marked cells (Ctrl+C)" : i == "folder" ? "Show in its folder" : i == "download" ? "Save a copy... (Ctrl+S)" : i == "external" ? "Open in another program" : null; }

        void Count()
        {
            stats = "";
            if (page == null) return;
            SheetJoin s = Picked;
            if (s.C1 == s.C2 && s.R1 == s.R2) return;
            double sum = 0;
            int nums = 0, all = 0;
            string code = null;
            Action<SheetCell> take = delegate(SheetCell c)
            {
                if (c == null || c.Value == null) return;
                all++;
                if (!(c.Value is double)) return;
                nums++;
                sum += (double)c.Value;
                if (code == null) code = look.Of(c.Style).Format;
            };
            if ((s.C2 - s.C1 + 1L) * (s.R2 - s.R1 + 1L) < page.Cells.Cells.Count) { for (int r = s.R1; r <= s.R2; r++) for (int c = s.C1; c <= s.C2; c++) take(page.Cells.At(c, r)); }
            else foreach (KeyValuePair<long, SheetCell> kv in page.Cells.Cells) { int c = (int)(kv.Key & 0xFFFFF), r = (int)(kv.Key >> 20); if (c >= s.C1 && c <= s.C2 && r >= s.R1 && r <= s.R2) take(kv.Value); }
            if (all < 2) return;
            if (nums < 2 || code != null && CellFormat.IsDate(code)) { stats = "Count " + all.ToString("#,0", CultureInfo.CurrentCulture); return; }
            string color;
            Func<double, string> say = delegate(double v) { return CellFormat.Show(Math.Round(v, 10), code == null || code == "General" ? v == Math.Floor(v) ? "#,##0" : "#,##0.##" : code, CultureInfo.CurrentCulture, out color).Replace("\u0002", "").Trim(); };
            stats = "Sum " + say(sum) + "     Average " + say(sum / nums) + "     Count " + all.ToString("#,0", CultureInfo.CurrentCulture);
        }

        static string Where(SheetJoin s) { string a = BookEdit.Name(s.C1, s.R1), b = BookEdit.Name(s.C2, s.R2); return a == b ? a : a + ":" + b; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(th.Back);
            const TextFormatFlags plain = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, Text, Fonts.Semi, new Rectangle(UI.S(24), UI.S(14), Math.Max(1, ClientSize.Width - UI.S(90)), UI.S(34)), th.Fore, plain);
            Rectangle room = Room;
            if (page == null || paint == null)
            {
                TextRenderer.DrawText(g, problem ?? "Opening the file", Font, room, th.ChromeDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
            }
            else
            {
                Sheet(g, room);
                if (before != null && fade.Value > 0)
                    using (ImageAttributes a = new ImageAttributes())
                    {
                        ColorMatrix m = new ColorMatrix();
                        m.Matrix33 = fade.Value;
                        a.SetColorMatrix(m);
                        g.DrawImage(before, new Rectangle(room.Location, before.Size), 0, 0, before.Width, before.Height, GraphicsUnit.Pixel, a);
                    }
                else if (before != null) { before.Dispose(); before = null; }
                SheetJoin s = Picked;
                SheetCell cell = page.Cells.At(ac, ar);
                SheetJoin j;
                if (page.Joined.TryGetValue(SheetGrid.Key(ac, ar), out j)) cell = page.Cells.At(j.C1, j.R1);
                string color, say = cell == null ? "" : cell.Formula != null ? "=" + cell.Formula.Replace("_xlfn.", "").Replace("_xlws.", "") : cell.Value is double ? CellFormat.IsDate(look.Of(cell.Style).Format) ? CellFormat.Show(cell.Value, look.Of(cell.Style).Format, CultureInfo.CurrentCulture, out color) : ((double)cell.Value).ToString("R", CultureInfo.CurrentCulture) : cell.Value == null ? "" : cell.Value.ToString().Replace("\r", "").Replace('\n', ' ');
                int x = UI.S(24), w = Math.Max(UI.S(64), TextRenderer.MeasureText(Where(s), Fonts.Semi, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width + UI.S(20)), y = HeadH - UI.S(6);
                TextRenderer.DrawText(g, Where(s), Fonts.Semi, new Rectangle(x, y, w, Line), th.ChromeDim, plain);
                TextRenderer.DrawText(g, say.Length > 2000 ? say.Substring(0, 2000) : say, Font, new Rectangle(x + w, y, Math.Max(1, ClientSize.Width - x - w - UI.S(24)), Line), th.Fore, plain);
                Thumb(g, Down(), true);
                Thumb(g, Across(), false);
            }
            using (Pen p = new Pen(Theme.Blend(th.Back, th.Fore, .1))) { if (page != null) g.DrawLine(p, 0, room.Y - 1, room.Right, room.Y - 1); g.DrawLine(p, 0, room.Bottom, room.Right, room.Bottom); }
            List<SheetPage> seen = Seen;
            List<Rectangle> tabs = Tabs();
            Region clip = g.Clip;
            g.SetClip(new Rectangle(0, room.Bottom + 1, TabsEnd, Foot), CombineMode.Intersect);
            for (int i = 0; i < tabs.Count; i++)
            {
                bool on = seen[i] == page;
                if (on) using (SolidBrush b = new SolidBrush(th.ButtonHover)) { g.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath gp = Glyphs.RoundF(tabs[i], UI.S(8))) g.FillPath(b, gp); g.SmoothingMode = SmoothingMode.None; }
                else Glyphs.Hover(g, th, th.ButtonHover, tabs[i], UI.S(8), glow["tab" + i], push["tab" + i]);
                TextRenderer.DrawText(g, seen[i].Name, on ? Fonts.Semi : Font, tabs[i], on ? th.Fore : Theme.Blend(th.ChromeDim, th.Fore, glow["tab" + i]), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
            g.Clip = clip;
            clip.Dispose();
            if (stats.Length > 0) TextRenderer.DrawText(g, stats, Font, new Rectangle(TabsEnd + UI.S(20), room.Bottom, Math.Max(1, IconRect("copy").X - UI.S(20) - TabsEnd - UI.S(20)), Foot), th.ChromeDim, plain & ~TextFormatFlags.Left | TextFormatFlags.Right);
            foreach (string i in Tools)
            {
                Rectangle r = IconRect(i);
                Glyphs.Hover(g, th, th.ButtonHover, r, UI.S(8), glow[i], push[i]);
                Glyphs.Draw(i, g, r, Theme.Blend(th.ChromeDim, th.Fore, glow[i]));
            }
        }

        void Thumb(Graphics g, Rectangle t, bool down)
        {
            if (t.IsEmpty) return;
            bool wide = grab == (down ? 'v' : 'h') || hover == (down ? "down" : "across");
            int w = wide ? UI.S(8) : UI.S(5);
            Rectangle r = down ? new Rectangle(t.Right - UI.S(3) - w, t.Y + UI.S(2), w, t.Height - UI.S(4)) : new Rectangle(t.X + UI.S(2), t.Bottom - UI.S(3) - w, t.Width - UI.S(4), w);
            Glyphs.FillRound(g, wide ? Color.FromArgb(150, 90, 96, 104) : Color.FromArgb(95, 90, 96, 104), r, w / 2);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (paint != null) To(sx.Target, sy.Target, false); }

        char grab;

        void Cell(Point p, out int col, out int row, out bool heads)
        {
            Rectangle r = Room;
            double x = (p.X - r.X - paint.HeadW) / paint.Scale, y = (p.Y - r.Y - paint.HeadH) / paint.Scale, fw = page.X[page.FixCols], fh = page.Y[page.FixRows];
            heads = x < 0 || y < 0;
            col = x < 0 ? -1 : page.ColAt(x < fw ? x : x + sx.Value);
            row = y < 0 ? 0 : page.RowAt(y < fh ? y : y + sy.Value) + 1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            string on = On(e.Location);
            if (on != null) { push.To(on); return; }
            if (page == null || !Room.Contains(e.Location)) return;
            Rectangle v = Down(), h = Across(), room = Room;
            if (!v.IsEmpty && e.X >= v.X && e.Y > room.Y + paint.HeadH) { if (v.Contains(e.Location)) { grab = 'v'; offset = e.Y - v.Y; } else To(sx.Target, sy.Target + (e.Y < v.Y ? -High : High) * .9, true); Invalidate(); return; }
            if (!h.IsEmpty && e.Y >= h.Y && e.X > room.X + paint.HeadW) { if (h.Contains(e.Location)) { grab = 'h'; offset = e.X - h.X; } else To(sx.Target + (e.X < h.X ? -Wide : Wide) * .9, sy.Target, true); Invalidate(); return; }
            int col, row;
            bool heads;
            Cell(e.Location, out col, out row, out heads);
            bool more = (ModifierKeys & Keys.Shift) != 0;
            if (col < 0 && row < 1) { ac = 0; ar = 1; int c, r; SheetPaint.Reach(page, out c, out r); cc = c - 1; cr = r; grab = 'x'; }
            else if (row < 1) { if (!more) ac = col; cc = col; ar = 1; cr = page.Rows; grab = 'c'; }
            else if (col < 0) { if (!more) ar = row; cr = row; ac = 0; cc = page.Cols - 1; grab = 'r'; }
            else { if (!more) { ac = col; ar = row; } cc = col; cr = row; grab = 's'; }
            last = e.Location;
            Count();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (page != null && grab == 'v') { Rectangle r = Room; int top = r.Y + paint.HeadH, all = r.Bottom - top - (MostX > 0 ? Bar : 0) - Down().Height; To(sx.Target, (e.Y - offset - top) / (double)Math.Max(1, all) * MostY, false); return; }
            if (page != null && grab == 'h') { Rectangle r = Room; int left = r.X + paint.HeadW, all = r.Right - left - (MostY > 0 ? Bar : 0) - Across().Width; To((e.X - offset - left) / (double)Math.Max(1, all) * MostX, sy.Target, false); return; }
            if (page != null && (grab == 's' || grab == 'c' || grab == 'r'))
            {
                last = e.Location;
                Stretch();
                Rectangle inner = Room;
                bool outside = e.X < inner.X + paint.HeadW || e.X > inner.Right || e.Y < inner.Y + paint.HeadH || e.Y > inner.Bottom;
                if (outside != pull.Enabled) pull.Enabled = outside;
                return;
            }
            string h = On(e.Location);
            if (h == null && page != null) { Rectangle v = Down(), a = Across(); if (!v.IsEmpty && e.X >= v.X && Room.Contains(e.Location)) h = "down"; else if (!a.IsEmpty && e.Y >= a.Y && Room.Contains(e.Location)) h = "across"; }
            if (h == hover) return;
            hover = h;
            bool button = h != null && h != "down" && h != "across";
            glow.To(button ? h : null);
            Cursor = button ? Cursors.Hand : Cursors.Default;
            tip.SetToolTip(this, button ? Tip(h) : null);
            Invalidate();
        }

        void Stretch()
        {
            Rectangle r = Room;
            int x = Math.Max(r.X + paint.HeadW + 1, Math.Min(r.Right - 1, last.X)), y = Math.Max(r.Y + paint.HeadH + 1, Math.Min(r.Bottom - 1, last.Y)), col, row;
            bool heads;
            Cell(new Point(x, y), out col, out row, out heads);
            if (grab != 'r') { if (col == cc && (grab == 'c' || row == cr)) return; cc = col; }
            if (grab != 'c') cr = row;
            Count();
            Invalidate();
        }

        void Pull()
        {
            if (page == null || grab == '\0') { pull.Stop(); return; }
            Rectangle r = Room;
            double dx = last.X < r.X + paint.HeadW ? last.X - r.X - paint.HeadW : last.X > r.Right ? last.X - r.Right : 0, dy = last.Y < r.Y + paint.HeadH ? last.Y - r.Y - paint.HeadH : last.Y > r.Bottom ? last.Y - r.Bottom : 0;
            To(sx.Target + Math.Max(-60, Math.Min(60, dx)) / paint.Scale, sy.Target + Math.Max(-60, Math.Min(60, dy)) / paint.Scale, false);
            Stretch();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            push.To(null);
            pull.Stop();
            char was = grab;
            grab = '\0';
            if (was != '\0') { Invalidate(); return; }
            string on = On(e.Location);
            if (on == null || e.Button != MouseButtons.Left) return;
            if (on.StartsWith("tab", StringComparison.Ordinal)) { Turn(look.Pages.IndexOf(Seen[int.Parse(on.Substring(3), CultureInfo.InvariantCulture)]), true); Reveal(); Count(); }
            else if (on == "copy") Copy();
            else if (on == "folder" && folder != null) folder();
            else if (on == "download" && save != null) save();
            else if (on == "external" && other != null) other();
        }

        protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture && grab != '\0') { grab = '\0'; pull.Stop(); Invalidate(); } }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            push.To(null);
            if (hover == null) return;
            hover = null;
            glow.To(null);
            Invalidate();
        }

        void Reveal()
        {
            List<Rectangle> l = Tabs();
            int i = Seen.IndexOf(page);
            if (i < 0) return;
            if (l[i].X < UI.S(16)) tabsAt -= UI.S(16) - l[i].X;
            else if (l[i].Right > TabsEnd - UI.S(16)) tabsAt += l[i].Right - TabsEnd + UI.S(16);
            tabsAt = Math.Max(0, tabsAt);
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (page == null) return;
            Point p = PointToClient(Cursor.Position);
            if ((ModifierKeys & Keys.Control) != 0) { Zoom(zoom * Math.Pow(1.1, e.Delta / 120.0), p); return; }
            if (p.Y > ClientSize.Height - Foot)
            {
                List<Rectangle> l = Tabs();
                int end = l.Count == 0 ? 0 : l[l.Count - 1].Right + tabsAt;
                tabsAt = Math.Max(0, Math.Min(Math.Max(0, end + UI.S(16) - TabsEnd), tabsAt - e.Delta / 2));
                Invalidate();
                return;
            }
            bool across = (ModifierKeys & Keys.Shift) != 0;
            int px = (across ? side : wheel).Take(e.Delta, UI.S(60));
            if (px != 0) To(sx.Target - (across ? px / paint.Scale : 0), sy.Target - (across ? 0 : px / paint.Scale), true);
        }

        void Zoom(double to, Point p)
        {
            to = Math.Max(.4, Math.Min(3, Math.Round(to, 2)));
            if (Math.Abs(to - 1) < .04) to = 1;
            if (page == null || to == zoom) return;
            Rectangle r = Room;
            double dx = Math.Max(0, p.X - r.X - paint.HeadW - page.X[page.FixCols] * paint.Scale), dy = Math.Max(0, p.Y - r.Y - paint.HeadH - page.Y[page.FixRows] * paint.Scale), x = sx.Value + dx / paint.Scale, y = sy.Value + dy / paint.Scale;
            zoom = to;
            Fresh();
            To(x - dx / paint.Scale, y - dy / paint.Scale, false);
        }

        void Copy()
        {
            if (page == null) return;
            SheetJoin s = Picked;
            int c2, r2;
            SheetPaint.Reach(page, out c2, out r2);
            StringBuilder sb = new StringBuilder();
            for (int r = s.R1; r <= Math.Min(s.R2, Math.Max(s.R1, r2)); r++)
            {
                if (page.Y[r] <= page.Y[r - 1]) continue;
                bool first = true;
                for (int c = s.C1; c <= Math.Min(s.C2, Math.Max(s.C1, c2 - 1)); c++)
                {
                    if (!first) sb.Append('\t');
                    first = false;
                    SheetCell x = page.Cells.At(c, r);
                    string color, t = x == null ? "" : CellFormat.Show(x.Value, look.Of(x.Style).Format, CultureInfo.CurrentCulture, out color).Replace("\u0002", "").Trim();
                    sb.Append(t.IndexOfAny(new[] { '\t', '\n', '"' }) >= 0 ? "\"" + t.Replace("\"", "\"\"") + "\"" : t);
                }
                sb.Append("\r\n");
            }
            string all = sb.ToString();
            if (s.C1 == s.C2 && s.R1 == s.R2) all = all.TrimEnd('\r', '\n');
            if (all.Length == 0) return;
            try { Clipboard.SetDataObject(all, true, 5, 60); tip.Show("Copied", this, IconRect("copy").X - UI.S(8), IconRect("copy").Y - UI.S(34), 1200); }
            catch (System.Runtime.InteropServices.ExternalException) { }
        }

        void Go(int dc, int dr, bool more, bool far)
        {
            if (page == null) return;
            int c = cc, r = cr;
            if (!more) { SheetJoin s = Picked; if (dc > 0) c = s.C2; else if (dc < 0) c = s.C1; if (dr > 0) r = s.R2; else if (dr < 0) r = s.R1; if (dc != 0) r = ar; else c = ac; }
            Func<int, int, bool> full = delegate(int a, int b) { SheetCell x = page.Cells.At(a, b); return x != null && x.Value != null; };
            Func<int, int, bool> inside = delegate(int a, int b) { return a >= 0 && a < page.Cols && b >= 1 && b <= page.Rows; };
            do
            {
                if (!inside(c + dc, r + dr)) break;
                bool next = full(c + dc, r + dr), here = full(c, r);
                c += dc;
                r += dr;
                if (!far) break;
                if (here && next && (!inside(c + dc, r + dr) || !full(c + dc, r + dr))) break;
                if (!here && next) break;
                if (here && !next) { bool any = false; for (int k = 1; inside(c + dc * k, r + dr * k); k++) if (full(c + dc * k, r + dr * k)) { c += dc * k; r += dr * k; any = true; break; } if (!any) { int c2, r2; SheetPaint.Reach(page, out c2, out r2); if (dc > 0) c = Math.Max(cc, c2 - 1); else if (dr > 0) r = Math.Max(cr, r2); else if (dc < 0) c = 0; else r = 1; } break; }
            } while (true);
            while (inside(c + dc, r + dr) && (dc != 0 && page.X[c + 1] <= page.X[c] || dr != 0 && page.Y[r] <= page.Y[r - 1])) { c += dc; r += dr; }
            cc = c;
            cr = r;
            if (!more) { ac = c; ar = r; }
            Follow();
        }

        void Follow()
        {
            double x = sx.Target, y = sy.Target, fw = page.X[page.FixCols], fh = page.Y[page.FixRows];
            if (cc >= page.FixCols) { double a = page.X[cc] - fw, b = page.X[cc + 1] - fw; if (b > x + Wide) x = b - Wide; if (a < x) x = a; }
            if (cr > page.FixRows) { double a = page.Y[cr - 1] - fh, b = page.Y[cr] - fh; if (b > y + High) y = b - High; if (a < y) y = a; }
            To(x, y, false);
            Count();
            Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            bool shift = (k & Keys.Shift) != 0, ctrl = (k & Keys.Control) != 0;
            Rectangle r = Room;
            Point mid = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            switch (k & Keys.KeyCode)
            {
                case Keys.Escape: Close(); return true;
                case Keys.Left: Go(-1, 0, shift, ctrl); return true;
                case Keys.Right: case Keys.Tab: Go(1, 0, shift && (k & Keys.KeyCode) == Keys.Right, ctrl); return true;
                case Keys.Up: Go(0, -1, shift, ctrl); return true;
                case Keys.Down: case Keys.Enter: Go(0, 1, shift && (k & Keys.KeyCode) == Keys.Down, ctrl); return true;
                case Keys.PageDown: case Keys.PageUp:
                    {
                        if (page == null) return true;
                        int by = (k & Keys.KeyCode) == Keys.PageDown ? 1 : -1;
                        if (ctrl) { List<SheetPage> l = Seen; int i = l.IndexOf(page) + by; if (i >= 0 && i < l.Count) { Turn(look.Pages.IndexOf(l[i]), true); Reveal(); Count(); } return true; }
                        double y = Math.Max(0, page.Y[cr - 1] + by * High);
                        cr = Math.Max(1, Math.Min(page.Rows, page.RowAt(y) + 1));
                        if (!shift) { ar = cr; ac = cc; }
                        To(sx.Target, sy.Target + by * High, false);
                        Follow();
                        return true;
                    }
                case Keys.Home: if (page == null) return true; cc = 0; if (ctrl) cr = 1; if (!shift) { ac = cc; ar = cr; } Follow(); return true;
                case Keys.End: { if (page == null) return true; int c2, r2; SheetPaint.Reach(page, out c2, out r2); cc = c2 - 1; if (ctrl) cr = r2; if (!shift) { ac = cc; ar = cr; } Follow(); return true; }
                case Keys.C: if (ctrl) { Copy(); return true; } break;
                case Keys.A: if (ctrl && page != null) { int c2, r2; SheetPaint.Reach(page, out c2, out r2); ac = 0; ar = 1; cc = c2 - 1; cr = r2; Count(); Invalidate(); return true; } break;
                case Keys.S: if (ctrl && save != null) { save(); return true; } break;
                case Keys.Add: case Keys.Oemplus: if (ctrl) { Zoom(zoom * 1.2, mid); return true; } break;
                case Keys.Subtract: case Keys.OemMinus: if (ctrl) { Zoom(zoom / 1.2, mid); return true; } break;
                case Keys.D0: case Keys.NumPad0: if (ctrl) { Zoom(1, mid); return true; } break;
            }
            return base.ProcessCmdKey(ref msg, k);
        }
    }
}
