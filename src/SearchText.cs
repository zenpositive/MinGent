using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MinGent
{
    sealed class Hunt
    {
        readonly Regex rx;
        readonly string[] words;
        readonly bool whole;
        readonly StringComparison how;

        public Hunt(string query, bool regex, bool cs, Regex rx)
        {
            this.rx = rx;
            how = cs ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            List<string> l = regex ? Needed(query) : new List<string> { query };
            if (l != null && (cs || l.TrueForAll(Plain))) words = l.ToArray();
            whole = words == null && !(regex && Regex.IsMatch(query, @"[\^$]|\(\?|\\[AzZG]"));
        }

        static bool Plain(string s)
        {
            foreach (char c in s) if (c > 126) return false;
            return true;
        }

        static List<string> Needed(string q)
        {
            List<string> all = new List<string>();
            string best = "", run = "";
            Action end = delegate { if (run.Length > best.Length) best = run; run = ""; };
            for (int i = 0; i < q.Length; i++)
            {
                char c = q[i];
                if (c == '\\')
                {
                    if (++i >= q.Length) return null;
                    if (char.IsLetterOrDigit(q[i])) end(); else run += q[i];
                }
                else if (c == '|') { end(); if (best.Length < 2) return null; all.Add(best); best = ""; }
                else if (c == '(' || c == ')' || c == '[') return null;
                else if (c == '.' || c == '^' || c == '$') end();
                else if (c == '+') end();
                else if (c == '*' || c == '?' || c == '{' && i + 1 < q.Length && char.IsDigit(q[i + 1]))
                {
                    if (run.Length > 0) run = run.Substring(0, run.Length - 1);
                    end();
                    if (c == '{') while (i < q.Length && q[i] != '}') i++;
                }
                else run += c;
            }
            end();
            if (best.Length < 2) return null;
            all.Add(best);
            return all;
        }

        public bool May(string text)
        {
            if (words != null)
            {
                foreach (string w in words) if (text.IndexOf(w, how) >= 0) return true;
                return false;
            }
            if (whole)
            {
                try { return rx.IsMatch(text); }
                catch (RegexMatchTimeoutException) { }
            }
            for (int at = 0; at <= text.Length; )
            {
                int to = text.IndexOf('\n', at);
                if (to < 0) to = text.Length;
                int end = to > at && text[to - 1] == '\r' ? to - 1 : to;
                try { if (rx.Match(text, at, end - at).Success) return true; }
                catch (RegexMatchTimeoutException) { return true; }
                at = to + 1;
            }
            return false;
        }
    }

    class SearchTextTool : AgentTool
    {
        public override string Name { get { return "search_text"; } }
        public override string Description { get { return "Search inside files below a folder (default: the workspace) and in open tabs. Matches are listed by file, as line: text. PDF, Word, Excel and other documents are searched too. Plain text, any case, unless you set regex or case_sensitive."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> output = P("string", "files: only the files and how many matches each has");
                output["enum"] = Json.A("lines", "files");
                return Obj("query", P("string", ""), true,
                           "path", P("string", "Folder or file"), false,
                           "regex", P("boolean", ""), false,
                           "case_sensitive", P("boolean", ""), false,
                           "file_pattern", P("string", "Only files with such a name, like *.py"), false,
                           "context", P("integer", "Lines around each match, up to 5"), false,
                           "output", output, false,
                           "offset", P("integer", "Skip this many results"), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { return "Search the files for “" + Trunc(S(a, "query"), 40) + "”"; }
        static string Trunc(string s, int n) { s = s ?? ""; return s.Length > n ? s.Substring(0, n) + "…" : s; }

        class Find
        {
            public Regex Rx;
            public Hunt Hunt;
            public int Context, Skip, Limit, Seen, Hits, More, Total;
            public bool FileList, Case, Foreign;
            public string Plain, Note;
            public StringBuilder Out = new StringBuilder();
        }

        class Round
        {
            public readonly List<Find> Asks = new List<Find>();
            public readonly List<string> Left = new List<string>();
            public int Files, Cloud, Late;
            public bool Cut;
            public DateTime Until;
        }

        static Regex Make(string q, bool cs)
        {
            return new Regex(q, (cs ? RegexOptions.None : RegexOptions.IgnoreCase) | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string q = S(a, "query");
            if (string.IsNullOrEmpty(q)) return ToolOutcome.Fail("query is required");
            bool isRegex = B(a, "regex", false), cs = B(a, "case_sensitive", false);
            int context = Math.Max(0, Math.Min(5, I(a, "context", 0))), skip = Math.Max(0, I(a, "offset", 0));
            bool fileList = string.Equals((S(a, "output") ?? "").Trim(), "files", StringComparison.OrdinalIgnoreCase);
            string note = "";
            Regex rx = null;
            if (isRegex)
            {
                try { rx = Make(q, cs); }
                catch (Exception ex) { note = "(\"" + q + "\" is not a valid regular expression (" + ex.Message.Split('\n')[0] + "), so it was searched as plain text.) "; isRegex = false; }
            }
            if (rx == null) rx = Make(Regex.Escape(q), cs);
            string fp = S(a, "file_pattern");
            Regex nameRx = null;
            if (!string.IsNullOrEmpty(fp)) { try { nameRx = ToolKit.Glob(fp, true); } catch { } }
            string p = S(a, "path"), err = null;
            string root = string.IsNullOrEmpty(p) ? ctx.Workspace : AgentPaths.Resolve(p, ctx.Workspace, out err);
            if (root == null) return ToolOutcome.Fail(err);
            if (!File.Exists(root) && !Directory.Exists(root))
                return ToolOutcome.Fail("not found: " + root + "." + PathHelp.Describe(PathHelp.Similar(root, ctx.Workspace, ctx.Ct, true), ctx.Workspace));
            Round round = new Round();
            Action<Regex, string, bool, bool, string> ask = delegate(Regex r, string words, bool pattern, bool exact, string told)
            {
                Find f = new Find();
                f.Rx = r;
                f.Hunt = new Hunt(words, pattern, exact, r);
                f.Plain = pattern ? null : words;
                f.Case = exact;
                f.Context = context;
                f.Skip = skip;
                f.FileList = fileList;
                f.Limit = fileList ? 200 : context == 0 ? 120 : Math.Max(20, 120 / (1 + context));
                f.Note = told;
                round.Asks.Add(f);
            };
            ask(rx, q, isRegex, cs, "");
            if (!isRegex && LooksLikeRegex(q))
            {
                Regex r2 = null;
                try { r2 = Make(q, cs); } catch { }
                if (r2 != null) ask(r2, q, true, cs, "(No plain-text matches, so \"" + q + "\" was searched as a regular expression.) ");
            }
            if (cs) ask(Make(isRegex ? q : Regex.Escape(q), false), q, isRegex, false, "(No case-sensitive matches; these ignore case.) ");
            SearchAll(ctx, root, round, nameRx, fileList ? 20000 : skip + 5000);
            Find st = round.Asks.Find(delegate(Find f) { return f.Total > 0; }) ?? round.Asks[0];
            note += st.Note;
            string where = ToolKit.Where(root, ctx.Workspace), left = Leftover(ctx, round);
            if (st.Total == 0)
            {
                string tip = isRegex ? "" : q.Trim().IndexOf(' ') > 0 ? " Try a shorter query, such as one distinctive word." : nameRx != null ? " Try without file_pattern." : "";
                return ToolOutcome.Ok("No matches for \"" + q + "\" in " + round.Files + (round.Files == 1 ? " file under " : " files under ") + where + "." + (left.Length > 0 ? left : tip), "No matches");
            }
            string found = st.Total + (st.Total == 1 ? " match" : " matches") + (fileList ? " in " + st.Seen + (st.Seen == 1 ? " file" : " files") : "");
            string head = note + found;
            if (st.Hits == 0) head += " under " + where + "; offset " + skip + " is past the last one.\n";
            else if (skip == 0 && st.More > 0 && !fileList && context == 0) head += " (first " + st.Hits + " shown) under " + where + ":\n";
            else if (skip > 0 || st.More > 0) head += " under " + where + "; showing " + (skip + 1) + "-" + (skip + st.Hits) + (st.More > 0 ? ", offset=" + (skip + st.Hits) + " shows the next ones" : "") + ":\n";
            else head += " under " + where + ":\n";
            ToolOutcome o = ToolOutcome.Ok(head + st.Out.ToString() + (left.Length > 0 ? left.TrimStart() + "\n" : ""), st.Total + " matches");
            o.Untrusted = AgentPaths.Foreign(root) || st.Foreign;
            return o;
        }

        static string Leftover(ToolContext ctx, Round round)
        {
            StringBuilder sb = new StringBuilder();
            List<string> fresh = round.Left;
            if (ctx.Session != null)
                lock (ctx.Session.Nudged) fresh = round.Left.FindAll(delegate(string x) { return ctx.Session.Nudged.Add("unsearched " + x); });
            if (fresh.Count > 0) sb.Append(" Not searched completely: ").Append(string.Join(", ", fresh.GetRange(0, Math.Min(8, fresh.Count)).ToArray())).Append(fresh.Count > 8 ? " and " + (fresh.Count - 8) + " more" : "").Append('.');
            if (round.Cloud > 0) sb.Append(' ').Append(round.Cloud).Append(round.Cloud == 1 ? " file is only in the cloud and was not searched." : " files are only in the cloud and were not searched.");
            if (round.Late > 0) sb.Append(" It took too long, so ").Append(round.Late).Append(round.Late == 1 ? " file was" : " files were").Append(" left out: a narrower path or file_pattern gets to them.");
            else if (round.Cut) sb.Append(" There are more files than one search goes through, so some were left out: a narrower path or file_pattern gets to them.");
            return sb.ToString();
        }

        static bool LooksLikeRegex(string q)
        {
            return q.IndexOf('|') >= 0 || q.Contains(".*") || q.Contains(".+") || q.StartsWith("^") || q.EndsWith("$") || q.Contains("[") || q.Contains("(?") ||
                   Regex.IsMatch(q, @"\\[swdbSWDB.()\[\]{}*+?^$|/\\-]");
        }

        static void Tell(Round round, string label, string text, bool paged, bool foreign, int cap)
        {
            foreach (Find f in round.Asks)
            {
                if (f.Total >= cap || !f.Hunt.May(text)) continue;
                int was = f.Total;
                Scan(label, text, f, paged);
                if (foreign && f.Total > was) f.Foreign = true;
            }
        }

        static string About(FileInfo f, string label) { return label + " (" + ModelCatalog.Size(f.Length) + ")"; }

        static void Big(ToolContext ctx, FileInfo f, string label, Round round, int cap)
        {
            long far = 0;
            bool over = false;
            int n = round.Asks.Count;
            int[] hits = new int[n];
            string bad = BigText.Blocks(f.FullName, ctx.Ct, delegate(string text, long line, long done)
            {
                far = done;
                for (int i = 0; i < n; i++) if (round.Asks[i].Total < cap) hits[i] += Piece(label, text, line, round.Asks[i], hits[i] == 0);
                over = DateTime.UtcNow > round.Until;
                return !over && round.Asks[0].Total < cap;
            });
            if (bad != null) { if (bad.IndexOf("binary", StringComparison.Ordinal) < 0) round.Left.Add(About(f, label) + ": " + bad); return; }
            round.Files++;
            if (over) round.Left.Add(About(f, label) + ": only its first " + ModelCatalog.Size(far));
            for (int i = 0; i < n; i++)
            {
                Find st = round.Asks[i];
                if (!st.FileList || hits[i] == 0) continue;
                st.Seen++;
                if (st.Seen <= st.Skip) continue;
                if (st.Hits >= st.Limit) { st.More++; continue; }
                st.Hits++;
                st.Out.Append(label).Append(" (").Append(hits[i]).Append(hits[i] == 1 ? " match)\n" : " matches)\n");
            }
        }

        static int Piece(string label, string text, long line, Find st, bool first)
        {
            int count = 0, at = 0, seen = 0;
            long now = line;
            while (at < text.Length)
            {
                int hit = -1, from, to;
                if (st.Plain != null)
                {
                    hit = text.IndexOf(st.Plain, at, st.Case ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
                    if (hit < 0) break;
                    from = hit == 0 ? 0 : text.LastIndexOf('\n', hit - 1) + 1;
                    to = text.IndexOf('\n', hit);
                    if (to < 0) to = text.Length;
                }
                else
                {
                    from = at;
                    to = text.IndexOf('\n', at);
                    if (to < 0) to = text.Length;
                    bool m;
                    try { m = st.Rx.IsMatch(text.Substring(from, to - from).TrimEnd('\r')); } catch (RegexMatchTimeoutException) { m = false; }
                    if (!m) { at = to + 1; continue; }
                    hit = from;
                }
                for (int i = seen; i < from; i++) if (text[i] == '\n') now++;
                seen = from;
                at = to + 1;
                count++;
                st.Total++;
                if (st.FileList) continue;
                st.Seen++;
                if (st.Seen <= st.Skip) continue;
                if (st.Hits >= st.Limit) { st.More++; continue; }
                st.Hits++;
                if (first) { if (st.Out.Length > 0) st.Out.Append('\n'); st.Out.Append(label).Append('\n'); first = false; }
                else if (st.Context > 0) st.Out.Append("--\n");
                int start = from, end = to, above = 0;
                for (int k = 0; k < st.Context && start > 0; k++) { start = start < 2 ? 0 : text.LastIndexOf('\n', start - 2) + 1; above++; }
                for (int k = 0; k < st.Context && end < text.Length; k++) { int e = end + 1 < text.Length ? text.IndexOf('\n', end + 1) : -1; end = e < 0 ? text.Length : e; }
                if (to - from > 4000) Line(st.Out, now, "..." + text.Substring(Math.Max(from, hit - 100), Math.Min(to, hit + 140) - Math.Max(from, hit - 100)), ':');
                else
                {
                    string[] l = text.Substring(start, end - start).Split('\n');
                    for (int k = 0; k < l.Length; k++) if (k < l.Length - 1 || l[k].Length > 0 || k == above) Line(st.Out, now - above + k, st.Context == 0 ? l[k].Trim() : l[k].TrimEnd(), k == above ? ':' : '-');
                }
            }
            return count;
        }

        static bool Silent(string path) { return ToolKit.IsImagePath(path) || AudioFile.IsAudio(path) || NoText.IsMatch(path); }

        static string Small(string path)
        {
            try
            {
                using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1))
                {
                    long size = s.Length;
                    if (size > BigText.From) return null;
                    byte[] head = new byte[(int)Math.Min(size, 8192)];
                    int have = 0, n;
                    while (have < head.Length && (n = s.Read(head, have, head.Length - have)) > 0) have += n;
                    if (ToolKit.LooksBinary(head)) return null;
                    byte[] all = head;
                    if (size > have)
                    {
                        all = new byte[(int)size];
                        Buffer.BlockCopy(head, 0, all, 0, have);
                        while (have < all.Length && (n = s.Read(all, have, all.Length - have)) > 0) have += n;
                    }
                    if (have < all.Length) Array.Resize(ref all, have);
                    int enc;
                    bool stray;
                    string text = Document.Decode(all, out enc, out stray);
                    return stray && enc <= 1 ? StrayBytes.Read(all, enc == 1 ? 3 : 0) ?? text : text;
                }
            }
            catch (Exception) { return null; }
        }

        static void Texts(ToolContext ctx, List<FileInfo> files, string root, Round round, int cap)
        {
            DateTime began = DateTime.UtcNow, end = began.AddSeconds(60);
            ParallelOptions busy = new ParallelOptions();
            busy.MaxDegreeOfParallelism = Math.Max(2, Math.Min(8, Environment.ProcessorCount));
            for (int from = 0, to; from < files.Count; from = to)
            {
                if (ctx.Ct.IsCancelled || round.Asks[0].Total >= cap) return;
                if (DateTime.UtcNow > end) { round.Late += files.Count - from; return; }
                long sum = 0;
                for (to = from; to < files.Count && to - from < 400 && sum < 32L * 1024 * 1024; to++) sum += files[to].Length;
                if ((DateTime.UtcNow - began).TotalMilliseconds > 600) ctx.Ui.Phase("Searching, " + from.ToString("N0", CultureInfo.InvariantCulture) + " of " + files.Count.ToString("N0", CultureInfo.InvariantCulture) + " files done");
                int start = from;
                string[] text = new string[to - from];
                bool[] read = new bool[to - from];
                Parallel.For(0, to - from, busy, delegate(int i)
                {
                    if (ctx.Ct.IsCancelled) return;
                    string t = Small(files[start + i].FullName);
                    if (t == null) return;
                    read[i] = true;
                    foreach (Find f in round.Asks) if (f.Total < cap && f.Hunt.May(t)) { text[i] = t; break; }
                });
                for (int i = 0; i < text.Length; i++)
                {
                    if (read[i]) round.Files++;
                    if (text[i] == null) continue;
                    Tell(round, ToolKit.Rel(files[from + i].FullName, root), text[i], false, false, cap);
                    if (round.Asks[0].Total >= cap) return;
                }
            }
        }

        static void Documents(ToolContext ctx, List<FileInfo> files, string root, Round round, int cap)
        {
            int hands = Math.Max(1, Math.Min(4, Environment.ProcessorCount - 1));
            for (int from = 0, to; from < files.Count; from = to)
            {
                if (ctx.Ct.IsCancelled || round.Asks[0].Total >= cap) return;
                to = from + 1;
                FileInfo first = files[from];
                string label = ToolKit.Rel(first.FullName, root);
                if (DateTime.UtcNow > round.Until) { round.Left.Add(About(first, label)); continue; }
                ctx.Ui.Phase("Searching in " + ReadFileTool.Short(first.FullName));
                if (!DocText.IsDocument(first.FullName)) { Big(ctx, first, label, round, cap); continue; }
                long sum = first.Length;
                while (to < files.Count && to - from < hands * 2 && sum + files[to].Length < 48L * 1024 * 1024 && DocText.IsDocument(files[to].FullName)) sum += files[to++].Length;
                int start = from;
                DocInfo[] doc = new DocInfo[to - from];
                string[] bad = new string[to - from];
                ParallelOptions busy = new ParallelOptions();
                busy.MaxDegreeOfParallelism = hands;
                Parallel.For(0, doc.Length, busy, delegate(int i)
                {
                    if (ctx.Ct.IsCancelled || i > 0 && DateTime.UtcNow > round.Until) return;
                    doc[i] = DocText.Read(files[start + i].FullName, ctx.Ct, out bad[i]);
                });
                for (int i = 0; i < doc.Length; i++)
                {
                    FileInfo f = files[from + i];
                    string name = ToolKit.Rel(f.FullName, root), about = About(f, name);
                    if (doc[i] == null) { round.Left.Add(about + (bad[i] == null ? "" : ": " + bad[i])); continue; }
                    round.Files++;
                    Tell(round, name, doc[i].Text, doc[i].Kind == "PDF", true, cap);
                    List<int> seen = doc[i].Pictured;
                    if (doc[i].NoText) round.Left.Add(about + ": it has no text, probably scanned");
                    else if (seen.Count > 0 && (doc[i].Pages < 7 || seen.Count * 2 >= doc[i].Pages)) round.Left.Add(about + ": page" + (seen.Count > 1 ? "s " : " ") + ReadFileTool.Spans(seen) + (seen.Count > 1 ? " are" : " is") + " mostly a picture");
                    else if (doc[i].Cut) round.Left.Add(about + ": only its first " + DocText.MaxChars.ToString("N0", CultureInfo.InvariantCulture) + " characters");
                }
            }
        }

        static void SearchAll(ToolContext ctx, string root, Round round, Regex nameRx, int cap)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TabInfo tab in ctx.Editor.Tabs(true))
            {
                bool under = tab.Path == null || AgentPaths.IsInside(tab.Path, root) || string.Equals(tab.Path, root, StringComparison.OrdinalIgnoreCase);
                if (!under) continue;
                if (nameRx != null && !nameRx.IsMatch(System.IO.Path.GetFileName(tab.Path ?? tab.Title))) continue;
                if (tab.Path != null) seen.Add(tab.Path);
                if (tab.TooLarge) continue;
                Tell(round, tab.Path != null ? ToolKit.Rel(tab.Path, root) : tab.Title, tab.Text ?? "", false, false, cap);
            }
            List<FileInfo> now = new List<FileInfo>(), later = new List<FileInfo>(), big = new List<FileInfo>();
            if (File.Exists(root))
            {
                if (seen.Contains(root)) return;
                FileInfo one = new FileInfo(root);
                round.Until = DateTime.UtcNow.AddSeconds(120);
                if (DocText.IsDocument(root) || one.Length > BigText.From) later.Add(one); else now.Add(one);
                Texts(ctx, now, ctx.Workspace, round, cap);
                Documents(ctx, later, ctx.Workspace, round, cap);
                if (later.Count > 0) ctx.Ui.Phase("");
                return;
            }
            const int cloud = 0x401000;
            round.Cut = !ToolKit.Walk(root, delegate(FileInfo f)
            {
                string path = f.FullName;
                if (Silent(path) || seen.Contains(path) || nameRx != null && !nameRx.IsMatch(f.Name) || AgentPaths.Sensitive(path) != null) return true;
                try
                {
                    if (((int)f.Attributes & cloud) != 0) round.Cloud++;
                    else (DocText.IsDocument(path) ? later : f.Length > 2 * 1024 * 1024 ? big : now).Add(f);
                }
                catch (Exception) { }
                return true;
            }, ctx.Ct, 200000, 20);
            Texts(ctx, now, root, round, cap);
            round.Until = DateTime.UtcNow.AddSeconds(25);
            Comparison<FileInfo> size = delegate(FileInfo x, FileInfo y) { return x.Length.CompareTo(y.Length); };
            later.Sort(size);
            big.Sort(size);
            Documents(ctx, later, root, round, cap);
            Documents(ctx, big, root, round, cap);
            ctx.Ui.Phase("");
        }

        static readonly Regex NoText = new Regex(@"\.(mp4|mov|mkv|avi|webm|wmv|m4v|zip|7z|rar|gz|bz2|xz|tar|cab|msi|exe|dll|pdb|lib|obj|iso|img|vhdx?|vmdk|bin|dat|db|sqlite3?|mdb|accdb|pst|ost|psd|ai|indd|blend|fbx|glb|stl|3mf|step|gguf|safetensors|onnx|pt|ttf|otf|woff2?|jar|apk|class|pyc|heic|raw|cr2|nef|dng|tiff?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Page = new Regex(@"^--- Page (\d+) ---$", RegexOptions.CultureInvariant);

        static void Scan(string label, string text, Find st) { Scan(label, text, st, false); }

        static void Scan(string label, string text, Find st, bool paged)
        {
            string[] lines = Document.NormalizeNewlines(text).Split('\n');
            Dictionary<int, string> page = paged ? new Dictionary<int, string>() : null;
            string turn = "";
            List<int> shown = null;
            HashSet<int> hit = st.Context > 0 && !st.FileList ? new HashSet<int>() : null;
            int count = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                bool m;
                if (paged && lines[i].StartsWith("--- Page ", StringComparison.Ordinal)) { Match at = Page.Match(lines[i]); if (at.Success) { turn = "p. " + at.Groups[1].Value + ", "; continue; } }
                try { m = st.Rx.IsMatch(lines[i]); } catch (RegexMatchTimeoutException) { m = false; }
                if (!m) continue;
                if (paged) page[i] = turn;
                count++;
                st.Total++;
                if (st.FileList) continue;
                if (hit != null) hit.Add(i);
                st.Seen++;
                if (st.Seen <= st.Skip) continue;
                if (st.Hits >= st.Limit) { st.More++; continue; }
                if (shown == null) shown = new List<int>();
                shown.Add(i);
                st.Hits++;
            }
            if (count == 0) return;
            if (st.FileList)
            {
                st.Seen++;
                if (st.Seen <= st.Skip) return;
                if (st.Hits >= st.Limit) { st.More++; return; }
                st.Hits++;
                st.Out.Append(label).Append(" (").Append(count).Append(count == 1 ? " match)\n" : " matches)\n");
                return;
            }
            if (shown == null) return;
            if (st.Out.Length > 0) st.Out.Append('\n');
            st.Out.Append(label).Append('\n');
            if (hit == null)
            {
                foreach (int i in shown) { if (paged) st.Out.Append(page[i]); Line(st.Out, i + 1, lines[i].Trim(), ':'); }
                return;
            }
            int end = -1;
            foreach (int i in shown)
            {
                int from = Math.Max(0, i - st.Context), to = Math.Min(lines.Length - 1, i + st.Context);
                if (from <= end) from = end + 1;
                else if (end >= 0) st.Out.Append("--\n");
                for (int k = from; k <= to; k++) { if (paged && page.ContainsKey(k)) st.Out.Append(page[k]); Line(st.Out, k + 1, lines[k].TrimEnd(), hit.Contains(k) ? ':' : '-'); }
                end = Math.Max(end, to);
            }
        }

        static void Line(StringBuilder sb, long i, string l, char mark)
        {
            if (l.Length > 240) l = l.Substring(0, 240) + "...";
            sb.Append(i).Append(mark).Append(' ').Append(l).Append('\n');
        }
    }
}
