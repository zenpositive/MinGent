using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class ChatExport
    {
        const int Longest = 20000;

        static readonly Regex Key = new Regex(@"\b(?:sk-[A-Za-z0-9_-]{16,}|gh[opsur]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|xox[abeprs]-[A-Za-z0-9-]{10,}|AKIA[0-9A-Z]{16}|AIza[A-Za-z0-9_-]{30,}|hf_[A-Za-z0-9]{20,}|eyJ[A-Za-z0-9_-]{16,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,})", RegexOptions.CultureInvariant);
        static readonly Regex Packed = new Regex(@"[A-Za-z0-9+/]{600,}={0,2}", RegexOptions.CultureInvariant);

        public static string Text(string title, string model, List<string> earlier, List<Msg> history)
        {
            PermissionState hide = new PermissionState();
            StringBuilder b = new StringBuilder();
            b.Append("# ").Append(string.IsNullOrEmpty(title) ? "Chat" : title.Trim()).Append("\n\n");
            b.Append("Saved from Mingent ").Append(Updater.Current).Append(" on ").Append(DateTime.Now.ToString("d MMMM yyyy, HH:mm", CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(model)) b.Append(". Model: ").Append(model);
            b.Append(".\n\n");
            if (earlier != null && earlier.Count > 0)
            {
                b.Append("## Earlier part, shortened when the chat was compacted\n\n");
                foreach (string e in earlier) { hide.Learn(e); Fence(b, e); }
            }
            Dictionary<string, Msg> results = new Dictionary<string, Msg>(StringComparer.Ordinal);
            foreach (Msg m in history) if (m != null && m.Role == "tool" && m.ToolCallId != null) results[m.ToolCallId] = m;
            int step = 0;
            bool answering = false;
            foreach (Msg m in history)
            {
                if (m == null || m.Role == "tool") continue;
                string t = (m.Role == "user" && !m.Hidden ? m.Compact ?? m.Text : m.Text) ?? "";
                hide.Learn(t);
                if (m.Role == "user")
                {
                    if (m.Hidden) { b.Append("### Note from Mingent to the agent\n\n"); Fence(b, t); continue; }
                    b.Append("## You\n\n").Append(t.Trim()).Append("\n\n");
                    if (m.Images != null && m.Images.Count > 0) b.Append(m.Images.Count == 1 ? "(1 picture attached)\n\n" : "(" + m.Images.Count + " pictures attached)\n\n");
                    answering = false;
                    step = 0;
                    continue;
                }
                if (!answering) { b.Append("## Mingent\n\n"); answering = true; }
                if (!string.IsNullOrEmpty(m.Reasoning) && m.Reasoning.Trim().Length > 0) b.Append("### Thinking\n\n> ").Append(Cut(m.Reasoning.Trim()).Replace("\r", "").Replace("\n", "\n> ")).Append("\n\n");
                if (t.Trim().Length > 0 && t != "(thinking only)" && t != "(empty reply)") b.Append(t.Trim()).Append("\n\n");
                if (m.ToolCalls == null) continue;
                foreach (ToolCall c in m.ToolCalls)
                {
                    b.Append("### Step ").Append(++step).Append(": ").Append(c.Name).Append("\n\n");
                    hide.Learn(c.Arguments);
                    if (!string.IsNullOrEmpty(c.Arguments) && c.Arguments.Trim() != "{}") Fence(b, Said(c));
                    Msg r;
                    if (c.Id == null || !results.TryGetValue(c.Id, out r)) { b.Append("No result.\n\n"); continue; }
                    b.Append(r.ToolError ? "Failed:\n\n" : "Result:\n\n");
                    hide.Learn(r.Text);
                    Fence(b, r.Text);
                    if (r.Images != null && r.Images.Count > 0) b.Append(r.Images.Count == 1 ? "(1 picture)\n\n" : "(" + r.Images.Count + " pictures)\n\n");
                }
            }
            return Key.Replace(hide.Hide(b.ToString()), delegate(Match m) { return m.Value.Substring(0, 4) + "\u2026"; });
        }

        static string Said(ToolCall c)
        {
            Dictionary<string, object> a = c.Args;
            if (a == null) return c.Arguments;
            StringBuilder b = new StringBuilder();
            foreach (KeyValuePair<string, object> p in a)
            {
                string s = p.Value as string ?? Json.Write(p.Value);
                b.Append(p.Key).Append(':').Append(s.IndexOf('\n') >= 0 ? "\n" : " ").Append(s).Append('\n');
            }
            return b.ToString();
        }

        static string Cut(string s) { return s.Length <= Longest ? s : s.Substring(0, Longest) + "\n(" + (s.Length - Longest).ToString("N0", CultureInfo.InvariantCulture) + " more characters left out)"; }

        static void Fence(StringBuilder b, string text)
        {
            string t = Cut(Packed.Replace((text ?? "").Replace("\r", ""), delegate(Match m) { return "(" + m.Length.ToString("N0", CultureInfo.InvariantCulture) + " characters of data left out)"; })).TrimEnd('\n');
            int most = 2, run = 0;
            foreach (char c in t) { run = c == '`' ? run + 1 : 0; if (run > most) most = run; }
            string f = new string('`', most + 1);
            b.Append(f).Append("text\n").Append(t).Append('\n').Append(f).Append("\n\n");
        }
    }
}
