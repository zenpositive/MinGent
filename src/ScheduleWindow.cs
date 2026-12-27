using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace MinGent
{
    sealed class TaskRow : Control, IRow, IThemed
    {
        Theme th;
        readonly Tween knob;
        readonly Glows glow;
        public readonly ScheduledTask Item;
        public event Action Opened, Switched;

        public TaskRow(Theme t, ScheduledTask item)
        {
            th = t;
            Item = item;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = UI.Font;
            knob = new Tween(this, item.On ? 1 : 0, Invalidate);
            glow = Glows.Hover(this);
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = item.Name;
            AccessibleDescription = When;
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        string When { get { return Schedule.When(Item) + (Item.On ? "" : Item.Kind == ScheduledTask.Once && Item.LastRun > DateTime.MinValue ? ", done" : ", switched off"); } }

        static int PadX { get { return UI.S(14); } }
        int Room(int width) { return Math.Max(UI.S(60), width - 2 * PadX - SwitchPaint.Size.Width - UI.S(28)); }

        public int MeasureHeight(int width) { return Math.Max(UI.S(60), Fonts.Semi.Height + UI.S(3) + Fonts.Height(When, Fonts.Note, Room(width)) + UI.S(26)); }

        Rectangle Track { get { Size s = SwitchPaint.Size; return new Rectangle(Width - PadX - s.Width, (Height - s.Height) / 2, s.Width, s.Height); } }

        bool OnSwitch(Point p) { return Rectangle.Inflate(Track, UI.S(12), UI.S(12)).Contains(p); }

        public void Moved(bool animate) { knob.To(Item.On ? 1 : 0, 240, animate); AccessibleDescription = When; Invalidate(); }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); glow.To(OnSwitch(e.Location) ? "switch" : "row"); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); glow.To(null); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) Focus(); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            Action act = OnSwitch(e.Location) ? Switched : Opened;
            if (act != null) act();
        }

        protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Space || keyData == Keys.Enter || base.IsInputKey(keyData); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            Action act = e.KeyCode == Keys.Space ? Switched : e.KeyCode == Keys.Enter ? Opened : null;
            if (act == null) return;
            e.Handled = e.SuppressKeyPress = true;
            act();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color ground = Parent != null ? Parent.BackColor : th.Card;
            g.Clear(ground);
            Rectangle plate = new Rectangle(0, UI.S(2), Width - 1, Height - UI.S(4));
            Glyphs.Hover(g, th, th.ButtonHover, plate, UI.S(9), glow["row"]);
            int w = Room(Width), name = Fonts.Semi.Height, note = Fonts.Height(When, Fonts.Note, w), y = (Height - name - UI.S(3) - note) / 2;
            Color fore = Item.On ? th.Fore : th.ChromeDim;
            TextRenderer.DrawText(g, Item.Name, Fonts.Semi, new Rectangle(PadX, y, w, name + UI.S(2)), fore, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            Fonts.Draw(g, When, Fonts.Note, new Rectangle(PadX, y + name + UI.S(3), w, note + UI.S(2)), th.ChromeDim);
            SwitchPaint.Draw(g, Track, knob.Value, 0, glow["switch"], true, th);
            if (Focused && ShowFocusCues) Glyphs.Ring(g, th.Accent, plate, UI.S(9), Glyphs.FocusWidth);
        }

        protected override void Dispose(bool disposing) { if (disposing) { knob.Dispose(); glow.Dispose(); } base.Dispose(disposing); }
    }

    sealed class ScheduleWindow : ThemedForm
    {
        const string About = "They run in a new chat while Mingent is open. A missed one is made up for at the next start.";
        static readonly string[] Weekdays = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        readonly Settings s;
        readonly Label heading;
        readonly ScrollHost list, form;
        readonly Button add, save, back, remove;
        readonly List<ScheduledTask> tasks = Schedule.Load();
        readonly HashSet<string> known = new HashSet<string>();
        readonly List<string> folders = new List<string>();
        readonly ThemedTip hints = new ThemedTip();
        ScheduledTask item;
        Card card;
        InputBox name, prompt, day, time;
        ThemedCombo kind, weekday, folder;
        OneOf days;
        FieldRow dayRow;
        int folderAt;
        bool loading;

        static int X0 { get { return UI.S(30); } }
        static int FootH { get { return UI.S(64); } }
        static int FieldW { get { return UI.S(240); } }
        int Wide { get { return list.Width - 2 * X0; } }

        public ScheduleWindow(Settings settings, Theme t) : base(t, "Scheduled tasks", 640, 640)
        {
            s = settings;
            foreach (ScheduledTask t0 in tasks) known.Add(t0.Id);
            hints.Th = Th;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            int most = Screen.FromPoint(Cursor.Position).WorkingArea.Height - UI.S(60);
            if (ClientSize.Height > most) ClientSize = new Size(ClientSize.Width, Math.Max(UI.S(420), most));
            AddClose();
            heading = Dialogs.MakeLabel(Text, Th, false);
            heading.Font = Fonts.Title;
            heading.ForeColor = Th.Fore;
            heading.Bounds = TitleLine(X0 - UI.S(1), ClientSize.Width - X0 - UI.S(80));
            heading.AutoEllipsis = true;
            Controls.Add(heading);
            list = Host();
            form = Host();
            add = Foot("New task", true, delegate { Open(null); });
            save = Foot("Save", true, Keep);
            back = Foot("Cancel", false, delegate { Close(false); });
            remove = Foot("Delete", false, Remove);
            PillButton red = remove as PillButton;
            if (red != null) red.Danger = true;
            int y = ClientSize.Height - FootH + (FootH - add.Height) / 2;
            add.Location = new Point(ClientSize.Width - X0 - add.Width, y);
            back.Location = new Point(ClientSize.Width - X0 - back.Width, y);
            save.Location = new Point(back.Left - UI.S(8) - save.Width, y);
            remove.Location = new Point(X0, y);
            BuildForm();
            Fill();
            Face(false);
        }

        ScrollHost Host()
        {
            ScrollHost p = new ScrollHost(Th);
            p.SetBounds(0, HeadH, ClientSize.Width, ClientSize.Height - FootH - HeadH);
            Controls.Add(p);
            return p;
        }

        Button Foot(string text, bool primary, Action act)
        {
            Button b = Dialogs.MakeButton(text, Th, primary);
            b.Click += delegate { act(); };
            Controls.Add(b);
            return b;
        }

        void Face(bool editing)
        {
            heading.Text = !editing ? Text : item.Id.Length == 0 ? "New task" : item.Name;
            form.Visible = save.Visible = back.Visible = editing;
            remove.Visible = editing && item.Id.Length > 0;
            list.Visible = !editing;
            add.Visible = !editing && tasks.Count > 0;
            CancelButton = editing ? back : null;
        }

        void Turn(bool editing, Action change)
        {
            PageTurn.Go(this, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), Shut, editing ? 1 : -1, delegate { change(); Face(editing); });
            if (editing && item.Id.Length == 0) name.Box.Focus();
        }

        void Say(string text, Font f, bool dim, ref int y, bool middle)
        {
            Label l = Dialogs.MakeLabel(text, Th, dim);
            l.Font = f;
            if (!dim) l.ForeColor = Th.Fore;
            if (middle) l.TextAlign = ContentAlignment.TopCenter;
            int w = middle ? Math.Min(Wide, UI.S(400)) : Wide - UI.S(4), h = Fonts.Height(text, f, w) + UI.S(2);
            l.SetBounds(middle ? (list.Width - w) / 2 : X0, y, w, h);
            list.Content.Controls.Add(l);
            y += h;
        }

        void Fill()
        {
            while (list.Content.Controls.Count > 0) { Control c = list.Content.Controls[0]; list.Content.Controls.Remove(c); c.Dispose(); }
            int y = UI.S(6);
            if (tasks.Count == 0)
            {
                CatView cat = new CatView(Th, Th.Chrome, Mood.Asleep);
                y = Math.Max(UI.S(20), (list.Height - cat.Height - UI.S(200)) / 2);
                cat.Location = new Point((list.Width - cat.Width) / 2, y);
                list.Content.Controls.Add(cat);
                y = cat.Bottom + UI.S(16);
                Say("Nothing is scheduled", Fonts.Title, false, ref y, true);
                y += UI.S(8);
                Say("Ask for it in any chat, like \u201CEvery morning at eight, tell me what is new about 3D printers\u201D, or set it up here.", UI.Font, true, ref y, true);
                Button first = Dialogs.MakeButton("New task", Th, true);
                first.Location = new Point((list.Width - first.Width) / 2, y + UI.S(20));
                first.Click += delegate { Open(null); };
                list.Content.Controls.Add(first);
                y = first.Bottom;
            }
            else
            {
                Card c = new Card(Th);
                foreach (ScheduledTask t in tasks)
                {
                    ScheduledTask one = t;
                    TaskRow r = c.Add(new TaskRow(Th, one));
                    r.Opened += delegate { Open(one); };
                    r.Switched += delegate { Flip(one, r); };
                }
                c.Location = new Point(X0, y);
                list.Content.Controls.Add(c);
                y += c.Arrange(Wide) + UI.S(14);
                Say(About, Fonts.Note, true, ref y, false);
            }
            list.ContentHeight = y + UI.S(12);
            list.Watch(list.Content);
        }

        void Store()
        {
            List<ScheduledTask> now = Schedule.Load();
            foreach (ScheduledTask saved in now)
            {
                ScheduledTask mine = tasks.Find(delegate(ScheduledTask t) { return t.Id == saved.Id; });
                if (mine != null) { if (saved.LastRun > mine.LastRun) mine.LastRun = saved.LastRun; }
                else if (!known.Contains(saved.Id)) tasks.Add(saved);
            }
            tasks.RemoveAll(delegate(ScheduledTask t) { return known.Contains(t.Id) && !now.Exists(delegate(ScheduledTask x) { return x.Id == t.Id; }); });
            known.Clear();
            foreach (ScheduledTask t in tasks) known.Add(t.Id);
            if (!Schedule.Save(tasks)) Alert.Show(this, Th, "The tasks could not be saved\n\nWindows did not let Mingent write its data folder. Try again.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void Flip(ScheduledTask t, TaskRow row)
        {
            if (!t.On)
            {
                ScheduledTask next = t.Copy();
                next.On = true;
                next.LastRun = DateTime.MinValue;
                if (Schedule.Check(next, DateTime.Now) != null) { Open(t); return; }
                t.Created = DateTime.Now;
                if (t.Kind == ScheduledTask.Once) t.LastRun = DateTime.MinValue;
            }
            t.On = !t.On;
            row.Moved(true);
            Store();
        }

        FieldRow Row(string title, string hint, Control field, int width, int height, bool stacked)
        {
            FieldRow r = card.Add(new FieldRow(Th, title, null, field, width, height, stacked, null));
            if (hint == null) return r;
            r.Describe(hint);
            hints.Under(r, hint);
            return r;
        }

        void BuildForm()
        {
            card = new Card(Th);
            form.Content.Controls.Add(card);
            name = MakeField("", false, false);
            Row("Name", null, name, FieldW, Relief.High, false);
            prompt = MakeField("", false, true);
            prompt.Cue = "Write it the way you would ask in the chat";
            Row("What to do", null, prompt, 0, UI.S(110), true);
            kind = MakeCombo(Schedule.KindNames, 0);
            Row("How often", null, kind, FieldW, Relief.High, false);
            kind.SelectedIndexChanged += delegate { if (!loading) DayNeeded(); };
            day = MakeField("", false, false);
            weekday = MakeCombo(Weekdays, 0);
            weekday.AccessibleName = "Day of the week";
            days = new OneOf(day, weekday);
            dayRow = Row("Day", null, days, FieldW, Relief.High, false);
            day.Box.AccessibleName = "Day";
            time = MakeField("", false, false);
            time.Cue = "17:30";
            Row("Time", null, time, FieldW, Relief.High, false);
            folder = MakeCombo(new[] { "Its own folder" }, 0);
            folder.SelectedIndexChanged += delegate { PickFolder(); };
            Row("Work in", "Its own folder collects what every run makes.", folder, FieldW, Relief.High, false);
            card.Location = new Point(X0, UI.S(6));
            card.Grew += delegate { Soft.Fade(form, 170, Lay); };
        }

        void Lay() { form.ContentHeight = UI.S(6) + card.Arrange(form.Width - 2 * X0) + UI.S(16); }

        string Kind { get { return Schedule.Kinds[Math.Max(0, Math.Min(Schedule.Kinds.Length - 1, kind.SelectedIndex))]; } }

        void DayNeeded()
        {
            string k = Kind;
            day.Cue = k == ScheduledTask.Monthly ? "1 to 31" : DateTime.Now.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            days.Pick(k == ScheduledTask.Weekly ? 1 : 0);
            if (!loading) day.Box.Text = "";
            bool needed = k == ScheduledTask.Weekly || k == ScheduledTask.Monthly || k == ScheduledTask.Once;
            if (card.Show(needed, dayRow) && !loading) card.Grow();
        }

        void Open(ScheduledTask t)
        {
            if (t == null && tasks.Count >= Schedule.Most) { Alert.Show(this, Th, "There is room for " + Schedule.Most + " scheduled tasks\n\nDelete one first.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            item = t ?? new ScheduledTask();
            Turn(true, delegate
            {
                loading = true;
                name.Box.Text = item.Name;
                prompt.Box.Text = item.Prompt.Replace("\r\n", "\n").Replace("\n", "\r\n");
                kind.SelectedIndex = Math.Max(0, Array.IndexOf(Schedule.Kinds, item.Kind));
                string at = Schedule.DayText(item);
                weekday.SelectedIndex = Math.Max(0, Array.IndexOf(Weekdays, at));
                day.Box.Text = item.Kind == ScheduledTask.Weekly ? "" : at;
                time.Box.Text = item.Hour.ToString("00", CultureInfo.InvariantCulture) + ":" + item.Minute.ToString("00", CultureInfo.InvariantCulture);
                DayNeeded();
                Folders(WorkFolders.Clean(item.Folder));
                loading = false;
                Lay();
                form.ScrollTo(0, false);
            });
        }

        void Folders(string chosen)
        {
            folders.Clear();
            folders.Add("");
            List<string> shown = new List<string> { "Its own folder" };
            if (chosen != null) { folders.Add(chosen); shown.Add(WorkFolders.Name(chosen)); }
            shown.Add("Choose a folder...");
            folder.SetItems(shown.ToArray(), chosen != null ? 1 : 0);
            string n = name.Box.Text.Trim();
            folder.SetNote(0, WorkFolders.TaskFolder(s.DefaultWorkspace, n.Length > 0 ? n : "the task\u2019s name"));
            if (chosen != null) folder.SetNote(1, chosen);
            folderAt = folder.SelectedIndex;
        }

        void PickFolder()
        {
            if (loading || folder.SelectedIndex != folders.Count) { folderAt = folder.SelectedIndex; return; }
            string start = folderAt > 0 && folderAt < folders.Count ? folders[folderAt] : "";
            if (start.Length == 0) { try { start = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } catch (Exception) { } }
            string picked = FolderPicker.Pick(this, "Work in a folder", "Choose the folder the task works in.", start);
            string why = string.IsNullOrEmpty(picked) ? "" : WorkFolders.Check(picked);
            loading = true;
            if (why != null) folder.SelectedIndex = folderAt; else Folders(WorkFolders.Clean(picked));
            loading = false;
            if (!string.IsNullOrEmpty(why)) Alert.Show(this, Th, why, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        string Read(ScheduledTask t)
        {
            t.Name = name.Box.Text.Trim();
            t.Prompt = prompt.Box.Text.Replace("\r\n", "\n").Trim();
            t.Kind = Kind;
            if (t.Name.Length == 0) return "Give the task a name.";
            if (t.Prompt.Length == 0) return "Say what the task should do.";
            int hour, minute;
            if (!Schedule.TryTime(time.Box.Text, out hour, out minute)) return "Time is a time of day such as 8:00 or 17:30.";
            t.Hour = hour;
            t.Minute = minute;
            string wrong = Schedule.SetDay(t, t.Kind == ScheduledTask.Weekly ? Weekdays[Math.Max(0, weekday.SelectedIndex)] : day.Box.Text);
            if (wrong != null) return wrong;
            t.Folder = folder.SelectedIndex > 0 && folder.SelectedIndex < folders.Count ? folders[folder.SelectedIndex] : "";
            bool moved = item.Id.Length == 0 || item.Kind != t.Kind || item.Hour != t.Hour || item.Minute != t.Minute || item.Day != t.Day || item.Date != t.Date;
            if (moved) t.On = true;
            if (moved && t.Kind == ScheduledTask.Once) t.LastRun = DateTime.MinValue;
            wrong = Schedule.Check(t, moved ? DateTime.Now : DateTime.MinValue);
            if (wrong == null && moved) t.Created = DateTime.Now;
            return wrong;
        }

        void Keep()
        {
            ScheduledTask t = item.Copy();
            string wrong = Read(t);
            if (wrong != null) { Alert.Show(this, Th, wrong, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (t.Id.Length == 0) { t.Id = Guid.NewGuid().ToString("N"); tasks.Add(t); }
            else tasks[tasks.IndexOf(item)] = t;
            Store();
            Close(true);
        }

        void Remove()
        {
            if (!Alert.Confirm(this, Th, "Delete \u201C" + item.Name + "\u201D?\n\nIt won\u2019t run again. The chats and files it made stay.", Text, "Delete", true)) return;
            tasks.Remove(item);
            Store();
            Close(true);
        }

        void Close(bool changed) { Turn(false, delegate { if (changed) Fill(); }); }
    }
}
