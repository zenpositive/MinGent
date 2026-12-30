using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace MinGent
{
    class RowItem
    {
        public string Title = "", Aside = "", Sub = "", Mark = "";
        public bool[] Can;
        public List<string> Buttons = new List<string>();
        public object Tag;
        public int Progress = -1;
        public string ProgressText = "";
        public bool Selected, Head, Best;
    }

    sealed class DrawnPanel : Panel
    {
        public DrawnPanel() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
    }

    class RowList : Control
    {
        public readonly List<RowItem> Items = new List<RowItem>();
        public string EmptyText = "";
        public int RowHeight = 58, Gutter, Waiting;
        public double Beat = 1;
        public bool QuietDownloads, Bare, Plain;
        public Color Ground = Color.Empty;
        Theme th = Theme.Light(Color.SteelBlue);
        int scroll, hoverRow = -1, hoverBtn = -1, downRow = -1, downBtn = -1;
        readonly Glows glow, press, push;
        readonly Grip bar;
        Motion gliding;
        int goal;
        public event Action<RowItem, string> ButtonClicked;
        public event Action<RowItem> RowClicked;

        public RowList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Font = UI.Font;
            glow = Glows.Hover(this);
            press = Glows.Hover(this);
            push = Glows.Press(this);
            bar = new Grip(this, delegate { int end = UI.S(Bare ? 0 : 8); return new Rectangle(Width - UI.S(10), end, UI.S(10), Math.Max(0, Height - 2 * end)); }, delegate { return MaxScroll; }, delegate { return Height; }, delegate { return scroll; }, delegate(int y) { Halt(); scroll = goal = y; });
        }

        public void SetTheme(Theme t) { th = t; BackColor = t.Back; tip.Th = t; bar.Slim = !Bare; Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { tip.Dispose(); glow.Dispose(); press.Dispose(); push.Dispose(); bar.Dispose(); if (gliding != null) gliding.Stop(); }
            base.Dispose(disposing);
        }

        int RowH { get { return UI.S(RowHeight); } }
        int MaxScroll { get { return Math.Max(0, Items.Count * RowH - Height); } }

        public void Changed() { Halt(); scroll = Math.Max(0, Math.Min(scroll, MaxScroll)); Invalidate(); }

        public void ScrollToTop() { Halt(); scroll = 0; Invalidate(); }

        public void ShowBest()
        {
            int i = Items.FindIndex(delegate(RowItem r) { return r.Best; });
            if (i < 0) return;
            Halt();
            goal = scroll = Math.Max(0, Math.Min(MaxScroll, i * RowH - (Height - RowH) / 2));
            Invalidate();
        }

        void Halt() { if (gliding != null) { gliding.Stop(); gliding = null; } goal = scroll; }

        void Glide(int to)
        {
            goal = Math.Max(0, Math.Min(MaxScroll, to));
            if (gliding != null) gliding.Stop();
            gliding = null;
            int from = scroll;
            if (goal == from) return;
            gliding = Motion.Run(this, 200, Curve.Out, delegate(double k) { scroll = from + (int)Math.Round((goal - from) * k); Point(); Invalidate(); }, delegate { gliding = null; });
        }

        void Point()
        {
            int row, btn;
            HitTest(PointToClient(Cursor.Position), out row, out btn);
            Over(row, btn);
        }

        void Over(int row, int btn)
        {
            hoverRow = row;
            hoverBtn = btn;
            glow.To(row < 0 ? null : row.ToString(System.Globalization.CultureInfo.InvariantCulture));
            press.To(row < 0 || btn < 0 ? null : row + "." + btn);
            if (row != downRow || btn != downBtn) push.To(null);
        }

        const string Dots = "\u2026";

        static readonly List<string> None = new List<string>();

        List<string> Shown(RowItem it)
        {
            if (Plain) return None;
            if (it.Progress >= 0 || it.Buttons.Count < 2) return it.Buttons;
            List<string> l = new List<string>();
            if (MainAction(it.Buttons[0])) l.Add(it.Buttons[0]);
            l.Add(Dots);
            return l;
        }

        int Edge { get { return Width - (Bare ? Gutter : UI.S(6)); } }

        List<Rectangle> ButtonRects(int row)
        {
            List<Rectangle> l = new List<Rectangle>();
            List<string> names = Shown(Items[row]);
            int x = Edge - UI.S(!Bare ? 12 : RowClicked == null ? 0 : 10);
            int y = row * RowH - scroll + (RowH - Relief.High) / 2;
            for (int i = names.Count - 1; i >= 0; i--)
            {
                int w = names[i] == Dots ? Relief.High : ButtonWidth(names[i]);
                x -= w;
                l.Insert(0, new Rectangle(x, y, w, Relief.High));
                x -= UI.S(6);
            }
            return l;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(!Ground.IsEmpty ? Ground : Parent != null ? Parent.BackColor : th.Chrome);
            if (Bare) { PaintRows(g); return; }
            Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
            Glyphs.FillRound(g, th.Dark && !th.HighContrast ? th.Card : th.Back, box, UI.S(10));
            using (System.Drawing.Drawing2D.GraphicsPath clip = Glyphs.Round(new Rectangle(1, 1, Width - 2, Height - 2), UI.S(9), true))
                g.SetClip(clip);
            PaintRows(g);
            g.ResetClip();
            if (!th.Dark || th.HighContrast) Glyphs.DrawRound(g, th.CardBorder, box, UI.S(10));
            if (Focused && ShowFocusCues && SelectedIndex < 0) Glyphs.Ring(g, th.Accent, new Rectangle(0, 0, Width, Height), UI.S(10), Glyphs.FocusWidth);
        }

        int SelectedIndex { get { return Items.FindIndex(delegate (RowItem r) { return r.Selected; }); } }

        void SelectRow(int i)
        {
            if (Items[i].Head) return;
            for (int k = 0; k < Items.Count; k++) Items[k].Selected = k == i;
            Invalidate();
        }

        void EnsureVisible(int i)
        {
            int top = i * RowH;
            if (top < scroll) scroll = top;
            else if (top + RowH > scroll + Height) scroll = top + RowH - Height;
            scroll = Math.Max(0, Math.Min(MaxScroll, scroll));
            Invalidate();
        }

        public static readonly string[] CanIcons = { "tool", "eye", "bulb" }, CanWords = { "Can use tools", "Can see images", "Thinks before it answers" };
        static int CanStep { get { return UI.S(24); } }
        readonly ThemedTip tip = new ThemedTip();
        string told = "";

        List<Rectangle> Signs(int row, List<Rectangle> buttons, out Rectangle mark, out int end)
        {
            RowItem it = Items[row];
            List<Rectangle> l = new List<Rectangle>();
            int y = row * RowH - scroll, size = UI.S(16);
            end = buttons.Count > 0 ? buttons[0].Left - UI.S(it.Can != null ? 16 : 12) : Edge - UI.S(it.Can != null ? 14 : Bare && RowClicked == null ? 0 : 12);
            mark = Rectangle.Empty;
            if (it.Mark.Length > 0)
            {
                int w = TextRenderer.MeasureText(it.Mark, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 1;
                if (it.Can != null && buttons.Count > 0) { end = buttons[0].Left - UI.S(6); w = Math.Max(w, ButtonWidth("Use")); }
                mark = new Rectangle(end - w, y, w, RowH);
                end = mark.Left - UI.S(it.Can != null ? 16 : 14);
            }
            if (it.Can == null) return l;
            for (int c = it.Can.Length - 1; c >= 0; c--)
            {
                l.Insert(0, it.Can[c] ? new Rectangle(end - size, y + (RowH - size) / 2, size, size) : Rectangle.Empty);
                if (it.Can[c]) end -= CanStep;
            }
            end -= UI.S(4);
            return l;
        }

        int ButtonWidth(string name) { return TextRenderer.MeasureText(name, MainAction(name) ? Fonts.Semi : Font).Width + UI.S(24); }

        void Tell(Point p, int row)
        {
            string t = "";
            if (row >= 0 && Items[row].Can != null)
            {
                Rectangle mark;
                int end;
                List<Rectangle> l = Signs(row, ButtonRects(row), out mark, out end);
                for (int c = 0; c < l.Count; c++) if (Rectangle.Inflate(l[c], UI.S(4), UI.S(14)).Contains(p) && !l[c].IsEmpty) t = CanWords[c];
            }
            if (t == told) return;
            told = t;
            tip.SetToolTip(this, t);
        }

        static bool MainAction(string b) { return b == "Use" || b == "Download"; }

        void ShowActions(int row, Point at)
        {
            if (row < 0 || row >= Items.Count) return;
            RowItem it = Items[row];
            ContextMenuStrip m = Menus.Create(th);
            foreach (string b in it.Buttons)
            {
                string name = b;
                if (MainAction(b) && Shown(it).Contains(b)) continue;
                ToolStripMenuItem mi = Menus.Item(name, false, delegate { if (ButtonClicked != null && Items.Contains(it) && it.Buttons.Contains(name)) ButtonClicked(it, name); });
                mi.Enabled = name != "In use";
                m.Items.Add(mi);
            }
            string text = string.Join("\r\n", new string[] { (it.Title + " " + it.Aside).Trim(), it.Sub, it.ProgressText }).Replace("\r\n\r\n", "\r\n").Trim();
            if (text.Length > 0)
            {
                if (m.Items.Count > 0) m.Items.Add(new ToolStripSeparator());
                m.Items.Add(Menus.Item("Copy details", false, delegate { try { CopyBoard.SetText(text); } catch { } }));
            }
            m.Closed += delegate { BeginInvoke(new Action(delegate { m.Dispose(); })); };
            m.Show(this, at);
        }

        static readonly int[] Long = { 46, 58, 38, 52, 64, 42 }, Short = { 62, 44, 56, 70, 48, 60 };

        void PaintWaiting(Graphics g)
        {
            Color ground = !Ground.IsEmpty ? Ground : Parent != null ? Parent.BackColor : th.Chrome;
            int th1 = Fonts.Height("Ag", Fonts.Semi, 1000), th2 = Fonts.Height("Ag", Font, 1000), b1 = UI.S(11), b2 = UI.S(9);
            for (int i = 0; i < Waiting && i * RowH < Height; i++)
            {
                int y = i * RowH, x = UI.S(Bare && RowClicked == null ? 2 : 14), wide = Edge - x - UI.S(RowClicked == null ? 120 : 14), top = y + (RowH - th1 - th2 - UI.S(1)) / 2;
                bool first = i == 0 && RowClicked != null;
                Color under = first ? Theme.Blend(ground, th.Fore, (th.Dark ? 0.045 : 0.035) * Beat) : ground, bar = Theme.Blend(under, th.Fore, (th.Dark ? 0.075 : 0.065) * Beat);
                if (first) Glyphs.FillRound(g, under, new Rectangle(0, y + UI.S(1), Edge, RowH - UI.S(2)), UI.S(10));
                Glyphs.FillRound(g, bar, new Rectangle(x, top + (th1 - b1) / 2, wide * Long[i % Long.Length] / 100, b1), b1 / 2);
                Glyphs.FillRound(g, bar, new Rectangle(x, top + th1 + UI.S(1) + (th2 - b2) / 2, wide * Short[i % Short.Length] / 100, b2), b2 / 2);
                if (RowClicked == null) Glyphs.FillRound(g, bar, new Rectangle(Edge - UI.S(96), y + (RowH - Relief.High) / 2, UI.S(96), Relief.High), Relief.Round);
            }
        }

        void PaintRows(Graphics g)
        {
            const TextFormatFlags line = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.NoPadding;
            if (Items.Count == 0 && Waiting > 0) { PaintWaiting(g); return; }
            if (Items.Count == 0)
            {
                int in0 = UI.S(!Bare ? 18 : RowClicked == null ? 2 : 14);
                Rectangle room = new Rectangle(in0, UI.S(Bare ? 6 : 18), Width - 2 * in0, Height - UI.S(24));
                if (Bare) { Fonts.Draw(g, EmptyText, Font, room, th.ChromeDim, Fonts.Set | TextFormatFlags.PreserveGraphicsClipping); return; }
                int high = Fonts.Height(EmptyText, Font, room.Width);
                Fonts.Draw(g, EmptyText, Font, new Rectangle(room.X, (Height - high) / 2, room.Width, high), th.ChromeDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
                return;
            }
            Color ground = !Ground.IsEmpty ? Ground : Bare ? (Parent != null ? Parent.BackColor : th.Chrome) : th.Dark && !th.HighContrast ? th.Card : th.Back;
            int first = scroll / RowH, edge = UI.S(Bare ? 0 : 6);
            using (Font semi = Fonts.Semibold(Font.Size))
                for (int i = first; i < Items.Count; i++)
                {
                    int y = i * RowH - scroll;
                    if (y > Height) break;
                    RowItem it = Items[i];
                    if (it.Head)
                    {
                        TextRenderer.DrawText(g, it.Title, Font, new Rectangle(UI.S(14), y, Edge - UI.S(20), RowH - UI.S(8)), th.ChromeDim, line | TextFormatFlags.Bottom);
                        continue;
                    }
                    Rectangle row = new Rectangle(edge, y + UI.S(1), Edge - edge, RowH - UI.S(2));
                    bool picked = it.Selected && RowClicked != null;
                    if (picked) Glyphs.FillRound(g, th.HighContrast ? SystemColors.Highlight : Theme.Blend(ground, th.Fore, th.Dark ? 0.1 : 0.08), row, UI.S(10));
                    else if (RowClicked != null) Glyphs.Hover(g, th, Theme.Blend(ground, th.Fore, th.Dark ? 0.055 : 0.045), row, UI.S(10), glow[i.ToString(System.Globalization.CultureInfo.InvariantCulture)], push[i + ".-1"]);
                    if (it.Selected && Focused && ShowFocusCues) Glyphs.Ring(g, th.Accent, row, UI.S(10), Glyphs.FocusWidth);
                    Color fore = th.HighContrast && picked ? SystemColors.HighlightText : th.Fore, dim = th.HighContrast && picked ? SystemColors.HighlightText : th.ChromeDim;
                    List<Rectangle> btns = ButtonRects(i);
                    Rectangle mark;
                    int textRight;
                    List<Rectangle> signs = Signs(i, btns, out mark, out textRight);
                    int x = row.X + UI.S(Bare && RowClicked == null ? 2 : 14), th1 = Fonts.Height("Ag", semi, 1000), th2 = Fonts.Height("Ag", Font, 1000);
                    bool two = it.Sub.Length > 0 || it.Progress >= 0;
                    int top = y + (RowH - th1 - (two ? th2 + UI.S(1) : 0) - (it.Progress >= 0 ? UI.S(8) : 0)) / 2;
                    for (int c = 0; c < signs.Count; c++) if (!signs[c].IsEmpty) Glyphs.Draw(CanIcons[c], g, signs[c], fore);
                    if (!mark.IsEmpty) TextRenderer.DrawText(g, it.Mark, Font, mark, th.HighContrast ? fore : th.Good, line | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                    TextRenderer.DrawText(g, it.Title, semi, new Rectangle(x, top, Math.Max(0, textRight - x), th1), fore, line);
                    if (it.Aside.Length > 0)
                    {
                        int after = x + TextRenderer.MeasureText(g, it.Title, semi, new Size(int.MaxValue, th1), line).Width + UI.S(8);
                        TextRenderer.DrawText(g, it.Aside, Font, new Rectangle(after, top, Math.Max(0, textRight - after), th1), dim, line | TextFormatFlags.VerticalCenter);
                    }
                    if (two) TextRenderer.DrawText(g, it.Progress >= 0 ? it.ProgressText : it.Sub, Font, new Rectangle(x, top + th1 + UI.S(1), Math.Max(0, textRight - x), th2), it.Best && it.Progress < 0 && !th.HighContrast ? th.Good : dim, line);
                    if (it.Progress >= 0)
                    {
                        Rectangle way = new Rectangle(x, top + th1 + th2 + UI.S(5), Math.Max(UI.S(40), textRight - x), UI.S(4));
                        Glyphs.FillRound(g, Theme.Blend(ground, th.Fore, 0.12), way, UI.S(2));
                        Glyphs.FillRound(g, th.Accent, new Rectangle(way.X, way.Y, Math.Max(UI.S(4), (int)((long)way.Width * Math.Min(1000, it.Progress) / 1000)), way.Height), UI.S(2));
                    }
                    List<string> names = Shown(it);
                    for (int b = 0; b < btns.Count; b++)
                    {
                        bool primary = b == 0 && MainAction(names[b]) && (!QuietDownloads || it.Selected);
                        Rectangle r = btns[b];
                        if (names[b] == Dots)
                        {
                            Glyphs.Hover(g, th, Theme.Blend(ground, th.Fore, 0.12), r, r.Height / 2, press[i + "." + b], push[i + "." + b]);
                            Glyphs.Draw("more", g, r, fore);
                            continue;
                        }
                        PillButton.Face(g, r, th, primary, press[i + "." + b], push[i + "." + b]);
                        TextRenderer.DrawText(g, names[b], primary ? semi : Font, r, primary ? th.OnAccent : th.Fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping);
                    }
                }
            if (!th.HighContrast) Glyphs.Soften(g, new Rectangle(0, 0, Edge + 1, Height), ground, scroll, MaxScroll - scroll);
            bar.Paint(g, th, true);
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new PartsAccessible(this, AccParts); }

        static string Said(RowItem it)
        {
            string s = (it.Title + " " + it.Aside).Trim() + "\n" + it.Sub + (it.ProgressText.Length > 0 ? "\n" + it.ProgressText : "");
            if (it.Can != null) for (int c = 0; c < it.Can.Length; c++) if (it.Can[c]) s += "\n" + CanWords[c];
            return s.Trim();
        }

        List<AccPart> AccParts()
        {
            List<AccPart> l = new List<AccPart>();
            using (Graphics g = CreateGraphics())
                for (int i = Math.Max(0, scroll / RowH); i < Items.Count && i * RowH - scroll < Height; i++)
                {
                    int row = i;
                    RowItem it = Items[i];
                    AccPart p = new AccPart(new Rectangle(0, i * RowH - scroll, Edge, RowH), Said(it), AccessibleRole.ListItem, delegate { Press(row, -1); });
                    p.State = AccessibleStates.Selectable | (it.Selected ? AccessibleStates.Selected : 0);
                    l.Add(p);
                    List<Rectangle> rs = ButtonRects(i);
                    List<string> names = Shown(it);
                    for (int k = 0; k < rs.Count && k < names.Count; k++) { int btn = k; l.Add(new AccPart(rs[k], names[k] == Dots ? "More" : names[k], AccessibleRole.PushButton, delegate { Press(row, btn); })); }
                }
            return l;
        }

        void HitTest(Point p, out int row, out int btn)
        {
            row = (p.Y + scroll) / RowH;
            if (row >= Items.Count || p.Y < 0 || p.X >= Edge || Items[row].Head) row = -1;
            btn = -1;
            if (row < 0) return;
            using (Graphics g = CreateGraphics())
            {
                List<Rectangle> rs = ButtonRects(row);
                for (int i = 0; i < rs.Count; i++) if (rs[i].Contains(p)) btn = i;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool on = bar.Move(e);
            if (bar.Held) return;
            int row, btn;
            HitTest(e.Location, out row, out btn);
            if (on) row = btn = -1;
            Cursor = btn >= 0 || row >= 0 && RowClicked != null ? Cursors.Hand : Cursors.Default;
            if (row != hoverRow || btn != hoverBtn) { Over(row, btn); Invalidate(); }
            Tell(e.Location, row);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            bar.Leave();
            if (!bar.Held) { Over(-1, -1); Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            downRow = downBtn = -1;
            if (e.Button != MouseButtons.Left) return;
            if (bar.Down(e)) return;
            HitTest(e.Location, out downRow, out downBtn);
            if (downRow >= 0 && (downBtn >= 0 || RowClicked != null)) push.To(downRow + "." + downBtn);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            push.To(null);
            if (bar.Up()) return;
            int row, btn;
            HitTest(e.Location, out row, out btn);
            Over(row, btn);
            if (e.Button == MouseButtons.Right)
            {
                if (row >= 0 && Items[row].Buttons.Count > 0) { SelectRow(row); ShowActions(row, e.Location); }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (row >= 0 && row == downRow && btn == downBtn) Press(row, btn);
        }

        void Press(int row, int btn)
        {
            if (row >= Items.Count) return;
            RowItem it = Items[row];
            if (RowClicked == null) SelectRow(row);
            List<string> names = Shown(it);
            if (btn >= 0 && btn < names.Count)
            {
                if (names[btn] == Dots)
                {
                    Rectangle at;
                    at = ButtonRects(row)[btn];
                    ShowActions(row, new Point(at.Left, at.Bottom + UI.S(2)));
                }
                else if (ButtonClicked != null) ButtonClicked(it, names[btn]);
                return;
            }
            if (RowClicked != null) RowClicked(it);
        }

        readonly WheelAcc wheel = new WheelAcc();

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Glide((gliding != null ? goal : scroll) - wheel.Take(e.Delta, RowH));
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.PageUp: case Keys.PageDown: case Keys.Home: case Keys.End: case Keys.Enter: case Keys.Apps: return true;
            }
            if (keyData == (Keys.Shift | Keys.F10)) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Items.Count == 0) return;
            int cur = SelectedIndex;
            int page = Math.Max(1, Height / RowH - 1), next = cur;
            if (e.KeyCode == Keys.Apps || (e.KeyCode == Keys.F10 && e.Modifiers == Keys.Shift))
            {
                e.Handled = e.SuppressKeyPress = true;
                if (cur < 0 || Items[cur].Buttons.Count == 0) return;
                EnsureVisible(cur);
                List<Rectangle> at = ButtonRects(cur);
                Rectangle first = at.Count > 0 ? at[0] : new Rectangle(UI.S(14), cur * RowH - scroll, UI.S(32), RowH);
                ShowActions(cur, new Point(first.Left, Math.Min(Height - UI.S(4), first.Bottom + UI.S(4))));
                return;
            }
            switch (e.KeyCode)
            {
                case Keys.Down: next = Math.Min(Items.Count - 1, cur + 1); break;
                case Keys.Up: next = Math.Max(0, cur < 0 ? 0 : cur - 1); break;
                case Keys.PageDown: next = Math.Min(Items.Count - 1, Math.Max(0, cur) + page); break;
                case Keys.PageUp: next = Math.Max(0, cur - page); break;
                case Keys.Home: next = 0; break;
                case Keys.End: next = Items.Count - 1; break;
                case Keys.Enter:
                    e.Handled = true;
                    if (cur < 0) return;
                    if (RowClicked != null) RowClicked(Items[cur]);
                    else if (Items[cur].Buttons.Count > 0 && MainAction(Items[cur].Buttons[0]) && ButtonClicked != null) ButtonClicked(Items[cur], Items[cur].Buttons[0]);
                    return;
                default: return;
            }
            e.Handled = true;
            if (next >= 0 && next < Items.Count && Items[next].Head) next += next > cur && next + 1 < Items.Count ? 1 : -1;
            if (next < 0 || next == cur || Items[next].Head) return;
            SelectRow(next);
            EnsureVisible(next);
            if (RowClicked != null) RowClicked(Items[next]);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    class ModelLibraryDialog : ThemedForm
    {
        readonly Settings s;
        readonly Segmented tabs;
        readonly PillButton engineChip;
        readonly RowList local = new RowList();
        readonly DrawnPanel hubPanel = new DrawnPanel();
        readonly InputBox search;
        readonly RowList repos = new RowList();
        readonly RowList reco = new RowList();
        readonly RowList variants = new RowList();
        readonly Label variantsTitle, detailSub, skills, reposCaption;
        readonly System.Windows.Forms.Timer typing = new System.Windows.Forms.Timer();
        CancelToken searchCt;
        readonly PillButton moreToggle, pageLink, findButton;
        readonly CatView unimpressed;
        bool showAll, waiting, filled;
        string hubCaption = "";
        RowItem mineRow;
        int searchSeq;
        Rectangle card;
        bool chosen;
        HubRepo shownRepo;
        GgufShape shownShape;
        readonly CancelToken pageCt = new CancelToken();
        volatile bool installing;
        string engineFor, engineSaid = "";
        int enginePart;
        bool engineLoud;
        Action engineThen;
        CancelToken installCt;

        public event Action<string> ModelChosen;

        public bool Busy { get { return installing; } }

        public ModelLibraryDialog(Settings settings, Theme t) : base(t, "Models", WindowW, WindowH)
        {
            s = settings;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(UI.S(640), UI.S(420));
            StartPosition = FormStartPosition.CenterParent;
            tabs = new Segmented(Th, new string[] { "On this PC", "Download" }, 0);
            tabs.AccessibleName = "Model library view";
            tabs.SelectedIndexChanged += delegate { chosen = true; Turn(); };
            engineChip = new PillButton("", Th, false);
            engineChip.Chevron = true;
            engineChip.Click += delegate { EngineMenu(); };
            local.Bare = true;
            local.SetTheme(Th);
            foreach (RowList l in new[] { local, repos, variants }) l.Gutter = UI.S(14);
            local.Plain = true;
            local.ButtonClicked += OnLocalButton;
            local.RowClicked += delegate(RowItem it) { if (it != mineRow) Soft.Swap(hubPanel, card, 200, delegate { ShowMine(it); }); };
            search = new InputBox("Search models");
            search.Field = true;
            search.Glyph = "search";
            search.SetTheme(Th);
            search.Box.KeyDown += delegate (object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; typing.Stop(); Search(); } };
            typing.Interval = 400;
            typing.Tick += delegate { typing.Stop(); Search(); };
            search.Box.TextChanged += delegate { typing.Stop(); typing.Start(); };
            reposCaption = Dialogs.MakeLabel("", Th, true);
            reposCaption.AutoEllipsis = true;
            reposCaption.Visible = false;
            repos.Bare = true;
            repos.SetTheme(Th);
            repos.RowClicked += delegate (RowItem it) { ShowVariants(it); };
            reco.SetTheme(Th);
            reco.RowHeight = 60;
            reco.Bare = true;
            reco.Ground = Surface;
            reco.EmptyText = "";
            reco.ButtonClicked += delegate(RowItem it, string b) { if (!Mine) OnVariantButton(it, b); else if (mineRow != null) OnLocalButton(mineRow, b); };
            variants.Bare = true;
            variants.SetTheme(Th);
            variants.QuietDownloads = true;
            variants.Ground = Surface;
            variants.RowHeight = 54;
            variants.ButtonClicked += OnVariantButton;
            variantsTitle = Dialogs.MakeLabel("", Th, false);
            variantsTitle.ForeColor = Th.Fore;
            variantsTitle.Font = Fonts.Title;
            variantsTitle.AutoEllipsis = true;
            detailSub = Dialogs.MakeLabel("", Th, true);
            detailSub.AutoEllipsis = true;
            skills = Dialogs.MakeLabel("", Th, false);
            skills.ForeColor = Th.Fore;
            foreach (Label l in new[] { variantsTitle, detailSub, skills }) l.BackColor = Surface;
            moreToggle = new PillButton("All sizes", Th, false);
            moreToggle.Chevron = true;
            moreToggle.Click += delegate { if (Mine) { if (mineRow != null) OnLocalButton(mineRow, "Delete"); return; } Soft.Fade(hubPanel, card, 160, delegate { showAll = !showAll; UpdateMore(); PerformLayout(); if (showAll) variants.ShowBest(); }); };
            pageLink = new PillButton("Model page", Th, false);
            pageLink.Glyph = "external";
            pageLink.Click += delegate { if (Mine) { if (mineRow != null) OnLocalButton(mineRow, "Show in folder"); } else if (shownRepo != null) BrowserPane.OpenExternally(Hub.Host + "/" + shownRepo.Id); };
            findButton = new PillButton("Find a model", Th, true);
            findButton.Visible = false;
            unimpressed = new CatView(Th, Th.Chrome, Mood.Bored) { Visible = false };
            findButton.Click += delegate { tabs.SelectedIndex = 1; };
            hubPanel.Controls.AddRange(new Control[] { search, reposCaption, repos, local, variantsTitle, detailSub, pageLink, skills, reco, moreToggle, variants, findButton, unimpressed });
            hubPanel.Paint += delegate(object o, PaintEventArgs pe)
            {
                pe.Graphics.Clear(Th.Chrome);
                if (None || Mine && filled && mineRow == null)
                {
                    string more = None ? noneText : "They answer without internet, and nothing you write leaves this PC.";
                    int line = Fonts.Height("Ag", variantsTitle.Font, 1000), at = unimpressed.Bottom + UI.S(14), room = Math.Min(hubPanel.Width, UI.S(520));
                    TextRenderer.DrawText(pe.Graphics, None ? noneTitle : "No models on this PC yet", variantsTitle.Font, new Rectangle(0, at, hubPanel.Width, line), Th.Fore, Fonts.Mid);
                    Fonts.Draw(pe.Graphics, more, UI.Font, Fonts.Even(more, UI.Font, new Rectangle((hubPanel.Width - room) / 2, at + line + UI.S(8), room, UI.S(90))), Th.ChromeDim, Fonts.Mid);
                    return;
                }
                if (card.IsEmpty || (Mine ? mineRow == null : !waiting && shownRepo == null)) return;
                Relief.Fill(pe.Graphics, card, UI.S(16), Surface, Surface, Th.Dark && !Th.HighContrast ? Color.Empty : Th.Edge, Th.Shine);
                if (Mine || !waiting) return;
                Color bar = Theme.Blend(Surface, Th.Fore, (Th.Dark ? 0.075 : 0.065) * repos.Beat);
                int x = card.X + UI.S(22), wide = card.Width - UI.S(44);
                foreach (Label l in new[] { variantsTitle, detailSub, skills })
                {
                    int tall = UI.S(l == variantsTitle ? 20 : 9);
                    Glyphs.FillRound(pe.Graphics, bar, new Rectangle(x, l.Top + (l.Height - tall) / 2, wide * (l == variantsTitle ? 62 : l == detailSub ? 48 : 72) / 100, tall), tall / 2);
                }
            };
            moreToggle.Ground = pageLink.Ground = Surface;
            reco.Visible = moreToggle.Visible = pageLink.Visible = false;
            hubPanel.BackColor = Th.Chrome;
            AddClose();
            Controls.AddRange(new Control[] { tabs, engineChip, hubPanel });
            ModelDownloads.Changed += OnJobChanged;
            EngineUpdates.Changed += OnUpdatesChanged;
            UpdateJob.Changed += OnUpdateJob;
            FormClosed += delegate { ModelDownloads.Changed -= OnJobChanged; EngineUpdates.Changed -= OnUpdatesChanged; UpdateJob.Changed -= OnUpdateJob; };
            ShowEngine();
            ShowTab();
            RefreshLocal(false);
            EngineUpdates.CheckSoon();
            Early();
        }

        void Early()
        {
            if (Net.Offline) return;
            if (!recalled) { recalled = true; HubPage.Recall(known); }
            DateTime when;
            if (Hub.Remembered(out when).Count == 0 || (DateTime.UtcNow - when).TotalHours > 8) Renew();
        }

        Color Surface { get { return Th.HighContrast ? Th.Back : Th.Card; } }

        protected override bool ProcessDialogKey(Keys k)
        {
            if (k == Keys.Escape) { Close(); return true; }
            return base.ProcessDialogKey(k);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (tabs == null || hubPanel.Parent == null) return;
            int pad = UI.S(24), w = ClientSize.Width, h = ClientSize.Height;
            bool mine = tabs.SelectedIndex == 0;
            tabs.SetBounds(pad, UI.S(14), tabs.PreferredWidth, Relief.High);
            if (engineChip.Visible)
            {
                int ew = engineChip.PreferredWidth;
                engineChip.SetBounds(w - UI.S(62) - ew, UI.S(14), ew, Relief.High);
            }
            int y = UI.S(70);
            hubPanel.SetBounds(pad, y, w - pad * 2, Math.Max(1, h - pad - y));
            int hw = hubPanel.Width, hh = hubPanel.Height, half = Math.Max(UI.S(250), hw * 41 / 100);
            search.SetBounds(0, 0, half, Relief.High);
            int top = mine ? 0 : UI.S(48);
            if (reposCaption.Visible)
            {
                reposCaption.SetBounds(UI.S(14), top, half - UI.S(14), UI.S(24));
                reposCaption.TextAlign = ContentAlignment.MiddleLeft;
                top += UI.S(28);
            }
            repos.SetBounds(0, top, half + repos.Gutter, Math.Max(1, hh - top));
            local.SetBounds(0, top, half + local.Gutter, Math.Max(1, hh - top));
            findButton.SetBounds((hw - findButton.PreferredWidth) / 2, hh / 2 + UI.S(54), findButton.PreferredWidth, UI.S(36));
            unimpressed.Location = new Point((hw - unimpressed.Width) / 2, findButton.Top - UI.S(20) - Fonts.Height("Ag", UI.Font, 1000) - UI.S(8) - Fonts.Height("Ag", variantsTitle.Font, 1000) - UI.S(14) - unimpressed.Height);
            Rectangle was = card;
            card = new Rectangle(half + UI.S(22), 0, Math.Max(UI.S(120), hw - half - UI.S(22)), hh);
            if (card != was) hubPanel.Invalidate();
            int inner = UI.S(22), rx = card.X + inner, rw = card.Width - 2 * inner, ry = UI.S(18);
            int line = Fonts.Height("Ag", variantsTitle.Font, 1000), lines = variantsTitle.Text.Length > 0 && Fonts.Width(variantsTitle.Text, variantsTitle.Font) > rw - UI.S(8) ? 2 : 1;
            variantsTitle.SetBounds(rx - UI.S(1), ry, rw, line * lines + UI.S(4));
            variantsTitle.TextAlign = ContentAlignment.MiddleLeft;
            ry = variantsTitle.Bottom + UI.S(2);
            detailSub.SetBounds(rx, ry, rw, UI.S(22));
            detailSub.TextAlign = ContentAlignment.MiddleLeft;
            ry += UI.S(22) + UI.S(12);
            int sh = skills.Text.Length > 0 ? Fonts.Height(skills.Text, skills.Font, rw) : waiting ? Fonts.Height("Ag", skills.Font, rw) : 0;
            skills.SetBounds(rx, ry, rw, sh);
            if (sh > 0) ry += sh + UI.S(16);
            if (reco.Visible)
            {
                reco.SetBounds(rx - UI.S(2), ry, rw + UI.S(2), UI.S(60));
                ry += UI.S(60) + UI.S(12);
            }
            int bx = rx;
            if (pageLink.Visible)
            {
                pageLink.SetBounds(bx, ry, pageLink.PreferredWidth, Relief.High);
                bx = pageLink.Right + UI.S(8);
            }
            if (moreToggle.Visible) moreToggle.SetBounds(bx, ry, moreToggle.PreferredWidth, Relief.High);
            if (moreToggle.Visible || pageLink.Visible) ry += Relief.High + UI.S(12);
            variants.SetBounds(rx - UI.S(2), ry, rw + variants.Gutter + UI.S(2), Math.Max(0, hh - ry - UI.S(12)));
            engineChip.Visible = mine && (Engine.Instance.Installed || installing && engineFor == null);
        }

        void Turn()
        {
            if (!Visible || !IsHandleCreated) { ShowTab(); return; }
            Rectangle area = new Rectangle(0, UI.S(60), ClientSize.Width, Math.Max(1, ClientSize.Height - UI.S(60)));
            PageTurn.Go(this, area, null, tabs.SelectedIndex == 1 ? 1 : -1, ShowTab);
        }

        bool Mine { get { return tabs.SelectedIndex == 0; } }

        void ShowTab()
        {
            bool mine = Mine;
            search.Visible = !mine;
            local.Visible = mine;
            if (mine) ShowMine(mineRow);
            else
            {
                findButton.Visible = false;
                pageLink.Text = "Model page";
                pageLink.Glyph = "external";
                moreToggle.Chevron = true;
                RowItem on = repos.Items.Find(delegate(RowItem r) { return r.Selected && r.Tag is HubRepo; });
                if (pending) { Blank(); Wait(true); }
                else if (repos.Items.Count == 0) Search();
                else if (on != null) Fill(on);
                else Blank();
            }
            ShowEmpty();
            ShowCaption();
            PerformLayout();
        }

        string noneTitle = "", noneText = "";
        Mood noneFace;

        bool None { get { return !Mine && !pending && noneTitle.Length > 0 && repos.Items.Count == 0; } }

        void ShowEmpty()
        {
            bool none = None, mine = Mine && filled && mineRow == null;
            repos.Visible = !Mine && !none;
            unimpressed.Rest = mine ? Mood.Bored : noneFace;
            unimpressed.Visible = none || mine;
            hubPanel.Invalidate();
        }

        void ShowCaption()
        {
            string text = hubCaption;
            if (Mine)
            {
                int n = 0;
                long all = 0;
                foreach (RowItem r in local.Items) { LocalModel m = r.Tag as LocalModel; if (m == null) continue; n++; all += m.TotalBytes; }
                text = n == 0 ? "" : n + (n == 1 ? " model, " : " models, ") + ModelCatalog.Size(all);
            }
            reposCaption.Text = text;
            reposCaption.Visible = text.Length > 0;
        }

        static string From(string repo) { int at = repo.IndexOf('/'); return at > 0 ? "files from " + Maker(repo.Substring(0, at)) : ""; }

        static string Big(string s) { return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        void ShowMine(RowItem it)
        {
            mineRow = it;
            shownRepo = null;
            waiting = false;
            foreach (RowItem r in local.Items) r.Selected = r == it;
            local.Invalidate();
            reco.Waiting = 0;
            reco.Items.Clear();
            variants.Items.Clear();
            variants.EmptyText = "";
            LocalModel m = it == null ? null : it.Tag as LocalModel;
            DownloadJob job = it == null ? null : it.Tag as DownloadJob;
            Leftover left = it == null ? null : it.Tag as Leftover;
            string title = "", sub = "", can = "";
            RowItem row = new RowItem { Tag = it == null ? null : it.Tag };
            if (m != null)
            {
                GgufShape shape = null;
                try { shape = ModelLibrary.ShapeOf(m.Path); } catch { }
                title = m.Name;
                sub = ModelCatalog.Join(", ", m.Publisher.Length > 0 ? "files from " + Maker(m.Publisher) : null, m.Modified > DateTime.MinValue.AddYears(1) ? (m.OwnDownload ? "downloaded " : "from ") + m.Modified.ToLocalTime().ToString("d MMMM yyyy", CultureInfo.InvariantCulture) : null);
                can = m.Incomplete ? "" : Abilities(m.ToolTemplate, m.ProjectorPath != null, m.Thinking, true);
                row.Title = ModelCatalog.Size(m.TotalBytes);
                row.Aside = m.Quant;
                row.Sub = Big(m.Incomplete ? m.Error ?? "Parts of it are missing" : ModelCatalog.Join(", ", FitWords(Hub.Mem(m), shape), m.Error));
                if (InUse(m.Path)) row.Mark = Used;
                else if (!m.Incomplete) row.Buttons.Add("Use");
                Waits(row);
            }
            else if (job != null)
            {
                title = ModelNames.Plain(job.RepoName);
                sub = From(job.RepoId);
                row.Title = job.Variant == null ? "" : ModelCatalog.Size(job.Variant.TotalBytes);
                row.Aside = job.Variant == null ? "" : job.Variant.Name;
            }
            else if (left != null)
            {
                title = left.Title;
                sub = From(left.RepoId);
                row.Title = ModelCatalog.Size(left.Bytes) + " downloaded";
                row.Sub = left.Busy ? "Finding the rest on Hugging Face" : left.CanContinue ? "The download stopped before it was finished" : "Unfinished, in an earlier model folder";
                if (left.CanContinue) row.Buttons.Add("Continue");
            }
            variantsTitle.Text = title;
            detailSub.Text = Big(sub);
            skills.Text = can;
            bool on = it != null;
            if (on) reco.Items.Add(row);
            if (job != null) Mirror();
            pageLink.Text = "Show in folder";
            pageLink.Glyph = "folder";
            moreToggle.Text = "Delete";
            moreToggle.Chevron = false;
            variants.Visible = false;
            variantsTitle.Visible = detailSub.Visible = reco.Visible = on;
            skills.Visible = can.Length > 0;
            pageLink.Visible = m != null;
            moreToggle.Visible = m != null && m.OwnDownload || left != null;
            findButton.Visible = !on && filled;
            local.Visible = on || !filled;
            ShowEmpty();
            reco.Changed();
            hubPanel.Invalidate();
            PerformLayout();
        }

        void Mirror()
        {
            DownloadJob job = mineRow == null ? null : mineRow.Tag as DownloadJob;
            if (!Mine || job == null || reco.Items.Count == 0) return;
            RowItem r = reco.Items[0];
            r.Progress = job.Progress;
            r.ProgressText = job.Status;
            r.Buttons.Clear();
            r.Buttons.Add(job.Paused ? "Resume" : "Pause");
            r.Buttons.Add("Cancel");
            reco.Invalidate();
        }

        void OnUpdatesChanged() { Post(delegate { ShowEngine(); }); }

        bool fetching;

        void OnUpdateJob()
        {
            if (UpdateJob.OfEngine != null) { fetching = true; return; }
            if (!fetching) return;
            fetching = false;
            Post(delegate { ShowEngine(); RefreshLocal(true); });
        }

        void ShowEngine()
        {
            Engine e = Engine.Instance;
            EngineBuild have = e.Installed ? Engine.BuildFor(e.InstalledBackend) : null;
            engineChip.Text = installing ? engineSaid : have != null ? "Engine: " + have.Title : "";
            engineChip.Visible = Mine && (have != null || installing && engineFor == null);
            PerformLayout();
        }

        static string PathOf(RowItem r)
        {
            LocalModel m = r.Tag as LocalModel;
            object[] tag = r.Tag as object[];
            return m != null ? m.Path : tag != null && tag.Length > 2 ? tag[2] as string : null;
        }

        void Waits(RowItem r)
        {
            string path = engineFor == null ? null : PathOf(r);
            if (path == null || !string.Equals(path, engineFor, StringComparison.OrdinalIgnoreCase)) return;
            r.Progress = enginePart;
            r.ProgressText = engineSaid;
            r.Buttons.Clear();
            r.Buttons.Add("Cancel");
        }

        void WithEngine(string path, Action then)
        {
            if (Engine.Instance.Installed && !installing) { then(); return; }
            string was = engineFor;
            engineFor = path;
            engineThen = then;
            engineLoud = true;
            if (was != null && !string.Equals(was, path, StringComparison.OrdinalIgnoreCase)) Again();
            string why;
            if (!installing) Install(Hardware.RecommendedBackend(out why));
            else ShowRows();
        }

        void Again()
        {
            if (Mine) { ShowMine(mineRow); return; }
            RowItem on = repos.Items.Find(delegate(RowItem r) { return r.Selected && r.Tag is HubRepo; });
            if (on != null) Fill(on);
        }

        void ShowRows()
        {
            foreach (RowList list in new[] { local, reco, variants })
            {
                if (list != local) foreach (RowItem r in list.Items) Waits(r);
                list.Invalidate();
            }
        }

        void StopEngine() { if (installing && installCt != null) installCt.Cancel(); }

        void EngineMenu()
        {
            if (installing)
            {
                ContextMenuStrip stop = Menus.Create(Th);
                stop.Items.Add(Menus.Item("Cancel", false, delegate { StopEngine(); }));
                stop.Closed += delegate { BeginInvoke(new Action(delegate { stop.Dispose(); })); };
                Menus.Drop(stop, engineChip, engineChip.ClientRectangle, UI.S(4), true);
                return;
            }
            string why;
            string rec = Hardware.RecommendedBackend(out why);
            Engine e = Engine.Instance;
            string cur = e.InstalledBackend;
            ContextMenuStrip m = Menus.Create(Th);
            m.Items.Add(Menus.Header((e.InstalledText ?? "llama.cpp") + ", " + why, Th));
            foreach (EngineBuild b in Engine.Builds)
            {
                EngineBuild build = b;
                m.Items.Add(Menus.Item(b.Title + (b.Backend == rec ? " (recommended)" : "") + ", " + ModelCatalog.Size(b.ApproxBytes), b.Backend == cur, delegate
                {
                    if (build.Backend == Engine.Instance.InstalledBackend) return;
                    if (!StopFirst("Switching builds stops it.", "Switch and stop it")) return;
                    engineLoud = true;
                    Install(build.Backend);
                }));
            }
            EngineRelease upd = EngineUpdates.Available;
            if (upd != null || !e.OnTestedBuild) m.Items.Add(new ToolStripSeparator());
            if (upd != null)
                m.Items.Add(Menus.Item("Update to llama.cpp " + upd.Version, false, delegate { Newer(upd); }));
            if (!e.OnTestedBuild && cur != null && e.OlderThanTested)
                m.Items.Add(Menus.Item("Update to llama.cpp " + Engine.BuildVersion + ", the tested release", false, delegate { Newer(Engine.Tested(Engine.Instance.InstalledBackend)); }));
            else if (!e.OnTestedBuild && cur != null)
            {
                string backend = cur;
                m.Items.Add(Menus.Item("Go back to llama.cpp " + Engine.BuildVersion + ", the tested release", false, delegate
                {
                    if (!StopFirst("Going back stops it.", "Go back and stop it")) return;
                    engineLoud = true;
                    Install(backend);
                }));
            }
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Menus.Item("Change the model folder...", false, delegate { ChooseFolder(); }));
            m.Items.Add(Menus.Item("Remove the engine", false, delegate
            {
                if (!Alert.Confirm(this, Th, "Remove the built-in engine from this PC? Downloaded models stay where they are.", Text, "Remove", true)) return;
                string err = Engine.Instance.Uninstall();
                if (err != null) Alert.Show(this, Th, "Could not remove the engine: " + err, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowEngine();
            }));
            m.Closed += delegate { BeginInvoke(new Action(delegate { m.Dispose(); })); };
            Menus.Drop(m, engineChip, engineChip.ClientRectangle, UI.S(4), true);
        }

        bool StopFirst(string what, string action)
        {
            if (!Engine.Instance.Running && !Engine.Instance.Starting) return true;
            return Alert.Ask(this, Th, "The built-in engine is running a model. " + what, Text, action);
        }

        void Newer(EngineRelease r)
        {
            if (r != null) UpdateFlow.Engine(this, Th, UpdateJob.OfEngine != null ? UpdateJob.OfEngine.Release : r);
        }

        void Install(string backend)
        {
            installing = true;
            installCt = new CancelToken();
            CancelToken ct = installCt;
            enginePart = 0;
            engineSaid = "Getting the engine";
            ShowEngine();
            ShowRows();
            Thread th = new Thread(delegate ()
            {
                string err;
                try
                {
                    Action<string, long, long> progress = delegate (string status, long done, long total)
                    {
                        int part = total > 0 && !status.StartsWith("Unpacking", StringComparison.Ordinal) ? (int)Math.Min(100, done * 100 / total) : -1;
                        Post(delegate
                        {
                            if (!installing) return;
                            enginePart = part < 0 ? 1000 : part * 10;
                            engineSaid = part < 0 ? "Unpacking the engine" : "Getting the engine, " + part + "%";
                            ShowEngine();
                            ShowRows();
                        });
                    };
                    err = Engine.Instance.Install(backend, progress, ct);
                }
                catch (Exception ex) { err = ex.Message; }
                Post(delegate
                {
                    installing = false;
                    string path = engineFor;
                    Action then = engineThen;
                    bool loud = engineLoud && !ct.IsCancelled;
                    engineFor = null;
                    engineThen = null;
                    engineLoud = false;
                    if (path != null) Again();
                    ShowEngine();
                    ShowRows();
                    if (err != null)
                    {
                        if (!Visible) { Close(); return; }
                        if (loud && Alert.Ask(this, Th, "The engine that models on this PC run with could not be downloaded: " + err.TrimEnd('.', ' ') + ".", Text, "Try again"))
                        {
                            engineLoud = true;
                            engineFor = path;
                            engineThen = then;
                            Install(backend);
                        }
                        return;
                    }
                    if (then != null) then();
                    if (!Visible) { Close(); return; }
                    RefreshLocal(true);
                });
            });
            th.IsBackground = true;
            th.Name = "Engine download";
            th.Start();
        }

        readonly List<Action> early = new List<Action>();

        void Post(Action a)
        {
            try
            {
                if (IsDisposed) return;
                if (!IsHandleCreated)
                {
                    lock (early)
                    {
                        if (!IsHandleCreated) { early.Add(a); return; }
                    }
                }
                BeginInvoke(a);
            }
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Action[] q;
            lock (early) { q = early.ToArray(); early.Clear(); }
            foreach (Action a in q) { try { BeginInvoke(a); } catch { } }
        }

        bool localBusy, localAgain, localForce;

        void RefreshLocal(bool force)
        {
            if (localBusy) { localAgain = true; localForce |= force; return; }
            localBusy = true;
            Thread t = new Thread(delegate ()
            {
                List<LocalModel> list;
                try { list = ModelLibrary.Scan(force); } catch { list = new List<LocalModel>(); }
                Dictionary<string, GgufShape> found = new Dictionary<string, GgufShape>(StringComparer.OrdinalIgnoreCase);
                foreach (LocalModel m in list)
                {
                    if (m.IsProjector || m.Helper || m.PartIndex > 1) continue;
                    try { GgufShape g = ModelLibrary.ShapeOf(m.Path); if (g != null) found[m.Path] = g; } catch { }
                }
                List<Leftover> left;
                try { left = ModelDownloads.Leftovers(); } catch { left = new List<Leftover>(); }
                Post(delegate
                {
                    FillLocal(list, found, left);
                    localBusy = false;
                    if (localAgain)
                    {
                        bool f = localForce;
                        localAgain = localForce = false;
                        RefreshLocal(f);
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        double KvPerElem { get { return Hub.KvBytesPerElem(s.EngineKv); } }

        string FitWords(long bytes, GgufShape shape)
        {
            string f = Hub.Fit(bytes, shape, KvPerElem);
            return f == "fits" ? "fits your graphics card" : f == "fitsram" ? "runs on the processor" : f == "partial" ? "bigger than the graphics memory, so slower" : f == "tight" ? "needs most of this PC\u2019s memory" : "too big for this PC";
        }

        void FillLocal(List<LocalModel> list, Dictionary<string, GgufShape> shapes, List<Leftover> left)
        {
            string keep = null;
            object was = mineRow == null ? null : mineRow.Tag;
            Leftover wasLeft = was as Leftover;
            if (was is LocalModel) keep = ((LocalModel)was).Path;
            local.Items.Clear();
            HashSet<string> unfinished = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DownloadJob j in ModelDownloads.Listed())
                foreach (string t in Downloader.Targets(j.RepoId, j.Variant))
                    try { unfinished.Add(Path.GetFullPath(t)); } catch { }
            foreach (Leftover u in left)
            {
                foreach (string f in u.Files) unfinished.Add(f);
                RowItem lr = new RowItem();
                lr.Title = u.Title;
                lr.Mark = "Unfinished";
                lr.Sub = LeftoverText(u);
                if (u.CanContinue) lr.Buttons.Add("Continue");
                lr.Buttons.Add("Delete");
                lr.Tag = u;
                local.Items.Add(lr);
            }
            foreach (DownloadJob j in ModelDownloads.Listed())
            {
                RowItem jr = new RowItem();
                jr.Title = ModelNames.Plain(j.RepoName);
                jr.Progress = j.Progress;
                jr.ProgressText = j.Status;
                jr.Buttons.Add(j.Paused ? "Resume" : "Pause");
                jr.Buttons.Add("Cancel");
                jr.Tag = j;
                local.Items.Add(jr);
            }
            foreach (LocalModel m in list)
            {
                if (m.IsProjector || m.Helper || m.PartIndex > 1) continue;
                if (m.Incomplete && unfinished.Contains(m.Path)) continue;
                RowItem it = new RowItem();
                it.Title = m.DisplayName;
                it.Sub = ModelCatalog.Join(", ", ModelCatalog.Size(m.TotalBytes), m.Incomplete ? "unfinished" : m.ToolTemplate ? null : "can\u2019t use tools");
                bool inUse = InUse(m.Path);
                if (inUse) it.Mark = Used;
                if (!m.Incomplete && !inUse) it.Buttons.Add("Use");
                it.Buttons.Add("Show in folder");
                if (m.OwnDownload) it.Buttons.Add("Delete");
                it.Tag = m;
                it.Selected = keep != null && string.Equals(keep, m.Path, StringComparison.OrdinalIgnoreCase);
                local.Items.Add(it);
            }
            local.Changed();
            filled = true;
            RowItem pick = local.Items.Find(delegate(RowItem r) { LocalModel m = r.Tag as LocalModel; Leftover u = r.Tag as Leftover; return keep != null ? m != null && string.Equals(m.Path, keep, StringComparison.OrdinalIgnoreCase) : was != null && (r.Tag == was || u != null && wasLeft != null && u.Key == wasLeft.Key); })
                ?? local.Items.Find(delegate(RowItem r) { return r.Mark == Used; }) ?? (local.Items.Count > 0 ? local.Items[0] : null);
            if (Mine) ShowMine(pick); else mineRow = pick;
            ShowCaption();
            PerformLayout();
            if (!chosen)
            {
                chosen = true;
                if (local.Items.Count == 0 && !Net.Offline && tabs.SelectedIndex == 0) tabs.SelectedIndex = 1;
            }
        }

        static string LeftoverText(Leftover u)
        {
            if (u.Busy) return "Finding the files on Hugging Face...";
            return ModelCatalog.Join(", ", ModelCatalog.Size(u.Bytes) + " downloaded so far", u.CanContinue ? null : "in an earlier model folder");
        }

        void LeftoverButton(RowItem it, Leftover u, string b)
        {
            if (u.Busy) return;
            if (b == "Delete")
            {
                if (!Alert.Confirm(this, Th, "Delete the unfinished download of " + u.Title + " (" + ModelCatalog.Size(u.Bytes) + ")?", Text, "Delete", true)) return;
                ModelDownloads.Forget(u);
                RefreshLocal(true);
                return;
            }
            if (b != "Continue") return;
            u.Busy = true;
            it.Sub = LeftoverText(u);
            local.Invalidate();
            Thread t = new Thread(delegate ()
            {
                string err = null;
                List<HubVariant> vs;
                try { vs = Hub.Variants(u.RepoId, null, out err); } catch (Exception ex) { vs = new List<HubVariant>(); err = ex.Message; }
                HubVariant v = vs.Count > 0 ? ModelDownloads.Match(u, vs) : null;
                Post(delegate
                {
                    u.Busy = false;
                    if (IsDisposed) return;
                    it.Sub = LeftoverText(u);
                    local.Invalidate();
                    if (v == null)
                    {
                        Alert.Show(this, Th, vs.Count == 0 ? "Mingent could not reach Hugging Face to continue this download: " + (err ?? "no answer").TrimEnd('.', ' ') + "." : "These files are no longer on Hugging Face, so this download can\u2019t be continued. You can delete it.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (!CanStore(v, u.Bytes)) return;
                    HubRepo repo = new HubRepo();
                    repo.Id = u.RepoId;
                    ModelDownloads.Start(repo, v);
                    RefreshLocal(false);
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        void OnLocalButton(RowItem it, string b)
        {
            Leftover u = it.Tag as Leftover;
            if (u != null) { LeftoverButton(it, u, b); return; }
            DownloadJob job = it.Tag as DownloadJob;
            if (job != null)
            {
                JobButton(job, b);
                it.ProgressText = job.Status;
                local.Invalidate();
                Mirror();
                return;
            }
            LocalModel m = (LocalModel)it.Tag;
            if (b == "Cancel") StopEngine();
            else if (b == "Use")
            {
                WithEngine(m.Path, delegate { Take(m.Path); });
            }
            else if (b == "Show in folder")
            {
                try { Process.Start(Native.WindowsExe("explorer.exe"), "/select,\"" + m.Path + "\""); } catch { }
            }
            else if (b == "Delete")
            {
                if (!Alert.Confirm(this, Th, "Delete " + m.DisplayName + " (" + ModelCatalog.Size(m.TotalBytes) + ")?", Text, "Delete", true)) return;
                if ((Engine.Instance.Running || Engine.Instance.Starting) && string.Equals(Engine.Instance.ModelPath, m.Path, StringComparison.OrdinalIgnoreCase)) Engine.Instance.Stop();
                string err;
                if (!ModelLibrary.DeleteOwn(m, out err)) Alert.Show(this, Th, "Could not delete it: " + err, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RefreshLocal(true);
            }
        }

        void Search()
        {
            string q = search.Box.Text.Trim();
            int seq = ++searchSeq;
            if (searchCt != null) searchCt.Cancel();
            CancelToken ct = new CancelToken();
            searchCt = ct;
            bool suggest = q.Length == 0;
            if (suggest)
            {
                DateTime when;
                if (!recalled) { recalled = true; HubPage.Recall(known); }
                List<HubRepo> had = Hub.Remembered(out when);
                if (had.Count > 0)
                {
                    pending = false;
                    if (repos.Items.Count == 0) ShowRepos(had, true, false, null);
                    else Soft.Swap(hubPanel, 240, delegate { ShowRepos(had, true, false, null); });
                    if ((DateTime.UtcNow - when).TotalHours > 8) Renew();
                    return;
                }
            }
            Action wait = delegate
            {
                if (seq != searchSeq || !pending) return;
                repos.Items.Clear();
                repos.Waiting = 12;
                repos.ScrollToTop();
                repos.Changed();
                Blank();
                Wait(true);
            };
            pending = true;
            ShowEmpty();
            if (repos.Items.Count == 0) wait();
            else
            {
                System.Windows.Forms.Timer late = new System.Windows.Forms.Timer { Interval = 500 };
                late.Tick += delegate { late.Dispose(); if (seq == searchSeq && pending) Soft.Fade(hubPanel, 160, wait); };
                late.Start();
            }
            Thread t = new Thread(delegate ()
            {
                string err = null;
                List<HubRepo> res;
                HashSet<string> good = null;
                bool fallback = false;
                try
                {
                    if (suggest)
                    {
                        for (int i = 0; i < 500 && renewing && !ct.IsCancelled; i++) Thread.Sleep(40);
                        DateTime got;
                        err = null;
                        res = Hub.Remembered(out got);
                        if (res.Count == 0) res = Hub.Suggested(ct, out err);
                        if (res.Count == 0 && !ct.IsCancelled)
                        {
                            string err2;
                            List<HubRepo> top = Hub.Search("", ct, out err2);
                            if (top.Count > 0) { res = top; err = null; suggest = false; fallback = true; }
                        }
                        else if (res.Count > 0) Hub.Remember(res);
                    }
                    else
                    {
                        HashSet<string> sizes = null;
                        Thread side = new Thread(delegate () { try { sizes = Hub.GoodSizes(q, ct); } catch { } });
                        side.IsBackground = true;
                        side.Start();
                        res = Hub.Search(q, ct, out err);
                        side.Join(20000);
                        good = sizes;
                    }
                }
                catch (Exception ex) { res = new List<HubRepo>(); err = ex.Message; }
                if (ct.IsCancelled) return;
                if (good != null && good.Count > 0)
                {
                    List<HubRepo> first = new List<HubRepo>(), rest = new List<HubRepo>();
                    foreach (HubRepo r in res) { r.GoodSize = good.Contains(r.Id); if (r.GoodSize) first.Add(r); else rest.Add(r); }
                    first.AddRange(rest);
                    res = first;
                }
                Post(delegate
                {
                    if (seq != searchSeq) return;
                    pending = false;
                    Soft.Swap(hubPanel, 240, delegate { ShowRepos(res, suggest, fallback, err); });
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        static bool renewing;

        void Renew()
        {
            if (renewing || Net.Offline) return;
            renewing = true;
            Thread t = new Thread(delegate ()
            {
                List<HubRepo> l = null;
                try { string err; l = Hub.Suggested(new CancelToken(), out err); if (l.Count > 0) Hub.Remember(l); }
                catch (Exception) { }
                finally { renewing = false; }
                if (l != null && l.Count > 0) try { Post(delegate { for (int i = 0; i < Math.Min(2, l.Count); i++) if (!known.ContainsKey(l[i].Id)) Fetch(l[i], delegate { }); }); } catch (Exception) { }
            });
            t.IsBackground = true;
            t.Name = "Popular models for next time";
            t.Start();
        }

        void ShowRepos(List<HubRepo> res, bool suggest, bool fallback, string err)
        {
            repos.Items.Clear();
            repos.Waiting = 0;
            repos.ScrollToTop();
            Wait(false);
            bool off = err != null && Net.Offline;
            noneFace = off ? Mood.Asleep : err != null ? Mood.Sorry : Mood.Bored;
            noneTitle = off ? "Offline mode is on" : err != null ? "Hugging Face didn\u2019t answer" : suggest ? "No suggestions right now" : "Nothing found";
            noneText = off ? "Switch it off in Settings > Privacy to find new models." : err != null ? err : suggest ? "Search for a model by name, like qwen or gemma." : "Try a shorter name.";
            double lo, hi;
            Hub.ParamRange(out lo, out hi);
            hubCaption = fallback ? "Most downloaded" : suggest ? res.Count > 0 && res[0].Score > 0 ? "Best for this PC, by Artificial Analysis score" : Popular : "";
            if (!suggest && !fallback || res.Count == 0) hubCaption = "";
            ShowCaption();
            bool ranked = false;
            Func<HubRepo, string, string> line = delegate(HubRepo r, string who) { double size = Params(r); return ModelCatalog.Join(", ", r.Score > 0 ? "Score " + r.Score.ToString("0.#", CultureInfo.InvariantCulture) : null, who, suggest ? r.Created > DateTime.MinValue ? Month(r.Created) : null : size > 0 ? "about " + ModelCatalog.Size((long)(size * 0.62 * (1L << 30))) : null, size > hi * 1.15 ? "too big for this PC" : null, r.TemplateKnown && !r.Tools ? "can\u2019t use tools" : null, r.Gated ? "needs a login" : null, !r.Official && !r.Verified && r.Downloads < 1000 ? "few downloads" : null); };
            foreach (HubRepo r in res)
            {
                if (ranked && r.Score <= 0) repos.Items.Add(new RowItem { Head = true, Title = Popular });
                ranked = r.Score > 0;
                RowItem it = new RowItem();
                it.Title = ModelNames.Plain(r.Name);
                it.Sub = line(r, Maker(r.MadeBy));
                it.Can = new[] { r.TemplateKnown && r.Tools, r.Vision, r.Thinking };
                it.Tag = r;
                repos.Items.Add(it);
            }
            Tell(delegate(HubRepo r) { return line(r, (string.Equals(r.Author, r.MadeBy, StringComparison.OrdinalIgnoreCase) ? "" : "from ") + Maker(r.Author)); });
            Tell(delegate(HubRepo r) { return line(r, r.Id.Substring(r.Id.IndexOf('/') + 1)); });
            repos.Changed();
            PerformLayout();
            if (repos.Items.Count > 0) repos.Items[0].Selected = true;
            ShowEmpty();
            if (Mine) return;
            if (repos.Items.Count > 0) { if (repos.Items[0].Tag != shownRepo) Fill(repos.Items[0]); }
            else Blank();
            for (int n = 0; n < 3; n++) Ahead(n);
        }

        void Tell(Func<HubRepo, string> more)
        {
            Dictionary<string, int> same = new Dictionary<string, int>();
            foreach (RowItem r in repos.Items) { int n; same.TryGetValue(r.Title + "\n" + r.Sub, out n); same[r.Title + "\n" + r.Sub] = n + 1; }
            foreach (RowItem r in repos.Items) if (r.Tag is HubRepo && same[r.Title + "\n" + r.Sub] > 1) r.Sub = Big(more((HubRepo)r.Tag));
        }

        void Ahead(int n)
        {
            if (IsDisposed || !hubPanel.Visible || n > 8 || n >= repos.Items.Count) return;
            HubRepo next = repos.Items[n].Tag as HubRepo;
            if (next == null || known.ContainsKey(next.Id)) Ahead(n + 3);
            else Fetch(next, delegate { Ahead(n + 3); });
        }

        bool pending;
        Motion beating;

        void Wait(bool on)
        {
            waiting = on && !Mine;
            if (Mine) return;
            if (on) { reco.Waiting = 1; reco.Visible = true; reco.Changed(); PerformLayout(); }
            hubPanel.Invalidate();
            if (on) Appear();
        }

        void Appear()
        {
            if (repos.Waiting + reco.Waiting == 0 || IsDisposed) return;
            if (beating != null) beating.Stop();
            beating = null;
            repos.Beat = reco.Beat = 0;
            if (!Motion.Allowed(hubPanel)) { repos.Beat = reco.Beat = 1; return; }
            beating = Motion.Run(hubPanel, 1200, Curve.Flat, delegate(double k) { double t = Math.Max(0, k * 1200 - 480) / 720; Beat(t * t * (3 - 2 * t)); }, delegate { beating = null; Breathe(false); });
        }

        void Breathe(bool up)
        {
            if (beating != null || repos.Waiting + reco.Waiting == 0 || IsDisposed || !Motion.Allowed(hubPanel)) return;
            beating = Motion.Run(hubPanel, 1200, Curve.Drift, delegate(double k) { Beat(up ? 0.5 + 0.5 * k : 1 - 0.5 * k); }, delegate { beating = null; Breathe(!up); });
        }

        void Beat(double strength)
        {
            strength = Math.Round(strength * 24) / 24;
            if (repos.Beat == strength && reco.Beat == strength) return;
            repos.Beat = reco.Beat = strength;
            if (repos.Waiting > 0) repos.Invalidate();
            if (reco.Waiting > 0) reco.Invalidate();
            if (waiting) hubPanel.Invalidate(card);
        }

        void Blank()
        {
            if (Mine) return;
            shownRepo = null;
            reco.Waiting = 0;
            variantsTitle.Text = detailSub.Text = skills.Text = variants.EmptyText = "";
            reco.Items.Clear();
            variants.Items.Clear();
            reco.Visible = pageLink.Visible = false;
            UpdateMore();
            variantsTitle.Visible = detailSub.Visible = skills.Visible = variants.Visible = false;
            PerformLayout();
        }

        static readonly string[] Makers = { "Meta|meta-models", "Thinking Machines|thinkingmachines", "OpenBMB|openbmb", "Nanbeige", "Unsloth|unsloth", "LM Studio|lmstudio-community", "ggml|ggml-org", "Bartowski|bartowski", "NVIDIA", "OpenAI", "DeepSeek", "Mistral AI|mistralai", "Meta|meta-llama", "IBM|ibm-granite", "Hugging Face|HuggingFaceTB", "Liquid AI|LiquidAI", "LG AI|LGAI-EXAONE", "Moonshot AI|moonshotai", "Z.ai|zai-org", "MiniMax|MiniMaxAI", "Cohere|CohereLabs", "Ai2|allenai", "TII|tiiuae" };

        static string Maker(string author)
        {
            string full;
            foreach (string m in Makers)
            {
                string[] p = m.Split('|');
                if (string.Equals(p[p.Length - 1], author, StringComparison.OrdinalIgnoreCase)) return p[0];
            }
            full = Hub.LabName(author);
            if (full != null) return full;
            return author.Length > 1 && char.IsLower(author[0]) ? char.ToUpperInvariant(author[0]) + author.Substring(1) : author;
        }

        static double Params(HubRepo r)
        {
            double n;
            string s = r.SizeText ?? "";
            int b = s.IndexOf('B');
            return b > 0 && double.TryParse(s.Substring(0, b), NumberStyles.Float, CultureInfo.InvariantCulture, out n) ? n : r.Weights / 1e9;
        }

        static string Skills(HubRepo r) { return Abilities(r.Tools, r.Vision, r.Thinking, r.TemplateKnown); }

        static string Abilities(bool tools, bool sees, bool thinks, bool known)
        {
            List<string> l = new List<string>();
            if (known && tools) l.Add("use tools");
            if (sees) l.Add("see images");
            if (thinks) l.Add("think before it answers");
            string can = l.Count == 0 ? "" : "Can " + (l.Count == 1 ? l[0] : string.Join(", ", l.GetRange(0, l.Count - 1).ToArray()) + " and " + l[l.Count - 1]) + ".";
            return known && !tools ? ("Can\u2019t use tools, so the agent can\u2019t do much with it. " + can).Trim() : can;
        }

        void UpdateMore()
        {
            int n = variants.Items.Count;
            moreToggle.Visible = n > 1 && reco.Items.Count > 0;
            moreToggle.Text = showAll ? "Hide all sizes" : "All sizes (" + n + ")";
            moreToggle.ChevronUp = showAll;
            variants.Visible = showAll || reco.Items.Count == 0;
            moreToggle.Invalidate();
        }

        static string Count(long n)
        {
            if (n >= 1000000) return (n / 1000000.0).ToString("0.#", CultureInfo.InvariantCulture) + "M";
            if (n >= 1000) return (n / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + "K";
            return n.ToString(CultureInfo.InvariantCulture);
        }

        static string Month(DateTime utc) { return utc.ToLocalTime().ToString("MMM yyyy", CultureInfo.InvariantCulture); }

        void ShowVariants(RowItem it)
        {
            foreach (RowItem r in repos.Items) r.Selected = r == it;
            repos.Invalidate();
            if (it.Tag == shownRepo) return;
            Soft.Swap(hubPanel, card, 200, delegate { Fill(it); });
        }

        void Fill(RowItem it)
        {
            HubRepo repo = (HubRepo)it.Tag;
            shownRepo = repo;
            showAll = false;
            variantsTitle.Visible = detailSub.Visible = skills.Visible = true;
            variantsTitle.Text = ModelNames.Plain(repo.Name);
            bool top = repo.Score > 0 && repos.Items.Count > 0 && repos.Items[0].Tag == repo;
            skills.Text = (repo.Score > 0 ? "Scores " + repo.Score.ToString("0.#", CultureInfo.InvariantCulture) + " on the Artificial Analysis Intelligence Index" + (top ? ", the highest of the models that run on this PC. " : ". ") : "") + Skills(repo);
            shownShape = null;
            detailSub.Text = DetailLine(repo, null);
            pageLink.Visible = true;
            reco.Items.Clear();
            variants.Items.Clear();
            variants.EmptyText = "";
            HubPage had;
            if (known.TryGetValue(repo.Id, out had))
            {
                reco.Waiting = 0;
                Put(repo, had.Variants, had.Shape, ModelLibrary.Latest(), null);
                if ((DateTime.UtcNow - had.When).TotalMinutes > 10 && !Net.Offline) Fetch(repo, delegate(HubPage p) { if (p != had && shownRepo == repo) Soft.Swap(hubPanel, card, 200, delegate { Put(repo, p.Variants, p.Shape, ModelLibrary.Latest(), p.Error); }); });
                return;
            }
            reco.Waiting = 1;
            reco.Visible = true;
            reco.Changed();
            variants.Changed();
            UpdateMore();
            PerformLayout();
            Appear();
            Fetch(repo, delegate(HubPage p) { if (shownRepo == repo) Soft.Swap(hubPanel, card, 200, delegate { Put(repo, p.Variants, p.Shape, ModelLibrary.Latest(), p.Error); }); });
        }

        static readonly Dictionary<string, HubPage> known = new Dictionary<string, HubPage>();
        static bool recalled, pagesNew;
        readonly Dictionary<string, List<Action<HubPage>>> coming = new Dictionary<string, List<Action<HubPage>>>();

        void Fetch(HubRepo repo, Action<HubPage> then)
        {
            List<Action<HubPage>> want;
            if (coming.TryGetValue(repo.Id, out want)) { want.Add(then); return; }
            coming[repo.Id] = want = new List<Action<HubPage>> { then };
            CancelToken ct = pageCt;
            HubPage had;
            known.TryGetValue(repo.Id, out had);
            double kv = KvPerElem;
            int room = s.EngineContext;
            Thread t = new Thread(delegate ()
            {
                HubPage p = new HubPage();
                bool later = false;
                try { p.Variants = Hub.Variants(repo.Id, ct, out p.Error); } catch (Exception ex) { p.Error = ex.Message; }
                if (had != null && (p.Error != null || p.Same(had))) { if (p.Error == null) had.When = DateTime.UtcNow; p = had; }
                else
                {
                    try
                    {
                        p.Shape = Hub.Shape(repo.Id, p.Variants, ct);
                        if (p.Shape != null && p.Shape.PerLayer && !Hub.Settled(p.Variants, p.Shape, kv, room))
                        {
                            later = Hub.Guess(p.Variants, p.Shape);
                            if (!later) Hub.Measure(repo.Id, p.Variants, ct);
                        }
                    }
                    catch (Exception) { }
                }
                if (ct.IsCancelled) return;
                Post(delegate
                {
                    coming.Remove(repo.Id);
                    if (p.Error == null && p.Variants.Count > 0) { known[repo.Id] = p; pagesNew = true; }
                    foreach (Action<HubPage> a in want) a(p);
                });
                if (!later) return;
                HubPage exact = new HubPage { Shape = p.Shape, Variants = p.Variants.ConvertAll(delegate(HubVariant v) { return v.Copy(); }) };
                try { Hub.Measure(repo.Id, exact.Variants, ct); } catch (Exception) { return; }
                if (ct.IsCancelled) return;
                Post(delegate
                {
                    known[repo.Id] = exact;
                    if (shownRepo != repo || Mine) return;
                    string was = Read();
                    Put(repo, exact.Variants, exact.Shape, ModelLibrary.Latest(), null);
                    if (Read() != was) Soft.Fade(hubPanel, card, 150, delegate { });
                });
            });
            t.IsBackground = true;
            t.Name = "Model page";
            t.Start();
        }

        string Read()
        {
            string s = "";
            foreach (RowItem r in reco.Items) s += r.Title + r.Aside + r.Sub;
            return s;
        }

        void Put(HubRepo repo, List<HubVariant> vs, GgufShape shape, List<LocalModel> have, string err)
        {
            int room;
            HubVariant best = Hub.Recommend(vs, shape, Hub.KvBytesPerElem(s.EngineKv), s.EngineContext, out room);
            shownShape = shape;
            detailSub.Text = DetailLine(repo, shape);
            reco.Waiting = 0;
            reco.Items.Clear();
            variants.Items.Clear();
            variants.EmptyText = err != null ? "Could not list the files: " + err : "This repository has no GGUF files.";
            foreach (HubVariant v in vs)
            {
                if (v == best) reco.Items.Add(VariantRow(repo, v, have, true, shape));
                RowItem r = VariantRow(repo, v, have, v == best, shape);
                r.Best = v == best;
                variants.Items.Add(r);
            }
            reco.Visible = reco.Items.Count > 0;
            reco.Changed();
            variants.Changed();
            UpdateMore();
            PerformLayout();
        }

        static string DetailLine(HubRepo repo, GgufShape shape)
        {
            return ModelCatalog.Join(", ", "By " + Maker(repo.MadeBy), string.Equals(repo.MadeBy, repo.Author, StringComparison.OrdinalIgnoreCase) ? null : "files from " + Maker(repo.Author), repo.Created > DateTime.MinValue ? Month(repo.Created) : null, Count(repo.Downloads) + " downloads");
        }

        RowItem VariantRow(HubRepo repo, HubVariant v, List<LocalModel> have, bool recommended, GgufShape shape)
        {
            RowItem r = new RowItem();
            string words = FitWords(Hub.Mem(v), shape);
            r.Title = ModelCatalog.Size(v.TotalBytes);
            r.Aside = v.Name;
            string fit = Hub.Fit(Hub.Mem(v), shape, KvPerElem);
            r.Sub = recommended ? "Best size for this PC, " + words : ModelCatalog.Join(", ", QuantNote(v.Quant), fit == "fits" || fit == "fitsram" ? null : words);
            bool verified = true;
            foreach (HubFile f in v.Files) if (f.Sha256.Length == 0) verified = false;
            if (!verified) r.Sub += ", no checksum";
            string localPath = ModelLibrary.LocalPathFor(repo.Id, v, have);
            r.Tag = new object[] { repo, v, localPath };
            DownloadJob job = ModelDownloads.Find(repo.Id, v);
            if (job != null && (!job.Finished || job.Paused || job.Error != null)) ApplyJob(r, job);
            else if (InUse(localPath)) r.Mark = Used;
            else r.Buttons.Add(localPath != null ? "Use" : "Download");
            return r;
        }

        const string Used = "In use", Popular = "Popular right now";

        bool InUse(string path) { return path != null && string.Equals(s.AiModel ?? "", "engine:" + path, StringComparison.OrdinalIgnoreCase); }

        void Take(string path)
        {
            if (ModelChosen != null) ModelChosen("engine:" + path);
            Action mark = delegate
            {
                foreach (RowList list in new[] { local, reco, variants })
                {
                    foreach (RowItem r in list.Items)
                    {
                        object[] tag = r.Tag as object[];
                        LocalModel m = r.Tag as LocalModel;
                        string file = m != null ? m.Path : tag != null && tag.Length > 2 ? tag[2] as string : null;
                        if (file == null || r.Progress >= 0) continue;
                        if (InUse(file)) { r.Mark = Used; r.Buttons.Remove("Use"); }
                        else if (r.Mark == Used) { r.Mark = ""; r.Buttons.Insert(0, "Use"); }
                    }
                    list.Invalidate();
                }
            };
            Soft.Fade(hubPanel, 170, mark);
            RefreshLocal(false);
        }

        static void JobButton(DownloadJob job, string b)
        {
            if (b == "Pause") ModelDownloads.Pause(job);
            else if (b == "Resume") ModelDownloads.Resume(job);
            else if (b == "Cancel") ModelDownloads.Drop(job);
        }

        void ApplyJob(RowItem r, DownloadJob job)
        {
            object[] tag = r.Tag as object[];
            r.Buttons.Clear();
            if (!job.Finished || job.Paused)
            {
                r.Progress = job.Progress;
                r.ProgressText = job.Status;
                r.Buttons.Add(job.Paused ? "Resume" : "Pause");
                r.Buttons.Add("Cancel");
                return;
            }
            r.Progress = -1;
            if (job.Error != null)
            {
                r.Sub = job.Error;
                r.Buttons.Add("Download");
                return;
            }
            if (tag != null) tag[2] = job.LocalPath;
            r.Sub = job.Text + (job.LocalPath != null ? ", " + job.LocalPath : "");
            r.Buttons.Add(job.LocalPath != null ? "Use" : "Download");
        }

        void OnJobChanged(DownloadJob job)
        {
            Post(delegate
            {
                if (IsDisposed) return;
                foreach (RowList list in new RowList[] { reco, variants })
                {
                    foreach (RowItem r in list.Items)
                    {
                        object[] tag = r.Tag as object[];
                        if (tag == null || !job.Is(((HubRepo)tag[0]).Id, tag[1] as HubVariant)) continue;
                        ApplyJob(r, job);
                    }
                    list.Invalidate();
                }
                bool shown = false;
                foreach (RowItem r in local.Items)
                {
                    if (r.Tag != job) continue;
                    shown = true;
                    r.Progress = job.Progress;
                    r.ProgressText = job.Status;
                    r.Buttons.Clear();
                    r.Buttons.Add(job.Paused ? "Resume" : "Pause");
                    r.Buttons.Add("Cancel");
                }
                Mirror();
                if ((job.Finished && !job.Paused) || !shown) RefreshLocal(job.Finished);
                else local.Invalidate();
            });
        }

        void ChooseFolder()
        {
            string err;
            if (ModelFolder.Choose(this, Th, s, out err))
            {
                RefreshLocal(true);
            }
            else if (err != null) Alert.Show(this, Th, err, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }


        static string QuantNote(string q)
        {
            string u = (q ?? "").ToUpperInvariant();
            if (u.StartsWith("UD-")) u = u.Substring(3);
            if (u.StartsWith("I")) u = u.Substring(1);
            if (u.Contains("F16") || u.Contains("F32")) return "Original quality";
            if (u.StartsWith("Q8")) return "Almost original quality";
            if (u.StartsWith("Q6") || u.StartsWith("Q5")) return "Higher quality";
            if (u.StartsWith("Q4")) return "Good quality";
            if (u.StartsWith("Q3")) return "Lower quality";
            return u.StartsWith("Q2") || u.StartsWith("Q1") ? "Lowest quality" : null;
        }

        void OnVariantButton(RowItem it, string b)
        {
            object[] tag = (object[])it.Tag;
            HubRepo repo = (HubRepo)tag[0];
            HubVariant v = (HubVariant)tag[1];
            if (b == "Use")
            {
                string path = tag[2] as string;
                if (path == null) return;
                WithEngine(path, delegate { Take(path); });
                return;
            }
            if (b == "Cancel" && engineFor != null && string.Equals(tag[2] as string, engineFor, StringComparison.OrdinalIgnoreCase)) { StopEngine(); return; }
            if (b == "Cancel" || b == "Pause" || b == "Resume")
            {
                DownloadJob running = ModelDownloads.Find(repo.Id, v);
                if (running != null) { JobButton(running, b); it.ProgressText = running.Status; RefreshRowsFor(it); }
                return;
            }
            if (b != "Download") return;
            string fit = Hub.Fit(Hub.Mem(v), shownRepo == repo ? shownShape : null, KvPerElem);
            if (fit == "toobig" && !Alert.Ask(this, Th, "Download it anyway?\n\nWith " + ModelCatalog.Size(v.TotalBytes) + " it is larger than this PC\u2019s graphics and system memory together, so it will most likely not run.", Text, "Download anyway")) return;
            long had = 0;
            foreach (string t in Downloader.Targets(repo.Id, v))
                foreach (string p in new[] { t, t + ".part" })
                    try { if (File.Exists(p)) had += new FileInfo(p).Length; } catch { }
            if (!CanStore(v, had)) return;
            DownloadJob job = ModelDownloads.Start(repo, v);
            string because;
            if (!Engine.Instance.Installed && !installing) Install(Hardware.RecommendedBackend(out because));
            ApplyJob(it, job);
            RefreshRowsFor(it);
            RefreshLocal(false);
        }

        bool CanStore(HubVariant v, long have)
        {
            try
            {
                Directory.CreateDirectory(ModelLibrary.OwnRoot);
                DriveInfo di = new DriveInfo(Path.GetPathRoot(ModelLibrary.OwnRoot));
                long need = Math.Max(0, v.TotalBytes + (v.Projector != null ? v.Projector.Size : 0) - have);
                long pending = ModelDownloads.PendingBytes();
                if (di.AvailableFreeSpace < need + pending + 512L * 1024 * 1024)
                {
                    Alert.Show(this, Th, "Not enough space on " + di.Name + "\n\nThe model needs " + ModelCatalog.Size(need) + (pending > 0 ? ", the downloads already running " + ModelCatalog.Size(pending) : "") +
                               ", and " + ModelCatalog.Size(di.AvailableFreeSpace) + " are free. You can pick another folder with Change folder.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                long biggest = v.Projector != null ? v.Projector.Size : 0;
                foreach (HubFile f in v.Files) biggest = Math.Max(biggest, f.Size);
                if (biggest >= 4L * 1024 * 1024 * 1024 && string.Equals(di.DriveFormat, "FAT32", StringComparison.OrdinalIgnoreCase))
                {
                    Alert.Show(this, Th, di.Name + " can\u2019t hold this model\n\nThe drive uses FAT32, where a file ends at 4 GB, and this model has one of " + ModelCatalog.Size(biggest) + ". Pick a folder on another drive with Change folder.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }
            catch (Exception ex)
            {
                Alert.Show(this, Th, "Mingent can\u2019t use the model folder\n\n" + ModelLibrary.OwnRoot + "\n" + ex.Message + "\n\nPick another one with Change folder.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        void RefreshRowsFor(RowItem it)
        {
            reco.Invalidate();
            variants.Invalidate();
            local.Invalidate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (installing && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            if (installing && installCt != null) installCt.Cancel();
            typing.Stop();
            if (searchCt != null) searchCt.Cancel();
            pageCt.Cancel();
            if (pagesNew && known.Count > 0) { Dictionary<string, HubPage> all = new Dictionary<string, HubPage>(known); ThreadPool.QueueUserWorkItem(delegate { try { HubPage.Keep(all); } catch (Exception) { } }); }
            base.OnFormClosing(e);
        }
    }

    static class ModelFolder
    {
        public static bool Choose(IWin32Window owner, Theme th, Settings s, out string error)
        {
            error = null;
            string start = null;
            try { if (Directory.Exists(ModelLibrary.OwnRoot)) start = ModelLibrary.OwnRoot; } catch { }
            string picked = FolderPicker.Pick(owner, "Choose where models are saved", "Choose where Mingent saves the models it downloads. Models already downloaded stay where they are and keep working.", start);
            if (string.IsNullOrEmpty(picked)) return false;
            return Set(s, picked, out error);
        }

        public static bool Set(Settings s, string folder, out string error)
        {
            error = ModelLibrary.CheckFolder(folder);
            if (error != null) return false;
            string full = Path.GetFullPath(folder).TrimEnd('\\', '/');
            if (string.Equals(full, ModelLibrary.OwnRoot.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) return false;
            bool isDefault = string.Equals(full, ModelLibrary.DefaultRoot.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            List<string> olds = new List<string>();
            if (!string.IsNullOrEmpty(s.ModelsFolder)) olds.Add(s.ModelsFolder);
            foreach (string o in (s.ModelsOldFolders ?? "").Split('|'))
                if (o.Trim().Length > 0 && !olds.Exists(delegate (string x) { return string.Equals(x, o.Trim(), StringComparison.OrdinalIgnoreCase); })) olds.Add(o.Trim());
            olds.RemoveAll(delegate (string x) { return string.Equals(x.TrimEnd('\\', '/'), full, StringComparison.OrdinalIgnoreCase); });
            if (olds.Count > 5) olds.RemoveRange(5, olds.Count - 5);
            s.ModelsFolder = isDefault ? "" : full;
            s.ModelsOldFolders = string.Join("|", olds.ToArray());
            s.Save();
            ModelLibrary.Apply(s);
            return true;
        }
    }
}
