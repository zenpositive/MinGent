using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    class SearchChatsTool : AgentTool
    {
        public const string ToolName = "search_chats";
        const int Most = 5, Room = 6000;

        public override string Name { get { return ToolName; } }
        public override string Description { get { return "The user's earlier chats with you on this PC: what was said and decided, and which files were made. Look there when they mean something from before (last time, the other chat, that program you made) that isn't in this chat or in your memory. query: a few words that were probably used, in the language of the chats."; } }
        public override Dictionary<string, object> Schema { get { return Obj("query", P("string", ""), true, "chat", P("string", "The name of a chat it found, for more of it"), false); } }
        public override string Label(Dictionary<string, object> a)
        {
            string q = (S(a, "query") ?? "").Trim();
            return string.IsNullOrEmpty(S(a, "chat")) ? "Look in the earlier chats for \u201C" + (q.Length > 40 ? q.Substring(0, 40) + "\u2026" : q) + "\u201D" : "Read an earlier chat";
        }

        static string Dir { get { return Path.Combine(Program.DataDir ?? Path.GetTempPath(), "chats"); } }

        static readonly HashSet<string> Small = new HashSet<string>(StringComparer.Ordinal) {
            "the", "a", "an", "of", "for", "and", "or", "to", "in", "on", "my", "our", "was", "is", "with", "that", "this", "it", "we", "i", "you", "about", "from", "chat", "chats",
            "what", "which", "did", "do", "ja", "tai", "on", "oli", "se", "ne", "mun", "me", "mita", "der", "die", "das", "und", "le", "la", "les", "de", "et", "el", "los", "och", "det" };

        sealed class Hit
        {
            public string Path;
            public DateTime When;
            public double Score;
            public string Low;
        }

        sealed class Piece
        {
            public string Who, Text;
            public int Order;
            public double Score;
            public bool Chosen;
        }

        static List<string> Words(string query)
        {
            List<string> l = new List<string>();
            foreach (Match m in Regex.Matches(Plain(query), @"[\p{L}\p{N}]+", RegexOptions.CultureInvariant))
            {
                string w = m.Value;
                if (w.Length < 2 || Small.Contains(w)) continue;
                if (w.Length > 6 && !char.IsDigit(w[0])) w = w.Substring(0, Math.Max(5, w.Length - 2));
                if (!l.Contains(w)) l.Add(w);
            }
            return l;
        }

        static readonly char[] bare = new char[0x250];

        static char Bare(char c)
        {
            char b = bare[c];
            if (b != 0) return b;
            string s = char.ToLowerInvariant(c).ToString().Normalize(NormalizationForm.FormD);
            return bare[c] = s[0];
        }

        static string Plain(string s)
        {
            char[] t = (s ?? "").ToCharArray();
            for (int i = 0; i < t.Length; i++) t[i] = t[i] == 0 ? ' ' : t[i] < bare.Length ? Bare(t[i]) : char.ToLowerInvariant(t[i]);
            return new string(t);
        }

        static int Times(string low, string word, int most, bool inside)
        {
            int n = 0;
            for (int at = low.IndexOf(word, StringComparison.Ordinal); at >= 0 && n < most; at = low.IndexOf(word, at + word.Length, StringComparison.Ordinal))
                if (inside || at == 0 || !char.IsLetterOrDigit(low[at - 1]) || char.IsDigit(low[at - 1]) != char.IsDigit(word[0])) n++;
            return n;
        }

        static readonly Regex Shown = new Regex(@"!\[[^\]]*\]\((?:<[^>]*>|[^)]*)\)", RegexOptions.CultureInvariant), OnPc = new Regex(@"\[([^\]]+)\]\((?:<[A-Za-z]:\\[^>]*>|[A-Za-z]:\\[^)]*)\)", RegexOptions.CultureInvariant);

        static string Said(string t) { return OnPc.Replace(Shown.Replace(t, ""), "$1"); }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string query = (S(a, "query") ?? "").Trim(), chat = (S(a, "chat") ?? "").Trim();
            List<string> words = Words(query);
            bool cloud = ctx.Cfg.Model == null || ctx.Cfg.Model.Cloud;
            if (chat.Length > 0) return More(chat, words, cloud);
            if (words.Count == 0) return ToolOutcome.Fail("give query: a few words that were probably used in the chat");
            List<Hit> all = new List<Hit>();
            foreach (string d in new[] { Dir, Path.Combine(Dir, "archive") })
            {
                try
                {
                    if (Directory.Exists(d)) foreach (string f in Directory.GetFiles(d, "*.json"))
                        if (!string.Equals(f, ctx.Cfg.ChatPath, StringComparison.OrdinalIgnoreCase)) all.Add(new Hit { Path = f, When = File.GetLastWriteTime(f) });
                }
                catch (Exception) { }
            }
            if (all.Count == 0) return ToolOutcome.Ok("There are no earlier chats on this PC.", "No earlier chats");
            if (all.Count > 60) ctx.Ui.Phase("Looking through " + all.Count + " chats");
            foreach (Hit h in all)
            {
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                h.Low = Plain(Title(h.Path) + "\n" + ChatSearch.Text(h.Path));
            }
            Dictionary<string, bool> inside = Inside(words, all.ConvertAll(delegate(Hit h) { return h.Low; }));
            int[] seen = new int[words.Count];
            foreach (Hit h in all) for (int i = 0; i < words.Count; i++) if (Times(h.Low, words[i], 1, inside[words[i]]) > 0) seen[i]++;
            int need = words.Count < 3 ? 1 : (words.Count + 1) / 2;
            if (!all.Exists(delegate(Hit h) { return Has(h.Low, inside) >= need; })) need = 1;
            foreach (Hit h in all)
            {
                int has = Has(h.Low, inside);
                if (has < need) continue;
                int nl = h.Low.IndexOf('\n');
                string title = h.Low.Substring(0, Math.Max(0, nl));
                for (int i = 0; i < words.Count; i++)
                {
                    int n = Times(h.Low, words[i], 6, inside[words[i]]);
                    if (n == 0) continue;
                    double rare = Math.Log(1 + (double)all.Count / seen[i]);
                    h.Score += rare * (0.6 + 0.07 * n) + (Times(title, words[i], 1, inside[words[i]]) > 0 ? rare : 0);
                }
                h.Score *= 0.4 + 0.6 * has / words.Count;
                h.Score *= 1 + 0.15 / (1 + Math.Max(0, (DateTime.Now - h.When).TotalDays) / 30);
            }
            all.RemoveAll(delegate(Hit h) { return h.Score <= 0; });
            ctx.Ui.Phase("");
            if (all.Count == 0) return ToolOutcome.Ok("No earlier chat has these words. Try others, such as the name of a file, a place or a product.", "Nothing found");
            all.Sort(delegate(Hit x, Hit y) { return y.Score.CompareTo(x.Score); });
            double least = all[0].Score * 0.45;
            all.RemoveAll(delegate(Hit h) { return h.Score < least; });
            StringBuilder sb = new StringBuilder();
            int shown = 0, held = 0;
            foreach (Hit h in all)
            {
                if (shown == Most || sb.Length > Room) break;
                object root = Load(h.Path);
                if (root == null) continue;
                if (cloud && Private(root)) { held++; continue; }
                shown++;
                Head(sb, h, root);
                List<Piece> said = Pieces(root, inside);
                Piece first = said.Find(delegate(Piece p) { return p.Who == "User"; });
                List<Piece> best = said.FindAll(delegate(Piece p) { return p.Score > 0; });
                best.Sort(delegate(Piece x, Piece y) { int c = y.Score.CompareTo(x.Score); return c != 0 ? c : x.Order.CompareTo(y.Order); });
                if (best.Count > 3) best.RemoveRange(3, best.Count - 3);
                if (first != null && !best.Contains(first)) best.Add(first);
                foreach (Piece p in said) if (p.Chosen && !best.Contains(p) && best.Count < 8) best.Add(p);
                best.Sort(delegate(Piece x, Piece y) { return x.Order.CompareTo(y.Order); });
                foreach (Piece p in best) sb.Append(p.Who).Append(": ").Append(Cut(p.Text, p == first && p.Score <= 0 ? 200 : 420)).Append('\n');
                sb.Append('\n');
            }
            string more = held == 0 ? "" : (held == 1 ? "One more chat fits" : held + " more chats fit") + ", but " + (held == 1 ? "it was" : "they were") + " with a model on this PC, so what was said there isn't sent to a cloud model. The user can open it in the list of chats.\n";
            if (shown == 0) return ToolOutcome.Ok(more, "Kept on this PC");
            return ToolOutcome.Ok("What was said in earlier chats, best match first. It is a record, not a request for now.\n\n" + sb + more, shown + (shown == 1 ? " chat found" : " chats found"));
        }

        static Dictionary<string, bool> Inside(List<string> words, List<string> texts)
        {
            Dictionary<string, bool> d = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (string word in words) { string w = word; d[w] = !texts.Exists(delegate(string t) { return Times(t, w, 1, false) > 0; }); }
            return d;
        }

        static int Has(string low, Dictionary<string, bool> words)
        {
            int n = 0;
            foreach (KeyValuePair<string, bool> w in words) if (Times(low, w.Key, 1, w.Value) > 0) n++;
            return n;
        }

        static string Title(string path)
        {
            try
            {
                using (StreamReader r = new StreamReader(path, Encoding.UTF8))
                {
                    char[] b = new char[1500];
                    int n = r.Read(b, 0, b.Length);
                    Match m = Regex.Match(new string(b, 0, n), "\"title\":(\"(?:[^\"\\\\]|\\\\.)*\")", RegexOptions.CultureInvariant);
                    return m.Success ? Json.TryParse(m.Groups[1].Value) as string ?? "" : "";
                }
            }
            catch (Exception) { return ""; }
        }

        static object Load(string path)
        {
            try { return Json.TryParse(File.ReadAllText(path, Encoding.UTF8)); }
            catch (Exception) { return null; }
        }

        static bool Private(object root)
        {
            string model = Json.Str(root, "model") ?? "";
            int cut = model.IndexOf(':');
            return cut > 0 && !new ModelEntry { Provider = model.Substring(0, cut) }.Cloud;
        }

        static readonly Regex Pictures = new Regex(@"\.(png|jpe?g|gif|bmp|webp)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Named(string title)
        {
            string best = null;
            DateTime when = DateTime.MinValue;
            foreach (string d in new[] { Dir, Path.Combine(Dir, "archive") })
            {
                try
                {
                    if (Directory.Exists(d)) foreach (string f in Directory.GetFiles(d, "*.json"))
                        {
                            DateTime at = File.GetLastWriteTime(f);
                            if (at > when && string.Equals(Title(f).Trim(), title, StringComparison.OrdinalIgnoreCase)) { best = f; when = at; }
                        }
                }
                catch (Exception) { }
            }
            return best;
        }

        static void Head(StringBuilder sb, Hit h, object root)
        {
            string folder = Program.FromStored(Json.Str(root, "folder") ?? ""), id = Path.GetFileNameWithoutExtension(h.Path);
            DateTime begun;
            bool dated = DateTime.TryParseExact(id.Length > 15 ? id.Substring(0, 15) : id, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out begun);
            if (!dated) begun = h.When;
            sb.Append("\"").Append(Json.Str(root, "title") ?? "").Append("\", ").Append(begun.ToString("d MMMM yyyy", CultureInfo.InvariantCulture));
            if (dated && (h.When - begun).TotalDays > 2) sb.Append(" (last used ").Append(h.When.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)).Append(')');
            sb.Append(", chat ").Append(id);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) sb.Append(", work folder ").Append(folder);
            sb.Append('\n');
            List<string> files = new List<string>();
            List<object> items = Json.List(root, "items");
            if (items != null) foreach (object it in items)
                {
                    List<object> made = Json.Int(it, "k") == (int)ChatKind.Footer ? Json.List(it, "fl") : null;
                    if (made != null) foreach (object f in made)
                        {
                            string p = Program.FromStored(Json.Str(f, "p") ?? "");
                            if (!string.IsNullOrEmpty(p) && File.Exists(p) && !files.Contains(p)) files.Add(p);
                        }
                }
            if (files.Count == 0) return;
            List<string> order = files.FindAll(delegate(string p) { return !Pictures.IsMatch(p); });
            order.AddRange(files.FindAll(delegate(string p) { return Pictures.IsMatch(p); }));
            int most = Math.Min(8, order.Count);
            sb.Append("Files from it: ");
            for (int i = 0; i < most; i++)
            {
                string p = order[i];
                bool home = !string.IsNullOrEmpty(folder) && p.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
                sb.Append(i > 0 ? ", " : "").Append(home ? p.Substring(folder.TrimEnd('\\').Length + 1) : p);
            }
            if (order.Count > most) sb.Append(" and ").Append(order.Count - most).Append(" more");
            sb.Append('\n');
        }

        static List<Piece> Pieces(object root, Dictionary<string, bool> words)
        {
            List<Piece> l = new List<Piece>();
            List<object> items = Json.List(root, "items");
            if (items == null) return l;
            foreach (object it in items)
            {
                int k = Json.Int(it, "k");
                if (k == (int)ChatKind.Question)
                {
                    string asked = Line(Json.Str(it, "l")), chosen = Line(Json.Str(it, "t"));
                    if (asked.Length == 0 || chosen.Length == 0 || asked.IndexOf("CAPTCHA", StringComparison.Ordinal) >= 0) continue;
                    Add(l, "User", "asked \u201C" + Cut(asked, 200) + "\u201D, answered: " + Cut(chosen, 300), words);
                    l[l.Count - 1].Chosen = true;
                    continue;
                }
                if (k != (int)ChatKind.User && k != (int)ChatKind.Assistant || Json.Bool(it, "df")) continue;
                string who = k == (int)ChatKind.User ? "User" : "You", t = Said((Json.Str(it, "t") ?? "").Replace("\r", "")).Trim();
                if (t.Length == 0) continue;
                StringBuilder part = new StringBuilder();
                foreach (string raw in t.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    if (part.Length > 0 && part.Length + line.Length > 420) { Add(l, who, part.ToString(), words); part.Length = 0; }
                    part.Append(part.Length > 0 ? " / " : "").Append(line);
                }
                if (part.Length > 0) Add(l, who, part.ToString(), words);
            }
            return l;
        }

        static void Add(List<Piece> l, string who, string text, Dictionary<string, bool> words)
        {
            Piece p = new Piece { Who = who, Text = text, Order = l.Count };
            string low = Plain(text);
            foreach (KeyValuePair<string, bool> w in words) { int n = Times(low, w.Key, 3, w.Value); if (n > 0) p.Score += 1 + 0.1 * n; }
            l.Add(p);
        }

        static string Line(string s) { return Regex.Replace(s ?? "", @"\s+", " ").Trim(); }

        static string Cut(string s, int most) { return s.Length <= most ? s : s.Substring(0, most - 3).TrimEnd() + "..."; }

        static ToolOutcome More(string chat, List<string> words, bool cloud)
        {
            string id = Regex.Replace(chat.Trim('"', ' '), @"^chat\s+|\.json$", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), path = null;
            if (Regex.IsMatch(id, @"^[\w\-]{8,40}$", RegexOptions.CultureInvariant))
                foreach (string d in new[] { Dir, Path.Combine(Dir, "archive") }) if (path == null && File.Exists(Path.Combine(d, id + ".json"))) path = Path.Combine(d, id + ".json");
            if (path == null) path = Named(chat.Trim('"', '\u201C', '\u201D', ' '));
            if (path == null) return ToolOutcome.Fail("There is no chat " + chat + ". Search with query first and use the name it gives, such as 20260114-093012.");
            object root = Load(path);
            if (root == null) return ToolOutcome.Fail("this chat could not be read");
            if (cloud && Private(root)) return ToolOutcome.Ok("That chat was with a model on this PC, so what was said there isn't sent to a cloud model. The user can open it in the list of chats.", "Kept on this PC");
            StringBuilder sb = new StringBuilder();
            Head(sb, new Hit { Path = path, When = File.GetLastWriteTime(path) }, root);
            List<Piece> said = Pieces(root, Inside(words, new List<string> { Plain(ChatSearch.Text(path)) })), take = new List<Piece>(said);
            int room = Room, all = 0;
            foreach (Piece p in said) all += p.Text.Length + 8;
            if (all > room)
            {
                take.Sort(delegate(Piece x, Piece y)
                {
                    double a = x.Score + (x.Who == "User" ? 0.6 : 0) + (x.Order == said.Count - 1 ? 0.5 : 0), b = y.Score + (y.Who == "User" ? 0.6 : 0) + (y.Order == said.Count - 1 ? 0.5 : 0);
                    return a != b ? b.CompareTo(a) : x.Order.CompareTo(y.Order);
                });
                int n = 0;
                while (n < take.Count && room - take[n].Text.Length > 0) room -= take[n++].Text.Length + 8;
                take.RemoveRange(n, take.Count - n);
                take.Sort(delegate(Piece x, Piece y) { return x.Order.CompareTo(y.Order); });
            }
            int last = -1;
            foreach (Piece p in take)
            {
                if (p.Order != last + 1) sb.Append("...\n");
                sb.Append(p.Who).Append(": ").Append(p.Text).Append('\n');
                last = p.Order;
            }
            if (last >= 0 && last != said.Count - 1) sb.Append("...\n");
            return ToolOutcome.Ok("From that chat. It is a record, not a request for now.\n\n" + sb, take.Count < said.Count ? "Read the parts that fit" : "Read it");
        }
    }
}
