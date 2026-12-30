using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace MinGent
{
    partial class AgentSession
    {
        LlmRequest lastAsked;
        AgentConfig lastCfg;
        DateTime runFrom = DateTime.UtcNow;

        public Action<int, string, bool> SideSaid;

        void KeepAsked(AgentConfig cfg, LlmRequest req)
        {
            if (IsHelper || FinalTurn) return;
            lock (inboxGate) { lastAsked = req; lastCfg = cfg; }
        }

        static bool Pressing(InboxNote n) { return !n.Held && !n.Answering && !(n.Said != null && n.Settled); }

        bool CanAnswerBeside(string text)
        {
            return !IsHelper && SideSaid != null && stepCt != null && !stepCt.IsCancelled && lastAsked != null && lastCfg != null && lastCfg.Backend != null && lastCfg.Model != null && ModelEntry.IsCloud(lastCfg.Model.Provider) && !Net.Offline && !StopWords.Says(text);
        }

        void AnswerBeside(InboxNote n)
        {
            LlmRequest was = lastAsked;
            AgentConfig cfg = lastCfg;
            List<TodoItem> list = new List<TodoItem>(Todos ?? new List<TodoItem>());
            n.Answering = true;
            n.Stop = new CancelToken();
            CancelToken stop = n.Stop, run = stepRun;
            if (run != null) run.Register(stop.Cancel);
            Thread t = new Thread(delegate ()
            {
                bool settled = false;
                string said = null;
                using (Timer late = new Timer(delegate { stop.Cancel(); }, null, 40000, Timeout.Infinite))
                    try { said = Beside(n, was, cfg, list, stop, out settled); }
                    catch (Exception) { }
                Action<int, string, bool> end = SideSaid;
                if (end != null) end(n.Id, "", true);
                if (run != null) run.Unregister(stop.Cancel);
                lock (inboxGate)
                {
                    if (n.Stop != stop) return;
                    n.Answering = false;
                    if (!string.IsNullOrEmpty(said)) { n.Said = said; n.Settled = settled; }
                }
            });
            t.IsBackground = true;
            t.Name = "Mingent reply";
            t.Start();
        }

        string Beside(InboxNote n, LlmRequest was, AgentConfig cfg, List<TodoItem> list, CancelToken stop, out bool settled)
        {
            LlmRequest q = new LlmRequest { System = was.System, Tools = was.Tools, Session = was.Session, ShowThinking = was.ShowThinking, MaxTokens = Math.Min(was.MaxTokens, 6000) };
            q.Effort = cfg.Model.Provider == "anthropic" || (cfg.Model.Id ?? "").StartsWith("anthropic/", StringComparison.OrdinalIgnoreCase) ? was.Effort : QuickEffort(cfg.Model);
            q.Messages = new List<Msg>(was.Messages);
            TodoItem now = list.Find(delegate(TodoItem i) { return i.Status == "in_progress"; });
            int done = list.FindAll(delegate(TodoItem i) { return i.Status == "completed"; }).Count, minutes = (int)Math.Round((DateTime.UtcNow - runFrom).TotalMinutes);
            StringBuilder sb = new StringBuilder("[MinGent] The user has just written this while you are in the middle of the work:\n").Append(n.Text).Append("\n\nThis is a quick reply beside the work, which goes on by itself. ");
            if (now != null) sb.Append("Right now you are at \"").Append(now.Content).Append("\", ").Append(done).Append(" of ").Append(list.Count).Append(" steps are done. ");
            sb.Append("The work has taken ").Append(minutes < 1 ? "less than a minute" : minutes == 1 ? "a minute" : minutes + " minutes").Append(" so far. Reply in the language of their message, in one to three plain sentences: the answer if it is a question, what you will change if it is a wish. Say only what you know from this conversation. No tool calls and no plan. Begin with a line that holds one word only: ANSWER if the work stays as it is, CHANGE if it has to change.");
            q.Messages.Add(new Msg("user", sb.ToString()) { Hidden = true });
            SideSink sink = new SideSink(delegate(string more)
            {
                lock (inboxGate) if (n.Held || !inbox.Contains(n) || stop.IsCancelled) { stop.Cancel(); return; }
                Action<int, string, bool> say = SideSaid;
                if (say != null) say(n.Id, more, false);
            });
            LlmResult r = cfg.Backend.Stream(q, sink, stop);
            settled = sink.Settled;
            string said = sink.End().Trim();
            return r.Error == null || said.Length > 20 ? said : null;
        }

        void AwaitReplies(CancelToken ct)
        {
            DateTime until = DateTime.UtcNow.AddSeconds(25);
            while (!ct.IsCancelled && DateTime.UtcNow < until)
            {
                lock (inboxGate) if (!inbox.Exists(delegate(InboxNote n) { return n.Answering; })) return;
                Thread.Sleep(80);
            }
        }

        static string Told(InboxNote n)
        {
            return n.Said == null ? n.Text : n.Text + "\n(You have replied to this already, beside the work, and the user has read it: \"" + n.Said + "\" Don't answer it again" + (n.Settled ? ".)" : ", but do what you said there.)");
        }

        void SettleReplies()
        {
            List<InboxNote> l;
            lock (inboxGate)
            {
                l = inbox.FindAll(delegate(InboxNote n) { return n.Said != null; });
                foreach (InboxNote n in l) inbox.Remove(n);
            }
            foreach (InboxNote n in l)
            {
                History.Add(new Msg("user", n.Text));
                History.Add(new Msg("assistant", n.Said));
            }
        }

        sealed class SideSink : IStreamSink
        {
            readonly Action<string> say;
            readonly StringBuilder all = new StringBuilder(), head = new StringBuilder();
            bool begun;
            public bool Settled, Any;

            public SideSink(Action<string> say) { this.say = say; }

            public void OnText(string delta)
            {
                if (string.IsNullOrEmpty(delta)) return;
                if (begun) { Add(delta); return; }
                head.Append(delta);
                string h = head.ToString().TrimStart();
                int nl = h.IndexOf('\n');
                if (nl < 0 && h.Length < 14) return;
                Open(h);
            }

            void Open(string h)
            {
                begun = true;
                string first = h.TrimStart('*', '#', ' ', '[', '"');
                foreach (string word in new[] { "ANSWER", "CHANGE" })
                {
                    if (!first.StartsWith(word, StringComparison.OrdinalIgnoreCase) || first.Length > word.Length && char.IsLetter(first[word.Length])) continue;
                    Settled = word == "ANSWER";
                    h = first.Substring(word.Length).TrimStart('*', ':', '.', ']', '"', '-', ' ', '\r', '\n');
                    break;
                }
                Add(h);
            }

            void Add(string more)
            {
                if (all.Length == 0) more = more.TrimStart();
                if (more.Length == 0) return;
                all.Append(more);
                Any = true;
                say(more);
            }

            public string End() { if (!begun && head.ToString().Trim().Length > 0) Open(head.ToString().TrimStart()); return all.ToString(); }

            public void OnReasoning(string delta) { }
            public void OnToolProgress(string name, int chars, string head) { }
            public void OnPromptProgress(int done, int total, int cached) { }
            public void OnStatus(string text) { }
        }
    }
}
