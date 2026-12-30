using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class StepList
    {
        const string Key = "todo";
        static readonly HashSet<string> Work = new HashSet<string>(StringComparer.Ordinal) { "model_3d", "run_code", "run_command", "write_file", "edit_file", "read_file", "design", "web_search", "web_fetch", "office", "pdf", "chart", "image", "edit_media", "query_data", "move_files", "delegate", "browser", "app", "watch_video", "list_directory", "search_text" };

        public static Dictionary<string, object> With(string tool, Dictionary<string, object> schema)
        {
            Dictionary<string, object> had = Json.Obj(schema, "properties");
            if (!Work.Contains(tool ?? "") || had == null || had.ContainsKey(Key)) return schema;
            Dictionary<string, object> all = new Dictionary<string, object>(had);
            all[Key] = Json.O("type", "integer", "description", "Number of the checklist item this is for");
            Dictionary<string, object> s = new Dictionary<string, object>(schema);
            s["properties"] = all;
            return s;
        }

        public static void Read(List<ToolCall> calls)
        {
            foreach (ToolCall c in calls)
            {
                object v;
                if (!Work.Contains(c.Name ?? "") || c.Args == null || !c.Args.TryGetValue(Key, out v)) continue;
                double n;
                if (v is double) n = (double)v; else if (!double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) n = 0;
                c.Args.Remove(Key);
                c.Item = n >= 1 && n <= 40 ? (int)n : 0;
            }
        }

        public static List<TodoItem> Moved(List<TodoItem> items, int at)
        {
            if (items == null || at < 1 || at > items.Count) return null;
            List<TodoItem> l = new List<TodoItem>();
            bool any = false;
            for (int i = 0; i < items.Count; i++)
            {
                string now = i + 1 < at ? "completed" : i + 1 == at ? "in_progress" : items[i].Status == "in_progress" ? "pending" : items[i].Status;
                any |= now != items[i].Status;
                l.Add(new TodoItem { Content = items[i].Content, Status = now });
            }
            return any ? l : null;
        }
    }

    static class PlanBlock
    {
        public const string Fence = "```plan";
        static readonly string[] Opens = { "```plan", "```todo", "```checklist" };
        static readonly Regex Block = new Regex(@"(?:^|\n)[ \t]*```(?:plan|todos?|checklist)[ \t]*\r?\n(.*?)(?:\n[ \t]*```[ \t]*(?=\r?\n|$)|$)", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Line = new Regex(@"^\s*(?:[-*+]\s+|\d+[.)]\s+)?(?:\[\s*([^\]\s]?)\s*\]\s*)?(.+?)\s*$", RegexOptions.CultureInvariant);

        public static string Take(ref string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("```", StringComparison.Ordinal) < 0) return null;
            MatchCollection found = Block.Matches(text);
            if (found.Count == 0 || Parse(found[found.Count - 1].Groups[1].Value) == null) return null;
            string last = found[found.Count - 1].Groups[1].Value.Trim('\r', '\n');
            text = Regex.Replace(Block.Replace(text, "\n"), @"\n{3,}", "\n\n").Trim();
            return last;
        }

        public static List<TodoItem> Parse(string block)
        {
            if (block == null) return null;
            List<TodoItem> items = new List<TodoItem>();
            foreach (string line in block.Split('\n'))
            {
                Match m = Line.Match(line.TrimEnd('\r'));
                if (!m.Success || items.Count >= 40) continue;
                string mark = m.Groups[1].Value;
                TodoItem t = new TodoItem();
                t.Content = m.Groups[2].Value;
                t.Status = mark.Length == 0 ? "pending" : "xX\u2713\u2714\u2705".IndexOf(mark, StringComparison.Ordinal) >= 0 ? "completed" : ">~*/=.\u2192\u25b6\u25ba\u2026\u25cf\u25d0".IndexOf(mark, StringComparison.Ordinal) >= 0 ? "in_progress" : "pending";
                items.Add(t);
            }
            return items.Count > 0 ? TodoTool.OneAtATime(items) : null;
        }

        public static string With(string text, string plan)
        {
            return plan == null ? text : (string.IsNullOrEmpty(text) ? "" : text.TrimEnd() + "\n\n") + Fence + "\n" + plan + "\n```";
        }

        public static List<TodoItem> Settled(List<TodoItem> items)
        {
            List<TodoItem> l = new List<TodoItem>();
            if (items == null) return l;
            foreach (TodoItem t in items)
            {
                if (t.Status == "pending") return new List<TodoItem>();
                TodoItem done = new TodoItem();
                done.Content = t.Content;
                done.Status = "completed";
                l.Add(done);
            }
            return l;
        }

        public static string Show(List<TodoItem> items)
        {
            StringBuilder sb = new StringBuilder();
            foreach (TodoItem t in items) sb.Append(sb.Length > 0 ? "\n" : "").Append(t.Status == "completed" ? "[x] " : t.Status == "in_progress" ? "[>] " : "[ ] ").Append(t.Content);
            return sb.ToString();
        }

        public class Hider
        {
            string held = "";
            bool inside;

            public string Add(string d)
            {
                held += d;
                StringBuilder go = new StringBuilder();
                while (true)
                {
                    if (inside)
                    {
                        int end = held.IndexOf("\n```", StringComparison.Ordinal);
                        if (end < 0) { if (held.Length > 8) held = held.Substring(held.Length - 8); return go.ToString(); }
                        held = held.Substring(end + 4).TrimStart('\r', '\n');
                        inside = false;
                        continue;
                    }
                    int at = -1, len = 0;
                    foreach (string o in Opens)
                    {
                        int i = held.IndexOf(o, StringComparison.OrdinalIgnoreCase);
                        if (i >= 0 && (at < 0 || i < at)) { at = i; len = o.Length; }
                    }
                    if (at >= 0)
                    {
                        if (held.Length <= at + len) { go.Append(held, 0, at); held = held.Substring(at); return go.ToString(); }
                        if (char.IsLetterOrDigit(held[at + len]) && held[at + len] != 's') { go.Append(held, 0, at + len); held = held.Substring(at + len); continue; }
                        go.Append(held.Substring(0, at).TrimEnd('\n', '\r', ' '));
                        held = held.Substring(at + len);
                        inside = true;
                        continue;
                    }
                    int keep = 0;
                    foreach (string o in Opens)
                        for (int k = Math.Min(o.Length - 1, held.Length); k > keep; k--)
                            if (string.Compare(held, held.Length - k, o, 0, k, StringComparison.OrdinalIgnoreCase) == 0) { keep = k; break; }
                    go.Append(held, 0, held.Length - keep);
                    held = held.Substring(held.Length - keep);
                    return go.ToString();
                }
            }

            public string End()
            {
                string rest = inside ? "" : held;
                held = "";
                inside = false;
                return rest;
            }
        }
    }
}
