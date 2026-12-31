using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace MinGent
{
    class ChatInfo
    {
        public string Path = "", Title = "";
        public DateTime When;
    }

    static class ChatSearch
    {
        static readonly object gate = new object();
        static readonly Dictionary<string, KeyValuePair<long, string>> cache = new Dictionary<string, KeyValuePair<long, string>>(StringComparer.OrdinalIgnoreCase);
        const int MaxText = 200000;

        public static string Text(string path)
        {
            long stamp;
            try { FileInfo fi = new FileInfo(path); if (!fi.Exists) return ""; stamp = fi.LastWriteTimeUtc.Ticks ^ (fi.Length << 1); }
            catch { return ""; }
            lock (gate)
            {
                KeyValuePair<long, string> hit;
                if (cache.TryGetValue(path, out hit) && hit.Key == stamp) return hit.Value;
            }
            StringBuilder sb = new StringBuilder();
            try
            {
                object root = Json.TryParse(File.ReadAllText(path, Encoding.UTF8));
                List<object> items = Json.List(root, "items");
                if (items != null)
                    foreach (object it in items)
                    {
                        int k = Json.Int(it, "k");
                        if (k != (int)ChatKind.User && k != (int)ChatKind.Assistant && k != (int)ChatKind.Question) continue;
                        string t = (k == (int)ChatKind.Question ? (Json.Str(it, "l") ?? "") + "\n" : "") + (Json.Str(it, "t") ?? "");
                        if (sb.Length + t.Length > MaxText) { sb.Append(t, 0, Math.Max(0, MaxText - sb.Length)); break; }
                        sb.Append(t).Append('\n');
                    }
            }
            catch { }
            string text = sb.ToString();
            lock (gate)
            {
                if (cache.Count > 3000) cache.Clear();
                cache[path] = new KeyValuePair<long, string>(stamp, text);
            }
            return text;
        }

        public static HashSet<string> Find(List<string> paths, string query, Func<bool> stale)
        {
            HashSet<string> hits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CompareInfo cmp = Program.Regional.CompareInfo;
            foreach (string p in paths)
            {
                if (stale != null && stale()) return null;
                if (cmp.IndexOf(Text(p), query, CompareOptions.IgnoreCase) >= 0) hits.Add(p);
            }
            return hits;
        }
    }

    class Sidebar : Control
    {
        class Row
        {
            public ChatInfo Chat;
            public string Header;
            public bool Title;
            public int Top, H;
        }

        const int ZNew = 1, ZLibrary = 2, ZSettings = 3, ZArchived = 4, ZUpdate = 5, ZScheduled = 6, ZRow = 10, ZMore = 11;

        Theme th = Theme.Light(Color.SteelBlue);
        readonly FlatButton bCollapse = new FlatButton("", "sidebar", false);
        string updateText, updateHint;
        double updatePart = -1;
        readonly CueTextBox search = new CueTextBox();
        readonly ThemedTip tip = new ThemedTip();
        readonly List<ChatInfo> chats = new List<ChatInfo>();
        readonly List<Row> rows = new List<Row>();
        bool running, listHover, archiveView, actionFocus, unseen;
        int archivedCount;
        string activePath, filter = "", hitsFor;
        HashSet<string> contentHits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int searchGen;
        bool searching;
        readonly Timer searchTimer = new Timer();
        int scroll, contentH, hoverRow = -1, hoverZone, pressRow = -1, pressZone, focusRow = -1;

        public event EventHandler NewChatClicked, SettingsClicked, ScheduledClicked, LibraryClicked, CollapseClicked, UpdateClicked;
        public event Action<string> OpenClicked, DeleteClicked, RenameClicked, ArchiveClicked, RestoreClicked;
        public event EventHandler ArchiveViewClicked;
        public string Query { get { return filter.Length >= 2 ? filter : null; } }

        public bool ArchiveView { get { return archiveView; } }

        public Sidebar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Font = UI.Font;
            AccessibleName = "Chats";
            AccessibleRole = AccessibleRole.List;
            search.BorderStyle = BorderStyle.None;
            search.Font = UI.Font;
            search.Multiline = false;
            search.TextChanged += delegate { filter = search.Text.Trim(); scroll = 0; QueueSearch(); Rebuild(); };
            searchTimer.Interval = 250;
            searchTimer.Tick += delegate { searchTimer.Stop(); SearchContents(); };
            search.GotFocus += delegate { search.BackColor = SearchFill; Invalidate(); };
            search.LostFocus += delegate { search.BackColor = SearchFill; Invalidate(); };
            glow = Glows.Hover(this);
            dots = Glows.Hover(this);
            push = Glows.Press(this);
            pill = new Tween(this, 0, Invalidate);
            shown = new Tween(this, 0, Invalidate);
            flip = new Tween(this, 1, Invalidate);
            rise = new Tween(this, 0, Risen);
            land = new Tween(this, 0, Invalidate);
            grip = new Grip(this, delegate { Rectangle l = ListRect; return new Rectangle(Width - UI.S(10), l.Y + UI.S(2), UI.S(10), Math.Max(0, l.Height - UI.S(4))); },
                delegate { return Math.Max(0, contentH - ListRect.Height); }, delegate { return ListRect.Height; }, delegate { return scroll; }, delegate(int y) { scroll = y; ClampScroll(); });
            search.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = e.SuppressKeyPress = true; search.Text = ""; Focus(); }
                else if (e.KeyCode == Keys.Down) { e.Handled = e.SuppressKeyPress = true; Focus(); actionFocus = false; MoveFocus(1); if (FirstRow() < 0 && ShowArchived) { actionFocus = true; Invalidate(); } }
                else if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; int i = FirstChatRow(); if (i >= 0) Open(rows[i].Chat); }
            };
            search.HandleCreated += delegate { Native.SetCueBanner(search, archiveView ? "Search archived chats" : "Search chats"); };
            Controls.AddRange(new Control[] { bCollapse, search });
            bCollapse.Click += delegate { if (CollapseClicked != null) CollapseClicked(this, EventArgs.Empty); };
            tip.SetToolTip(bCollapse, "Hide chats");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { searchTimer.Dispose(); searchGen++; tip.Dispose(); glow.Dispose(); dots.Dispose(); push.Dispose(); pill.Dispose(); shown.Dispose(); flip.Dispose(); rise.Dispose(); land.Dispose(); grip.Dispose(); }
            base.Dispose(disposing);
        }

        readonly Tween pill, shown, flip, rise, land;
        readonly Dictionary<string, int> shift = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> coming = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<Row> leaving = new List<Row>();
        readonly Grip grip;
        readonly Glows glow, dots, push;
        readonly Dictionary<string, Tween> pops = new Dictionary<string, Tween>(StringComparer.OrdinalIgnoreCase);

        static string Key(Row r) { return r.Chat != null ? r.Chat.Path ?? "" : "# " + r.Header; }

        int Shift(Row r)
        {
            int by;
            return flip.Moving && shift.TryGetValue(Key(r), out by) ? (int)Math.Round(by * (1 - flip.Value)) : 0;
        }

        void Rearrange(bool calm, Action change)
        {
            if (!calm || th.HighContrast || !Motion.Allowed(this))
            {
                shift.Clear();
                coming.Clear();
                leaving.Clear();
                flip.To(1, 0, false);
                change();
                return;
            }
            Dictionary<string, int> at = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase), seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            List<Row> old = new List<Row>(rows);
            foreach (Row r in old) { at[Key(r)] = r.Top; seen[Key(r)] = r.Top + Shift(r) - scroll; }
            change();
            int v;
            if (rows.Count == old.Count && rows.TrueForAll(delegate(Row r) { return at.TryGetValue(Key(r), out v) && v == r.Top; })) return;
            shift.Clear();
            coming.Clear();
            leaving.Clear();
            HashSet<string> now = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Row r in rows)
            {
                string k = Key(r);
                now.Add(k);
                if (!seen.TryGetValue(k, out v)) coming.Add(k);
                else if (v != r.Top - scroll) shift[k] = v - r.Top + scroll;
            }
            foreach (Row r in old) if (r.Chat != null && !now.Contains(Key(r))) { r.Top = seen[Key(r)] + scroll; leaving.Add(r); }
            flip.To(0, 0, false);
            flip.To(1, 260);
        }

        void Settle(bool animate)
        {
            if (flip == null) return;
            int at = -1;
            for (int i = 0; i < rows.Count && at < 0; i++) if (rows[i].Chat != null && IsActive(rows[i].Chat)) at = i;
            animate &= !th.HighContrast;
            if (at < 0) { shown.To(0, 140, animate); return; }
            if (shown.Target < 1) { pill.To(rows[at].Top, 0, false); shown.To(1, 160, animate); }
            else pill.To(rows[at].Top, 260, animate);
        }

        protected override void WndProc(ref Message m)
        {
            if (WindowFrame.Through(this, ref m, delegate(Point p) { return NewRect.Contains(p); })) return;
            base.WndProc(ref m);
        }

        public static int FullWidth { get { return UI.S(264); } }

        public void SetTheme(Theme t)
        {
            th = t;
            tip.Th = t;
            BackColor = t.Side;
            bCollapse.SetTheme(t);
            search.BackColor = SearchFill;
            search.ForeColor = t.Fore;
            search.CueColor = t.ChromeDim;
            search.MenuTheme = t;
            Invalidate(true);
        }

        Color SearchFill { get { return th.HighContrast ? th.InputBack : search.Focused ? th.SideSel : th.Side; } }

        public void SetChats(List<ChatInfo> list, string active, bool isRunning)
        {
            SetChats(list, active, isRunning, archivedCount, archiveView);
        }

        void QueueSearch()
        {
            searchTimer.Stop();
            searchGen++;
            if (filter.Length < 2) { searching = false; hitsFor = null; contentHits = new HashSet<string>(StringComparer.OrdinalIgnoreCase); return; }
            searching = hitsFor != filter;
            searchTimer.Start();
        }

        void SearchContents()
        {
            string q = filter;
            if (q.Length < 2) return;
            int gen = ++searchGen;
            List<string> paths = new List<string>();
            foreach (ChatInfo c in chats) if (!string.IsNullOrEmpty(c.Path)) paths.Add(c.Path);
            searching = hitsFor != q;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                HashSet<string> hits;
                try { hits = ChatSearch.Find(paths, q, delegate { return gen != searchGen; }); }
                catch { hits = new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
                if (hits == null) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (gen != searchGen || IsDisposed || q != filter) return;
                        contentHits = hits;
                        hitsFor = q;
                        searching = false;
                        Rebuild();
                    }));
                }
                catch { }
            });
        }

        public bool Searching { get { return searching; } }

        public void SetChats(List<ChatInfo> list, string active, bool isRunning, int archived, bool showingArchived)
        {
            bool calm = list != null && chats.Count > 0 && Math.Abs(list.Count - chats.Count) <= 1 && filter.Length == 0 && archiveView == showingArchived;
            chats.Clear();
            if (list != null) chats.AddRange(list);
            activePath = active;
            bool modeChanged = archiveView != showingArchived;
            archivedCount = archived;
            archiveView = showingArchived;
            if (modeChanged)
            {
                scroll = 0;
                focusRow = -1;
                if (search.Text.Length > 0) search.Text = "";
                if (search.IsHandleCreated) Native.SetCueBanner(search, archiveView ? "Search archived chats" : "Search chats");
            }
            SetRunning(isRunning);
            if (filter.Length >= 2 && !searchTimer.Enabled) { searchTimer.Stop(); searchTimer.Start(); }
            Rearrange(calm, Rebuild);
        }

        public void SetActive(string active, bool isRunning)
        {
            activePath = active;
            SetRunning(isRunning);
            Settle(true);
            Invalidate();
        }

        void SetRunning(bool on)
        {
            running = on;
        }

        readonly HashSet<string> working = new HashSet<string>(StringComparer.OrdinalIgnoreCase), waiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase), finished = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public void SetWork(ICollection<string> busy, ICollection<string> asks) { SetWork(busy, asks, null); }

        public void SetWork(ICollection<string> busy, ICollection<string> asks, ICollection<string> done)
        {
            working.Clear();
            waiting.Clear();
            finished.Clear();
            if (done != null) foreach (string p in done) if (!string.IsNullOrEmpty(p)) finished.Add(p);
            if (busy != null) foreach (string p in busy) if (!string.IsNullOrEmpty(p)) working.Add(p);
            if (asks != null) foreach (string p in asks) if (!string.IsNullOrEmpty(p)) waiting.Add(p);
            SetRunning(running);
            Pop();
            Invalidate();
        }

        void Pop()
        {
            foreach (string gone in new List<string>(pops.Keys))
                if (!working.Contains(gone) && !waiting.Contains(gone) && !finished.Contains(gone)) { pops[gone].Dispose(); pops.Remove(gone); }
            foreach (HashSet<string> set in new[] { working, waiting, finished })
                foreach (string p in set)
                {
                    if (pops.ContainsKey(p)) continue;
                    Tween t = new Tween(this, 0, Invalidate);
                    pops[p] = t;
                    t.To(1, 240);
                }
        }

        float Grown(ChatInfo c) { Tween t; return c.Path != null && pops.TryGetValue(c.Path, out t) ? t.Value : 1; }

        bool Working(ChatInfo c) { return (IsActive(c) && running) || (c.Path != null && working.Contains(c.Path)); }
        bool Waiting(ChatInfo c) { return c.Path != null && waiting.Contains(c.Path); }
        bool Finished(ChatInfo c) { return c.Path != null && finished.Contains(c.Path) && !IsActive(c); }

        Color Mark(ChatInfo c)
        {
            if (Waiting(c)) return th.Dark ? Color.FromArgb(0xF5, 0xA5, 0x24) : Color.FromArgb(0xD9, 0x7A, 0x06);
            if (Working(c)) return th.Mark;
            return Done;
        }

        Color Done { get { return th.Dark ? Color.FromArgb(0x4C, 0x9A, 0xFF) : Color.FromArgb(0x1F, 0x6F, 0xEB); } }

        public Color Sign { get { return waiting.Count > 0 ? th.Dark ? Color.FromArgb(0xF5, 0xA5, 0x24) : Color.FromArgb(0xD9, 0x7A, 0x06) : finished.Count > 0 ? Done : Color.Empty; } }

        public void FocusSearch() { search.Focus(); }

        public string UpdateText { get { return updateText; } }
        public event Action<string> UpdateSeen;

        public void SetUpdate(string text, string hint) { SetUpdate(text, hint, -1); }

        public void SetUpdate(string text, string hint, double part)
        {
            if (text == updateText && hint == updateHint) return;
            if (text != null && text == updateText && (hint == null) == (updateHint == null))
            {
                updateHint = hint;
                updatePart = part;
                Invalidate(UpdateRect);
                return;
            }
            if (text == null) { unseen = false; rise.To(0, 220, true, Curve.Ease); if (!rise.Moving) Clear(); return; }
            bool first = updateText == null;
            Action change = delegate
            {
                updateText = text;
                updateHint = hint;
                updatePart = part;
                if (hoverZone == ZUpdate) hoverZone = 0;
                Invalidate();
                if (!first && !unseen && UpdateSeen != null) UpdateSeen(text);
            };
            if (!first) { if (!unseen) rise.To(1, 220); Soft.Fade(this, UpdateRect, 160, change); return; }
            change();
            unseen = true;
        }

        void Clear()
        {
            updateText = updateHint = null;
            if (hoverZone == ZUpdate) hoverZone = 0;
            land.To(0, 0, false);
        }

        void Risen()
        {
            if (rise.Target == 0 && rise.Value == 0 && updateText != null) Clear();
            ClampScroll();
            Invalidate();
        }

        void Appear()
        {
            if (!unseen || IsDisposed) return;
            unseen = false;
            rise.To(1, 460, true, Curve.Out);
            land.To(1, 1100, true, Curve.Flat);
            if (UpdateSeen != null) UpdateSeen(updateText);
        }

        int M { get { return UI.S(10); } }
        Rectangle NewRect { get { return new Rectangle(M, UI.S(8), Width - M * 2 - UI.S(38), UI.S(36)); } }
        Rectangle SearchRect { get { return new Rectangle(M, NewRect.Bottom + UI.S(4), Width - M * 2, UI.S(36)); } }
        int ListTop { get { return SearchRect.Bottom + UI.S(10); } }
        Rectangle SettingsRect { get { return new Rectangle(M, Height - UI.S(12) - UI.S(36), Width - M * 2, UI.S(36)); } }
        Rectangle LibraryRect { get { Rectangle s = SettingsRect; return new Rectangle(M, s.Top - UI.S(36), s.Width, UI.S(36)); } }
        int planned;
        public void SetScheduled(int count) { if (count == planned) return; planned = count; PerformLayout(); Invalidate(); }
        Rectangle ScheduledRect { get { Rectangle l = LibraryRect; return planned > 0 ? new Rectangle(M, l.Top - UI.S(36), l.Width, UI.S(36)) : Rectangle.Empty; } }
        bool ShowArchived { get { return archivedCount > 0 || archiveView; } }
        Rectangle ArchivedRect { get { Rectangle l = planned > 0 ? ScheduledRect : LibraryRect; return ShowArchived ? new Rectangle(M, l.Top - UI.S(36), l.Width, UI.S(36)) : Rectangle.Empty; } }
        int FootTop { get { return ShowArchived ? ArchivedRect.Top : planned > 0 ? ScheduledRect.Top : LibraryRect.Top; } }
        Rectangle UpdateRect { get { if (updateText == null) return Rectangle.Empty; int top = FootTop; int h = (int)Math.Round(UI.S(36) * rise.Value); return new Rectangle(M, top - h, Width - M * 2, h); } }
        int ListBottom { get { return (updateText != null ? UpdateRect.Top : FootTop) - UI.S(10); } }
        Rectangle ListRect { get { return new Rectangle(0, ListTop, Width, Math.Max(0, ListBottom - ListTop)); } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int b = UI.S(34), h = search.PreferredHeight;
            Rectangle nr = NewRect, sr = SearchRect;
            bCollapse.SetBounds(Width - UI.S(8) - b, nr.Y + (nr.Height - b) / 2, b, b);
            search.SetBounds(sr.X + UI.S(38) - 1, sr.Y + (sr.Height - h) / 2, Math.Max(UI.S(20), sr.Width - UI.S(46)), h);
            Rebuild();
        }

        static string GroupOf(DateTime when)
        {
            DateTime today = DateTime.Now.Date;
            DateTime d = when.Date;
            if (d >= today) return "Today";
            if (d >= today.AddDays(-1)) return "Yesterday";
            if (d >= today.AddDays(-7)) return "Previous 7 days";
            if (d >= today.AddDays(-30)) return "Previous 30 days";
            return "Older";
        }

        void Rebuild()
        {
            string focused = RowPath(focusRow);
            rows.Clear();
            int y = 0;
            string last = null;
            if (archiveView)
            {
                Row top = new Row();
                top.Header = "Archived chats";
                top.Title = true;
                top.Top = 0;
                top.H = UI.S(28);
                rows.Add(top);
                y = top.H + UI.S(4);
                last = "";
            }
            foreach (ChatInfo c in chats)
            {
                if (filter.Length > 0 && Program.Regional.CompareInfo.IndexOf(c.Title ?? "", filter, CompareOptions.IgnoreCase) < 0 && !(hitsFor == filter && contentHits.Contains(c.Path))) continue;
                string g = GroupOf(c.When);
                if (g != last)
                {
                    Row h = new Row();
                    h.Header = g;
                    h.Top = y + (string.IsNullOrEmpty(last) ? 0 : UI.S(14));
                    h.H = UI.S(33);
                    rows.Add(h);
                    y = h.Top + h.H;
                    last = g;
                }
                Row r = new Row();
                r.Chat = c;
                r.Top = y;
                r.H = UI.S(36);
                rows.Add(r);
                y += r.H;
            }
            contentH = y + UI.S(8);
            ClampScroll();
            if (focused != null)
            {
                focusRow = -1;
                for (int i = 0; i < rows.Count; i++)
                    if (rows[i].Chat != null && string.Equals(rows[i].Chat.Path, focused, StringComparison.OrdinalIgnoreCase)) { focusRow = i; break; }
            }
            if (focusRow >= rows.Count) focusRow = -1;
            hoverRow = -1;
            Settle(true);
            Invalidate();
        }

        void ClampScroll()
        {
            int max = Math.Max(0, contentH - ListRect.Height);
            scroll = Math.Max(0, Math.Min(scroll, max));
        }

        int FirstChatRow()
        {
            for (int i = 0; i < rows.Count; i++) if (rows[i].Chat != null) return i;
            return -1;
        }

        static bool Pickable(Row r) { return r.Chat != null; }

        int FirstRow()
        {
            for (int i = 0; i < rows.Count; i++) if (Pickable(rows[i])) return i;
            return -1;
        }

        Rectangle RowRect(int i)
        {
            Row r = rows[i];
            int top = r.Top + Shift(r);
            return new Rectangle(M, ListTop + top - scroll, Width - 2 * M, r.H);
        }

        Rectangle MoreRect(int i)
        {
            Rectangle r = RowRect(i);
            int s = UI.S(28);
            return new Rectangle(r.Right - s - UI.S(4), r.Y + (r.Height - s) / 2, s, s);
        }

        bool IsActive(ChatInfo c) { return activePath != null && string.Equals(c.Path, activePath, StringComparison.OrdinalIgnoreCase); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(th.Side);
            PaintAction(g, NewRect, "newchat", "New chat", "Ctrl+Shift+N", hoverZone == ZNew);
            Rectangle sr = SearchRect;
            Color sf = SearchFill;
            if (th.HighContrast) Glyphs.DrawRound(g, search.Focused ? SystemColors.Highlight : th.Border, new Rectangle(sr.X, sr.Y, sr.Width - 1, sr.Height - 1), UI.S(9));
            else if (search.Focused) Relief.Fill(g, sr, Relief.Round, sf, sf, th.Dark ? Color.Empty : th.Edge, th.Shine);
            Glyphs.Draw("search", g, new Rectangle(sr.X + UI.S(9), sr.Y, UI.S(18), sr.Height), th.ChromeFore);
            PaintList(g);
            if (ShowArchived) PaintAction(g, ArchivedRect, archiveView ? "back" : "archive", archiveView ? "Back to chats" : "Archived chats", archiveView ? null : archivedCount.ToString(CultureInfo.CurrentCulture), hoverZone == ZArchived || actionFocus && Focused);
            if (updateText != null && rise.Value > 0) PaintUpdate(g, UpdateRect, hoverZone == ZUpdate);
            if (planned > 0) PaintAction(g, ScheduledRect, "history", "Scheduled", planned.ToString(CultureInfo.CurrentCulture), hoverZone == ZScheduled);
            PaintAction(g, LibraryRect, "library", "Models", null, hoverZone == ZLibrary);
            PaintAction(g, SettingsRect, "gear", "Settings", null, hoverZone == ZSettings);
            if (unseen && IsHandleCreated) try { BeginInvoke(new Action(Appear)); } catch { }
        }

        void PaintUpdate(Graphics g, Rectangle r, bool hot)
        {
            Color accent = th.HighContrast ? th.Fore : th.Accent;
            System.Drawing.Drawing2D.GraphicsState st = g.Save();
            g.SetClip(r, System.Drawing.Drawing2D.CombineMode.Intersect);
            r.Height = UI.S(36);
            double fresh = 1 - Curve.Ease(land.Value), drop = Curve.Out(Math.Max(0, Math.Min(1, (land.Value - 0.22) / 0.4)));
            Color fill = Theme.Blend(th.Side, accent, (hot ? th.Dark ? 0.24 : 0.16 : th.Dark ? 0.16 : 0.1) + (th.HighContrast ? 0 : 0.26 * fresh));
            Glyphs.FillRound(g, fill, r, UI.S(8));
            if (updatePart > 0 && !th.HighContrast)
            {
                System.Drawing.Drawing2D.GraphicsState all = g.Save();
                g.SetClip(new Rectangle(r.X, r.Y, (int)Math.Round(r.Width * Math.Min(1, updatePart)), r.Height), System.Drawing.Drawing2D.CombineMode.Intersect);
                Glyphs.FillRound(g, Theme.Blend(fill, accent, th.Dark ? 0.2 : 0.16), r, UI.S(8));
                g.Restore(all);
            }
            Glyphs.Draw("arrowdown", g, new Rectangle(r.X + UI.S(8), r.Y - (int)Math.Round(UI.S(14) * (1 - drop)), UI.S(18), r.Height), Theme.Blend(fill, accent, drop));
            int tx = r.X + UI.S(34);
            int hw = string.IsNullOrEmpty(updateHint) ? 0 : TextRenderer.MeasureText(g, updateHint, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            TextRenderer.DrawText(g, updateText, Font, new Rectangle(tx, r.Y, Math.Max(0, r.Right - tx - UI.S(12) - hw), r.Height), th.Fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping);
            if (hw > 0)
                TextRenderer.DrawText(g, updateHint, Font, new Rectangle(tx, r.Y, r.Right - tx - UI.S(10), r.Height), th.ChromeDim,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping);
            g.Restore(st);
        }

        string GlowKey(int row, int zone) { return row >= 0 && row < rows.Count && rows[row].Chat != null ? rows[row].Chat.Path : zone == 0 ? null : Zones[zone]; }

        static readonly string[] Zones = { null, "newchat", "library", "gear", "archive", "update", "history" };

        void PaintAction(Graphics g, Rectangle r, string glyph, string text, string hint, bool hot)
        {
            string key = glyph == "back" ? "archive" : glyph;
            Glyphs.Hover(g, th, th.SideHover, r, Relief.Round, glow[key], push[key]);
            Glyphs.Draw(glyph, g, new Rectangle(r.X + UI.S(9), r.Y, UI.S(18), r.Height), th.ChromeFore);
            int tx = r.X + UI.S(38);
            TextRenderer.DrawText(g, text, Font, new Rectangle(tx, r.Y, r.Right - tx - UI.S(8), r.Height), th.Fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            double near = key != "newchat" ? 1 : Math.Max(0, Math.Min(1, (double)glow[key]));
            if (hint != null && (th.HighContrast ? hot || key != "newchat" : near > 0.03))
                TextRenderer.DrawText(g, hint, Font, new Rectangle(tx, r.Y, r.Right - tx - UI.S(10), r.Height), th.HighContrast ? th.ChromeDim : key != "newchat" ? th.ChromeDim : Theme.Blend(Theme.Blend(th.Side, th.SideHover, near), th.ChromeDim, near),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        static string Whole(string title)
        {
            string t = title.TrimEnd();
            if (t.EndsWith("...", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 3);
            else if (t.EndsWith("\u2026", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 1);
            return t.TrimEnd().Length > 0 ? t.TrimEnd() : title;
        }

        void TitleText(Graphics g, string title, Rectangle box, Color fg)
        {
            TextFormatFlags f = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;
            if (th.HighContrast)
            {
                TextRenderer.DrawText(g, title, Font, box, fg, f | TextFormatFlags.EndEllipsis);
                return;
            }
            bool fits = TextRenderer.MeasureText(g, title, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width <= box.Width;
            int fw = fits ? 0 : Math.Min(UI.S(28), box.Width / 2);
            Rectangle end = new Rectangle(box.Right - fw, box.Y, fw, box.Height), line = new Rectangle(box.X, box.Y, fits ? box.Width : box.Width + UI.S(400), box.Height);
            System.Drawing.Drawing2D.GraphicsState st = g.Save();
            g.SetClip(new Rectangle(box.X - UI.S(4), box.Y, box.Width - fw + UI.S(4), box.Height), System.Drawing.Drawing2D.CombineMode.Intersect);
            TextRenderer.DrawText(g, title, Font, line, fg, f);
            g.Restore(st);
            if (fits) return;
            using (Bitmap b = Stage.Trail(end.Width, end.Height, fg, delegate(Graphics q) { TextRenderer.DrawText(q, title, Font, new Rectangle(line.X - end.X, 0, line.Width, line.Height), Color.White, f); }))
                g.DrawImageUnscaled(b, end.X, end.Y);
        }

        void PaintList(Graphics g)
        {
            Rectangle lr = ListRect;
            if (lr.Height <= 0) return;
            System.Drawing.Drawing2D.GraphicsState st = g.Save();
            g.SetClip(lr);
            if (!rows.Exists(delegate (Row x) { return x.Chat != null; }))
            {
                string msg = filter.Length > 0 ? (searching ? "Searching your chats..." : "No chats match \u201C" + filter + "\u201D.") : archiveView ? "No archived chats." : "Your chats will show up here.";
                int below = rows.Count > 0 ? RowRect(rows.Count - 1).Bottom - lr.Y + UI.S(4) : 0;
                Fonts.Draw(g, msg, Font, new Rectangle(UI.S(18), lr.Y + below + UI.S(4), Width - UI.S(36), UI.S(60)), th.ChromeDim, Fonts.Set | TextFormatFlags.PreserveGraphicsClipping);
            }
            if (shown.Value > 0.01f)
            {
                Rectangle at = new Rectangle(M, ListTop + (int)Math.Round(pill.Value) - scroll, Width - 2 * M, UI.S(36));
                Color fill = Theme.Blend(th.Side, th.SideSel, shown.Value);
                if (at.Bottom > lr.Top && at.Top < lr.Bottom) Relief.Fill(g, at, Relief.Round, fill, fill, th.Dark || th.HighContrast ? Color.Empty : Theme.Blend(th.Side, th.Edge, shown.Value), shown.Value > 0.5f ? th.Shine : Color.Empty);
            }
            if (flip.Moving && flip.Value < 0.6f)
                foreach (Row r in leaving)
                {
                    Rectangle box = new Rectangle(M + UI.S(10), ListTop + r.Top - scroll, Width - 2 * M - UI.S(20), r.H);
                    if (box.Bottom > lr.Top && box.Top < lr.Bottom) TitleText(g, r.Chat.Title.Length > 0 ? Whole(r.Chat.Title) : "Untitled chat", box, Theme.Blend(th.Fore, th.Side, flip.Value / 0.6f));
                }
            using (Font small = new Font(UI.Font.FontFamily, UI.Font.Size * 0.86f))
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    Rectangle r = RowRect(i);
                    if (r.Bottom < lr.Top || r.Top > lr.Bottom) continue;
                    Row row = rows[i];
                    if (row.Header != null)
                    {
                        if (row.Title)
                        {
                            using (Font bold = new Font(UI.Font.FontFamily, UI.Font.Size, FontStyle.Bold))
                                TextRenderer.DrawText(g, row.Header, bold, new Rectangle(r.X + UI.S(9), r.Y, r.Width - UI.S(18), r.Height), th.Fore,
                                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping);
                            continue;
                        }
                        TextRenderer.DrawText(g, row.Header, small, new Rectangle(r.X + UI.S(10), r.Y, r.Width - UI.S(20), r.Height - UI.S(6)), th.ChromeDim,
                            TextFormatFlags.Bottom | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping);
                        continue;
                    }
                    bool active = IsActive(row.Chat);
                    bool chosen = menuFor != null && menuFor == row.Chat.Path, hot = menuFor != null ? chosen : i == hoverRow;
                    float heat = active ? 0 : chosen ? 1 : glow[row.Chat.Path];
                    Glyphs.Hover(g, th, th.SideHover, r, Relief.Round, heat, active ? 0 : push[row.Chat.Path]);
                    if (i == focusRow && Focused && ShowFocusCues) Glyphs.Ring(g, active && th.HighContrast ? SystemColors.HighlightText : th.Accent, r, UI.S(9), Glyphs.FocusWidth);
                    Color fg = th.HighContrast ? (active ? SystemColors.HighlightText : th.Fore) : active || hot ? th.ChromeFore : th.Fore;
                    int right = r.Right - UI.S(10);
                    Rectangle mr = MoreRect(i);
                    if (hot) right = mr.Left - UI.S(2);
                    else if (Working(row.Chat) || Waiting(row.Chat) || Finished(row.Chat)) right = r.Right - UI.S(32);
                    string title = row.Chat.Title.Length > 0 ? Whole(row.Chat.Title) : "Untitled chat";
                    Rectangle tbox = new Rectangle(r.X + UI.S(10), r.Y, Math.Max(10, right - r.X - UI.S(10)), r.Height);
                    if (flip.Moving && coming.Contains(Key(row))) fg = Theme.Blend(th.Side, fg, flip.Value);
                    TitleText(g, title, tbox, fg);
                    if (hot)
                    {
                        bool moreHot = chosen || hoverZone == ZMore;
                        if (moreHot && th.HighContrast) Glyphs.DrawRound(g, active ? SystemColors.HighlightText : SystemColors.Highlight, new Rectangle(mr.X, mr.Y, mr.Width - 1, mr.Height - 1), UI.S(6));
                        else if (!th.HighContrast) Glyphs.Hover(g, th, Theme.Blend(active ? th.SideSel : th.SideHover, th.ChromeFore, 0.1), mr, UI.S(6), chosen ? 1 : dots[row.Chat.Path], push[row.Chat.Path + "|"]);
                        Glyphs.Draw("more", g, mr, th.HighContrast && active ? SystemColors.HighlightText : th.ChromeFore);
                    }
                    else if (Working(row.Chat) || Waiting(row.Chat) || Finished(row.Chat))
                    {
                        int d = Math.Max(1, (int)Math.Round(UI.S(8) * Grown(row.Chat)));
                        Glyphs.Dot(g, new Rectangle(mr.X + (mr.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d), th.HighContrast ? (active ? SystemColors.HighlightText : SystemColors.Highlight) : Mark(row.Chat), d);
                    }
                }
            }
            if (!th.HighContrast) Glyphs.Soften(g, lr, th.Side, scroll, Math.Max(0, contentH - lr.Height) - scroll);
            g.Restore(st);
            grip.Paint(g, th, listHover);
        }

        void HitTest(Point p, out int row, out int zone)
        {
            row = -1;
            zone = 0;
            if (NewRect.Contains(p)) { zone = ZNew; return; }
            if (LibraryRect.Contains(p)) { zone = ZLibrary; return; }
            if (planned > 0 && ScheduledRect.Contains(p)) { zone = ZScheduled; return; }
            if (updateText != null && UpdateRect.Contains(p)) { zone = ZUpdate; return; }
            if (ShowArchived && ArchivedRect.Contains(p)) { zone = ZArchived; return; }
            if (SettingsRect.Contains(p)) { zone = ZSettings; return; }
            if (!ListRect.Contains(p)) return;
            for (int i = 0; i < rows.Count; i++)
            {
                if (!Pickable(rows[i])) continue;
                Rectangle r = RowRect(i);
                if (!r.Contains(p)) continue;
                row = i;
                zone = MoreRect(i).Contains(p) ? ZMore : ZRow;
                return;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int row = -1, zone = 0;
            if (!grip.Move(e)) HitTest(e.Location, out row, out zone);
            bool lh = grip.Held || ListRect.Contains(e.Location);
            if (row != hoverRow || zone != hoverZone || lh != listHover)
            {
                hoverRow = row;
                hoverZone = zone;
                listHover = lh;
                Cursor = zone != 0 ? Cursors.Hand : Cursors.Default;
                glow.To(GlowKey(row, zone));
                dots.To(zone == ZMore ? GlowKey(row, zone) : null);
                Invalidate();
                RowTip(row, zone);
            }
        }

        string rowTip;

        void RowTip(int row, int zone)
        {
            string want = null;
            if (row >= 0 && row < rows.Count && rows[row].Chat != null && zone != ZMore)
            {
                string title = rows[row].Chat.Title.Length > 0 ? rows[row].Chat.Title : "Untitled chat";
                int room = MoreRect(row).Left - UI.S(2) - (RowRect(row).X + UI.S(10));
                if (TextRenderer.MeasureText(title, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width > room) want = title;
            }
            if (want == rowTip) return;
            rowTip = want;
            tip.Hide(this);
            tip.SetToolTip(this, want);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            grip.Leave();
            if (hoverRow >= 0 || hoverZone != 0 || listHover) { hoverRow = -1; hoverZone = 0; listHover = false; glow.To(null); dots.To(null); push.To(null); Invalidate(); }
            RowTip(-1, 0);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            pressRow = -1;
            pressZone = 0;
            pressPath = null;
            if (grip.Down(e)) return;
            HitTest(e.Location, out pressRow, out pressZone);
            pressPath = RowPath(pressRow);
            if (e.Button == MouseButtons.Left) push.To(pressZone == ZMore ? pressPath + "|" : GlowKey(pressRow, pressZone));
            if (pressRow >= 0) { focusRow = pressRow; actionFocus = false; Focus(); }
        }

        string pressPath;

        string RowPath(int row)
        {
            return row >= 0 && row < rows.Count && rows[row].Chat != null ? rows[row].Chat.Path : null;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            push.To(null);
            if (grip.Up()) return;
            int row, zone;
            HitTest(e.Location, out row, out zone);
            int pr = pressRow, pz = pressZone;
            pressRow = -1;
            pressZone = 0;
            if (row != pr || zone != pz) return;
            if (!string.Equals(RowPath(row), pressPath, StringComparison.OrdinalIgnoreCase)) return;
            if (e.Button == MouseButtons.Right)
            {
                if (row >= 0) ShowRowMenu(row, e.Location);
                return;
            }
            if (e.Button == MouseButtons.Left) Press(zone, row);
        }

        void Press(int zone, int row)
        {
            switch (zone)
            {
                case ZNew: if (NewChatClicked != null) NewChatClicked(this, EventArgs.Empty); break;
                case ZLibrary: if (LibraryClicked != null) LibraryClicked(this, EventArgs.Empty); break;
                case ZScheduled: if (ScheduledClicked != null) ScheduledClicked(this, EventArgs.Empty); break;
                case ZArchived: if (ArchiveViewClicked != null) ArchiveViewClicked(this, EventArgs.Empty); break;
                case ZSettings: if (SettingsClicked != null) SettingsClicked(this, EventArgs.Empty); break;
                case ZUpdate: if (UpdateClicked != null) UpdateClicked(this, EventArgs.Empty); break;
                case ZRow: Open(rows[row].Chat); break;
                case ZMore: { Rectangle m = MoreRect(row); ShowRowMenu(row, new Point(m.Left, m.Bottom + UI.S(2))); } break;
            }
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new PartsAccessible(this, AccParts); }

        List<AccPart> AccParts()
        {
            List<AccPart> l = new List<AccPart>();
            foreach (int z in new int[] { ZNew, ZLibrary, ZUpdate, ZArchived, ZScheduled, ZSettings })
            {
                int zone = z;
                Rectangle r = z == ZNew ? NewRect : z == ZLibrary ? LibraryRect : z == ZUpdate ? UpdateRect : z == ZArchived ? ArchivedRect : z == ZScheduled ? ScheduledRect : SettingsRect;
                if (r.IsEmpty || z == ZUpdate && updateText == null || z == ZArchived && !ShowArchived) continue;
                l.Add(new AccPart(r, z == ZNew ? "New chat" : z == ZLibrary ? "Models" : z == ZUpdate ? updateText : z == ZArchived ? (archiveView ? "Back to chats" : "Archived chats") : z == ZScheduled ? "Scheduled" : "Settings", AccessibleRole.PushButton, delegate { Press(zone, -1); }));
            }
            Rectangle lr = ListRect;
            for (int i = 0; i < rows.Count; i++)
            {
                if (!Pickable(rows[i]) || rows[i].Chat == null) continue;
                Rectangle r = RowRect(i);
                if (r.Bottom <= lr.Top || r.Top >= lr.Bottom) continue;
                int row = i;
                ChatInfo c = rows[i].Chat;
                AccPart p = new AccPart(Rectangle.Intersect(r, lr), c.Title + (Waiting(c) ? ", waiting for you" : Working(c) ? ", working" : Finished(c) ? ", finished" : ""), AccessibleRole.PushButton, delegate { if (row < rows.Count && rows[row].Chat == c) Press(ZRow, row); });
                p.State = AccessibleStates.Selectable | (IsActive(c) ? AccessibleStates.Selected : 0);
                l.Add(p);
            }
            return l;
        }

        void Open(ChatInfo c) { if (c != null && OpenClicked != null) OpenClicked(c.Path); }

        void Delete(ChatInfo c) { if (c != null && DeleteClicked != null) DeleteClicked(c.Path); }

        void ShowRowMenu(int row, Point p)
        {
            ChatInfo c = rows[row].Chat;
            if (c == null) return;
            ContextMenuStrip m = Menus.Create(th);
            menuFor = c.Path;
            if (archiveView)
            {
                m.Items.Add(Menus.Item("Open", false, delegate { Open(c); }));
                m.Items.Add(Menus.Item("Move back to chats", false, delegate { if (RestoreClicked != null) RestoreClicked(c.Path); }));
                m.Items.Add(Menus.Item("Delete chat", false, delegate { Delete(c); }));
            }
            else
            {
                m.Items.Add(Menus.Item("Open", false, delegate { Open(c); }));
                m.Items.Add(Menus.Item("Rename chat...", false, delegate { if (RenameClicked != null) RenameClicked(c.Path); }));
                m.Items.Add(Menus.Item("Archive chat", false, delegate { if (ArchiveClicked != null) ArchiveClicked(c.Path); }));
                m.Items.Add(Menus.Item("Delete chat", false, delegate { Delete(c); }));
            }
            m.Closed += delegate
            {
                if (menuFor == c.Path) menuFor = null;
                Invalidate();
                Menus.Drop(this, m);
            };
            m.Show(this, p);
            Invalidate();
        }

        string menuFor;

        readonly WheelAcc wheel = new WheelAcc();

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            scroll -= wheel.Take(e.Delta, UI.S(34) * 3);
            ClampScroll();
            int row, zone;
            HitTest(PointToClient(Cursor.Position), out row, out zone);
            hoverRow = row;
            hoverZone = zone;
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.Home: case Keys.End: case Keys.Enter: case Keys.Delete: case Keys.F2: case Keys.Apps: return true;
            }
            return base.IsInputKey(keyData);
        }

        void MoveFocus(int dir)
        {
            if (rows.Count == 0) return;
            int i = focusRow;
            if (i < 0) i = dir > 0 ? -1 : rows.Count;
            do { i += dir; } while (i >= 0 && i < rows.Count && !Pickable(rows[i]));
            if (i < 0 || i >= rows.Count) return;
            focusRow = i;
            Rectangle r = RowRect(i);
            Rectangle lr = ListRect;
            if (r.Top < lr.Top) scroll -= lr.Top - r.Top;
            else if (r.Bottom > lr.Bottom) scroll += r.Bottom - lr.Bottom;
            ClampScroll();
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            ChatInfo c = !actionFocus && focusRow >= 0 && focusRow < rows.Count ? rows[focusRow].Chat : null;
            switch (e.KeyCode)
            {
                case Keys.Down:
                    if (!actionFocus)
                    {
                        int was = focusRow;
                        MoveFocus(1);
                        if (focusRow == was && ShowArchived) { actionFocus = true; Invalidate(); }
                    }
                    e.Handled = true; break;
                case Keys.Up:
                    if (actionFocus)
                    {
                        actionFocus = false;
                        focusRow = rows.Count;
                        MoveFocus(-1);
                        if (FirstRow() < 0) search.Focus();
                        Invalidate();
                        e.Handled = true; break;
                    }
                    if (focusRow == FirstRow()) { search.Focus(); e.Handled = true; break; }
                    MoveFocus(-1); e.Handled = true; break;
                case Keys.Home: actionFocus = false; focusRow = -1; MoveFocus(1); e.Handled = true; break;
                case Keys.End: actionFocus = false; focusRow = rows.Count; MoveFocus(-1); e.Handled = true; break;
                case Keys.Enter:
                    if (actionFocus) { if (ArchiveViewClicked != null) ArchiveViewClicked(this, EventArgs.Empty); }
                    else Open(c);
                    e.Handled = true; break;
                case Keys.Delete: Delete(c); e.Handled = true; break;
                case Keys.F2: if (c != null && !archiveView && RenameClicked != null) RenameClicked(c.Path); e.Handled = true; break;
                case Keys.Apps: if (focusRow >= 0 && c != null) { Rectangle r = RowRect(focusRow); ShowRowMenu(focusRow, new Point(r.X + UI.S(20), r.Bottom)); } e.Handled = true; break;
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            if (focusRow < 0) { for (int i = 0; i < rows.Count; i++) if (rows[i].Chat != null && IsActive(rows[i].Chat)) focusRow = i; }
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    class TextPrompt : ThemedForm
    {
        readonly InputBox input;
        readonly TextBox box;

        TextPrompt(Theme t, string title, string label, string value) : base(t, title, 440, 164)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            input = MakeField(value, false, false);
            box = input.Box;
            box.AccessibleName = label;
            Lay(input, "Save", null);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            box.Focus();
            box.SelectAll();
        }

        public static string Ask(IWin32Window owner, Theme t, string title, string label, string value)
        {
            using (TextPrompt p = new TextPrompt(t, title, label, value))
            {
                if (p.ShowDialog(owner) != DialogResult.OK) return null;
                return p.box.Text.Trim();
            }
        }
    }
}
