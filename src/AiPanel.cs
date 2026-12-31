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
        List<string> RunFiles(int runId, RunChangeLog log);
        string UndoRun(int runId, RunChangeLog log, out int reverted, out int kept);
        void ShowSettings();
        void ShowSettings(string page);
        void ShowModelLibrary();
        void UpdateEngine();
        void ShowScheduled();
        void ShowBrowser();
        void OpenLink(string target);
        void RevealAssistant();
        void ResetBrowser();
        bool SidesDiffer(string from, string to);
        void InOneGo(Action act);
        void TurnTo(string from, string to);
        void ChatGone(string path);
        void ClearBrowserHistory();
        List<string> UnsavedNotes(string chatKey);
    }

    partial class AiPanel : Control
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
        bool closable = true;
        readonly ChatView chat = new ChatView();
        readonly TodoStrip todo = new TodoStrip();
        readonly Composer composer = new Composer();
        readonly ThemedTip tip = new ThemedTip();
        readonly System.Windows.Forms.Timer pump = new System.Windows.Forms.Timer();
        ModelChip modelChip { get { return composer.Model; } }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) return;
            UpdateModelChip();
            PerformLayout();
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
        bool titleSet, named;
        CancelToken naming;
        static int oldOnes;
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
            composer.Model.LevelClicked += delegate { ShowThinkingMenu(); };
            todo.Visible = false;
            todo.Closed = settings.StepsClosed;
            todo.Picked += delegate { settings.StepsClosed = todo.Closed; settings.Save(); };
            todo.Toggled += delegate { Soft.Fade(this, new Rectangle(0, HeaderH, Width, Math.Max(1, Height - HeaderH)), 180, PerformLayout); };
            composer.Smooth = Swell;
            chat.LinkClicked += OpenChatLink;
            composer.Box.TextChanged += delegate { DictationEdited(); };
            chat.PictureOf = PictureOf;
            chat.PictureClicked += delegate(string file, string url)
            {
                string kept = OutFiles.ModelOf(file), now = kept == null ? null : ChatPicture(url);
                if (kept != null) ShowModel(now != null && OutFiles.SameContent(kept, now) ? now : kept, FileNameOf(url), now);
                else if (Workspace.ModelShot.Tints(file)) OpenChatLink(url);
                else ShowPicture(file, PictureTitle(url, file), ChatPicture(url));
            };
            chat.FileClicked += OnFileClicked;
            chat.FontsChanged += delegate (float size) { settings.ChatFontSize = size; };
            chat.TypeAhead += delegate (char c) { composer.FocusInput(); composer.Box.SelectedText = c.ToString(); };
            chat.PasteAhead += composer.Paste;
            chat.EmptyChanged += delegate { PerformLayout(); Invalidate(); };
            composer.Box.TextChanged += delegate { chat.Typed(composer.Box.Text); };
            chat.Greeting = Greet;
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
            composer.SendRequested += delegate { Send(); };
            composer.StopRequested += delegate { Stop(); };
            composer.LevelChosen += delegate (string lv) { SetLevel(lv); };
            composer.CustomizeAuto += delegate { host.ShowSettings("Safety"); };
            composer.MeterClicked += delegate { ShowContextMenu(); };
            composer.HeightChanged += delegate { PerformLayout(); };
            composer.ContextCleared += delegate { };
            composer.AttachClicked += delegate { ShowPlusMenu(); };
            composer.VoiceClicked += delegate { ToggleVoice(); };
            composer.MicClicked += delegate { composer.FocusInput(); ToggleDictation(); };
            composer.MicLevel = delegate { DictationSession d = dictation; return d != null ? d.Level : 0; };
            composer.MicOpen = delegate { DictationSession d = dictation; return d == null || !d.Muted; };
            composer.MicProgress = delegate { return Dictation.Local && Dictation.Preparing ? Dictation.Progress : -1; };
            composer.MicTip = delegate { return Dictation.Tip; };
            composer.MicVisible = settings.Dictation == "local" || settings.Dictation == "cloud";
            Dictation.Changed += OnDictationState;
            RouterSignIn.Changed += OnRouterSignIn;
            ReadAloud.Configure(settings); PictureModels.Configure(settings);
            composer.SpeakOn = settings.ReadAloud;
            composer.SpeakClicked += delegate { SetReadAloud(!settings.ReadAloud); };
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
            composer.AutoLevel = settings.AutoLevel;
            TakeLevel(null);
            session.Perms.WebGuard = settings.AiWebGuard;
            session.Perms.SetAutoAllows(settings.AutoAllowList);
            chat.SetFonts(settings.ChatFontSize, "Consolas");
            pump.Interval = 40;
            pump.Tick += delegate { Drain(); };
            pump.Start();
            if (catalog == null) catalog = ModelCatalog.Recall(GetKeys());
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
            foot.ActionLabel = null;
            ChatItem self = foot;
            foot.Action = delegate
            {
                if (running) { Notice("Stop the current task before undoing.", 1); return; }
                int reverted, kept;
                List<string> touched = log != null ? log.NetPaths() : new List<string>(), made = log != null ? log.CreatedFiles() : new List<string>();
                int moved = log == null ? 0 : log.MovedFiles().Count;
                string summary = host.UndoRun(run, log, out reverted, out kept);
                if (reverted > 0) Undone(touched, made, moved, kept > 0);
                self.Undone = true;
                self.UndoneText = kept == 0 ? null : reverted > 0 ? "Partly undone (" + kept + " kept)" : "Nothing undone (" + kept + " kept)";
                DropUndo(self.UndoKey);
                chat.Changed(self);
                if (!string.IsNullOrEmpty(summary)) Notice(summary, 0);
            };
        }

        void Undone(List<string> paths, List<string> made, int moved, bool partly)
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
            if (moved > 0) sb.Append(moved == 1 ? " The file you moved is back in its old place." : " The " + moved + " files you moved are back in their old places.");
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
            if (disposing) { ReadAloud.Stop(this); RouterSignIn.Changed -= OnRouterSignIn; Dictation.Changed -= OnDictationState; StopHandsFree(); if (talkTimer != null) talkTimer.Dispose(); AbortDictation(); pump.Dispose(); tip.Dispose(); if (cancel != null) cancel.Cancel(); }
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

        void ToggleVoice()
        {
            composer.FocusInput();
            if (!handsFree) { StartHandsFree(); return; }
            StopHandsFree();
            ReadAloud.Stop(this);
            Cues.Play(false);
        }

        void ShowPlusMenu()
        {
            ContextMenuStrip m = Menus.Create(th);
            m.Items.Add(Menus.Item("Attach files or pictures...", false, delegate { BeginInvoke(new Action(Attach)); }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Menus.Item("Read replies aloud", settings.ReadAloud, delegate { SetReadAloud(!settings.ReadAloud); }));
            m.Closed += delegate { Menus.Drop(this, m); };
            bool down = chat.Items.Count == 0;
            m.Show(composer, down ? composer.AttachBelow : composer.AttachAnchor, down ? ToolStripDropDownDirection.BelowRight : ToolStripDropDownDirection.AboveRight);
        }

        void SetReadAloud(bool on)
        {
            settings.ReadAloud = on;
            settings.Save();
            composer.SpeakOn = on;
            if (on) ReadAloud.Prepare();
            else if (!handsFree) ReadAloud.Stop();
        }

        bool StartHandsFree()
        {
            handsFree = talked = true;
            Swell(delegate { composer.HandsFree = true; composer.Dictating = true; composer.MicState = 1; });
            ReadAloud.Prepare();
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
            talkNow = false;
            unsaid = new KeyValuePair<string, ChatItem>();
            composer.SendRing = -1;
            if (talkTimer != null) talkTimer.Stop();
            DictationSession d = dictation;
            if (d != null)
            {
                d.Muted = false;
                d.Strict = false;
                if (d.Empty) { dictation = null; dictSend = false; d.Abort(); }
                else if (!d.Stopping) d.Stop();
            }
            Swell(delegate { composer.HandsFree = false; composer.Dictating = dictation != null; UpdateMic(); });
        }

        void LeaveVoice()
        {
            if (!handsFree) return;
            StopHandsFree();
            AbortDictation();
        }

        public void OffScreen()
        {
            StopHandsFree();
            if (dictation == null || dictation.Stopping) return;
            dictation.Stop();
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
            if (handsFree && !string.IsNullOrEmpty(text)) ReadAloud.Speak(text, this, true);
        }

        void DropSaid()
        {
            string a = dictBefore, b = dictAfter;
            dictShown = null;
            composer.Text = a + b;
            composer.Box.Select(Math.Min(a.Length, composer.Box.TextLength), 0);
            dictBefore = a;
            dictAfter = b;
        }

        bool talkNow;
        KeyValuePair<string, ChatItem> unsaid;

        bool MidSentence { get { DictationSession d = dictation; return handsFree && d != null && !d.Stopping && (d.Talking || !d.Empty); } }

        void SayQuestion(string words, ChatItem about)
        {
            if (MidSentence) unsaid = new KeyValuePair<string, ChatItem>(words, about);
            else ReadAloud.Speak(words, this, true, about);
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
            d.Answers = !speakingNow || chat.PendingPermission() != null || chat.PendingQuestion() != null || Asking();
            d.Strict = speakingNow && d.EchoFree;
            d.Muted = !d.EchoFree && (speakingNow || DateTime.UtcNow < talkHush);
            GiveWay();
            if (d.Stopping) return;
            if (talkNow && d.Settled) { TalkSend(); return; }
            if (unsaid.Value != null && !MidSentence)
            {
                KeyValuePair<string, ChatItem> q = unsaid;
                unsaid = new KeyValuePair<string, ChatItem>();
                if (chat.PendingPermission() == q.Value || chat.PendingQuestion() == q.Value) ReadAloud.Speak(q.Key, this, true, q.Value);
            }
            string text = composer.Text.Trim();
            bool said = d.Text.Trim().Length > 0;
            int quiet = d.QuietMs;
            if (running || speakingNow || quiet < 1000 || said) talkActive = DateTime.UtcNow;
            if (!said || speakingNow || !d.Settled || quiet < 350 || text.Length == 0) composer.SendRing = -1;
            else
            {
                int wait = d.Hesitates || Talk.Unfinished(text, Lang) ? 2600 : ".!?\u2026".IndexOf(text[text.Length - 1]) >= 0 ? 1000 : 1400;
                composer.SendRing = Math.Min(1.0, (quiet - 350) / (double)(wait - 350));
                if (quiet >= wait) { TalkSend(); return; }
            }
            if ((DateTime.UtcNow - talkActive).TotalMinutes >= 5)
            {
                StopHandsFree();
                Notice("Voice mode switched off after 5 minutes of quiet. Click the wave button to start it again.", 0);
            }
        }

        ChatItem askedOf;
        bool asks;

        bool Asking()
        {
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                ChatItem x = chat.Items[i];
                if (x.Kind == ChatKind.User) return false;
                if (x.Kind != ChatKind.Assistant || x.Under != null) continue;
                if (x == askedOf && !x.Streaming) return asks;
                string t = (x.Text ?? "").TrimEnd(' ', '\n', '*', '_', ')', '"', '\u201D');
                askedOf = x;
                return asks = t.IndexOfAny(new[] { '?', '\uFF1F', '\u061F', '\u037E' }, Math.Max(0, t.Length - 160)) >= 0;
            }
            return false;
        }

        DateTime voiceLast;
        int stepsSaid;

        void SayStep(ChatItem x)
        {
            if (!handsFree || !running || !Voiced || x == null || x.Spoken || x.Under != null || ReadAloud.Speaking || MidSentence) return;
            string t = x.Text.Trim();
            if (t.Length == 0 || t.Length > 180 || t.IndexOf('\n') >= 0 || (DateTime.UtcNow - voiceLast).TotalSeconds < (stepsSaid == 0 ? 7 : 30)) return;
            stepsSaid++;
            voiceLast = DateTime.UtcNow;
            Say(x, null);
        }

        void TalkSend()
        {
            DictationSession d = dictation;
            if (d == null) return;
            string said = d.Take().Trim();
            string text = composer.Text.Trim();
            bool asked = talkNow && dictBefore.Trim().Length + dictAfter.Trim().Length > 0;
            talkNow = false;
            composer.SendRing = -1;
            talkActive = DateTime.UtcNow;
            if (!asked && (said.Length == 0 || Talk.Noise(said))) { DropSaid(); return; }
            if (Talk.Off(said)) { DropSaid(); StopHandsFree(); Cues.Play(false); return; }
            if (Talk.Stop(said, Lang)) { DropSaid(); if (running) Stop(); else ReadAloud.Stop(); return; }
            ChatItem perm = running ? chat.PendingPermission() : null;
            int choice = perm == null ? -1 : Talk.Decision(said, Lang);
            bool click = perm != null && perm.Ask != null && perm.Ask.High;
            if (choice > 0 && click) { DropSaid(); TalkSay(Phrases.Get(Lang, Phrases.Click)); return; }
            if (choice >= 0)
            {
                DropSaid();
                if (choice == 2 && (perm.Ask == null || !perm.Ask.AllowRemember)) choice = 1;
                chat.Resolve(perm, choice == 2 ? PermissionDecision.AllowAlways : choice == 1 ? PermissionDecision.Allow : PermissionDecision.Deny);
                Cues.Play(false);
                return;
            }
            ChatItem pq = chat.PendingQuestion();
            if (!asked && running && perm == null && pq == null && Talk.Nod(said)) { DropSaid(); return; }
            if (pq != null && pq.Question != null && pq.Question.Options.Count > 0 && !pq.Question.Wait)
            {
                int c = Talk.Choice(said, pq.Question.Options.Count, Lang);
                if (c >= 0) text = (c + 1).ToString(CultureInfo.InvariantCulture);
            }
            dictBefore = "";
            dictAfter = "";
            dictShown = null;
            composer.Text = text;
            if (!running) stepsSaid = 0;
            voiceLast = DateTime.UtcNow;
            Send();
            Cues.Play(false);
            if (perm != null && unsaid.Value == null) TalkSay(Phrases.Get(Lang, click ? Phrases.Click : Phrases.YesNo));
        }

        void GiveWay()
        {
            DictationSession d = dictation;
            if (!handsFree || d == null || !d.EchoFree || !ReadAloud.Speaking) return;
            if (!d.Talking) { ReadAloud.Soften(d.Hearing); return; }
            talkBarged = true;
            ReadAloud.Stop();
        }

        string PermissionWords(PermissionAsk ask)
        {
            PermissionAsk a = AskWords.In(Lang, ask);
            StringBuilder sb = new StringBuilder(Phrases.Get(Lang, Phrases.NeedsOk)).Append(' ');
            sb.Append(a.Title.TrimEnd('.')).Append(". ");
            if (a.About.Length > 0) sb.Append(a.Summary.TrimEnd('.')).Append(". ").Append(a.About.Trim()).Append(' ');
            if (!string.IsNullOrEmpty(a.Reason)) sb.Append(a.Reason.Trim()).Append(' ');
            if (a.High) sb.Append(Phrases.Get(Lang, Phrases.Click));
            else if (handsFree) sb.Append(Phrases.Get(Lang, Phrases.YesNo));
            return sb.ToString();
        }

        string QuestionWords(UserQuestion q)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(q.Title.Trim());
            if (!string.IsNullOrEmpty(q.Detail)) sb.Append("\n\n").Append(q.Detail.Trim());
            return sb.ToString();
        }

        void OnSpeechState()
        {
            OnUiThread(delegate
            {
                composer.Speaking = ReadAloud.Speaking;
                if (!ReadAloud.Speaking) voiceLast = DateTime.UtcNow;
                if (handsFree && !ReadAloud.Speaking && !running)
                {
                    if (!talkBarged) TalkTurn();
                    talkBarged = false;
                }
            });
        }

        void OnSpeechProblem(string msg)
        {
            OnUiThread(delegate { if (Visible) Notice(msg, 1); });
        }

        bool wasDictated;

        string SoundState()
        {
            bool spoken = wasDictated;
            wasDictated = false;
            if (handsFree) return "Voice mode is on: the user talks to you and hears your replies";
            string s = settings.ReadAloud ? "Read aloud is on: the user hears your replies" : "";
            if (spoken) s += (s.Length > 0 ? " | " : "") + "This message was dictated";
            return s;
        }

        bool Voiced { get { return (settings.ReadAloud || handsFree) && InFront; } }

        void SpeakAnswer()
        {
            List<ChatItem> parts = new List<ChatItem>();
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                ChatItem x = chat.Items[i];
                if (x.Kind == ChatKind.Notice) continue;
                if (x.Kind != ChatKind.Assistant || x.Under != null || x.Streaming) break;
                parts.Insert(0, x);
            }
            foreach (ChatItem x in parts) SpeakItem(x);
        }

        void SpeakLead(object about)
        {
            for (int i = chat.Items.Count - 2; i >= 0; i--)
            {
                ChatItem x = chat.Items[i];
                if (x.Kind == ChatKind.Notice || ChatView.AskCard(x)) continue;
                if (x.Kind == ChatKind.Assistant && x.Under == null && !x.Spoken && x.Text.Trim().Length > 0) Say(x, about);
                return;
            }
        }

        void SpeakItem(ChatItem x)
        {
            if (Voiced && x != null && !x.Spoken && !x.Draft && x.Under == null && x.Text.Trim().Length > 0) Say(x, null);
        }

        void Say(ChatItem x, object about)
        {
            x.Spoken = true;
            ReadAloud.Speak(x.Raw ?? x.Text, this, true, about);
        }

        internal string Lang
        {
            get
            {
                string all = "";
                for (int i = chat.Items.Count - 1; i >= 0; i--)
                {
                    ChatItem x = chat.Items[i];
                    if (x.Kind != ChatKind.Assistant && x.Kind != ChatKind.User) continue;
                    string l = Phrases.Of(x.Text);
                    if (l.Length > 0) return l;
                    if (all.Length > 0 && (l = Phrases.Of(all + "\n" + x.Text)).Length > 0) return l;
                    all += "\n" + x.Text;
                }
                return "en";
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
            d.TextChanged += delegate (string text) { OnUiThread(delegate { if (dictation == d) { if (!string.IsNullOrEmpty(text)) { wasDictated = true; if (handsFree) composer.Sound.React(Moods.Heard(text)); } ShowDictated(text); } }); };
            d.Ended += delegate (string error) { OnUiThread(delegate { if (dictation == d) EndDictation(error); }); };
            d.Changed += delegate { OnUiThread(delegate { if (dictation == d) UpdateMic(); }); };
            d.SpeechNoticed += delegate { OnUiThread(delegate { if (dictation == d) GiveWay(); }); };
            d.WantEchoFree = talk;
            dictation = d;
            Shape(delegate { composer.Dictating = true; UpdateMic(); });
            err = d.Start();
            if (err != null)
            {
                dictation = null;
                Shape(delegate { composer.Dictating = false; UpdateMic(); });
                Notice(err, 1);
                return false;
            }
            UpdateMic();
            return true;
        }

        void Shape(Action change) { if (composer.HandsFree) change(); else Swell(change); }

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

        bool dictSetting;
        int dictFrom, dictTo;

        void ShowDictated(string text)
        {
            CueTextBox box = composer.Box;
            if (dictShown != null && box.Text != dictShown) { DictationEdited(); return; }
            text = text ?? "";
            string a = text.Length > 0 && dictBefore.Length > 0 && !char.IsWhiteSpace(dictBefore[dictBefore.Length - 1]) && !char.IsWhiteSpace(text[0]) ? " " : "";
            string b = text.Length > 0 && dictAfter.Length > 0 && !char.IsWhiteSpace(dictAfter[0]) && !char.IsWhiteSpace(text[text.Length - 1]) ? " " : "";
            string now = dictBefore + a + text + b + dictAfter, was = box.Text;
            int from = dictBefore.Length + a.Length, to = from + text.Length;
            if (now != was)
            {
                int p, s, sel = box.SelectionStart, len = box.SelectionLength;
                Same(was, now, out p, out s);
                bool follow = dictShown == null || (len == 0 && sel == dictTo);
                int at = follow ? to : sel <= p ? sel : Math.Max(p, Math.Min(now.Length, sel + now.Length - was.Length));
                int span = follow ? 0 : sel <= p ? (sel + len <= p ? len : 0) : sel >= was.Length - s ? len : 0;
                dictSetting = true;
                try
                {
                    box.Change(p, was.Length - s - p, now.Substring(p, now.Length - s - p), at, span);
                    if (box.Text != now) { box.Text = now; box.Select(at, span); }
                }
                finally { dictSetting = false; }
                if (follow) box.ScrollToCaret();
            }
            dictFrom = from;
            dictTo = to;
            dictShown = now;
        }

        static void Same(string a, string b, out int start, out int end)
        {
            int max = Math.Min(a.Length, b.Length);
            start = 0;
            while (start < max && a[start] == b[start]) start++;
            end = 0;
            while (end < max - start && a[a.Length - 1 - end] == b[b.Length - 1 - end]) end++;
        }

        void DictationEdited()
        {
            DictationSession d = dictation;
            if (d == null || dictSetting) return;
            string now = composer.Box.Text;
            int caret = Math.Max(0, Math.Min(now.Length, composer.Box.SelectionStart));
            if (dictShown == null || dictTo == dictFrom)
            {
                dictBefore = now.Substring(0, caret);
                dictAfter = now.Substring(caret);
                if (dictShown == null) return;
                dictFrom = dictTo = caret;
                dictShown = now;
                return;
            }
            if (now == dictShown) return;
            int p, s, delta = now.Length - dictShown.Length;
            Same(dictShown, now, out p, out s);
            int cut = dictShown.Length - s, at = caret - delta;
            if (cut == p && at >= 0 && at <= dictShown.Length && string.CompareOrdinal(dictShown, 0, now, 0, at) == 0 && string.CompareOrdinal(dictShown, at, now, caret, dictShown.Length - at) == 0) p = cut = at;
            if (cut <= dictFrom)
            {
                dictFrom += delta;
                dictTo += delta;
                dictBefore = now.Substring(0, dictFrom);
            }
            else if (p == dictTo && cut == dictTo)
            {
                d.Insert(now.Substring(p, delta));
                dictTo += delta;
            }
            else if (p >= dictTo) dictAfter = now.Substring(dictTo);
            else
            {
                dictFrom = Math.Min(dictFrom, p);
                dictTo = Math.Max(dictFrom, Math.Max(dictTo, cut) + delta);
                dictBefore = now.Substring(0, dictFrom);
                dictAfter = now.Substring(dictTo);
                d.Rewrite(now.Substring(dictFrom, dictTo - dictFrom));
            }
            dictShown = now;
        }

        void EndDictation(string error)
        {
            dictation = null;
            Shape(delegate { composer.Dictating = false; UpdateMic(); });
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
            Shape(delegate { composer.Dictating = false; UpdateMic(); });
        }

        public TextBox InputTextBox { get { return composer.Box; } }
        public bool Running { get { return running; } }
        public bool OnEngine { get { return running && LocalModelPicked(); } }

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
            if ((composer.Text.Trim().Length > 0 || composer.HasAttachments) && quietMs < 300000) return false;
            if (chat.PendingPermission() != null || chat.PendingQuestion() != null) return false;
            return away || quietMs >= (chat.Items.Count > 0 ? 300000 : 60000);
        }

        public bool CheckSchedule(DateTime now, bool away, int quietMs)
        {
            if (Program.Erased) return false;
            ScheduledTask t = Schedule.FirstDue(Scheduled(), now);
            if (t == null || !FreeForTask(away, quietMs)) return false;
            if (!LocalModelPicked() && !Schedule.Connected()) return false;
            Schedule.Ran(t, now);
            Schedule.Save(scheduled);
            scheduled = null;
            if (!Visible) host.RevealAssistant();
            bool had = chatFile != null || chat.Items.Count > 0;
            StashDraft();
            SaveChat();
            string left = chatFile;
            ClearView(false, false);
            if (had) host.TurnTo(left, null);
            string folder = WorkFolders.Clean(t.Folder) ?? "";
            if (folder.Length > 0 && WorkFolders.Check(folder) != null)
            {
                NewChatFile(t.Name);
                titleSet = true;
                Notice("Scheduled task \"" + t.Name + "\" did not run, because Mingent can\u2019t work in its folder " + ShortPath(folder) + " right now. Scheduled, in the list on the left, has the folder.", 1);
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
            Notice("Scheduled task \"" + t.Name + "\": " + char.ToLowerInvariant(when[0]) + when.Substring(1) + ". Scheduled, in the list on the left, changes it or switches it off.", 0);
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
        public string WindowKey { get { return chatFile ?? "~" + conversation.ToString(CultureInfo.InvariantCulture); } }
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
            if (closable != (notes || browser)) { closable = notes || browser; bClose.Visible = closable; PerformLayout(); }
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

        int cornerRoom = UI.S(10);

        public int CornerRoom { set { if (cornerRoom == value) return; cornerRoom = value; PerformLayout(); Invalidate(); } }

        protected override void WndProc(ref Message m)
        {
            if (WindowFrame.Through(this, ref m, null)) return;
            base.WndProc(ref m);
        }

        public static int HeaderH { get { return UI.S(52); } }

        static int SideRoom { get { return UI.S(16); } }

        public static int ColumnWidth(int w) { return Math.Max(UI.S(120), Math.Min(UI.S(760), w - SideRoom * 2 - UI.S(6))); }

        bool EmptyLayout { get { return chat.Items.Count == 0 && !running; } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int w = Width, h = Height;
            int hh = HeaderH, b = UI.S(36), y0 = UI.S(8), step = b + UI.S(2);
            int x = w - cornerRoom - b;
            if (closable) { bClose.SetBounds(x, y0, b, b); x -= step; }
            bMore.SetBounds(x, y0, b, b); x -= step;
            bBrowser.SetBounds(x, y0, b, b); x -= step;
            bNotes.SetBounds(x, y0, b, b); x -= step;
            bTemp.SetBounds(x, y0, b, b);
            bTemp.Visible = temporary || EmptyLayout;
            int pad = SideRoom;
            int colW = ColumnWidth(w);
            int colX = Math.Max(pad, (w - colW) / 2);
            chat.MaxContent = colW;
            int ch = composer.PreferredHeight(colW);
            bool bare = EmptyLayout, steps = !bare && todo.HasItems;
            Rectangle box, talk, list = Rectangle.Empty, anchor = Rectangle.Empty;
            if (bare)
            {
                int above = UI.S(170), below = UI.S(80);
                int top = Math.Max(hh + above, (h - Math.Min(ch, composer.LeastHeight) - above - below) / 2 + above);
                top = Math.Min(top, Math.Max(hh + UI.S(10), h - pad - ch));
                box = new Rectangle(colX, top, colW, ch);
                talk = new Rectangle(0, hh, w, Math.Max(UI.S(40), h - hh));
                anchor = new Rectangle(colX, top - hh, colW, ch);
            }
            else
            {
                int y = h - pad - ch;
                box = new Rectangle(colX, y, colW, ch);
                if (steps)
                {
                    todo.Room = Math.Max(0, (h - hh - ch) * 35 / 100);
                    int th2 = todo.PreferredHeight;
                    y -= th2 + UI.S(8);
                    list = new Rectangle(colX, y, colW, th2);
                }
                talk = new Rectangle(0, hh, w, Math.Max(UI.S(40), y - hh - UI.S(6)));
            }
            Action put = delegate
            {
                todo.Visible = steps;
                if (steps) todo.Bounds = list;
                composer.Bounds = box;
                chat.EmptyAnchor = anchor;
                chat.EmptyCard = anchor.IsEmpty ? Rectangle.Empty : new Rectangle(anchor.X, anchor.Y, anchor.Width, composer.CardHeight);
                Invalidate();
                chat.Bounds = talk;
                if (bare) chat.Invalidate();
                PlaceSlash();
            };
            bool moved = laid == Size && (composer.Bounds != box || chat.Bounds != talk || todo.Visible != steps);
            laid = Size;
            if (moved) InOneGo(put); else put();
        }

        Size laid;

        void PlaceSlash()
        {
            composer.Down = chat.Items.Count == 0;
            if (!slash.Visible) return;
            int sh = slash.PreferredHeight;
            int sw = Math.Min(composer.Width - UI.S(16), slash.PreferredWidth);
            int sy = composer.Top - sh - UI.S(6);
            if (SlashBelow) sy = composer.Bottom + UI.S(6);
            slash.SetBounds(composer.Left + UI.S(8), sy, Math.Max(UI.S(120), sw), sh);
            slash.BringToFront();
        }

        bool SlashBelow { get { int sh = slash.PreferredHeight; return composer.Top - sh - UI.S(6) < HeaderH || chat.Items.Count == 0 && composer.Bottom + UI.S(6) + sh < Height - UI.S(12); } }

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
                if (t.Length == 1 && (it.Note != null || c.Name == "/clear")) continue;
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
            if (slash.Visible) { PlaceSlash(); slash.Invalidate(); return; }
            Soft.Rise(this, delegate { return slash.Bounds; }, SlashBelow ? -UI.S(8) : UI.S(8), 170, delegate { slash.Visible = true; PerformLayout(); PlaceSlash(); });
        }

        void HideSlash()
        {
            if (!slash.Visible) return;
            Soft.Fade(this, slash.Bounds, 110, delegate { slash.Visible = false; });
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
            Backdrop.Paint(g, th, ClientRectangle, 0);
            Relief.Shadow(g, new Rectangle(composer.Left, composer.Top, composer.Width, composer.CardHeight), composer.Radius, th, Relief.Box);
            string title = temporary ? "Temporary chat" : "";
            string full = null;
            if (title.Length > 0)
            {
                int right = (bTemp.Visible ? bTemp.Left : bNotes.Left) - UI.S(12);
                int left = UI.S(20);
                int room = Math.Max(UI.S(20), right - left);
                using (Font f = new Font(UI.Font.FontFamily, UI.Font.Size * 1.04f, FontStyle.Regular))
                {
                    TextRenderer.DrawText(g, title, f, new Rectangle(left, UI.S(9), room, UI.S(34)), th.Fore,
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
            if (RouterSignIn.Waiting)
            {
                chat.EmptyTitle = "Go on in your browser";
                chat.EmptyActions.Add(new KeyValuePair<string, Action>("Open the page again", RouterSignIn.Again));
                chat.EmptyActions.Add(new KeyValuePair<string, Action>("Cancel", RouterSignIn.Cancel));
                chat.EmptyText = "Sign in to OpenRouter there and allow Mingent. It goes on here by itself.";
            }
            else if (joined) chat.EmptyText = JoinedText();
            else if (!HasAnyModel())
            {
                KeyValuePair<string, Action> connect = new KeyValuePair<string, Action>("Connect OpenRouter", ConnectRouter), download = new KeyValuePair<string, Action>("Download a model", delegate { host.ShowModelLibrary(); });
                string refused = RejectedKey();
                if (refused != null)
                {
                    chat.EmptyTitle = "Your " + refused + " key was not accepted";
                    chat.EmptyActions.Add(new KeyValuePair<string, Action>("Check the key", delegate { host.ShowSettings("Cloud models"); }));
                    if (refused == "OpenRouter") chat.EmptyActions.Add(new KeyValuePair<string, Action>("Connect again", ConnectRouter));
                    chat.EmptyActions.Add(download);
                    chat.EmptyText = refused + " rejected the saved API key, so its models can\u2019t be used. A key stops working when it is deleted, runs out or expires.";
                }
                else
                {
                    chat.EmptyTitle = "Let\u2019s get you a model";
                    chat.EmptyActions.Add(connect);
                    chat.EmptyActions.Add(download);
                    chat.EmptyActions.Add(new KeyValuePair<string, Action>("Use an API key", delegate { host.ShowSettings("Cloud models"); }));
                    chat.EmptyText = RouterSignIn.Said ?? "OpenRouter has free models with a daily limit. A downloaded model runs on this PC, so nothing leaves it. Keys from Claude, OpenAI and Gemini work too.";
                }
            }
            else chat.EmptyText = temporary ? "Not saved to your chats, and memory stays off. It\u2019s gone, with the files it makes in its folder, when you start a new chat or close Mingent." : "";
            chat.Invalidate();
        }

        bool joined;
        Action afterJoin;

        ChatItem joinCard;
        string joinSaid, joinLabel;
        Action joinAct;

        void OnRouterSignIn()
        {
            OnUi(delegate
            {
                if (!RouterSignIn.Waiting && !joined)
                {
                    if (joinCard != null) JoinCard(joinCard, joinSaid, joinLabel, joinAct, null, null);
                    else if (RouterSignIn.Said != null && chat.Items.Count > 0) Notice(RouterSignIn.Said, 1);
                    joinCard = null;
                    afterJoin = null;
                }
                UpdateEmptyState();
            });
        }

        void JoinCard(ChatItem card, string text, string label, Action act, string second, Action also)
        {
            card.Text = text;
            card.ActionLabel = label;
            card.Action = act;
            card.SecondLabel = second;
            card.Second = also;
            chat.Changed(card);
        }

        void ConnectRouter() { ConnectRouter(null, null); }

        void ConnectRouter(ChatItem card, Action then)
        {
            string err = RouterSignIn.Begin(delegate(string key) { OnUi(delegate { TakeRouterKey(key); }); });
            joinCard = err == null ? card : null;
            afterJoin = err == null ? then : null;
            if (err != null) Notice(err, 1);
            else if (card != null)
            {
                joinSaid = card.Text;
                joinLabel = card.ActionLabel;
                joinAct = card.Action;
                JoinCard(card, "Go on in your browser. Sign in to OpenRouter there and allow Mingent, then it goes on here by itself.", "Open the page again", RouterSignIn.Again, "Cancel", RouterSignIn.Cancel);
            }
            else if (chat.Items.Count > 0) Notice("Sign in to OpenRouter in your browser and allow Mingent there.", 0);
        }

        void TakeRouterKey(string key)
        {
            string safe = Secret.Protect(key);
            joinCard = null;
            if (string.IsNullOrEmpty(safe)) { afterJoin = null; Notice("Windows could not encrypt the key, and Mingent never stores a key unencrypted. OpenRouter isn\u2019t connected.", 2); return; }
            settings.KeyOpenRouter = safe;
            settings.Save();
            joined = true;
            if (KeysChanged != null) KeysChanged(this, EventArgs.Empty);
            if (chat.Items.Count > 0 && afterJoin == null) Notice("OpenRouter is connected. Its models are in the model menu.", 0);
            Form f = FindForm();
            if (f != null && Form.ActiveForm != f) FlashTaskbar(f);
        }

        public event EventHandler KeysChanged;

        void Joined(CatalogSnapshot s)
        {
            ProviderState ps = s.State("openrouter");
            if (!joined || !ps.Reachable || !s.Models.Exists(delegate(ModelEntry m) { return m.Provider == "openrouter"; })) return;
            KeepFree(s);
            Action go = afterJoin;
            afterJoin = null;
            if (chat.Items.Count > 0) joined = false;
            if (go != null) go();
        }

        void KeepFree(CatalogSnapshot s)
        {
            if (MyModel.Length > 0 || AutoRef(s) != ModelCatalog.FreeRef) return;
            settings.AiModel = ModelCatalog.FreeRef;
            settings.Save();
        }

        string JoinedText()
        {
            ModelEntry m = SelectedEntry();
            if (m == null) return "OpenRouter is connected. Getting its models.";
            if (ModelRef() != ModelCatalog.FreeRef) return "OpenRouter is connected. You\u2019re using " + NameOf(m) + ", the other models are in the menu below.";
            int most = catalog.State("openrouter").FreeLimit;
            return "OpenRouter is connected. " + NameOf(m) + " is free" + (most > 0 ? ", with " + most + " requests a day" : "") + (m.Quiet ? ". Its host doesn\u2019t keep what you send." : ". Its host may keep what you send and train on it.");
        }

        static string NameOf(ModelEntry m)
        {
            string name = m.Display;
            int maker = m.Provider == "openrouter" ? name.IndexOf(": ", StringComparison.Ordinal) : -1;
            if (maker > 0) name = name.Substring(maker + 2);
            return m.Free && name.EndsWith(" (free)", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 7) : name;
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

        void SetPlan(bool on)
        {
            if (composer.Plan != on) composer.Plan = on;
            session.Perms.Planning = on;
            UpdateEmptyState();
        }

        string level = "manual";
        static readonly string FullMark = "full " + Guid.NewGuid().ToString("N");

        bool wasFull;

        void TakeLevel(string kept)
        {
            wasFull = kept != null && kept != FullMark && kept.StartsWith("full ", StringComparison.Ordinal);
            level = kept == FullMark ? "full" : string.IsNullOrEmpty(kept) ? (settings.AiMode == "auto" ? "auto" : "manual") : kept == "manual" ? "manual" : "auto";
            composer.Level = level;
            session.Perms.Mode = level;
        }

        void SetAuto(bool on) { SetLevel(on ? "auto" : "manual"); }

        const string LocalFullAutoNote = "With a local model this is riskier: smaller models make more mistakes and are easier for a web page to trick. A cloud model such as Claude, GPT or Gemini is the safer choice.";

        bool LocalModelPicked()
        {
            ModelEntry m = SelectedEntry();
            if (m != null) return !m.Cloud;
            string r = MyModel;
            int c = r.IndexOf(':');
            string p = c > 0 ? r.Substring(0, c) : "";
            return p == "engine" || p == "lmstudio" || (p == "custom" && Http.IsLoopback(settings.CustomUrl ?? ""));
        }

        void SetLevel(string lv)
        {
            if (lv != "auto" && lv != "full") lv = "manual";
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
            if (lv != "full") settings.AiMode = lv;
            session.Perms.Mode = lv;
            settings.Save();
            SaveSoon();
            UpdateEmptyState();
            if (lv == "auto" && was == "manual" && !settings.AiAutoExplained)
            {
                settings.AiAutoExplained = true;
                settings.Save();
                Notice("Auto is on: the agent edits files, runs commands and browses without asking. It still asks before risky steps like installing software, wide deletes, system changes, passwords and payments" +
                       (settings.AiWebGuard ? ", and before commands that could change things once it has read web content" : "") + ". You choose what Auto asks before in Settings > Safety, and Undo under a reply reverts file changes.", 0);
            }
            if (lv == "full" && was != "full")
                Notice("Full auto is on in this chat: the agent asks nothing here. Click the red Full auto under the message box to change it; it also goes back to Auto when Mingent closes." + (LocalModelPicked() ? " " + LocalFullAutoNote : ""), 2);
            ChatItem pending = chat.PendingPermission();
            if (pending == null || lv == "manual" || pending.Ask.EvenInFull) return;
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

        static readonly System.Text.RegularExpressions.Regex BareDone = new System.Text.RegularExpressions.Regex(@"^(?:(?:the|task|work|it|its|it’s|is|has|been|all|now|fully|everything|i|i’m|am|done|finished|complete|completed|set|that’s|that|ok|okay|great|here|you|go|let|me|know|if|need|anything|else|any|more|changes|want|help|and|of|with|further|questions)\b[\s.!,]*)+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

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
                if (x.Front) return;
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
                if (x.Whole && StatusWords.StatusOnly(x.Text) || x.Front && !x.Whole) continue;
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
            foreach (ChatItem x in parts) { x.Draft = false; if (trailing) x.Surfaced = true; }
            if (to > at)
            {
                chat.Items.RemoveRange(from, parts.Count);
                chat.Items.InsertRange(to - parts.Count + 1, parts);
            }
            chat.Changed(draft);
        }

        public bool Settled { get { return catalog != null || ModelRef().Length > 0; } }

        bool refreshAgain;

        public void RefreshConnection(bool force)
        {
            if (refreshing) { refreshAgain |= force; return; }
            if (!force && (DateTime.UtcNow - lastRefresh).TotalSeconds < 20) return;
            refreshing = true;
            lastRefresh = DateTime.UtcNow;
            ProviderKeys k = GetKeys();
            CatalogSnapshot before = catalog;
            Thread t = new Thread(delegate ()
            {
                CatalogSnapshot snap = null;
                try { snap = ModelCatalog.Refresh(k, true, null, before, delegate(CatalogSnapshot s) { Post(s, false); }, new CancelToken()); } catch { }
                Post(snap, true);
                if (snap != null) ModelCatalog.Remember(snap);
            });
            t.IsBackground = true;
            t.Name = "Model lists";
            t.Start();
        }

        void Post(CatalogSnapshot s, bool last)
        {
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (last) refreshing = false;
                    if (s != null) catalog = s;
                    if (last && refreshAgain) { refreshAgain = false; RefreshConnection(true); }
                    else if (last && s != null) Joined(s);
                    UpdateModelChip();
                    if (modelMenu == null || modelMenu.IsDisposed || !modelMenu.Visible || menuSign == MenuSign()) return;
                    FillModelMenu(modelMenu);
                    Menus.Open(modelMenu, modelChip, UI.S(4), chat.Items.Count == 0);
                }));
            }
            catch { refreshing = false; }
        }

        string menuSign;
        static readonly string[] MenuOrder = { "engine", "lmstudio", "anthropic", "openai", "gemini", "openrouter", "custom" };

        string MenuSign()
        {
            if (catalog == null) return "";
            StringBuilder sb = new StringBuilder(ModelRef());
            EngineRelease upd = EngineUpdates.Available;
            sb.Append(upd == null ? "" : upd.Version);
            foreach (string p in MenuOrder)
            {
                ProviderState st = catalog.State(p);
                sb.Append('\n').Append(p).Append(st.Status).Append(st.Configured).Append(st.Reachable).Append(st.NeedsKey);
                int n = 0;
                foreach (ModelEntry m in catalog.Models) if (m.Provider == p && (++n < 8 || m.Loaded)) sb.Append('|').Append(m.Id).Append(m.Display).Append(m.Loaded);
                sb.Append(n);
            }
            return sb.ToString();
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
            k.Free = MyModel == ModelCatalog.FreeRef;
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
            if (snap.State("openrouter").FreeTier && snap.Find(ModelCatalog.FreeRef) != null) return ModelCatalog.FreeRef;
            foreach (ModelEntry e in snap.Models) if (e.Provider == "openrouter") return e.Ref;
            foreach (ModelEntry e in snap.Models) if (e.Provider == "custom") return e.Ref;
            return "";
        }

        string chatModel, chatEffort;

        string MyEffort { get { return chatEffort ?? settings.AiEffort ?? ""; } }

        void PickEffort(string level)
        {
            chatEffort = settings.AiEffort = level;
            settings.Save();
            if (chat.Items.Count > 0) SaveChat();
            UpdateModelChip();
        }


        string MyModel { get { return chatModel ?? settings.AiModel ?? ""; } }

        public void UseModel(string modelRef) { Choose(modelRef); }

        string ModelRef()
        {
            string r = MyModel;
            return r.Length > 0 ? r : AutoRef(catalog);
        }

        ModelEntry SelectedEntry()
        {
            if (catalog == null) return null;
            string r = ModelRef();
            if (r.Length == 0) return null;
            return catalog.Find(r);
        }

        string missing;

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
                int maker = provider == "openrouter" ? name.IndexOf(": ", StringComparison.Ordinal) : -1;
                if (maker > 0) name = name.Substring(maker + 2);
                state = m.Loaded || m.Cloud ? 1 : 0;
            }
            else if (r == ModelCatalog.FreeRef)
            {
                name = "Best free model";
                state = 0;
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
                name = provider == "engine" ? Path.GetFileNameWithoutExtension(id) : ModelCatalog.Spoken(id);
                state = catalog == null || catalog.When == DateTime.MinValue || refreshing && missing != r ? 0 : 2;
            }
            missing = state == 2 ? r : null;
            bool other = modelChip.Set(name, EffortLabel(), state);
            composer.PerformLayout();
            if (other) composer.Invalidate();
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
            string e = MyEffort;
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
            return e == "on" ? "Thinking" : e == "off" || e == "none" ? "No thinking" : EffortLevels.Name(e);
        }

        void AddThinking(ContextMenuStrip m)
        {
            List<string> opts = EffortOptions();
            if (opts.Count < 2) return;
            ModelEntry sel = SelectedEntry();
            List<string> names = new List<string>(), tips = new List<string>();
            foreach (string o in opts)
            {
                names.Add(o == "off" || o == "none" ? "Off" : EffortLevels.Name(o));
                int tokens = sel != null && sel.BudgetThinking && o != "off" ? OpenAiChatBackend.ThinkingBudget(o, sel.Context) : 0;
                tips.Add(tokens > 0 ? "Thinks for up to " + (tokens >= 1024 ? (tokens / 1024) + "K" : tokens.ToString(CultureInfo.InvariantCulture)) + " tokens" : o == "off" || o == "none" ? "Answers right away, the fastest" : null);
            }
            StepPicker p = new StepPicker(th, "Thinking", names, tips, Math.Max(0, opts.IndexOf(CurrentEffort())));
            p.Picked += delegate(int k) { PickEffort(opts[k]); };
            ToolStripControlHost host = new ToolStripControlHost(p);
            host.AutoSize = false;
            host.Margin = host.Padding = Padding.Empty;
            host.Size = p.Size = new Size(p.PreferredWidth, UI.S(40));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(host);
        }

        static string LevelNote(string level)
        {
            switch (level)
            {
                case "off": case "none": return "Answers right away";
                case "on": return "Thinks before it answers";
                case "minimal": return "Hardly thinks, almost as fast as off";
                case "low": return "Thinks briefly";
                case "medium": return "Good for most things";
                case "high": return "For hard tasks, takes longer";
                case "xhigh": return "For very hard tasks";
                case "max": return "Thinks as long as it can, the slowest";
            }
            return "";
        }

        void ShowThinkingMenu()
        {
            List<string> opts = EffortOptions();
            if (opts.Count < 2) { ShowModelMenu(); return; }
            string cur = CurrentEffort();
            ContextMenuStrip m = Menus.Create(th);
            foreach (string o in opts)
            {
                string level = o;
                m.Items.Add(Menus.Choice(o == "off" || o == "none" ? "Off" : o == "on" ? "On" : EffortLevels.Name(o), LevelNote(o), o == cur, delegate { PickEffort(level); }));
            }
            m.Closed += delegate { Menus.Drop(this, m); };
            Menus.Open(m, modelChip, UI.S(4), chat.Items.Count == 0);
        }

        void ShowModelMenu()
        {
            ContextMenuStrip m = Menus.Create(th);
            RefreshConnection(true);
            FillModelMenu(m);
            modelMenu = m;
            m.Closed += delegate { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(delegate { if (modelMenu == m) modelMenu = null; m.Dispose(); })); };
            Menus.Open(m, modelChip, UI.S(4), chat.Items.Count == 0);
        }

        static string ProviderTitle(string p)
        {
            switch (p)
            {
                case "engine": return "On this PC";
                case "anthropic": return "Claude";
                case "openai": return "OpenAI";
                case "gemini": return "Gemini";
                case "openrouter": return "OpenRouter";
                case "lmstudio": return "LM Studio";
                case "custom": return "Your server";
            }
            return p;
        }

        const int MenuModels = 5;

        void FillModelMenu(ContextMenuStrip m)
        {
            int most = MenuModels, room = Math.Max(Menus.Room(modelChip, UI.S(4), false), Menus.Room(modelChip, UI.S(4), true));
            m.MaximumSize = Size.Empty;
            do FillModelMenu(m, most); while (--most > 2 && m.GetPreferredSize(Size.Empty).Height > room);
            Size size = m.GetPreferredSize(Size.Empty);
            if (size.Height <= room) return;
            int x, whole = Menus.Beside(modelChip, UI.S(4), size.Width, out x);
            for (most = whole > room ? MenuModels : 2, room = Math.Max(room, whole); most > 1; most--)
            {
                FillModelMenu(m, most);
                if (m.GetPreferredSize(Size.Empty).Height <= room) return;
            }
        }

        void FillModelMenu(ContextMenuStrip m, int most)
        {
            m.SuspendLayout();
            m.Items.Clear();
            menuSign = MenuSign();
            if (catalog == null) m.Items.Add(Menus.Header("Looking for models...", th));
            else
            {
                string cur = ModelRef();
                List<string> shown = new List<string>();
                foreach (string p in MenuOrder)
                {
                    string provider = p;
                    if (catalog.Models.Exists(delegate(ModelEntry x) { return x.Provider == provider; }) || (ModelEntry.IsCloud(p) || p == "custom") && catalog.State(p).Configured) shown.Add(p);
                }
                foreach (string p in shown) AddProviderSection(m, p, ProviderTitle(p), cur, most);
                if (shown.Count == 0) m.Items.Add(Menus.Header("No models yet", th));
            }
            m.Items.Add(new ToolStripSeparator());
            EngineRelease upd = EngineUpdates.Available;
            if (upd != null) m.Items.Add(Menus.Item("Update llama.cpp to " + upd.Version + "...", false, delegate { host.UpdateEngine(); }));
            m.Items.Add(Menus.Item("Models for this PC...", false, delegate { host.ShowModelLibrary(); }));
            if (string.IsNullOrEmpty(settings.KeyOpenRouter)) m.Items.Add(Menus.Item("Connect OpenRouter...", false, delegate { ConnectRouter(); }));
            m.Items.Add(Menus.Item("API keys...", false, delegate { host.ShowSettings("Cloud models"); }));
            if (modelChip.Level.IsEmpty) AddThinking(m);
            m.ResumeLayout();
        }

        void AddProviderSection(ContextMenuStrip m, string provider, string title, string cur, int cap)
        {
            ProviderState ps = catalog.State(provider);
            List<ModelEntry> list = new List<ModelEntry>();
            foreach (ModelEntry e in catalog.Models) if (e.Provider == provider) list.Add(e);
            if (m.Items.Count > 0) m.Items.Add(new ToolStripSeparator());
            bool keyless = ModelEntry.IsCloud(provider) && list.Count == 0 && catalog.State(provider).Configured == false;
            string status = keyless ? "" : ps.Status;
            bool showStatus = status.Length > 0 && (list.Count == 0 || provider == "lmstudio");
            bool shortStatus = showStatus && status.Length <= 30 && status.IndexOf(" - ", StringComparison.Ordinal) < 0;
            m.Items.Add(Menus.Header(title, shortStatus ? status : "", th));
            if (showStatus && !shortStatus) m.Items.Add(Menus.Hint(status, th));
            if (provider == "lmstudio" && ps.Reachable)
            {
                ModelEntry loaded = catalog.Find("lmstudio:");
                ToolStripMenuItem auto = Menus.Item("Use the model loaded in LM Studio" + (loaded != null ? " (" + loaded.Display + ")" : ""), cur == "lmstudio:", delegate { Choose("lmstudio:"); });
                m.Items.Add(auto);
            }
            if (provider == "openrouter" && list.Exists(delegate(ModelEntry x) { return x.Free; }))
            {
                ModelEntry best = catalog.Find(ModelCatalog.FreeRef);
                m.Items.Add(Menus.Detail("Best free model", best != null ? "now " + NameOf(best) : "", cur == ModelCatalog.FreeRef, delegate { Choose(ModelCatalog.FreeRef); }));
            }
            List<ModelEntry> recent = provider == "openrouter" ? Recent(list) : new List<ModelEntry>();
            if (recent.Count > 0)
            {
                foreach (ModelEntry e in recent) AddModel(m, e, cur, null);
                list = list.FindAll(delegate(ModelEntry x) { return !recent.Contains(x); });
                cap = Math.Max(1, cap - recent.Count);
            }
            List<ModelEntry> shown = list;
            if (list.Count > cap + 1)
            {
                shown = list.GetRange(0, cap - 1);
                ModelEntry picked = list.Find(delegate (ModelEntry x) { return string.Equals(cur, x.Ref, StringComparison.OrdinalIgnoreCase); });
                shown.Add(picked != null && !shown.Contains(picked) ? picked : list[cap - 1]);
            }
            foreach (ModelEntry e in shown) AddModel(m, e, cur, null);
            if (shown.Count < list.Count)
            {
                List<ModelEntry> all = new List<ModelEntry>(recent);
                all.AddRange(list);
                m.Items.Add(Menus.Item("All " + all.Count + " models...", false, delegate { BeginInvoke(new Action(delegate { ShowAllModels(all, cur); })); }));
            }
            if (list.Count == 0 && recent.Count == 0)
            {
                if (ModelEntry.IsCloud(provider))
                    m.Items.Add(Menus.Item(ps.NeedsKey ? "Check the API key..." : ps.Configured ? "API key settings..." : "Add an API key...", false, delegate { host.ShowSettings("Cloud models"); }));
                else if (provider == "engine")
                    m.Items.Add(Menus.Item("Download a model...", false, delegate { host.ShowModelLibrary(); }));
            }
        }

        void AddModel(ContextMenuStrip m, ModelEntry e, string cur, string note)
        {
            ToolStripMenuItem mi = Menus.Detail(e.Display, note ?? ModelDetail(e), string.Equals(cur, e.Ref, StringComparison.OrdinalIgnoreCase), delegate { Choose(e.Ref); });
            if (!e.ToolUse) mi.ToolTipText = "This model was not trained for tool use, so it may handle tasks poorly.";
            m.Items.Add(mi);
        }

        List<ModelEntry> Recent(List<ModelEntry> list)
        {
            List<ModelEntry> l = new List<ModelEntry>();
            foreach (string r in settings.RecentRefs())
            {
                ModelEntry e = list.Find(delegate(ModelEntry x) { return string.Equals(x.Ref, r, StringComparison.OrdinalIgnoreCase); });
                if (e != null) l.Add(e);
            }
            return l;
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
            return e.Detail + (e.Provider == "lmstudio" && e.Loaded ? (e.Detail.Length > 0 ? ", " : "") + "loaded" : "");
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
            p.Closed += delegate { Menus.Drop(this, p); };
            p.LimitHeight(Math.Min(UI.S(520), Math.Max(UI.S(240), Math.Max(Menus.Room(modelChip, UI.S(4), false), Menus.Room(modelChip, UI.S(4), true)))));
            Menus.Open(p, modelChip, UI.S(4), chat.Items.Count == 0);
        }

        void Choose(string modelRef)
        {
            bool wasLocal = LocalModelPicked();
            chatModel = modelRef;
            settings.AiModel = modelRef;
            if (modelRef != ModelCatalog.FreeRef) settings.NoteRecent(modelRef);
            settings.Save();
            if (modelRef == ModelCatalog.FreeRef && (catalog == null || catalog.Find(modelRef) == null)) RefreshConnection(true);
            UpdateModelChip();
            SaveSoon();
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

        const string NoModelYet = "There\u2019s no model yet.";

        string PrepareModel(CancelToken ct, Action<string> progress, out ModelEntry model, out LlmBackend be)
        {
            model = null;
            be = null;
            ProviderKeys k = GetKeys();
            string r = MyModel;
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
                    return NoModelYet + " Connect OpenRouter for a free one, or download one that runs on this PC.";
                CatalogSnapshot found = snap;
                if (r == ModelCatalog.FreeRef) try { BeginInvoke(new Action(delegate { KeepFree(found); })); } catch { }
            }
            string provider = r.Substring(0, r.IndexOf(':') > 0 ? r.IndexOf(':') : r.Length);
            bool cloud = ModelEntry.IsCloud(provider);
            bool ready = cloud && snap != null && snap.Find(r) != null;
            if (ready)
            {
                if ((DateTime.UtcNow - snap.When).TotalMinutes > 20) try { BeginInvoke(new Action(delegate { RefreshConnection(true); })); } catch { }
            }
            else
            {
                progress("Connecting to " + ModelEntry.ProviderTitle(provider));
                snap = ModelCatalog.Refresh(k, cloud || provider == "custom", provider, snap ?? new CatalogSnapshot(), null, ct);
                CatalogSnapshot s2 = snap;
                try { BeginInvoke(new Action(delegate { catalog = s2; UpdateModelChip(); })); } catch { }
            }
            if (ct.IsCancelled) return "stopped";
            ProviderState ps = snap.State(provider);
            if (provider == "lmstudio")
            {
                if (!ps.Reachable)
                    return "LM Studio\u2019s server isn\u2019t running. Start it in LM Studio\u2019s Developer tab, or pick another model.";
                if (ps.NeedsKey) return "LM Studio asks for an API token. Turn that off in LM Studio\u2019s server settings, or pick another model.";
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
                    if (m == null) return "No model is loaded in LM Studio. Pick one from the model menu at the top and Mingent loads it.";
                }
                if (m == null) return "That model is no longer in LM Studio. Choose another one from the model menu.";
                if (!m.Loaded)
                {
                    progress("Loading " + m.Display + " in LM Studio");
                    string inst;
                    string err = ModelCatalog.LoadLmStudioModel(k, ps.BaseUrl, m.Path, settings.LmContext, settings.LmUnloadOthers, ct, out inst);
                    if (err != null) return "LM Studio could not load " + m.Display + ": " + err;
                    snap = ModelCatalog.Refresh(k, false, provider, snap, null, ct);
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
                if (!Engine.Instance.Installed) return "The engine this model runs with is missing. Open Models and press Use on the model, then Mingent gets it.";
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
                m.Vision = lm.ProjectorPath != null && !Engine.Instance.Blind;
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
                if (r == ModelCatalog.FreeRef) return "OpenRouter has no free model that can do this right now. Choose another one.";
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

        void ShowDropHint(bool on) { if (chat.DropHint != on) Soft.Fade(this, 140, delegate { DropHint(on); }); }

        void DropHint(bool on)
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

        bool attaching;

        public void AttachFiles(string[] paths)
        {
            if (paths == null) return;
            if (!attaching)
            {
                attaching = true;
                try { Swell(delegate { AttachFiles(paths); }); }
                finally { attaching = false; }
                return;
            }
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
                if (a.Video) CoverVideo(a);
            }
            if (asFiles > 0)
                Notice("A message can show the model up to " + Attachments.MaxPictures + " pictures, so " + (asFiles == 1 ? "one more was" : asFiles + " more were") + " attached as " + (asFiles == 1 ? "a file" : "files") + ". The agent can still open " + (asFiles == 1 ? "it." : "them."), 0);
            if (failed.Count > 0)
                Notice("Could not attach " + Names(failed) + (failed.Count == 1 && why != null ? ": " + why.TrimEnd('.') + "." : "."), 1);
            if (full.Count > 0)
                Notice("A message can carry up to " + Attachments.MaxFiles + " files besides its pictures, so " + Names(full) + (full.Count == 1 ? " was" : " were") + " not attached.", 1);
        }

        void CoverVideo(Attachment a)
        {
            VideoShots.Cover(a.Path, delegate(ImageData made)
            {
                OnUi(delegate
                {
                    a.Preview = made;
                    composer.Relook(a);
                    foreach (ChatItem it in chat.Items) if (it.Attachments != null && it.Attachments.Contains(a)) { chat.Changed(it); SaveSoon(); break; }
                });
            });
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
                return full == null ? null : File.Exists(full) ? full : Elsewhere(full);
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
            if (full == null || !(File.Exists(full) || Directory.Exists(full))) full = Elsewhere(full ?? u);
            OutFile card = CardOf(chat.Clicked, FileNameOf(u));
            string then = card == null ? null : Then(card, full);
            if (then != null) { OpenVersion(then, card.Name, full); return; }
            if (full == null) { chat.ShowTip("Mingent can\u2019t find " + FileNameOf(u) + ". It may have been moved or deleted."); return; }
            OpenPath(full, line);
        }

        OutFile CardOf(ChatItem it, string name)
        {
            for (int i = it == null ? -1 : chat.Items.IndexOf(it); i >= 0 && i < chat.Items.Count; i++)
            {
                ChatItem x = chat.Items[i];
                if (x.Kind == ChatKind.User && !x.MidRun) return null;
                if (x.Files != null) foreach (OutFile f in x.Files) if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
            }
            return null;
        }

        static string Then(OutFile f, string now)
        {
            string kept = f.Kept ?? (ToolKit.IsImagePath(f.Path) ? f.Shot : null);
            return kept != null && File.Exists(kept) && (now == null || !OutFiles.SameContent(kept, now)) ? kept : null;
        }

        void OpenVersion(string then, string name, string now)
        {
            if (Workspace.ModelShot.CanDraw(then)) ShowModel(then, name, now);
            else if (VideoShots.IsVideo(then)) ShowVideo(then, name, now);
            else if (ToolKit.IsImagePath(then)) ShowPicture(then, name, now);
            else if (SheetViewer.Shows(then) && (!SheetViewer.Book(then) || !OfficePages.Opens(then))) ShowSheet(then, name, now);
            else
            {
                string copy = OutFiles.Earlier(then, name, now, PictureDir);
                if (copy != null) OpenPath(copy, "");
                else if (now != null) OpenPath(now, "");
            }
        }

        static string FileNameOf(string path)
        {
            string p = (path ?? "").Trim().TrimEnd('\\', '/');
            int cut = p.LastIndexOfAny(new[] { '\\', '/' });
            string n = cut >= 0 ? p.Substring(cut + 1) : p;
            try { n = Uri.UnescapeDataString(n); } catch (Exception) { }
            return n;
        }

        string Elsewhere(string path)
        {
            string name = FileNameOf(path);
            if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                List<OutFile> l = chat.Items[i].Files;
                if (l != null) foreach (OutFile f in l) if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase) && File.Exists(f.Path)) return f.Path;
            }
            bool def;
            string work = WorkFolder(out def);
            string found = work.Length > 0 && !WorkFolders.Same(work, FilesRoot) ? OutFiles.FindIn(work, name) : null;
            if (found == null && ownFolder.Length > 0 && !WorkFolders.Same(ownFolder, work)) found = OutFiles.FindIn(ownFolder, name);
            return found;
        }

        void ShowInFolder(string full)
        {
            try { System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), Directory.Exists(full) ? "\"" + full + "\"" : "/select,\"" + full + "\""); }
            catch (Exception) { }
        }

        PictureShown Shown(string file, string name, string now, string was, string plain = null)
        {
            PictureShown p = new PictureShown { Path = file, Name = name, Was = was };
            p.Folder = delegate { ShowInFolder(now ?? file); };
            p.Save = delegate { SaveCopy(file, plain ?? Path.GetFileName(now ?? file)); };
            p.Other = delegate { if (!OpenInDefaultApp(file)) ShowInFolder(now ?? file); };
            return p;
        }

        void ShowPicture(string file, string title, string now = null)
        {
            string was = session.OriginalOf(now ?? file);
            PictureShown p = Shown(file, title, now, was != null && File.Exists(was) ? was : null);
            if (Workspace.ModelShot.Tints(file))
            {
                Size s = ChatPictures.Measure(file);
                Image tinted = s.IsEmpty ? null : ChatPictures.Get(file, s, th.Accent);
                if (tinted != null)
                {
                    Bitmap flat = new Bitmap(s.Width, s.Height);
                    using (Graphics g = Graphics.FromImage(flat)) { g.Clear(th.Back); g.DrawImage(tinted, 0, 0, s.Width, s.Height); }
                    p.Ready = flat;
                }
            }
            PictureViewer.Show(FindForm(), th, new List<PictureShown> { p }, 0);
        }

        void ShowPictures(ChatItem it, OutFile first)
        {
            List<PictureShown> l = new List<PictureShown>();
            int at = -1;
            foreach (OutFile f in it.Files ?? new List<OutFile> { first })
            {
                if (!ToolKit.IsImagePath(f.Path)) continue;
                string now = File.Exists(f.Path) ? f.Path : Elsewhere(f.Path), file = Then(f, now) ?? now ?? (f.Shot != null && File.Exists(f.Shot) ? f.Shot : null);
                if (file == null) continue;
                if (f == first) at = l.Count;
                l.Add(Shown(file, Titled(file, f.Name, now), now, f.Was, f.Name));
            }
            if (at < 0) chat.ShowTip("Mingent can\u2019t find " + first.Name + ". It may have been moved or deleted.");
            else PictureViewer.Show(FindForm(), th, l, at);
        }

        static string PictureTitle(string url, string file)
        {
            string n = FileNameOf(url);
            return n.Length > 0 ? n : Path.GetFileName(file);
        }

        void OnFileClicked(ChatItem it, OutFile f, int act)
        {
            bool def;
            if (act == ChatView.FileWas) return;
            if (act == ChatView.FileAll) { ShowInFolder(WorkFolder(out def)); return; }
            string full = File.Exists(f.Path) ? f.Path : Elsewhere(f.Path);
            if (act == ChatView.FileOpen && ToolKit.IsImagePath(f.Path)) { ShowPictures(it, f); return; }
            string then = act == ChatView.FileFolder ? null : Then(f, full), shown = then ?? full;
            Action save = delegate
            {
                List<string> froms = new List<string> { shown }, names = new List<string> { f.Name };
                if (f.Also != null)
                    foreach (OutFile x in f.Also)
                    {
                        string now = File.Exists(x.Path) ? x.Path : Elsewhere(x.Path), from = Then(x, now) ?? now;
                        if (from != null) { froms.Add(from); names.Add(x.Name); }
                    }
                SaveCopy(froms, names);
            };
            if (act == ChatView.FileSave) { save(); return; }
            if (shown == null) { chat.ShowTip("Mingent can\u2019t find " + f.Name + ". It may have been moved or deleted."); return; }
            if (act == ChatView.FileFolder) ShowInFolder(full);
            else if (f.Video && f.Shot != null) chat.PlayHere(it, f, shown, delegate { if (!OpenInDefaultApp(shown)) ShowInFolder(shown); });
            else if (f.Model && Workspace.ModelShot.CanDraw(shown)) ShowModel(shown, f.Name, full, save);
            else if (then != null) OpenVersion(then, f.Name, full);
            else OpenPath(full, "");
        }

        static string Titled(string file, string name, string now) { return now == null || string.Equals(file, now, StringComparison.OrdinalIgnoreCase) ? name : name + " (earlier version)"; }

        void ShowModel(string full, string name, string now, Action save = null)
        {
            ModelViewer.Show(FindForm(), th, full, Titled(full, name, now), delegate { ShowInFolder(now ?? full); }, save ?? delegate { SaveCopy(full, name); }, delegate { if (!OpenInDefaultApp(full)) ShowInFolder(now ?? full); });
        }

        void ShowSheet(string full, string name, string now, Action save = null)
        {
            SheetViewer.Show(FindForm(), th, full, Titled(full, name, now), delegate { ShowInFolder(now ?? full); }, save ?? delegate { SaveCopy(full, name); }, delegate { if (!SheetViewer.Book(full)) host.OpenLink(full); else if (!OpenInDefaultApp(full)) ShowInFolder(now ?? full); });
        }

        void ShowVideo(string full, string name, string now)
        {
            chat.StopVideo();
            VideoViewer.Show(FindForm(), th, full, Titled(full, name, now), delegate { ShowInFolder(now ?? full); }, delegate { SaveCopy(full, name); }, delegate { if (!OpenInDefaultApp(full)) ShowInFolder(now ?? full); });
        }

        void SaveCopy(string from, string name) { SaveCopy(new List<string> { from }, new List<string> { name }); }

        void SaveCopy(List<string> froms, List<string> names)
        {
            if (froms[0] == null) { chat.ShowTip("Mingent can\u2019t find " + names[0] + ". It may have been moved or deleted."); return; }
            using (SaveFileDialog d = new SaveFileDialog())
            {
                StringBuilder kinds = new StringBuilder();
                foreach (string n in names)
                {
                    string ext = Path.GetExtension(n) ?? "";
                    if (ext.Length > 1) kinds.Append(ext.Substring(1).ToUpperInvariant()).Append(" files|*").Append(ext).Append('|');
                }
                d.FileName = names.Count > 1 ? Path.GetFileNameWithoutExtension(names[0]) : names[0];
                d.DefaultExt = (Path.GetExtension(names[0]) ?? "").TrimStart('.');
                d.Filter = kinds + "All files|*.*";
                string down = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                if (Directory.Exists(down)) d.InitialDirectory = down;
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    int at = names.FindIndex(delegate(string n) { return string.Equals(Path.GetExtension(n), Path.GetExtension(d.FileName), StringComparison.OrdinalIgnoreCase); });
                    string from = froms[Math.Max(0, at)];
                    if (!string.Equals(Path.GetFullPath(d.FileName), Path.GetFullPath(from), StringComparison.OrdinalIgnoreCase)) File.Copy(from, d.FileName, true);
                }
                catch (Exception ex) { Alert.Show(FindForm(), th, "Mingent could not save the copy: " + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        string tempPictures;

        string PictureDir
        {
            get
            {
                string root = Path.Combine(ChatDir, "pictures");
                if (chatFile != null) return Path.Combine(root, Path.GetFileNameWithoutExtension(chatFile));
                if (tempPictures == null) tempPictures = Path.Combine(root, "temp-" + Guid.NewGuid().ToString("N").Substring(0, 12));
                return tempPictures;
            }
        }

        static void DropFolder(string dir)
        {
            try
            {
                if (dir == null || !Directory.Exists(dir)) return;
                foreach (string sub in Directory.GetDirectories(dir)) foreach (string f in Directory.GetFiles(sub, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(dir, true);
            }
            catch (Exception) { }
        }

        string PicturesOf(string file) { return Path.Combine(Path.Combine(ChatDir, "pictures"), Path.GetFileNameWithoutExtension(file)); }

        void TakePictures(string from)
        {
            string to = PictureDir;
            tempPictures = null;
            ChatPictures.Forget(from);
            try { if (Directory.Exists(from) && !Directory.Exists(to)) Directory.Move(from, to); } catch (Exception) { return; }
            foreach (ChatItem it in chat.Items)
            {
                if (it.Shots != null) foreach (string u in new List<string>(it.Shots.Keys)) it.Shots[u] = Path.Combine(to, Path.GetFileName(it.Shots[u]));
                if (it.Files != null) foreach (OutFile f in it.Files)
                {
                    if (f.Shot != null) f.Shot = Path.Combine(to, Path.GetFileName(f.Shot));
                    if (f.Kept != null) f.Kept = Path.Combine(to, Path.GetFileName(f.Kept));
                    if (f.Also != null) foreach (OutFile x in f.Also) if (x.Kept != null) x.Kept = Path.Combine(to, Path.GetFileName(x.Kept));
                }
                if (it.Shots != null || it.Files != null) chat.Changed(it);
            }
        }

        void CopyPictures(string from, string to)
        {
            string a = PicturesOf(from), b = PicturesOf(to);
            try
            {
                if (!Directory.Exists(a)) return;
                Directory.CreateDirectory(b);
                foreach (string f in Directory.GetFiles(a)) File.Copy(f, Path.Combine(b, Path.GetFileName(f)), true);
            }
            catch (Exception) { }
        }

        void MovePictures(string from, string to)
        {
            string a = PicturesOf(from), b = PicturesOf(to);
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return;
            try { if (Directory.Exists(a) && !Directory.Exists(b)) Directory.Move(a, b); } catch (Exception) { }
        }

        string PictureOf(ChatItem it, string url)
        {
            string kept;
            if (it.Shots != null && it.Shots.TryGetValue(url, out kept) && File.Exists(kept)) return kept;
            string full = ChatPicture(url);
            return full != null && ToolKit.IsImagePath(full) ? full : null;
        }

        void KeepPictures(ChatItem it)
        {
            if (it == null || it.Kind != ChatKind.Assistant || Program.Erased) return;
            string dir = PictureDir;
            foreach (string url in OutFiles.PictureUrls(it.Text))
            {
                if (it.Shots != null && it.Shots.ContainsKey(url)) continue;
                string full = ChatPicture(url);
                if (full == null) continue;
                if (OutFiles.IsModel(full))
                {
                    string u = url;
                    ChatItem item = it;
                    OutFiles.DrawModel(full, dir, delegate(string made) { if (made != null) OnUi(delegate { KeepShot(item, u, made); chat.Changed(item); SaveSoon(); }); });
                    continue;
                }
                string kept = ToolKit.IsImagePath(full) ? OutFiles.KeepPicture(full, dir) : null;
                if (kept != null) KeepShot(it, url, kept);
            }
        }

        static void KeepShot(ChatItem it, string url, string file)
        {
            if (it.Shots == null) it.Shots = new Dictionary<string, string>();
            it.Shots[url] = file;
        }

        readonly List<Action> early = new List<Action>();

        void OnUi(Action a)
        {
            lock (early) if (!IsHandleCreated && !IsDisposed && !Disposing) { early.Add(a); return; }
            try { if (!IsDisposed) BeginInvoke(a); } catch (Exception) { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Action[] kept;
            lock (early) { kept = early.ToArray(); early.Clear(); }
            foreach (Action a in kept) BeginInvoke(a);
        }

        void SaveSoon() { if (!running) SaveChat(); }

        string LastText()
        {
            for (int i = chat.Items.Count - 1; i >= 0 && chat.Items[i].Kind != ChatKind.User; i--) if (chat.Items[i].Kind == ChatKind.Assistant && !chat.Items[i].Hidden) return chat.Items[i].Text;
            return "";
        }

        void AddFiles(ChatItem foot, List<string> changed, RunChangeLog log)
        {
            List<string> linked = new List<string>(), shown = new List<string>(), created = log != null ? log.CreatedFiles() : new List<string>(), films = new List<string>();
            List<KeyValuePair<ChatItem, string>> placed = new List<KeyValuePair<ChatItem, string>>();
            bool own;
            string work = WorkFolder(out own);
            List<string> fresh = runLog != null ? OutFiles.Fresh(work, runLog.Began, changed) : new List<string>();
            created.AddRange(fresh);
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                ChatItem it = chat.Items[i];
                if (it.Kind == ChatKind.User && !it.MidRun) break;
                if (it.Kind != ChatKind.Assistant) continue;
                KeepPictures(it);
                if (it.Hidden || it.Draft) continue;
                List<string> here = new List<string>();
                foreach (string u in OutFiles.PictureUrls(it.Text))
                {
                    string f = ChatPicture(u);
                    if (f == null) continue;
                    if (VideoShots.IsVideo(f)) { here.Add(f); films.Add(f); }
                    else if (OutFiles.IsModel(f)) { here.Add(f); placed.Add(new KeyValuePair<ChatItem, string>(it, u)); }
                    else { shown.Add(f); if (OutFiles.Look(f)) placed.Add(new KeyValuePair<ChatItem, string>(it, u)); }
                }
                List<string> links = OutFiles.LinkUrls(it.Text).ConvertAll<string>(ChatPicture).FindAll(delegate(string f) { return VideoShots.IsVideo(f); });
                if (links.Count <= 3) films.AddRange(links);
                foreach (string u in OutFiles.LinkUrls(it.Text)) { string f = ChatPicture(u); if (f != null) here.Add(f); }
                foreach (string f in OutFiles.Named(it.Text, created)) if (!here.Contains(f) && (log == null || !log.WasUsed(f))) here.Add(f);
                linked.InsertRange(0, here);
            }
            if (log != null)
            {
                Predicate<string> raw = delegate(string f) { return log.WasUsed(f) && (log.IsPart(f) || fresh.Exists(delegate(string x) { return string.Equals(x, f, StringComparison.OrdinalIgnoreCase); })); };
                if (linked.Exists(delegate(string f) { return !raw(f); })) { linked.RemoveAll(raw); films.RemoveAll(raw); }
            }
            changed = new List<string>(changed);
            List<string> made = fresh.FindAll(delegate(string f) { return linked.Exists(delegate(string x) { return string.Equals(x, f, StringComparison.OrdinalIgnoreCase); }); });
            if (made.Count == 0 && own) made = fresh.FindAll(OutFiles.Result);
            if (made.Count > 3) made.Clear();
            made.AddRange(films);
            foreach (string f in made) if (!changed.Exists(delegate(string x) { return string.Equals(x, f, StringComparison.OrdinalIgnoreCase); })) changed.Add(f);
            List<string> touchedHere = new List<string>(changed);
            touchedHere.AddRange(created);
            HashSet<string> parts = OutFiles.Parts(changed, log);
            foreach (string f in changed)
            {
                string from = ToolKit.IsImagePath(f) ? session.OriginalOf(f) : null;
                if (from != null && !linked.Exists(delegate(string x) { return string.Equals(x, f, StringComparison.OrdinalIgnoreCase); }) && linked.Exists(delegate(string x) { return string.Equals(session.OriginalOf(x), from, StringComparison.OrdinalIgnoreCase); })) parts.Add(f);
            }
            List<OutFile> files = OutFiles.Pick(changed, created, linked, shown, parts);
            if (files.Count == 0) return;
            if (files.Count > OutFiles.Max)
            {
                foot.MoreFiles = files.Count - OutFiles.Max;
                files.RemoveRange(OutFiles.Max, foot.MoreFiles);
            }
            foreach (OutFile f in files) { OutFiles.Describe(f, touchedHere); if (ToolKit.IsImagePath(f.Path)) { f.Was = session.OriginalOf(f.Path); if (f.Was != null && !File.Exists(f.Was)) f.Was = null; } }
            foot.Files = files;
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                ChatItem it = chat.Items[i];
                if (it.Kind == ChatKind.User && !it.MidRun) break;
                if (it.Kind != ChatKind.Assistant || it.Hidden || it.Draft) continue;
                string bare = OutFiles.Bare(it.Text, delegate(string u, bool put) { string f = ChatPicture(u); return f != null && !(put && ToolKit.IsImagePath(f)) && files.Exists(delegate(OutFile x) { return string.Equals(x.Path, f, StringComparison.OrdinalIgnoreCase) || x.Also != null && x.Also.Exists(delegate(OutFile y) { return string.Equals(y.Path, f, StringComparison.OrdinalIgnoreCase); }); }); }, delegate(string u, string above) { string at = ChatPicture(u); OutFile x = at == null ? null : files.Find(delegate(OutFile o) { return OutFiles.Shows(at, o.Path); }); if (x != null && x.After == null) x.After = above; });
                if (bare == it.Text) continue;
                it.Text = bare;
                chat.Changed(it);
            }
            foreach (KeyValuePair<ChatItem, string> p in placed)
            {
                string f = ChatPicture(p.Value);
                if (f == null || !files.Exists(delegate(OutFile x) { return x.Model && OutFiles.Shows(f, x.Path); })) continue;
                OutFile shown3 = files.Find(delegate(OutFile x) { return x.Model && OutFiles.Shows(f, x.Path); });
                if (shown3.After == null) shown3.After = OutFiles.Above(p.Key.Text, p.Value);
                string less = OutFiles.Without(p.Key.Text, p.Value);
                if (less.Trim().Length == 0 || less == p.Key.Text) continue;
                p.Key.Text = less;
                chat.Changed(p.Key);
            }
            DrawShots(foot);
        }

        void ShowResult(ChatItem foot) { chat.AddResult(foot); }

        void DrawShots(ChatItem foot)
        {
            string dir = PictureDir;
            int drawn = 0;
            foreach (OutFile f in foot.Files)
            {
                List<OutFile> keep = new List<OutFile> { f };
                if (f.Also != null) keep.AddRange(f.Also);
                foreach (OutFile k in keep)
                {
                    OutFile one = k;
                    if (k.Kept == null && OutFiles.Keeps(k.Path)) OutFiles.KeepVersion(k.Path, dir, delegate(string made) { if (made != null) OnUi(delegate { one.Kept = made; SaveSoon(); }); });
                }
                if (f.Shot != null) { drawn++; continue; }
                if (f.Busy || !File.Exists(f.Path)) continue;
                if (ToolKit.IsImagePath(f.Path)) { if (drawn++ < OutFiles.Max) f.Shot = OutFiles.KeepPicture(f.Path, dir); continue; }
                if (f.Video && drawn < OutFiles.Max)
                {
                    drawn++;
                    f.Busy = true;
                    OutFile film = f;
                    VideoShots.Make(f.Path, dir, delegate(string made, double seconds)
                    {
                        OnUi(delegate
                        {
                            film.Busy = false;
                            film.Shot = made;
                            film.Seconds = seconds;
                            chat.Changed(foot);
                            SaveSoon();
                        });
                    });
                    continue;
                }
                if (drawn < OutFiles.Max && f.Path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    drawn++;
                    f.Busy = true;
                    OutFile sheet = f;
                    OutFiles.DrawPdf(f.Path, dir, delegate(string made)
                    {
                        OnUi(delegate
                        {
                            sheet.Busy = false;
                            sheet.Shot = made;
                            chat.Changed(foot);
                            SaveSoon();
                        });
                    });
                    continue;
                }
                if (drawn < OutFiles.Max && SheetViewer.Shows(f.Path))
                {
                    drawn++;
                    f.Busy = true;
                    OutFile table = f;
                    SheetShots.Draw(f.Path, dir, delegate(string made)
                    {
                        OnUi(delegate
                        {
                            table.Busy = false;
                            table.Shot = made;
                            chat.Changed(foot);
                            SaveSoon();
                        });
                    });
                    continue;
                }
                byte[] pages = OfficePages.Shows(f.Path) ? OfficePages.Had(f.Path) : null;
                if (pages != null && drawn < OutFiles.Max)
                {
                    drawn++;
                    f.Busy = true;
                    OutFile sheet = f;
                    string at = OfficePages.File2(pages, f.Path);
                    OutFiles.DrawPdf(at, dir, delegate(string made)
                    {
                        try { Directory.Delete(Path.GetDirectoryName(at), true); } catch (Exception) { }
                        OnUi(delegate
                        {
                            sheet.Busy = false;
                            sheet.Shot = made;
                            chat.Changed(foot);
                            SaveSoon();
                        });
                    });
                    continue;
                }
                byte[] look = session.LookOf(f.Path);
                if (look != null && drawn < OutFiles.Max) { drawn++; f.Shot = OutFiles.KeepBytes(look, dir); continue; }
                if (!f.Model) continue;
                drawn++;
                f.Busy = true;
                OutFile file = f;
                OutFiles.DrawModel(f.Path, dir, delegate(string made)
                {
                    OnUi(delegate
                    {
                        file.Busy = false;
                        file.Shot = made;
                        chat.Changed(foot);
                        SaveSoon();
                    });
                });
            }
        }

        void OpenPath(string full, string line)
        {
            try
            {
                if (Directory.Exists(full)) { ShowInFolder(full); return; }
                if (BrowserPane.IsPage(full) && line.Length == 0 && BrowserPane.OpenPage(full)) return;
                if (Workspace.ModelShot.CanDraw(full)) { ShowModel(full, Path.GetFileName(full), full); return; }
                if (VideoShots.IsVideo(full)) { ShowVideo(full, Path.GetFileName(full), full); return; }
                if (Array.IndexOf(PictureExts, (Path.GetExtension(full) ?? "").ToLowerInvariant()) >= 0)
                {
                    ShowPicture(full, Path.GetFileName(full), full);
                    return;
                }
                if (line.Length == 0 && SheetViewer.Shows(full) && (!SheetViewer.Book(full) || !OfficePages.Opens(full))) { ShowSheet(full, Path.GetFileName(full), full); return; }
                if (OfficePages.Shows(full) && !OfficePages.Opens(full) && ShowPages(full)) return;
                if (DocExport.CanWrite(full) || (!Attachments.NotText(full) && !Binary(full))) { host.OpenLink(full + line); return; }
                if (OpenInDefaultApp(full)) return;
                System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), "/select,\"" + full + "\"");
            }
            catch (Exception) { }
        }

        bool ShowPages(string full)
        {
            BrowserPane pane = host == null ? null : host.Browser as BrowserPane;
            if (pane == null) return false;
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                string trouble;
                byte[] pdf = OfficePages.Pdf(pane, new CancelToken(), full, out trouble);
                if (pdf == null) return;
                string at = OfficePages.File2(pdf, full);
                OnUi(delegate { BrowserPane.OpenPage(at); });
            });
            t.IsBackground = true;
            t.Start();
            return true;
        }

        static bool OpenInDefaultApp(string path)
        {
            if (!Attachments.Plays(path) && !ToolKit.IsImagePath(path)) return false;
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
            if (a.Picture && !a.Video)
            {
                if (a.Path != null && File.Exists(a.Path)) { ShowPicture(a.Path, a.Name, a.Path); return; }
                ImageData data = a.Image ?? a.Shown;
                if (data == null) return;
                PictureShown p = new PictureShown { Name = string.IsNullOrEmpty(a.Name) ? "Picture" : a.Name };
                try { using (MemoryStream ms = new MemoryStream(Convert.FromBase64String(data.Base64))) using (Image raw = Image.FromStream(ms)) p.Ready = new Bitmap(raw); }
                catch (Exception) { return; }
                PictureViewer.Show(FindForm(), th, new List<PictureShown> { p }, 0);
                return;
            }
            if (a.Path == null) return;
            if (!(a.Folder ? Directory.Exists(a.Path) : File.Exists(a.Path)))
            {
                chat.ShowTip(a.Name + " is no longer at " + a.Path + ".");
                return;
            }
            try
            {
                if (a.Folder) System.Diagnostics.Process.Start(Native.WindowsExe("explorer.exe"), "\"" + a.Path + "\"");
                else if (DocExport.CanWrite(a.Path) || Attachments.Opens(a)) host.OpenLink(a.Path);
                else if (a.Video) ShowVideo(a.Path, a.Name, a.Path);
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
                if (!dictation.Settled)
                {
                    talkNow = true;
                    composer.SendRing = 1;
                    dictation.Push();
                    return;
                }
                dictation.Take();
                dictShown = null;
                dictBefore = composer.Text;
                dictAfter = "";
            }
            else if (dictation != null)
            {
                dictSend = true;
                composer.Sending = true;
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
            string text = composer.Text.Trim(), written = text;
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
            if (reuse == null) Transit(delegate { StartNow(text, atts, ctxText, label, reuse); }, true);
            else StartNow(text, atts, ctxText, label, reuse);
        }

        void StartNow(string text, List<Attachment> atts, string ctxText, string label, ChatItem reuse)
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
                    Notice("The folder " + ShortPath(gone) + " can\u2019t be found, so this chat works in its own folder again.", 1);
                }
            }
            ChatItem user = reuse ?? new ChatItem();
            asked = DateTime.UtcNow.Ticks;
            curTurn = ++turnCounter;
            if (chatModel == null && MyModel.Length > 0) chatModel = MyModel;
            if (chatEffort == null) chatEffort = settings.AiEffort ?? "";
            user.Turn = curTurn;
            user.Kind = ChatKind.User;
            user.Text = text;
            user.MidRun = false;
            user.Queued = false;
            user.ContextLabel = label;
            user.Attachments = atts != null && atts.Count > 0 ? atts : null;
            if (reuse == null) chat.Add(user); else chat.Changed(user);
            chat.Lang = todo.Lang = SpeechModels.Chat = Lang;
            chat.ScrollToEnd();
            StringBuilder sb = new StringBuilder();
            bool wsDefault;
            string wsNow = WorkFolder(out wsDefault);
            sb.Append(SystemPrompt.EnvLine(host.Editor.Tabs(false), session, wsNow, wsDefault, level, SoundState(), text)).Append("\n\n");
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
            settings.NoteRecent(MyModel);
            if (Voiced) ReadAloud.Prepare();
            DismissStale();
            cutOff = false;
            if (offer != null) { chat.Items.Remove(offer); chat.Changed(offer); offer = null; }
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
            curActivity.Rest = -1;
            curActivity.JoyTill = 0;
            curActivity.Phase = "Reading your message";
            curActivity.Note = null;
            curActivity.LastDoing = curActivity.After = null;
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
            replyFirst = newLine = false;
            session.InboxRead = delegate (List<int> ids) { ui.Post(delegate { OnInboxRead(ids); }); };
            session.SideSaid = delegate (int id, string more, bool done) { ui.Post(delegate { OnSideSaid(id, more, done); }); };
            bool localModel = LocalModelPicked();
            if (naming != null) naming.Cancel();
            naming = null;
            string toName = !temp && !titleSet && !named ? FirstSaid() : null, namePath = chatFile;
            if (toName != null) naming = new CancelToken();
            CancelToken nameStop = naming;
            ModelEntry now = SelectedEntry();
            if (toName != null && !localModel && (now == null || !now.Free)) NameChat(namePath, toName, false, nameStop);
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
                    string heard = localModel ? Engine.Instance.News() : null;
                    if (heard != null) ui.Notice(heard, 1);
                    AgentConfig cfg = new AgentConfig();
                    cfg.Backend = be;
                    cfg.Model = m;
                    cfg.ContextTokens = m.Context > 0 ? m.Context : (m.Cloud ? 200000 : 32768);
                    cfg.MaxOutput = m.Cloud ? (m.MaxOutput > 0 ? Math.Min(m.MaxOutput, 64000) : 32000) : Math.Max(2048, Math.Min(16384, cfg.ContextTokens / 3));
                    cfg.Vision = m.Vision;
                    cfg.Workspace = ws;
                    WorkFolders.Root = FilesRoot;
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
                    cfg.AppsAllowed = appsOk;
                    cfg.OtherApps = appsOk && settings.AiOtherApps;
                    cfg.RestrictedApps = appsOk && settings.AiRestrictedApps;
                    AppControl.Unlocked = cfg.RestrictedApps;
                    if (!cfg.OtherApps) AppTool.ForgetGrants(sess);
                    if (browserOk) { browser.CaptchaMode = cfg.TryCaptchas; browser.AgentCanSee = cfg.Vision; }
                    cfg.CustomInstructions = settings.AiInstructions;
                    cfg.GuidePath = guide;
                    cfg.Skills = Skills.ForPrompt(skills, skillFolder, SystemPrompt.Small(cfg));
                    cfg.SkillsFolder = skillFolder;
                    cfg.MemoryOff = memoryOn ? null : temp ? "this is a temporary chat" : "it is switched off in Settings > Memory";
                    cfg.RunId = run;
                    cfg.ChatPath = namePath;
                    if (browserOk) browser.SnapshotChars = Math.Max(6000, Math.Min(24000, (int)(cfg.ContextTokens * 0.15 * 3.3)));
                    bool helpersOk = settings.AiHelpers && !m.Free;
                    List<AgentTool> tools = AgentToolbox.Create(settings.AiWeb, browserOk, cfg.Vision, cfg.ContextTokens, memoryOn, appsOk, helpersOk, Helpers.Parallel(cfg));
                    AgentToolbox.UseSandbox(tools, cfg.Sandbox);
                    if (cfg.OtherApps) AgentToolbox.UseOtherApps(tools);
                    tools = AgentToolbox.Fit(tools, cfg.ContextTokens, out cfg.LeftOut);
                    if (cfg.TryCaptchas) foreach (AgentTool at in tools) { OldName on = at as OldName; if (on != null) on.ForCaptchas(); }
                    foreach (AgentTool at in tools) { BrowserConsoleTool bc = at as BrowserConsoleTool; if (bc != null) bc.Free = cfg.ConsoleFree; }
                    bool helperTools = false;
                    foreach (AgentTool at in tools) if (at.Name == "delegate") helperTools = true;
                    sess.AutoReview = helperTools && settings.AiAutoReview && !cfg.Model.Free;
                    bool appTools = false;
                    foreach (AgentTool at in tools) if (at.Name == "app") appTools = true;
                    bool browserTools = false;
                    foreach (AgentTool at in tools) if (at.Name == "browser") browserTools = true;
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
                        ui.Notice(m.Display + " can\u2019t see pictures, so " + (msg.Images.Count == 1 ? "the picture" : "the pictures") + " in your message did not reach it. Pick a model that can (marked with an eye in the model list), or describe what it shows.", 1);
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
                    if (toName != null && localModel && e2 == null && ae2 == null && !ct.IsCancelled) NameChat(namePath, toName, true, nameStop);
                }
            });
            t.IsBackground = true;
            t.Name = "Mingent agent";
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
            if (!handsFree) ReadAloud.Stop();
            SetPhase("Stopping");
            ChatItem pending = chat.PendingPermission();
            if (pending != null) chat.Resolve(pending, PermissionDecision.Deny);
            ChatItem pq = chat.PendingQuestion();
            if (pq != null) chat.AnswerQuestion(pq, UserAnswer.None());
        }

        static List<TodoItem> Open(List<TodoItem> all)
        {
            return all.Exists(delegate(TodoItem t) { return t.Status != "completed"; }) ? new List<TodoItem>(all) : new List<TodoItem>();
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
            foreach (ChatItem b in beside.Values)
            {
                b.Text = b.Text.Trim();
                b.Streaming = false;
                if (b.Text.Length == 0) chat.Items.Remove(b);
                chat.Changed(b);
            }
            beside.Clear();
            FinishStreaming();
            KeepAnAnswer();
            Promote(true);
            AnswerLast();
            if (error == null) SpeakAnswer();
            if (handsFree)
            {
                if (error != null && error != "stopped") TalkSay(Phrases.Get(Lang, Phrases.Failed));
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
            bool stopped = cancel != null && cancel.IsCancelled, told = curActivity != null, halted = stopped || ae != null || error != null && error != "stopped";
            double took = 0;
            if (told)
            {
                curActivity.Running = false;
                curActivity.Seconds += Math.Max(0, (DateTime.UtcNow - curActivity.Started).TotalSeconds);
                took = curActivity.Seconds;
                curActivity.Stopped = halted;
                chat.Changed(curActivity);
            }
            foreach (ChatItem a in chat.Items.ToArray()) if (a.Kind == ChatKind.Activity && a.Running) StopActivity(a, halted);
            CheckInbox();
            DetachQueue();
            if (ae != null) error = Friendly(ae.Result, ModelRef().StartsWith("lmstudio:", StringComparison.Ordinal));
            bool failed = error != null && error != "stopped";
            EndedAs = stopped ? Mood.Smug : failed ? Mood.Sorry : took >= Moods.Long ? Mood.Cool : Mood.Happy;
            settings.CatNotes = DateTime.Now.Ticks + "|" + (stopped ? 0 : (int)took) + "|" + (failed ? 1 : 0) + "|" + CatNote(3);
            if (failed)
            {
                ChatItem err = new ChatItem();
                err.Kind = ChatKind.Error;
                err.Text = error;
                bool partial = session.History.Contains(msg) && session.History.Count > 0 && session.History[session.History.Count - 1] != msg;
                ChatItem self = err;
                string why = error;
                Action again = delegate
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
                bool libraryFix = error.IndexOf("model library", StringComparison.OrdinalIgnoreCase) >= 0;
                bool settingsFix = error.IndexOf("Settings", StringComparison.Ordinal) >= 0 || error.IndexOf("API key", StringComparison.OrdinalIgnoreCase) >= 0;
                bool modelFix = error.IndexOf("model menu", StringComparison.OrdinalIgnoreCase) >= 0 || error.IndexOf("Choose", StringComparison.Ordinal) >= 0;
                bool freshFix = error.IndexOf("start a new chat", StringComparison.OrdinalIgnoreCase) >= 0;
                bool empty = ae != null && ae.Result != null && ae.Result.NoCredit && ModelRef().StartsWith("openrouter:", StringComparison.Ordinal) && ModelRef() != ModelCatalog.FreeRef;
                bool spent = ae != null && ae.Result != null && UsedUp(ae.Result);
                err.Plain = empty || spent || error.StartsWith(NoModelYet, StringComparison.Ordinal);
                if (err.Plain && !empty && !spent) { err.ActionLabel = "Connect OpenRouter"; err.Action = delegate { if (!running) ConnectRouter(self, again); }; }
                else if (empty) { err.ActionLabel = "Go on with a free model"; err.Action = delegate { if (running) return; Choose(ModelCatalog.FreeRef); again(); }; }
                else if (libraryFix) { err.ActionLabel = error.IndexOf("Update the engine", StringComparison.Ordinal) >= 0 ? "Update the engine" : "Open the model library"; err.Action = delegate { if (error.IndexOf("Update the engine", StringComparison.Ordinal) >= 0) host.UpdateEngine(); else host.ShowModelLibrary(); }; }
                else if (freshFix) { err.ActionLabel = "New chat"; err.Action = delegate { if (!running) NewChat(); }; }
                else if (settingsFix)
                {
                    System.Text.RegularExpressions.Match at = System.Text.RegularExpressions.Regex.Match(error, @"Settings > (General|Models|Voice|Agent|Memory|Safety|Privacy)\b");
                    string page = error.IndexOf("API key", StringComparison.OrdinalIgnoreCase) >= 0 ? "Cloud models" : at.Success ? at.Groups[1].Value : null;
                    err.ActionLabel = "Open settings";
                    err.Action = delegate { host.ShowSettings(page); };
                }
                else if (modelFix) { err.ActionLabel = "Choose a model"; err.Action = delegate { ShowModelMenu(); }; }
                else
                {
                    err.ActionLabel = partial ? "Continue" : "Try again";
                    err.Action = again;
                }
                if (empty || spent || modelFix || settingsFix && !freshFix) { err.SecondLabel = partial ? "Continue" : "Try again"; err.Second = again; }
                chat.Add(err);
            }
            else if (stopped && !told) Notice("Stopped.", 0);
            if (!failed && !stopped) OutFiles.Tidy(runLog, LastText());
            if (runLog != null) runLog.Seal();
            List<string> touched = host.RunFiles(run, runLog);
            int changes = touched.Count + (runLog == null ? 0 : runLog.MovedFiles().Count);
            if (changes == 0)
            {
                ChatItem only = new ChatItem();
                only.Kind = ChatKind.Footer;
                AddFiles(only, touched, null);
                if (only.Files != null) ShowResult(only);
            }
            if (changes > 0)
            {
                ChatItem foot = new ChatItem();
                foot.Kind = ChatKind.Footer;
                foot.Text = Phrases.Changed(Lang, changes);
                    foot.UndoKey = KeepUndo(run, runLog);
                MakeUndoable(foot, run, runLog);
                AddFiles(foot, touched, runLog);
                ShowResult(foot);
            }
            if (!failed && !stopped && queued.Count == 0 && composer.Plan && !planAsked) OfferPlan();
            planLater = !failed && !stopped && queued.Count > 0 && composer.Plan && !planAsked;
            SaveChat();
            if (session.Todos.Count > 0) todo.SetItems(Open(session.Todos));
            PerformLayout();
            Form f = FindForm();
            if (f != null && Form.ActiveForm != f) FlashTaskbar(f);
            string first = failed || stopped || temporary || titleSet || named || naming == null || LocalModelPicked() ? null : FirstSaid();
            if (first != null)
            {
                naming.Cancel();
                naming = new CancelToken();
                NameChat(chatFile, first, false, naming);
            }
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
                "\nContinue the task from where it stopped. Steps that already succeeded are done; don\u2019t repeat them.");
            cont.Hidden = true;
            Begin(cont);
        }

        static readonly System.Text.RegularExpressions.Regex Unlock = new System.Text.RegularExpressions.Regex(@"add (\d+) credits? to unlock (\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        static bool UsedUp(LlmResult r) { return r.Status == 429 && (r.Error ?? "").IndexOf("free-models-per-day", StringComparison.OrdinalIgnoreCase) >= 0; }

        static string FreeUsedUp(LlmResult r)
        {
            DateTime again = r.Again > DateTime.UtcNow ? r.Again.ToLocalTime() : DateTime.UtcNow.Date.AddDays(1).ToLocalTime();
            System.Text.RegularExpressions.Match more = Unlock.Match(r.Error ?? "");
            return "Today\u2019s free requests on OpenRouter are used up. They start again " + (again.Date == DateTime.Today ? "at " : "tomorrow at ") + again.ToString("HH:mm") + "."
                + (more.Success ? " Once you\u2019ve bought $" + more.Groups[1].Value + " of credit there, it\u2019s " + long.Parse(more.Groups[2].Value, CultureInfo.InvariantCulture).ToString("N0", CultureInfo.InvariantCulture) + " a day." : "") + " Choose another model to go on now.";
        }

        static string Friendly(LlmResult r, bool lmStudio)
        {
            if (r == null) return "The model did not answer.";
            if (r.EngineGone) return r.Error;
            string low = (r.Error ?? "").ToLowerInvariant(), said = " (" + (r.Error ?? "").TrimEnd('.', ' ') + ")";
            if (r.Walled) return "Something between this PC and the model\u2019s server got in the way" + said + ". Most often it\u2019s the sign-in page of a Wi-Fi: open any website in your browser, sign in there, then try again. A wrong clock on this PC or a security program that checks encrypted connections does the same.";
            if (r.Unauthorized) return "The API key was rejected" + said + ". Check it in Settings.";
            if (r.ConnectFailed) return lmStudio ? "Could not reach the model server. " + (r.Error ?? "") + "\nMake sure LM Studio\u2019s server is running (Developer tab)." : "No connection to the model. Check that this PC is online, then try again" + said + ".";
            if (r.ContextOverflow) return "The conversation is too long for this model\u2019s context window, even after summarizing. Start a new chat, or load the model with a larger context.";
            if (r.Filtered) return "The provider\u2019s content filter refused this request" + said + ". Something in this chat set it off, perhaps a page or file the agent read: start a new chat, or ask in other words.";
            if (UsedUp(r)) return FreeUsedUp(r);
            if (r.NoCredit && low.Contains("openrouter.ai")) return "Your OpenRouter account has no credit for this model. Add some on its website, or go on with a free model.";
            if (r.NoCredit) return "The provider says this account is out of credit" + said + ". Add credit on its website, then try again, or switch to another model.";
            if (r.Status == 429)
            {
                DateTime again = r.Again.ToLocalTime();
                bool later = r.Again > DateTime.UtcNow.AddMinutes(20);
                if (later || low.Contains("per-day") || low.Contains("per day") || low.Contains("daily"))
                    return "The limit for today is used up" + said + "." + (later ? " It starts again " + (again.Date == DateTime.Today ? "at " : again.Date == DateTime.Today.AddDays(1) ? "tomorrow at " : again.ToString("d MMMM") + " at ") + again.ToString("HH:mm") + "." : "") + " Choose another model to go on now.";
                return "This model gets more requests than its provider allows right now" + said + ". Wait a minute and try again, or use another model.";
            }
            if (!lmStudio && (low.Contains("data policy") || low.Contains("privacy settings")))
                return "The privacy settings of your OpenRouter account rule this model out" + said + ". Choose another model, or change them on its website.";
            if (!lmStudio && (r.Status == 404 || low.Contains("no endpoints found") || low.Contains("not a valid model") || low.Contains("model_not_found") || low.Contains("decommissioned") || low.Contains("has been deprecated")))
                return "This model isn\u2019t offered any more, or not to your account" + said + ". Choose another one.";
            if (r.Status >= 500) return "The model\u2019s server has a problem right now" + said + ". Wait a minute and try again, or use another model.";
            if (r.Interrupted) return "The answer kept breaking off" + said + ". Try again, or use another model if it goes on.";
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
                if (q.NoWait) { Post(delegate { p.ShowPlan(q.Plan); }); return UserAnswer.None(); }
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
                DateTime next = DateTime.UtcNow.AddMilliseconds(1500), asked = DateTime.UtcNow;
                try
                {
                    while (!done.WaitOne(100))
                    {
                        if (ct.IsCancelled)
                        {
                            Post(delegate { if (item != null && item.Decision < 0) p.chat.AnswerQuestion(item, UserAnswer.None()); });
                            return UserAnswer.None();
                        }
                        if (q.Patience > 0 && (DateTime.UtcNow - asked).TotalMilliseconds > q.Patience)
                        {
                            bool away = QuietMs() > 30000;
                            if (away || !AppControl.OursInFront() && (DateTime.UtcNow - asked).TotalMilliseconds > q.Patience * 3)
                            {
                                UserAnswer left = new UserAnswer { Left = true, Choice = 1 };
                                Post(delegate { if (item != null && item.Decision < 0) p.chat.AnswerQuestion(item, left); });
                                return left;
                            }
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
                catch (Exception ex) { try { Program.LogError(ex); Notice("Mingent could not show something here: " + Program.Told(ex), 1); } catch { } }
            }
            CheckInbox();
        }

        void OnModelReady(ModelEntry m)
        {
            if (m.Provider == "lmstudio" && MyModel == "lmstudio:") modelChip.Set(m.Display, EffortLabel(), 1);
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
                curAssistant.Draft = holdText;
                chat.Add(curAssistant);
            }
            if (talked)
            {
                curAssistant.Raw = (curAssistant.Raw ?? curAssistant.Text) + d;
                curAssistant.Text = Moods.Clean(curAssistant.Raw, true);
            }
            else curAssistant.Text += d;
            if (replyFirst && replySteps == 0) ReplyFirst(curAssistant);
            chat.Changed(curAssistant);
            if (Voiced) SayMore(curAssistant, false);
        }

        int sayStops;

        void SayMore(ChatItem x, bool all)
        {
            if (x.Draft || x.Under != null || x.SaidTo == 0 && (x.Spoken || !all && !ChatView.Substantial(x.Text)) || x.SaidTo > 0 && ReadAloud.Stops != sayStops) return;
            string t = (x.Raw ?? x.Text).TrimStart();
            if (x.SaidTo == int.MaxValue) return;
            if (x.SaidOf != null && !t.StartsWith(x.SaidOf, StringComparison.Ordinal))
            {
                string tail = x.SaidOf.Substring(Math.Max(0, x.SaidOf.Length - 40));
                int found = t.IndexOf(tail, StringComparison.Ordinal);
                if (found < 0) return;
                x.SaidTo = found + tail.Length;
            }
            if (x.SaidTo >= t.Length) return;
            bool over = false;
            int to = all ? t.Length : SpeechText.Ready(t, x.SaidTo, out over);
            if (!all && !over && to - x.SaidTo < (x.SaidTo == 0 ? 40 : 120)) return;
            string more = t.Substring(x.SaidTo, to - x.SaidTo);
            x.SaidTo = over ? int.MaxValue : to;
            x.SaidOf = t.Substring(0, to);
            x.Spoken = true;
            if (more.Trim().Length > 0) ReadAloud.Speak(more, this, true, null);
            sayStops = ReadAloud.Stops;
        }

        bool talked;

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
            string raw = Moods.Marked(m.Text) ? m.Text : null, text = Moods.Clean(m.Text ?? "", false);
            bool whole = (m.ToolCalls == null || m.ToolCalls.Count == 0) && !m.Cut;
            if (curActivity != null && running) curActivity.Note = whole || ChatView.Substantial(text) ? null : StatusWords.Note(text);
            if (curAssistant != null && curAssistant.Streaming)
            {
                curAssistant.Streaming = false;
                curAssistant.Whole = whole;
                curAssistant.Text = text;
                curAssistant.Raw = raw;
                curAssistant.Speed = m.Speed;
                curAssistant.FirstToken = m.FirstToken;
                curAssistant.Cached = m.Cached;
                curAssistant.SpeedGuess = m.SpeedGuess;
                if (replyFirst && !whole) ReplyFirst(curAssistant);
                if (text.Trim().Length == 0) chat.Items.Remove(curAssistant);
                else { KeepPictures(curAssistant); if (curAssistant.SaidTo > 0) { if (Voiced) SayMore(curAssistant, true); } else if (whole || curAssistant.Front) SpeakItem(curAssistant); else SayStep(curAssistant); }
                chat.Changed(curAssistant);
            }
            else if (text.Trim().Length > 0 && !text.StartsWith("(stopped"))
            {
                ChatItem a = new ChatItem();
                a.Kind = ChatKind.Assistant;
                a.Text = text;
                a.Raw = raw;
                a.Speed = m.Speed;
                a.FirstToken = m.FirstToken;
                a.Cached = m.Cached;
                a.SpeedGuess = m.SpeedGuess;
                a.Draft = holdText;
                a.Whole = whole;
                KeepPictures(a);
                chat.Add(a);
                if (replyFirst && (replySteps == 0 || !whole)) ReplyFirst(a);
                if (whole || a.Front) SpeakItem(a); else SayStep(a);
            }
            curAssistant = null;
            curThinking = null;
            chat.Lang = todo.Lang = SpeechModels.Chat = Lang;
        }

        bool replyFirst, newLine;
        int replySteps;

        void ReplyFirst(ChatItem a)
        {
            if (curActivity == null || !chat.Items.Contains(curActivity) || !AgentSession.Replied(a.Text)) return;
            replyFirst = false;
            a.Draft = false;
            a.Front = true;
        }

        void AnswerLast()
        {
            for (int i = chat.Items.Count - 1; i >= 0; i--)
            {
                ChatItem x = chat.Items[i];
                if (x == curActivity || x.Kind == ChatKind.Tool || x.Kind == ChatKind.Question || x.Kind == ChatKind.Permission || x.Kind == ChatKind.User) return;
                if (x.Kind != ChatKind.Assistant || x.Text.Trim().Length == 0) continue;
                if (!x.Front) return;
                x.Front = false;
                x.Whole = true;
                chat.Changed(x);
                return;
            }
        }

        readonly Dictionary<int, ChatItem> beside = new Dictionary<int, ChatItem>();

        void OnSideSaid(int id, string more, bool done)
        {
            ChatItem a;
            if (!beside.TryGetValue(id, out a))
            {
                ChatItem u = queued.Find(delegate(ChatItem q) { return q.InboxId == id; });
                if (u == null || more.Length == 0) return;
                queued.Remove(u);
                u.Queued = false;
                u.InboxId = 0;
                if (chat.EditingItem == u) chat.CancelEdit();
                u.Touch();
                chat.Items.Remove(u);
                chat.Add(u);
                a = new ChatItem { Kind = ChatKind.Assistant, Streaming = true, Front = true, Turn = curTurn };
                beside[id] = a;
                chat.Add(a);
                newLine = true;
                UpdateQueueNotes();
                chat.ScrollToEnd();
            }
            a.Text += more;
            if (done)
            {
                a.Text = a.Text.Trim();
                a.Streaming = false;
                beside.Remove(id);
                SpeakItem(a);
            }
            chat.Changed(a);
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
                curActivity.Phase = "Reading your message";
                curActivity.DoingSeq = ++statusSeq;
                chat.Changed(curActivity);
                replyFirst = newLine = true;
                replySteps = 0;
            }
            UpdateQueueNotes();
            chat.ScrollToEnd();
        }

        void NextLine(string phase, string doing)
        {
            ChatItem was = curActivity, next = new ChatItem();
            next.Kind = ChatKind.Activity;
            next.Turn = curTurn;
            next.RunId = liveRun;
            next.Started = DateTime.UtcNow;
            next.Running = true;
            next.Expanded = was.Expanded;
            next.Phase = phase;
            next.LastDoing = doing;
            next.DoingSeq = ++statusSeq;
            next.CurrentTask = was.CurrentTask;
            curActivity = next;
            newLine = false;
            chat.Add(next);
            chat.Settle(next);
            if (!StillWorking(was)) StopActivity(was, false);
            chat.ScrollToEnd();
        }

        void Answered(UserQuestion q, UserAnswer a, DateTime asked)
        {
            if (!running || curActivity == null) return;
            curActivity.Started += DateTime.UtcNow - asked;
            if (q.Wait || a == null || a.Cancelled || q.Number < q.Of || cancel != null && cancel.IsCancelled) return;
            if (chat.Apart(curActivity)) NextLine("", ChatView.AfterAnswer);
        }

        static bool StillWorking(ChatItem activity)
        {
            if (activity.Members != null)
                foreach (ChatItem m in activity.Members) if (m.Kind == ChatKind.Tool && m.Status == 0 && !ChatView.AskCard(m)) return true;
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
                case "list_directory": case "find_files": case "move_files": return "folder";
                case "search_text": return "search";
                case "run_command": case "command_status": return "terminal";
                case "run_code": return "code";
                case "query_data": return "table";
                case "chart": return "chart";
                case "pdf": return "pdf";
                case "image": return "image";
                case "model_3d": return "cube";
                case "design": return "design";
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
                case SearchChatsTool.ToolName: return "search";
                case "screen_look": return "app";
            }
            if (tool.StartsWith("browser")) return "cursor";
            if (tool.StartsWith("app")) return "app";
            return "dot";
        }

        void OnToolStart(ToolCall c, string label)
        {
            string say = c.Name == "run_command" || c.Name == "run_code" ? Json.Str(c.Args, "description") : null;
            if (say != null) say = CommandWords.Explain(say, Json.Str(c.Args, "command") ?? "");
            if (string.IsNullOrEmpty(say)) say = null;
            ChatItem card = null;
            if (c.Under != null && !toolItems.TryGetValue(c.Under, out card)) return;
            if (card == null)
            {
                FinishStreaming();
                curAssistant = null;
                if (replyFirst && ++replySteps > 6) replyFirst = false;
                stepTools++;
                bool asks = c.Name == "ask_user" || c.Name == PlanMode.Tool;
                string doing = asks ? ChatView.AfterAnswer : c.Name == "todo_write" ? null : say != null ? StatusWords.One(StatusWords.Doing(say)) : StatusWords.Doing(label);
                if (curActivity != null && running)
                {
                    if (newLine && beside.Count == 0 && curActivity.Label.Length == 0) NextLine("", doing);
                    if (doing != null)
                    {
                        curActivity.LastDoing = doing;
                        if (asks) curActivity.Note = null;
                        curActivity.DoingSeq = ++statusSeq;
                    }
                    curActivity.Phase = "";
                }
            }
            ChatItem it = new ChatItem();
            it.Kind = ChatKind.Tool;
            it.CallId = c.Id + "#" + c.Name;
            it.Label = label;
            it.Say = say;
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
            if (c.Under == null && curActivity != null && running)
            {
                string after = StatusWords.After(c.Name, c.Name == "model_3d" && c.Args != null && !c.Args.ContainsKey("code") && !c.Args.ContainsKey("path"));
                if (after != null) curActivity.After = after;
                curActivity.AfterAt = DateTime.UtcNow;
            }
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
            KeepWhileRunning();
        }

        bool planAsked, approveNext;

        void ShowPlan(string text)
        {
            FinishStreaming();
            curAssistant = null;
            planAsked = true;
            ChatItem plan = new ChatItem();
            plan.Kind = ChatKind.Assistant;
            plan.Pinned = true;
            plan.Text = text;
            chat.Add(plan);
            if (running && curActivity != null && chat.Apart(curActivity)) NextLine("", "Starting on the plan");
            chat.ScrollToEnd();
        }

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
            DateTime asked = DateTime.UtcNow;
            it.Answered = delegate (UserAnswer a)
            {
                ReadAloud.Drop(it);
                composer.Prompt = null;
                if (q.PlanApproval) PlanAnswered(q, a);
                Answered(q, a, asked);
                answered(a);
            };
            chat.Add(it);
            chat.ScrollToEnd();
            composer.Prompt = q.Wait ? "Type a message for the agent, or press Done when you\u2019re through" : Phrases.Get(Lang, Phrases.AnswerAbove);
            if (Voiced) { SpeakLead(it); SayQuestion(QuestionWords(q), it); }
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
                if (c == PresentPlanTool.StartAuto && level == "manual") SetLevel("auto");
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
            q.Detail = level == "full" ? "Nothing has been changed yet. Full auto is on, so the agent won't ask again." : composer.Auto ? "Nothing has been changed yet. Auto is on, so the agent will only ask before risky steps." : "Nothing has been changed yet. Start still asks before commands and web access; Auto only asks before risky steps.";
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
            it.Decide = delegate (PermissionDecision d) { ReadAloud.Drop(it); decide(d); if (StateChanged != null) StateChanged(this, EventArgs.Empty); };
            chat.Add(it);
            chat.ScrollToEnd();
            if (Voiced) SayQuestion(PermissionWords(a), it);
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
                    Silence();
                    ClearView(false, false);
                    host.TurnTo(null, null);
                }
                host.ChatGone(path);
                File.Move(path, target);
                MovePictures(path, target);
                SecureFile.Erase(path + ".tmp");
            }
            catch (Exception ex)
            {
                Alert.Show(FindForm(), th, "Mingent could not archive this chat: " + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                MovePictures(path, target);
                try { File.SetLastWriteTimeUtc(target, DateTime.UtcNow); } catch { }
                titleCache.Remove(path);
                NotesChanged();
                Changed();
                return target;
            }
            catch (Exception ex)
            {
                Alert.Show(FindForm(), th, "Mingent could not bring this chat back: " + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            string path = Path.Combine(ChatDir, stamp + ".json"), was = WindowKey;
            for (int n = 2; File.Exists(path) && n < 100; n++) path = Path.Combine(ChatDir, stamp + "-" + n + ".json");
            chatFile = path;
            ChatWindows.Rename(was, path);
            chatStamp = DateTime.MinValue;
            savedJson = null;
            cutOff = false;
            chatTitle = TitleFrom(firstText);
            titleSet = named = false;
            NotesChanged();
        }

        static string TitleFrom(string text)
        {
            string t = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            t = Address.Replace(t, delegate(System.Text.RegularExpressions.Match m)
            {
                string at = m.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']', '"', '\'', '\\', '/'), rest = m.Value.Substring(at.Length).TrimStart('\\', '/');
                Uri web;
                if (at.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return (Uri.TryCreate(at, UriKind.Absolute, out web) ? web.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? web.Host.Substring(4) : web.Host : "") + rest;
                return at.Substring(at.LastIndexOfAny(new[] { '\\', '/' }) + 1) + rest;
            });
            while (t.IndexOf("  ", StringComparison.Ordinal) >= 0) t = t.Replace("  ", " ");
            t = t.TrimStart('#', '>', '-', '*', ' ');
            System.Text.RegularExpressions.Match end = SentenceEnd.Match(t.Length > 200 ? t.Substring(0, 200) : t);
            if (end.Success) t = t.Substring(0, end.Index + (t[end.Index] == '?' || t[end.Index] == '\uFF1F' ? 1 : 0));
            if (t.Length <= 48) return t;
            int cut = t.LastIndexOf(' ', 48);
            if (cut < 24) cut = 48;
            return Dangling.Replace(t.Substring(0, cut).TrimEnd(',', '.', ';', ':', ' '), "") + "\u2026";
        }

        static readonly System.Text.RegularExpressions.Regex Address = new System.Text.RegularExpressions.Regex(@"https?://\S+|(?<![A-Za-z])[A-Za-z]:[\\/]\S+|\\\\\S+", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        static readonly System.Text.RegularExpressions.Regex SentenceEnd = new System.Text.RegularExpressions.Regex(@"(?:[.!?](?=\s)|[\u3002\uFF01\uFF1F])(?<=^.{12,})", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        static readonly System.Text.RegularExpressions.Regex Dangling = new System.Text.RegularExpressions.Regex(@"(?<=^.{16,})(?:[\s,]+(?:an?|the|my|our|your|for|to|of|in|on|at|by|with|from|into|about|and|or|that|which|who|how|many|where|when|why|is|are|i|we|it|its|as|so|this|there))+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        void Detach()
        {
            ReadAloud.Stop(this);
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
            beside.Clear();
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
            if (tempPictures != null) { ChatPictures.Forget(tempPictures); DropFolder(tempPictures); tempPictures = null; }
        }

        void ClearView(bool temp, bool sameChat)
        {
            if (!sameChat && (chatFile != null || chat.Items.Count > 0)) LeaveVoice();
            ParkQueue();
            DiscardTemporary();
            Detach();
            chat.Clear();
            chat.Lang = todo.Lang = "en";
            todo.SetItems(new List<TodoItem>());
            chatFile = null;
            savedJson = null;
            asked = 0;
            cutOff = false;
            chatTitle = "";
            if (!sameChat) { chatFolder = ""; ownFolder = ""; chatModel = chatEffort = null; TakeLevel(null); }
            titleSet = named = false;
            temporary = temp;
            if (!sameChat) { conversation = ++conversations; UpdateModelChip(); }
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
                new string[] { "Stop it", "Keep working" }, new DialogResult[] { DialogResult.Yes, DialogResult.No }, 1, 1, 0);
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

        public Func<Action<AiPanel>, AiPanel> HandOff;
        public bool InFront = true;
        public string HandOffNote;
        public bool IsTemporary { get { return temporary; } }
        public Mood EndedAs = Mood.Smug;

        static readonly Random dice = new Random();

        long CatNote(int i) { long v; string[] n = (settings.CatNotes ?? "").Split('|'); return i < n.Length && long.TryParse(n[i], out v) && v >= 0 ? v : 0; }

        Mood Greet()
        {
            long seen = CatNote(0);
            Mood m = Moods.Greeting(DateTime.Now, seen > 0 && seen < DateTime.MaxValue.Ticks ? new DateTime(seen) : DateTime.MinValue, CatNote(1), CatNote(2) == 1, dice, (Mood)CatNote(3));
            settings.CatNotes = DateTime.Now.Ticks + "|0|0|" + (int)m;
            return m;
        }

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
            if (HandOff != null && HandOff(act) != null) return;
            WhenIdle(what, delegate { act(this); });
            HandOffNote = null;
        }

        public void NewChat()
        {
            WhenFree("start a new chat", delegate (AiPanel p) { p.StartFresh(); });
        }

        bool holding;

        void InOneGo(Action act)
        {
            if (holding || !IsHandleCreated || !Visible) { act(); return; }
            holding = true;
            bool caret = Native.HideCaretNow();
            Native.HoldPainting(this, true);
            try { act(); }
            finally
            {
                holding = false;
                Native.HoldPainting(this, false);
                Native.ShowAtOnce(this, null);
                if (caret) Native.ShowCaretNow();
            }
        }

        void Turn(string to, Action change)
        {
            string from = temporary ? null : chatFile;
            if (host.SidesDiffer(from, to)) { host.InOneGo(delegate { change(); host.TurnTo(from, to); }); return; }
            Transit(change, false);
            host.TurnTo(from, to);
        }

        void StartFresh()
        {
            bool had = chatFile != null || chat.Items.Count > 0;
            StashDraft();
            SaveChat();
            if (had && ChatLeft != null) ChatLeft();
            Action change = delegate
            {
                ClearView(false, false);
                RestoreDraft();
            };
            if (had) Turn(null, change); else Transit(change, false);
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
            LeaveVoice();
            Turn(path, delegate
            {
                LoadChat(path);
                RestoreDraft();
                UpdateEmptyState();
                PerformLayout();
                savedShape = Shape();
            });
            Changed();
            settings.AiLastChat = Path.GetFileName(path);
            settings.Save();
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
            string body = "It is erased from this PC and can\u2019t be brought back." +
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

        void Silence()
        {
            StopHandsFree();
            AbortDictation();
            ReadAloud.Stop(this);
        }

        public bool DeleteNow(string path, string own, bool tell)
        {
            bool active = string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase);
            List<string> list = ChatFacts(path);
            if (active)
            {
                Silence();
                ClearView(false, false);
                host.TurnTo(null, null);
            }
            host.ChatGone(path);
            SecureFile.Erase(path + ".tmp");
            bool gone = SecureFile.Erase(path);
            if (gone) { ChatPictures.Forget(PicturesOf(path)); DropFolder(PicturesOf(path)); }
            MemoryStore.Forget(list);
            titleCache.Remove(path);
            host.ClearBrowserHistory();
            bool folderGone = !gone || own.Length == 0 || WorkFolders.Delete(own, FilesRoot);
            if (tell && !gone) Alert.Show(FindForm(), th, "Mingent could not erase this chat file. Another program may have it open:\n" + path, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else if (tell && !folderGone) Alert.Show(FindForm(), th, "The chat is deleted, but Mingent could not delete all of its folder. A program may have a file in it open:\n" + own, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (string.Equals(settings.AiLastChat, Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)) { settings.AiLastChat = ""; settings.Save(); }
            if (gone) deletedChats.Add(Path.GetFileName(path));
            NotesChanged();
            Changed();
            return gone;
        }

        public void RenameChat(string path, string title) { SetName(path, title, true); }

        public event Action<string, string> NameFound;
        public void GiveName(string path, string title) { SetName(path, title, false); }

        void SetName(string path, string title, bool byUser)
        {
            title = (title ?? "").Trim();
            if (title.Length == 0) return;
            if (title.Length > 120) title = title.Substring(0, 120);
            if (string.Equals(path, chatFile, StringComparison.OrdinalIgnoreCase))
            {
                if (!byUser && titleSet) return;
                chatTitle = title;
                if (byUser) titleSet = true; else named = true;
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
                if (root == null || !byUser && Json.Bool(root, "titleSet")) return;
                List<object> items = Json.List(root, "items");
                root.Remove("items");
                root["title"] = title;
                root[byUser ? "titleSet" : "named"] = true;
                if (items != null) root["items"] = items;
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
            ChatPictures.Forget(ChatDir);
            DropFolder(Path.Combine(ChatDir, "pictures"));
            titleCache.Clear();
            settings.AiLastChat = "";
            settings.Save();
            host.TurnTo(null, null);
            host.ChatGone(null);
            host.ClearBrowserHistory();
            NotesChanged();
            Changed();
            composer.FocusInput();
        }

        readonly HashSet<string> namedCache = new HashSet<string>(StringComparer.OrdinalIgnoreCase), ownNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string FirstSaid()
        {
            foreach (ChatItem it in chat.Items) if (it.Kind == ChatKind.User && (it.Text ?? "").Trim().Length > 0) return it.Text;
            return null;
        }

        void NameChat(string path, string said, bool local, CancelToken stop)
        {
            Thread t = new Thread(delegate ()
            {
                bool held = false;
                try
                {
                    if (local && !(held = TakeModel(true, stop, delegate { }))) return;
                    ModelEntry m;
                    LlmBackend be;
                    if (PrepareModel(stop, delegate { }, out m, out be) != null || stop.IsCancelled) return;
                    string name = ChatNames.Of(be, m, said, stop);
                    if (name != null && !stop.IsCancelled) OnUi(delegate { SetName(path, name, false); });
                    if (!m.Free && Interlocked.CompareExchange(ref oldOnes, 1, 0) == 0) NameOld(be, m, path, stop);
                }
                catch (Exception) { }
                finally { if (held) GiveModel(); }
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Name = "Chat name";
            t.Start();
        }

        void NameOld(LlmBackend be, ModelEntry m, string except, CancelToken stop)
        {
            string[] files = new string[0];
            try { files = Directory.GetFiles(ChatDir, "*.json"); } catch (Exception) { return; }
            Array.Sort(files, delegate(string a, string b) { return File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)); });
            List<string> which = new List<string>(), said = new List<string>();
            for (int i = 0; i < files.Length && i < 60 && which.Count < 30 && !stop.IsCancelled; i++)
            {
                if (string.Equals(files[i], except, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    Dictionary<string, object> root = Json.TryParse(File.ReadAllText(files[i], Encoding.UTF8)) as Dictionary<string, object>;
                    if (root == null || Json.Bool(root, "titleSet") || Json.Bool(root, "named")) continue;
                    string model = Json.Str(root, "model") ?? "";
                    int colon = model.IndexOf(':');
                    if (m.Cloud && (colon < 0 || model.Substring(0, colon) != m.Provider)) continue;
                    foreach (object it in Json.List(root, "items") ?? new List<object>())
                        if (Json.Int(it, "k") == (int)ChatKind.User && (Json.Str(it, "t") ?? "").Trim().Length > 0) { which.Add(files[i]); said.Add(Json.Str(it, "t")); break; }
                }
                catch (Exception) { }
            }
            if (which.Count == 0 || stop.IsCancelled) return;
            string[] names = ChatNames.Many(be, m, said, stop);
            OnUi(delegate
            {
                for (int i = 0; i < which.Count; i++)
                    if (names[i] != null) { if (NameFound != null) NameFound(which[i], names[i]); else GiveName(which[i], names[i]); }
            });
        }

        string ReadTitle(string f, DateTime when)
        {
            KeyValuePair<DateTime, string> c;
            if (titleCache.TryGetValue(f, out c) && c.Key == when) return c.Value;
            string title = "", own = "";
            long sent = 0;
            bool namedNow = false, setNow = false;
            try
            {
                using (StreamReader r = new StreamReader(f, Encoding.UTF8))
                {
                    char[] buf = new char[4000];
                    int len = r.Read(buf, 0, buf.Length);
                    string head = new string(buf, 0, len);
                    System.Text.RegularExpressions.Match mt = System.Text.RegularExpressions.Regex.Match(head, "\"title\":\"((?:[^\"\\\\]|\\\\.)*)\"");
                    if (mt.Success) title = Json.TryParse("\"" + mt.Groups[1].Value + "\"") as string ?? "";
                    int body = head.IndexOf("\"items\":", StringComparison.Ordinal);
                    string top = body > 0 ? head.Substring(0, body) : head;
                    System.Text.RegularExpressions.Match ma = System.Text.RegularExpressions.Regex.Match(top, "\"asked\":\"(\\d{15,19})\"");
                    if (ma.Success) long.TryParse(ma.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out sent);
                    setNow = top.IndexOf("\"titleSet\":true", StringComparison.Ordinal) >= 0;
                    namedNow = setNow || top.IndexOf("\"named\":true", StringComparison.Ordinal) >= 0;
                    System.Text.RegularExpressions.Match mf = System.Text.RegularExpressions.Regex.Match(head, "^\\{\"version\":\\d+,\"title\":\"(?:[^\"\\\\]|\\\\.)*\",\"folder\":\"((?:[^\"\\\\]|\\\\.)*)\"(?:,\"own\":\"((?:[^\"\\\\]|\\\\.)*)\")?");
                    if (mf.Success && mf.Groups[2].Success) own = Program.FromStored(Json.TryParse("\"" + mf.Groups[2].Value + "\"") as string ?? "");
                }
            }
            catch { }
            if (own != null && title.Length > 0 && namedNow) namedCache.Add(f); else namedCache.Remove(f);
            if (setNow) ownNames.Add(f); else ownNames.Remove(f);
            titleCache[f] = new KeyValuePair<DateTime, string>(when, title);
            ownCache[f] = new KeyValuePair<DateTime, string>(when, own);
            askedCache[f] = new KeyValuePair<DateTime, long>(when, sent);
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
                if (!(open ? titleSet || named : namedCache.Contains(f))) c.Title = ChatNames.Short(c.Title);
                else if (!(open ? titleSet : ownNames.Contains(f))) c.Title = ChatNames.Fit(c.Title);
                c.When = AskedAt(f, w);
                list.Add(c);
            }
            list.Sort(delegate (ChatInfo a, ChatInfo b) { int by = b.When.CompareTo(a.When); return by != 0 ? by : string.CompareOrdinal(b.Path, a.Path); });
            return list;
        }

        string savedJson;
        long asked;
        readonly Dictionary<string, KeyValuePair<DateTime, long>> askedCache = new Dictionary<string, KeyValuePair<DateTime, long>>(StringComparer.OrdinalIgnoreCase);

        DateTime AskedAt(string f, DateTime when)
        {
            KeyValuePair<DateTime, long> c;
            long t = askedCache.TryGetValue(f, out c) && c.Key == when ? c.Value : 0;
            if (string.Equals(f, chatFile, StringComparison.OrdinalIgnoreCase) && asked > 0) t = asked;
            try { return t > 0 ? new DateTime(t, DateTimeKind.Utc).ToLocalTime() : when.ToLocalTime(); } catch (ArgumentException) { return when.ToLocalTime(); }
        }

        string ChatJson()
        {
            Dictionary<string, object> root = Json.O("version", 2, "title", chatTitle, "folder", Program.ToStored(chatFolder) ?? "", "own", Program.ToStored(ownFolder) ?? "", "model", MyModel, "effort", MyEffort, "mode", level == "full" ? FullMark : level, "asked", asked.ToString(CultureInfo.InvariantCulture), "summary", session.Summary ?? "");
            if (composer.UsedTokens > 0 && composer.ContextTokens > 0) { root["used"] = composer.UsedTokens; root["room"] = composer.ContextTokens; }
            string unread = Waiting();
            if (unread.Length > 0) root["waiting"] = unread;
            if (titleSet) root["titleSet"] = true;
            if (running || cutOff) root["busy"] = true;
            if (named) root["named"] = true;
            object films = FilmKept.Of(session);
            if (films != null) root["films"] = films;
            List<object> items = new List<object>();
            foreach (ChatItem it in chat.Items)
            {
                if ((it.Kind == ChatKind.Permission || it.Kind == ChatKind.Question) && it.Decision < 0) continue;
                if (it.Kind == ChatKind.User && it.Queued) continue;
                Dictionary<string, object> o = Json.O("k", (int)it.Kind, "t", it.Kind == ChatKind.User ? it.Text : Clip(it.Text, 200000));
                if (it.Kind == ChatKind.Tool) { o["l"] = it.Label; o["s"] = it.Summary; o["d"] = Clip(it.Detail, it.Under != null ? 8000 : 20000); o["st"] = it.Status; o["i"] = it.Icon; if (it.Report.Length > 0) o["rp"] = Clip(it.Report, 20000); if (it.Under != null) o["up"] = true; }
                if (it.Kind == ChatKind.Thinking) o["sec"] = it.Seconds;
                if (it.Kind == ChatKind.Assistant && it.Speed > 0) { o["sp"] = Math.Round(it.Speed, 1); if (it.FirstToken > 0) o["ft"] = Math.Round(it.FirstToken, 2); if (it.SpeedGuess) o["spg"] = true; if (it.Cached >= 0) o["ci"] = it.Cached; }
                if (it.Kind == ChatKind.Activity) { o["sec"] = it.Seconds + (it.Running ? Math.Max(0, (DateTime.UtcNow - it.Started).TotalSeconds) : 0); if (it.Stopped || it.Running) o["stp"] = true; if (!string.IsNullOrEmpty(it.Label)) o["l"] = it.Label; }
                if (it.Kind == ChatKind.Permission) { o["l"] = it.Ask.Title; o["dec"] = it.Decision; if (!string.IsNullOrEmpty(it.Ask.Summary)) o["sm"] = it.Ask.Summary; }
                if (it.Kind == ChatKind.Question) { o["l"] = it.Question != null ? it.Question.Title : ""; o["dec"] = it.Decision; if (it.Question != null && it.Question.Wait) o["w"] = true; }
                if (it.Kind == ChatKind.User && it.ContextLabel != null) o["c"] = it.ContextLabel;
                if (it.Kind == ChatKind.User && it.Attachments != null && it.Attachments.Count > 0) o["at"] = Attachments.ToJson(it.Attachments);
                if (it.Kind == ChatKind.User && it.Turn > 0) o["tn"] = it.Turn;
                if (it.Kind == ChatKind.User && it.MidRun) o["mid"] = true;
                if (it.Kind == ChatKind.Notice) o["lv"] = it.Level;
                if (it.Draft && (it.Kind == ChatKind.Notice || it.Kind == ChatKind.Assistant)) o["df"] = true;
                if (it.Whole && it.Kind == ChatKind.Assistant) o["wh"] = true;
                if (it.Pinned) o["pin"] = true;
                if (it.Front) o["fr"] = true;
                if (it.Kind == ChatKind.Assistant && it.Shots != null && it.Shots.Count > 0)
                {
                    Dictionary<string, object> shots = new Dictionary<string, object>();
                    foreach (KeyValuePair<string, string> kv in it.Shots) shots[kv.Key] = Path.GetFileName(kv.Value);
                    o["sh"] = shots;
                }
                if (it.Kind == ChatKind.Footer && it.Files != null) { o["fl"] = OutFile.ToJson(it.Files); if (it.MoreFiles > 0) o["fm"] = it.MoreFiles; }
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
                if (m.Plan != null) o["pl"] = m.Plan;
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
            Dictionary<string, object> from = session.Originals();
            if (from.Count > 0) root["madefrom"] = from;
            return Json.Write(root);
        }

        string savedShape;

        string Shape()
        {
            int n = chat.Items.Count;
            return chatFile + "|" + n + "|" + (n == 0 ? 0 : (chat.Items[n - 1].Text ?? "").Length) + "|" + running;
        }

        DateTime nextKeep = DateTime.MinValue;

        void KeepWhileRunning()
        {
            if (!running || temporary || chatFile == null || !File.Exists(chatFile) || DateTime.UtcNow < nextKeep) return;
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            SaveChat(true);
            nextKeep = DateTime.UtcNow.AddSeconds(Math.Max(15, took.Elapsed.TotalSeconds * 100));
        }

        public void SaveChat() { SaveChat(false); }

        void SaveChat(bool passing)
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
                    CopyPictures(chatFile, fork);
                    chatFile = fork;
                }
                string tmp = chatFile + ".tmp", shape = Shape();
                DateTime keep = exists && shape == savedShape ? File.GetLastWriteTimeUtc(chatFile) : DateTime.MinValue;
                if (File.Exists(tmp)) SecureFile.Erase(tmp);
                SecureFile.WriteAll(tmp, json);
                SecureFile.Replace(tmp, chatFile);
                try { if (keep != DateTime.MinValue) File.SetLastWriteTimeUtc(chatFile, keep); } catch { }
                savedJson = json;
                savedShape = shape;
                saveTrouble = false;
                try { chatStamp = File.GetLastWriteTimeUtc(chatFile); } catch { chatStamp = DateTime.MinValue; }
                if (passing) return;
                titleCache.Remove(chatFile);
                if (InFront) settings.AiLastChat = Path.GetFileName(chatFile);
                settings.Save();
                Prune();
            }
            catch (Exception ex) { SaveTrouble(ex); }
            if (ChatsChanged != null) ChatsChanged(this, EventArgs.Empty);
        }

        static string Clip(string s, int n) { s = s ?? ""; return s.Length > n ? s.Substring(0, n) : s; }

        bool saveTrouble;

        void SaveTrouble(Exception ex)
        {
            Program.LogError(ex);
            if (saveTrouble) return;
            saveTrouble = true;
            if (!IsHandleCreated || IsDisposed) return;
            string why = (ex.Message ?? "").Split('\n')[0].Trim();
            BeginInvoke(new Action(delegate { Notice("This chat can\u2019t be saved right now: " + why + " Mingent keeps trying. Leave this chat open until it works, because closing it or opening another one would lose what is new in it.", 2); }));
        }

        string Waiting()
        {
            List<string> l = new List<string>();
            foreach (ChatItem u in queued) if (u.Queued && !string.IsNullOrEmpty(u.Text)) l.Add(u.Text);
            return string.Join("\n\n", l.ToArray());
        }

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

        bool Gone(string modelRef)
        {
            int c = modelRef.IndexOf(':');
            string p = c > 0 ? modelRef.Substring(0, c) : "";
            return modelRef != "lmstudio:" && catalog.When != DateTime.MinValue && catalog.Find(modelRef) == null && catalog.Models.Exists(delegate(ModelEntry x) { return x.Provider == p; });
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
            string kept0 = Json.Str(root, "model") ?? "";
            chatModel = kept0.Length > 0 && (catalog == null || !Gone(kept0)) ? kept0 : null;
            chatEffort = Json.Str(root, "effort") ?? settings.AiEffort ?? "";
            TakeLevel(Json.Str(root, "mode"));
            if (chatModel != null) composer.SetUsage(Json.Int(root, "used"), Json.Int(root, "room"));
            string summary = Json.Str(root, "summary");
            session.Summary = string.IsNullOrEmpty(summary) ? null : summary;
            session.SummaryInTask = session.Summary != null && Json.Bool(root, "summaryTask");
            session.TaskRequest = null;
            FilmKept.Into(session, Json.Get(root, "films"));
            session.EarlierWords = new List<string>();
            List<object> words = session.Summary != null ? Json.List(root, "words") : null;
            if (words != null) foreach (object w in words) if (w is string && ((string)w).Length > 0) session.EarlierWords.Add((string)w);
            session.Archive = new List<string>();
            List<object> kept = session.Summary != null ? Json.List(root, "archive") : null;
            if (kept != null) foreach (object w in kept) if (w is string && ((string)w).Length > 0) session.Archive.Add((string)w);
            List<object> items = Json.List(root, "items");
            List<ChatItem> loaded = new List<ChatItem>();
            ChatItem card = null;
            string broke = null;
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
                    if (it.Kind == ChatKind.Assistant)
                    {
                        it.Whole = Json.Bool(o, "wh");
                        it.Pinned = Json.Bool(o, "pin");
                        it.Front = Json.Bool(o, "fr");
                        Dictionary<string, object> shots = Json.Get(o, "sh") as Dictionary<string, object>;
                        if (shots != null) foreach (KeyValuePair<string, object> kv in shots) { string shot = OutFiles.Kept(PicturesOf(path), kv.Value as string); if (shot != null) KeepShot(it, kv.Key, shot); }
                    }
                    if (it.Kind == ChatKind.Footer) { it.Files = OutFile.FromJson(Json.Get(o, "fl"), PicturesOf(path)); it.MoreFiles = Json.Int(o, "fm"); }
                    if (it.Kind == ChatKind.Footer) { it.Undone = Json.Bool(o, "ud"); it.UndoneText = Json.Str(o, "ut"); it.Action = null; ReviveUndo(it, Json.Str(o, "uk")); }
                    broke = it.Kind == ChatKind.Error && it.Text.Trim().Length > 0 ? it.Text : null;
                    if (it.Kind == ChatKind.Error) continue;
                    loaded.Add(it);
                }
            AddActivities(loaded);
            chat.Items.AddRange(loaded);
            session.Originals(Json.Get(root, "madefrom") as Dictionary<string, object>);
            List<object> hist = Json.List(root, "history");
            if (hist != null)
                foreach (object o in hist)
                {
                    Msg m = new Msg(Json.Str(o, "r") ?? "user", Json.Str(o, "t") ?? "");
                    m.Turn = Json.Int(o, "tn");
                    m.Compact = Json.Str(o, "c");
                    m.Hidden = Json.Bool(o, "h");
                    m.SentBack = m.Hidden && Json.Bool(o, "sb");
                    m.Plan = Json.Str(o, "pl");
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
            long.TryParse(Json.Str(root, "asked") ?? "", NumberStyles.None, CultureInfo.InvariantCulture, out asked);
            titleSet = Json.Bool(root, "titleSet");
            named = Json.Bool(root, "named");
            CutOff(loaded);
            cutOff = false;
            if (Json.Bool(root, "busy")) OfferToContinue(null);
            else if (broke != null)
            {
                ChatItem last = loaded.FindLast(delegate(ChatItem x) { return x.Kind == ChatKind.Activity; });
                if (last != null) last.Stopped = true;
                OfferToContinue(broke);
            }
            string unread = Json.Str(root, "waiting");
            if (!string.IsNullOrEmpty(unread) && composer.Text.Trim().Length == 0) composer.Text = unread;
            savedJson = null;
            try { savedJson = ChatJson(); } catch { }
            for (int i = loaded.Count - 1, feet = 0; i >= 0 && feet < 4; i--)
                if (loaded[i].Files != null && !loaded[i].Undone) { feet++; DrawShots(loaded[i]); }
            chat.Lang = todo.Lang = SpeechModels.Chat = Lang;
            UpdateModelChip();
            chat.ScrollToEnd();
            chat.Changed(chat.Items.Count > 0 ? chat.Items[chat.Items.Count - 1] : new ChatItem());
            PerformLayout();
            conversation = ++conversations;
            NotesChanged();
        }

        bool cutOff;
        ChatItem offer;

        void OfferToContinue(string broke)
        {
            string why = broke ?? "Mingent was closed while you were working.";
            Msg msg = null;
            foreach (Msg m in session.History) if (m.Role == "user" && !m.Hidden) msg = m;
            if (msg == null) return;
            cutOff = broke == null;
            ChatItem it = offer = new ChatItem();
            it.Kind = ChatKind.Error;
            it.Plain = broke == null;
            it.Text = broke ?? "Mingent closed before this was finished.";
            it.ActionLabel = "Continue";
            it.Action = delegate
            {
                if (!running) Retry(msg, why);
            };
            if (wasFull)
            {
                it.SecondLabel = "Continue in Full auto";
                it.Second = delegate
                {
                    if (running) return;
                    SetLevel("full");
                    if (level == "full") Retry(msg, why);
                };
            }
            chat.Items.Add(it);
        }

        static void CutOff(List<ChatItem> items)
        {
            ChatItem open = null;
            foreach (ChatItem it in items)
            {
                if (it.Kind == ChatKind.User && !it.MidRun) { if (open != null) open.Stopped = true; open = null; }
                else if (it.Kind == ChatKind.Activity && it.Label.Length == 0) { if (open != null) open.Stopped = false; open = it; }
                else if (it.Kind == ChatKind.Footer || it.Kind == ChatKind.Assistant && !it.Front && (it.Text ?? "").Trim().Length > 0) open = null;
            }
            if (open != null) open.Stopped = true;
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
                if (m.Role == "assistant" && m.Plan != null) found = PlanBlock.Parse(m.Plan);
                if (found != null || m.Role != "assistant" || m.ToolCalls == null) continue;
                for (int k = m.ToolCalls.Count - 1; k >= 0; k--)
                {
                    ToolCall c = m.ToolCalls[k];
                    if (c.Name != "todo_write" || c.Args == null) continue;
                    object raw;
                    if (c.Args.TryGetValue("todos", out raw)) found = TodoTool.Parse(raw);
                    if (found != null) break;
                }
            }
            Msg end = session.History.Count > 0 ? session.History[session.History.Count - 1] : null;
            if (found != null && !running && end != null && end.Role == "assistant" && (end.ToolCalls == null || end.ToolCalls.Count == 0) && !RunCoach.IsQuestion(end.Text)) found = PlanBlock.Settled(found);
            session.Todos = found ?? new List<TodoItem>();
            todo.SetItems(running ? new List<TodoItem>(session.Todos) : Open(session.Todos));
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
                if (!a.Picture || a.Image != null || a.Video) { r.Add(a); continue; }
                string err;
                ImageData img = a.Path != null ? ToolKit.LoadImage(a.Path, out err) : null;
                if (img == null) { if (a.Path == null) lost++; else gone.Add(a.Name); continue; }
                Attachment c = new Attachment();
                c.Path = a.Path; c.Name = a.Name; c.Size = a.Size; c.Folder = a.Folder; c.Preview = a.Preview; c.Image = img;
                r.Add(c);
            }
            return r;
        }

        List<Msg> Transcript(int end)
        {
            List<Msg> l = new List<Msg>();
            Msg said = null, reply = null;
            for (int k = 0; k < end && k < chat.Items.Count; k++)
            {
                ChatItem it = chat.Items[k];
                string t = (it.Text ?? "").Trim();
                if (it.Kind == ChatKind.User && !it.Queued)
                {
                    if (it.Attachments != null)
                        foreach (Attachment f in it.Attachments) t += (t.Length > 0 ? "\n" : "") + "[Attached: " + (f.Path ?? f.Name) + "]";
                    if (t.Length == 0) continue;
                    if (it.MidRun && said != null) { said.Text += "\n\n" + t; continue; }
                    said = new Msg("user", t);
                    said.Turn = it.Turn;
                    reply = null;
                    l.Add(said);
                }
                else if (it.Kind == ChatKind.Assistant && t.Length > 0 && said != null)
                {
                    if (reply != null) { reply.Text += "\n\n" + t; continue; }
                    reply = new Msg("assistant", t);
                    reply.Turn = said.Turn;
                    l.Add(reply);
                }
            }
            return l;
        }

        bool Resend(ChatItem user, string text, bool retry)
        {
            if (running) return false;
            int i = chat.Items.IndexOf(user);
            if (i < 0) return true;
            int turn = user.Turn;
            bool rebuild = Summarized(turn);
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
            if (rebuild) session.Rebuild(Transcript(i));
            RemoveItems(i, chat.Items.Count);
            int cut = session.History.Count;
            for (int k = 0; k < session.History.Count; k++) if (session.History[k].Turn >= turn || session.History[k].Turn == 0) { cut = k; break; }
            if (cut < session.History.Count)
            {
                foreach (Msg m in session.History.GetRange(cut, session.History.Count - cut))
                { if (m.Plan != null) todos = true; if (m.ToolCalls != null) foreach (ToolCall c in m.ToolCalls) if (c.Name == "todo_write") todos = true; }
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
            ReadAloud.Stop(this);
            int i = chat.Items.IndexOf(user);
            if (i < 0) return;
            int others = 0;
            foreach (ChatItem it in chat.Items) if (it != user && it.Kind == ChatKind.User && !it.MidRun) others++;
            if (others == 0)
            {
                if (chatFile != null && File.Exists(chatFile)) ConfirmAndDelete(chatFile);
                else if (Alert.Confirm(FindForm(), th, "Delete this message?\n\nIt\u2019s the only one, so the chat is cleared.", Program.AppName, "Delete", true))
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
                if (m.Turn == turn) { if (m.Plan != null) todos = true; if (m.ToolCalls != null) foreach (ToolCall c in m.ToolCalls) if (c.Name == "todo_write") todos = true; }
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
            bool saved = chatFile != null && File.Exists(chatFile);
            if (saved)
            {
                m.Items.Add(Menus.Item("Rename chat...", false, delegate { if (RenameRequested != null) RenameRequested(this, EventArgs.Empty); }));
                m.Items.Add(Menus.Item("Delete chat", false, delegate { if (DeleteRequested != null) DeleteRequested(this, EventArgs.Empty); }));
            }
            if (chat.Items.Count > 0) m.Items.Add(Menus.Item("Copy the conversation", false, delegate { try { string t = chat.Transcript(); if (t.Length > 0) CopyBoard.SetText(t); } catch { } }));
            if (session.UserTurns() > 0) m.Items.Add(Menus.Item("Save it with all steps...", false, delegate { BeginInvoke(new Action(SaveWithSteps)); }));
            if (session.UserTurns() >= 2) m.Items.Add(Menus.Item("Compact the conversation", false, delegate { CompactNow(); }));
            if (running && session.UserTurns() >= 2) m.Items[m.Items.Count - 1].Enabled = false;
            if (chat.Items.Count == 0 && !running) m.Items.Add(Menus.Item("Temporary chat", temporary, delegate { ToggleTemporary(); }));
            else if (temporary) m.Items.Add(Menus.Item("Keep this chat", false, delegate { KeepTemporary(); }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Menus.Item("Show thinking", settings.AiShowThinking, delegate { settings.AiShowThinking = !settings.AiShowThinking; settings.Save(); }));
            m.Items.Add(Menus.Item("Send the notes selection with messages", settings.AiSendContext, delegate { settings.AiSendContext = !settings.AiSendContext; settings.Save(); if (ContextToggled != null) ContextToggled(this, EventArgs.Empty); }));
            MainForm own = FindForm() as MainForm;
            if (own != null) m.Items.Add(Menus.Item("Small window on top", own.Pinned, delegate { BeginInvoke(new Action(delegate { own.Pin(!own.Pinned); })); }));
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
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Menus.Item("Keyboard shortcuts", false, delegate { BeginInvoke(new Action(delegate { using (ShortcutList d = new ShortcutList(th, settings.QuickKey.Length > 0 ? QuickEntry.Name(settings.QuickKey) : "")) d.ShowDialog(FindForm()); })); }));
            m.Items.Add(Menus.Item("Settings", false, delegate { host.ShowSettings(); }));
            m.Closed += delegate { Menus.Drop(this, m); };
            Menus.Drop(m, bMore, bMore.ClientRectangle, UI.S(2), true);
        }

        void SaveWithSteps()
        {
            string name = ChatTitle.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, ' ');
            name = System.Text.RegularExpressions.Regex.Replace(name, @"\s+", " ").Trim(' ', '.');
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.FileName = (name.Length == 0 ? "Chat" : name.Length > 80 ? name.Substring(0, 80).Trim() : name) + ".md";
                d.DefaultExt = "md";
                d.Filter = "Markdown files|*.md|Text files|*.txt|All files|*.*";
                string down = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                if (Directory.Exists(down)) d.InitialDirectory = down;
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(d.FileName, ChatExport.Text(ChatTitle, modelChip.AccessibleDescription ?? "", new List<string>(session.Archive), new List<Msg>(session.History)), new UTF8Encoding(false));
                    chat.ShowTip("Saved as " + Path.GetFileName(d.FileName) + ".");
                }
                catch (Exception ex) { Alert.Show(FindForm(), th, "Mingent could not save the chat: " + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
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
                ? (chat.Items.Count == 0 ? "Temporary chat is on: this chat won\u2019t be saved and memory stays off. Click to turn it off." : "Temporary chat: not saved. Click to keep it or end it.")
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
                    cutOff = false;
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
            ToolStripMenuItem keep = Menus.Choice("Keep this chat", "Saves it to your chats", false, delegate { KeepTemporary(); });
            keep.Enabled = !running;
            m.Items.Add(keep);
            m.Items.Add(Menus.Choice("End it", "Starts a new chat", false, delegate { NewChat(); }));
            m.Closed += delegate { Menus.Drop(this, m); };
            Menus.Drop(m, bTemp, bTemp.ClientRectangle, UI.S(2), true);
        }

        void KeepTemporary()
        {
            if (!temporary || running) return;
            temporary = false;
            if (chatFile == null && chat.Items.Count > 0)
            {
                string first = "";
                foreach (ChatItem it in chat.Items) if (it.Kind == ChatKind.User) { first = it.Text; break; }
                string from = tempPictures;
                NewChatFile(first);
                if (from != null) TakePictures(from);
            }
            SaveChat();
            NotesChanged();
            UpdateTemporaryUi();
            Invalidate();
            Changed();
            if (!saveTrouble) Notice("Saved to your chats. Memory is back on for new messages.", 0);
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
                case "/skill":
                    composer.Text = "";
                    NewSkill();
                    return true;
                case "/schedule":
                    composer.Text = "";
                    host.ShowScheduled();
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
            string left = chatFile;
            ClearView(true, false);
            host.TurnTo(left, null);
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
            ToolStripMenuItem c = Menus.Choice("Compact now", can ? "Summarizes the older messages" : running ? "Possible once the agent is done" : "Nothing older to summarize yet", false, delegate { CompactNow(); });
            c.Enabled = can;
            m.Items.Add(c);
            ToolStripMenuItem n = Menus.Choice("New chat", "Starts with an empty context", false, delegate { NewChat(); });
            m.Items.Add(n);
            m.Items.Add(Menus.Hint("When it is full, older messages are summarized.", th));
            m.Closed += delegate { Menus.Drop(this, m); };
            Menus.Drop(m, composer, composer.MeterAt, UI.S(2), false);
            composer.Invalidate();
        }

        void CompactNow()
        {
            if (running) { Notice("The agent is working. Wait until it finishes, or stop it first.", 1); return; }
            if (session.UserTurns() < 2) { Notice("There\u2019s nothing older to summarize yet.", 0); return; }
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
            composer.Prompt = "Compacting the chat. A message you send now goes out when it\u2019s done";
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
                    string heard = localModel ? Engine.Instance.News() : null;
                    if (heard != null) ui.Notice(heard, 1);
                    AgentConfig cfg = new AgentConfig();
                    cfg.Backend = be;
                    cfg.Model = m;
                    cfg.ContextTokens = m.Context > 0 ? m.Context : (m.Cloud ? 200000 : 32768);
                    cfg.MaxOutput = m.Cloud ? (m.MaxOutput > 0 ? Math.Min(m.MaxOutput, 64000) : 32000) : Math.Max(2048, Math.Min(16384, cfg.ContextTokens / 3));
                    ui.Model(m);
                    ui.Phase("Compacting the conversation");
                    did = sess.Compact(cfg, ui, ct, sess.FrozenSystem, true);
                    if (!did && !ct.IsCancelled && sess.CompactError != null) error = "The conversation couldn\u2019t be compacted: " + sess.CompactError;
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
            t.Name = "Mingent compact";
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
            else if (!did) Notice("There\u2019s nothing older to summarize yet.", 0);
            SaveChat();
            PerformLayout();
            FlushQueue(!stopped && afterStop.Count == 0);
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
            if (!running) RunAfterStop();
        }

        public void SettingsChanged()
        {
            session.Perms.WebGuard = settings.AiWebGuard;
            session.Perms.SetAutoAllows(settings.AutoAllowList);
            composer.AutoLevel = settings.AutoLevel;
            composer.Level = level;
            composer.MicVisible = settings.Dictation == "local" || settings.Dictation == "cloud";
            if (!composer.MicVisible) { StopHandsFree(); AbortDictation(); }
            ReadAloud.Configure(settings); PictureModels.Configure(settings);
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

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData == (Keys.Control | Keys.C) || keyData == (Keys.Control | Keys.Insert)) && chat.HasSelection && !chat.Focused)
            {
                TextBoxBase box = Control.FromHandle(msg.HWnd) as TextBoxBase;
                if ((box == null || box.SelectionLength == 0) && chat.CopySelection()) return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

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

    class ModelChip : WordChip
    {
        struct Named { public string Name, Level; public int State; }

        Named now = new Named { Name = "", Level = "" };
        string sub = "";
        readonly Drum names, levels;
        int zone;
        public event EventHandler LevelClicked, ZoneChanged;

        public ModelChip()
        {
            AccessibleName = "Model";
            names = new Drum(this, Turned);
            levels = new Drum(this, Turned);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { names.Dispose(); levels.Dispose(); }
            base.Dispose(disposing);
        }

        public override bool Settled { get { return names.Still && levels.Still; } }

        public bool Set(string name, string level, int state)
        {
            level = level ?? "";
            Named to = new Named { Name = name ?? "", Level = level, State = state };
            bool other = to.Name != now.Name || to.State != now.State, higher = level != sub, first = now.Name.Length == 0;
            if (!other && !higher) return false;
            now = to;
            sub = level;
            AccessibleDescription = now.Name;
            if (other) names.Turn(now, 1, !first); else names.Put(now);
            if (higher || first) levels.Turn(sub, 1, !first);
            return true;
        }

        const TextFormatFlags Bare = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding, Flat = Bare | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

        int Wide(string t) { return TextRenderer.MeasureText(t, Font, Size.Empty, Bare).Width; }
        float NameW(object o) { Named n = (Named)o; return Wide(n.Name) + UI.S(18) + (n.State == 2 ? UI.S(13) : 0); }
        float LevelW(object o) { string t = (string)o; return t.Length > 0 ? Wide(t) + UI.S(18) : 0; }

        public int PreferredWidth
        {
            get
            {
                float w = NameW(now) + LevelW(sub);
                return (int)Math.Ceiling(Settled ? w : Math.Max(w, Math.Max(names.Most(delegate(object o) { return NameW(o) + LevelW(((Named)o).Level); }), NameW(now) + levels.Most(LevelW))));
            }
        }

        void Place(float name, float level, out Rectangle n, out Rectangle v)
        {
            int a = (int)Math.Round(name), w = (int)Math.Round(level);
            if (w > 0 && a + w > Width && Width - w < UI.S(110)) w = 0;
            v = w == 0 ? Rectangle.Empty : new Rectangle(Width - w, 0, w, Height);
            a = Math.Min(a, Width - w);
            n = new Rectangle(Width - w - a, 0, a, Height);
        }

        public Rectangle Level { get { Rectangle n, v; Place(NameW(now), LevelW(sub), out n, out v); return v; } }

        public int Zone { get { return zone; } }

        void Over(int z)
        {
            if (z == zone) return;
            zone = z;
            glow.To(z == 0 ? null : z == 1 ? "name" : "level");
            if (z == 0) push.To(null);
            if (z != 0 && ZoneChanged != null) ZoneChanged(this, EventArgs.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Over(Level.Contains(e.Location) ? 2 : 1); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Over(0); }
        protected override void OnMouseDown(MouseEventArgs e) { Over(Level.Contains(e.Location) ? 2 : 1); base.OnMouseDown(e); if (e.Button == MouseButtons.Left) push.To(zone == 2 ? "level" : "name"); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); push.To(null); }

        protected override void OnClick(EventArgs e)
        {
            if (zone == 2) { if (LevelClicked != null) LevelClicked(this, e); }
            else base.OnClick(e);
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new PartsAccessible(this, AccParts); }

        List<AccPart> AccParts()
        {
            List<AccPart> l = new List<AccPart>();
            Rectangle v = Level;
            l.Add(new AccPart(new Rectangle(0, 0, v.IsEmpty ? Width : v.X, Height), "Model: " + now.Name, AccessibleRole.PushButton, delegate { base.OnClick(EventArgs.Empty); }));
            if (!v.IsEmpty) l.Add(new AccPart(v, sub, AccessibleRole.PushButton, delegate { if (LevelClicked != null) LevelClicked(this, EventArgs.Empty); }));
            return l;
        }

        void Title(Graphics g, Named l, int right, Color ground, float d, float k)
        {
            int left = Math.Max(0, right - (int)Math.Round(NameW(l))), x = left + UI.S(9), dot = UI.S(7), y = Lines(d);
            float a = k * (1 - Math.Abs(d));
            if (right - left <= UI.S(17)) return;
            if (l.State == 2) { Glyphs.Dot(g, new Rectangle(x, (Height - dot) / 2 + y, dot, dot), Theme.Blend(ground, th.Error, a), dot); x += UI.S(13); }
            TextRenderer.DrawText(g, l.Name, Font, new Rectangle(x, y, Math.Max(0, right - UI.S(8) - x), Height), Theme.Blend(ground, th.Fore, a), Settled ? Flat : Flat | TextFormatFlags.PreserveGraphicsClipping);
        }

        void Word(Graphics g, string t, Color ground, float d, float k)
        {
            int w = (int)Math.Round(LevelW(t));
            if (w == 0) return;
            Color c = th.HighContrast ? th.Fore : Theme.Blend(th.ChromeDim, th.Fore, glow["level"]);
            TextRenderer.DrawText(g, t, Font, new Rectangle(Width - w + UI.S(9), Lines(d), w - UI.S(16), Height), Theme.Blend(ground, c, k * (1 - Math.Abs(d))), Settled ? Flat : Flat | TextFormatFlags.PreserveGraphicsClipping);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color ground = Ground(g, th.Chrome), under = Theme.Blend(ground, th.ButtonHover, glow["name"]), below = Theme.Blend(ground, th.ButtonHover, glow["level"]);
            Rectangle n, v;
            Place(names.Still ? NameW(now) : names.Size(NameW, true), levels.Still ? LevelW(sub) : levels.Size(LevelW, true), out n, out v);
            Glyphs.Hover(g, th, th.ButtonHover, new Rectangle(n.X, 0, n.Width - 1, Height - 1), UI.S(8), glow["name"], push["name"]);
            if (!v.IsEmpty) Glyphs.Hover(g, th, th.ButtonHover, new Rectangle(v.X, 0, v.Width - 1, Height - 1), UI.S(8), glow["level"], push["level"]);
            if (Settled)
            {
                Title(g, now, n.Right, under, 0, 1);
                if (!v.IsEmpty) Word(g, sub, below, 0, 1);
                return;
            }
            Drum.Slices(g, ClientRectangle, Band, delegate(float k)
            {
                if (names.Still) Title(g, now, n.Right, under, 0, k);
                else names.Paint(delegate(object o, float d) { Named l = (Named)o; Title(g, l, Width - (int)Math.Round(LevelW(l.Level)), under, d, k); });
                if (levels.Still) { if (!v.IsEmpty) Word(g, sub, below, 0, k); }
                else levels.Paint(delegate(object o, float d) { Word(g, (string)o, below, d, k); });
            });
        }
    }

    class StepPicker : Control
    {
        readonly Theme th;
        readonly List<string> names, tips;
        readonly ThemedTip tip = new ThemedTip();
        readonly Glows glow;
        int at, hot = -1;
        public event Action<int> Picked;
        const TextFormatFlags Flat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

        public StepPicker(Theme th, string title, List<string> names, List<string> tips, int at)
        {
            this.th = th;
            this.names = names;
            this.tips = tips;
            this.at = at;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = title;
            AccessibleName = title;
            AccessibleDescription = names[at];
            Font = UI.Font;
            BackColor = th.MenuBack;
            tip.Th = th;
            glow = Glows.Hover(this);
        }

        int TitleW { get { return TextRenderer.MeasureText(Text, Font, Size.Empty, Flat).Width + UI.S(32); } }

        int StepW(int i) { return TextRenderer.MeasureText(names[i], Font, Size.Empty, Flat).Width + UI.S(18); }

        public int PreferredWidth { get { int w = TitleW + UI.S(12); for (int i = 0; i < names.Count; i++) w += StepW(i); return w; } }

        Rectangle StepRect(int i)
        {
            int x = TitleW;
            for (int k = 0; k < i; k++) x += StepW(k);
            return new Rectangle(x, (Height - UI.S(28)) / 2, StepW(i), UI.S(28));
        }

        int StepAt(Point p)
        {
            for (int i = 0; i < names.Count; i++) if (StepRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(th.MenuBack);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(UI.S(20), 0, TitleW - UI.S(32), Height), th.MenuFore, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            Rectangle a = StepRect(0), b = StepRect(names.Count - 1);
            Glyphs.FillRound(g, Theme.Blend(th.MenuBack, th.MenuFore, th.Dark ? 0.07 : 0.05), Rectangle.FromLTRB(a.Left, a.Top, b.Right, b.Bottom), UI.S(8));
            for (int i = 0; i < names.Count; i++)
            {
                Rectangle r = StepRect(i);
                if (i == at) Glyphs.FillRound(g, th.Accent, Rectangle.Inflate(r, -UI.S(2), -UI.S(2)), UI.S(6));
                else Glyphs.Hover(g, null, Theme.Blend(th.MenuBack, th.MenuFore, 0.12), Rectangle.Inflate(r, -UI.S(2), -UI.S(2)), UI.S(6), glow[names[i]]);
                TextRenderer.DrawText(g, names[i], Font, r, i == at ? (th.HighContrast ? SystemColors.HighlightText : th.Dark ? Color.Black : Color.White) : th.MenuFore, Flat);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = StepAt(e.Location);
            if (i == hot) return;
            hot = i;
            glow.To(i < 0 ? null : names[i]);
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            tip.SetToolTip(this, i >= 0 ? tips[i] : null);
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = -1; glow.To(null); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int i = StepAt(e.Location);
            if (i < 0 || e.Button != MouseButtons.Left) return;
            at = i;
            AccessibleDescription = names[i];
            Invalidate();
            if (Picked != null) Picked(i);
        }

        protected override void Dispose(bool disposing) { if (disposing) { tip.Dispose(); glow.Dispose(); } base.Dispose(disposing); }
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
        string lang = "en";

        public string Lang
        {
            get { return lang; }
            set { if (value == lang) return; lang = value; Invalidate(); }
        }

        List<TodoItem> items = new List<TodoItem>();
        bool expanded = true, hover, closed;
        int scroll, room = int.MaxValue;
        Theme th = Theme.Light(Color.SteelBlue);
        public event EventHandler Toggled;
        public event EventHandler Picked;

        public bool Closed
        {
            get { return closed; }
            set { if (closed == value) return; closed = value; if (value) expanded = false; Invalidate(); }
        }

        public TodoStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Font = UI.Font;
            Cursor = Cursors.Hand;
            glow = Glows.Hover(this);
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
            Visible = items.Count > 0;
            if (closed) expanded = expanded && Same(old, items);
            else expanded = !allDone;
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

        int RowH { get { return UI.S(30); } }
        int HeadH { get { return UI.S(42); } }
        int Foot { get { return UI.S(8); } }

        int Rows { get { return Math.Min(items.Count, Math.Max(3, (room - HeadH - Foot) / RowH)); } }

        bool Scrollable { get { return expanded && items.Count > Rows; } }

        public int PreferredHeight { get { return HeadH + (expanded ? Rows * RowH + Foot : 0); } }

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

        Grip grip;

        Grip Bar
        {
            get
            {
                if (grip == null) grip = new Grip(this, delegate { return new Rectangle(Width - UI.S(13), HeadH + UI.S(2), UI.S(12), Math.Max(0, Rows * RowH - UI.S(4))); }, delegate { return Scrollable ? items.Count - Rows : 0; }, delegate { return Rows; }, delegate { return scroll; }, delegate(int y) { scroll = y; ClampScroll(); });
                return grip;
            }
        }

        bool pulled;

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = glow.On = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = glow.On = false; Bar.Leave(); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pulled = Bar.Down(e); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Bar.Move(e); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Bar.Up(); }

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
            if (pulled) { pulled = false; return; }
            expanded = !expanded;
            closed = !expanded;
            if (Picked != null) Picked(this, EventArgs.Empty);
            if (expanded) ShowFocus();
            if (Toggled != null) Toggled(this, EventArgs.Empty);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Backdrop.Behind(g, this, th);
            Rectangle box = new Rectangle(0, 0, Width, Height);
            float lit = th.HighContrast ? 0 : glow.Value;
            Color top = Theme.Blend(th.InputTop, th.Fore, 0.03 * lit), low = Theme.Blend(th.InputBack, th.Fore, 0.03 * lit);
            Relief.Fill(g, box, UI.S(16), top, low, th.HighContrast ? (hover ? SystemColors.Highlight : th.Border) : th.Edge, th.Shine);
            int done = 0, x = UI.S(50), mark = UI.S(19), end = Width - UI.S(19);
            TodoItem active = Current(items);
            foreach (TodoItem t in items) if (t.Status == "completed") done++;
            string count = Lang == "en" ? done + " of " + items.Count : done + "/" + items.Count;
            const TextFormatFlags row = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            Progress(g, new Rectangle(mark, (HeadH - UI.S(16)) / 2, UI.S(16), UI.S(16)), items.Count == 0 ? 0 : done / (float)items.Count);
            Glyphs.Chevron(g, new Rectangle(end - UI.S(14), 0, UI.S(14), HeadH), th.ChromeFore, UI.S(4), expanded);
            int right = end - UI.S(26), cw = TextRenderer.MeasureText(g, count, Font, Size.Empty, row & ~TextFormatFlags.EndEllipsis).Width;
            TextRenderer.DrawText(g, count, Font, new Rectangle(right - cw, 0, cw + UI.S(2), HeadH), th.ChromeDim, row);
            right -= cw + UI.S(16);
            using (Font semi = Fonts.Semibold(Font.Size))
                TextRenderer.DrawText(g, !expanded && active != null ? active.Content : Phrases.Get(Lang, Phrases.Steps).Split(new[] { "  " }, StringSplitOptions.None)[0].TrimEnd(':'), expanded ? semi : Font, new Rectangle(x, 0, Math.Max(UI.S(20), right - x), HeadH), th.Fore, row);
            if (!expanded) return;
            int rows = Rows, y = HeadH, wide = Math.Max(UI.S(20), end - x - (items.Count > rows ? UI.S(8) : 0));
            for (int i = scroll; i < items.Count && i < scroll + rows; i++)
            {
                TodoItem t = items[i];
                bool now = t.Status == "in_progress";
                Glyphs.StepMark(g, new Rectangle(mark, y + (RowH - UI.S(16)) / 2, UI.S(16), UI.S(16)), t.Status == "completed" ? 2 : now ? 1 : 0, th);
                TextRenderer.DrawText(g, t.Content, Font, new Rectangle(x, y, wide, RowH), now ? th.Fore : t.Status == "completed" ? th.ChromeDim : Theme.Blend(th.InputBack, th.Fore, 0.8), row);
                y += RowH;
            }
            Bar.Paint(g, th, true);
        }

        void Progress(Graphics g, Rectangle r, float part)
        {
            System.Drawing.Drawing2D.SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float w = Math.Max(1.6f, 2f * UI.Scale);
            RectangleF c = new RectangleF(r.X + w / 2, r.Y + w / 2, r.Width - w - 1, r.Height - w - 1);
            using (Pen p = new Pen(Theme.Blend(th.InputBack, th.Fore, 0.18), w)) g.DrawEllipse(p, c);
            if (part > 0)
                using (Pen p = new Pen(th.HighContrast ? th.Fore : th.Good, w))
                {
                    p.StartCap = p.EndCap = part < 1 ? System.Drawing.Drawing2D.LineCap.Round : System.Drawing.Drawing2D.LineCap.Flat;
                    g.DrawArc(p, c.X, c.Y, c.Width, c.Height, -90, 360 * Math.Min(1, part));
                }
            g.SmoothingMode = was;
        }

        readonly Glows glow;

        protected override void Dispose(bool disposing)
        {
            if (disposing) { glow.Dispose(); if (grip != null) grip.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
