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
                        if (k != (int)ChatKind.User && k != (int)ChatKind.Assistant) continue;
                        string t = Json.Str(it, "t") ?? "";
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

        const int ZNew = 1, ZLibrary = 2, ZSettings = 3, ZArchived = 4, ZUpdate = 5, ZRow = 10, ZMore = 11;

        Theme th = Theme.Light(Color.SteelBlue);
        readonly FlatButton bCollapse = new FlatButton("", "sidebar", false);
        readonly FlatButton bRailNew = new FlatButton("", "newchat", false);
        readonly FlatButton bRailSearch = new FlatButton("", "search", false);
        readonly FlatButton bRailLibrary = new FlatButton("", "library", false);
        readonly FlatButton bRailSettings = new FlatButton("", "gear", false);
        readonly FlatButton bRailUpdate = new FlatButton("", "arrowdown", false);
        string updateText, updateHint;
        readonly CueTextBox search = new CueTextBox();
        readonly ThemedTip tip = new ThemedTip();
        readonly Timer spinTimer = new Timer();
        readonly List<ChatInfo> chats = new List<ChatInfo>();
        readonly List<Row> rows = new List<Row>();
        bool collapsed, running, listHover, archiveView, actionFocus;
        int archivedCount;
        string activePath, filter = "", hitsFor;
        HashSet<string> contentHits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int searchGen;
        bool searching;
        readonly Timer searchTimer = new Timer();
        int scroll, contentH, hoverRow = -1, hoverZone, pressRow = -1, pressZone, phase, focusRow = -1;

        public event EventHandler NewChatClicked, SettingsClicked, LibraryClicked, CollapseClicked, UpdateClicked;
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
            search.GotFocus += delegate { Invalidate(); };
            search.LostFocus += delegate { Invalidate(); };
            search.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = e.SuppressKeyPress = true; search.Text = ""; Focus(); }
                else if (e.KeyCode == Keys.Down) { e.Handled = e.SuppressKeyPress = true; Focus(); actionFocus = false; MoveFocus(1); if (FirstRow() < 0 && ShowArchived) { actionFocus = true; Invalidate(); } }
                else if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; int i = FirstChatRow(); if (i >= 0) Open(rows[i].Chat); }
            };
            search.HandleCreated += delegate { Native.SetCueBanner(search, archiveView ? "Search archived chats" : "Search chats"); };
            bRailUpdate.Accent = true;
            bRailUpdate.Visible = false;
            Controls.AddRange(new Control[] { bCollapse, bRailNew, bRailSearch, bRailLibrary, bRailSettings, bRailUpdate, search });
            bRailUpdate.Click += delegate { if (UpdateClicked != null) UpdateClicked(this, EventArgs.Empty); };
            bCollapse.Click += delegate { if (CollapseClicked != null) CollapseClicked(this, EventArgs.Empty); };
            bRailNew.Click += delegate { if (NewChatClicked != null) NewChatClicked(this, EventArgs.Empty); };
            bRailSearch.Click += delegate { if (CollapseClicked != null) CollapseClicked(this, EventArgs.Empty); BeginInvoke(new Action(delegate { search.Focus(); })); };
            bRailLibrary.Click += delegate { if (LibraryClicked != null) LibraryClicked(this, EventArgs.Empty); };
            bRailSettings.Click += delegate { if (SettingsClicked != null) SettingsClicked(this, EventArgs.Empty); };
            tip.SetToolTip(bRailNew, "New chat (Ctrl+Shift+N)");
            tip.SetToolTip(bRailSearch, "Search chats");
            tip.SetToolTip(bRailLibrary, "Models");
            tip.SetToolTip(bRailSettings, "Settings");
            spinTimer.Interval = 90;
            spinTimer.Tick += delegate { phase++; InvalidateActive(); };
            Collapsed = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { spinTimer.Dispose(); searchTimer.Dispose(); searchGen++; tip.Dispose(); }
            base.Dispose(disposing);
        }

        public static int FullWidth { get { return UI.S(264); } }
        public static int RailWidth { get { return UI.S(52); } }

        public bool Collapsed
        {
            get { return collapsed; }
            set
            {
                collapsed = value;
                search.Visible = !value;
                bRailNew.Visible = bRailSearch.Visible = bRailLibrary.Visible = bRailSettings.Visible = value;
                bRailUpdate.Visible = value && updateText != null;
                tip.SetToolTip(bCollapse, value ? "Show the sidebar" : "Hide the sidebar");
                hoverRow = -1;
                hoverZone = 0;
                PerformLayout();
                Invalidate();
            }
        }

        public void SetTheme(Theme t)
        {
            th = t;
            tip.Th = t;
            BackColor = t.Side;
            foreach (FlatButton b in new FlatButton[] { bCollapse, bRailNew, bRailSearch, bRailLibrary, bRailSettings, bRailUpdate }) b.SetTheme(t);
            search.BackColor = SearchFill;
            search.ForeColor = t.Fore;
            search.CueColor = t.ChromeDim;
            search.MenuTheme = t;
            Invalidate(true);
        }

        Color SearchFill { get { return th.HighContrast ? th.InputBack : th.Dark ? Theme.Blend(th.Side, Color.White, 0.06) : th.InputBack; } }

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
            Rebuild();
        }

        public void SetActive(string active, bool isRunning)
        {
            activePath = active;
            SetRunning(isRunning);
            Invalidate();
        }

        void SetRunning(bool on)
        {
            running = on;
            bool spin = on || working.Count > 0;
            if (spin && !spinTimer.Enabled) spinTimer.Start();
            else if (!spin && spinTimer.Enabled) spinTimer.Stop();
        }

        readonly HashSet<string> working = new HashSet<string>(StringComparer.OrdinalIgnoreCase), waiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public void SetWork(ICollection<string> busy, ICollection<string> asks)
        {
            working.Clear();
            waiting.Clear();
            if (busy != null) foreach (string p in busy) if (!string.IsNullOrEmpty(p)) working.Add(p);
            if (asks != null) foreach (string p in asks) if (!string.IsNullOrEmpty(p)) waiting.Add(p);
            SetRunning(running);
            Invalidate();
        }

        bool Working(ChatInfo c) { return (IsActive(c) && running) || (c.Path != null && working.Contains(c.Path)); }
        bool Waiting(ChatInfo c) { return c.Path != null && waiting.Contains(c.Path) && !IsActive(c); }

        public void FocusSearch() { if (!collapsed) search.Focus(); }

        public void SetUpdate(string text, string hint)
        {
            if (text == updateText && hint == updateHint) return;
            updateText = text;
            updateHint = hint;
            bRailUpdate.Visible = collapsed && text != null;
            tip.SetToolTip(bRailUpdate, text == null ? "" : text + (string.IsNullOrEmpty(hint) ? "" : " (" + hint + ")"));
            if (hoverZone == ZUpdate) hoverZone = 0;
            PerformLayout();
            Invalidate();
        }

        int M { get { return UI.S(10); } }
        int TopH { get { return collapsed ? UI.S(52) : UI.S(3); } }
        Rectangle NewRect { get { return new Rectangle(M, TopH, Width - M * 2 - (collapsed ? 0 : UI.S(36)), UI.S(36)); } }
        Rectangle SearchRect { get { return new Rectangle(M, NewRect.Bottom + UI.S(6), Width - M * 2, UI.S(34)); } }
        int ListTop { get { return SearchRect.Bottom + UI.S(10); } }
        Rectangle SettingsRect { get { return new Rectangle(M, Height - UI.S(10) - UI.S(36), Width - M * 2, UI.S(36)); } }
        Rectangle LibraryRect { get { Rectangle s = SettingsRect; return new Rectangle(M, s.Top - UI.S(36), s.Width, UI.S(36)); } }
        bool ShowArchived { get { return archivedCount > 0 || archiveView; } }
        Rectangle ArchivedRect { get { Rectangle l = LibraryRect; return ShowArchived ? new Rectangle(M, l.Top - UI.S(36), l.Width, UI.S(36)) : Rectangle.Empty; } }
        Rectangle UpdateRect { get { if (updateText == null) return Rectangle.Empty; int top = ShowArchived ? ArchivedRect.Top : LibraryRect.Top; return new Rectangle(M, top - UI.S(36), Width - M * 2, UI.S(36)); } }
        int ListBottom { get { return (updateText != null ? UpdateRect.Top : ShowArchived ? ArchivedRect.Top : LibraryRect.Top) - UI.S(10); } }
        Rectangle ListRect { get { return new Rectangle(0, ListTop, Width, Math.Max(0, ListBottom - ListTop)); } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int b = UI.S(30);
            if (collapsed)
            {
                int x = (Width - b) / 2;
                bCollapse.SetBounds(x, (UI.S(42) - b) / 2, b, b);
                Rectangle nr = NewRect, sr = SearchRect;
                bRailNew.SetBounds(x, nr.Y + (nr.Height - b) / 2, b, b);
                bRailSearch.SetBounds(x, sr.Y + (sr.Height - b) / 2, b, b);
                bRailSettings.SetBounds(x, Height - UI.S(12) - b, b, b);
                bRailLibrary.SetBounds(x, bRailSettings.Top - b - UI.S(6), b, b);
                bRailUpdate.SetBounds(x, bRailLibrary.Top - b - UI.S(6), b, b);
            }
            else
            {
                Rectangle nr = NewRect;
                bCollapse.SetBounds(Width - UI.S(10) - b, nr.Y + (nr.Height - b) / 2, b, b);
                Rectangle sr = SearchRect;
                int h = search.PreferredHeight;
                search.SetBounds(sr.X + UI.S(32), sr.Y + (sr.Height - h) / 2, Math.Max(UI.S(20), sr.Width - UI.S(40)), h);
            }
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
                    h.Top = y + (string.IsNullOrEmpty(last) ? 0 : UI.S(8));
                    h.H = UI.S(26);
                    rows.Add(h);
                    y = h.Top + h.H;
                    last = g;
                }
                Row r = new Row();
                r.Chat = c;
                r.Top = y;
                r.H = UI.S(34);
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
            return new Rectangle(UI.S(8), ListTop + r.Top - scroll, Width - UI.S(16), r.H);
        }

        Rectangle MoreRect(int i)
        {
            Rectangle r = RowRect(i);
            int s = UI.S(26);
            return new Rectangle(r.Right - s - UI.S(4), r.Y + (r.Height - s) / 2, s, s);
        }

        void InvalidateActive()
        {
            if (collapsed) return;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Chat != null && Working(rows[i].Chat)) Invalidate(RowRect(i));
        }

        bool IsActive(ChatInfo c) { return activePath != null && string.Equals(c.Path, activePath, StringComparison.OrdinalIgnoreCase); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(th.Side);
            using (Pen p = new Pen(th.Border)) g.DrawLine(p, Width - 1, 0, Width - 1, Height);
            if (collapsed) return;
            PaintAction(g, NewRect, "newchat", "New chat", hoverZone == ZNew ? "Ctrl+Shift+N" : null, hoverZone == ZNew);
            Rectangle sr = SearchRect;
            Color sf = SearchFill;
            Glyphs.FillRound(g, sf, sr, UI.S(8));
            if (search.Focused) Glyphs.Ring(g, th.Accent, sr, UI.S(8), Glyphs.FocusWidth);
            else if (!th.Dark || th.HighContrast) Glyphs.DrawRound(g, th.Border, new Rectangle(sr.X, sr.Y, sr.Width - 1, sr.Height - 1), UI.S(8));
            Glyphs.Draw("search", g, new Rectangle(sr.X + UI.S(8), sr.Y, UI.S(16), sr.Height), th.ChromeDim);
            PaintList(g);
            if (ShowArchived) PaintAction(g, ArchivedRect, archiveView ? "back" : "archive", archiveView ? "Back to chats" : "Archived chats", archiveView ? null : archivedCount.ToString(CultureInfo.CurrentCulture), hoverZone == ZArchived || actionFocus && Focused);
            if (updateText != null) PaintUpdate(g, UpdateRect, hoverZone == ZUpdate);
            PaintAction(g, LibraryRect, "library", "Models", null, hoverZone == ZLibrary);
            PaintAction(g, SettingsRect, "gear", "Settings", null, hoverZone == ZSettings);
        }

        void PaintUpdate(Graphics g, Rectangle r, bool hot)
        {
            Color accent = th.HighContrast ? th.Fore : th.Accent;
            Glyphs.FillRound(g, hot ? Theme.Blend(th.Side, accent, th.Dark ? 0.24 : 0.16) : Theme.Blend(th.Side, accent, th.Dark ? 0.16 : 0.1), r, UI.S(8));
            Glyphs.Draw("arrowdown", g, new Rectangle(r.X + UI.S(8), r.Y, UI.S(18), r.Height), accent);
            int tx = r.X + UI.S(34);
            int hw = string.IsNullOrEmpty(updateHint) ? 0 : TextRenderer.MeasureText(g, updateHint, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            TextRenderer.DrawText(g, updateText, Font, new Rectangle(tx, r.Y, Math.Max(0, r.Right - tx - UI.S(12) - hw), r.Height), th.Fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (hw > 0)
                TextRenderer.DrawText(g, updateHint, Font, new Rectangle(tx, r.Y, r.Right - tx - UI.S(10), r.Height), th.ChromeDim,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        void PaintAction(Graphics g, Rectangle r, string glyph, string text, string hint, bool hot)
        {
            if (hot) Glyphs.Hover(g, th, th.SideHover, r, UI.S(8));
            Glyphs.Draw(glyph, g, new Rectangle(r.X + UI.S(8), r.Y, UI.S(18), r.Height), th.ChromeFore);
            int tx = r.X + UI.S(34);
            TextRenderer.DrawText(g, text, Font, new Rectangle(tx, r.Y, r.Right - tx - UI.S(8), r.Height), th.Fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (hint != null)
                TextRenderer.DrawText(g, hint, Font, new Rectangle(tx, r.Y, r.Right - tx - UI.S(10), r.Height), th.ChromeDim,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        void TitleText(Graphics g, string title, Rectangle box, Color fg, Color bg)
        {
            TextFormatFlags f = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping;
            if (th.HighContrast)
            {
                TextRenderer.DrawText(g, title, Font, box, fg, f | TextFormatFlags.EndEllipsis);
                return;
            }
            bool fits = TextRenderer.MeasureText(g, title, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width <= box.Width;
            System.Drawing.Drawing2D.GraphicsState st = g.Save();
            g.SetClip(box, System.Drawing.Drawing2D.CombineMode.Intersect);
            TextRenderer.DrawText(g, title, Font, new Rectangle(box.X, box.Y, fits ? box.Width : box.Width + UI.S(400), box.Height), fg, f);
            g.Restore(st);
            if (fits) return;
            int fw = Math.Min(UI.S(28), box.Width / 2);
            Rectangle fade = new Rectangle(box.Right - fw, box.Y + 1, fw, box.Height - 2);
            using (System.Drawing.Drawing2D.LinearGradientBrush b = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(fade.X - 1, fade.Y, fade.Width + 1, fade.Height), Color.FromArgb(0, bg), bg, System.Drawing.Drawing2D.LinearGradientMode.Horizontal))
            {
                b.WrapMode = System.Drawing.Drawing2D.WrapMode.TileFlipX;
                g.FillRectangle(b, fade);
            }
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
                TextRenderer.DrawText(g, msg, Font, new Rectangle(UI.S(18), lr.Y + below + UI.S(4), Width - UI.S(36), UI.S(60)), th.ChromeDim, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
            }
            using (Font small = new Font(UI.Font.FontFamily, UI.Font.Size * 0.9f))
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
                                TextRenderer.DrawText(g, row.Header, bold, new Rectangle(r.X + UI.S(8), r.Y, r.Width - UI.S(16), r.Height), th.Fore,
                                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping);
                            continue;
                        }
                        TextRenderer.DrawText(g, row.Header, small, new Rectangle(r.X + UI.S(8), r.Y, r.Width - UI.S(16), r.Height), th.ChromeDim,
                            TextFormatFlags.Bottom | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping);
                        continue;
                    }
                    bool active = IsActive(row.Chat);
                    bool hot = i == hoverRow;
                    if (active) Glyphs.FillRound(g, th.SideSel, r, UI.S(8));
                    else if (hot) Glyphs.Hover(g, th, th.SideHover, r, UI.S(8));
                    if (i == focusRow && Focused && ShowFocusCues) Glyphs.Ring(g, active && th.HighContrast ? SystemColors.HighlightText : th.Accent, r, UI.S(8), Glyphs.FocusWidth);
                    Color fg = th.HighContrast ? (active ? SystemColors.HighlightText : th.Fore) : active || hot ? th.ChromeFore : Theme.Blend(th.ChromeFore, th.Side, 0.22);
                    int right = r.Right - UI.S(10);
                    Rectangle mr = MoreRect(i);
                    if (hot) right = mr.Left - UI.S(2);
                    else if (Working(row.Chat) || Waiting(row.Chat)) right = r.Right - UI.S(30);
                    string title = row.Chat.Title.Length > 0 ? row.Chat.Title : "Untitled chat";
                    Rectangle tbox = new Rectangle(r.X + UI.S(10), r.Y, Math.Max(10, right - r.X - UI.S(10)), r.Height);
                    TitleText(g, title, tbox, fg, active ? th.SideSel : hot ? th.SideHover : th.Side);
                    if (hot)
                    {
                        bool moreHot = hoverZone == ZMore;
                        if (moreHot)
                        {
                            if (th.HighContrast) Glyphs.DrawRound(g, active ? SystemColors.HighlightText : SystemColors.Highlight, new Rectangle(mr.X, mr.Y, mr.Width - 1, mr.Height - 1), UI.S(6));
                            else Glyphs.FillRound(g, Theme.Blend(active ? th.SideSel : th.SideHover, th.ChromeFore, 0.07), mr, UI.S(6));
                        }
                        Glyphs.Draw("more", g, mr, th.HighContrast ? (active ? SystemColors.HighlightText : th.ChromeFore) : moreHot ? th.ChromeFore : th.ChromeDim);
                    }
                    else if (Waiting(row.Chat))
                    {
                        int d = UI.S(8);
                        Glyphs.FillRound(g, th.HighContrast ? SystemColors.Highlight : th.Accent, new Rectangle(r.Right - UI.S(17) - d / 2, r.Y + (r.Height - d) / 2, d, d), d / 2);
                    }
                    else if (Working(row.Chat))
                        Glyphs.Spinner(g, new Rectangle(r.Right - UI.S(26), r.Y + (r.Height - UI.S(18)) / 2, UI.S(18), UI.S(18)), th.HighContrast ? (active ? SystemColors.HighlightText : th.Fore) : th.Accent, phase);
                }
            }
            g.Restore(st);
            if (listHover && contentH > lr.Height)
            {
                int len = Math.Max(UI.S(24), (int)((long)lr.Height * lr.Height / contentH));
                int max = contentH - lr.Height;
                int ty = lr.Top + (int)((long)(lr.Height - len) * scroll / Math.Max(1, max));
                Glyphs.FillRound(g, th.Thumb, new Rectangle(Width - UI.S(7), ty, UI.S(4), len), UI.S(2));
            }
        }

        void HitTest(Point p, out int row, out int zone)
        {
            row = -1;
            zone = 0;
            if (collapsed) return;
            if (NewRect.Contains(p)) { zone = ZNew; return; }
            if (LibraryRect.Contains(p)) { zone = ZLibrary; return; }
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
            int row, zone;
            HitTest(e.Location, out row, out zone);
            bool lh = ListRect.Contains(e.Location);
            if (row != hoverRow || zone != hoverZone || lh != listHover)
            {
                hoverRow = row;
                hoverZone = zone;
                listHover = lh;
                Cursor = zone != 0 ? Cursors.Hand : Cursors.Default;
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
            if (hoverRow >= 0 || hoverZone != 0 || listHover) { hoverRow = -1; hoverZone = 0; listHover = false; Invalidate(); }
            RowTip(-1, 0);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            HitTest(e.Location, out pressRow, out pressZone);
            pressPath = RowPath(pressRow);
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
            if (collapsed) return l;
            foreach (int z in new int[] { ZNew, ZLibrary, ZUpdate, ZArchived, ZSettings })
            {
                int zone = z;
                Rectangle r = z == ZNew ? NewRect : z == ZLibrary ? LibraryRect : z == ZUpdate ? UpdateRect : z == ZArchived ? ArchivedRect : SettingsRect;
                if (r.IsEmpty || z == ZUpdate && updateText == null || z == ZArchived && !ShowArchived) continue;
                l.Add(new AccPart(r, z == ZNew ? "New chat" : z == ZLibrary ? "Models" : z == ZUpdate ? updateText : z == ZArchived ? (archiveView ? "Back to chats" : "Archived chats") : "Settings", AccessibleRole.PushButton, delegate { Press(zone, -1); }));
            }
            Rectangle lr = ListRect;
            for (int i = 0; i < rows.Count; i++)
            {
                if (!Pickable(rows[i]) || rows[i].Chat == null) continue;
                Rectangle r = RowRect(i);
                if (r.Bottom <= lr.Top || r.Top >= lr.Bottom) continue;
                int row = i;
                ChatInfo c = rows[i].Chat;
                AccPart p = new AccPart(Rectangle.Intersect(r, lr), c.Title, AccessibleRole.Link, delegate { if (row < rows.Count && rows[row].Chat == c) Press(ZRow, row); });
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
            m.ShowCheckMargin = false;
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
            m.Closed += delegate { BeginInvoke(new Action(delegate { m.Dispose(); })); };
            m.Show(this, p);
        }

        readonly WheelAcc wheel = new WheelAcc();

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (collapsed) return;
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
            Label l = Dialogs.MakeLabel(label, Th, false);
            l.ForeColor = Th.Fore;
            l.SetBounds(UI.S(22), UI.S(18), ClientSize.Width - UI.S(44), UI.S(22));
            input = MakeField(value, false, false);
            input.SetBounds(UI.S(20), UI.S(46), ClientSize.Width - UI.S(40), UI.S(34));
            box = input.Box;
            Button ok = Dialogs.MakeButton("Save", Th, true);
            Button cancel = Dialogs.MakeButton("Cancel", Th, false);
            cancel.Location = new Point(ClientSize.Width - UI.S(20) - cancel.Width, ClientSize.Height - UI.S(18) - cancel.Height);
            ok.Location = new Point(cancel.Left - UI.S(8) - ok.Width, cancel.Top);
            ok.DialogResult = DialogResult.OK;
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.AddRange(new Control[] { l, input, ok, cancel });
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
