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

namespace MinGent
{
    interface IAssistantHost
    {
        IEditorBridge Editor { get; }
        BrowserPane Browser { get; }
        string ActiveContext(out string label);
        string WorkspaceFolder(out bool isDefault);
        void RunStarted(int runId);
        void RunEnded();
        int RunChangeCount(int runId, RunChangeLog log);
        string UndoRun(int runId, RunChangeLog log, out int reverted, out int kept);
        void ShowSettings();
        void ShowSettings(string page);
        void ShowModelLibrary();
        void ShowBrowser();
        void OpenLink(string target);
        void RevealAssistant();
        void ResetBrowser();
        void ClearBrowserHistory();
        List<string> UnsavedNotes(string chatKey);
    }

    class AiPanel : Control
    {
        readonly Settings settings;
        readonly IAssistantHost host;
        Theme th = Theme.Light(Color.SteelBlue);

        readonly FlatButton bTemp = new FlatButton("", "temp", true);
        readonly SlashList slash = new SlashList();
        bool slashOff;
        readonly FlatButton bNotes = new FlatButton("", "notes", false);
        readonly FlatButton bBrowser = new FlatButton("", "globe", false);
        readonly FlatButton bMore = new FlatButton("", "more", false);
        readonly FlatButton bClose = new FlatButton("", "x", false);
        readonly ChatView chat = new ChatView();
        readonly TodoStrip todo = new TodoStrip();
        readonly Composer composer = new Composer();
        readonly ThemedTip tip = new ThemedTip();
        readonly System.Windows.Forms.Timer pump = new System.Windows.Forms.Timer();
        ModelChip modelChip { get { return composer.Model; } }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) PerformLayout();
        }

        CatalogSnapshot catalog;
        volatile bool refreshing;
        DateTime lastRefresh = DateTime.MinValue;
        ContextMenuStrip modelMenu;
        AgentSession session = new AgentSession();
        string chatFile;
        string chatTitle = "";
        string chatFolder = "", ownFolder = "";
        static readonly List<string> handedOut = new List<string>();
        bool titleSet;
        static int runCounter;
        int curTurn, turnCounter;
        volatile int liveRun = -1;
        CancelToken cancel;
        RunChangeLog runLog;
        bool running;
        ChatItem curAssistant, curThinking, curActivity;
        bool holdText;
        DateTime thinkingStart;
        readonly object qGate = new object();
        readonly List<UiEvent> queue = new List<UiEvent>();
        readonly Dictionary<string, ChatItem> toolItems = new Dictionary<string, ChatItem>();
        readonly Dictionary<string, KeyValuePair<DateTime, string>> titleCache = new Dictionary<string, KeyValuePair<DateTime, string>>(StringComparer.OrdinalIgnoreCase);
        readonly List<Action> afterStop = new List<Action>();

        public event EventHandler NotesClicked, BrowserClicked, ChatsChanged, StateChanged;

        class UiEvent
        {
            public int Run;
            public int Kind;
            public StringBuilder Text;
            public Action Act;
        }

        public AiPanel(Settings s, IAssistantHost host)
        {
            settings = s;
            this.host = host;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Font = UI.Font;
            Controls.AddRange(new Control[] { slash, composer, todo, bTemp, bNotes, bBrowser, bMore, bClose, chat });
            slash.Picked += delegate (int i) { RunSlash(i); };
            composer.Box.TextChanged += delegate { UpdateSlash(); };
            composer.Box.LostFocus += delegate { HideSlash(); };
            composer.KeyFilter = SlashKey;
            tip.SetToolTip(bNotes, "Notes (Ctrl+Shift+E)");
            tip.SetToolTip(bBrowser, "Browser (Ctrl+Shift+B)");
            tip.SetToolTip(bMore, "More");
            bTemp.AccessibleName = "Temporary chat";
            bTemp.Click += delegate { bTemp.Checked = temporary; ToggleTemporary(); };
            UpdateTemporaryUi();
            tip.SetToolTip(bClose, "Close the agent (Ctrl+Shift+A opens it again)");
            bClose.AccessibleName = "Close the agent";
            bClose.Click += delegate { if (CloseClicked != null) CloseClicked(this, EventArgs.Empty); };
            bNotes.Click += delegate { if (NotesClicked != null) NotesClicked(this, EventArgs.Empty); };
            bBrowser.Click += delegate { if (BrowserClicked != null) BrowserClicked(this, EventArgs.Empty); };
            bMore.Click += delegate { ShowMore(); };
            composer.ModelClicked += delegate { ShowModelMenu(); };
            GeminiWeb.UsageChanged += OnGeminiUsage;
            todo.Visible = false;
            todo.Toggled += delegate { PerformLayout(); };
            chat.LinkClicked += OpenChatLink;
            MdRenderer.ResolvePicture = ChatPicture;
            chat.SuggestionClicked += delegate (string text) { UseStarter(text); };
            chat.FontsChanged += delegate (float size) { settings.ChatFontSize = size; };
            chat.TypeAhead += delegate (char c) { composer.FocusInput(); composer.Box.SelectedText = c.ToString(); };
            chat.EmptyChanged += delegate { PerformLayout(); Invalidate(); };
            chat.CanChange = delegate { return !running; };
            chat.EditSubmit = delegate (ChatItem it, string text) { return it.Queued ? SaveQueued(it, text) : EditTurn(it, text); };
            chat.EditCancelled += QueuedEditCancelled;
            chat.QueueEditRequested += EditQueued;
            chat.QueueRemoveRequested += RemoveQueued;
            chat.QueueSendNowRequested += SendQueuedNow;
            chat.DeleteRequested += delegate (ChatItem it) { DeleteTurn(it); };
            chat.RetryRequested += delegate (ChatItem it) { RetryAnswer(it); };
            chat.EditEnded += delegate { composer.FocusInput(); };
            chat.MaxContent = UI.S(760);
            chat.Suggestions.Add(new KeyValuePair<string, string>("Build a web page", "Build a small web page about [topic] in a new folder, then open it in the browser so I can see it."));
            chat.Suggestions.Add(new KeyValuePair<string, string>("Research a topic", "Search the web for the latest on [topic] and give me a short summary with sources."));
            chat.Suggestions.Add(new KeyValuePair<string, string>("Write a note", "Write [what you need] and put it in a new note."));
            chat.Suggestions.Add(new KeyValuePair<string, string>("Fix some code", "Find and fix the bug in [file or folder]. Explain what was wrong."));
            chat.Suggestions.Add(new KeyValuePair<string, string>("Tidy a folder", "Look through [folder] and suggest a cleaner way to organize it. Don't move anything yet."));
            composer.SendRequested += delegate { Send(); };
            composer.StopRequested += delegate { Stop(); };
            composer.AutoChanged += delegate (bool on) { SetLevel(on ? "auto" : "ask"); };
            composer.LevelChosen += delegate (string lv) { SetLevel(lv); };
            composer.CustomizeAuto += delegate { host.ShowSettings("Safety"); };
            composer.PlanChanged += delegate (bool on) { SetPlan(on); };
            composer.EffortClicked += delegate { ShowEffortMenu(); };
            composer.MeterClicked += delegate { ShowContextMenu(); };
            composer.UsageClicked += delegate { ShowUsageMenu(); };
            composer.HeightChanged += delegate { PerformLayout(); };
            composer.ContextCleared += delegate { };
            composer.AttachClicked += delegate { Attach(); };
            composer.MicClicked += delegate { ToggleDictation(); };
            composer.MicLevel = delegate { DictationSession d = dictation; return d != null ? d.Level : 0; };
            composer.MicProgress = delegate { return Dictation.Local && Dictation.Preparing ? Dictation.Progress : -1; };
            composer.MicTip = delegate { return Dictation.Tip; };
            composer.MicVisible = settings.Dictation == "local" || settings.Dictation == "cloud";
            Dictation.Changed += OnDictationState;
            ReadAloud.Configure(settings);
            composer.SpeakOn = settings.ReadAloud;
            composer.SpeakClicked += delegate { ToggleReadAloud(); };
            ReadAloud.Changed += OnSpeechState;
            ReadAloud.Problem += OnSpeechProblem;
            scheduleTimer.Interval = 20000;
            scheduleTimer.Tick += delegate { ScheduleTick(); };
            scheduleTimer.Start();
            composer.EditLastRequested += delegate
            {
                int at = queued.IndexOf(chat.EditingItem);
                if (queued.Count > 0) EditQueued(queued[at > 0 ? at - 1 : queued.Count - 1]);
                else if (!running) chat.BeginEdit(chat.LastUserItem());
            };
            composer.FilesDropped += delegate (string[] files) { DropFiles(files); };
            AllowDrop = true;
            composer.Refused += delegate (string why) { Notice(why, 1); };
            chat.AttachmentClicked += OpenAttachment;
            level = settings.AiMode == "auto" ? "auto" : "ask";
            composer.Level = level;
            session.Perms.Mode = level;
            session.Perms.WebGuard = settings.AiWebGuard;
            session.Perms.SetAutoAllows(settings.AutoAllowList);
            chat.SetFonts(settings.ChatFontSize, "Consolas");
            pump.Interval = 40;
            pump.Tick += delegate { Drain(); };
            pump.Start();
            UpdateEmptyState();
            UpdateModelChip();
            if (!Fresh) LoadLastChat();
        }

        public static bool Fresh;

        public void ShareModels(AiPanel other)
        {
            if (other == null || catalog == null) return;
            other.catalog = catalog;
            other.UpdateModelChip();
        }

        sealed class Draft
        {
            public string Text;
            public List<Attachment> Files;
        }

        static readonly Dictionary<string, Draft> drafts = new Dictionary<string, Draft>(StringComparer.OrdinalIgnoreCase);

        sealed class Undoable
        {
            public int Run;
            public RunChangeLog Log;
        }

        static readonly Dictionary<string, Undoable> undoables = new Dictionary<string, Undoable>();
        static readonly List<string> undoOrder = new List<string>();
        const int UndoKept = 40;

        static string KeepUndo(int run, RunChangeLog log)
        {
            string key = Guid.NewGuid().ToString("N");
            Undoable u = new Undoable();
            u.Run = run;
            u.Log = log;
            lock (undoables)
            {
                undoables[key] = u;
                undoOrder.Add(key);
                while (undoOrder.Count > UndoKept) { undoables.Remove(undoOrder[0]); undoOrder.RemoveAt(0); }
            }
            return key;
        }

        static void DropUndo(string key)
        {
            if (key == null) return;
            lock (undoables) { undoables.Remove(key); undoOrder.Remove(key); }
        }

        void MakeUndoable(ChatItem foot, int run, RunChangeLog log)
        {
            foot.RunId = run;
            foot.Changes = log;
            foot.ActionLabel = "Undo";
            ChatItem self = foot;
            foot.Action = delegate
            {
                if (running) { Notice("Stop the current task before undoing.", 1); return; }
                int reverted, kept;
                List<string> touched = log != null ? log.NetPaths() : new List<string>(), made = log != null ? log.CreatedFiles() : new List<string>();
                string summary = host.UndoRun(run, log, out reverted, out kept);
                if (reverted > 0) Undone(touched, made, kept > 0);
                self.Undone = true;
                self.UndoneText = kept == 0 ? null : reverted > 0 ? "Partly undone (" + kept + " kept)" : "Nothing undone (" + kept + " kept)";
                DropUndo(self.UndoKey);
                chat.Changed(self);
                if (!string.IsNullOrEmpty(summary)) Notice(summary, 0);
            };
        }

        void Undone(List<string> paths, List<string> made, bool partly)
        {
            List<string> back = new List<string>(), binned = new List<string>();
            foreach (string f in paths)
            {
                session.ReadFiles.Remove(f);
                if (made.Exists(delegate (string m) { return string.Equals(m, f, StringComparison.OrdinalIgnoreCase); })) binned.Add(f);
                else back.Add(f);
            }
            StringBuilder sb = new StringBuilder("[MinGent] The user pressed Undo on file changes you made earlier in this chat.");
            if (back.Count > 0) sb.Append(" These files are back to how they were before: ").Append(Listed(back)).Append('.');
            if (binned.Count > 0) sb.Append(" These files you created went to the Recycle Bin: ").Append(Listed(binned)).Append('.');
            if (partly) sb.Append(" Files that were changed again afterwards were left as they are.");
            sb.Append(" Read files again before you rely on what you remember of them.");
            session.UndoNote = sb.ToString();
        }

        static string Listed(List<string> files)
        {
            int shown = Math.Min(files.Count, 8);
            return string.Join(", ", files.GetRange(0, shown).ToArray()) + (files.Count > shown ? " and " + (files.Count - shown) + " more" : "");
        }

        void ReviveUndo(ChatItem foot, string key)
        {
            Undoable u;
            if (key == null || foot.Undone) return;
            lock (undoables) if (!undoables.TryGetValue(key, out u)) return;
            foot.UndoKey = key;
            MakeUndoable(foot, u.Run, u.Log);
        }

        string DraftKey { get { return temporary ? null : chatFile ?? ""; } }

        public void StashDraft()
        {
            string key = DraftKey;
            List<Attachment> files = composer.TakeAttachments();
            string text = composer.Text;
            composer.Text = "";
            if (key == null) return;
            if (text.Trim().Length == 0 && files.Count == 0) return;
            Draft d = new Draft();
            d.Text = text;
            d.Files = files;
            drafts[key] = d;
        }

        void RestoreDraft()
        {
            string key = DraftKey;
            Draft d;
            if (key == null || !drafts.TryGetValue(key, out d)) return;
            drafts.Remove(key);
            composer.Text = d.Text;
            foreach (Attachment a in d.Files) composer.Add(a);
            composer.MoveCaretToEnd();
        }

        public void StopFirst(string what, Action then)
        {
            WhenIdle(what, then);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { GeminiWeb.UsageChanged -= OnGeminiUsage; Dictation.Changed -= OnDictationState; StopHandsFree(); if (talkTimer != null) talkTimer.Dispose(); AbortDictation(); pump.Dispose(); tip.Dispose(); if (cancel != null) cancel.Cancel(); }
            base.Dispose(disposing);
        }

        DictationSession dictation;
        string dictBefore = "", dictAfter = "", dictShown;
        bool dictSend;

        void OnDictationState()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(delegate { if (!IsDisposed) composer.UpdateMicTimer(); })); } catch { }
        }

        bool handsFree, talkBarged;
        System.Windows.Forms.Timer talkTimer;
        DateTime talkActive = DateTime.UtcNow, talkHush = DateTime.MinValue;

        void ToggleReadAloud()
        {
            if (handsFree) { StopHandsFree(); SetReadAloud(false); return; }
            if (!settings.ReadAloud) { SetReadAloud(true); return; }
            if (composer.MicVisible && StartHandsFree()) return;
            SetReadAloud(false);
        }

        void SetReadAloud(bool on)
        {
            settings.ReadAloud = on;
            settings.Save();
            composer.SpeakOn = on;
            if (!on) ReadAloud.Stop();
        }

        bool StartHandsFree()
        {
            handsFree = true;
            composer.HandsFree = true;
            talkActive = DateTime.UtcNow;
            if (talkTimer == null)
            {
                talkTimer = new System.Windows.Forms.Timer();
                talkTimer.Interval = 100;
                talkTimer.Tick += delegate { TalkTick(); };
            }
            talkTimer.Start();
            if (dictation == null && !StartDictation(true)) { StopHandsFree(); return false; }
            TalkTurn();
            return true;
        }

        void StopHandsFree()
        {
            if (!handsFree) return;
            handsFree = false;
            composer.HandsFree = false;
            composer.SendRing = -1;
            if (talkTimer != null) talkTimer.Stop();
            DictationSession d = dictation;
            if (d != null)
            {
                d.Muted = false;
                d.Strict = false;
                if (!d.Stopping) d.Stop();
            }
            UpdateMic();
        }

        void TalkTurn()
        {
            if (!handsFree) return;
            talkHush = DateTime.UtcNow.AddMilliseconds(450);
            Cues.Play(true);
        }

        void TalkSay(string text)
        {
            if (handsFree && !string.IsNullOrEmpty(text)) ReadAloud.Speak(text);
        }

        void ClearComposer()
        {
            dictBefore = "";
            dictAfter = "";
            dictShown = null;
            composer.Text = "";
        }

        void TalkTick()
        {
            if (!handsFree) return;
            DictationSession d = dictation;
            bool speakingNow = ReadAloud.Speaking;
            if (d == null)
            {
                if (!speakingNow && !StartDictation(true)) StopHandsFree();
                return;
            }
            d.Strict = speakingNow && d.EchoFree;
            d.Muted = !d.EchoFree && (speakingNow || DateTime.UtcNow < talkHush);
            if (d.Stopping) return;
            string text = composer.Text.Trim();
            bool said = d.Text.Trim().Length > 0;
            int quiet = d.QuietMs;
            if (running || speakingNow || quiet < 1000 || said) talkActive = DateTime.UtcNow;
            if (!said || speakingNow || !d.Settled || quiet < 350 || text.Length == 0) composer.SendRing = -1;
            else
            {
                int wait = Talk.Unfinished(text) ? 3200 : 1600;
                composer.SendRing = Math.Min(1.0, (quiet - 350) / (double)(wait - 350));
                if (quiet >= wait) { TalkSend(); return; }
            }
            if ((DateTime.UtcNow - talkActive).TotalMinutes >= 5)
            {
                StopHandsFree();
                Notice("Hands-free switched off after 5 minutes of quiet. Click the speaker to start it again.", 0);
            }
        }

        void TalkSend()
        {
            DictationSession d = dictation;
            if (d == null) return;
            string said = d.Take().Trim();
            string text = composer.Text.Trim();
            composer.SendRing = -1;
            talkActive = DateTime.UtcNow;
            if (said.Length == 0 || Talk.Noise(said)) { ClearComposer(); return; }
            if (Talk.Off(said)) { ClearComposer(); StopHandsFree(); Cues.Play(false); return; }
            if (Talk.Stop(said)) { ClearComposer(); if (running) Stop(); else ReadAloud.Stop(); return; }
            ChatItem perm = running ? chat.PendingPermission() : null;
            if (perm != null)
            {
                ClearComposer();
                if (perm.Ask != null && perm.Ask.High) { TalkSay("This one needs a click on the screen."); return; }
                int choice = Talk.Decision(said);
                if (choice < 0) { TalkSay("Say yes or no."); return; }
                if (choice == 2 && (perm.Ask == null || !perm.Ask.AllowRemember)) choice = 1;
                chat.Resolve(perm, choice == 2 ? PermissionDecision.AllowAlways : choice == 1 ? PermissionDecision.Allow : PermissionDecision.Deny);
                Cues.Play(false);
                return;
            }
            ChatItem pq = chat.PendingQuestion();
            if (pq != null && pq.Question != null && pq.Question.Options.Count > 0 && !pq.Question.Wait)
            {
                int c = Talk.Choice(said, pq.Question.Options.Count);
                if (c >= 0) text = (c + 1).ToString(CultureInfo.InvariantCulture);
            }
            dictBefore = "";
            dictAfter = "";
            dictShown = null;
            composer.Text = text;
            Send();
            Cues.Play(false);
        }

        void BargeIn()
        {
            DictationSession d = dictation;
            if (!handsFree || d == null || !d.EchoFree || !ReadAloud.Speaking) return;
            talkBarged = true;
            ReadAloud.Stop();
        }

        static string PermissionWords(PermissionAsk a)
        {
            StringBuilder sb = new StringBuilder("MinGent needs your OK: ");
            sb.Append(a.Title.TrimEnd('.')).Append(". ");
            if (!string.IsNullOrEmpty(a.Reason)) sb.Append(a.Reason.Trim()).Append(' ');
            sb.Append(a.High ? "This one needs a click on the screen." : "Say yes or no.");
            return sb.ToString();
        }

        static string QuestionWords(UserQuestion q)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(q.Title.Trim());
            if (!string.IsNullOrEmpty(q.Detail)) sb.Append("\n\n").Append(q.Detail.Trim());
            if (q.Options.Count > 0 && !q.Wait)
            {
                sb.Append("\n\n");
                for (int i = 0; i < q.Options.Count; i++) sb.Append(i + 1).Append(". ").Append(q.Options[i].Trim()).Append('\n');
                sb.Append("\nSay a number, or answer in your own words.");
            }
            return sb.ToString();
        }

        void OnSpeechState()
        {
            OnUiThread(delegate
            {
                composer.Speaking = ReadAloud.Speaking;
                if (handsFree && !ReadAloud.Speaking && !running)
                {
                    if (!talkBarged) TalkTurn();
                    talkBarged = false;
                }
            });
        }

        void OnSpeechProblem(string msg)
        {
            OnUiThread(delegate { Notice(msg, 1); });
        }

        void SpeakAnswer()
        {
            if (!settings.ReadAloud) return;
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                ChatItem x = chat.Items[i];
                if (x.Kind == ChatKind.User) return;
                if (x.Kind != ChatKind.Assistant || x.Under != null || !x.Whole || x.Draft || x.Streaming || x.Text.Trim().Length == 0) continue;
                ReadAloud.Speak(x.Text);
                return;
            }
        }

        void ToggleDictation()
        {
            ReadAloud.Stop();
            if (dictation != null)
            {
                if (handsFree) StopHandsFree();
                if (dictation != null && !dictation.Stopping) dictation.Stop();
                UpdateMic();
                return;
            }
            StartDictation(false);
        }

        bool StartDictation(bool talk)
        {
            string err;
            DictationSession d = Dictation.Begin(out err);
            if (d == null) { Notice(err, 1); return false; }
            CueTextBox box = composer.Box;
            string t = box.Text;
            int at = Math.Max(0, Math.Min(t.Length, box.SelectionStart));
            int len = Math.Max(0, Math.Min(t.Length - at, box.SelectionLength));
            dictBefore = t.Substring(0, at);
            dictAfter = t.Substring(at + len);
            dictShown = null;
            dictSend = false;
            d.TextChanged += delegate (string text) { OnUiThread(delegate { if (dictation == d) ShowDictated(text); }); };
            d.Ended += delegate (string error) { OnUiThread(delegate { if (dictation == d) EndDictation(error); }); };
            d.Changed += delegate { OnUiThread(delegate { if (dictation == d) UpdateMic(); }); };
            d.SpeechStarted += delegate { OnUiThread(delegate { if (dictation == d) BargeIn(); }); };
            d.WantEchoFree = talk;
            dictation = d;
            err = d.Start();
            if (err != null)
            {
                dictation = null;
                Notice(err, 1);
                return false;
            }
            composer.Dictating = true;
            box.ReadOnly = true;
            UpdateMic();
            return true;
        }

        void OnUiThread(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch { }
        }

        void UpdateMic()
        {
            DictationSession d = dictation;
            composer.MicState = d == null ? 0 : d.Stopping ? 2 : 1;
        }

        void ShowDictated(string text)
        {
            CueTextBox box = composer.Box;
            if (dictShown != null && box.Text != dictShown) { AbortDictation(); return; }
            text = text ?? "";
            string a = text.Length > 0 && dictBefore.Length > 0 && !char.IsWhiteSpace(dictBefore[dictBefore.Length - 1]) ? " " : "";
            string b = text.Length > 0 && dictAfter.Length > 0 && !char.IsWhiteSpace(dictAfter[0]) ? " " : "";
            string head = dictBefore + a + text;
            box.Text = head + b + dictAfter;
            box.SelectionStart = head.Length;
            box.SelectionLength = 0;
            box.ScrollToCaret();
            dictShown = box.Text;
        }

        void EndDictation(string error)
        {
            dictation = null;
            composer.Dictating = false;
            composer.Box.ReadOnly = false;
            UpdateMic();
            if (error != null) Notice(error, 1);
            if (error != null && handsFree) StopHandsFree();
            composer.FocusInput();
            if (dictSend) { dictSend = false; Send(); }
        }

        void AbortDictation()
        {
            DictationSession d = dictation;
            if (d == null) return;
            dictation = null;
            d.Abort();
            dictSend = false;
            composer.Dictating = false;
            composer.Box.ReadOnly = false;
            UpdateMic();
        }

        void OnGeminiUsage()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(ShowGeminiUsage)); } catch { }
        }

        void ShowGeminiUsage()
        {
            if (IsDisposed) return;
            bool web = ModelRef().StartsWith(GeminiWeb.Provider + ":", StringComparison.Ordinal);
            composer.SetGeminiUsage(web ? GeminiWeb.LastUsage : null);
        }

        public TextBox InputTextBox { get { return composer.Box; } }
        public bool Running { get { return running; } }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct LastInput { public uint Size, Time; }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LastInput info);

        static int QuietMs()
        {
            try
            {
                LastInput li = new LastInput();
                li.Size = 8;
                return GetLastInputInfo(ref li) ? unchecked(Environment.TickCount - (int)li.Time) : int.MaxValue;
            }
            catch { return int.MaxValue; }
        }

        readonly System.Windows.Forms.Timer scheduleTimer = new System.Windows.Forms.Timer();
        List<ScheduledTask> scheduled;
        DateTime scheduledStamp;

        List<ScheduledTask> Scheduled()
        {
            DateTime stamp = DateTime.MinValue;
            try { if (File.Exists(Schedule.FilePath)) stamp = File.GetLastWriteTimeUtc(Schedule.FilePath); } catch { }
            if (scheduled == null || stamp != scheduledStamp)
            {
                scheduled = Schedule.Load();
                scheduledStamp = stamp;
            }
            return scheduled;
        }

        bool FreeForTask(bool away, int quietMs)
        {
            if (running || temporary || chat.Editing) return false;
            if (composer.Text.Trim().Length > 0 || composer.HasAttachments) return false;
            if (chat.PendingPermission() != null || chat.PendingQuestion() != null) return false;
            return away || quietMs >= (chat.Items.Count > 0 ? 300000 : 60000);
        }

        public bool CheckSchedule(DateTime now, bool away, int quietMs)
        {
            if (Program.Erased) return false;
            ScheduledTask t = Schedule.FirstDue(Scheduled(), now);
            if (t == null || !FreeForTask(away, quietMs)) return false;
            Schedule.Ran(t, now);
            Schedule.Save(scheduled);
            scheduled = null;
            if (!Visible) host.RevealAssistant();
            bool had = chatFile != null || chat.Items.Count > 0;
            StashDraft();
            SaveChat();
            ClearView(false, false);
            BrowserPane pane = host.Browser;
            if (had && (pane == null || !pane.UserIsUsing)) host.ResetBrowser();
            string folder = WorkFolders.Clean(t.Folder) ?? "";
            if (folder.Length > 0 && WorkFolders.Check(folder) != null)
            {
                NewChatFile(t.Name);
                titleSet = true;
                Notice("Scheduled task \"" + t.Name + "\" did not run, because MinGent can't work in its folder " + ShortPath(folder) + " right now. Settings > Scheduled has the folder.", 1);
                SaveChat();
                Changed();
                Attention(FindForm());
                return true;
            }
            if (folder.Length == 0)
            {
                folder = WorkFolders.TaskFolder(FilesRoot, t.Name);
                try { Directory.CreateDirectory(folder); } catch { }
            }
            chatFolder = folder;
            UpdateEmptyState();
            string when = Schedule.When(t);
            Notice("Scheduled task \"" + t.Name + "\": " + char.ToLowerInvariant(when[0]) + when.Substring(1) + ". Settings > Scheduled changes it or switches it off.", 0);
            StartRun(t.Prompt, null, null, null, null);
            chatTitle = TitleFrom(t.Name);
            titleSet = true;
            SaveChat();
            Changed();
            return true;
        }

        void ScheduleTick()
        {
            if (!InFront) return;
            Form f = FindForm();
            if (f == null || !f.Visible || !f.CanFocus) return;
            try { CheckSchedule(DateTime.Now, Form.ActiveForm == null, QuietMs()); } catch { }
        }

        public string ActiveChatPath { get { return chatFile; } }

        static int conversations;
        int conversation = ++conversations;
        readonly List<string> deletedChats = new List<string>();
        public event EventHandler NotesChatChanged;
        public event Action ChatLeft;
        public int Conversation { get { return conversation; } }
        public string NotesKey { get { return temporary ? "~temp:" + conversation.ToString(CultureInfo.InvariantCulture) : chatFile != null ? Path.GetFileName(chatFile) : "~new"; } }

        public bool HasChat(string name)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
            try { return File.Exists(Path.Combine(ChatDir, name)) || File.Exists(Path.Combine(ArchiveDir, name)); } catch { return false; }
        }

        public List<string> TakeDeletedChats()
        {
            List<string> l = new List<string>(deletedChats);
            deletedChats.Clear();
            return l;
        }

        void NotesChanged()
        {
            if (NotesChatChanged != null) NotesChatChanged(this, EventArgs.Empty);
        }
        public string ChatTitle { get { return chatTitle ?? ""; } }

        public void SetTheme(Theme t)
        {
            th = t;
            tip.Th = t;
            BackColor = t.Back;
            foreach (FlatButton b in new FlatButton[] { bTemp, bNotes, bBrowser, bMore, bClose }) b.SetTheme(t);
            slash.SetTheme(t);
            chat.SetTheme(t);
            todo.SetTheme(t);
            composer.SetTheme(t);
            Invalidate(true);
        }

        public void SetPanes(bool notes, bool browser)
        {
            bNotes.Lit = notes;
            bBrowser.Lit = browser;
            tip.SetToolTip(bNotes, (notes ? "Hide notes" : "Notes") + " (Ctrl+Shift+E)");
            tip.SetToolTip(bBrowser, (browser ? "Hide the browser" : "Browser") + " (Ctrl+Shift+B)");
            bNotes.Invalidate();
            bBrowser.Invalidate();
        }

        public void SetEditorFont(Font f)
        {
            if (f != null) chat.SetFonts(settings.ChatFontSize, f.FontFamily.Name);
        }

        public void ZoomChat(int dir) { chat.Zoom(dir); }

        public void FocusInput() { composer.FocusInput(); }

        public void SetContextLabel(string label) { composer.ContextLabel = label; UpdateEmptyState(); }

        public void WorkspaceChanged() { UpdateEmptyState(); }

        int HeaderH { get { return UI.S(48); } }

        bool EmptyLayout { get { return chat.Items.Count == 0 && !running; } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int w = Width, h = Height;
            int hh = HeaderH, b = UI.S(30), y0 = UI.S(6);
            int x = w - UI.S(12) - b;
            bClose.SetBounds(x, y0, b, b); x -= b + UI.S(10);
            bMore.SetBounds(x, y0, b, b); x -= b + UI.S(4);
            bBrowser.SetBounds(x, y0, b, b); x -= b + UI.S(4);
            bNotes.SetBounds(x, y0, b, b); x -= b + UI.S(4);
            bTemp.SetBounds(x, y0, b, b);
            bTemp.Visible = temporary || EmptyLayout;
            int pad = UI.S(16);
            int colW = Math.Max(UI.S(120), Math.Min(UI.S(760), w - pad * 2 - UI.S(6)));
            int colX = Math.Max(pad, (w - colW) / 2);
            chat.MaxContent = colW;
            int ch = composer.PreferredHeight(colW);
            if (EmptyLayout)
            {
                todo.Visible = false;
                int above = UI.S(170), below = UI.S(140);
                int top = Math.Max(hh + above, (h - ch - above - below) / 2 + above);
                top = Math.Min(top, Math.Max(hh + UI.S(10), h - pad - ch));
                chat.SetBounds(0, hh, w, Math.Max(UI.S(40), h - hh));
                composer.SetBounds(colX, top, colW, ch);
                chat.EmptyAnchor = new Rectangle(colX, top - hh, colW, ch);
                chat.Invalidate();
                PlaceSlash();
                return;
            }
            chat.EmptyAnchor = Rectangle.Empty;
            int y = h - pad - ch;
            composer.SetBounds(colX, y, colW, ch);
            if (todo.HasItems)
            {
                todo.Visible = true;
                todo.Room = Math.Max(0, (h - hh - ch) * 35 / 100);
                int th2 = todo.PreferredHeight;
                y -= th2 + UI.S(8);
                todo.SetBounds(colX, y, colW, th2);
            }
            else todo.Visible = false;
            chat.SetBounds(0, hh, w, Math.Max(UI.S(40), y - hh - UI.S(6)));
            PlaceSlash();
        }

        void PlaceSlash()
        {
            if (!slash.Visible) return;
            int sh = slash.PreferredHeight;
            int sw = Math.Min(composer.Width - UI.S(16), slash.PreferredWidth);
            int sy = composer.Top - sh - UI.S(6);
            if (sy < HeaderH) sy = composer.Bottom + UI.S(6);
            slash.SetBounds(composer.Left + UI.S(8), sy, Math.Max(UI.S(120), sw), sh);
            slash.BringToFront();
        }

        void UpdateSlash()
        {
            string t = composer.Text;
            bool cmd = t.Length >= 1 && t.Length <= 44 && t[0] == '/' && t.IndexOfAny(new char[] { ' ', '\n', '\r', '\t' }) < 0;
            if (!cmd) slashOff = false;
            if (!cmd || slashOff || !composer.Box.Focused || composer.HasAttachments) { HideSlash(); return; }
            string keep = slash.Visible && slash.Selected >= 0 && slash.Selected < slash.Items.Count ? slash.Items[slash.Selected].Name : null;
            slash.Items.Clear();
            foreach (SlashCommand c in SlashCommands.All)
            {
                if (!c.Name.StartsWith(t, StringComparison.OrdinalIgnoreCase)) continue;
                SlashItem it = new SlashItem();
                it.Name = c.Name;
                it.Detail = c.Detail;
                if (c.Name == "/compact" && (running || session.UserTurns() < 2)) it.Note = running ? "after the agent finishes" : "nothing to summarize yet";
                if (c.Name == "/temp" && temporary && chat.Items.Count == 0) it.Note = "this chat is already temporary";
                slash.Items.Add(it);
            }
            foreach (Skill sk in SlashSkills())
            {
                string name = "/" + sk.Name;
                if (slash.Items.Count >= 10) break;
                if (!name.StartsWith(t, StringComparison.OrdinalIgnoreCase) || slash.Items.Exists(delegate (SlashItem have) { return string.Equals(have.Name, name, StringComparison.OrdinalIgnoreCase); })) continue;
                SlashItem it = new SlashItem();
                it.Name = name;
                it.Detail = sk.About.Length > 0 ? sk.About : "Skill";
                slash.Items.Add(it);
            }
            if (slash.Items.Count == 0) { HideSlash(); return; }
            int sel = -1;
            for (int i = 0; i < slash.Items.Count; i++) if (slash.Items[i].Name == keep) sel = i;
            for (int i = 0; i < slash.Items.Count && sel < 0; i++) if (slash.Items[i].Note == null) sel = i;
            if (sel < 0) sel = 0;
            slash.Selected = sel;
            bool was = slash.Visible;
            slash.Visible = true;
            PlaceSlash();
            slash.Invalidate();
            if (!was) PerformLayout();
        }

        void HideSlash()
        {
            if (!slash.Visible) return;
            slash.Visible = false;
            slash.Items.Clear();
        }

        bool SlashKey(Keys k)
        {
            if (!slash.Visible || slash.Items.Count == 0) return false;
            switch (k)
            {
                case Keys.Up: slash.Step(-1); return true;
                case Keys.Down: slash.Step(1); return true;
                case Keys.Escape: slashOff = true; HideSlash(); return true;
                case Keys.Tab:
                    {
                        string name = slash.Items[Math.Max(0, slash.Selected)].Name;
                        composer.Text = name;
                        composer.MoveCaretToEnd();
                        return true;
                    }
                case Keys.Enter: RunSlash(slash.Selected); return true;
            }
            return false;
        }

        void RunSlash(int i)
        {
            if (i < 0 || i >= slash.Items.Count) return;
            string name = slash.Items[i].Name;
            HideSlash();
            composer.FocusInput();
            if (IsHandleCreated) BeginInvoke((MethodInvoker)delegate { Slash(name); });
            else Slash(name);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(th.Back)) g.FillRectangle(b, ClientRectangle);
            string title = temporary ? "Temporary chat" : "";
            string full = null;
            if (title.Length > 0)
            {
                int right = (bTemp.Visible ? bTemp.Left : bNotes.Left) - UI.S(12);
                int left = UI.S(20);
                int room = Math.Max(UI.S(20), right - left);
                using (Font f = new Font(UI.Font.FontFamily, UI.Font.Size * 1.04f, FontStyle.Regular))
                {
                    TextRenderer.DrawText(g, title, f, new Rectangle(left, UI.S(6), room, UI.S(30)), th.Fore,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    if (TextRenderer.MeasureText(g, title, f, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width > room) full = title;
                }
            }
            if (full != headerTip)
            {
                headerTip = full;
                tip.Hide(this);
                tip.SetToolTip(this, full);
            }
        }

        string headerTip;

        bool HasAnyModel()
        {
            if (catalog == null) return true;
            foreach (ModelEntry m in catalog.Models) if (m.Provider == "engine" ? Engine.Instance.Installed : true) return true;
            ProviderState ps = catalog.State("lmstudio");
            return ps != null && ps.Reachable;
        }

        string RejectedKey()
        {
            if (catalog == null) return null;
            foreach (KeyValuePair<string, ProviderState> p in catalog.States)
                if (p.Value != null && p.Value.NeedsKey && p.Value.Configured)
                {
                    switch (p.Key)
                    {
                        case "anthropic": return "Claude";
                        case "openai": return "OpenAI";
                        case "gemini": return "Gemini";
                        case "openrouter": return "OpenRouter";
                    }
                }
            return null;
        }

        public string ChatFolder { get { return chatFolder; } }

        public string OwnFolder { get { return ownFolder; } }

        string FilesRoot { get { return WorkFolders.Clean(settings.DefaultWorkspace) ?? settings.DefaultWorkspace; } }

        bool ElsewhereFolder { get { return chatFolder.Length > 0 && !WorkFolders.Same(chatFolder, ownFolder); } }

        public string WorkFolder(out bool isDefault)
        {
            if (ElsewhereFolder)
            {
                bool there;
                try { there = Directory.Exists(chatFolder); } catch { there = false; }
                if (there) { isDefault = false; return chatFolder; }
            }
            isDefault = true;
            return ownFolder.Length > 0 ? ownFolder : FilesRoot;
        }

        string NewOwnFolder(string title)
        {
            List<string> taken = WorkFolders.Kept(FilesRoot);
            lock (handedOut) taken.AddRange(handedOut);
            foreach (string dir in new string[] { ChatDir, ArchiveDir })
            {
                string[] files = new string[0];
                try { if (Directory.Exists(dir)) files = Directory.GetFiles(dir, "*.json"); } catch { }
                foreach (string f in files)
                {
                    DateTime w;
                    try { w = File.GetLastWriteTimeUtc(f); } catch { continue; }
                    string o = ReadOwn(f, w);
                    if (o.Length > 0) taken.Add(o);
                }
            }
            string folder = WorkFolders.Unique(FilesRoot, WorkFolders.SafeName(title), taken);
            lock (handedOut) handedOut.Add(folder);
            return folder;
        }

        void GiveOwnFolder(string title)
        {
            if (ownFolder.Length > 0) return;
            ownFolder = NewOwnFolder(title);
            if (chatFolder.Length == 0) chatFolder = ownFolder;
        }

        public bool SetChatFolder(string folder, bool note)
        {
            string f = string.IsNullOrEmpty(folder) ? ownFolder : WorkFolders.Clean(folder) ?? "";
            if (f.Length > 0 && !WorkFolders.Same(f, ownFolder))
            {
                string why = WorkFolders.Check(f);
                if (why != null)
                {
                    Alert.Show(FindForm(), th, why, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return false;
                }
            }
            if (string.Equals(f, chatFolder, StringComparison.OrdinalIgnoreCase)) return true;
            chatFolder = f;
            UpdateEmptyState();
            if (chat.Items.Count > 0)
            {
                if (note)
                {
                    bool def;
                    string now = WorkFolder(out def);
                    Notice(def ? "This chat works in its own folder again, " + ShortPath(now) + "." : "This chat now works in " + ShortPath(now) + ".", 0);
                    chat.ScrollToEnd();
                }
                SaveChat();
            }
            Changed();
            return true;
        }

        void ChooseFolder()
        {
            string start = ElsewhereFolder ? chatFolder : "";
            if (start.Length == 0) { try { start = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } catch { } }
            string picked = FolderPicker.Pick(FindForm(), "Work in a folder", "Choose the folder this chat works in. The agent changes files in it without asking each time in Auto.", start);
            if (string.IsNullOrEmpty(picked)) return;
            SetChatFolder(picked, true);
        }

        void OpenWorkFolder()
        {
            bool d;
            string ws = WorkFolder(out d);
            try { Directory.CreateDirectory(ws); System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), "\"" + ws + "\""); } catch { }
        }

        void UpdateEmptyState()
        {
            chat.EmptyTitle = temporary ? "Temporary chat" : "What should we work on?";
            chat.EmptyActions.Clear();
            string where = "";
            bool def = true;
            try { where = WorkFolder(out def); } catch { }
            if (!HasAnyModel())
            {
                chat.EmptyTitle = "Let's get you a model";
                chat.EmptyActions.Add(new KeyValuePair<string, Action>("Download a free model", delegate { host.ShowModelLibrary(); }));
                chat.EmptyActions.Add(new KeyValuePair<string, Action>("Use a cloud model", delegate { host.ShowSettings("Cloud models"); }));
                chat.EmptyText = "Models from the library run on this PC, so nothing leaves it. With an API key, models from Claude, OpenAI, Gemini or OpenRouter work too.";
                string refused = RejectedKey();
                if (refused != null)
                {
                    chat.EmptyTitle = "Your " + refused + " key was not accepted";
                    chat.EmptyActions.Clear();
                    chat.EmptyActions.Add(new KeyValuePair<string, Action>("Check the key", delegate { host.ShowSettings("Cloud models"); }));
                    chat.EmptyActions.Add(new KeyValuePair<string, Action>("Download a free model", delegate { host.ShowModelLibrary(); }));
                    chat.EmptyText = refused + " rejected the saved API key, so its models can't be used. A key stops working when it is deleted, runs out or expires.";
                }
            }
            else
            {
                string folder = where.Length > 0 ? ShortPath(where) : "";
                if (temporary)
                {
                    chat.EmptyText = "Not saved to your chats, and memory stays off. It's gone, with the files it makes in its folder, when you start a new chat or close MinGent.";
                    chat.Invalidate();
                    return;
                }
                chat.EmptyText = (folder.Length > 0 ? (def ? "Works in its own folder in " + ShortPath(FilesRoot) : "Works in " + folder) + "  \u00B7  " : "") +
                                 (composer.Plan ? "Plans first: researches, then waits for you to approve a plan" :
                                  level == "full" ? "Full auto: asks nothing" : level == "auto" ? "Auto: acts without asking, except for risky steps" : "Asks before it runs commands or changes things");
            }
            chat.Invalidate();
        }

        static string ShortPath(string p)
        {
            try
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\');
                if (home.Length > 3 && p.StartsWith(home, StringComparison.OrdinalIgnoreCase)) return "~" + p.Substring(home.Length);
            }
            catch { }
            return p;
        }

        void UseStarter(string text)
        {
            composer.Text = text;
            composer.FocusInput();
            int a = text.IndexOf('['), b = a >= 0 ? text.IndexOf(']', a) : -1;
            if (a >= 0 && b > a) composer.Box.Select(a, b - a + 1);
            else composer.MoveCaretToEnd();
        }

        void SetPlan(bool on)
        {
            if (composer.Plan != on) composer.Plan = on;
            session.Perms.Planning = on;
            UpdateEmptyState();
            if (on && !settings.AiPlanExplained)
            {
                settings.AiPlanExplained = true;
                settings.Save();
                Notice("Plan is on: the agent researches, then shows you a plan before it changes anything. With Plan off, it decides by itself when a task needs one. Shift+Tab turns Plan on or off.", 0);
            }
        }

        string level = "ask";
        public bool FullAuto { get { return level == "full"; } }

        void SetAuto(bool on) { SetLevel(on ? "auto" : "ask"); }

        const string LocalFullAutoNote = "With a local model this is riskier: smaller models make more mistakes and are easier for a web page to trick. A cloud model such as Claude, GPT or Gemini is the safer choice.";

        bool LocalModelPicked()
        {
            ModelEntry m = SelectedEntry();
            if (m != null) return !m.Cloud;
            string r = settings.AiModel ?? "";
            int c = r.IndexOf(':');
            string p = c > 0 ? r.Substring(0, c) : "";
            return p == "engine" || p == "lmstudio" || (p == "custom" && Http.IsLoopback(settings.CustomUrl ?? ""));
        }

        public void SetFullAuto(bool on)
        {
            if (on) SetLevel("full");
            else if (level == "full") SetLevel("auto");
        }

        void SetLevel(string lv)
        {
            if (lv != "auto" && lv != "full") lv = "ask";
            if (lv == "full" && level != "full" && !settings.AiFullExplained)
            {
                Form f = FindForm();
                bool yes = Alert.Confirm(f, th, (LocalModelPicked() ? LocalFullAutoNote + "\n\n" : "") + SettingsDialog.FullAutoWarning, Program.AppName, "Turn on Full auto", true);
                if (!yes) { composer.Level = level; return; }
                settings.AiFullExplained = true;
            }
            string was = level;
            level = lv;
            composer.Level = lv;
            settings.AiMode = lv == "ask" ? "ask" : "auto";
            session.Perms.Mode = lv;
            settings.Save();
            UpdateEmptyState();
            if (lv == "auto" && was == "ask" && !settings.AiAutoExplained)
            {
                settings.AiAutoExplained = true;
                settings.Save();
                Notice("Auto is on: the agent edits files, runs commands and browses without asking. It still asks before risky steps like installing software, wide deletes, system changes, passwords and payments" +
                       (settings.AiWebGuard ? ", and before commands that could change things once it has read web content" : "") + ". You choose what Auto asks before in Settings > Safety, and Undo under a reply reverts file changes.", 0);
            }
            if (lv == "full" && was != "full")
                Notice("Full auto is on: the agent asks nothing. Click the red switch to turn it off; it also turns back into your Auto choice when MinGent closes." + (LocalModelPicked() ? " " + LocalFullAutoNote : ""), 2);
            ChatItem pending = chat.PendingPermission();
            if (pending == null || lv == "ask" || pending.Ask.EvenInFull) return;
            if (lv == "full") { chat.Resolve(pending, pending.Ask.Never ? PermissionDecision.Deny : PermissionDecision.Allow); return; }
            if (session.Perms.AutoWouldAllow(pending.Ask)) chat.Resolve(pending, PermissionDecision.Allow);
        }

        void Notice(string text, int level)
        {
            ChatItem it = new ChatItem();
            it.Kind = ChatKind.Notice;
            it.Text = text;
            it.Level = level & 3;
            if ((level & AgentSession.AfterDraft) != 0) it.Draft = true;
            if ((level & AgentSession.AfterDraft) != 0)
                for (int i = chat.Items.Count - 1; i >= 0; i--)
                {
                    ChatItem x = chat.Items[i];
                    if (x.Kind == ChatKind.User || x.Kind == ChatKind.Tool || x.Kind == ChatKind.Thinking || x.Kind == ChatKind.Activity) break;
                    if (x.Kind != ChatKind.Assistant || x.Streaming || x.Text.Trim().Length == 0) continue;
                    if (x.Surfaced) break;
                    x.Draft = true;
                    it.Draft = true;
                    chat.Changed(x);
                    break;
                }
            chat.Add(it);
        }

        int WorkAfter(int at)
        {
            int to = -1;
            for (int i = at + 1; i < chat.Items.Count; i++)
            {
                ChatItem x = chat.Items[i];
                if (x.Kind == ChatKind.Tool || x.Kind == ChatKind.Thinking || x.Under != null || (x.Kind == ChatKind.Notice && x.Draft)) to = i;
            }
            return to;
        }

        static readonly System.Text.RegularExpressions.Regex BareDone = new System.Text.RegularExpressions.Regex(@"^(?:(?:the|task|work|it|its|it's|is|has|been|all|now|fully|everything|i|i'm|am|done|finished|complete|completed|set|that's|that|ok|okay|great|here|you|go|let|me|know|if|need|anything|else|any|more|changes|want|help|and|of|with|further|questions)\b[\s.!,]*)+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        static bool Bare(string text)
        {
            string t = (text ?? "").Trim();
            return t.Length <= 80 && BareDone.IsMatch(t);
        }

        void PromoteAnswer() { Promote(false); }

        void Promote(bool earlier)
        {
            ChatItem fin = null, beside = null;
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                ChatItem x = chat.Items[i];
                if (x.Kind == ChatKind.User || x.Kind == ChatKind.Question || ChatView.AskCard(x)) return;
                if (x.Kind != ChatKind.Assistant || x.Under != null || x.Text.Trim().Length == 0) continue;
                if (fin == null)
                {
                    if (!x.Whole || x.Streaming || (earlier && (x.Draft || !Bare(x.Text)))) return;
                    fin = x;
                    continue;
                }
                if (x.Whole)
                {
                    if (earlier && x.Draft && Bare(x.Text)) continue;
                    return;
                }
                if (x.Text.Trim().Length < 100 || (earlier && (!ChatView.Substantial(x.Text) || RunCoach.Announces(x.Text.Trim()))))
                {
                    if (earlier) continue;
                    return;
                }
                beside = x;
                break;
            }
            if (fin == null || beside == null) return;
            string last = fin.Text.Trim();
            if (!Bare(last)) beside.Text = beside.Text.TrimEnd() + "\n\n" + last;
            chat.Items.Remove(beside);
            chat.Items.Insert(chat.Items.IndexOf(fin) + 1, beside);
            chat.Items.Remove(fin);
            beside.Draft = false;
            beside.Whole = true;
            chat.Changed(beside);
        }

        void KeepAnAnswer() { KeepAnAnswer(false); }

        void KeepAnAnswer(bool trailing)
        {
            ChatItem draft = null;
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                ChatItem x = chat.Items[i];
                if (x.Kind == ChatKind.User && !x.MidRun) break;
                if (x.Kind != ChatKind.Assistant || x.Text.Trim().Length == 0) continue;
                if (x.Whole && StatusWords.StatusOnly(x.Text)) continue;
                if (!x.Draft) return;
                if (WorkAfter(i) > i)
                {
                    if (trailing) return;
                    if (!x.Whole) continue;
                }
                draft = x;
                break;
            }
            if (draft == null && !trailing)
                for (int i = chat.Items.Count - 1; i >= 0; i--)
                {
                    ChatItem x = chat.Items[i];
                    if (x.Kind == ChatKind.User || x.Kind == ChatKind.Question || ChatView.AskCard(x)) break;
                    if (x.Kind != ChatKind.Assistant || x.Under != null || !x.Draft || !ChatView.Substantial(x.Text) || RunCoach.Announces(x.Text.Trim())) continue;
                    draft = x;
                    draft.Whole = true;
                    break;
                }
            if (draft == null) return;
            int at = chat.Items.IndexOf(draft), to = WorkAfter(at), from = at;
            while (from > 0 && chat.Items[from - 1].Kind == ChatKind.Assistant && chat.Items[from - 1].Draft && chat.Items[from - 1].Whole) from--;
            List<ChatItem> parts = chat.Items.GetRange(from, at - from + 1);
            foreach (ChatItem x in parts) x.Draft = false;
            if (to > at)
            {
                chat.Items.RemoveRange(from, parts.Count);
                chat.Items.InsertRange(to - parts.Count + 1, parts);
            }
            chat.Changed(draft);
        }

        public void RefreshConnection(bool force)
        {
            if (refreshing) return;
            if (!force && (DateTime.UtcNow - lastRefresh).TotalSeconds < 20) return;
            refreshing = true;
            lastRefresh = DateTime.UtcNow;
            ProviderKeys k = GetKeys();
            Thread t = new Thread(delegate ()
            {
                CatalogSnapshot snap = null;
                try { snap = ModelCatalog.Refresh(k, true, new CancelToken()); } catch { }
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        refreshing = false;
                        if (snap != null) catalog = snap;
                        UpdateModelChip();
                        if (modelMenu != null && !modelMenu.IsDisposed && modelMenu.Visible)
                        {
                            FillModelMenu(modelMenu);
                            modelMenu.Show(modelChip, new Point(0, -UI.S(4)), ToolStripDropDownDirection.AboveRight);
                        }
                    }));
                }
                catch { refreshing = false; }
            });
            t.IsBackground = true;
            t.Start();
        }

        ProviderKeys GetKeys()
        {
            ProviderKeys k = new ProviderKeys();
            k.Anthropic = Secret.Unprotect(settings.KeyAnthropic);
            k.OpenAi = Secret.Unprotect(settings.KeyOpenAi);
            k.Gemini = Secret.Unprotect(settings.KeyGemini);
            k.OpenRouter = Secret.Unprotect(settings.KeyOpenRouter);
            k.Custom = Secret.Unprotect(settings.KeyCustom);
            k.LmStudioToken = Secret.Unprotect(settings.KeyLmStudio);
            SecretWatch.Set(k.Anthropic, k.OpenAi, k.Gemini, k.OpenRouter, k.Custom, k.LmStudioToken);
            k.CustomUrl = settings.CustomUrl;
            k.CustomModel = settings.CustomModel;
            k.LmLoadContext = settings.LmContext;
            k.EngineContext = settings.EngineContext;
            k.GeminiWeb = settings.GeminiWeb;
            return k;
        }

        static string AutoRef(CatalogSnapshot snap)
        {
            if (snap == null) return "";
            if (Engine.Instance.Installed)
            {
                ModelEntry first = null;
                foreach (ModelEntry e in snap.Models)
                {
                    if (e.Provider != "engine") continue;
                    if (e.Loaded) return e.Ref;
                    if (first == null) first = e;
                }
                if (first != null) return first.Ref;
            }
            ProviderState ps = snap.State("lmstudio");
            if (ps != null && ps.Reachable && !ps.NeedsKey)
                foreach (ModelEntry e in snap.Models) if (e.Provider == "lmstudio") return "lmstudio:";
            foreach (ModelEntry e in snap.Models) if (e.Provider == "anthropic") return e.Ref;
            foreach (ModelEntry e in snap.Models) if (e.Provider == "openai") return e.Ref;
            foreach (ModelEntry e in snap.Models) if (e.Provider == "gemini") return e.Ref;
            foreach (ModelEntry e in snap.Models) if (e.Provider == "openrouter") return e.Ref;
            foreach (ModelEntry e in snap.Models) if (e.Provider == "custom") return e.Ref;
            return "";
        }

        string ModelRef()
        {
            string r = settings.AiModel ?? "";
            return r.Length > 0 ? r : AutoRef(catalog);
        }

        ModelEntry SelectedEntry()
        {
            if (catalog == null) return null;
            string r = ModelRef();
            if (r.Length == 0) return null;
            return catalog.Find(r);
        }

        void UpdateModelChip()
        {
            string r = ModelRef();
            string provider = r.IndexOf(':') > 0 ? r.Substring(0, r.IndexOf(':')) : "";
            ModelEntry m = SelectedEntry();
            string name;
            int state;
            if (catalog == null && r.Length == 0) { name = "Looking for models"; state = 0; }
            else if (r.Length == 0) { name = "Choose a model"; state = 2; }
            else if (m != null)
            {
                name = m.Display;
                state = m.Loaded || m.Cloud ? 1 : 0;
            }
            else if (provider == "lmstudio" && r == "lmstudio:")
            {
                ProviderState ps = catalog != null ? catalog.State("lmstudio") : null;
                name = ps == null ? "LM Studio" : ps.Reachable ? "LM Studio (no model loaded)" : "LM Studio (not running)";
                state = ps == null ? 0 : ps.Reachable ? 0 : 2;
            }
            else
            {
                int c = r.IndexOf(':');
                string id = c >= 0 ? r.Substring(c + 1) : r;
                name = provider == "engine" ? Path.GetFileNameWithoutExtension(id) : id;
                state = catalog == null ? 0 : 2;
            }
            modelChip.Set(name, "", state);
            ShowGeminiUsage();
            composer.EffortText = EffortLabel();
            composer.ShowEffort = EffortOptions().Count > 0;
            composer.PerformLayout();
            composer.Invalidate();
            UpdateEmptyState();
            PerformLayout();
        }

        List<string> EffortOptions() { return EffortOptionsFor(SelectedEntry()); }

        List<string> EffortOptionsFor(ModelEntry m)
        {
            List<string> opts = new List<string>();
            if (m == null || m.ReasoningOptions == null) return opts;
            foreach (string o in m.ReasoningOptions) if (!opts.Contains(o)) opts.Add(o);
            if (m.Provider == "lmstudio" || m.Provider == "custom" || m.Provider == "gemini" || m.Provider == "openrouter")
            {
                List<string> learned = OpenAiChatBackend.Learned(m.Id);
                if (learned != null && learned.Count > 0)
                {
                    bool off = opts.Contains("off");
                    opts.Clear();
                    if (off && !learned.Contains("none")) opts.Add("off");
                    foreach (string v in new string[] { "none", "minimal", "low", "medium", "high", "xhigh", "max" })
                        if (learned.Contains(v)) opts.Add(v == "none" ? "off" : v);
                }
            }
            if (m.Provider == "anthropic" && m.EffortLevels != null && m.EffortLevels.Count > 0) { opts.Clear(); opts.AddRange(m.EffortLevels); }
            if (m.Provider == "anthropic" && (m.AnthropicDisable || m.AnthropicBetweenTools) && !opts.Contains("off")) opts.Insert(0, "off");
            return opts;
        }

        string CurrentEffort() { return EffectiveEffort(SelectedEntry()); }

        string EffectiveEffort(ModelEntry m)
        {
            List<string> opts = EffortOptionsFor(m);
            if (opts.Count == 0) return null;
            string e = settings.AiEffort ?? "";
            if (opts.Contains(e)) return e;
            if (e.Length > 0)
            {
                string near = EffortLevels.Nearest(e, opts);
                if (near != null) return near;
            }
            if (m != null && (m.BudgetThinking || m.Provider == "anthropic") && opts.Contains("high")) return "high";
            return EffortLevels.Nearest("medium", opts) ?? opts[opts.Count - 1];
        }

        string EffortLabel()
        {
            string e = CurrentEffort();
            if (e == null) return "";
            if (e == "on") return "Thinking";
            if (e == "off" || e == "none") return "No thinking";
            return "Thinking " + EffortLevels.Name(e).ToLowerInvariant();
        }

        void ShowEffortMenu()
        {
            List<string> opts = EffortOptions();
            if (opts.Count == 0) return;
            ContextMenuStrip m = Menus.Create(th);
            string cur = CurrentEffort();
            m.Items.Add(Menus.Header("How much the model thinks before answering", th));
            ModelEntry sel = SelectedEntry();
            bool budget = sel != null && sel.BudgetThinking;
            foreach (string o in opts)
            {
                string v = o;
                string label = EffortLevels.Name(o);
                string detail = o == "off" ? "fastest" : "";
                if (budget && o != "off")
                {
                    int tokens = OpenAiChatBackend.ThinkingBudget(o, sel.Context);
                    detail = tokens > 0 ? "up to " + (tokens >= 1024 ? (tokens / 1024) + "K" : tokens.ToString()) + " tokens" : "no limit";
                }
                m.Items.Add(Menus.Detail(label, detail, o == cur, delegate { settings.AiEffort = v; settings.Save(); UpdateModelChip(); }));
            }
            m.Closed += delegate { BeginInvoke(new Action(delegate { m.Dispose(); })); };
            m.Show(composer, composer.EffortAnchor, ToolStripDropDownDirection.AboveRight);
            composer.Invalidate();
        }

        void ShowModelMenu()
        {
            ContextMenuStrip m = Menus.Create(th);
            RefreshConnection(true);
            FillModelMenu(m);
            modelMenu = m;
            m.Closed += delegate { BeginInvoke(new Action(delegate { if (modelMenu == m) modelMenu = null; m.Dispose(); })); };
            m.Show(modelChip, new Point(0, -UI.S(4)), ToolStripDropDownDirection.AboveRight);
        }

        void FillModelMenu(ContextMenuStrip m)
        {
            m.SuspendLayout();
            m.Items.Clear();
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            if (catalog == null) m.Items.Add(Menus.Header("Looking for models...", th));
            else
            {
                string cur = ModelRef();
                bool custom = !string.IsNullOrEmpty(settings.CustomUrl);
                bool lm = cur.StartsWith("lmstudio:", StringComparison.Ordinal) || catalog.Models.Exists(delegate (ModelEntry x) { return x.Provider == "lmstudio"; }) || ModelCatalog.LmStudioInstalled();
                bool router = cur.StartsWith("openrouter:", StringComparison.Ordinal) || !string.IsNullOrEmpty(settings.KeyOpenRouter);
                bool web = settings.GeminiWeb || cur.StartsWith(GeminiWeb.Provider + ":", StringComparison.Ordinal);
                int sections = 4 + (lm ? 1 : 0) + (router ? 1 : 0) + (custom ? 1 : 0) + (web ? 1 : 0), filled = 0;
                foreach (string p in new string[] { "engine", "lmstudio", "anthropic", "openai", "gemini", "openrouter", GeminiWeb.Provider, "custom" })
                    foreach (ModelEntry e in catalog.Models) if (e.Provider == p) { filled++; break; }
                int rows = (wa.Height - UI.S(120)) / UI.S(28) - sections * 2 - 4;
                int cap = Math.Max(4, Math.Min(40, rows / Math.Max(1, filled)));
                AddProviderSection(m, "engine", "On this PC (built-in engine)", cur, cap);
                if (lm) AddProviderSection(m, "lmstudio", "LM Studio", cur, cap);
                AddProviderSection(m, "anthropic", "Claude (Anthropic API)", cur, cap);
                AddProviderSection(m, "openai", "OpenAI API", cur, cap);
                AddProviderSection(m, "gemini", "Gemini (Google AI)", cur, cap);
                if (router) AddProviderSection(m, "openrouter", "OpenRouter", cur, cap);
                if (web) AddProviderSection(m, GeminiWeb.Provider, GeminiWeb.Title, cur, cap);
                if (custom) AddProviderSection(m, "custom", "Custom server", cur, cap);
            }
            m.Items.Add(new ToolStripSeparator());
            EngineRelease upd = EngineUpdates.Available;
            if (upd != null) m.Items.Add(Menus.Item("Update llama.cpp to " + upd.Version + "...", false, delegate { host.ShowModelLibrary(); }));
            m.Items.Add(Menus.Item("Download or manage models...", false, delegate { host.ShowModelLibrary(); }));
            m.Items.Add(Menus.Item("API keys and model settings...", false, delegate { host.ShowSettings("Cloud models"); }));
            ToolStripMenuItem again = Menus.Item(refreshing ? "Checking for models..." : "Refresh", false, delegate { RefreshConnection(true); });
            again.Enabled = !refreshing;
            m.Items.Add(again);
            m.MaximumSize = new Size(wa.Width - UI.S(40), wa.Height - UI.S(40));
            m.ResumeLayout();
        }

        void AddProviderSection(ContextMenuStrip m, string provider, string title, string cur, int cap)
        {
            ProviderState ps = catalog.State(provider);
            List<ModelEntry> list = new List<ModelEntry>();
            foreach (ModelEntry e in catalog.Models) if (e.Provider == provider) list.Add(e);
            if (m.Items.Count > 0) m.Items.Add(new ToolStripSeparator());
            bool helper = provider == GeminiWeb.Provider;
            bool keyless = ModelEntry.IsCloud(provider) && !helper && list.Count == 0 && catalog.State(provider).Configured == false;
            string status = keyless ? "" : ps.Status;
            bool showStatus = status.Length > 0 && (list.Count == 0 || provider == "lmstudio" || (helper && status != "Connected"));
            bool shortStatus = showStatus && status.Length <= 30 && status.IndexOf(" - ", StringComparison.Ordinal) < 0;
            m.Items.Add(Menus.Header(title, shortStatus ? status : "", th));
            if (showStatus && !shortStatus) m.Items.Add(Menus.Hint(status, th));
            if (provider == "lmstudio" && ps.Reachable)
            {
                ModelEntry loaded = catalog.Find("lmstudio:");
                ToolStripMenuItem auto = Menus.Item("Use the model loaded in LM Studio" + (loaded != null ? " (" + loaded.Display + ")" : ""), cur == "lmstudio:", delegate { Choose("lmstudio:"); });
                m.Items.Add(auto);
            }
            List<ModelEntry> shown = list;
            if (list.Count > cap)
            {
                shown = list.GetRange(0, cap - 1);
                ModelEntry picked = list.Find(delegate (ModelEntry x) { return string.Equals(cur, x.Ref, StringComparison.OrdinalIgnoreCase); });
                shown.Add(picked != null && !shown.Contains(picked) ? picked : list[cap - 1]);
            }
            foreach (ModelEntry e in shown)
            {
                ModelEntry entry = e;
                ToolStripMenuItem mi = Menus.Detail(e.Display, ModelDetail(e), string.Equals(cur, e.Ref, StringComparison.OrdinalIgnoreCase), delegate { Choose(entry.Ref); });
                if (!e.ToolUse) mi.ToolTipText = "This model was not trained for tool use, so it may handle tasks poorly.";
                m.Items.Add(mi);
            }
            if (shown.Count < list.Count)
            {
                List<ModelEntry> all = list;
                m.Items.Add(Menus.Item("All " + list.Count + " models...", false, delegate { BeginInvoke(new Action(delegate { ShowAllModels(all, cur); })); }));
            }
            if (helper)
            {
                if (!ps.Configured) m.Items.Add(Menus.Item("Set up the helper...", false, delegate { host.ShowSettings("Cloud models"); }));
            }
            else if (list.Count == 0)
            {
                if (ModelEntry.IsCloud(provider))
                    m.Items.Add(Menus.Item(ps.NeedsKey ? "Check the API key..." : ps.Configured ? "API key settings..." : "Add an API key...", false, delegate { host.ShowSettings("Cloud models"); }));
                else if (provider == "engine")
                    m.Items.Add(Menus.Item(Engine.Instance.Installed ? "Download a model..." : "Set up the built-in engine...", false, delegate { host.ShowModelLibrary(); }));
            }
        }

        List<Skill> slashSkills;
        int slashSkillsAt;

        List<Skill> SlashSkills()
        {
            if (slashSkills == null || unchecked(Environment.TickCount - slashSkillsAt) > 3000)
            {
                slashSkills = Skills.Load(Skills.Folder(settings.DefaultWorkspace));
                slashSkillsAt = Environment.TickCount;
            }
            return slashSkills;
        }

        Skill SkillNamed(string slashName)
        {
            foreach (Skill sk in SlashSkills())
                if (string.Equals("/" + sk.Name, slashName, StringComparison.OrdinalIgnoreCase)) return sk;
            return null;
        }

        void NewSkill()
        {
            string err;
            string path = Skills.Create(Skills.Folder(settings.DefaultWorkspace), out err);
            slashSkills = null;
            if (path != null) host.OpenLink(path);
            else Notice(err, 2);
        }

        static string ModelDetail(ModelEntry e)
        {
            return e.Detail + (e.Provider == "lmstudio" && e.Loaded ? (e.Detail.Length > 0 ? "  \u00B7  " : "") + "loaded" : "");
        }

        void ShowAllModels(List<ModelEntry> list, string cur)
        {
            List<Choice> items = new List<Choice>();
            int sel = -1;
            for (int i = 0; i < list.Count; i++)
            {
                Choice c = new Choice();
                c.Title = list[i].Display;
                c.Note = ModelDetail(list[i]);
                items.Add(c);
                if (string.Equals(cur, list[i].Ref, StringComparison.OrdinalIgnoreCase)) sel = i;
            }
            ChoicePopup p = new ChoicePopup(th, items, sel, false, UI.S(300));
            if (list.Count > 12) p.MakeFilterable(UI.S(420));
            p.Picked += delegate (int i) { if (i >= 0 && i < list.Count) Choose(list[i].Ref); };
            p.Closed += delegate { BeginInvoke(new Action(delegate { p.Dispose(); })); };
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            p.LimitHeight(Math.Min(UI.S(520), wa.Height - UI.S(120)));
            p.Show(modelChip, new Point(0, -UI.S(4)), ToolStripDropDownDirection.AboveRight);
        }

        void Choose(string modelRef)
        {
            bool wasLocal = LocalModelPicked();
            settings.AiModel = modelRef;
            settings.Save();
            UpdateModelChip();
            if (running)
            {
                ModelEntry picked = catalog == null ? null : catalog.Find(modelRef);
                Notice("The agent finishes this task with the model it started with, then " + (picked != null ? picked.Display : "the new model") + " takes over.", 0);
            }
            if (level == "full" && !wasLocal && LocalModelPicked()) Notice("Full auto is still on. " + LocalFullAutoNote, 2);
            if (modelRef.StartsWith("lmstudio:") && modelRef.Length > 9)
            {
                ModelEntry e = catalog == null ? null : catalog.Find(modelRef);
                if (e != null && !e.Loaded) Notice(e.Display + " will be loaded in LM Studio when you send a message.", 0);
            }
        }

        string PrepareModel(CancelToken ct, Action<string> progress, out ModelEntry model, out LlmBackend be)
        {
            model = null;
            be = null;
            ProviderKeys k = GetKeys();
            string r = settings.AiModel ?? "";
            CatalogSnapshot snap = catalog;
            if (r.Length == 0)
            {
                progress("Looking for models");
                snap = ModelCatalog.Refresh(k, true, ct);
                CatalogSnapshot s1 = snap;
                try { BeginInvoke(new Action(delegate { catalog = s1; UpdateModelChip(); })); } catch { }
                if (ct.IsCancelled) return "stopped";
                r = AutoRef(snap);
                if (r.Length == 0)
                    return Engine.Instance.Installed
                        ? "No model is set up yet. Download one from the model library, or add an API key in Settings."
                        : "No model is set up yet. Download a free model from the model library, or add an API key in Settings.";
            }
            string provider = r.Substring(0, r.IndexOf(':') > 0 ? r.IndexOf(':') : r.Length);
            bool cloud = ModelEntry.IsCloud(provider);
            if (snap == null || (DateTime.UtcNow - snap.When).TotalSeconds > 8 || provider == "lmstudio" || provider == "engine")
            {
                progress("Connecting to " + ModelEntry.ProviderTitle(provider));
                snap = ModelCatalog.Refresh(k, cloud || provider == "custom", ct);
                CatalogSnapshot s2 = snap;
                try { BeginInvoke(new Action(delegate { catalog = s2; UpdateModelChip(); })); } catch { }
            }
            if (ct.IsCancelled) return "stopped";
            if (provider == GeminiWeb.Provider)
            {
                string wait = GeminiWeb.WaitReady(progress, ct);
                if (wait != null) return wait;
                if (snap.Find(r) == null || !snap.State(provider).Reachable)
                {
                    progress("Asking Gemini which models your account has");
                    snap = ModelCatalog.Refresh(k, true, ct);
                    CatalogSnapshot s4 = snap;
                    try { BeginInvoke(new Action(delegate { catalog = s4; UpdateModelChip(); })); } catch { }
                    if (ct.IsCancelled) return "stopped";
                }
                ModelEntry web = snap.Find(r);
                if (web == null)
                {
                    ProviderState ws = snap.State(provider);
                    return !string.IsNullOrEmpty(ws.Error) ? ws.Error : "Your Gemini account does not list that model right now. Pick another one in the model menu.";
                }
                model = web;
                be = ModelCatalog.CreateBackend(web, k, null);
                return null;
            }
            ProviderState ps = snap.State(provider);
            if (provider == "lmstudio")
            {
                if (!ps.Reachable)
                    return "LM Studio's server isn't running. Start it in LM Studio's Developer tab, or pick another model.";
                if (ps.NeedsKey) return "LM Studio asks for an API token. Add it in Settings (Models > LM Studio API token).";
                ModelEntry m = snap.Find(r);
                if (m == null && r == "lmstudio:")
                {
                    string last = settings.AiLastLmModel;
                    if (!string.IsNullOrEmpty(last)) m = snap.Find("lmstudio:" + last);
                    if (m == null)
                    {
                        int count = 0;
                        foreach (ModelEntry e in snap.Models) if (e.Provider == "lmstudio") { count++; if (count == 1) m = e; }
                        if (count != 1) m = null;
                    }
                    if (m == null) return "No model is loaded in LM Studio. Pick one from the model menu at the top and MinGent loads it.";
                }
                if (m == null) return "That model is no longer in LM Studio. Choose another one from the model menu.";
                if (!m.Loaded)
                {
                    progress("Loading " + m.Display + " in LM Studio");
                    string inst;
                    string err = ModelCatalog.LoadLmStudioModel(k, ps.BaseUrl, m.Path, settings.LmContext, settings.LmUnloadOthers, ct, out inst);
                    if (err != null) return "LM Studio could not load " + m.Display + ": " + err;
                    snap = ModelCatalog.Refresh(k, false, ct);
                    CatalogSnapshot s3 = snap;
                    try { BeginInvoke(new Action(delegate { catalog = s3; UpdateModelChip(); })); } catch { }
                    ModelEntry again = snap.Find("lmstudio:" + (inst ?? m.Id));
                    if (again == null) foreach (ModelEntry e in snap.Models) if (e.Provider == "lmstudio" && e.Loaded && e.Path == m.Path) again = e;
                    if (again != null) m = again;
                    m.Loaded = true;
                }
                settings.AiLastLmModel = m.Path;
                model = m;
                be = ModelCatalog.CreateBackend(m, k, snap.State("lmstudio").BaseUrl);
                return null;
            }
            if (provider == "engine")
            {
                string path = r.Substring(7);
                LocalModel lm = null;
                foreach (LocalModel x in ModelLibrary.Scan(false)) if (string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase)) { lm = x; break; }
                if (lm == null) return "The model file was not found: " + path + ". Choose another model.";
                if (!Engine.Instance.Installed) return "The built-in engine is not set up yet. Open the model library to install it (one small download).";
                ModelEntry m = snap.Find(r);
                if (m == null) { m = new ModelEntry(); m.Provider = "engine"; m.Id = path; m.Path = path; m.Display = lm.DisplayName; }
                int wantCtx = EngineContextFor(lm);
                if (!Engine.Instance.Matches(path, wantCtx, settings.EngineKv))
                {
                    progress((Engine.Instance.Running && string.Equals(Engine.Instance.ModelPath, path, StringComparison.OrdinalIgnoreCase) ? "Reloading " : "Loading ") + lm.DisplayName);
                    string err = Engine.Instance.Start(lm, wantCtx, settings.EngineKv, delegate (string p) { progress(p); }, ct);
                    if (err != null) return err;
                }
                m.Context = Engine.Instance.Context > 0 ? Engine.Instance.Context : EngineContextFor(lm);
                m.Loaded = true;
                model = m;
                be = ModelCatalog.CreateBackend(m, k, null);
                return null;
            }
            ModelEntry entry = snap.Find(r);
            if (entry == null)
            {
                if (provider == "anthropic" && string.IsNullOrEmpty(k.Anthropic)) return "Add your Anthropic API key in Settings to use Claude models.";
                if (provider == "openai" && string.IsNullOrEmpty(k.OpenAi)) return "Add your OpenAI API key in Settings to use OpenAI models.";
                if (provider == "gemini" && string.IsNullOrEmpty(k.Gemini)) return "Add your Gemini API key in Settings to use Gemini models. You can get a free one at aistudio.google.com/apikey.";
                if (provider == "openrouter" && string.IsNullOrEmpty(k.OpenRouter)) return "Add your OpenRouter API key in Settings to use OpenRouter models.";
                if (ps.NeedsKey) return ModelEntry.ProviderTitle(provider) + " rejected the API key. Check it in Settings.";
                if (!string.IsNullOrEmpty(ps.Error)) return ModelEntry.ProviderTitle(provider) + ": " + ps.Error;
                entry = new ModelEntry();
                entry.Provider = provider;
                entry.Id = r.Substring(provider.Length + 1);
                entry.Display = entry.Id;
                entry.Context = provider == "anthropic" ? 200000 : provider == "gemini" ? 1048576 : 128000;
                entry.Vision = provider != "custom";
            }
            model = entry;
            be = ModelCatalog.CreateBackend(entry, k, null);
            return null;
        }

        void Attach()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Attach an image, a document or a file";
                string docs = "*.pdf;*.docx;*.docm;*.dotx;*.xlsx;*.xlsm;*.xltx;*.pptx;*.pptm;*.ppsx;*.odt;*.ods;*.odp;*.rtf;*.epub";
                string pics = "*.png;*.jpg;*.jpeg;*.gif;*.bmp";
                string sound = "*.wav;*.wave;*.mp3;*.m4a;*.m4b;*.aac;*.flac;*.ogg;*.oga;*.opus;*.wma;*.aif;*.aiff;*.aifc;*.amr;*.mka;*.caf;*.ac3;*.mp2";
                string video = "*" + string.Join(";*", VideoFrames.Extensions);
                string text = "*.txt;*.md;*.cs;*.py;*.js;*.ts;*.json;*.html;*.css;*.xml;*.csv;*.log";
                d.Filter = "Images, documents, sound, videos and text|" + pics + ";" + docs + ";" + sound + ";" + video + ";" + text
                    + "|Documents (PDF, Word, Excel, PowerPoint)|" + docs + "|Images|" + pics + "|Sound files|" + sound + "|Videos|" + video + "|All files|*.*";
                d.Multiselect = true;
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                AttachFiles(d.FileNames);
            }
        }

        public void DropFiles(string[] files)
        {
            AttachFiles(files);
            composer.FocusInput();
        }

        void ShowDropHint(bool on)
        {
            chat.DropHint = on;
            Color under = Color.Empty;
            if (on)
            {
                Rectangle area = chat.DropArea;
                area.Offset(chat.Left, chat.Top);
                if (area.Contains(composer.Bounds)) under = chat.DropFill;
            }
            composer.Backdrop = under;
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            bool files = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effect = files ? DragDropEffects.Copy : DragDropEffects.None;
            ShowDropHint(files);
        }

        protected override void OnDragLeave(EventArgs e)
        {
            base.OnDragLeave(e);
            ShowDropHint(false);
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            ShowDropHint(false);
            string[] files = e.Data != null ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
            if (files == null || files.Length == 0) return;
            DropFiles(files);
            Form f = FindForm();
            if (f != null) f.Activate();
        }

        public void AttachFiles(string[] paths)
        {
            if (paths == null) return;
            List<string> full = new List<string>(), failed = new List<string>();
            string why = null;
            int asFiles = 0;
            foreach (string p in paths)
            {
                string err;
                Attachment a = Attachments.FromPath(p, out err);
                string name = a != null ? a.Name : Path.GetFileName((p ?? "").TrimEnd('\\', '/'));
                if (a == null) { failed.Add(name); if (why == null && !string.IsNullOrEmpty(err)) why = err; continue; }
                if (!a.Folder && ToolKit.IsImagePath(a.Path))
                {
                    string imgErr;
                    if (composer.PictureCount < Attachments.MaxPictures) a.Image = ToolKit.LoadImage(a.Path, out imgErr);
                    else asFiles++;
                }
                if (!a.Picture && composer.FileCount >= Attachments.MaxFiles) { full.Add(name); continue; }
                composer.Add(a);
            }
            if (asFiles > 0)
                Notice("A message can show the model up to " + Attachments.MaxPictures + " pictures, so " + (asFiles == 1 ? "one more was" : asFiles + " more were") + " attached as " + (asFiles == 1 ? "a file" : "files") + ". The agent can still open " + (asFiles == 1 ? "it." : "them."), 0);
            if (failed.Count > 0)
                Notice("Could not attach " + Names(failed) + (failed.Count == 1 && why != null ? ": " + why.TrimEnd('.') + "." : "."), 1);
            if (full.Count > 0)
                Notice("A message can carry up to " + Attachments.MaxFiles + " files besides its pictures, so " + Names(full) + (full.Count == 1 ? " was" : " were") + " not attached.", 1);
        }

        static string Names(List<string> names)
        {
            if (names.Count == 1) return names[0];
            if (names.Count <= 3) return string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
            return names[0] + ", " + names[1] + " and " + (names.Count - 2) + " more";
        }

        static readonly string[] PictureExts = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".ico" };

        public static string LinkTarget(string url, string work, out string line)
        {
            line = "";
            string target = (url ?? "").Trim();
            if (target.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                Uri fu;
                if (!Uri.TryCreate(target, UriKind.Absolute, out fu) || !fu.IsFile) return null;
                target = fu.LocalPath;
            }
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(target, @"^(.*?)(:\d+)(?::\d+)?$");
            if (m.Success && m.Groups[1].Value.Length > 2) { target = m.Groups[1].Value; line = m.Groups[2].Value; }
            string err;
            string full = AgentPaths.Resolve(target, work, out err);
            if ((full == null || !(File.Exists(full) || Directory.Exists(full))) && target.IndexOf('%') >= 0)
            {
                string plain;
                try { plain = Uri.UnescapeDataString(target); } catch { plain = target; }
                string again = AgentPaths.Resolve(plain, work, out err);
                if (again != null && (File.Exists(again) || Directory.Exists(again))) full = again;
            }
            return full;
        }

        static bool Binary(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    byte[] b = new byte[4096];
                    int n = fs.Read(b, 0, b.Length);
                    for (int i = 0; i < n; i++) if (b[i] == 0) return true;
                }
            }
            catch { }
            return false;
        }

        string ChatPicture(string url)
        {
            string u = (url ?? "").Trim();
            if (u.Length == 0 || u.StartsWith("#", StringComparison.Ordinal)) return null;
            if (!u.StartsWith("file:", StringComparison.OrdinalIgnoreCase) && System.Text.RegularExpressions.Regex.IsMatch(u, @"^[a-z][a-z0-9+-]+:(?!\d)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant)) return null;
            try
            {
                bool def;
                string line;
                string full = LinkTarget(u, WorkFolder(out def), out line);
                return full != null && File.Exists(full) ? full : null;
            }
            catch (Exception) { return null; }
        }

        void OpenChatLink(string url)
        {
            string u = (url ?? "").Trim();
            if (u.Length == 0) return;
            bool web = u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            bool other = !web && !u.StartsWith("file:", StringComparison.OrdinalIgnoreCase) && System.Text.RegularExpressions.Regex.IsMatch(u, @"^[a-z][a-z0-9+-]+:(?!\d)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            if (web || other || u.StartsWith("#", StringComparison.Ordinal)) { host.OpenLink(u); return; }
            bool def;
            string line;
            string full = LinkTarget(u, WorkFolder(out def), out line);
            if (full == null || !(File.Exists(full) || Directory.Exists(full)))
            {
                Notice("MinGent can't find " + (full ?? u) + ". It may have been moved or deleted.", 1);
                return;
            }
            try
            {
                if (Directory.Exists(full)) { System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), "\"" + full + "\""); return; }
                if (Array.IndexOf(PictureExts, (Path.GetExtension(full) ?? "").ToLowerInvariant()) >= 0)
                {
                    string err;
                    ImageData img = ToolKit.LoadImage(full, out err);
                    if (img != null) { ImagePreview.Show(FindForm(), th, img, Path.GetFileName(full)); return; }
                }
                if (DocExport.CanWrite(full) || (!Attachments.NotText(full) && !Binary(full))) { host.OpenLink(full + line); return; }
                if (OpenInDefaultApp(full)) return;
                System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), "/select,\"" + full + "\"");
            }
            catch (Exception) { }
        }

        static bool OpenInDefaultApp(string path)
        {
            if (!Attachments.Plays(path)) return false;
            try
            {
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(path);
                psi.UseShellExecute = true;
                using (System.Diagnostics.Process.Start(psi)) { }
                return true;
            }
            catch (Exception) { return false; }
        }

        void OpenAttachment(ChatItem item, Attachment a)
        {
            if (a == null) return;
            if (a.Picture)
            {
                string err;
                ImageData full = a.Image ?? (a.Path != null && File.Exists(a.Path) ? ToolKit.LoadImage(a.Path, out err) : null);
                ImagePreview.Show(FindForm(), th, full ?? a.Shown, a.Name);
                return;
            }
            if (a.Path == null) return;
            if (!(a.Folder ? Directory.Exists(a.Path) : File.Exists(a.Path)))
            {
                Notice(a.Name + " is no longer at " + a.Path + ".", 1);
                return;
            }
            try
            {
                if (a.Folder) System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), "\"" + a.Path + "\"");
                else if (DocExport.CanWrite(a.Path) || Attachments.Opens(a)) host.OpenLink(a.Path);
                else if (!OpenInDefaultApp(a.Path)) System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), "/select,\"" + a.Path + "\"");
            }
            catch (Exception) { }
        }

        public void Ask(string text)
        {
            if (running) return;
            composer.Text = text;
            Send();
        }

        public void AskAbout(string request)
        {
            if (running)
            {
                if (composer.Text.Trim().Length == 0) { composer.Text = request; composer.FocusInput(); composer.MoveCaretToEnd(); }
                else Notice("The agent is still working. Wait for it to finish or stop it, then ask again.", 1);
                return;
            }
            string label;
            string ctx = host.ActiveContext(out label);
            if (ctx == null) label = null;
            StartRun(request, null, ctx, label, null);
        }

        readonly List<ChatItem> queued = new List<ChatItem>();

        void Send()
        {
            ReadAloud.Stop();
            if (handsFree && dictation != null)
            {
                dictation.Take();
                dictBefore = "";
                dictAfter = "";
                dictShown = null;
            }
            else if (dictation != null)
            {
                dictSend = true;
                if (!dictation.Stopping) dictation.Stop();
                UpdateMic();
                return;
            }
            if (running)
            {
                string q = composer.Text.Trim();
                if (q.Length == 0 && !composer.HasAttachments)
                {
                    if (chat.PendingPermission() != null || chat.PendingQuestion() != null) chat.ScrollToEnd();
                    return;
                }
                if (!composer.HasAttachments && Slash(q)) return;
                if (AnswerFromComposer(q))
                {
                    if (!composer.HasAttachments) return;
                    q = "";
                }
                if (composer.HasPictures)
                {
                    Notice("Pictures can be sent once the agent has finished. Press Esc to stop it and send them now.", 1);
                    return;
                }
                List<Attachment> files = composer.TakeAttachments();
                composer.Text = "";
                ChatItem u = new ChatItem();
                u.Kind = ChatKind.User;
                u.Text = q;
                u.Attachments = files.Count > 0 ? files : null;
                u.MidRun = true;
                u.Queued = true;
                u.Turn = curTurn;
                u.InboxId = session.PostUserMessage(InboxText(u));
                queued.Add(u);
                chat.Add(u);
                UpdateQueueNotes();
                chat.ScrollToEnd();
                return;
            }
            string text = composer.Text.Trim();
            if (text.Length == 0 && !composer.HasAttachments) return;
            if (!composer.HasAttachments && Slash(text)) return;
            List<Attachment> parked;
            string held = TakeQueue(true, out parked);
            if (held != null) text = text.Length > 0 && held.Length > 0 ? held + "\n\n" + text : held + text;
            ChatItem stale = chat.PendingQuestion();
            if (stale != null)
            {
                UserAnswer typed = new UserAnswer();
                typed.Text = text;
                if (stale.Question != null && stale.Question.PlanApproval && !composer.HasAttachments) typed.Choice = PlanReply.Choice(stale.Question.Options, text);
                chat.AnswerQuestion(stale, typed);
            }
            List<Attachment> atts = composer.TakeAttachments();
            if (parked != null) atts.InsertRange(0, parked);
            if (chat.Editing) chat.CancelEdit();
            composer.Text = "";
            string label = null;
            string ctxText = settings.AiSendContext && composer.ContextEnabled ? host.ActiveContext(out label) : null;
            if (ctxText == null) label = null;
            StartRun(text, atts, ctxText, label, null);
        }

        static string InboxText(ChatItem u)
        {
            return Attachments.WithBlock(u.Text, u.Attachments);
        }

        void CheckInbox()
        {
            if (running && session.InboxRead != null) return;
            for (int i = 0; i < queued.Count; i++)
            {
                ChatItem u = queued[i];
                if (u.InboxId <= 0 || session.Undelivered(u.InboxId)) continue;
                queued.RemoveAt(i--);
                u.Queued = false;
                u.InboxId = 0;
                if (chat.EditingItem == u) chat.CancelEdit();
                chat.Changed(u);
                UpdateQueueNotes();
            }
        }

        bool compacting, planLater;

        void UpdateQueueNotes()
        {
            ChatItem ed = QueuedEdit();
            bool behind = false;
            foreach (ChatItem u in queued)
            {
                string note = compacting ? ChatView.QueueCompacting : !running ? ChatView.QueueHeld : behind ? ChatView.QueueBehind : u.Summary == ChatView.QueueSending ? ChatView.QueueSending : ChatView.QueueRunning;
                if (u == ed) behind = true;
                if (u.Summary == note) continue;
                u.Summary = note;
                chat.InvalidateItem(u);
            }
        }

        ChatItem QueuedEdit()
        {
            ChatItem e = chat.EditingItem;
            return e != null && queued.Contains(e) ? e : null;
        }

        void EditQueued(ChatItem u)
        {
            if (u == null || !queued.Contains(u)) return;
            if (chat.EditingItem == u) { chat.FocusEditor(); return; }
            if (u.InboxId > 0 && !session.HoldMessage(u.InboxId, true))
            {
                CheckInbox();
                Notice("The agent has already read that message.", 0);
                return;
            }
            if (!chat.BeginQueuedEdit(u) && u.InboxId > 0) session.HoldMessage(u.InboxId, false);
            UpdateQueueNotes();
        }

        bool SaveQueued(ChatItem u, string text)
        {
            if (!queued.Contains(u)) return true;
            u.Text = text;
            if (u.InboxId > 0 && !session.ReplaceMessage(u.InboxId, InboxText(u))) u.InboxId = running ? session.PostUserMessage(InboxText(u)) : 0;
            chat.Changed(u);
            Later(UpdateQueueNotes);
            if (!running) Later(FlushHeld);
            return true;
        }

        void QueuedEditCancelled(ChatItem u)
        {
            if (!queued.Contains(u)) return;
            if (u.InboxId > 0) session.HoldMessage(u.InboxId, false);
            Later(UpdateQueueNotes);
            if (!running) Later(FlushHeld);
        }

        void SendQueuedNow(ChatItem u)
        {
            if (u == null || !queued.Contains(u) || !running || compacting || QueuedEdit() != null) return;
            if (u.InboxId <= 0 || !session.Undelivered(u.InboxId))
            {
                CheckInbox();
                return;
            }
            session.SendNow();
            foreach (ChatItem q in queued)
            {
                if (q.Summary != ChatView.QueueRunning && !string.IsNullOrEmpty(q.Summary)) continue;
                q.Summary = ChatView.QueueSending;
                chat.InvalidateItem(q);
                if (q == u) break;
            }
        }

        void RemoveQueued(ChatItem u)
        {
            if (u == null || !queued.Contains(u)) return;
            if (u.InboxId > 0 && !session.WithdrawMessage(u.InboxId))
            {
                CheckInbox();
                Notice("The agent has already read that message.", 0);
                return;
            }
            queued.Remove(u);
            u.Queued = false;
            u.InboxId = 0;
            chat.Remove(u);
            UpdateQueueNotes();
            if (!running) Later(FlushHeld);
        }

        void Later(Action a)
        {
            if (IsHandleCreated) BeginInvoke(a); else a();
        }

        void FlushHeld()
        {
            if (running || QueuedEdit() != null) return;
            if (queued.Count == 0)
            {
                if (planLater && composer.Plan && !planAsked) OfferPlan();
                planLater = false;
                return;
            }
            if (chat.Editing) ParkQueue();
            else FlushQueue(true);
        }

        void DetachQueue()
        {
            session.TakeUndelivered();
            foreach (ChatItem u in queued) u.InboxId = 0;
        }

        void FlushQueue(bool send)
        {
            if (queued.Count == 0) return;
            if (send && QueuedEdit() != null)
            {
                UpdateQueueNotes();
                return;
            }
            List<Attachment> atts;
            string merged = TakeQueue(false, out atts);
            if (merged == null) return;
            if (send) StartRun(merged, atts, null, null, null);
            else Park(merged, atts);
        }

        string TakeQueue(bool sending, out List<Attachment> atts)
        {
            atts = null;
            if (queued.Count == 0) return null;
            ChatItem ed = QueuedEdit();
            if (ed != null)
            {
                string t = chat.EditText;
                if (t.Length > 0) ed.Text = t;
                else if (sending) ed.Text = "";
            }
            List<ChatItem> waiting = new List<ChatItem>(queued);
            queued.Clear();
            List<string> texts = new List<string>();
            List<Attachment> files = new List<Attachment>();
            foreach (ChatItem u in waiting)
            {
                if (u.InboxId > 0) session.WithdrawMessage(u.InboxId);
                u.InboxId = 0;
                u.Queued = false;
                if (u.Text.Trim().Length > 0) texts.Add(u.Text.Trim());
                if (u.Attachments != null) files.AddRange(u.Attachments);
                chat.Remove(u);
            }
            if (files.Count > 0) atts = files;
            if (texts.Count == 0 && files.Count == 0) return null;
            return string.Join("\n\n", texts.ToArray());
        }

        void ParkQueue()
        {
            List<Attachment> atts;
            string merged = TakeQueue(false, out atts);
            if (merged != null) Park(merged, atts);
        }

        void Park(string merged, List<Attachment> atts)
        {
            if (atts != null) foreach (Attachment a in atts) composer.Add(a);
            string cur = composer.Text.Trim();
            composer.Text = cur.Length > 0 && merged.Length > 0 ? merged + "\n\n" + cur : merged + cur;
            if (ContainsFocus) composer.FocusInput();
            composer.MoveCaretToEnd();
        }

        void StartRun(string text, List<Attachment> atts, string ctxText, string label, ChatItem reuse)
        {
            holdNoticeShown = false;
            bool fresh = chatFile == null;
            if (fresh && !temporary) NewChatFile(text.Trim().Length > 0 || atts == null || atts.Count == 0 ? text : atts[0].Name);
            else if (fresh) chatTitle = "Temporary chat";
            GiveOwnFolder(chatTitle);
            if (ElsewhereFolder)
            {
                bool there;
                try { there = Directory.Exists(chatFolder); } catch { there = false; }
                if (!there)
                {
                    string gone = chatFolder;
                    chatFolder = ownFolder;
                    UpdateEmptyState();
                    Notice("The folder " + ShortPath(gone) + " can't be found, so this chat works in its own folder again.", 1);
                }
            }
            ChatItem user = reuse ?? new ChatItem();
            curTurn = ++turnCounter;
            user.Turn = curTurn;
            user.Kind = ChatKind.User;
            user.Text = text;
            user.MidRun = false;
            user.Queued = false;
            user.ContextLabel = label;
            user.Attachments = atts != null && atts.Count > 0 ? atts : null;
            if (reuse == null) chat.Add(user); else chat.Changed(user);
            chat.ScrollToEnd();
            StringBuilder sb = new StringBuilder();
            bool wsDefault;
            string wsNow = WorkFolder(out wsDefault);
            sb.Append(SystemPrompt.EnvLine(host.Editor.Tabs(false), session, wsNow, wsDefault, level)).Append("\n\n");
            if (session.UndoNote != null) { sb.Append(session.UndoNote).Append("\n\n"); session.UndoNote = null; }
            if (!string.IsNullOrEmpty(ctxText)) sb.Append(ctxText).Append("\n\n");
            string body = Attachments.WithBlock(text, atts);
            sb.Append(body);
            Msg msg = new Msg("user", sb.ToString());
            msg.Compact = body;
            msg.Turn = curTurn;
            msg.PlanApproved = approveNext;
            approveNext = false;
            List<ImageData> images = Attachments.Images(atts);
            if (images.Count > 0) msg.Images = images;
            Begin(msg);
            SaveChat();
            if (fresh) Invalidate();
        }

        ChatItem TurnActivity()
        {
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                ChatItem it = chat.Items[i];
                if (it.Kind == ChatKind.Activity) return it.Label.Length > 0 ? null : it;
                if (it.Kind == ChatKind.User && !it.MidRun) return null;
            }
            return null;
        }

        const string KeepHint = "Tell the agent what to change in the plan";
        string afterRunHint;

        void DismissStale()
        {
            ChatItem pq = chat.PendingQuestion();
            if (pq != null && (!running || pq.RunId != liveRun)) chat.AnswerQuestion(pq, UserAnswer.None());
            composer.Prompt = null;
            afterRunHint = null;
        }

        void Begin(Msg msg)
        {
            DismissStale();
            int run = ++runCounter;
            liveRun = run;
            running = true;
            cancel = new CancelToken();
            runLog = new RunChangeLog();
            curAssistant = null;
            curThinking = null;
            holdText = false;
            toolItems.Clear();
            planLater = false;
            foreach (ChatItem u in queued)
                if (u.InboxId <= 0)
                {
                    u.InboxId = session.PostUserMessage(InboxText(u));
                    if (QueuedEdit() == u) session.HoldMessage(u.InboxId, true);
                    u.Turn = curTurn;
                    if (chat.Items.Remove(u)) chat.Items.Add(u);
                    chat.Changed(u);
                }
            curActivity = TurnActivity();
            if (curActivity == null)
            {
                curActivity = new ChatItem();
                curActivity.Kind = ChatKind.Activity;
                chat.Add(curActivity);
            }
            planAsked = false;
            session.Perms.Planning = composer.Plan;
            curActivity.Started = DateTime.UtcNow;
            curActivity.Running = true;
            curActivity.Stopped = false;
            curActivity.Phase = "Reading your message";
            curActivity.Note = null;
            curActivity.LastDoing = null;
            curActivity.DoingSeq = curActivity.TaskSeq = 0;
            stepTools = 0;
            chat.Changed(curActivity);
            composer.Running = true;
            UpdateQueueNotes();
            SetPhase("Reading your message");
            PerformLayout();
            host.RunStarted(run);
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
            CancelToken ct = cancel;
            RunChangeLog log = runLog;
            bool isDefault;
            string ws = WorkFolder(out isDefault);
            BrowserPane browser = host.Browser;
            bool browserOk = settings.AiBrowser && browser != null && browser.Available;
            bool appsOk = settings.AiApps && AgentToolbox.AppsSupported;
            bool temp = temporary;
            bool memoryOn = settings.AiMemory && !temp;
            string notes = ReadMemory(ws);
            string guide = ProjectGuide.Find(ws);
            string skillFolder = Skills.Folder(settings.DefaultWorkspace);
            List<Skill> skills = Skills.Load(skillFolder);
            AgentSession sess = session;
            Bridge ui = new Bridge(this, run);
            replyFirst = false;
            session.InboxRead = delegate (List<int> ids) { ui.Post(delegate { OnInboxRead(ids); }); };
            bool localModel = LocalModelPicked();
            Thread t = new Thread(delegate ()
            {
                string error = null;
                AgentError agentError = null;
                try
                {
                    if (!TakeModel(localModel, ct, delegate (string p) { ui.Phase(p); })) return;
                    ModelEntry m;
                    LlmBackend be;
                    string err = PrepareModel(ct, delegate (string p) { ui.Phase(p); }, out m, out be);
                    if (ct.IsCancelled) return;
                    if (err != null) { error = err; return; }
                    AgentConfig cfg = new AgentConfig();
                    cfg.Backend = be;
                    cfg.Model = m;
                    cfg.ContextTokens = m.Context > 0 ? m.Context : (m.Cloud ? 200000 : 32768);
                    cfg.MaxOutput = m.Cloud ? (m.MaxOutput > 0 ? Math.Min(m.MaxOutput, 64000) : 32000) : Math.Max(2048, Math.Min(16384, cfg.ContextTokens / 3));
                    cfg.Vision = m.Vision;
                    cfg.Workspace = ws;
                    cfg.WorkspaceIsDefault = isDefault;
                    cfg.Effort = CurrentEffortFor(m);
                    cfg.ShowThinking = settings.AiShowThinking;
                    cfg.AutoSave = settings.AiAutoSave;
                    cfg.OpenFiles = settings.AiOpenFiles;
                    cfg.WebAllowed = settings.AiWeb;
                    cfg.BrowserAllowed = browserOk;
                    cfg.TryCaptchas = settings.AiCaptcha && browserOk;
                    cfg.SideBySide = settings.AiSideBySide;
                    AppHighlight.NewTask();
                    cfg.Sandbox = settings.AiSandbox && Sandbox.Supported;
                    cfg.ConsoleFree = settings.AiConsoleFree;
                    cfg.OtherApps = appsOk && settings.AiOtherApps;
                    cfg.RestrictedApps = appsOk && settings.AiRestrictedApps;
                    AppControl.Unlocked = cfg.RestrictedApps;
                    if (!cfg.OtherApps) AppTool.ForgetGrants(sess);
                    if (browserOk) { browser.CaptchaMode = cfg.TryCaptchas; browser.AgentCanSee = cfg.Vision; }
                    cfg.CustomInstructions = settings.AiInstructions;
                    cfg.GuidePath = guide;
                    cfg.Skills = Skills.ForPrompt(skills, skillFolder, cfg.ContextTokens < 16000);
                    cfg.SkillsFolder = skillFolder;
                    cfg.MemoryOff = memoryOn ? null : temp ? "this is a temporary chat" : "it is switched off in Settings > Memory";
                    cfg.RunId = run;
                    if (browserOk) browser.SnapshotChars = Math.Max(6000, Math.Min(24000, (int)(cfg.ContextTokens * 0.15 * 3.3)));
                    bool helpersOk = settings.AiHelpers;
                    List<AgentTool> tools = AgentToolbox.Create(settings.AiWeb, browserOk, cfg.Vision, cfg.ContextTokens, memoryOn, appsOk, helpersOk, Helpers.Parallel(cfg));
                    AgentToolbox.UseSandbox(tools, cfg.Sandbox);
                    if (cfg.OtherApps) AgentToolbox.UseOtherApps(tools);
                    foreach (AgentTool at in tools) { BrowserConsoleTool bc = at as BrowserConsoleTool; if (bc != null) bc.Free = cfg.ConsoleFree; }
                    bool helperTools = false;
                    foreach (AgentTool at in tools) if (at.Name == "delegate") helperTools = true;
                    sess.AutoReview = helperTools && settings.AiAutoReview;
                    bool appTools = false;
                    foreach (AgentTool at in tools) if (at.Name == "app_read") appTools = true;
                    bool browserTools = false;
                    foreach (AgentTool at in tools) if (at.Name == "browser_navigate") browserTools = true;
                    string key = SystemPrompt.Key(cfg, sess.Perms, browserTools, cfg.Vision, appTools, memoryOn) + (helperTools ? "|h" + (sess.AutoReview ? "r" : "") : "") + (cfg.TryCaptchas ? "|c" : "") + (Net.Offline ? "|o" : "") + "|n" + (notes ?? "").GetHashCode().ToString(CultureInfo.InvariantCulture) + "|g" + (cfg.GuidePath ?? "") + "|k" + (cfg.Skills ?? "").GetHashCode().ToString(CultureInfo.InvariantCulture);
                    if (sess.FrozenSystem == null || sess.FrozenKey != key)
                    {
                        if (sess.FrozenSystem != null) sess.DropOldThinking();
                        string mem = memoryOn ? MemoryStore.ForPrompt(Math.Max(800, Math.Min(4000, (int)(cfg.ContextTokens * 3.3 * 0.04)))) : null;
                        sess.FrozenSystem = SystemPrompt.Build(cfg, sess.Perms, notes, mem, browserTools, cfg.Vision, appTools, memoryOn, helperTools, sess.AutoReview);
                        sess.FrozenKey = key;
                    }
                    string system = sess.FrozenSystem;
                    if (cfg.ContextTokens < 16000 && m.Provider == "lmstudio") ui.Notice("This model is loaded with a small context (" + (cfg.ContextTokens / 1024) + "K tokens), so the agent keeps little of the chat in mind and the browser tools are off. Load it with 32K or more for agent work (Settings > Models).", 1);
                    ui.Model(m);
                    if (!cfg.Vision && msg.Images != null && msg.Images.Count > 0)
                        ui.Notice(m.Display + " can't see pictures, so " + (msg.Images.Count == 1 ? "the picture" : "the pictures") + " in your message did not reach it. Pick a model that can (marked with an eye in the model list), or describe what it shows.", 1);
                    sess.Run(msg, cfg, tools, ui, host.Editor, browserOk ? browser : null, ct, log, system);
                }
                catch (AgentError ae) { agentError = ae; }
                catch (Exception ex) { error = "Something went wrong: " + ex.Message; }
                finally
                {
                    GiveModel();
                    string e2 = error;
                    AgentError ae2 = agentError;
                    ui.Post(delegate { EndRun(run, e2, ae2, msg); });
                }
            });
            t.IsBackground = true;
            t.Name = "MinGent agent";
            t.Start();
        }

        string CurrentEffortFor(ModelEntry m)
        {
            return EffectiveEffort(m);
        }

        string ReadMemory(string ws)
        {
            return ProjectNotes.Read(ws);
        }

        void Stop()
        {
            if (!running || cancel == null) return;
            cancel.Cancel();
            SetPhase("Stopping");
            ChatItem pending = chat.PendingPermission();
            if (pending != null) chat.Resolve(pending, PermissionDecision.Deny);
            ChatItem pq = chat.PendingQuestion();
            if (pq != null) chat.AnswerQuestion(pq, UserAnswer.None());
        }

        void EndRun(int run, string error, AgentError ae, Msg msg)
        {
            try { AgentSession.UnstickIfFree(); } catch { }
            if (run != liveRun) return;
            StampTurns();
            running = false;
            liveRun = -1;
            AppHighlight.Hide();
            try { host.RunEnded(); } catch { }
            composer.Running = false;
            FinishStreaming();
            KeepAnAnswer();
            Promote(true);
            if (error == null) SpeakAnswer();
            if (handsFree)
            {
                if (error != null && error != "stopped") TalkSay("That stopped with an error. The details are in the chat.");
                else if (!ReadAloud.Speaking) TalkTurn();
            }
            UpdateModelChip();
            ChatItem pending = chat.PendingPermission();
            if (pending != null) chat.Resolve(pending, PermissionDecision.Deny);
            ChatItem pq = chat.PendingQuestion();
            if (pq != null) chat.AnswerQuestion(pq, UserAnswer.None());
            composer.Prompt = afterRunHint;
            afterRunHint = null;
            foreach (ChatItem it in toolItems.Values) if (it.Status == 0) { it.Status = 3; it.Summary = "stopped"; chat.Changed(it); }
            bool stopped = cancel != null && cancel.IsCancelled;
            if (curActivity != null)
            {
                curActivity.Running = false;
                curActivity.Seconds += Math.Max(0, (DateTime.UtcNow - curActivity.Started).TotalSeconds);
                curActivity.Stopped = stopped;
                chat.Changed(curActivity);
            }
            foreach (ChatItem a in chat.Items.ToArray()) if (a.Kind == ChatKind.Activity && a.Running) StopActivity(a, stopped);
            CheckInbox();
            DetachQueue();
            if (ae != null) error = Friendly(ae.Result, ModelRef().StartsWith("lmstudio:", StringComparison.Ordinal));
            bool failed = error != null && error != "stopped";
            if (failed)
            {
                ChatItem err = new ChatItem();
                err.Kind = ChatKind.Error;
                err.Text = error;
                bool libraryFix = error.IndexOf("model library", StringComparison.OrdinalIgnoreCase) >= 0;
                bool settingsFix = error.IndexOf("Settings", StringComparison.Ordinal) >= 0 || error.IndexOf("API key", StringComparison.OrdinalIgnoreCase) >= 0;
                bool modelFix = error.IndexOf("model menu", StringComparison.OrdinalIgnoreCase) >= 0 || error.IndexOf("Choose", StringComparison.Ordinal) >= 0;
                bool freshFix = error.IndexOf("start a new chat", StringComparison.OrdinalIgnoreCase) >= 0;
                if (libraryFix) { err.ActionLabel = "Open the model library"; err.Action = delegate { host.ShowModelLibrary(); }; }
                else if (freshFix) { err.ActionLabel = "New chat"; err.Action = delegate { if (!running) NewChat(); }; }
                else if (settingsFix)
                {
                    System.Text.RegularExpressions.Match at = System.Text.RegularExpressions.Regex.Match(error, @"Settings > (General|Models|Agent|Memory|Safety|Privacy)\b");
                    string page = error.IndexOf("API key", StringComparison.OrdinalIgnoreCase) >= 0 ? "Cloud models" : at.Success ? at.Groups[1].Value : null;
                    err.ActionLabel = "Open settings";
                    err.Action = delegate { host.ShowSettings(page); };
                }
                else if (modelFix) { err.ActionLabel = "Choose a model"; err.Action = delegate { ShowModelMenu(); }; }
                else
                {
                    bool partial = session.History.Contains(msg) && session.History.Count > 0 && session.History[session.History.Count - 1] != msg;
                    err.ActionLabel = partial ? "Continue" : "Try again";
                    ChatItem self = err;
                    string why = error;
                    err.Action = delegate
                    {
                        if (running) return;
                        int at = chat.Items.IndexOf(self);
                        for (int k = at + 1; at >= 0 && k < chat.Items.Count; k++)
                        {
                            if (chat.Items[k].Kind == ChatKind.User && !chat.Items[k].MidRun)
                            {
                                Notice("Only your latest message can be sent again. Type a new message instead.", 1);
                                return;
                            }
                        }
                        chat.Items.Remove(self);
                        chat.Changed(self);
                        Retry(msg, why);
                    };
                }
                chat.Add(err);
            }
            else if (stopped) Notice("Stopped.", 0);
            if (runLog != null) runLog.Seal();
            int changes = host.RunChangeCount(run, runLog);
            if (changes > 0)
            {
                ChatItem foot = new ChatItem();
                foot.Kind = ChatKind.Footer;
                foot.Text = changes == 1 ? "1 file changed" : changes + " files changed";
                foot.UndoKey = KeepUndo(run, runLog);
                MakeUndoable(foot, run, runLog);
                chat.Add(foot);
            }
            if (!failed && !stopped && queued.Count == 0 && composer.Plan && !planAsked) OfferPlan();
            planLater = !failed && !stopped && queued.Count > 0 && composer.Plan && !planAsked;
            SaveChat();
            if (session.Todos.Count > 0) { todo.SetItems(session.Todos); }
            PerformLayout();
            Form f = FindForm();
            if (f != null && Form.ActiveForm != f) FlashTaskbar(f);
            FlushQueue(!failed && !stopped && afterStop.Count == 0);
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
            if (!running) RunAfterStop();
        }

        void Retry(Msg msg, string why)
        {
            int last = session.History.Count - 1;
            bool summarized = session.RunMessage == msg && session.Summary != null && !session.History.Contains(msg);
            if (!summarized && (!session.History.Contains(msg) || (last >= 0 && session.History[last] == msg)))
            {
                if (last >= 0 && session.History[last] == msg) session.History.RemoveAt(last);
                Begin(msg);
                return;
            }
            Msg cont = new Msg("user", "[MinGent] The previous attempt stopped because of an error: " + Clip(why, 300) +
                "\nContinue the task from where it stopped. Steps that already succeeded are done; don't repeat them.");
            cont.Hidden = true;
            Begin(cont);
        }

        static string Friendly(LlmResult r, bool lmStudio)
        {
            if (r == null) return "The model did not answer.";
            if (r.EngineGone) return r.Error;
            if (r.Unauthorized) return "The API key was rejected (" + r.Error + "). Check it in Settings.";
            if (r.ConnectFailed) return "Could not reach the model server. " + (r.Error ?? "") + (lmStudio ? "\nMake sure LM Studio's server is running (Developer tab)." : "");
            if (r.ContextOverflow) return "The conversation is too long for this model's context window, even after summarizing. Start a new chat, or load the model with a larger context.";
            if (r.Filtered) return "The provider's content filter refused this request (" + r.Error + "). Something in this chat set it off, perhaps a page or file the agent read: start a new chat, or ask in other words.";
            if (r.NoCredit) return "The provider says this account is out of credit (" + r.Error + "). Add credit on its website, then try again, or switch to another model.";
            if (r.Status == 429) return "The provider is rate-limiting requests (HTTP 429). Wait a moment and try again.";
            if (r.Status >= 500) return "The model server had a problem (HTTP " + r.Status + "): " + r.Error;
            return "The model returned an error: " + r.Error;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool FlashWindow(IntPtr hwnd, bool invert);

        public static void FlashTaskbar(Form f)
        {
            try { FlashWindow(f.Handle, true); } catch { }
        }

        void Attention(Form f)
        {
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
            if (f == null || Form.ActiveForm == f) return;
            if (AppControl.AgentInFront(settings.AiOtherApps ? AppTool.GrantsOf(session) : null)) AppHighlight.Raise(f);
            FlashTaskbar(f);
        }

        class Bridge : IAgentUi
        {
            readonly AiPanel p;
            readonly int run;
            public Bridge(AiPanel p, int run) { this.p = p; this.run = run; }

            public void Post(Action a) { p.Enqueue(run, 0, null, a); }
            public void Model(ModelEntry m) { Post(delegate { p.OnModelReady(m); }); }
            public void Phase(string text) { Post(delegate { p.SetPhase(text); }); }
            public void TextDelta(string d) { p.Enqueue(run, 1, d, null); }
            public void ReasoningDelta(string d) { p.Enqueue(run, 2, d, null); }
            public void StreamReset() { Post(delegate { p.OnStreamReset(); }); }
            public void AssistantDone(Msg m) { Post(delegate { p.OnAssistantDone(m); }); }
            public void ToolStart(ToolCall c, string label) { Post(delegate { p.OnToolStart(c, label); }); }
            public void ToolOutput(ToolCall c, string text) { Post(delegate { p.OnToolOutput(c, text); }); }
            public void ToolEnd(ToolCall c, ToolOutcome o) { Post(delegate { p.OnToolEnd(c, o); }); }
            public void Todos(List<TodoItem> items) { List<TodoItem> copy = new List<TodoItem>(items); Post(delegate { p.todo.SetItems(copy); p.ShowTask(copy); p.PerformLayout(); }); }
            public void Notice(string text, int kind) { Post(delegate { p.Notice(text, kind); }); }
            public void Usage(int used, int context) { Post(delegate { p.composer.SetUsage(used, context); }); }
            public void Hold(bool on) { Post(delegate { p.holdText = on; }); }
            public void PromoteAnswer() { Post(delegate { p.PromoteAnswer(); }); }

            public UserAnswer AskUser(UserQuestion q, CancelToken ct)
            {
                if (q == null) return UserAnswer.None();
                ManualResetEvent done = new ManualResetEvent(false);
                UserAnswer result = null;
                ChatItem item = null;
                bool finished = false;
                Post(delegate
                {
                    item = p.AddQuestion(q, delegate (UserAnswer a)
                    {
                        result = a;
                        lock (done) { if (!finished) done.Set(); }
                    });
                });
                DateTime next = DateTime.UtcNow.AddMilliseconds(1500);
                try
                {
                    while (!done.WaitOne(100))
                    {
                        if (ct.IsCancelled)
                        {
                            Post(delegate { if (item != null && item.Decision < 0) p.chat.AnswerQuestion(item, UserAnswer.None()); });
                            return UserAnswer.None();
                        }
                        if (q.DoneWhen == null || DateTime.UtcNow < next) continue;
                        bool cleared = false;
                        try { cleared = q.DoneWhen(); } catch { }
                        next = DateTime.UtcNow.AddMilliseconds(1200);
                        if (!cleared || ct.IsCancelled) continue;
                        if (done.WaitOne(0)) break;
                        UserAnswer auto = new UserAnswer();
                        auto.Auto = true;
                        auto.Choice = 0;
                        Post(delegate { if (item != null && item.Decision < 0) p.chat.AnswerQuestion(item, auto); });
                        return auto;
                    }
                }
                finally
                {
                    lock (done) { finished = true; }
                    done.Close();
                }
                return result ?? UserAnswer.None();
            }

            public PermissionDecision Ask(PermissionAsk a, CancelToken ct)
            {
                ManualResetEvent done = new ManualResetEvent(false);
                PermissionDecision result = PermissionDecision.Deny;
                ChatItem item = null;
                bool finished = false;
                Post(delegate
                {
                    item = p.AddPermission(a, delegate (PermissionDecision d)
                    {
                        AppControl.UserAnswered();
                        result = d;
                        lock (done) { if (!finished) done.Set(); }
                    });
                });
                try
                {
                    while (!done.WaitOne(100))
                    {
                        if (ct.IsCancelled)
                        {
                            Post(delegate { if (item != null && item.Decision < 0) p.chat.Resolve(item, PermissionDecision.Deny); });
                            return PermissionDecision.Deny;
                        }
                    }
                }
                finally
                {
                    lock (done) { finished = true; }
                    done.Close();
                }
                return result;
            }
        }

        void Enqueue(int run, int kind, string text, Action act)
        {
            lock (qGate)
            {
                if (kind != 0 && queue.Count > 0)
                {
                    UiEvent last = queue[queue.Count - 1];
                    if (last.Kind == kind && last.Run == run) { last.Text.Append(text); return; }
                }
                UiEvent e = new UiEvent();
                e.Run = run;
                e.Kind = kind;
                e.Act = act;
                if (kind != 0) e.Text = new StringBuilder(text);
                queue.Add(e);
            }
        }

        void Drain()
        {
            UiEvent[] batch;
            lock (qGate)
            {
                if (queue.Count == 0) { CheckInbox(); return; }
                batch = queue.ToArray();
                queue.Clear();
            }
            foreach (UiEvent e in batch)
            {
                if (e.Run != liveRun) continue;
                try
                {
                    if (e.Kind == 0) e.Act();
                    else if (e.Kind == 1) AppendText(e.Text.ToString());
                    else AppendReasoning(e.Text.ToString());
                }
                catch (Exception ex) { try { Notice("Display error: " + ex.Message, 1); } catch { } }
            }
            CheckInbox();
        }

        void OnModelReady(ModelEntry m)
        {
            if (m.Provider == "lmstudio" && (settings.AiModel ?? "") == "lmstudio:") modelChip.Set(m.Display, "", 1);
        }

        void ShowTask(List<TodoItem> items)
        {
            if (!running || curActivity == null) return;
            TodoItem t = TodoStrip.Current(items);
            string now = t == null ? "" : t.Content;
            if (curActivity.CurrentTask == now) return;
            curActivity.CurrentTask = now;
            curActivity.TaskSeq = ++statusSeq;
            chat.InvalidateItem(curActivity);
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
        }

        int statusSeq, stepTools;

        void SetPhase(string text)
        {
            if (!running || curActivity == null) return;
            if (curActivity.Phase == text) return;
            if (curAssistant != null && curAssistant.Streaming && text.Length > 0 && text != "Thinking" && !ChatView.Substantial(curAssistant.Text)) curActivity.Note = StatusWords.Note(curAssistant.Text);
            curActivity.Phase = text;
            chat.InvalidateItem(curActivity);
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
        }

        void AppendReasoning(string d)
        {
            if (!settings.AiShowThinking) return;
            if (curThinking == null || !curThinking.Streaming)
            {
                curThinking = new ChatItem();
                curThinking.Kind = ChatKind.Thinking;
                curThinking.Streaming = true;
                thinkingStart = DateTime.UtcNow;
                chat.Add(curThinking);
            }
            curThinking.Text += d;
            if (curThinking.Expanded) chat.Changed(curThinking);
        }

        void OnStreamReset()
        {
            foreach (ChatItem it in new ChatItem[] { curAssistant, curThinking })
            {
                if (it == null || !it.Streaming) continue;
                it.Streaming = false;
                chat.Items.Remove(it);
                chat.Changed(it);
            }
            curAssistant = null;
            curThinking = null;
        }

        void EndThinking()
        {
            if (curThinking != null && curThinking.Streaming)
            {
                curThinking.Streaming = false;
                curThinking.Seconds = (DateTime.UtcNow - thinkingStart).TotalSeconds;
                chat.Changed(curThinking);
            }
        }

        void AppendText(string d)
        {
            EndThinking();
            if (curAssistant == null || !curAssistant.Streaming)
            {
                if (d.Trim().Length == 0 && curAssistant == null) return;
                curAssistant = new ChatItem();
                curAssistant.Kind = ChatKind.Assistant;
                curAssistant.Streaming = true;
                curAssistant.Draft = holdText && !replyFirst;
                AddReply(curAssistant);
            }
            curAssistant.Text += d;
            chat.Changed(curAssistant);
        }

        void FinishStreaming()
        {
            EndThinking();
            if (curAssistant != null && curAssistant.Streaming)
            {
                curAssistant.Streaming = false;
                if (curAssistant.Text.Trim().Length == 0) chat.Items.Remove(curAssistant);
                chat.Changed(curAssistant);
            }
        }

        void OnAssistantDone(Msg m)
        {
            EndThinking();
            if (curThinking != null && string.IsNullOrEmpty(curThinking.Text) && !string.IsNullOrEmpty(m.Reasoning)) { curThinking.Text = m.Reasoning; chat.Changed(curThinking); }
            string text = m.Text ?? "";
            bool whole = (m.ToolCalls == null || m.ToolCalls.Count == 0) && !m.Cut;
            if (curActivity != null && running) curActivity.Note = whole || ChatView.Substantial(text) ? null : StatusWords.Note(text);
            if (curAssistant != null && curAssistant.Streaming)
            {
                curAssistant.Streaming = false;
                curAssistant.Whole = whole;
                curAssistant.Text = text;
                curAssistant.Speed = m.Speed;
                curAssistant.FirstToken = m.FirstToken;
                curAssistant.Cached = m.Cached;
                curAssistant.SpeedGuess = m.SpeedGuess;
                if (text.Trim().Length == 0) chat.Items.Remove(curAssistant);
                chat.Changed(curAssistant);
            }
            else if (text.Trim().Length > 0 && !text.StartsWith("(stopped"))
            {
                ChatItem a = new ChatItem();
                a.Kind = ChatKind.Assistant;
                a.Text = text;
                a.Speed = m.Speed;
                a.FirstToken = m.FirstToken;
                a.Cached = m.Cached;
                a.SpeedGuess = m.SpeedGuess;
                a.Draft = holdText && !replyFirst;
                a.Whole = whole;
                AddReply(a);
            }
            curAssistant = null;
            curThinking = null;
        }

        bool replyFirst;

        void AddReply(ChatItem a)
        {
            if (replyFirst && curActivity != null && chat.Items.Contains(curActivity))
            {
                replyFirst = false;
                chat.InsertBefore(a, curActivity);
            }
            else chat.Add(a);
        }

        void OnInboxRead(List<int> ids)
        {
            List<ChatItem> read = new List<ChatItem>();
            foreach (ChatItem u in queued) if (u.InboxId > 0 && ids.Contains(u.InboxId)) read.Add(u);
            if (read.Count == 0) { CheckInbox(); return; }
            FinishStreaming();
            KeepAnAnswer(true);
            curAssistant = null;
            curThinking = null;
            foreach (ChatItem u in read)
            {
                queued.Remove(u);
                u.Queued = false;
                u.InboxId = 0;
                if (chat.EditingItem == u) chat.CancelEdit();
                u.Touch();
                chat.Items.Remove(u);
                chat.Add(u);
            }
            if (running && curActivity != null && curActivity.Label.Length == 0)
            {
                if (!StillWorking(curActivity)) StopActivity(curActivity, false);
                ChatItem next = new ChatItem();
                next.Kind = ChatKind.Activity;
                next.Turn = curTurn;
                next.RunId = liveRun;
                next.Started = DateTime.UtcNow;
                next.Running = true;
                next.Expanded = curActivity.Expanded;
                next.Phase = "Reading your message";
                next.CurrentTask = curActivity.CurrentTask;
                chat.Add(next);
                curActivity = next;
                replyFirst = true;
            }
            UpdateQueueNotes();
            chat.ScrollToEnd();
        }

        static bool StillWorking(ChatItem activity)
        {
            if (activity.Members != null)
                foreach (ChatItem m in activity.Members) if (m.Kind == ChatKind.Tool && m.Status == 0) return true;
            return false;
        }

        void StopActivity(ChatItem activity, bool stopped)
        {
            if (!activity.Running) return;
            activity.Running = false;
            activity.Seconds += Math.Max(0, (DateTime.UtcNow - activity.Started).TotalSeconds);
            if (stopped) activity.Stopped = true;
            chat.Changed(activity);
        }

        static string IconFor(string tool)
        {
            switch (tool)
            {
                case "read_file": return "file";
                case "edit_file": case "write_file": return "pencil";
                case "delete_file": return "trash";
                case "list_directory": case "find_files": return "folder";
                case "search_text": return "search";
                case "run_command": case "command_status": return "terminal";
                case "run_code": return "code";
                case "query_data": return "chart";
                case "pdf": return "pdf";
                case "image": return "image";
                case "model_3d": return "cube";
                case "office": return "office";
                case "edit_media": return "film";
                case "web_search": return "search";
                case "web_fetch": return "globe";
                case "todo_write": return "checklist";
                case "delegate": return "branch";
                case "open_in_editor": return "notes";
                case "apply_patch": return "pencil";
                case "ask_user": return "ask";
                case "present_plan": return "map";
                case "analyze_audio": return "wave";
                case "watch_video": return "film";
                case "browser_console": return "console";
                case "schedule_task": return "history";
                case "close_pane": return "pane";
                case "memory": return "bookmark";
                case "screen_look": return "app";
            }
            if (tool.StartsWith("browser_")) return "cursor";
            if (tool.StartsWith("app_")) return "app";
            return "dot";
        }

        void OnToolStart(ToolCall c, string label)
        {
            ChatItem card = null;
            if (c.Under != null && !toolItems.TryGetValue(c.Under, out card)) return;
            if (card == null)
            {
                FinishStreaming();
                curAssistant = null;
                replyFirst = false;
                stepTools++;
                if (curActivity != null && running)
                {
                    if (c.Name == "ask_user" || c.Name == PlanMode.Tool)
                    {
                        curActivity.LastDoing = ChatView.AfterAnswer;
                        curActivity.Note = null;
                        curActivity.DoingSeq = ++statusSeq;
                    }
                    else if (c.Name != "todo_write")
                    {
                        curActivity.LastDoing = StatusWords.Doing(label);
                        curActivity.DoingSeq = ++statusSeq;
                    }
                    curActivity.Phase = "";
                }
            }
            ChatItem it = new ChatItem();
            it.Kind = ChatKind.Tool;
            it.CallId = c.Id + "#" + c.Name;
            it.Label = label;
            it.Icon = IconFor(c.Name);
            it.Status = 0;
            toolItems[it.CallId] = it;
            if (card != null) chat.AddUnder(card, it);
            else chat.Add(it);
        }

        void OnToolOutput(ToolCall c, string text)
        {
            ChatItem it;
            if (!toolItems.TryGetValue(c.Id + "#" + c.Name, out it)) return;
            it.Live = text ?? "";
            chat.Changed(it);
        }

        int EngineContextFor(LocalModel lm)
        {
            int want = settings.EngineContext;
            if (want > 0 && lm != null && lm.TrainContext > 0 && want > lm.TrainContext) want = lm.TrainContext;
            return want;
        }

        void OnToolEnd(ToolCall c, ToolOutcome o)
        {
            if (c.Under == null && stepTools > 0 && --stepTools == 0 && curActivity != null && running && curActivity.Note != null)
            {
                curActivity.LastDoing = curActivity.Note;
                curActivity.Note = null;
                curActivity.DoingSeq = ++statusSeq;
            }
            if (o.Background) return;
            ChatItem it;
            if (!toolItems.TryGetValue(c.Id + "#" + c.Name, out it))
            {
                ChatItem card = null;
                if (c.Under != null && !toolItems.TryGetValue(c.Under, out card)) return;
                it = new ChatItem();
                it.Kind = ChatKind.Tool;
                it.CallId = c.Id + "#" + c.Name;
                it.Label = AgentSession.Pretty(c.Name);
                it.Icon = IconFor(c.Name);
                toolItems[it.CallId] = it;
                if (card != null) chat.AddUnder(card, it);
                else chat.Add(it);
            }
            it.Status = o.Denied ? 3 : o.Error ? 2 : 1;
            string summary = o.Summary ?? "";
            if (summary.Length > 160) summary = summary.Substring(0, 160) + "...";
            it.Summary = summary.Replace('\n', ' ');
            string detail = o.Detail;
            if (detail == null)
            {
                string t = o.Text ?? "";
                if (c.Name == "todo_write" || c.Name == "read_file") t = c.Name == "read_file" && o.Error ? t : "";
                if (t.StartsWith("<untrusted_content")) t = t.Substring(t.IndexOf('\n') + 1);
                detail = t.Length > 8000 ? t.Substring(0, 8000) + "\n..." : t;
            }
            it.Detail = detail ?? "";
            it.Report = "";
            if (o.Open != null && !o.Error)
            {
                string open = o.Open;
                it.ActionLabel = "Open";
                it.Action = delegate { host.OpenLink(open); };
            }
            if (c.Name == "delegate" && !o.Error && o.Detail != null)
            {
                string full = o.Text ?? "";
                int cut = full.IndexOf("\n\n", StringComparison.Ordinal);
                string report = cut > 0 ? full.Substring(cut + 2) : full;
                if (report.StartsWith("<untrusted_content")) report = report.Substring(report.IndexOf('\n') + 1);
                it.Report = report.Trim();
                int at = o.Detail.LastIndexOf(it.Report, StringComparison.Ordinal);
                it.Detail = at > 0 ? o.Detail.Substring(0, at).TrimEnd() : "";
            }
            if (it.Status == 2 && it.Detail.Length == 0) it.Detail = o.Text ?? "";
            chat.Changed(it);
            ChatItem group = it.Group;
            if (group != null && group != curActivity && group.Kind == ChatKind.Activity && group.Running && !StillWorking(group)) StopActivity(group, false);
        }

        bool planAsked, approveNext;

        ChatItem AddQuestion(UserQuestion q, Action<UserAnswer> answered)
        {
            FinishStreaming();
            curAssistant = null;
            if (q.PlanApproval) planAsked = true;
            if (!string.IsNullOrEmpty(q.Plan))
            {
                ChatItem plan = new ChatItem();
                plan.Kind = ChatKind.Assistant;
                plan.Text = q.Plan;
                chat.Add(plan);
            }
            ChatItem it = new ChatItem();
            it.Kind = ChatKind.Question;
            it.Question = q;
            it.Turn = curTurn;
            it.RunId = liveRun;
            it.Answered = delegate (UserAnswer a)
            {
                composer.Prompt = null;
                if (q.PlanApproval) PlanAnswered(q, a);
                answered(a);
            };
            chat.Add(it);
            chat.ScrollToEnd();
            composer.Prompt = q.Wait ? "Type a message for the agent, or press Done when you're through" : "Answer the question above";
            TalkSay(QuestionWords(q));
            if (curActivity != null) chat.InvalidateItem(curActivity);
            host.RevealAssistant();
            Attention(FindForm());
            return it;
        }

        void PlanAnswered(UserQuestion q, UserAnswer a)
        {
            if (a == null || a.Cancelled || a.Choice < 0 || a.Choice >= q.Options.Count) return;
            string c = q.Options[a.Choice];
            if (c == PresentPlanTool.Start || c == PresentPlanTool.StartAuto)
            {
                SetPlan(false);
                if (c == PresentPlanTool.StartAuto && level == "ask") SetLevel("auto");
                if (!running) approveNext = true;
            }
            else if (c == PresentPlanTool.Keep)
            {
                if (!composer.Plan) SetPlan(true);
                if (running) afterRunHint = KeepHint;
                else composer.Prompt = KeepHint;
            }
        }

        static readonly System.Text.RegularExpressions.Regex PlanStep = new System.Text.RegularExpressions.Regex(@"^[^\S\n]*(\d{1,2}[.)]|[-*\u2022])\s+\S", System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        void OfferPlan()
        {
            ChatItem last = null;
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                ChatItem it = chat.Items[i];
                if (it.Kind == ChatKind.Assistant) { last = it; break; }
                if (it.Kind == ChatKind.User || it.Kind == ChatKind.Question) return;
            }
            string t = last != null ? (last.Text ?? "").Trim() : "";
            if (t.Length < 80 || t.EndsWith("?") || PlanStep.Matches(t).Count < 2) return;
            UserQuestion q = new UserQuestion();
            q.Title = "Ready to start?";
            q.Detail = composer.Auto ? "Nothing has been changed yet. Auto is on, so the agent will only ask before risky steps." : "Nothing has been changed yet. Start still asks before commands and web access; Auto only asks before risky steps.";
            q.PlanApproval = true;
            q.Options.Add(PresentPlanTool.Start);
            if (!composer.Auto) q.Options.Add(PresentPlanTool.StartAuto);
            q.Options.Add(PresentPlanTool.Keep);
            ChatItem card = new ChatItem();
            card.Kind = ChatKind.Question;
            card.Question = q;
            card.Turn = curTurn;
            card.RunId = -1;
            card.Answered = delegate (UserAnswer a)
            {
                composer.Prompt = null;
                PlanAnswered(q, a);
                if (a != null && !a.Cancelled && a.Choice < 0 && !string.IsNullOrEmpty(a.Text) && !running)
                {
                    string said = a.Text;
                    BeginInvoke(new Action(delegate { if (!running) StartRun(said, null, null, null, null); }));
                    return;
                }
                if (a == null || a.Cancelled || a.Choice < 0 || a.Choice >= q.Options.Count) return;
                string c = q.Options[a.Choice];
                if ((c == PresentPlanTool.Start || c == PresentPlanTool.StartAuto) && !running)
                    BeginInvoke(new Action(delegate { if (!running) StartRun("Go ahead with the plan.", null, null, null, null); }));
                else if (c == PresentPlanTool.Keep) composer.FocusInput();
            };
            chat.Add(card);
            chat.ScrollToEnd();
        }

        bool AnswerFromComposer(string text)
        {
            ChatItem pq = chat.PendingQuestion();
            if (pq == null || pq.Question == null || text.Length == 0 || pq.RunId != liveRun) return false;
            UserQuestion q = pq.Question;
            UserAnswer a = new UserAnswer();
            int n;
            if (q.Wait)
            {
                a.Choice = -1;
                a.Text = text;
                chat.AnswerQuestion(pq, a);
                return false;
            }
            for (int i = 0; i < q.Options.Count && a.Choice < 0; i++)
                if (string.Equals(q.Options[i].Trim(), text, StringComparison.OrdinalIgnoreCase)) a.Choice = i;
            if (a.Choice < 0 && q.Options.Count > 0 && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 1 && n <= q.Options.Count) a.Choice = n - 1;
            if (a.Choice < 0 && q.PlanApproval) a.Choice = PlanReply.Choice(q.Options, text);
            if (a.Choice < 0) a.Text = text;
            composer.Text = "";
            chat.AnswerQuestion(pq, a);
            return true;
        }

        ChatItem AddPermission(PermissionAsk a, Action<PermissionDecision> decide)
        {
            FinishStreaming();
            curAssistant = null;
            ChatItem it = new ChatItem();
            it.Kind = ChatKind.Permission;
            it.Ask = a;
            it.Decide = decide;
            chat.Add(it);
            chat.ScrollToEnd();
            TalkSay(PermissionWords(a));
            if (curActivity != null) chat.InvalidateItem(curActivity);
            host.RevealAssistant();
            Attention(FindForm());
            return it;
        }

        string ChatDir { get { return Path.Combine(Program.DataDir ?? Path.GetTempPath(), "chats"); } }
        string ArchiveDir { get { return Path.Combine(ChatDir, "archive"); } }

        public bool IsArchived(string path)
        {
            try { return string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)).TrimEnd('\\', '/'), Path.GetFullPath(ArchiveDir).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        public int ArchivedCount()
        {
            try { return Directory.Exists(ArchiveDir) ? Directory.GetFiles(ArchiveDir, "*.json").Length : 0; }
            catch { return 0; }
        }

        static string FreeName(string dir, string name)
        {
            string target = Path.Combine(dir, name);
            string stem = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name);
            for (int n = 2; File.Exists(target) && n < 1000; n++) target = Path.Combine(dir, stem + "-" + n.ToString(CultureInfo.InvariantCulture) + ext);
            return target;
        }

        public void ArchiveChat(string path)
        {
            if (string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase)) WhenIdle("archive the chat", delegate { ArchiveNow(path); });
            else ArchiveNow(path);
        }

        void ArchiveNow(string path)
        {
            if (string.IsNullOrEmpty(path) || IsArchived(path) || !File.Exists(path)) { Changed(); return; }
            bool active = string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase);
            if (active) SaveChat();
            try
            {
                Directory.CreateDirectory(ArchiveDir);
                string target = FreeName(ArchiveDir, Path.GetFileName(path));
                if (active)
                {
                    ClearView(false, false);
                    host.ResetBrowser();
                }
                File.Move(path, target);
                SecureFile.Erase(path + ".tmp");
            }
            catch (Exception ex)
            {
                Alert.Show(FindForm(), th, "MinGent could not archive this chat: " + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            titleCache.Remove(path);
            if (string.Equals(settings.AiLastChat, Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)) { settings.AiLastChat = ""; settings.Save(); }
            NotesChanged();
            Changed();
        }

        public string RestoreChat(string path)
        {
            if (string.IsNullOrEmpty(path) || !IsArchived(path) || !File.Exists(path)) return null;
            try
            {
                Directory.CreateDirectory(ChatDir);
                string target = FreeName(ChatDir, Path.GetFileName(path));
                File.Move(path, target);
                try { File.SetLastWriteTimeUtc(target, DateTime.UtcNow); } catch { }
                titleCache.Remove(path);
                NotesChanged();
                Changed();
                return target;
            }
            catch (Exception ex)
            {
                Alert.Show(FindForm(), th, "MinGent could not bring this chat back: " + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        public List<ChatInfo> ListArchived()
        {
            return ListIn(ArchiveDir);
        }

        void NewChatFile(string firstText)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string path = Path.Combine(ChatDir, stamp + ".json");
            for (int n = 2; File.Exists(path) && n < 100; n++) path = Path.Combine(ChatDir, stamp + "-" + n + ".json");
            chatFile = path;
            chatStamp = DateTime.MinValue;
            savedJson = null;
            chatTitle = TitleFrom(firstText);
            titleSet = false;
            NotesChanged();
        }

        static string TitleFrom(string text)
        {
            string t = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            while (t.IndexOf("  ", StringComparison.Ordinal) >= 0) t = t.Replace("  ", " ");
            t = t.TrimStart('#', '>', '-', '*', ' ');
            if (t.Length <= 48) return t;
            int cut = t.LastIndexOf(' ', 48);
            if (cut < 24) cut = 48;
            return t.Substring(0, cut).TrimEnd(',', '.', ';', ':', ' ') + "\u2026";
        }

        void Detach()
        {
            if (running)
            {
                if (cancel != null) cancel.Cancel();
                ChatItem pending = chat.PendingPermission();
                if (pending != null) chat.Resolve(pending, PermissionDecision.Deny);
                ChatItem pq = chat.PendingQuestion();
                if (pq != null) chat.AnswerQuestion(pq, UserAnswer.None());
                running = false;
                liveRun = -1;
                composer.Running = false;
            }
            compacting = false;
            AppHighlight.Hide();
            lock (qGate) queue.Clear();
            queued.Clear();
            if (afterStop.Count > 0 && IsHandleCreated) BeginInvoke((MethodInvoker)RunAfterStop);
            curActivity = null;
            session = new AgentSession();
            approveNext = false;
            session.Perms.Mode = level;
            session.Perms.WebGuard = settings.AiWebGuard;
            session.Perms.SetAutoAllows(settings.AutoAllowList);
            session.Perms.Planning = composer.Plan;
            curAssistant = null;
            curThinking = null;
            toolItems.Clear();
        }

        void DiscardTemporary()
        {
            if (temporary && chat.Items.Count > 0) host.ClearBrowserHistory();
            if (temporary && ownFolder.Length > 0) WorkFolders.Delete(ownFolder, FilesRoot);
        }

        void ClearView(bool temp, bool sameChat)
        {
            ParkQueue();
            DiscardTemporary();
            Detach();
            chat.Clear();
            todo.SetItems(new List<TodoItem>());
            chatFile = null;
            savedJson = null;
            chatTitle = "";
            if (!sameChat) { chatFolder = ""; ownFolder = ""; }
            titleSet = false;
            temporary = temp;
            if (!sameChat) conversation = ++conversations;
            UpdateTemporaryUi();
            curTurn = turnCounter = 0;
            composer.ClearUsage();
            composer.Prompt = null;
            afterRunHint = null;
            composer.Invalidate();
            UpdateEmptyState();
            PerformLayout();
            Invalidate();
            NotesChanged();
        }

        void Changed()
        {
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
            if (ChatsChanged != null) ChatsChanged(this, EventArgs.Empty);
        }

        void WhenIdle(string what, Action act)
        {
            if (!running) { act(); return; }
            DialogResult r = Alert.Choose(FindForm(), th, "The agent is still working in this chat. Stop it and " + what + "?" + (HandOffNote != null ? "\n\n" + HandOffNote : ""), Program.AppName, MessageBoxIcon.Question,
                new string[] { "Stop it", "Keep working" }, new DialogResult[] { DialogResult.Yes, DialogResult.No }, 0, 1);
            if (r != DialogResult.Yes) return;
            if (!running) { act(); return; }
            afterStop.Add(act);
            Stop();
        }

        public void StopThen(Action act)
        {
            if (!running) { act(); return; }
            afterStop.Add(act);
            Stop();
        }

        void RunAfterStop()
        {
            while (afterStop.Count > 0 && !running)
            {
                Action a = afterStop[0];
                afterStop.RemoveAt(0);
                a();
            }
        }

        public Func<AiPanel> HandOff;
        public bool InFront = true;
        public string HandOffNote;
        public bool IsTemporary { get { return temporary; } }
        public bool WaitsForUser { get { return running && (chat.PendingPermission() != null || chat.PendingQuestion() != null); } }

        static readonly object modelGate = new object();
        static AiPanel modelUser;
        public const string ModelBusy = "Waiting for another chat to finish with the model";

        bool TakeModel(bool local, CancelToken ct, Action<string> phase)
        {
            if (!local) return true;
            bool said = false;
            lock (modelGate)
            {
                while (modelUser != null && modelUser != this)
                {
                    if (ct.IsCancelled) return false;
                    if (!said) { said = true; phase(ModelBusy); }
                    Monitor.Wait(modelGate, 250);
                }
                modelUser = this;
            }
            return !ct.IsCancelled;
        }

        void GiveModel()
        {
            lock (modelGate)
            {
                if (modelUser != this) return;
                modelUser = null;
                Monitor.PulseAll(modelGate);
            }
        }

        void WhenFree(string what, Action<AiPanel> act)
        {
            if (!running) { act(this); return; }
            HandOffNote = null;
            AiPanel other = HandOff != null ? HandOff() : null;
            if (other != null) { act(other); return; }
            WhenIdle(what, delegate { act(this); });
            HandOffNote = null;
        }

        public void NewChat()
        {
            WhenFree("start a new chat", delegate (AiPanel p) { p.StartFresh(); });
        }

        void StartFresh()
        {
            bool had = chatFile != null || chat.Items.Count > 0;
            StashDraft();
            SaveChat();
            if (had && ChatLeft != null) ChatLeft();
            ClearView(false, false);
            RestoreDraft();
            if (had) host.ResetBrowser();
            Changed();
            composer.FocusInput();
        }

        public void OpenChat(string path)
        {
            OpenChat(path, null);
        }

        public void OpenChat(string path, string find)
        {
            if (string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase)) { composer.FocusInput(); ShowFound(find); return; }
            WhenFree("open the other chat", delegate (AiPanel p) { p.Open(path); p.ShowFound(find); });
        }

        public void ShowFound(string find)
        {
            if (string.IsNullOrEmpty(find) || !IsHandleCreated) return;
            BeginInvoke(new Action(delegate { chat.Reveal(find); }));
        }

        public void OpenArchived(string path, Action restored)
        {
            WhenFree("open the other chat", delegate (AiPanel p)
            {
                string back = p.RestoreChat(path);
                if (back == null) { p.Changed(); return; }
                if (restored != null) restored();
                p.Open(back);
            });
        }

        void Open(string path)
        {
            SaveChat();
            if (!File.Exists(path)) { Changed(); return; }
            if (ChatLeft != null) ChatLeft();
            StashDraft();
            LoadChat(path);
            RestoreDraft();
            settings.AiLastChat = Path.GetFileName(path);
            settings.Save();
            host.ResetBrowser();
            UpdateEmptyState();
            PerformLayout();
            Invalidate();
            Changed();
            composer.FocusInput();
        }

        public string ChatTitleOf(string path)
        {
            if (string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase)) return chatTitle ?? "";
            DateTime w;
            try { w = File.GetLastWriteTimeUtc(path); } catch { return ""; }
            return ReadTitle(path, w);
        }

        List<string> ChatFacts(string path)
        {
            List<string> l = new List<string>();
            if (string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase)) lock (session.Remembered) l.AddRange(session.Remembered);
            try
            {
                if (File.Exists(path))
                {
                    List<object> mem = Json.List(Json.TryParse(File.ReadAllText(path, Encoding.UTF8)), "mem");
                    if (mem != null)
                        foreach (object o in mem)
                        {
                            string f = o as string;
                            if (!string.IsNullOrEmpty(f) && !l.Contains(f)) l.Add(f);
                        }
                }
            }
            catch { }
            return l;
        }

        static string Things(int n) { return n == 1 ? "the 1 thing" : "the " + n + " things"; }

        public static string NoteNames(List<string> names)
        {
            if (names.Count == 1) return names[0];
            if (names.Count == 2) return names[0] + " and " + names[1];
            if (names.Count == 3) return names[0] + ", " + names[1] + " and " + names[2];
            return names[0] + ", " + names[1] + " and " + (names.Count - 2).ToString(CultureInfo.InvariantCulture) + " more";
        }

        public string DeleteQuestion(string path, out string own)
        {
            bool active = string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase);
            string title = ChatTitleOf(path);
            int facts = MemoryStore.CountPresent(ChatFacts(path));
            string head = active && running ? "The agent is still working in this chat. Stop it and delete the chat?" :
                          "Delete \u201C" + (title.Length > 0 ? title : "Untitled chat") + "\u201D?";
            List<string> notes = host.UnsavedNotes(Path.GetFileName(path));
            own = OwnOf(path);
            if (!WorkFolders.IsOwnFolder(own, FilesRoot)) own = "";
            string task = own.Length > 0 ? Schedule.UsedBy(own) : null;
            if (task != null) own = "";
            int made = own.Length > 0 ? WorkFolders.CountFiles(own) : 0;
            string folder = task != null ? "\n\nIts folder stays, because the scheduled task \u201C" + task + "\u201D works in it." :
                            made == 1 ? "\n\nThe file in its folder is deleted too." :
                            made > 1 ? "\n\nThe " + made.ToString(CultureInfo.InvariantCulture) + " files in its folder are deleted too." :
                            made < 0 ? "\n\nIts folder is deleted too." : "";
            string body = "It is erased from this PC and can't be brought back." +
                          (facts > 0 ? " " + char.ToUpperInvariant(Things(facts)[0]) + Things(facts).Substring(1) + " the agent remembered in this chat " + (facts == 1 ? "is" : "are") + " forgotten too." : "") +
                          folder +
                          (notes != null && notes.Count > 0 ? "\n\nIts notes close with it, and unsaved changes in " + NoteNames(notes) + " are lost." + (folder.Length > 0 ? "" : " Files saved on your PC stay.") : "");
            return head + "\n\n" + body;
        }

        public bool ConfirmAndDelete(string path)
        {
            string own;
            string question = DeleteQuestion(path, out own);
            bool active = string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase);
            if (!Alert.Confirm(FindForm(), th, question, Program.AppName, active && running ? "Stop and delete" : "Delete", true)) return false;
            return DeleteNow(path, own, true);
        }

        public bool DeleteNow(string path, string own, bool tell)
        {
            bool active = string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase);
            List<string> list = ChatFacts(path);
            if (active)
            {
                ClearView(false, false);
                host.ResetBrowser();
            }
            SecureFile.Erase(path + ".tmp");
            bool gone = SecureFile.Erase(path);
            MemoryStore.Forget(list);
            titleCache.Remove(path);
            host.ClearBrowserHistory();
            bool folderGone = !gone || own.Length == 0 || WorkFolders.Delete(own, FilesRoot);
            if (tell && !gone) Alert.Show(FindForm(), th, "MinGent could not erase this chat file. Another program may have it open:\n" + path, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else if (tell && !folderGone) Alert.Show(FindForm(), th, "The chat is deleted, but MinGent could not delete all of its folder. A program may have a file in it open:\n" + own, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (string.Equals(settings.AiLastChat, Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)) { settings.AiLastChat = ""; settings.Save(); }
            if (gone) deletedChats.Add(Path.GetFileName(path));
            NotesChanged();
            Changed();
            return gone;
        }

        public void RenameChat(string path, string title)
        {
            title = (title ?? "").Trim();
            if (title.Length == 0) return;
            if (title.Length > 120) title = title.Substring(0, 120);
            if (string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase))
            {
                chatTitle = title;
                titleSet = true;
                DateTime keep = DateTime.MinValue;
                try { if (File.Exists(path)) keep = File.GetLastWriteTimeUtc(path); } catch { }
                SaveChat();
                try { if (keep != DateTime.MinValue) File.SetLastWriteTimeUtc(path, keep); } catch { }
                Invalidate();
                Changed();
                return;
            }
            try
            {
                DateTime keep = File.GetLastWriteTimeUtc(path);
                Dictionary<string, object> root = Json.TryParse(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
                if (root == null) return;
                root["title"] = title;
                root["titleSet"] = true;
                if (Program.Erased) return;
                string tmp = path + ".tmp";
                if (File.Exists(tmp)) SecureFile.Erase(tmp);
                SecureFile.WriteAll(tmp, Json.Write(root));
                SecureFile.Replace(tmp, path);
                File.SetLastWriteTimeUtc(path, keep);
            }
            catch { }
            titleCache.Remove(path);
            Changed();
        }

        public void DeleteAllChats()
        {
            List<string> facts = new List<string>();
            lock (session.Remembered) facts.AddRange(session.Remembered);
            List<string> folders = new List<string>();
            if (ownFolder.Length > 0) folders.Add(ownFolder);
            ClearView(false, false);
            foreach (string dir in new string[] { ChatDir, ArchiveDir })
            {
                try
                {
                    if (Directory.Exists(dir))
                        foreach (string f in Directory.GetFiles(dir))
                        {
                            string ext = Path.GetExtension(f).ToLowerInvariant();
                            if (ext != ".json" && ext != ".tmp") continue;
                            if (ext == ".json") foreach (string x in ChatFacts(f)) if (!facts.Contains(x)) facts.Add(x);
                            if (ext == ".json") { string o = OwnOf(f); if (o.Length > 0) folders.Add(o); }
                            if (SecureFile.Erase(f) && ext == ".json") deletedChats.Add(Path.GetFileName(f));
                        }
                }
                catch { }
            }
            MemoryStore.Forget(facts);
            foreach (string o in folders) WorkFolders.Delete(o, FilesRoot);
            titleCache.Clear();
            settings.AiLastChat = "";
            settings.Save();
            host.ResetBrowser();
            host.ClearBrowserHistory();
            NotesChanged();
            Changed();
            composer.FocusInput();
        }

        string ReadTitle(string f, DateTime when)
        {
            KeyValuePair<DateTime, string> c;
            if (titleCache.TryGetValue(f, out c) && c.Key == when) return c.Value;
            string title = "", own = "";
            try
            {
                using (StreamReader r = new StreamReader(f, Encoding.UTF8))
                {
                    char[] buf = new char[4000];
                    int len = r.Read(buf, 0, buf.Length);
                    string head = new string(buf, 0, len);
                    System.Text.RegularExpressions.Match mt = System.Text.RegularExpressions.Regex.Match(head, "\"title\":\"((?:[^\"\\\\]|\\\\.)*)\"");
                    if (mt.Success) title = Json.TryParse("\"" + mt.Groups[1].Value + "\"") as string ?? "";
                    System.Text.RegularExpressions.Match mf = System.Text.RegularExpressions.Regex.Match(head, "^\\{\"version\":\\d+,\"title\":\"(?:[^\"\\\\]|\\\\.)*\",\"folder\":\"((?:[^\"\\\\]|\\\\.)*)\"(?:,\"own\":\"((?:[^\"\\\\]|\\\\.)*)\")?");
                    if (mf.Success && mf.Groups[2].Success) own = Program.FromStored(Json.TryParse("\"" + mf.Groups[2].Value + "\"") as string ?? "");
                }
            }
            catch { }
            titleCache[f] = new KeyValuePair<DateTime, string>(when, title);
            ownCache[f] = new KeyValuePair<DateTime, string>(when, own);
            return title;
        }

        readonly Dictionary<string, KeyValuePair<DateTime, string>> ownCache = new Dictionary<string, KeyValuePair<DateTime, string>>(StringComparer.OrdinalIgnoreCase);

        string ReadOwn(string f, DateTime when)
        {
            KeyValuePair<DateTime, string> c;
            if (!ownCache.TryGetValue(f, out c) || c.Key != when) { titleCache.Remove(f); ReadTitle(f, when); }
            return ownCache.TryGetValue(f, out c) && c.Key == when ? c.Value : "";
        }

        string OwnOf(string path)
        {
            if (string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase)) return ownFolder;
            DateTime w;
            try { w = File.GetLastWriteTimeUtc(path); } catch { return ""; }
            return WorkFolders.Clean(ReadOwn(path, w)) ?? "";
        }


        void RecoverTemps()
        {
            string[] temps;
            try { temps = Directory.Exists(ChatDir) ? Directory.GetFiles(ChatDir, "*.json.tmp") : new string[0]; } catch { return; }
            foreach (string t in temps)
            {
                string target = t.Substring(0, t.Length - 4);
                if (string.Equals(target, chatFile, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    bool tmpOk = Json.TryParse(File.ReadAllText(t, Encoding.UTF8)) is Dictionary<string, object>;
                    bool targetOk = File.Exists(target) && Json.TryParse(File.ReadAllText(target, Encoding.UTF8)) is Dictionary<string, object>;
                    bool newer = tmpOk && targetOk && File.GetLastWriteTimeUtc(t) > File.GetLastWriteTimeUtc(target);
                    if (tmpOk && (!targetOk || newer)) SecureFile.Replace(t, target);
                    else SecureFile.Erase(t);
                }
                catch { }
            }
        }

        public List<ChatInfo> ListChats()
        {
            RecoverTemps();
            return ListIn(ChatDir);
        }

        List<ChatInfo> ListIn(string dir)
        {
            List<ChatInfo> list = new List<ChatInfo>();
            string[] files = new string[0];
            try { if (Directory.Exists(dir)) files = Directory.GetFiles(dir, "*.json"); } catch { }
            foreach (string f in files)
            {
                DateTime w;
                try { w = File.GetLastWriteTimeUtc(f); } catch { continue; }
                ChatInfo c = new ChatInfo();
                c.Path = f;
                c.When = w.ToLocalTime();
                bool open = string.Equals(f, chatFile, StringComparison.OrdinalIgnoreCase);
                c.Title = open && (chatTitle ?? "").Length > 0 ? chatTitle : ReadTitle(f, w);
                list.Add(c);
            }
            list.Sort(delegate (ChatInfo a, ChatInfo b) { return b.When.CompareTo(a.When); });
            return list;
        }

        string savedJson;

        string ChatJson()
        {
            Dictionary<string, object> root = Json.O("version", 2, "title", chatTitle, "folder", Program.ToStored(chatFolder) ?? "", "own", Program.ToStored(ownFolder) ?? "", "model", settings.AiModel ?? "", "summary", session.Summary ?? "");
            if (titleSet) root["titleSet"] = true;
            List<object> items = new List<object>();
            foreach (ChatItem it in chat.Items)
            {
                if ((it.Kind == ChatKind.Permission || it.Kind == ChatKind.Question) && it.Decision < 0) continue;
                if (it.Kind == ChatKind.User && it.Queued) continue;
                Dictionary<string, object> o = Json.O("k", (int)it.Kind, "t", Clip(it.Text, 200000));
                if (it.Kind == ChatKind.Tool) { o["l"] = it.Label; o["s"] = it.Summary; o["d"] = Clip(it.Detail, it.Under != null ? 8000 : 20000); o["st"] = it.Status; o["i"] = it.Icon; if (it.Report.Length > 0) o["rp"] = Clip(it.Report, 20000); if (it.Under != null) o["up"] = true; }
                if (it.Kind == ChatKind.Thinking) o["sec"] = it.Seconds;
                if (it.Kind == ChatKind.Assistant && it.Speed > 0) { o["sp"] = Math.Round(it.Speed, 1); if (it.FirstToken > 0) o["ft"] = Math.Round(it.FirstToken, 2); if (it.SpeedGuess) o["spg"] = true; if (it.Cached >= 0) o["ci"] = it.Cached; }
                if (it.Kind == ChatKind.Activity) { o["sec"] = it.Seconds + (it.Running ? Math.Max(0, (DateTime.UtcNow - it.Started).TotalSeconds) : 0); if (it.Stopped) o["stp"] = true; if (!string.IsNullOrEmpty(it.Label)) o["l"] = it.Label; }
                if (it.Kind == ChatKind.Permission) { o["l"] = it.Ask.Title; o["dec"] = it.Decision; if (!string.IsNullOrEmpty(it.Ask.Summary)) o["sm"] = it.Ask.Summary; }
                if (it.Kind == ChatKind.Question) { o["l"] = it.Question != null ? it.Question.Title : ""; o["dec"] = it.Decision; if (it.Question != null && it.Question.Wait) o["w"] = true; }
                if (it.Kind == ChatKind.User && it.ContextLabel != null) o["c"] = it.ContextLabel;
                if (it.Kind == ChatKind.User && it.Attachments != null && it.Attachments.Count > 0) o["at"] = Attachments.ToJson(it.Attachments);
                if (it.Kind == ChatKind.User && it.Turn > 0) o["tn"] = it.Turn;
                if (it.Kind == ChatKind.User && it.MidRun) o["mid"] = true;
                if (it.Kind == ChatKind.Notice) o["lv"] = it.Level;
                if (it.Draft && (it.Kind == ChatKind.Notice || it.Kind == ChatKind.Assistant)) o["df"] = true;
                if (it.Whole && it.Kind == ChatKind.Assistant) o["wh"] = true;
                if (it.Kind == ChatKind.Footer) { o["u"] = true; if (it.Undone) o["ud"] = true; if (!string.IsNullOrEmpty(it.UndoneText)) o["ut"] = it.UndoneText; if (!it.Undone && it.UndoKey != null) o["uk"] = it.UndoKey; }
                items.Add(o);
            }
            root["items"] = items;
            if (session.Perms.Tainted) root["tainted"] = true;
            if (session.SummaryInTask) root["summaryTask"] = true;
            if (session.EarlierWords.Count > 0) root["words"] = new List<object>(session.EarlierWords.ToArray());
            if (session.Archive.Count > 0) root["archive"] = new List<object>(session.Archive.ToArray());
            lock (session.Remembered) if (session.Remembered.Count > 0) root["mem"] = new List<object>(session.Remembered.ToArray());
            List<object> hist = new List<object>();
            Msg[] snapshot = null;
            for (int attempt = 0; attempt < 3 && snapshot == null; attempt++)
            {
                try { snapshot = session.History.ToArray(); }
                catch { Thread.Sleep(20); }
            }
            if (snapshot == null) return null;
            foreach (Msg m in snapshot)
            {
                if (m == null) continue;
                Dictionary<string, object> o = Json.O("r", m.Role, "t", Clip(m.Text, 400000));
                if (m.Turn != 0) o["tn"] = m.Turn;
                if (m.Compact != null) o["c"] = m.Compact;
                if (m.Hidden) o["h"] = true;
                if (m.SentBack) o["sb"] = true;
                if (m.ToolCallId != null) { o["id"] = m.ToolCallId; o["n"] = m.ToolName ?? ""; o["e"] = m.ToolError; }
                if (m.ToolCalls != null && m.ToolCalls.Count > 0)
                {
                    List<object> calls = new List<object>();
                    foreach (ToolCall c in m.ToolCalls)
                    {
                        Dictionary<string, object> co = Json.O("id", c.Id, "n", c.Name, "a", c.Arguments);
                        if (!string.IsNullOrEmpty(c.Signature)) co["sg"] = c.Signature;
                        calls.Add(co);
                    }
                    o["calls"] = calls;
                }
                if (m.Images != null && m.Images.Count > 0) o["t"] = (m.Text ?? "") + "\n(" + (m.Images.Count == 1 ? "a picture was" : m.Images.Count + " pictures were") + " attached here)";
                hist.Add(o);
            }
            root["history"] = hist;
            return Json.Write(root);
        }

        public void SaveChat()
        {
            if (Program.Erased || temporary || chatFile == null || chat.Items.Count == 0) return;
            try
            {
                string json = ChatJson();
                if (json == null) return;
                Directory.CreateDirectory(ChatDir);
                bool exists = File.Exists(chatFile);
                bool deletedElsewhere = !exists && chatStamp != DateTime.MinValue;
                if (json == savedJson && (exists || deletedElsewhere))
                {
                    if (InFront) { settings.AiLastChat = exists ? Path.GetFileName(chatFile) : ""; settings.Save(); }
                    return;
                }
                if (deletedElsewhere || ChangedElsewhere())
                {
                    string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                    string fork = Path.Combine(ChatDir, stamp + "-copy.json");
                    for (int n = 2; File.Exists(fork) && n < 100; n++) fork = Path.Combine(ChatDir, stamp + "-copy" + n + ".json");
                    chatFile = fork;
                }
                string tmp = chatFile + ".tmp";
                if (File.Exists(tmp)) SecureFile.Erase(tmp);
                SecureFile.WriteAll(tmp, json);
                SecureFile.Replace(tmp, chatFile);
                savedJson = json;
                try { chatStamp = File.GetLastWriteTimeUtc(chatFile); } catch { chatStamp = DateTime.MinValue; }
                titleCache.Remove(chatFile);
                if (InFront) settings.AiLastChat = Path.GetFileName(chatFile);
                settings.Save();
                Prune();
            }
            catch { }
            if (ChatsChanged != null) ChatsChanged(this, EventArgs.Empty);
        }

        static string Clip(string s, int n) { s = s ?? ""; return s.Length > n ? s.Substring(0, n) : s; }

        DateTime chatStamp = DateTime.MinValue;

        bool ChangedElsewhere()
        {
            try { return chatStamp != DateTime.MinValue && File.Exists(chatFile) && File.GetLastWriteTimeUtc(chatFile) > chatStamp; }
            catch { return false; }
        }

        void Prune()
        {
            try
            {
                string[] files = Directory.GetFiles(ChatDir, "*.json");
                if (files.Length <= 200) return;
                List<KeyValuePair<DateTime, string>> list = new List<KeyValuePair<DateTime, string>>();
                foreach (string f in files) { try { list.Add(new KeyValuePair<DateTime, string>(File.GetLastWriteTimeUtc(f), f)); } catch { } }
                list.Sort(delegate (KeyValuePair<DateTime, string> a, KeyValuePair<DateTime, string> b) { return a.Key.CompareTo(b.Key); });
                for (int i = 0; i < list.Count - 200; i++)
                {
                    if (string.Equals(list[i].Value, chatFile, StringComparison.OrdinalIgnoreCase)) continue;
                    SecureFile.Erase(list[i].Value);
                }
            }
            catch { }
        }

        void LoadLastChat()
        {
            if (string.IsNullOrEmpty(settings.AiLastChat)) return;
            string p = Path.Combine(ChatDir, settings.AiLastChat);
            if (File.Exists(p)) LoadChat(p);
        }

        void LoadChat(string path)
        {
            object root;
            try { root = Json.TryParse(File.ReadAllText(path, Encoding.UTF8)); } catch { return; }
            if (!(root is Dictionary<string, object>)) return;
            ParkQueue();
            DiscardTemporary();
            Detach();
            temporary = false;
            UpdateTemporaryUi();
            todo.SetItems(new List<TodoItem>());
            composer.ClearUsage();
            composer.Prompt = null;
            afterRunHint = null;
            composer.Invalidate();
            chat.Clear();
            string summary = Json.Str(root, "summary");
            session.Summary = string.IsNullOrEmpty(summary) ? null : summary;
            session.SummaryInTask = session.Summary != null && Json.Bool(root, "summaryTask");
            session.TaskRequest = null;
            session.EarlierWords = new List<string>();
            List<object> words = session.Summary != null ? Json.List(root, "words") : null;
            if (words != null) foreach (object w in words) if (w is string && ((string)w).Length > 0) session.EarlierWords.Add((string)w);
            session.Archive = new List<string>();
            List<object> kept = session.Summary != null ? Json.List(root, "archive") : null;
            if (kept != null) foreach (object w in kept) if (w is string && ((string)w).Length > 0) session.Archive.Add((string)w);
            List<object> items = Json.List(root, "items");
            List<ChatItem> loaded = new List<ChatItem>();
            ChatItem card = null;
            if (items != null)
                foreach (object o in items)
                {
                    ChatItem it = new ChatItem();
                    int k = Json.Int(o, "k");
                    if (k < 0 || k > (int)ChatKind.Question) continue;
                    it.Kind = (ChatKind)k;
                    it.Text = Json.Str(o, "t") ?? "";
                    if (it.Kind == ChatKind.Tool)
                    {
                        it.Label = Json.Str(o, "l") ?? ""; it.Summary = Json.Str(o, "s") ?? ""; it.Detail = Json.Str(o, "d") ?? ""; it.Report = Json.Str(o, "rp") ?? ""; it.Status = Json.Int(o, "st"); it.Icon = Json.Str(o, "i") ?? "dot"; if (it.Status == 0) it.Status = 3;
                        if (Json.Bool(o, "up")) it.Under = card;
                        else if (it.Icon == "branch") card = it;
                    }
                    if (it.Kind == ChatKind.Thinking) it.Seconds = Json.Num(o, "sec");
                    if (it.Kind == ChatKind.Assistant) { it.Speed = Json.Num(o, "sp"); it.FirstToken = Json.Num(o, "ft"); it.SpeedGuess = Json.Bool(o, "spg"); it.Cached = Json.Get(o, "ci") != null ? Json.Int(o, "ci") : -1; }
                    if (it.Kind == ChatKind.Activity) { it.Seconds = Json.Num(o, "sec"); it.Stopped = Json.Bool(o, "stp"); it.Label = Json.Str(o, "l") ?? ""; }
                    if (it.Kind == ChatKind.Permission) { it.Ask = new PermissionAsk(); it.Ask.Title = Json.Str(o, "l") ?? ""; it.Ask.Summary = PermissionAsk.PlainSummary(Json.Str(o, "sm"), 160); it.Decision = Json.Int(o, "dec"); if (it.Decision < 0) continue; }
                    if (it.Kind == ChatKind.Question) { it.Question = new UserQuestion(); it.Question.Title = Json.Str(o, "l") ?? ""; it.Question.Wait = Json.Bool(o, "w"); it.Decision = Json.Int(o, "dec"); if (it.Decision < 0) continue; }
                    if (it.Kind == ChatKind.User) { it.ContextLabel = Json.Str(o, "c"); it.MidRun = Json.Bool(o, "mid"); it.Turn = Json.Int(o, "tn"); it.Attachments = Attachments.FromJson(Json.Get(o, "at")); }
                    if (it.Kind == ChatKind.Notice) it.Level = Json.Int(o, "lv");
                    if (it.Kind == ChatKind.Notice || it.Kind == ChatKind.Assistant) it.Draft = Json.Bool(o, "df");
                    if (it.Kind == ChatKind.Assistant) it.Whole = Json.Bool(o, "wh");
                    if (it.Kind == ChatKind.Footer) { it.Undone = Json.Bool(o, "ud"); it.UndoneText = Json.Str(o, "ut"); it.Action = null; ReviveUndo(it, Json.Str(o, "uk")); }
                    if (it.Kind == ChatKind.Error) continue;
                    loaded.Add(it);
                }
            AddActivities(loaded);
            chat.Items.AddRange(loaded);
            List<object> hist = Json.List(root, "history");
            if (hist != null)
                foreach (object o in hist)
                {
                    Msg m = new Msg(Json.Str(o, "r") ?? "user", Json.Str(o, "t") ?? "");
                    m.Turn = Json.Int(o, "tn");
                    m.Compact = Json.Str(o, "c");
                    m.Hidden = Json.Bool(o, "h");
                    m.SentBack = m.Hidden && Json.Bool(o, "sb");
                    if (Json.Get(o, "id") != null) { m.ToolCallId = Json.Str(o, "id"); m.ToolName = Json.Str(o, "n"); m.ToolError = Json.Bool(o, "e"); }
                    List<object> calls = Json.List(o, "calls");
                    if (calls != null)
                    {
                        m.ToolCalls = new List<ToolCall>();
                        foreach (object c in calls)
                        {
                            ToolCall tc = new ToolCall();
                            tc.Id = Json.Str(c, "id") ?? "";
                            tc.Name = Json.Str(c, "n") ?? "";
                            tc.Arguments = Json.Str(c, "a") ?? "{}";
                            tc.Signature = Json.Str(c, "sg");
                            m.ToolCalls.Add(tc);
                        }
                    }
                    session.History.Add(m);
                }
            AgentSession.RepairHistory(session.History);
            if (session.SummaryInTask && session.History.Count > 0 && session.History[0].Role == "user") session.TaskRequest = session.History[0];
            turnCounter = MapTurns(loaded, session.History);
            curTurn = turnCounter;
            session.RestoreTaint();
            List<object> mem = Json.List(root, "mem");
            if (mem != null) lock (session.Remembered) foreach (object o in mem) { string f = o as string; if (!string.IsNullOrEmpty(f) && !session.Remembered.Contains(f)) session.Remembered.Add(f); }
            if (Json.Bool(root, "tainted") && !session.Perms.Tainted)
            {
                session.Perms.Tainted = true;
                session.Perms.OnlyApp = "";
                session.Perms.TaintSource = "web content read earlier in this chat";
            }
            chatFile = path;
            try { chatStamp = File.GetLastWriteTimeUtc(path); } catch { chatStamp = DateTime.MinValue; }
            chatTitle = Json.Str(root, "title") ?? "";
            chatFolder = WorkFolders.Clean(Program.FromStored(Json.Str(root, "folder"))) ?? "";
            ownFolder = WorkFolders.Clean(Program.FromStored(Json.Str(root, "own"))) ?? "";
            titleSet = Json.Bool(root, "titleSet");
            savedJson = null;
            try { savedJson = ChatJson(); } catch { }
            chat.ScrollToEnd();
            chat.Changed(chat.Items.Count > 0 ? chat.Items[chat.Items.Count - 1] : new ChatItem());
            PerformLayout();
            conversation = ++conversations;
            NotesChanged();
        }

        void StampTurns()
        {
            if (curTurn <= 0) return;
            Msg[] all;
            try { all = session.History.ToArray(); } catch { return; }
            foreach (Msg m in all) if (m != null && m.Turn == 0) m.Turn = curTurn;
        }

        static int MapTurns(List<ChatItem> items, List<Msg> history)
        {
            List<ChatItem> users = new List<ChatItem>();
            foreach (ChatItem it in items) if (it.Kind == ChatKind.User && !it.MidRun) users.Add(it);
            int max = 0;
            foreach (ChatItem u in users) max = Math.Max(max, u.Turn);
            foreach (Msg m in history) max = Math.Max(max, m.Turn);
            bool itemsKnown = true;
            foreach (ChatItem u in users) if (u.Turn <= 0) itemsKnown = false;
            bool historyKnown = true;
            foreach (Msg m in history) if (m.Turn == 0) historyKnown = false;
            if (itemsKnown && historyKnown) return max;
            if (!itemsKnown)
            {
                int n = 0;
                foreach (ChatItem u in users) u.Turn = ++n;
                max = Math.Max(max, n);
                foreach (Msg m in history) m.Turn = 0;
            }
            int cur = -1, next = 0;
            foreach (Msg m in history)
            {
                if (m.Turn != 0) { cur = m.Turn; continue; }
                if (m.Role == "user" && !m.Hidden)
                {
                    string body = (m.Compact ?? m.Text ?? "").Trim();
                    string full = (m.Text ?? "").TrimEnd();
                    for (int k = next; k < users.Count; k++)
                    {
                        string t = (users[k].Text ?? "").Trim();
                        if (t.Length == 0) continue;
                        if (body == t || full == t || full.EndsWith("\n" + t, StringComparison.Ordinal))
                        {
                            cur = users[k].Turn;
                            next = k + 1;
                            break;
                        }
                    }
                }
                m.Turn = cur;
            }
            return max;
        }

        int TurnEnd(int start)
        {
            int k = start + 1;
            while (k < chat.Items.Count && !(chat.Items[k].Kind == ChatKind.User && !chat.Items[k].MidRun)) k++;
            return k;
        }

        bool HistoryHas(int turn)
        {
            foreach (Msg m in session.History) if (m.Turn == turn) return true;
            return false;
        }

        bool Summarized(int turn)
        {
            if (session.Summary == null || HistoryHas(turn)) return false;
            foreach (Msg m in session.History) if (m.Turn > 0) return turn < m.Turn;
            return true;
        }

        List<ChatItem> UndoableFooters(int from)
        {
            List<ChatItem> l = new List<ChatItem>();
            for (int k = from; k < chat.Items.Count; k++)
            {
                ChatItem it = chat.Items[k];
                if (it.Kind == ChatKind.Footer && it.Action != null && !it.Undone && it.Changes != null) l.Add(it);
            }
            return l;
        }

        static bool RemovesTodos(List<ChatItem> items, int from, int to)
        {
            for (int k = from; k < to && k < items.Count; k++) if (items[k].Kind == ChatKind.Tool && items[k].Icon == "checklist") return true;
            return false;
        }

        void RecomputeTodos()
        {
            List<TodoItem> found = null;
            for (int i = session.History.Count - 1; i >= 0 && found == null; i--)
            {
                Msg m = session.History[i];
                if (m.Role != "assistant" || m.ToolCalls == null) continue;
                for (int k = m.ToolCalls.Count - 1; k >= 0; k--)
                {
                    ToolCall c = m.ToolCalls[k];
                    if (c.Name != "todo_write" || c.Args == null) continue;
                    object raw;
                    if (c.Args.TryGetValue("todos", out raw)) found = TodoTool.Parse(raw);
                    if (found != null) break;
                }
            }
            session.Todos = found ?? new List<TodoItem>();
            todo.SetItems(new List<TodoItem>(session.Todos));
        }

        void RemoveItems(int from, int to)
        {
            to = Math.Min(to, chat.Items.Count);
            if (from < 0 || from >= to) return;
            ChatItem last = chat.Items[to - 1];
            chat.Items.RemoveRange(from, to - from);
            chat.Changed(last);
        }

        void AfterHistoryEdit(bool todosTouched)
        {
            session.ReadFiles.Clear();
            session.EditFailures.Clear();
            if (todosTouched) RecomputeTodos();
            composer.ClearUsage();
            composer.Invalidate();
            PerformLayout();
        }

        string UndoFooters(List<ChatItem> feet)
        {
            int reverted = 0, kept = 0;
            for (int i = feet.Count - 1; i >= 0; i--)
            {
                ChatItem f = feet[i];
                int r, k;
                try { host.UndoRun(f.RunId, f.Changes, out r, out k); } catch { r = 0; k = 0; }
                f.Undone = true;
                DropUndo(f.UndoKey);
                reverted += r;
                kept += k;
            }
            if (reverted == 0 && kept == 0) return null;
            string s = "Undid the file changes from the removed replies" + (reverted > 0 ? " (" + reverted + (reverted == 1 ? " file" : " files") + ")" : "") + ".";
            if (kept > 0) s += " " + kept + (kept == 1 ? " file was" : " files were") + " changed again since, so " + (kept == 1 ? "it was" : "they were") + " kept as is.";
            return s;
        }

        int LaterTurns(int index)
        {
            int n = 0;
            for (int k = index + 1; k < chat.Items.Count; k++) if (chat.Items[k].Kind == ChatKind.User && !chat.Items[k].MidRun) n++;
            return n;
        }

        bool EditTurn(ChatItem user, string text)
        {
            return Resend(user, text, false);
        }

        void RetryAnswer(ChatItem answer)
        {
            if (running) return;
            int i = chat.Items.IndexOf(answer);
            for (int k = i; k >= 0; k--)
            {
                ChatItem it = chat.Items[k];
                if (it.Kind == ChatKind.User && !it.MidRun) { Resend(it, it.Text, true); return; }
            }
        }

        string MidRunTexts(int start)
        {
            List<string> l = new List<string>();
            int end = TurnEnd(start);
            for (int k = start + 1; k < end; k++)
            {
                ChatItem it = chat.Items[k];
                if (it.Kind == ChatKind.User && it.MidRun && !it.Queued && it.Text.Trim().Length > 0) l.Add(it.Text.Trim());
            }
            return l.Count > 0 ? string.Join("\n\n", l.ToArray()) : null;
        }

        List<Attachment> MidRunAttachments(int start)
        {
            List<Attachment> l = new List<Attachment>();
            int end = TurnEnd(start);
            for (int k = start + 1; k < end; k++)
            {
                ChatItem it = chat.Items[k];
                if (it.Kind == ChatKind.User && it.MidRun && !it.Queued && it.Attachments != null) l.AddRange(it.Attachments);
            }
            return l.Count > 0 ? l : null;
        }

        static List<Attachment> Revive(List<Attachment> list, ref int lost, List<string> gone)
        {
            List<Attachment> r = new List<Attachment>();
            if (list == null) return r;
            foreach (Attachment a in list)
            {
                if (a.Path != null && !File.Exists(a.Path) && !Directory.Exists(a.Path)) { gone.Add(a.Name); continue; }
                if (!a.Picture || a.Image != null) { r.Add(a); continue; }
                string err;
                ImageData img = a.Path != null ? ToolKit.LoadImage(a.Path, out err) : null;
                if (img == null) { if (a.Path == null) lost++; else gone.Add(a.Name); continue; }
                Attachment c = new Attachment();
                c.Path = a.Path; c.Name = a.Name; c.Size = a.Size; c.Folder = a.Folder; c.Preview = a.Preview; c.Image = img;
                r.Add(c);
            }
            return r;
        }

        bool Resend(ChatItem user, string text, bool retry)
        {
            if (running) return false;
            int i = chat.Items.IndexOf(user);
            if (i < 0) return true;
            int turn = user.Turn;
            if (Summarized(turn))
            {
                Alert.Show(FindForm(), th, "This message is from before the conversation was summarized to save space, so it can't be " + (retry ? "run again" : "edited") + ".\n\nCopy it into a new message instead.", Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            int later = LaterTurns(i);
            List<ChatItem> feet = UndoableFooters(i);
            string extra = MidRunTexts(i);
            List<Attachment> extraFiles = MidRunAttachments(i);
            if (extra == null && extraFiles != null) extra = "";
            bool undo = false;
            string head = retry ? "Run this message again?" : later > 0 ? "Send the edited message?" : null;
            string what = later > 0 ? "The reply and the " + (later == 1 ? "message after it are" : later + " messages after it are") + " removed from the chat." : "The reply is replaced.";
            if (extra != null) what += retry ? " What you sent while it worked is sent again with it." : " What you sent while it worked goes back in the message box.";
            if (feet.Count > 0)
            {
                DialogResult r = Alert.Choose(FindForm(), th, (head ?? "Send the edited message?") + "\n\n" + what + " The agent changed files after this message. Undo those changes first?", Program.AppName, MessageBoxIcon.Question,
                    new string[] { "Undo changes", "Keep changes", "Cancel" }, new DialogResult[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel }, 0, 2);
                if (r == DialogResult.Cancel || r == DialogResult.None) return false;
                undo = r == DialogResult.Yes;
            }
            else if (later > 0)
            {
                if (!Alert.Confirm(FindForm(), th, head + "\n\n" + what, Program.AppName, retry ? "Run again" : "Send", false)) return false;
            }
            ParkQueue();
            if (running || chat.Items.IndexOf(user) != i) return false;
            if (!string.IsNullOrEmpty(extra) && retry) text = text.Length > 0 ? text + "\n\n" + extra : extra;
            Msg original = null;
            foreach (Msg m in session.History) if (m.Turn == turn && m.Role == "user") { original = m; break; }
            string ctxText = AgentSession.ContextOf(original);
            string label = ctxText != null ? user.ContextLabel : null;
            int lost = 0;
            List<string> gone = new List<string>();
            List<Attachment> atts = Revive(user.Attachments, ref lost, gone);
            if (retry && extraFiles != null) atts.AddRange(Revive(extraFiles, ref lost, gone));
            string undone = undo ? UndoFooters(feet) : null;
            bool todos = RemovesTodos(chat.Items, i, chat.Items.Count);
            if (chat.Editing) chat.CancelEdit();
            RemoveItems(i, chat.Items.Count);
            int cut = session.History.Count;
            for (int k = 0; k < session.History.Count; k++) if (session.History[k].Turn >= turn || session.History[k].Turn == 0) { cut = k; break; }
            if (cut < session.History.Count)
            {
                foreach (Msg m in session.History.GetRange(cut, session.History.Count - cut))
                    if (m.ToolCalls != null) foreach (ToolCall c in m.ToolCalls) if (c.Name == "todo_write") todos = true;
                session.History.RemoveRange(cut, session.History.Count - cut);
            }
            session.HistoryCut(turn, false);
            AfterHistoryEdit(todos);
            if (undone != null) Notice(undone, 0);
            StartRun(text, atts, ctxText, label, null);
            if (extra != null && !retry) Park(extra, extraFiles);
            if (lost > 0) Notice((lost == 1 ? "A pasted picture is" : lost + " pasted pictures are") + " not kept after the chat is closed, so " + (lost == 1 ? "it was" : "they were") + " not sent again. Paste " + (lost == 1 ? "it" : "them") + " again if the agent needs " + (lost == 1 ? "it." : "them."), 1);
            if (gone.Count > 0) Notice((gone.Count == 1 ? "\"" + gone[0] + "\" no longer exists, so it was" : gone.Count + " attached files no longer exist (" + string.Join(", ", gone.ToArray()) + "), so they were") + " not sent again.", 1);
            return true;
        }

        void DeleteTurn(ChatItem user)
        {
            if (running) return;
            int i = chat.Items.IndexOf(user);
            if (i < 0) return;
            int others = 0;
            foreach (ChatItem it in chat.Items) if (it != user && it.Kind == ChatKind.User && !it.MidRun) others++;
            if (others == 0)
            {
                if (chatFile != null && File.Exists(chatFile)) ConfirmAndDelete(chatFile);
                else if (Alert.Confirm(FindForm(), th, "Delete this message?\n\nIt's the only one, so the chat is cleared.", Program.AppName, "Delete", true))
                {
                    bool keep = temporary;
                    ClearView(keep, keep);
                    if (keep)
                    {
                        temporary = true;
                        UpdateTemporaryUi();
                        UpdateEmptyState();
                        PerformLayout();
                        Invalidate();
                    }
                    Changed();
                }
                return;
            }
            int end = TurnEnd(i);
            bool changed = false;
            for (int k = i; k < end; k++) if (chat.Items[k].Kind == ChatKind.Footer && !chat.Items[k].Undone) changed = true;
            string body = "They are removed from this chat for good.";
            if (changed) body += " Files the agent changed stay as they are; use Undo under the reply first if you want them back.";
            if (Summarized(user.Turn)) body += " The summary the agent keeps of older messages may still mention them.";
            if (!Alert.Confirm(FindForm(), th, "Delete this message and its reply?\n\n" + body, Program.AppName, "Delete", true)) return;
            if (running) return;
            ParkQueue();
            i = chat.Items.IndexOf(user);
            if (i < 0) return;
            end = TurnEnd(i);
            bool todos = RemovesTodos(chat.Items, i, end);
            int turn = user.Turn;
            foreach (Msg m in session.History)
                if (m.Turn == turn && m.ToolCalls != null) foreach (ToolCall c in m.ToolCalls) if (c.Name == "todo_write") todos = true;
            RemoveItems(i, end);
            session.History.RemoveAll(delegate (Msg m) { return m.Turn == turn; });
            session.HistoryCut(turn, true);
            AfterHistoryEdit(todos);
            SaveChat();
            Changed();
        }

        static void AddActivities(List<ChatItem> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Kind != ChatKind.User || items[i].MidRun) continue;
                int e = i + 1;
                bool steps = false, has = false;
                while (e < items.Count && !(items[e].Kind == ChatKind.User && !items[e].MidRun))
                {
                    if (items[e].Kind == ChatKind.Activity) has = true;
                    if (items[e].Kind == ChatKind.Tool || items[e].Kind == ChatKind.Thinking) steps = true;
                    e++;
                }
                if (has || !steps) continue;
                ChatItem a = new ChatItem();
                a.Kind = ChatKind.Activity;
                double secs = 0;
                for (int k = i + 1; k < e; k++) if (items[k].Kind == ChatKind.Thinking) secs += items[k].Seconds;
                a.Seconds = secs;
                items.Insert(i + 1, a);
            }
        }

        void ShowMore()
        {
            ContextMenuStrip m = Menus.Create(th);
            m.ShowCheckMargin = true;
            bool saved = chatFile != null && File.Exists(chatFile);
            ToolStripMenuItem rename = Menus.Item("Rename chat...", false, delegate { if (RenameRequested != null) RenameRequested(this, EventArgs.Empty); });
            ToolStripMenuItem delete = Menus.Item("Delete chat", false, delegate { if (DeleteRequested != null) DeleteRequested(this, EventArgs.Empty); });
            rename.Enabled = delete.Enabled = saved;
            m.Items.Add(rename);
            m.Items.Add(delete);
            m.Items.Add(Menus.Item("Copy the conversation", false, delegate { try { string t = chat.Transcript(); if (t.Length > 0) Clipboard.SetText(t); } catch { } }));
            ToolStripMenuItem compact = Menus.Item("Compact the conversation", false, delegate { CompactNow(); });
            compact.Enabled = !running && session.UserTurns() >= 2;
            m.Items.Add(compact);
            if (chat.Items.Count == 0 && !running) m.Items.Add(Menus.Item("Temporary chat", temporary, delegate { ToggleTemporary(); }));
            else if (temporary) m.Items.Add(Menus.Item("Keep this chat", false, delegate { KeepTemporary(); }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Menus.Item("Show thinking", settings.AiShowThinking, delegate { settings.AiShowThinking = !settings.AiShowThinking; settings.Save(); }));
            m.Items.Add(Menus.Item("Send the notes selection with messages", settings.AiSendContext, delegate { settings.AiSendContext = !settings.AiSendContext; settings.Save(); if (ContextToggled != null) ContextToggled(this, EventArgs.Empty); }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Menus.Item("Open the work folder", false, delegate { OpenWorkFolder(); }));
            ToolStripMenuItem elsewhere = Menus.Item("Work in another folder...", false, delegate { BeginInvoke(new Action(ChooseFolder)); });
            elsewhere.Enabled = !running;
            m.Items.Add(elsewhere);
            if (ElsewhereFolder)
            {
                ToolStripMenuItem back = Menus.Item("Work in its own folder again", false, delegate { SetChatFolder("", true); });
                back.Enabled = !running;
                m.Items.Add(back);
            }
            m.Items.Add(Menus.Item("Settings...", false, delegate { host.ShowSettings(); }));
            m.Closed += delegate { BeginInvoke(new Action(delegate { m.Dispose(); })); };
            m.Show(bMore, new Point(bMore.Width, bMore.Height + UI.S(2)), ToolStripDropDownDirection.BelowLeft);
        }

        public event EventHandler RenameRequested, DeleteRequested, ContextToggled, CloseClicked;

        bool temporary;

        public bool Temporary { get { return temporary; } }

        void UpdateTemporaryUi()
        {
            if (temporary) BrowserData.Mark(BrowserData.TemporaryMarker);
            else BrowserData.Unmark(BrowserData.TemporaryMarker);
            bTemp.Checked = temporary;
            bTemp.Visible = temporary || EmptyLayout;
            tip.SetToolTip(bTemp, temporary
                ? (chat.Items.Count == 0 ? "Temporary chat is on: this chat won't be saved and memory stays off. Click to turn it off." : "Temporary chat: not saved. Click to keep it or end it.")
                : "Temporary chat: not saved to your chats, and memory stays off");
            bTemp.Invalidate();
        }

        void ToggleTemporary()
        {
            if (chat.Items.Count == 0 && !running)
            {
                temporary = !temporary;
                if (temporary)
                {
                    chatFile = null;
                    savedJson = null;
                    chatTitle = "";
                }
                conversation = ++conversations;
                NotesChanged();
                UpdateTemporaryUi();
                UpdateEmptyState();
                PerformLayout();
                Invalidate();
                composer.FocusInput();
                return;
            }
            UpdateTemporaryUi();
            if (!temporary) return;
            ContextMenuStrip m = Menus.Create(th);
            m.Items.Add(Menus.Header("Temporary chat", "not saved", th));
            ToolStripMenuItem keep = Menus.Detail("Keep this chat", "save it to your chats", false, delegate { KeepTemporary(); });
            keep.Enabled = !running;
            m.Items.Add(keep);
            m.Items.Add(Menus.Detail("End it", "start a new chat", false, delegate { NewChat(); }));
            m.Closed += delegate { BeginInvoke(new Action(delegate { m.Dispose(); })); };
            m.Show(bTemp, new Point(bTemp.Width, bTemp.Height + UI.S(2)), ToolStripDropDownDirection.BelowLeft);
        }

        void KeepTemporary()
        {
            if (!temporary || running) return;
            temporary = false;
            if (chatFile == null && chat.Items.Count > 0)
            {
                string first = "";
                foreach (ChatItem it in chat.Items) if (it.Kind == ChatKind.User) { first = it.Text; break; }
                NewChatFile(first);
            }
            SaveChat();
            NotesChanged();
            UpdateTemporaryUi();
            Invalidate();
            Changed();
            Notice("Saved to your chats. Memory is back on for new messages.", 0);
        }

        bool Slash(string text)
        {
            if (text.Length < 2 || text[0] != '/' || text.IndexOf(' ') >= 0 || text.IndexOf('\n') >= 0) return false;
            switch (text.ToLowerInvariant())
            {
                case "/compact":
                    composer.Text = "";
                    CompactNow();
                    return true;
                case "/clear":
                case "/new":
                    composer.Text = "";
                    NewChat();
                    return true;
                case "/temp":
                    composer.Text = "";
                    StartTemporary();
                    return true;
                case "/plan":
                    composer.Text = "";
                    composer.FlipPlan();
                    return true;
                case "/skill":
                    composer.Text = "";
                    NewSkill();
                    return true;
                case "/schedule":
                    composer.Text = "";
                    host.ShowSettings("Scheduled");
                    return true;
            }
            if (SkillNamed(text) != null && !composer.Text.EndsWith(" ", StringComparison.Ordinal))
            {
                composer.Text = text + " ";
                composer.MoveCaretToEnd();
                return true;
            }
            return false;
        }

        void StartTemporary()
        {
            if (chat.Items.Count == 0 && !running)
            {
                if (!temporary) ToggleTemporary();
                composer.FocusInput();
                return;
            }
            WhenFree("start a temporary chat", delegate (AiPanel p) { if (p == this) p.BeginTemporary(); else p.StartTemporary(); });
        }

        void BeginTemporary()
        {
            if (chatFile != null || chat.Items.Count > 0) StashDraft();
            SaveChat();
            ClearView(true, false);
            host.ResetBrowser();
            temporary = true;
            UpdateTemporaryUi();
            UpdateEmptyState();
            PerformLayout();
            Invalidate();
            Changed();
            composer.FocusInput();
        }

        void ShowContextMenu()
        {
            ContextMenuStrip m = Menus.Create(th);
            int used = composer.UsedTokens, ctx = composer.ContextTokens;
            m.Items.Add(Menus.Header("Context", Composer.Tokens(used) + " of " + Composer.Tokens(ctx) + " tokens", th));
            bool can = !running && session.UserTurns() >= 2;
            ToolStripMenuItem c = Menus.Detail("Compact now", can ? "summarize older messages" : running ? "after the agent finishes" : "nothing older yet", false, delegate { CompactNow(); });
            c.Enabled = can;
            m.Items.Add(c);
            ToolStripMenuItem n = Menus.Detail("New chat", "start with an empty context", false, delegate { NewChat(); });
            m.Items.Add(n);
            m.Items.Add(Menus.Hint("Older messages are summarized automatically when it fills up.", th));
            m.Closed += delegate { BeginInvoke(new Action(delegate { m.Dispose(); })); };
            m.Show(composer, composer.MeterAnchor, ToolStripDropDownDirection.AboveLeft);
            composer.Invalidate();
        }

        void ShowUsageMenu()
        {
            GeminiUsage u = composer.GeminiUsageShown;
            if (u == null) return;
            DateTime now = DateTime.UtcNow;
            ContextMenuStrip m = Menus.Create(th);
            m.Items.Add(Menus.Header("Gemini usage", GeminiUsage.Age(u.When, now), th));
            if (u.Short != null) m.Items.Add(new MeterMenuItem("5-hour limit", GeminiUsage.Used(u.Short, now), u.Short.Now(now) / 100.0, GeminiUsage.Resets(u.Short, now)));
            if (u.Weekly != null) m.Items.Add(new MeterMenuItem("Weekly limit", GeminiUsage.Used(u.Weekly, now), u.Weekly.Now(now) / 100.0, GeminiUsage.Resets(u.Weekly, now)));
            m.Items.Add(Menus.Hint("Longer chats and bigger requests use more of it.", th));
            m.Closed += delegate { BeginInvoke(new Action(delegate { m.Dispose(); })); };
            m.Show(composer, composer.UsageAnchor, ToolStripDropDownDirection.AboveLeft);
            composer.Invalidate();
        }

        void CompactNow()
        {
            if (running) { Notice("The agent is working. Wait until it finishes, or stop it first.", 1); return; }
            if (session.UserTurns() < 2) { Notice("There's nothing older to summarize yet.", 0); return; }
            DismissStale();
            int run = ++runCounter;
            liveRun = run;
            running = true;
            cancel = new CancelToken();
            curAssistant = null;
            curThinking = null;
            toolItems.Clear();
            curActivity = new ChatItem();
            curActivity.Kind = ChatKind.Activity;
            curActivity.Label = "Compacted the conversation";
            curActivity.Started = DateTime.UtcNow;
            curActivity.Running = true;
            curActivity.Phase = "Compacting the conversation";
            chat.Add(curActivity);
            chat.ScrollToEnd();
            composer.Running = true;
            composer.Prompt = "Compacting the chat. A message you send now goes out when it's done";
            compacting = true;
            UpdateQueueNotes();
            SetPhase("Compacting the conversation");
            PerformLayout();
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
            CancelToken ct = cancel;
            AgentSession sess = session;
            Bridge ui = new Bridge(this, run);
            bool localModel = LocalModelPicked();
            Thread t = new Thread(delegate ()
            {
                string error = null;
                bool did = false;
                try
                {
                    if (!TakeModel(localModel, ct, delegate (string ph) { ui.Phase(ph); })) return;
                    ModelEntry m;
                    LlmBackend be;
                    string err = PrepareModel(ct, delegate (string ph) { ui.Phase(ph); }, out m, out be);
                    if (ct.IsCancelled) return;
                    if (err != null) { error = err; return; }
                    AgentConfig cfg = new AgentConfig();
                    cfg.Backend = be;
                    cfg.Model = m;
                    cfg.ContextTokens = m.Context > 0 ? m.Context : (m.Cloud ? 200000 : 32768);
                    cfg.MaxOutput = m.Cloud ? (m.MaxOutput > 0 ? Math.Min(m.MaxOutput, 64000) : 32000) : Math.Max(2048, Math.Min(16384, cfg.ContextTokens / 3));
                    ui.Model(m);
                    ui.Phase("Compacting the conversation");
                    did = sess.Compact(cfg, ui, ct, sess.FrozenSystem, true);
                    if (!did && !ct.IsCancelled && sess.CompactError != null) error = "The conversation couldn't be compacted: " + sess.CompactError;
                    if (did) ui.Usage(sess.FrozenSystem != null ? sess.EstimateContext(cfg, sess.FrozenSystem) : 0, cfg.ContextTokens);
                }
                catch (Exception ex) { error = "Something went wrong: " + ex.Message; }
                finally
                {
                    GiveModel();
                    string e2 = error;
                    bool d2 = did;
                    ui.Post(delegate { EndCompact(run, e2, d2); });
                }
            });
            t.IsBackground = true;
            t.Name = "MinGent compact";
            t.Start();
        }

        void EndCompact(int run, string error, bool did)
        {
            if (run != liveRun) return;
            running = false;
            compacting = false;
            liveRun = -1;
            composer.Running = false;
            composer.Prompt = null;
            bool stopped = cancel != null && cancel.IsCancelled;
            if (curActivity != null)
            {
                if (did)
                {
                    curActivity.Running = false;
                    curActivity.Seconds += Math.Max(0, (DateTime.UtcNow - curActivity.Started).TotalSeconds);
                    chat.Changed(curActivity);
                }
                else
                {
                    chat.Items.Remove(curActivity);
                    chat.Changed(curActivity);
                }
            }
            curActivity = null;
            UpdateModelChip();
            CheckInbox();
            DetachQueue();
            if (stopped) Notice("Stopped.", 0);
            else if (error != null) Notice(error, 1);
            else if (!did) Notice("There's nothing older to summarize yet.", 0);
            SaveChat();
            PerformLayout();
            FlushQueue(!stopped && afterStop.Count == 0);
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
            if (!running) RunAfterStop();
        }

        public void SettingsChanged()
        {
            if (level != "full") level = settings.AiMode == "auto" ? "auto" : "ask";
            session.Perms.Mode = level;
            session.Perms.WebGuard = settings.AiWebGuard;
            session.Perms.SetAutoAllows(settings.AutoAllowList);
            composer.Level = level;
            composer.MicVisible = settings.Dictation == "local" || settings.Dictation == "cloud";
            if (!composer.MicVisible) { StopHandsFree(); AbortDictation(); }
            ReadAloud.Configure(settings);
            composer.SpeakOn = settings.ReadAloud;
            composer.UpdateMicTimer();
            UpdateEmptyState();
            UpdateModelChip();
            RefreshConnection(true);
        }

        public void Shutdown()
        {
            StopHandsFree();
            AbortDictation();
            scheduleTimer.Stop();
            if (running && cancel != null) cancel.Cancel();
            while (afterStop.Count > 0)
            {
                Action a = afterStop[0];
                afterStop.RemoveAt(0);
                try { a(); } catch { }
            }
            pump.Stop();
            try { DiscardTemporary(); } catch { }
        }

        public void Resume()
        {
            pump.Start();
            scheduleTimer.Start();
        }

        public bool HoldOpen()
        {
            ChatItem pq = chat.PendingQuestion();
            bool asking = pq != null && running && pq.RunId == liveRun;
            if (chat.PendingPermission() == null && !asking) return false;
            chat.ScrollToEnd();
            if (!holdNoticeShown)
            {
                holdNoticeShown = true;
                Notice("The agent is waiting for your answer above. Answer it, or press Stop, before closing the agent.", 1);
            }
            return true;
        }

        bool holdNoticeShown;

        public bool HandleKey(Keys keyData)
        {
            if (keyData == Keys.Escape && slash.Visible && composer.Box.Focused)
            {
                slashOff = true;
                HideSlash();
                return true;
            }
            if (keyData == Keys.Escape && chat.Editing && chat.Focused && !chat.HasSelection) { chat.CancelEdit(); return true; }
            if (keyData == Keys.Escape && running && (composer.Box.Focused || (chat.Focused && !chat.HasSelection))) { Stop(); return true; }
            return false;
        }
    }

    class ModelChip : Control
    {
        string name = "", sub = "";
        int state;
        bool hover;
        Theme th = Theme.Light(Color.SteelBlue);
        public Color Surface = Color.Empty;

        public ModelChip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Font = UI.Font;
            AccessibleRole = AccessibleRole.ButtonDropDown;
            AccessibleName = "Model";
            Cursor = Cursors.Hand;
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        public void Set(string name, string sub, int state)
        {
            this.name = name ?? "";
            this.sub = sub ?? "";
            this.state = state;
            AccessibleDescription = this.name;
            Invalidate();
        }

        public int PreferredWidth
        {
            get
            {
                int w = TextRenderer.MeasureText(name, Font).Width + UI.S(51);
                if (sub.Length > 0) w += TextRenderer.MeasureText(sub, Font).Width + UI.S(6);
                return w;
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Surface.IsEmpty ? th.Chrome : Surface);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (hover) Glyphs.Hover(g, th, th.ButtonHover, r, UI.S(8));
            Color dot = state == 1 ? (th.Dark ? Color.FromArgb(0x6C, 0xC2, 0x6C) : Color.FromArgb(0x2E, 0x8B, 0x3E)) : state == 2 ? th.Error : th.ChromeDim;
            int d = UI.S(7);
            Glyphs.Dot(g, new Rectangle(UI.S(8), (Height - d) / 2, d, d), dot, d);
            int x = UI.S(21);
            int avail = Width - x - UI.S(28);
            int nw = Math.Min(avail, TextRenderer.MeasureText(name, Font).Width);
            TextRenderer.DrawText(g, name, Font, new Rectangle(x, 0, Math.Max(0, nw + UI.S(2)), Height), hover ? th.Fore : th.ChromeFore, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (sub.Length > 0 && nw + UI.S(40) < avail)
                TextRenderer.DrawText(g, sub, Font, new Rectangle(x + nw + UI.S(6), 0, avail - nw - UI.S(6), Height), th.ChromeDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            Glyphs.Draw("down", g, new Rectangle(Width - UI.S(20), 0, UI.S(16), Height), th.ChromeDim);
        }
    }

    class SlashCommand
    {
        public string Name, Detail;
        public SlashCommand(string name, string detail) { Name = name; Detail = detail; }
    }

    static class SlashCommands
    {
        public static readonly SlashCommand[] All = {
            new SlashCommand("/compact", "Summarize older messages to free up the context"),
            new SlashCommand("/new", "Start a new chat"),
            new SlashCommand("/clear", "Start a new chat (same as /new)"),
            new SlashCommand("/temp", "Start a temporary chat: not saved, memory off"),
            new SlashCommand("/plan", "Turn plan first on or off (Shift+Tab)"),
            new SlashCommand("/skill", "Write a new skill: a how-to the agent can use again"),
            new SlashCommand("/schedule", "Set up a task that runs by itself, such as every morning")
        };
    }

    class SlashItem
    {
        public string Name = "", Detail = "", Note;
    }

    class SlashList : Control
    {
        Theme th = Theme.Light(Color.SteelBlue);
        public readonly List<SlashItem> Items = new List<SlashItem>();
        public int Selected;
        public event Action<int> Picked;

        public SlashList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Visible = false;
            Font = UI.Font;
            AccessibleName = "Commands";
            AccessibleRole = AccessibleRole.List;
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        int RowH { get { return UI.S(30); } }
        int Pad { get { return UI.S(5); } }

        public int PreferredHeight { get { return Items.Count * RowH + Pad * 2; } }

        public int PreferredWidth
        {
            get
            {
                int nameW = 0, rest = 0;
                foreach (SlashItem it in Items)
                {
                    nameW = Math.Max(nameW, TextRenderer.MeasureText(it.Name, Font).Width);
                    rest = Math.Max(rest, TextRenderer.MeasureText(Line(it), Font).Width);
                }
                return Pad * 2 + UI.S(10) + nameW + UI.S(18) + rest + UI.S(16);
            }
        }

        static string Line(SlashItem it) { return it.Note ?? it.Detail; }

        public void Step(int d)
        {
            if (Items.Count == 0) return;
            Selected = (Selected + d + Items.Count) % Items.Count;
            Invalidate();
        }

        int RowAt(Point p)
        {
            int i = (p.Y - Pad) / RowH;
            return p.Y >= Pad && i >= 0 && i < Items.Count ? i : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = RowAt(e.Location);
            if (i >= 0 && i != Selected) { Selected = i; Invalidate(); }
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int i = RowAt(e.Location);
            if (i >= 0 && Picked != null) Picked(i);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : th.Back);
            Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
            Glyphs.FillRound(g, th.MenuBack, box, UI.S(12));
            Glyphs.DrawRound(g, th.Border, box, UI.S(12));
            int nameW = 0;
            foreach (SlashItem it in Items) nameW = Math.Max(nameW, TextRenderer.MeasureText(it.Name, Font).Width);
            const TextFormatFlags fl = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            for (int i = 0; i < Items.Count; i++)
            {
                SlashItem it = Items[i];
                Rectangle row = new Rectangle(Pad, Pad + i * RowH, Width - Pad * 2 - 1, RowH);
                bool sel = i == Selected;
                bool off = it.Note != null;
                bool hc = sel && !th.MenuHoverFore.IsEmpty;
                if (sel && off && hc) Glyphs.DrawRound(g, th.MenuHover, new Rectangle(row.X, row.Y, row.Width - 1, row.Height - 1), UI.S(6));
                else if (sel) Glyphs.FillRound(g, th.MenuHover, row, UI.S(6));
                Color fore = off ? th.MenuDisabled : hc ? th.MenuHoverFore : th.MenuFore;
                Color dim = off ? th.MenuDisabled : hc ? th.MenuHoverFore : th.ChromeDim;
                int x = row.X + UI.S(10);
                TextRenderer.DrawText(g, it.Name, Font, new Rectangle(x, row.Y, nameW + UI.S(4), row.Height), fore, fl);
                int dx = x + nameW + UI.S(18);
                TextRenderer.DrawText(g, Line(it), Font, new Rectangle(dx, row.Y, Math.Max(0, row.Right - dx - UI.S(8)), row.Height), dim, fl);
            }
        }
    }

    class TodoStrip : Control
    {
        List<TodoItem> items = new List<TodoItem>();
        bool expanded = true, hover, userCollapsed;
        int scroll, room = int.MaxValue;
        Theme th = Theme.Light(Color.SteelBlue);
        public event EventHandler Toggled;

        public TodoStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Font = UI.Font;
            Cursor = Cursors.Hand;
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        public bool HasItems { get { return items != null && items.Count > 0; } }

        public static TodoItem Current(List<TodoItem> list)
        {
            if (list == null) return null;
            foreach (TodoItem t in list) if (t.Status == "in_progress") return t;
            return null;
        }

        static bool Same(List<TodoItem> a, List<TodoItem> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i].Content != b[i].Content) return false;
            return true;
        }

        public void SetItems(List<TodoItem> list)
        {
            List<TodoItem> old = items;
            items = list ?? new List<TodoItem>();
            bool allDone = items.Count > 0;
            foreach (TodoItem t in items) if (t.Status != "completed") allDone = false;
            if (!Same(old, items)) userCollapsed = false;
            Visible = items.Count > 0;
            expanded = !allDone && !userCollapsed;
            ShowFocus();
            Invalidate();
            if (Toggled != null) Toggled(this, EventArgs.Empty);
        }

        public int Room
        {
            set
            {
                int r = Math.Max(0, value);
                if (r == room) return;
                room = r;
                ClampScroll();
                ShowFocus();
            }
        }

        int RowH { get { return UI.S(22); } }
        int HeadH { get { return UI.S(28); } }

        int Rows { get { return Math.Min(items.Count, Math.Max(3, (room - HeadH - UI.S(4)) / RowH)); } }

        bool Scrollable { get { return expanded && items.Count > Rows; } }

        public int PreferredHeight { get { return HeadH + (expanded ? Rows * RowH + UI.S(4) : 0); } }

        void ClampScroll()
        {
            scroll = Math.Max(0, Math.Min(scroll, items.Count - Rows));
        }

        void ShowFocus()
        {
            int focus = -1;
            for (int i = 0; i < items.Count && focus < 0; i++) if (items[i].Status == "in_progress") focus = i;
            for (int i = 0; i < items.Count && focus < 0; i++) if (items[i].Status != "completed") focus = i;
            if (focus < 0) focus = items.Count - 1;
            int rows = Rows;
            if (focus >= 0)
            {
                int ahead = rows >= 4 && focus < items.Count - 1 ? 1 : 0;
                if (focus < scroll) scroll = focus;
                else if (focus + ahead >= scroll + rows) scroll = focus + ahead - rows + 1;
            }
            ClampScroll();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        int wheel;

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!Scrollable) { wheel = 0; return; }
            wheel += e.Delta;
            int notches = wheel / 120;
            if (notches == 0) return;
            wheel -= notches * 120;
            int lines = Math.Max(1, Math.Min(Rows - 1, SystemInformation.MouseWheelScrollLines));
            int before = scroll;
            scroll -= notches * lines;
            ClampScroll();
            if (scroll != before) Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            expanded = !expanded;
            userCollapsed = !expanded;
            if (expanded) ShowFocus();
            if (Toggled != null) Toggled(this, EventArgs.Empty);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(th.Back);
            Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
            Glyphs.FillRound(g, hover && !th.HighContrast ? th.TabHover : th.Back, box, UI.S(12));
            Glyphs.DrawRound(g, hover && th.HighContrast ? SystemColors.Highlight : th.Border, box, UI.S(12));
            int done = 0;
            TodoItem active = Current(items);
            foreach (TodoItem t in items) if (t.Status == "completed") done++;
            string head = "Steps  " + done + " of " + items.Count + " done" + (!expanded && active != null ? "  \u00B7  " + active.Content : "");
            Glyphs.Draw("checklist", g, new Rectangle(UI.S(8), 0, UI.S(16), HeadH), th.ChromeDim);
            TextRenderer.DrawText(g, head, Font, new Rectangle(UI.S(30), 0, Width - UI.S(56), HeadH), th.ChromeFore, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            Glyphs.Draw(expanded ? "down" : "right", g, new Rectangle(Width - UI.S(24), 0, UI.S(16), HeadH), th.ChromeDim);
            if (!expanded) return;
            int rows = Rows;
            bool bar = items.Count > rows;
            int textRight = Width - (bar ? UI.S(20) : UI.S(10));
            int y = HeadH;
            for (int i = scroll; i < items.Count && i < scroll + rows; i++)
            {
                TodoItem t = items[i];
                Rectangle ic = new Rectangle(UI.S(10), y + (RowH - UI.S(14)) / 2, UI.S(14), UI.S(14));
                Color c = t.Status == "completed" ? th.ChromeDim : th.Fore;
                Glyphs.StepMark(g, ic, t.Status == "completed" ? 2 : t.Status == "in_progress" ? 1 : 0, th);
                Font f = Font;
                const TextFormatFlags one = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                int tw0 = Math.Max(UI.S(20), textRight - UI.S(32));
                TextRenderer.DrawText(g, t.Content, f, new Rectangle(UI.S(32), y, tw0, RowH), c, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | one);
                if (t.Status == "completed")
                {
                    int tw = Math.Min(tw0, TextRenderer.MeasureText(g, t.Content, f, Size.Empty, one).Width);
                    using (Pen p = new Pen(th.ChromeDim)) g.DrawLine(p, UI.S(32), y + RowH / 2, UI.S(32) + tw, y + RowH / 2);
                }
                y += RowH;
            }
            if (bar)
            {
                int trackTop = HeadH + UI.S(2), trackH = rows * RowH - UI.S(4);
                int thumbH = Math.Max(UI.S(16), trackH * rows / items.Count);
                int range = Math.Max(1, items.Count - rows);
                int thumbY = trackTop + (trackH - thumbH) * scroll / range;
                Glyphs.FillRound(g, th.Thumb, new Rectangle(Width - UI.S(10), thumbY, UI.S(4), thumbH), UI.S(2));
            }
        }
    }

    class Composer : Control
    {
        bool CanPasteAttachment()
        {
            return Attachments.ClipboardFiles() != null || Attachments.ClipboardHasPicture();
        }

        void PasteAttachment()
        {
            string[] files = Attachments.ClipboardFiles();
            if (files != null) { if (FilesDropped != null) FilesDropped(files); return; }
            if (PictureCount >= Attachments.MaxPictures) { if (Refused != null) Refused("A message can carry up to " + Attachments.MaxPictures + " pictures."); return; }
            using (Image img = Attachments.ClipboardPicture())
            {
                if (img == null) return;
                ImageData d;
                try { d = ImageTools.Encode(img, 1568); } catch (Exception) { d = null; }
                if (d != null) Add(Attachments.FromImage(d, "Pasted image"));
                else if (Refused != null) Refused("Could not read the picture on the clipboard.");
            }
        }
        public readonly CueTextBox Box = new CueTextBox();
        public readonly ModelChip Model = new ModelChip();
        readonly ToggleSwitch auto = new ToggleSwitch("Auto");
        readonly ToggleChip plan = new ToggleChip("Plan", "map");
        readonly ThemedTip tip = new ThemedTip();
        Theme th = Theme.Light(Color.SteelBlue);
        bool running, hoverSend, hoverEffort, hoverAttach, hoverCtx, hoverMeter, hoverMic, micVisible, hoverSpeak, speakOn, speaking;

        public bool SpeakOn
        {
            get { return speakOn; }
            set { if (speakOn == value) return; speakOn = value; if (hoverSpeak) tip.SetToolTip(this, SpeakTipText); Invalidate(); }
        }

        public bool Speaking
        {
            get { return speaking; }
            set { if (speaking == value) return; speaking = value; Invalidate(); }
        }

        bool handsFree;
        double sendRing = -1;

        public bool HandsFree
        {
            get { return handsFree; }
            set { if (handsFree == value) return; handsFree = value; if (hoverSpeak) tip.SetToolTip(this, SpeakTipText); UpdateMicTimer(); Invalidate(); }
        }

        public double SendRing
        {
            get { return sendRing; }
            set
            {
                double v = value < 0 ? -1 : Math.Min(1, value);
                if (Math.Abs(v - sendRing) < 0.01) return;
                sendRing = v;
                Invalidate(Rectangle.Inflate(SendRect, UI.S(3), UI.S(3)));
            }
        }

        string SpeakTipText
        {
            get
            {
                if (handsFree) return speaking ? "Stop reading. Hands-free keeps listening" : "Hands-free is on: talk, and it sends when you stop. Click to turn it off";
                if (speaking) return "Stop reading aloud";
                if (speakOn) return micVisible ? "Reading replies aloud. Click again for hands-free" : "Reading replies aloud: on";
                return "Read replies aloud";
            }
        }
        int micState;
        readonly System.Windows.Forms.Timer micTimer = new System.Windows.Forms.Timer();
        public Func<double> MicLevel, MicProgress;
        public Func<string> MicTip;
        public bool Dictating;

        public bool MicVisible
        {
            get { return micVisible; }
            set { if (micVisible == value) return; micVisible = value; PerformLayout(); Invalidate(); }
        }

        public int MicState
        {
            get { return micState; }
            set
            {
                if (micState != value) { micState = value; Invalidate(); }
                UpdateMicTimer();
            }
        }

        double micShown;

        public void UpdateMicTimer()
        {
            bool on = handsFree || (micVisible && (micState != 0 || (MicProgress != null && MicProgress() >= 0)));
            if (on && !micTimer.Enabled) micTimer.Start();
            else if (!on && micTimer.Enabled) micTimer.Stop();
            double target = micState == 1 && MicLevel != null ? Math.Max(0, Math.Min(1, MicLevel())) : 0;
            micShown += (target - micShown) * (target > micShown ? 0.55 : 0.2);
            if (micShown < 0.01) micShown = 0;
            if (micVisible) Invalidate(Rectangle.Inflate(MicRect, UI.S(2), UI.S(2)));
            if (handsFree) Invalidate(Rectangle.Inflate(SpeakRect, UI.S(2), UI.S(2)));
        }

        Rectangle MicRect { get { if (!micVisible) return Rectangle.Empty; Rectangle sr = SendRect; return new Rectangle(sr.Left - UI.S(4) - sr.Width, sr.Y, sr.Width, sr.Height); } }

        Rectangle SpeakRect { get { Rectangle at = micVisible ? MicRect : SendRect; return new Rectangle(at.Left - UI.S(4) - at.Width, at.Y, at.Width, at.Height); } }

        int RightEdge { get { return SpeakRect.Left - UI.S(4); } }
        int usedTok, ctxTok;
        int hoverTile = -1, hiddenTiles;
        bool hoverRemove;
        string contextLabel;
        bool contextOff;
        readonly List<Attachment> attachments = new List<Attachment>();
        readonly List<Rectangle> tiles = new List<Rectangle>();
        readonly Dictionary<Attachment, Bitmap> thumbs = new Dictionary<Attachment, Bitmap>();
        public string EffortText = "";

        public void SetUsage(int used, int ctx)
        {
            used = Math.Max(0, used);
            ctx = Math.Max(0, ctx);
            if (used == usedTok && ctx == ctxTok) return;
            bool had = UsageFraction >= 0;
            usedTok = used;
            ctxTok = ctx;
            if ((UsageFraction >= 0) != had) PerformLayout();
            Invalidate();
        }

        public void ClearUsage() { SetUsage(0, 0); }

        GeminiUsage geminiUsage;
        bool hoverUsage;

        public void SetGeminiUsage(GeminiUsage u)
        {
            if (u == geminiUsage) return;
            bool had = geminiUsage != null;
            geminiUsage = u;
            if ((u != null) != had) PerformLayout();
            Invalidate();
        }

        public GeminiUsage GeminiUsageShown { get { return geminiUsage; } }

        string UsageText { get { return geminiUsage == null ? "" : Math.Round(geminiUsage.Top(DateTime.UtcNow)).ToString(CultureInfo.InvariantCulture) + "%"; } }

        bool UsageLayout(out Rectangle r, out bool withText)
        {
            Rectangle m;
            bool mt;
            RowLayout(out m, out mt, out r, out withText);
            return !r.IsEmpty;
        }

        Color LevelColor(double fraction, Color normal)
        {
            Color warn = th.Dark ? Color.FromArgb(0xF5, 0x9E, 0x0B) : Color.FromArgb(0xB4, 0x53, 0x09);
            return th.HighContrast ? th.Fore : fraction >= 0.9 ? th.Error : fraction >= 0.7 ? warn : normal;
        }

        void UsageBar(Graphics g, Rectangle r, GeminiWindow w, DateTime now, Color track)
        {
            Glyphs.FillRound(g, track, r, r.Height / 2);
            double f = w == null ? 0 : w.Now(now) / 100.0;
            if (f <= 0) return;
            int fw = Math.Max(r.Height, (int)Math.Round(r.Width * Math.Min(1.0, f)));
            Glyphs.FillRound(g, LevelColor(f, th.ChromeDim), new Rectangle(r.X, r.Y, fw, r.Height), r.Height / 2);
        }

        public int UsedTokens { get { return usedTok; } }
        public int ContextTokens { get { return ctxTok; } }

        public double UsageFraction { get { return ctxTok > 0 && usedTok > 0 ? Math.Min(1.0, usedTok / (double)ctxTok) : -1; } }

        string PercentText
        {
            get
            {
                double f = UsageFraction;
                if (f < 0) return "";
                int pc = (int)Math.Round(f * 100);
                if (pc == 0) pc = 1;
                return pc.ToString(CultureInfo.InvariantCulture) + "%";
            }
        }

        public static string Tokens(int n) { return n.ToString("N0", CultureInfo.InvariantCulture); }

        public string MeterTip
        {
            get
            {
                if (UsageFraction < 0) return null;
                return "Context: " + Tokens(usedTok) + " of " + Tokens(ctxTok) + " tokens (" + PercentText + ")\nOlder messages are summarized automatically when it fills up.\nClick to compact now, or type /compact.";
            }
        }

        void RowLayout(out Rectangle ring, out bool ringText, out Rectangle gauge, out bool gaugeText)
        {
            ring = gauge = Rectangle.Empty;
            ringText = gaugeText = false;
            if (!Model.Visible) return;
            Rectangle er = EffortRect;
            int limit = (er.IsEmpty ? (plan.Visible ? plan.Right : auto.Visible ? auto.Right : AttachRect.Right) : er.Right) + UI.S(6);
            int right = Model.Left - UI.S(2), avail = right - limit;
            int bare = UI.S(6) + UI.S(16) + UI.S(6);
            bool hasRing = UsageFraction >= 0, hasGauge = geminiUsage != null;
            int rt = hasRing ? TextRenderer.MeasureText(PercentText, Font).Width + UI.S(5) : 0;
            int gt = hasGauge ? TextRenderer.MeasureText(UsageText, Font).Width + UI.S(5) : 0;
            int need = (hasRing ? bare : 0) + (hasGauge ? bare : 0);
            if (need > avail && hasRing) { hasRing = false; need -= bare; }
            if (need > avail && hasGauge) { hasGauge = false; need -= bare; }
            if (hasGauge && need + gt <= avail) { gaugeText = true; need += gt; }
            if (hasRing && need + rt <= avail) { ringText = true; need += rt; }
            int x = right;
            if (hasRing) { int w = bare + (ringText ? rt : 0); x -= w; ring = new Rectangle(x, RowY, w, UI.S(30)); }
            if (hasGauge) { int w = bare + (gaugeText ? gt : 0); x -= w; gauge = new Rectangle(x, RowY, w, UI.S(30)); }
        }

        bool MeterLayout(out Rectangle r, out bool withText)
        {
            Rectangle g;
            bool gt;
            RowLayout(out r, out withText, out g, out gt);
            return !r.IsEmpty;
        }

        public Point MeterAnchor
        {
            get
            {
                Rectangle r;
                bool t;
                if (!MeterLayout(out r, out t)) return new Point(Model.Left, RowY - UI.S(2));
                return new Point(r.Right, r.Y - UI.S(2));
            }
        }

        public event EventHandler MeterClicked, UsageClicked;

        public Point UsageAnchor
        {
            get
            {
                Rectangle r;
                bool t;
                if (!UsageLayout(out r, out t)) return MeterAnchor;
                return new Point(r.Right, r.Y - UI.S(2));
            }
        }

        public bool HasAttachments { get { return attachments.Count > 0; } }
        public bool HasPictures { get { return PictureCount > 0; } }
        public int PictureCount { get { return Attachments.Pictures(attachments); } }
        public int FileCount { get { return attachments.Count - PictureCount; } }
        public bool ShowEffort;
        const string IdleCue = "Ask anything, or describe a task";
        const string PlanCue = "Describe the task, and the agent shows you a plan first";
        const string BusyCue = "Send a message, and the agent reads it at its next step";
        string prompt;

        public string Prompt
        {
            get { return prompt; }
            set { prompt = value; UpdateCue(); }
        }

        void UpdateCue()
        {
            string cue = prompt ?? (running ? BusyCue : plan.On ? PlanCue : IdleCue);
            if (Box.Cue != cue) { Box.Cue = cue; Box.Invalidate(); }
        }

        public event EventHandler SendRequested, StopRequested, EffortClicked, HeightChanged, ContextCleared, AttachClicked, ModelClicked, MicClicked, SpeakClicked;
        public event Action<bool> AutoChanged, PlanChanged;
        public event Action<string> LevelChosen;
        public event EventHandler CustomizeAuto;
        public event Action<string[]> FilesDropped;
        public event Action<string> Refused;
        public event EventHandler EditLastRequested;
        public Func<Keys, bool> KeyFilter;

        public void FlipPlan() { plan.Flip(); }

        public Composer()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            micTimer.Interval = 50;
            micTimer.Tick += delegate { UpdateMicTimer(); };
            Font = UI.Font;
            Box.Multiline = true;
            Box.BorderStyle = BorderStyle.None;
            Box.AcceptsReturn = true;
            Box.WordWrap = true;
            Box.ScrollBars = ScrollBars.None;
            Box.Font = new Font(UI.Font.FontFamily, 10.5f);
            Box.Cue = IdleCue;
            Controls.Add(Box);
            Controls.Add(auto);
            Controls.Add(plan);
            Controls.Add(Model);
            auto.Chevron = true;
            auto.DangerText = "Full auto";
            auto.MenuRequested += delegate { ShowLevelMenu(); };
            auto.MouseUp += delegate { if (menuClosedByAuto) BeginInvoke(new Action(delegate { menuClosedByAuto = false; })); };
            tip.SetToolTip(auto, "Auto: the agent works without asking, except before the steps you chose in Settings > Safety.\nOff: it asks before commands, web access and changes outside the work folder.");
            tip.SetToolTip(plan, "Plan first: the agent researches and shows you a plan before it changes anything.\nShift+Tab turns it on or off.");
            tip.SetToolTip(Model, "Choose the model");
            auto.Changed += delegate { if (AutoChanged != null) AutoChanged(auto.On); };
            plan.Changed += delegate { UpdateCue(); PerformLayout(); if (PlanChanged != null) PlanChanged(plan.On); };
            Model.Click += delegate { if (ModelClicked != null) ModelClicked(this, EventArgs.Empty); };
            Box.KeyDown += OnBoxKey;
            Box.CanPasteOther = CanPasteAttachment;
            Box.PasteOther = PasteAttachment;
            Box.TextChanged += delegate { Relayout(); };
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { tip.Dispose(); DropThumbs(); }
            base.Dispose(disposing);
        }

        public bool Auto { get { return auto.On; } set { auto.On = value; } }

        public string Level
        {
            get { return auto.Danger ? "full" : auto.On ? "auto" : "ask"; }
            set
            {
                bool wasDanger = auto.Danger;
                auto.On = value == "auto" || value == "full";
                auto.Danger = value == "full";
                if (wasDanger != auto.Danger) { PerformLayout(); Invalidate(); }
            }
        }

        void ShowLevelMenu()
        {
            if (menuClosedByAuto) { menuClosedByAuto = false; return; }
            string cur = Level;
            ContextMenuStrip m = Menus.Create(th);
            m.Items.Add(Menus.Detail("Ask", "asks before commands, web and outside changes", cur == "ask", delegate { if (LevelChosen != null) LevelChosen("ask"); }));
            m.Items.Add(Menus.Detail("Auto", "asks only before the steps you chose", cur == "auto", delegate { if (LevelChosen != null) LevelChosen("auto"); }));
            if (cur == "full")
            {
                ToolStripMenuItem full = Menus.Detail("Full auto", "asks nothing until MinGent closes", true, delegate { });
                full.ForeColor = th.HighContrast ? th.Fore : th.Error;
                m.Items.Add(full);
            }
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Menus.Item("Choose what Auto asks about...", false, delegate { if (CustomizeAuto != null) CustomizeAuto(this, EventArgs.Empty); }));
            m.Closed += delegate (object o, ToolStripDropDownClosedEventArgs ce)
            {
                bool overAuto = false;
                try { overAuto = auto.ClientRectangle.Contains(auto.PointToClient(Control.MousePosition)); } catch { }
                menuClosedByAuto = ce.CloseReason == ToolStripDropDownCloseReason.AppClicked && overAuto && (Control.MouseButtons & (MouseButtons.Left | MouseButtons.Right)) != MouseButtons.None;
                BeginInvoke(new Action(delegate { m.Dispose(); }));
            };
            m.Show(auto, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        }

        bool menuClosedByAuto;

        public bool Plan
        {
            get { return plan.On; }
            set { plan.On = value; UpdateCue(); PerformLayout(); }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Shift | Keys.Tab) && Box.Focused)
            {
                plan.Flip();
                return true;
            }
            if (keyData == Keys.Tab && Box.Focused && KeyFilter != null && KeyFilter(Keys.Tab)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public bool Running
        {
            get { return running; }
            set
            {
                running = value;
                if (!value) prompt = null;
                UpdateCue();
                Invalidate();
            }
        }

        public override string Text { get { return Box.Text; } set { Box.Text = value ?? ""; } }
        public bool ContextEnabled { get { return !contextOff; } }

        public string ContextLabel
        {
            get { return contextLabel; }
            set
            {
                if (value == contextLabel) return;
                bool hadLine = ShowContextLine;
                contextLabel = value;
                contextOff = false;
                if (hadLine != ShowContextLine) Relayout();
                else Invalidate();
            }
        }

        bool ShowContextLine { get { return !string.IsNullOrEmpty(contextLabel) && !contextOff; } }

        public void SetTheme(Theme t)
        {
            th = t;
            tip.Th = t;
            Box.BackColor = t.InputBack;
            Box.ForeColor = t.Fore;
            Box.CueColor = t.ChromeDim;
            Box.MenuTheme = t;
            auto.Surface = t.InputBack;
            auto.SetTheme(t);
            plan.Surface = t.InputBack;
            plan.SetTheme(t);
            Model.Surface = t.InputBack;
            Model.SetTheme(t);
            Invalidate(true);
        }

        public void FocusInput() { Box.Focus(); }
        public void MoveCaretToEnd() { Box.SelectionStart = Box.TextLength; Box.ScrollToCaret(); }

        public bool Add(Attachment a)
        {
            if (a == null) return false;
            foreach (Attachment o in attachments) if (a.Path != null && string.Equals(o.Path, a.Path, StringComparison.OrdinalIgnoreCase)) return false;
            attachments.Add(a);
            Relayout();
            return true;
        }

        public List<Attachment> TakeAttachments()
        {
            List<Attachment> l = new List<Attachment>(attachments);
            attachments.Clear();
            DropThumbs();
            Relayout();
            return l;
        }

        public void RemoveAttachment(int i)
        {
            if (i < 0 || i >= attachments.Count) return;
            Attachment a = attachments[i];
            attachments.RemoveAt(i);
            Bitmap b;
            if (thumbs.TryGetValue(a, out b)) { thumbs.Remove(a); if (b != null) b.Dispose(); }
            hoverTile = -1;
            hoverRemove = false;
            tip.Hide(this);
            Relayout();
        }

        void DropThumbs()
        {
            foreach (Bitmap b in thumbs.Values) if (b != null) b.Dispose();
            thumbs.Clear();
            hoverTile = -1;
            hoverRemove = false;
        }

        Bitmap Thumb(Attachment a, Size size)
        {
            Bitmap b;
            if (thumbs.TryGetValue(a, out b) && (b == null || b.Size == size)) return b;
            if (b != null) b.Dispose();
            b = Attachments.Cover(a.Shown, size.Width, size.Height);
            thumbs[a] = b;
            return b;
        }

        int TileH { get { return UI.S(48); } }

        int LayoutTiles(int width, List<Rectangle> into)
        {
            if (into != null) { into.Clear(); hiddenTiles = 0; }
            if (attachments.Count == 0) return 0;
            int left = UI.S(12), right = width - UI.S(12), gap = UI.S(6), top = UI.S(10) + (ShowContextLine ? UI.S(30) : 0);
            int x = left, row = 0, shown = 0;
            for (int i = 0; i < attachments.Count; i++)
            {
                Attachment a = attachments[i];
                int w = a.Picture ? TileH : Attachments.FileWidth(null, a, Font, Fonts.Small, UI.S(22), Math.Max(UI.S(60), right - left));
                if (x > left && x + w > right) { row++; x = left; }
                if (row >= 2) break;
                if (into != null) into.Add(new Rectangle(x, top + row * (TileH + gap), w, TileH));
                x += w + gap;
                shown++;
            }
            if (into != null) hiddenTiles = attachments.Count - shown;
            int rows = Math.Min(2, row + 1);
            return rows * TileH + (rows - 1) * gap + UI.S(8);
        }

        int LineH { get { return (int)Math.Ceiling(Box.Font.GetHeight()) + UI.S(1); } }

        int TextLines(int width)
        {
            if (width <= 0) return 1;
            string t = Box.Text;
            if (t.Length == 0) return 1;
            if (Math.Abs(Box.Width - width) <= 1)
            {
                int n = Native.LineCount(Box);
                if (n > 0) return n;
            }
            Size s = TextRenderer.MeasureText(t.EndsWith("\n") ? t + " " : t, Box.Font, new Size(width - UI.S(4), 10000), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
            return Math.Max(1, (int)Math.Ceiling(s.Height / (double)Box.Font.GetHeight()));
        }

        int BottomH { get { return UI.S(40); } }

        public int PreferredHeight(int width)
        {
            int lines = Math.Min(12, TextLines(width - UI.S(32)));
            int h = UI.S(14) + Math.Max(2, lines) * LineH + UI.S(4) + BottomH;
            if (ShowContextLine) h += UI.S(28);
            return h + LayoutTiles(width, null);
        }

        int lastH;

        void Relayout()
        {
            int h = PreferredHeight(Width);
            if (h != lastH) { lastH = h; if (HeightChanged != null) HeightChanged(this, EventArgs.Empty); }
            PerformLayout();
            Invalidate();
        }

        int RowY { get { return Height - BottomH + (BottomH - UI.S(30)) / 2; } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int top = UI.S(14) + (ShowContextLine ? UI.S(28) : 0) + LayoutTiles(Width, tiles);
            int bottom = Height - BottomH;
            Box.SetBounds(UI.S(16), top, Width - UI.S(32), Math.Max(LineH, bottom - top));
            Rectangle ar = AttachRect;
            Rectangle sr = SendRect;
            int aw = auto.PreferredWidth, pw = plan.PreferredWidth, pc = UI.S(ToggleChip.CompactWidth);
            int ew = ShowEffort && EffortText.Length > 0 ? TextRenderer.MeasureText(EffortText, Font).Width + UI.S(30) : 0;
            int room = RightEdge - (ar.Right + UI.S(6));
            int ringW = UsageFraction >= 0 ? UI.S(28) : 0, gaugeW = geminiUsage != null ? UI.S(28) : 0, meter = ringW + gaugeW;
            bool autoFits = room >= aw + UI.S(8) + UI.S(70);
            bool planFull = autoFits && room >= aw + UI.S(2) + pw + UI.S(8) + Math.Max(UI.S(70), Math.Min(Model.PreferredWidth, UI.S(130)));
            bool planFits = planFull || (autoFits && room >= aw + UI.S(2) + pc + UI.S(8) + (plan.On ? UI.S(44) : UI.S(70)));
            plan.Compact = !planFull;
            if (!planFull) pw = pc;
            effortFits = planFits && ew > 0 && room >= aw + UI.S(2) + pw + UI.S(6) + ew + UI.S(8) + UI.S(90) + meter;
            auto.Visible = autoFits;
            auto.SetBounds(ar.Right + UI.S(6), RowY, aw, UI.S(30));
            plan.Visible = planFits;
            plan.SetBounds(auto.Right + UI.S(2), RowY, pw, UI.S(30));
            int left = !autoFits ? ar.Right + UI.S(8) : effortFits ? EffortRect.Right + UI.S(8) : planFits ? plan.Right + UI.S(8) : auto.Right + UI.S(8);
            int mw = Math.Min(Model.PreferredWidth, Math.Max(UI.S(90), (Width - UI.S(20)) / 2 - UI.S(30)));
            int space = RightEdge - left;
            if (gaugeW > 0 && space - gaugeW >= Math.Min(mw, UI.S(80))) space -= gaugeW;
            if (ringW > 0 && space - ringW >= Math.Min(mw, UI.S(90))) space -= ringW;
            mw = Math.Min(mw, space);
            bool showModel = mw >= UI.S(44);
            Model.Visible = showModel;
            if (showModel) Model.SetBounds(RightEdge - mw, RowY, mw, UI.S(30));
            string modelTip = showModel && mw < Model.PreferredWidth && !string.IsNullOrEmpty(Model.AccessibleDescription) ? Model.AccessibleDescription : "Choose the model";
            if (tip.GetToolTip(Model) != modelTip) tip.SetToolTip(Model, modelTip);
        }

        bool effortFits = true;

        Rectangle SendRect { get { int s = UI.S(32); return new Rectangle(Width - s - UI.S(10), Height - BottomH + (BottomH - s) / 2 - UI.S(1), s, s); } }

        public Point EffortAnchor { get { Rectangle r = EffortRect; return new Point(r.X, r.Y - UI.S(2)); } }

        Rectangle AttachRect { get { return new Rectangle(UI.S(10), RowY, UI.S(30), UI.S(30)); } }

        Rectangle EffortRect
        {
            get
            {
                if (!ShowEffort || EffortText.Length == 0 || !effortFits) return Rectangle.Empty;
                int x = (plan.Visible ? plan.Right : auto.Right) + UI.S(6);
                int w = TextRenderer.MeasureText(EffortText, Font).Width + UI.S(30);
                return new Rectangle(x, RowY, w, UI.S(30));
            }
        }

        Rectangle CtxRect { get { return new Rectangle(UI.S(12), UI.S(10), Width - UI.S(24), UI.S(24)); } }
        Rectangle CtxCloseRect { get { if (string.IsNullOrEmpty(contextLabel) || contextOff) return Rectangle.Empty; Rectangle r = CtxRect; int w = Math.Min(r.Width, CtxTextW + UI.S(52)); return new Rectangle(r.X + w - UI.S(23), r.Y + UI.S(2), UI.S(20), UI.S(20)); } }
        int CtxTextW { get { return string.IsNullOrEmpty(contextLabel) ? 0 : TextRenderer.MeasureText(contextLabel, Font).Width; } }

        Color backdrop = Color.Empty;

        public Color Backdrop
        {
            get { return backdrop; }
            set { if (backdrop == value) return; backdrop = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(backdrop != Color.Empty ? backdrop : Parent != null ? Parent.BackColor : th.Back);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Glyphs.FillRound(g, th.InputBack, r, UI.S(18));
            Glyphs.DrawRound(g, Box.Focused ? Theme.Blend(th.InputBorder, th.Fore, 0.35) : th.InputBorder, r, UI.S(18));
            if (ShowContextLine)
            {
                Rectangle cr = CtxRect;
                int w = Math.Min(Width - UI.S(24), CtxTextW + UI.S(52));
                Rectangle chip = new Rectangle(UI.S(12), cr.Y, w, cr.Height);
                Glyphs.FillRound(g, hoverCtx ? th.ButtonHover : th.Chrome, chip, UI.S(8));
                Glyphs.Draw("file", g, new Rectangle(chip.X + UI.S(6), chip.Y, UI.S(14), chip.Height), th.ChromeDim);
                TextRenderer.DrawText(g, contextLabel, Font, new Rectangle(chip.X + UI.S(24), chip.Y, w - UI.S(48), chip.Height), th.ChromeFore, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                Glyphs.X(g, CtxCloseRect, th.ChromeDim, UI.S(3));
            }
            for (int i = 0; i < tiles.Count && i < attachments.Count; i++)
            {
                Attachment a = attachments[i];
                Rectangle tr = tiles[i];
                if (a.Picture) Attachments.DrawPicture(g, th, tr, Thumb(a, tr.Size));
                else Attachments.DrawFile(g, th, tr, a, Font, Fonts.Small, th.Chrome, UI.S(22));
                if (hoverTile == i) Attachments.DrawRemove(g, th, Attachments.RemoveRect(tr), hoverRemove);
            }
            if (hiddenTiles > 0 && tiles.Count > 0)
            {
                Rectangle last = tiles[tiles.Count - 1];
                string more = "+" + hiddenTiles.ToString(CultureInfo.InvariantCulture);
                int mw = TextRenderer.MeasureText(more, Font).Width + UI.S(8);
                if (last.Right + UI.S(6) + mw <= Width - UI.S(12))
                    TextRenderer.DrawText(g, more, Font, new Rectangle(last.Right + UI.S(6), last.Y, mw, last.Height), th.ChromeDim, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            Rectangle ar = AttachRect;
            if (hoverAttach) Glyphs.Hover(g, th, th.ButtonHover, ar, ar.Height / 2);
            Glyphs.Draw("attach", g, ar, th.ChromeFore);
            Rectangle er = EffortRect;
            if (!er.IsEmpty)
            {
                if (hoverEffort) Glyphs.Hover(g, th, th.ButtonHover, er, UI.S(8));
                TextRenderer.DrawText(g, EffortText, Font, new Rectangle(er.X + UI.S(10), er.Y, er.Width - UI.S(26), er.Height), hoverEffort ? th.Fore : th.ChromeDim, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                Glyphs.Draw("down", g, new Rectangle(er.Right - UI.S(20), er.Y, UI.S(14), er.Height), th.ChromeDim);
            }
            Rectangle sr = SendRect;
            Rectangle mr;
            bool mtext;
            if (MeterLayout(out mr, out mtext))
            {
                double frac = UsageFraction;
                if (hoverMeter) Glyphs.Hover(g, th, th.ButtonHover, mr, UI.S(8));
                Color warn = th.Dark ? Color.FromArgb(0xF5, 0x9E, 0x0B) : Color.FromArgb(0xB4, 0x53, 0x09);
                Color col = th.HighContrast ? th.Fore : frac >= 0.9 ? th.Error : frac >= 0.7 ? warn : th.ChromeDim;
                Color track = th.HighContrast ? th.ChromeDim : Theme.Blend(th.ChromeDim, th.InputBack, th.Dark ? 0.62 : 0.7);
                int ring = UI.S(16);
                float pw = Math.Max(1.6f, 2.1f * UI.Scale);
                RectangleF arc = new RectangleF(mr.X + UI.S(6) + pw / 2, mr.Y + (mr.Height - ring) / 2 + pw / 2, ring - pw, ring - pw);
                SmoothingMode sm = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen tp = new Pen(track, pw)) g.DrawEllipse(tp, arc);
                using (Pen fp = new Pen(col, pw))
                {
                    fp.StartCap = fp.EndCap = LineCap.Round;
                    g.DrawArc(fp, arc, -90f, (float)Math.Max(6, 360 * frac));
                }
                g.SmoothingMode = sm;
                if (mtext)
                    TextRenderer.DrawText(g, PercentText, Font, new Rectangle(mr.X + UI.S(6) + ring + UI.S(5), mr.Y, mr.Width - ring - UI.S(11), mr.Height), frac >= 0.7 && !th.HighContrast ? col : th.ChromeDim,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            Rectangle ur;
            bool utext;
            if (UsageLayout(out ur, out utext))
            {
                DateTime now = DateTime.UtcNow;
                if (hoverUsage) Glyphs.Hover(g, th, th.ButtonHover, ur, UI.S(8));
                Color track = th.HighContrast ? th.ChromeDim : Theme.Blend(th.ChromeDim, th.InputBack, th.Dark ? 0.62 : 0.7);
                int bw = UI.S(16), bh = Math.Max(3, UI.S(4)), gap = Math.Max(2, UI.S(3));
                int bx = ur.X + UI.S(6), by = ur.Y + (ur.Height - bh * 2 - gap) / 2;
                SmoothingMode usm = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                UsageBar(g, new Rectangle(bx, by, bw, bh), geminiUsage.Short, now, track);
                UsageBar(g, new Rectangle(bx, by + bh + gap, bw, bh), geminiUsage.Weekly, now, track);
                g.SmoothingMode = usm;
                if (utext)
                {
                    double top = geminiUsage.Top(now) / 100.0;
                    TextRenderer.DrawText(g, UsageText, Font, new Rectangle(bx + bw + UI.S(5), ur.Y, ur.Width - bw - UI.S(11), ur.Height), top >= 0.7 ? LevelColor(top, th.ChromeDim) : th.ChromeDim,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                }
            }
            if (micVisible) PaintMic(g);
            PaintSpeak(g);
            bool stopMode = running && Box.TextLength == 0 && attachments.Count == 0;
            bool can = stopMode || Box.TextLength > 0 || attachments.Count > 0;
            Color fill = stopMode ? th.Fore : can ? th.Accent : th.ButtonHover;
            if (hoverSend && can) fill = Theme.Blend(fill, th.Dark ? Color.White : Color.Black, 0.12);
            Glyphs.FillRound(g, fill, sr, sr.Height / 2);
            if (sendRing >= 0)
            {
                SmoothingMode rsm = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float pw = Math.Max(1.6f, 2f * UI.Scale);
                RectangleF arc = RectangleF.Inflate(sr, pw * 0.5f + UI.S(1), pw * 0.5f + UI.S(1));
                using (Pen tp = new Pen(Theme.Blend(th.Accent, th.InputBack, 0.65), pw)) g.DrawEllipse(tp, arc);
                using (Pen pen = new Pen(th.Fore, pw)) { pen.StartCap = pen.EndCap = LineCap.Round; g.DrawArc(pen, arc, -90f, (float)Math.Max(4, 360 * sendRing)); }
                g.SmoothingMode = rsm;
            }
            Color fg = stopMode ? th.Back : can ? (th.HighContrast ? SystemColors.HighlightText : th.Dark ? Color.Black : Color.White) : th.ChromeDim;
            Glyphs.Draw(stopMode ? "stop" : "send", g, sr, fg);
        }

        void PaintSpeak(Graphics g)
        {
            Rectangle r = SpeakRect;
            if (handsFree)
            {
                SmoothingMode hsm = g.SmoothingMode;
                float room = UI.S(4);
                RectangleF core = new RectangleF(r.X + room, r.Y + room, r.Width - room * 2, r.Height - room * 2);
                Color on = hoverSpeak ? Theme.Blend(th.Accent, th.Dark ? Color.White : Color.Black, 0.12) : th.Accent;
                Color ink = th.HighContrast ? SystemColors.HighlightText : th.Dark ? Color.Black : Color.White;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (running && !speaking)
                {
                    using (SolidBrush b = new SolidBrush(Theme.Blend(th.Accent, th.InputBack, 0.72))) g.FillEllipse(b, core);
                    g.SmoothingMode = hsm;
                    Glyphs.Draw("talk", g, r, th.Accent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float pw = Math.Max(1.6f, 2f * UI.Scale);
                    RectangleF arc = new RectangleF(r.X + pw, r.Y + pw, r.Width - pw * 2, r.Height - pw * 2);
                    using (Pen pen = new Pen(th.Accent, pw)) { pen.StartCap = pen.EndCap = LineCap.Round; g.DrawArc(pen, arc, (Environment.TickCount / 3) % 360, 90); }
                    g.SmoothingMode = hsm;
                    return;
                }
                if (!speaking)
                {
                    float pulse = (float)(micShown * room);
                    if (pulse > 0.05f) using (SolidBrush b = new SolidBrush(Theme.Blend(th.Accent, th.InputBack, 0.6))) g.FillEllipse(b, RectangleF.Inflate(core, pulse, pulse));
                }
                using (SolidBrush b = new SolidBrush(on)) g.FillEllipse(b, core);
                g.SmoothingMode = hsm;
                Glyphs.Draw("talk", g, r, ink);
                return;
            }
            if (speaking)
            {
                SmoothingMode sm = g.SmoothingMode;
                float room = UI.S(4);
                RectangleF core = new RectangleF(r.X + room, r.Y + room, r.Width - room * 2, r.Height - room * 2);
                Color fill = hoverSpeak ? Theme.Blend(th.Accent, th.Dark ? Color.White : Color.Black, 0.12) : th.Accent;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(fill)) g.FillEllipse(b, core);
                g.SmoothingMode = sm;
                Glyphs.Draw("speaker", g, r, th.HighContrast ? SystemColors.HighlightText : th.Dark ? Color.Black : Color.White);
                return;
            }
            if (hoverSpeak) Glyphs.Hover(g, th, th.ButtonHover, r, r.Height / 2);
            Glyphs.Draw(speakOn ? "speaker" : "speakeroff", g, r, speakOn ? th.Accent : th.ChromeFore);
        }

        void PaintMic(Graphics g)
        {
            Rectangle r = MicRect;
            Color contrast = th.HighContrast ? SystemColors.HighlightText : th.Dark ? Color.Black : Color.White;
            SmoothingMode sm = g.SmoothingMode;
            if (micState == 1)
            {
                float room = UI.S(4);
                RectangleF core = new RectangleF(r.X + room, r.Y + room, r.Width - room * 2, r.Height - room * 2);
                float pulse = (float)(micShown * room);
                RectangleF halo = RectangleF.Inflate(core, pulse, pulse);
                Color fill = hoverMic ? Theme.Blend(th.Accent, th.Dark ? Color.White : Color.Black, 0.12) : th.Accent;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (pulse > 0.05f) using (SolidBrush b = new SolidBrush(Theme.Blend(th.Accent, th.InputBack, 0.6))) g.FillEllipse(b, halo);
                using (SolidBrush b = new SolidBrush(fill)) g.FillEllipse(b, core);
                g.SmoothingMode = sm;
                Glyphs.Draw("mic", g, r, contrast);
                return;
            }
            if (micState == 2)
            {
                Glyphs.FillRound(g, th.ButtonHover, r, r.Height / 2);
                Glyphs.Draw("mic", g, r, th.ChromeDim);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float pw = Math.Max(1.6f, 2f * UI.Scale);
                RectangleF arc = new RectangleF(r.X + pw, r.Y + pw, r.Width - pw * 2, r.Height - pw * 2);
                using (Pen p = new Pen(th.Accent, pw)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, arc, (Environment.TickCount / 3) % 360, 90); }
                g.SmoothingMode = sm;
                return;
            }
            if (hoverMic) Glyphs.Hover(g, th, th.ButtonHover, r, r.Height / 2);
            Glyphs.Draw("mic", g, r, th.ChromeFore);
            double pr = MicProgress != null ? MicProgress() : -1;
            if (pr >= 0)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float pw = Math.Max(1.6f, 2f * UI.Scale);
                RectangleF arc = new RectangleF(r.X + pw, r.Y + pw, r.Width - pw * 2, r.Height - pw * 2);
                Color track = Theme.Blend(th.ChromeDim, th.InputBack, th.Dark ? 0.62 : 0.7);
                using (Pen tp = new Pen(track, pw)) g.DrawEllipse(tp, arc);
                using (Pen p = new Pen(th.Accent, pw)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, arc, -90f, (float)Math.Max(6, 360 * Math.Min(1, pr))); }
                g.SmoothingMode = sm;
            }
        }

        string MicTipText
        {
            get
            {
                if (micState == 1) return "Stop dictating (Esc)";
                if (micState == 2) return Dictating ? "Writing down the last words..." : "Getting ready...";
                return MicTip != null ? MicTip() : "Dictate";
            }
        }

        int TileAt(Point p, out bool remove)
        {
            remove = false;
            for (int i = 0; i < tiles.Count; i++)
                if (tiles[i].Contains(p)) { remove = Attachments.RemoveRect(tiles[i]).Contains(p); return i; }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool s = SendRect.Contains(e.Location), ef = EffortRect.Contains(e.Location), at = AttachRect.Contains(e.Location), mi = micVisible && MicRect.Contains(e.Location), sp = SpeakRect.Contains(e.Location);
            bool cx = ShowContextLine && CtxCloseRect.Contains(e.Location);
            bool rm;
            int ti = TileAt(e.Location, out rm);
            Rectangle mr;
            bool mt;
            bool me = MeterLayout(out mr, out mt) && mr.Contains(e.Location);
            Rectangle ur;
            bool ut;
            bool us = UsageLayout(out ur, out ut) && ur.Contains(e.Location);
            if (s != hoverSend || ef != hoverEffort || at != hoverAttach || cx != hoverCtx || ti != hoverTile || rm != hoverRemove || me != hoverMeter || us != hoverUsage || mi != hoverMic || sp != hoverSpeak)
            {
                hoverSend = s; hoverEffort = ef; hoverAttach = at; hoverCtx = cx; hoverTile = ti; hoverRemove = rm; hoverMeter = me; hoverUsage = us; hoverMic = mi; hoverSpeak = sp;
                Cursor = s || ef || at || cx || rm || me || us || mi || sp ? Cursors.Hand : ti >= 0 ? Cursors.Default : Cursors.IBeam;
                tip.Hide(this);
                tip.SetToolTip(this, s ? (running && Box.TextLength == 0 && attachments.Count == 0 ? "Stop (Esc)" : running ? "Send to the agent while it works" : "Send (Enter)") : mi ? MicTipText : sp ? SpeakTipText : at ? "Attach files or images" : rm ? "Remove" : ti >= 0 ? Attachments.Tip(attachments[ti]) : me ? MeterTip : us ? geminiUsage.Tip(DateTime.UtcNow) : null);
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverSend = hoverEffort = hoverAttach = hoverCtx = hoverMeter = hoverRemove = hoverUsage = hoverMic = hoverSpeak = false;
            hoverTile = -1;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            if (SendRect.Contains(e.Location))
            {
                if (running && Box.TextLength == 0 && attachments.Count == 0) { if (StopRequested != null) StopRequested(this, EventArgs.Empty); }
                else if (SendRequested != null) SendRequested(this, EventArgs.Empty);
                return;
            }
            if (micVisible && MicRect.Contains(e.Location)) { if (MicClicked != null) MicClicked(this, EventArgs.Empty); return; }
            if (SpeakRect.Contains(e.Location))
            {
                if (speaking) ReadAloud.Stop();
                else if (SpeakClicked != null) SpeakClicked(this, EventArgs.Empty);
                return;
            }
            if (EffortRect.Contains(e.Location)) { if (EffortClicked != null) EffortClicked(this, EventArgs.Empty); return; }
            if (AttachRect.Contains(e.Location)) { if (AttachClicked != null) AttachClicked(this, EventArgs.Empty); return; }
            Rectangle mr;
            bool mt;
            if (MeterLayout(out mr, out mt) && mr.Contains(e.Location)) { if (MeterClicked != null) MeterClicked(this, EventArgs.Empty); return; }
            Rectangle ur;
            bool ut;
            if (UsageLayout(out ur, out ut) && ur.Contains(e.Location)) { if (UsageClicked != null) UsageClicked(this, EventArgs.Empty); return; }
            bool rm;
            int ti = TileAt(e.Location, out rm);
            if (ti >= 0 && rm) { RemoveAttachment(ti); return; }
            if (ShowContextLine && CtxCloseRect.Contains(e.Location)) { contextOff = true; Relayout(); if (ContextCleared != null) ContextCleared(this, EventArgs.Empty); return; }
            Box.Focus();
        }

        void OnBoxKey(object sender, KeyEventArgs e)
        {
            if (KeyFilter != null && !e.Shift && !e.Control && !e.Alt && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape) && KeyFilter(e.KeyCode))
            {
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
            if (e.KeyCode == Keys.Enter && !e.Shift && !e.Control && !e.Alt)
            {
                e.Handled = e.SuppressKeyPress = true;
                if (SendRequested != null) SendRequested(this, EventArgs.Empty);
            }
            else if (e.KeyCode == Keys.Escape && Dictating)
            {
                e.Handled = e.SuppressKeyPress = true;
                if (MicClicked != null) MicClicked(this, EventArgs.Empty);
            }
            else if (e.KeyCode == Keys.Escape && running)
            {
                e.Handled = e.SuppressKeyPress = true;
                if (StopRequested != null) StopRequested(this, EventArgs.Empty);
            }
            else if (e.KeyCode == Keys.Up && !e.Shift && !e.Control && !e.Alt && Box.TextLength == 0 && attachments.Count == 0 && EditLastRequested != null)
            {
                e.Handled = e.SuppressKeyPress = true;
                EditLastRequested(this, EventArgs.Empty);
            }
            else if (((e.KeyCode == Keys.V && e.Modifiers == Keys.Control) || (e.KeyCode == Keys.Insert && e.Modifiers == Keys.Shift)) && CanPasteAttachment())
            {
                e.Handled = e.SuppressKeyPress = true;
                PasteAttachment();
            }
        }
    }
}
