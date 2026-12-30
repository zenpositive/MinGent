using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    static class Passages
    {
        static readonly HashSet<string> Small = new HashSet<string>(StringComparer.Ordinal)
        {
            "the", "a", "an", "of", "to", "in", "on", "for", "and", "or", "is", "are", "was", "were", "be", "been", "it", "its", "this", "that", "these", "those", "with", "as", "at", "by", "from", "how", "what", "which", "who", "when", "where", "why", "do", "does", "did", "can", "could", "should", "would", "will", "i", "you", "we", "they", "my", "your", "our", "their", "there", "about", "into", "than", "then", "any", "all", "much", "many", "has", "have", "had", "not", "no", "if", "but", "so", "me", "find", "out", "get",
            "ja", "on", "ovat", "oli", "ei", "se", "ne", "ett\u00e4", "mit\u00e4", "mik\u00e4", "miss\u00e4", "milloin", "miten", "kuinka", "paljonko", "voi", "tai", "kun", "jos", "kuin", "my\u00f6s", "joka", "mist\u00e4",
            "der", "die", "das", "und", "oder", "ist", "sind", "wie", "was", "wo", "wann", "ein", "eine", "einen", "mit", "von", "zu", "auf", "f\u00fcr", "im", "den", "dem", "des", "nicht",
            "och", "att", "det", "som", "\u00e4r", "en", "ett", "f\u00f6r", "med", "av", "p\u00e5", "hur", "vad", "var", "n\u00e4r"
        };

        static readonly string[][] Alike =
        {
            new[] { "price", "cost", "costs", "pricing", "fee", "fees", "expensive", "cheap", "hinta", "hinnat", "maksaa", "maksu", "preis", "preise", "kostet", "kosten", "pris", "kostar" },
            new[] { "hours", "opening", "opens", "closes", "aukiolo", "aukioloajat", "avoinna", "\u00f6ffnungszeiten", "ge\u00f6ffnet", "\u00f6ppettider" },
            new[] { "phone", "telephone", "tel", "puhelin", "puhelinnumero", "telefon", "nummer" },
            new[] { "delivery", "shipping", "toimitus", "toimitusaika", "lieferung", "lieferzeit", "versand", "leverans" },
            new[] { "size", "dimensions", "width", "height", "length", "koko", "mitat", "gr\u00f6\u00dfe", "ma\u00dfe", "abmessungen", "storlek" },
            new[] { "weight", "weighs", "paino", "painaa", "gewicht", "vikt" },
            new[] { "released", "release", "launch", "launched", "julkaistu", "julkaisu", "erschienen", "ver\u00f6ffentlicht" },
            new[] { "requirements", "requires", "required", "vaatimukset", "vaatii", "voraussetzungen", "krav" },
            new[] { "version", "versions", "versio", "versiot", "fassung" }
        };

        static readonly Regex Money = new Regex(@"[$\u20ac\u00a3\u00a5]\s?\d|\d[\d.,\u00a0 ]*\s?(?:\u20ac|eur\b|usd\b|kr\b|\u00a3|\$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Clock = new Regex(@"\b\d{1,2}[:.]\d{2}\s?(?:[-\u2013]|to|bis|am\b|pm\b)|\b\d{1,2}\s?(?:am|pm)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Phone = new Regex(@"\+\d[\d\s()-]{7,}|\b0\d{1,4}[\s/-]?\d[\d\s-]{4,}", RegexOptions.CultureInvariant);
        static readonly Regex Numbered = new Regex(@"(?<![\w.])v?\d{1,4}\.\d+(?:\.\d+)*(?![\w%])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Counts = new Regex(@"\b(?:how (?:much|many|long|far|fast|loud|old)|limits?|max(?:imum)?|min(?:imum)?|percent(?:age)?|rate|amount|number of|temperature|speed|db|decibels?|raja\w*|enint\u00e4\u00e4n|v\u00e4hint\u00e4\u00e4n|montako|paljonko|kuinka (?:paljon|monta|pitk\u00e4)|m\u00e4\u00e4r\u00e4|prosent\w*|wie (?:viel|viele|lange|hoch)|grenzwert\w*|h\u00f6chstens|mindestens|hur (?:mycket|m\u00e5nga|l\u00e5ng)|gr\u00e4nsv\u00e4rde\w*)\b|%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Dated = new Regex(@"\b(?:19|20)\d{2}\b", RegexOptions.CultureInvariant);

        sealed class Term { public List<string> Keys = new List<string>(); public Regex Shape; public double Weight = 1; }

        static List<string> Words(string s)
        {
            List<string> l = new List<string>();
            foreach (Match m in Regex.Matches((s ?? "").ToLowerInvariant(), @"[\p{L}\p{M}]+(?:['\u2019][\p{L}]+)?|\d+(?:[.,]\d+)*")) l.Add(m.Value);
            return l;
        }

        static string Stem(string w) { return char.IsDigit(w[0]) || w.Length < 6 ? w : w.Substring(0, w.Length >= 8 ? 6 : 5); }

        static List<Term> Terms(string what)
        {
            List<Term> l = new List<Term>();
            HashSet<string> seen = new HashSet<string>();
            foreach (string w in Words(what))
            {
                if (Small.Contains(w) || w.Length < 2 && !char.IsDigit(w[0])) continue;
                Term t = new Term();
                int kind = Array.FindIndex(Alike, delegate(string[] a) { return Array.IndexOf(a, w) >= 0; });
                if (kind >= 0) { foreach (string a in Alike[kind]) t.Keys.Add(Stem(a)); t.Shape = kind == 0 ? Money : kind == 1 ? Clock : kind == 2 ? Phone : kind == 6 ? Dated : kind == 8 ? Numbered : null; }
                else t.Keys.Add(Stem(w));
                if (seen.Add(kind >= 0 ? "#" + kind : t.Keys[0])) l.Add(t);
            }
            return l;
        }

        static bool Hits(string word, string key)
        {
            if (word == key) return true;
            if (key.Length < 4 || char.IsDigit(key[0])) return false;
            return word.StartsWith(key, StringComparison.Ordinal) && (key.Length > 4 || word.Length - key.Length < 5) || key.Length >= 5 && word.Length > key.Length + 3 && word.IndexOf(key, StringComparison.Ordinal) > 2;
        }

        static int Count(List<string> words, Term t) { int n = 0; foreach (string w in words) foreach (string k in t.Keys) if (Hits(w, k)) { n++; break; } return n; }

        public static string Find(List<WebBlock> blocks, string what, int most, out int found) { return Find(blocks, what, most, 1, 0, out found); }

        public static string Find(List<WebBlock> blocks, string what, int most, int near, int least, out int found)
        {
            found = 0;
            List<Term> terms = Terms(what);
            if (terms.Count == 0 || blocks.Count == 0) return "";
            int n = blocks.Count;
            List<string>[] words = new List<string>[n];
            int[][] tf = new int[n][];
            int[] df = new int[terms.Count];
            double all = 0;
            for (int i = 0; i < n; i++)
            {
                words[i] = Words(blocks[i].Text);
                all += words[i].Count;
                tf[i] = new int[terms.Count];
                for (int k = 0; k < terms.Count; k++) if ((tf[i][k] = Count(words[i], terms[k])) > 0) df[k]++;
            }
            double mean = Math.Max(12, all / n);
            Dictionary<string, double[]> paths = new Dictionary<string, double[]>();
            double[] own = new double[n], score = new double[n];
            bool figures = Counts.IsMatch(what);
            for (int i = 0; i < n; i++)
            {
                WebBlock b = blocks[i];
                string at = (b.Path ?? "") + (b.Kind == 'h' ? " " + b.Text : "");
                double[] head;
                if (!paths.TryGetValue(at, out head))
                {
                    head = new double[terms.Count];
                    List<string> w = Words(Regex.Replace(at, @"\]\([^()]*\)", "]"));
                    for (int k = 0; k < terms.Count; k++) if (Count(w, terms[k]) > 0) head[k] = 1;
                    paths[at] = head;
                }
                double s = 0, seen = 0;
                for (int k = 0; k < terms.Count; k++)
                {
                    double idf = Math.Log(1 + (n - df[k] + .5) / (df[k] + .5)) + .15;
                    double f = tf[i][k];
                    double part = f > 0 ? idf * f * 2.2 / (f + 1.2 * (.35 + .65 * words[i].Count / mean)) : 0;
                    if (terms[k].Shape != null && terms[k].Shape.IsMatch(b.Text)) part = Math.Max(part, idf * .9) + idf * (f > 0 ? .8 : 0);
                    if (part > 0) seen++;
                    else if (head[k] > 0) { part = idf * .55; seen += .6; }
                    s += part;
                }
                own[i] = s * (.35 + .65 * seen / terms.Count);
                if (figures && own[i] > 0) { bool has = false; foreach (char c in b.Text) if (char.IsDigit(c)) { has = true; break; } own[i] *= has ? 1.3 : .7; }
                if (b.Kind == 'n') own[i] *= .3;
                if (Pic(b)) own[i] *= .35;
                if (b.Kind == 'h') own[i] *= .8;
            }
            for (int i = 0; i < n; i++) score[i] = own[i] + .18 * ((i > 0 ? own[i - 1] : 0) + (i + 1 < n ? own[i + 1] : 0));
            List<int> order = new List<int>();
            for (int i = 0; i < n; i++) if (own[i] > 0) order.Add(i);
            if (order.Count == 0) return "";
            order.Sort(delegate(int a, int b) { int c = score[b].CompareTo(score[a]); return c != 0 ? c : a.CompareTo(b); });
            double top = score[order[0]];
            SortedDictionary<int, string> pick = new SortedDictionary<int, string>();
            int used = 0;
            foreach (int i in order)
            {
                if (score[i] < top * .34 && used >= least || used > most * .92) break;
                if (!Take(blocks, i, terms, pick, ref used, most, words)) continue;
                found++;
                if (blocks[i].Kind == 'h') for (int k = i + 1; k < n && k <= i + 2 && blocks[k].Kind != 'h'; k++) Take(blocks, k, terms, pick, ref used, most, words);
                else if (blocks[i].Text.Length < 220)
                {
                    if (i > 0 && blocks[i - 1].Kind != 'h' && blocks[i - 1].Kind != 'n' && blocks[i - 1].Text.Length < 500 && !Pic(blocks[i - 1])) Take(blocks, i - 1, terms, pick, ref used, most, words);
                    for (int k = i + 1; k < n && k <= i + near && blocks[k].Kind != 'h' && blocks[k].Kind != 'n' && blocks[k].Text.Length < 700 && !Pic(blocks[k]); k++) Take(blocks, k, terms, pick, ref used, most, words);
                }
                else if (i + 1 < n && blocks[i].Text.EndsWith(":", StringComparison.Ordinal)) for (int k = i + 1; k < n && k < i + 9 && blocks[k].Kind != 'h'; k++) Take(blocks, k, terms, pick, ref used, most, words);
            }
            StringBuilder sb = new StringBuilder();
            string path = null;
            int last = -2;
            foreach (KeyValuePair<int, string> p in pick)
            {
                WebBlock b = blocks[p.Key];
                string at = b.Kind == 'h' ? (string.IsNullOrEmpty(b.Path) ? "" : b.Path + " > ") + b.Text : b.Path ?? "";
                if (at != path) { if (at.Length > 0) sb.Append(sb.Length > 0 ? "\n" : "").Append('[').Append(at.Length > 200 ? "..." + at.Substring(at.Length - 197) : at).Append("]\n"); else if (sb.Length > 0) sb.Append("...\n"); path = at; }
                else if (last != p.Key - 1) sb.Append("...\n");
                last = p.Key;
                if (b.Kind != 'h') sb.Append(p.Value).Append('\n');
            }
            return sb.ToString().TrimEnd();
        }

        static bool Pic(WebBlock b) { return b.Text.StartsWith("[picture:", StringComparison.Ordinal) && b.Text.IndexOf(']') > b.Text.Length - 3; }

        static bool Take(List<WebBlock> blocks, int i, List<Term> terms, SortedDictionary<int, string> pick, ref int used, int most, List<string>[] words)
        {
            if (pick.ContainsKey(i)) return false;
            WebBlock b = blocks[i];
            string t = b.Text;
            if (b.Kind == 't' && t.Length > 1400) t = Lines(t, terms, 2, 1400);
            else if (b.Kind == 'c' && t.Length > 2200) t = t.Substring(0, 2200) + "\n... (the code goes on)";
            else if (t.Length > 1500) t = t.IndexOf('\n') > 0 && t.IndexOf('\n') < 400 ? Lines(t, terms, 0, 1500) : Near(t, terms, 1300);
            if (used > 0 && used + t.Length > most * 1.15) return false;
            pick[i] = t;
            used += t.Length + 1;
            return true;
        }

        static string Lines(string t, List<Term> terms, int head, int most)
        {
            string[] l = t.Split('\n');
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < head && i < l.Length; i++) sb.Append(l[i]).Append('\n');
            int left = 0;
            for (int i = head; i < l.Length; i++)
            {
                List<string> w = Words(l[i]);
                bool hit = false;
                foreach (Term k in terms) if (Count(w, k) > 0) { hit = true; break; }
                if (hit && sb.Length < most) sb.Append(l[i].Length > 700 ? l[i].Substring(0, 700) + "..." : l[i]).Append('\n');
                else left++;
            }
            if (left > 0) sb.Append("(").Append(left).Append(left == 1 ? " more row left out)" : " more rows left out)");
            return sb.ToString().TrimEnd();
        }

        static string Near(string t, List<Term> terms, int most)
        {
            int best = 0, at = 0;
            for (int from = 0; from < t.Length; from += 200)
            {
                List<string> w = Words(t.Substring(from, Math.Min(most, t.Length - from)));
                int s = 0;
                foreach (Term k in terms) { int c = Count(w, k); if (c > 0) s += 10 + Math.Min(3, c); }
                if (s > best) { best = s; at = from; }
                if (from + most >= t.Length) break;
            }
            int end = Math.Min(t.Length, at + most);
            if (at > 0) { int k = t.IndexOfAny(new[] { '.', '\n', '!', '?' }, at); if (k > 0 && k < at + 300) at = k + 1; }
            if (end < t.Length) { int k = t.LastIndexOfAny(new[] { '.', '\n', '!', '?' }, end - 1, Math.Min(300, end)); if (k > at) end = k + 1; }
            return (at > 0 ? "... " : "") + t.Substring(at, end - at).Trim() + (end < t.Length ? " ..." : "");
        }

        public static string Outline(List<WebBlock> blocks, int from, int most)
        {
            List<string> l = new List<string>();
            int used = 0;
            for (int i = from; i < blocks.Count; i++)
            {
                if (blocks[i].Kind != 'h' || blocks[i].Level > 3) continue;
                string t = Regex.Replace(blocks[i].Text, @"\]\([^()]*\)|\[", "");
                if (t.Length > 70) t = t.Substring(0, 67) + "...";
                if (used + t.Length > most) { l.Add("..."); break; }
                used += t.Length + 2;
                l.Add(t);
            }
            return string.Join("; ", l.ToArray());
        }

        public static List<WebBlock> Split(string text)
        {
            List<WebBlock> l = new List<WebBlock>();
            string[] path = new string[7];
            string[] parts = Regex.Split((text ?? "").Replace("\r\n", "\n"), @"\n[ \t]*\n");
            for (int i = 0; i < parts.Length; i++)
            {
                string t = parts[i].Trim('\n').TrimEnd();
                if (t.Trim().Length == 0) continue;
                string s = t.TrimStart();
                if (s.StartsWith("```", StringComparison.Ordinal) && t.IndexOf("```", t.IndexOf("```", StringComparison.Ordinal) + 3, StringComparison.Ordinal) < 0)
                    while (i + 1 < parts.Length) { i++; t += "\n\n" + parts[i]; if (parts[i].IndexOf("```", StringComparison.Ordinal) >= 0) break; }
                Match h = Regex.Match(s, @"^(#{1,6})\s+([^\n]{1,300})(?:\n([\s\S]*))?$");
                WebBlock b = new WebBlock { Kind = s.StartsWith("```", StringComparison.Ordinal) ? 'c' : s.StartsWith("|", StringComparison.Ordinal) ? 't' : 'p', Text = t };
                if (h.Success)
                {
                    int v = h.Groups[1].Length;
                    path[v] = h.Groups[2].Value.Trim().TrimEnd('#').Trim();
                    for (int k = v + 1; k < 7; k++) path[k] = null;
                    l.Add(new WebBlock { Kind = 'h', Level = v, Text = path[v], Path = Join(path, v) });
                    if (!h.Groups[3].Success || h.Groups[3].Value.Trim().Length == 0) continue;
                    b.Text = h.Groups[3].Value;
                }
                b.Path = Join(path, 7);
                while (b.Text.Length > 2400 && b.Kind == 'p')
                {
                    int cut = b.Text.LastIndexOf('\n', 1800, 900);
                    if (cut < 0) cut = b.Text.LastIndexOf(". ", 1800, 900, StringComparison.Ordinal);
                    if (cut < 0) cut = 1800;
                    l.Add(new WebBlock { Kind = 'p', Text = b.Text.Substring(0, cut + 1).Trim(), Path = b.Path });
                    b.Text = b.Text.Substring(cut + 1);
                }
                l.Add(b);
            }
            return l;
        }

        static string Join(string[] path, int upTo)
        {
            StringBuilder sb = new StringBuilder();
            for (int k = 1; k < Math.Min(7, upTo); k++) if (path[k] != null) sb.Append(sb.Length > 0 ? " > " : "").Append(path[k]);
            return sb.ToString();
        }
    }

    sealed class WebDoc
    {
        public string Url = "", Why, Block, Text = "", Html, Final, Instead, Near;
        public bool Ok, IsFile, Drawn;
        public int Status, Hidden;
        public WebPage Page;
        public List<WebBlock> Blocks = new List<WebBlock>();
        public DateTime At;

        public WebDoc Copy() { return (WebDoc)MemberwiseClone(); }

        public string Head()
        {
            StringBuilder sb = new StringBuilder(IsFile ? "Document: " : "Page: ").Append(Final ?? Url).Append('\n');
            if (Page != null) sb.Append(Page.Head());
            return sb.ToString();
        }
    }

    sealed class SeenPages
    {
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<AgentSession, SeenPages> all = new System.Runtime.CompilerServices.ConditionalWeakTable<AgentSession, SeenPages>();
        static readonly Regex Rule = new Regex(@"^[|\s:.\-]+$", RegexOptions.CultureInvariant);
        readonly Dictionary<string, HashSet<string>> given = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        int at = -1;

        public static string Fresh(ToolContext ctx, string link, string text)
        {
            if (ctx.Session == null) return text;
            SeenPages s = all.GetValue(ctx.Session, delegate(AgentSession x) { return new SeenPages(); });
            lock (s)
            {
                Msg[] past = ctx.Session.History.ToArray();
                if (s.at != past.Length) { s.at = past.Length; s.given.Clear(); }
                HashSet<string> had;
                if (!s.given.TryGetValue(link, out had))
                {
                    s.given[link] = had = new HashSet<string>(StringComparer.Ordinal);
                    foreach (Msg m in past)
                        if (m.Role == "tool" && !m.Cut && (m.ToolName == "web_search" || m.ToolName == "web_fetch") && (m.Text ?? "").IndexOf(link, StringComparison.Ordinal) >= 0)
                            foreach (string l in m.Text.Split('\n')) had.Add(l.Trim());
                }
                StringBuilder sb = new StringBuilder();
                int left = 0, gone = 0;
                bool last = false;
                List<string> now = new List<string>();
                foreach (string l in text.Split('\n'))
                {
                    string t = l.Trim();
                    now.Add(t);
                    bool rule = t.Length > 0 && Rule.IsMatch(t);
                    if (rule && last || t.Length >= 24 && !rule && had.Contains(t)) { if (!rule) gone++; last = true; continue; }
                    last = t.Length == 0 && last;
                    if (last) continue;
                    if (!rule) left += t.Length;
                    sb.Append(l).Append('\n');
                }
                foreach (string t in now) had.Add(t);
                return gone == 0 ? text : left < 200 ? null : sb.ToString();
            }
        }
    }

    static class WebShelf
    {
        static readonly bool[] taken = new bool[3];
        [ThreadStatic] static List<int> mine;

        public static bool TakePane(CancelToken ct) { return TakePane(1, ct); }

        public static bool TakePane(int among, CancelToken ct)
        {
            if (mine == null) mine = new List<int>();
            if (mine.Count > 0) { mine.Add(mine[mine.Count - 1]); return true; }
            lock (taken)
                while (true)
                {
                    for (int i = 0; i < Math.Min(among, taken.Length); i++) if (!taken[i]) { taken[i] = true; mine.Add(i); return true; }
                    Monitor.Wait(taken, 60);
                    if (ct != null && ct.IsCancelled) return false;
                }
        }

        public static void LeavePane()
        {
            int i = mine[mine.Count - 1];
            mine.RemoveAt(mine.Count - 1);
            if (mine.Count == 0) lock (taken) { taken[i] = false; Monitor.PulseAll(taken); }
        }

        static int warming;

        public static void Warm(ToolContext ctx)
        {
            BrowserPane b = ctx.Quiet as BrowserPane;
            if (b == null || !WebFetchTool.Paned(ctx) || Net.Offline || Interlocked.Exchange(ref warming, 1) == 1) return;
            Thread t = new Thread(delegate()
            {
                try { for (int i = 0; i < 2 && !ctx.Ct.IsCancelled; i++) { BrowserPane p = b.Asides(i) as BrowserPane; if (p != null && p != b) p.Prepare(ctx.Ct); } }
                catch (Exception) { }
                finally { Interlocked.Exchange(ref warming, 0); }
            });
            t.IsBackground = true;
            t.Start();
        }

        public static IBrowserBridge Pane(ToolContext ctx) { return Pane(ctx.Quiet); }

        public static IBrowserBridge Pane(IBrowserBridge quiet)
        {
            BrowserPane b = quiet as BrowserPane;
            int i = mine == null || mine.Count == 0 ? 0 : mine[mine.Count - 1];
            return b == null ? quiet.Aside : b.Asides(i);
        }

        static readonly Dictionary<string, WebDoc> kept = new Dictionary<string, WebDoc>(StringComparer.Ordinal);

        public static WebDoc Kept(string url)
        {
            lock (kept) { WebDoc d; return kept.TryGetValue(url, out d) && (DateTime.UtcNow - d.At).TotalMinutes < 15 ? d : null; }
        }

        static void Keep(WebDoc d)
        {
            lock (kept)
            {
                while (kept.Count > 24)
                {
                    string old = null;
                    DateTime when = DateTime.MaxValue;
                    foreach (KeyValuePair<string, WebDoc> k in kept) if (k.Value.At < when) { when = k.Value.At; old = k.Key; }
                    kept.Remove(old);
                }
                d.At = DateTime.UtcNow;
                kept[d.Url] = d;
            }
        }

        public static WebDoc Shortened(string shown, CancelToken ct, bool links, int timeout)
        {
            WebDoc d = new WebDoc { Url = shown };
            Web.Hit h = Web.Known(shown);
            if (h == null) { d.Why = Web.ShortGone; return d; }
            string at = Web.Guess(h);
            WebDoc real = at == null ? null : Open(at, ct, false, links, timeout, false);
            if (real != null && real.Ok && real.Text.Length > 150 && Web.Fits(h, real.Page == null ? "" : real.Page.Title, real.Text)) return real;
            d.Why = "Google only shows a shortened address for this result. The browser tool opens it when you pass the same text as open";
            return d;
        }

        public static WebDoc ByClick(ToolContext ctx, Web.Hit h)
        {
            if (!TakePane(3, ctx.Ct)) return new WebDoc { Url = h.Address, Why = "stopped" };
            bool was = BrowserPane.OutOfSight;
            BrowserPane.OutOfSight = true;
            try { return Clicked(ctx, h); }
            finally { BrowserPane.OutOfSight = was; LeavePane(); }
        }

        static WebDoc Clicked(ToolContext ctx, Web.Hit h)
        {
            WebDoc d = new WebDoc { Url = h.Address };
            string html, final, said, r = null;
            int places;
            IBrowserBridge br = WebShelf.Pane(ctx);
            string err = br.CurrentUrl == h.From ? null : br.OpenSearch(h.From, ctx.Ct, out html, out final);
            if (err == null) err = br.TextRef(h.Title, ctx.Ct, out r, out places);
            if (err == null) err = br.ClickElement(r, new MouseSpec(), ctx.Ct, out said);
            html = final = null;
            if (err == null) err = br.PageNow(ctx.Ct, out html, out final);
            if (err != null || string.IsNullOrEmpty(html) || Web.OnGoogle(final)) { d.Why = err ?? "Google did not lead on to the page"; return d; }
            return Drawn(d, html, final, false);
        }

        static WebDoc Drawn(WebDoc d, string html, string final, bool links)
        {
            d.Final = final;
            d.Ok = d.Drawn = true;
            Fill(d, html, links);
            if (d.Text.Length < 1500 && BlockCheck.LooksLikeChallenge(html)) { d.Ok = false; d.Block = "bot"; d.Why = (BlockCheck.HostOf(final) ?? "the site") + " showed a bot-protection page instead of the content"; return d; }
            if (d.Text.Length < 200) d.Block = "js"; else Keep(d);
            return d;
        }

        static readonly Dictionary<string, DateTime> shut = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public static bool Shut(string url)
        {
            string host = BlockCheck.HostOf(url);
            DateTime until;
            lock (shut) return host != null && shut.TryGetValue(host, out until) && until > DateTime.UtcNow;
        }

        public static WebDoc FromPane(ToolContext ctx, string url, bool links)
        {
            WebDoc d = FromPaneNow(ctx, url, links);
            if (d.Block == "bot") { string host = BlockCheck.HostOf(url); if (host != null) lock (shut) shut[host] = DateTime.UtcNow.AddMinutes(10); }
            return d;
        }

        static WebDoc FromPaneNow(ToolContext ctx, string url, bool links)
        {
            WebDoc d = Kept(url);
            if (d != null && d.Drawn && !links) return d;
            d = new WebDoc { Url = url };
            string html, final;
            if (!WebFetchTool.Paned(ctx)) { d.Why = "only a browser can open it, and there is none here"; return d; }
            if (!TakePane(3, ctx.Ct)) { d.Why = "stopped"; return d; }
            string err;
            WebDoc got = null;
            try
            {
                err = WebShelf.Pane(ctx).OpenSearch(url, ctx.Ct, out html, out final);
                for (int i = 0; err == null && !string.IsNullOrEmpty(html); i++)
                {
                    got = Drawn(new WebDoc { Url = url }, html, final, links);
                    if (got.Block != "js" || i == 6 || !ctx.Ct.Sleep(500) || WebShelf.Pane(ctx).PageNow(ctx.Ct, out html, out final) != null) break;
                }
            }
            finally { LeavePane(); }
            if (got == null) { d.Why = err ?? "the page stayed empty"; return d; }
            return got;
        }

        public static WebDoc Open(string url, CancelToken ct, bool local, bool links, int timeout, bool draw)
        {
            WebDoc d = Kept(url);
            if (d != null && (!links || d.Html == null)) return d;
            if (d != null && links) { WebDoc again = new WebDoc { Url = url, Ok = true, Status = d.Status, Html = d.Html, Final = d.Final, Drawn = d.Drawn }; Fill(again, d.Html, true); return again; }
            d = new WebDoc { Url = url };
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "http" && u.Scheme != "https") { d.Why = "only http and https addresses can be read"; return d; }
            WebResult w = Web.Load(u.AbsoluteUri, timeout, ct, local);
            d.Status = w.Status;
            d.Block = w.Block;
            if (w.Final != null && !string.Equals(w.Final, u.AbsoluteUri, StringComparison.Ordinal)) d.Final = w.Final;
            if (w.Error != null || w.Body == null)
            {
                d.Why = w.Block == "bot" ? u.Host + " blocks automated requests (bot protection" + (w.Status > 0 ? ", HTTP " + w.Status : "") + ")"
                      : w.Block == "limited" ? u.Host + " is limiting requests (HTTP 429, too many requests)"
                      : w.Block == "refused" ? "the server refused the request (HTTP 403 Forbidden" + (w.Title.Length > 0 ? ", page title \"" + w.Title + "\"" : "") + ")" + (w.Said == null ? "" : ": " + w.Said)
                      : w.Block == "notfound" ? "the page does not exist (HTTP " + w.Status + ")" + (w.Said == null ? "" : ": " + w.Said) : w.Error ?? "no answer";
                return d;
            }
            if (w.Block == "bot") { d.Why = u.Host + " showed a bot-protection page" + (w.Title.Length > 0 ? " (\"" + w.Title + "\")" : "") + " instead of the content"; return d; }
            d.Ok = true;
            string body = w.Body;
            if (w.Document != null) { d.IsFile = true; d.Text = Cut(body.Trim()); d.Blocks = Passages.Split(d.Text); Keep(d); return d; }
            bool html = w.Type.IndexOf("html", StringComparison.OrdinalIgnoreCase) >= 0 || w.Type.IndexOf("markdown", StringComparison.OrdinalIgnoreCase) < 0 && Regex.IsMatch(body, @"^\s*<(?:!doctype html|html|head|body)\b", RegexOptions.IgnoreCase);
            if (!html)
            {
                if (w.Type.IndexOf("markdown", StringComparison.OrdinalIgnoreCase) >= 0) body = Regex.Replace(body, @"\A\s*---\n[\s\S]{0,4000}?\n---\n", delegate(Match m) { return Regex.Replace(m.Value.Trim().Trim('-').Trim(), @"(?m)^(?!title|description|date|updated|author|last).*\n?", "") + "\n\n"; });
                if (!links) body = Regex.Replace(body, @"(?<!!)\[([^\]\n]{1,300})\]\((?!https?://)[^()\s]*(?:\([^()\s]*\)[^()\s]*)*\)", "$1");
                d.Text = Cut(Regex.Replace(body, @"[ \t]*\{/\*[^{}\n]{0,200}\*/\}|(?m)^:::.*$\n?", "").Trim());
                d.Blocks = Passages.Split(d.Text);
                Keep(d);
                return d;
            }
            Fill(d, body, links);
            if (draw && Thin(d, body))
            {
                string err, live = QuietBrowser.Html(d.Final ?? u.AbsoluteUri, ct, out err);
                if (live != null)
                {
                    WebDoc t = new WebDoc { Url = url, Ok = true, Status = d.Status, Final = d.Final, Drawn = true };
                    Fill(t, live, links);
                    if (BlockCheck.LooksLikeChallenge(live) && t.Text.Length < 1500) { d.Ok = false; d.Block = "bot"; d.Why = u.Host + " showed a bot-protection page instead of the content"; return d; }
                    if (t.Text.Length > d.Text.Length * 1.3) d = t;
                }
            }
            if (d.Text.Length < 200 && !d.Drawn) d.Block = "js";
            Keep(d);
            return d;
        }

        static string Cut(string t) { return t.Length > 400000 ? t.Substring(0, 400000) + "\n...(the page is very long; Mingent keeps the first 400,000 characters)" : t; }

        static void Fill(WebDoc d, string html, bool links)
        {
            WebPage p = WebReader.Read(html, d.Final ?? d.Url, links);
            d.Page = p;
            d.Blocks = p.Blocks;
            d.Hidden = p.Hidden;
            d.Text = Cut(p.Markdown());
            if (d.Text.Length < 80 && p.About.Length > 0) d.Text = (d.Text.Length > 0 ? d.Text + "\n\n" : "") + p.About;
            d.Html = html.Length < 1500000 ? html : null;
        }

        static bool Thin(WebDoc d, string html)
        {
            int n = d.Text.Length;
            if (n > 1500) return false;
            int scripts = Regex.Matches(html, "<script\\b", RegexOptions.IgnoreCase).Count;
            if (scripts == 0) return false;
            if (n < 400) return true;
            return n < 900 && html.Length > 40000 && Regex.IsMatch(html, "id=\"(?:root|app|__next|__nuxt|main-app|svelte)\"|ng-version|data-reactroot|enable javascript|JavaScript (?:is|aktivieren|must)", RegexOptions.IgnoreCase);
        }
    }

    static class QuietBrowser
    {
        static string path;
        static int late;
        static bool looked;
        static readonly object gate = new object();

        public static string Exe()
        {
            lock (gate)
            {
                if (looked) return path;
                looked = true;
                if (Environment.OSVersion.Platform != PlatformID.Win32NT) return path = null;
                List<string> l = new List<string>();
                foreach (string tail in new[] { @"Microsoft\Edge\Application\msedge.exe", @"Google\Chrome\Application\chrome.exe" })
                    foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData })
                    {
                        string at = Environment.GetFolderPath(f);
                        if (at.Length > 0) l.Add(Path.Combine(at, tail));
                    }
                foreach (string s in l) if (File.Exists(s)) return path = s;
                return path = null;
            }
        }

        public static string Html(string url, CancelToken ct, out string error)
        {
            error = null;
            string exe = Exe();
            if (exe == null) { error = "there is no Edge or Chrome on this PC"; return null; }
            string folder = Path.Combine(Path.GetTempPath(), "mingent-page-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            Process p = null;
            Action stop = null;
            try
            {
                Directory.CreateDirectory(folder);
                ProcessStartInfo si = new ProcessStartInfo(exe, "--headless=new --disable-gpu --no-first-run --no-default-browser-check --disable-extensions --disable-sync --disable-background-networking --disable-component-update --mute-audio --hide-scrollbars --window-size=1280,2400 --blink-settings=imagesEnabled=false --user-data-dir=\"" + folder + "\" --virtual-time-budget=9000 --timeout=15000 --dump-dom \"" + url.Replace("\"", "%22") + "\"");
                si.UseShellExecute = false;
                si.CreateNoWindow = true;
                si.RedirectStandardOutput = true;
                si.RedirectStandardError = true;
                si.StandardOutputEncoding = Encoding.UTF8;
                p = Process.Start(si);
                Process mine = p;
                stop = delegate { try { mine.Kill(); } catch (Exception) { } };
                if (ct != null) ct.Register(stop);
                StringBuilder sb = new StringBuilder();
                object hold = new object();
                p.ErrorDataReceived += delegate { };
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (hold) if (sb.Length < 6000000) sb.Append(e.Data).Append('\n'); };
                p.BeginErrorReadLine();
                p.BeginOutputReadLine();
                if (!p.WaitForExit(16000)) { stop(); error = "it took too long"; if (++late > 1) lock (gate) path = null; }
                else p.WaitForExit();
                string html;
                lock (hold) html = sb.ToString();
                if (html.Trim().Length < 60) { error = error ?? "the page stayed empty"; return null; }
                return html;
            }
            catch (Exception ex) { error = ex.Message; return null; }
            finally
            {
                if (ct != null && stop != null) ct.Unregister(stop);
                if (p != null) try { p.Dispose(); } catch (Exception) { }
                string gone = folder;
                ThreadPool.QueueUserWorkItem(delegate { for (int i = 0; i < 8; i++) { try { if (Directory.Exists(gone)) Directory.Delete(gone, true); return; } catch (Exception) { Thread.Sleep(700); } } });
            }
        }
    }
}

namespace MinGent
{
    partial class WebFetchTool
    {
        const int MostPages = 6;

        static List<string> Urls(Dictionary<string, object> a)
        {
            List<string> raw = new List<string>(), l = new List<string>();
            foreach (string key in new[] { "url", "urls" })
            {
                object v = a == null || !a.ContainsKey(key) ? null : a[key];
                List<object> many = v as List<object>;
                if (many != null) foreach (object o in many) raw.Add(o as string ?? "");
                else if (v is string) raw.AddRange(Regex.Replace((string)v, @"\s*\u203A\s*", "\u203A").Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries));
            }
            foreach (string r in raw)
            {
                string u = Web.IsShort(r) ? r.Trim() : NormalizeUrl(r.Trim().Trim('<', '>', '"', '\'', ',', ';'));
                if (u.Length > 0 && !l.Contains(u)) l.Add(u);
            }
            return l;
        }

        static readonly HashSet<string> refusers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static class Refusers
        {
            public static bool Contains(string host) { lock (refusers) return refusers.Contains(host); }
            public static void Add(string host) { lock (refusers) { if (refusers.Count > 300) refusers.Clear(); refusers.Add(host); } }
            public static void Drop(string host) { lock (refusers) refusers.Remove(host); }
        }

        static readonly Regex NoPage = new Regex(@"\b404\b|not found|can(?:'|\u2019)t be found|no longer (?:exists|available)|sivua ei l\u00f6y|ei valitettavasti (?:en\u00e4\u00e4 )?l\u00f6y|sidan (?:finns inte|hittades inte|kunde inte hittas)|seite (?:wurde )?nicht gefunden|page (?:introuvable|non trouv\u00e9e)|p\u00e1gina no encontrada|pagina non trovata|siden (?:blev|ble) ikke fundet|siden finnes ikke|niet gevonden|nie znaleziono|\u043d\u0435 \u043d\u0430\u0439\u0434\u0435\u043d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static bool Missing(WebDoc d)
        {
            if (!d.Ok) return d.Block == "notfound";
            return !d.IsFile && d.Page != null && d.Text.Length < 2500 && NoPage.IsMatch(d.Page.Title + "\n" + (d.Text.Length > 200 ? d.Text.Substring(0, 200) : d.Text));
        }

        static WebDoc Further(ToolContext ctx, string url, WebDoc d, bool links, out string instead)
        {
            instead = null;
            bool known = d == null;
            if (Web.IsShort(url) || Net.IsLocal(url) || ctx.Ct.IsCancelled) return d ?? WebShelf.Open(url, ctx.Ct, Net.IsLocal(url), links, 25000, true);
            if (!known && d.Ok && !d.Drawn && d.Page != null && d.Page.Hollow && Paned(ctx))
            {
                WebDoc full = WebShelf.FromPane(ctx, url, links);
                return full.Ok && full.Text.Length > d.Text.Length * 0.8 ? full : d;
            }
            if (known || !d.Ok && (d.Block == "limited" || d.Block == "refused" || d.Block == "bot" || d.Block == "silent" || d.Status == 503))
            {
                WebDoc live = Paned(ctx) && !WebShelf.Shut(url) ? WebShelf.FromPane(ctx, url, links) : null;
                if (live != null && live.Ok && (live.Text.Length > 200 || !known && d.Block == "silent")) { Refusers.Add(ShortHost(url)); return live; }
                if (known) Refusers.Drop(ShortHost(url));
                return known || d.Block == "silent" && !ctx.Ct.IsCancelled ? WebShelf.Open(url, ctx.Ct, false, links, 25000, true) : d;
            }
            if (!Missing(d)) return d;
            List<WebNear.Link> near = WebNear.Find(url, ctx.Ct);
            if ((near.Count == 0 || near[0].Fit < 0.75) && Paned(ctx)) near = Asking(ctx, url, near);
            if (near.Count == 0) return d;
            WebNear.Link top = near[0];
            string gone = "There is no page at " + url + (d.Ok ? "" : " (HTTP " + (d.Status > 0 ? d.Status : 404) + ")");
            if (top.Same || top.Fit > 0.9 && (near.Count == 1 || top.Fit - near[1].Fit > 0.08))
            {
                WebDoc there = WebShelf.Open(top.Url, ctx.Ct, false, links, 15000, true);
                if (there.Ok && there.Text.Length > 200 && !Missing(there)) { instead = gone + ". Mingent read the page of this site that fits it instead: " + top.Url; return there; }
            }
            StringBuilder sb = new StringBuilder();
            foreach (WebNear.Link l in near) sb.Append("\n- ").Append(l.Text.Length > 0 ? l.Text + ", " : "").Append(l.Url);
            WebDoc no = new WebDoc { Url = url, Status = d.Status, Block = "notfound", Why = "the page does not exist" + (d.Ok ? "" : " (HTTP " + (d.Status > 0 ? d.Status : 404) + ")"), Near = sb.ToString() };
            return no;
        }

        public static bool Gone(string title, string text) { return text.Length < 2500 && NoPage.IsMatch(title + "\n" + (text.Length > 200 ? text.Substring(0, 200) : text)); }

        public static string Instead(ToolContext ctx, string url, out string closest)
        {
            closest = "";
            List<WebNear.Link> near = WebNear.Find(url, ctx.Ct);
            if ((near.Count == 0 || near[0].Fit < 0.75) && Paned(ctx)) near = Asking(ctx, url, near);
            if (near.Count == 0) return null;
            if (near[0].Same || near[0].Fit > 0.9 && (near.Count == 1 || near[0].Fit - near[1].Fit > 0.08)) return near[0].Url;
            StringBuilder sb = new StringBuilder();
            foreach (WebNear.Link l in near) sb.Append("\n- ").Append(l.Text.Length > 0 ? l.Text + ", " : "").Append(l.Url);
            closest = sb.ToString();
            return null;
        }

        static List<WebNear.Link> Asking(ToolContext ctx, string url, List<WebNear.Link> near)
        {
            string ask = WebNear.Question(url), state;
            if (ask == null || DateTime.UtcNow < Web.SecondRest || !WebShelf.TakePane(3, ctx.Ct)) return near;
            List<Web.Hit> hits = new List<Web.Hit>();
            int n;
            try { Web.BrowserSearch(WebShelf.Pane(ctx).OpenSearch, null, ask, "", ctx.Ct, hits, "Bing", out n, out state); }
            catch (Exception) { return near; }
            finally { WebShelf.LeavePane(); }
            return WebNear.Join(near, hits, url);
        }

        public static bool Paned(ToolContext ctx) { return ctx.Quiet != null && ctx.Quiet.Available; }

        static string ShortHost(string url)
        {
            string h = BlockCheck.HostOf(url) ?? Host(url);
            return h.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? h.Substring(4) : h;
        }

        static string May(ToolContext ctx, string url)
        {
            if (!Web.IsShort(url) && !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return "only http:// and https:// addresses can be read, not " + url;
            bool local = !Web.IsShort(url) && Net.IsLocal(url);
            if (Net.Offline && !local) return Net.OfflineMessage + " Addresses on this PC or the local network still work.";
            return WebAccess.Allow(ctx, (local ? "Open the local address: " : "Read the web page: ") + url, local) ?? WebAccess.ExfilCheck(ctx, url);
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            List<string> urls = Urls(a);
            if (urls.Count == 0) return ToolOutcome.Fail("url is required");
            string find = (S(a, "find") ?? "").Trim();
            int part = Math.Max(1, I(a, "part", 1));
            bool links = B(a, "links", false);
            if (urls.Count == 1)
            {
                string no = May(ctx, urls[0]);
                if (no != null) { ToolOutcome d = ToolOutcome.Fail(no); d.Denied = !no.StartsWith("only http", StringComparison.Ordinal); return d; }
                return One(ctx, urls[0], find, part, links, find.Length > 0 ? 7000 : PageChars, null);
            }
            string more = urls.Count > MostPages ? "Only the first " + MostPages + " of " + urls.Count + " addresses were read. " : "";
            if (more.Length > 0) urls.RemoveRange(MostPages, urls.Count - MostPages);
            string[] refused = new string[urls.Count];
            for (int i = 0; i < urls.Count; i++) refused[i] = May(ctx, urls[i]);
            WebDoc[] docs = Load(ctx, urls, refused, links, Paned(ctx) ? 6000 : 20000, true);
            List<Thread> more1 = new List<Thread>();
            for (int i = 0; i < docs.Length; i++)
            {
                if (docs[i] == null || refused[i] != null || docs[i].Ok && !Missing(docs[i]) && !(docs[i].Page != null && docs[i].Page.Hollow && !docs[i].Drawn)) continue;
                int k = i;
                Thread t = new Thread(delegate() { try { string w; WebDoc other = Further(ctx, urls[k], docs[k], links, out w); if (w != null) { other = other.Copy(); other.Instead = w; } docs[k] = other; } catch (Exception) { } });
                t.IsBackground = true;
                t.Start();
                more1.Add(t);
            }
            DateTime late = DateTime.UtcNow.AddSeconds(14);
            foreach (Thread t in more1) while (t.IsAlive && DateTime.UtcNow < late && !ctx.Ct.IsCancelled) t.Join(40);
            int room = Math.Max(3000, (find.Length > 0 ? 15000 : 30000) / urls.Count), good = 0;
            StringBuilder sb = new StringBuilder(more);
            for (int i = 0; i < urls.Count; i++)
            {
                ToolOutcome o = refused[i] != null ? ToolOutcome.Fail(refused[i]) : One(ctx, urls[i], find, 1, links, room, docs[i]);
                if (!o.Error) good++;
                sb.Append(i > 0 || more.Length > 0 ? "\n\n" : "").Append("=== ").Append(i + 1).Append(" ===\n").Append(o.Text.Trim());
                if (o.Images != null && o.Images.Count > 0) sb.Append("\n(a picture: read this address by itself to see it)");
            }
            ToolOutcome r = ToolOutcome.Ok(sb.ToString(), "Read " + good + " of " + urls.Count + " pages");
            r.Untrusted = true;
            r.Error = good == 0;
            return r;
        }

        public static WebDoc[] Load(ToolContext ctx, List<string> urls, string[] skip, bool links, int timeout, bool draw) { return Load(ctx, urls, skip, links, timeout, draw, 0); }

        public static WebDoc[] Load(ToolContext ctx, List<string> urls, string[] skip, bool links, int timeout, bool draw, int enough)
        {
            WebDoc[] docs = new WebDoc[urls.Count];
            List<Thread> all = new List<Thread>();
            for (int i = 0; i < urls.Count; i++)
            {
                if (skip != null && skip[i] != null || YouTube.VideoId(urls[i]) != null) continue;
                int k = i;
                Thread t = new Thread(delegate()
                {
                    try { docs[k] = Web.IsShort(urls[k]) ? WebShelf.Shortened(urls[k], ctx.Ct, links, timeout) : WebShelf.Open(urls[k], ctx.Ct, Net.IsLocal(urls[k]), links, timeout, draw); }
                    catch (Exception e) { docs[k] = new WebDoc { Url = urls[k], Why = e.Message }; }
                });
                t.IsBackground = true;
                t.Start();
                all.Add(t);
            }
            Stopwatch clock = Stopwatch.StartNew();
            int longest = timeout + (draw ? 28000 : 2000);
            while (clock.ElapsedMilliseconds < longest && !ctx.Ct.IsCancelled && all.Exists(delegate(Thread t) { return t.IsAlive; }))
            {
                if (enough > 0 && clock.ElapsedMilliseconds > 900)
                {
                    int good = Array.FindAll(docs, delegate(WebDoc d) { return d != null && d.Ok && d.Text.Length > 600; }).Length;
                    long ms = clock.ElapsedMilliseconds;
                    if (good >= enough || good >= enough - 1 && ms > 2200 || good >= 2 && ms > 3500 || good >= 1 && ms > 5000) break;
                }
                Thread.Sleep(30);
            }
            WebDoc[] ready = (WebDoc[])docs.Clone();
            for (int i = 0; i < ready.Length; i++) if (ready[i] == null && (skip == null || skip[i] == null)) ready[i] = new WebDoc { Url = urls[i], Why = "it took too long to answer" };
            return ready;
        }

        static string About(string find, List<WebBlock> blocks, string text, int room, bool deep)
        {
            if (text.Length <= Math.Min(room, 2600)) return text;
            int found;
            string got = Passages.Find(blocks, find, room, 1, Math.Min(2400, room / 2), out found);
            string size = text.Length.ToString("N0", CultureInfo.InvariantCulture);
            if (found > 0) return "The passages about \u201C" + find + "\u201D, out of " + size + " characters:\n\n" + got;
            string plan = Passages.Outline(blocks, 0, 700), start = text.Length > 1200 ? text.Substring(0, 1200).TrimEnd() + "..." : text;
            return "Nothing here is about \u201C" + find + "\u201D (" + size + " characters)." + (plan.Length > 0 ? " Sections: " + plan : "") + (deep ? "\n\nIt begins:\n" + start : "");
        }

        ToolOutcome One(ToolContext ctx, string url, string find, int part, bool links, int room, WebDoc ready)
        {
            string vid = YouTube.VideoId(url);
            if (vid != null)
            {
                ToolOutcome v = Video(ctx, url, vid, part);
                string said = find.Length > 0 && !v.Error ? Said(vid) : null;
                if (said != null && said.Length > room / 2)
                {
                    int cut = v.Text.IndexOf("\nTranscript (", StringComparison.Ordinal);
                    v.Text = (cut > 0 ? v.Text.Substring(0, cut) : "") + "\nFrom the transcript. " + About(find, Passages.Split(Regex.Replace(said, @"\n(?=\[?\d+:\d)", "\n\n")), said, room, true);
                }
                return v;
            }
            bool local = Net.IsLocal(url);
            string instead = null;
            WebDoc d = ready ?? Further(ctx, url, Refusers.Contains(ShortHost(url)) ? null : Web.IsShort(url) ? WebShelf.Shortened(url, ctx.Ct, links, 25000) : WebShelf.Open(url, ctx.Ct, local, links, local || !Paned(ctx) ? 25000 : 6000, true), links, out instead);
            if (ready != null) instead = ready.Instead;
            if (ready == null && d.Ok && d.Block == "js" && !d.Drawn && !local && QuietBrowser.Exe() == null && Paned(ctx))
            {
                WebDoc live = WebShelf.FromPane(ctx, url, links);
                if (live.Ok && live.Text.Length > d.Text.Length) d = live;
            }
            if (!d.Ok && d.Why != null && d.Why.IndexOf("it is not a text page (image/", StringComparison.Ordinal) >= 0)
            {
                if (!ctx.Cfg.Vision) { ToolOutcome blind = ToolOutcome.Fail(url + " is a picture, and the current model can't see pictures."); blind.Untrusted = true; return blind; }
                string perr;
                ImageData pic = Web.Picture(url, ctx.Ct, local, out perr);
                if (pic == null) { ToolOutcome pf = ToolOutcome.Fail("Could not open the picture at " + url + ": " + perr + "."); pf.Untrusted = true; return pf; }
                ToolOutcome po = ToolOutcome.Ok("Picture: " + url + " (shown below)", "Looked at a picture from " + Host(url));
                po.Images = new List<ImageData>(new ImageData[] { pic });
                po.Untrusted = true;
                return po;
            }
            if (!d.Ok)
            {
                ToolOutcome bad = ToolOutcome.Ok("Could not read " + url + ": " + d.Why + "." + (d.Near != null ? " On this site these come closest:" + d.Near : ""), d.Block == "bot" ? "Blocked by bot protection" : d.Block == "limited" ? "Too many requests (HTTP 429)" : d.Block == "refused" ? "Refused (HTTP 403)" : d.Block == "notfound" ? "Page not found (HTTP " + d.Status + ")" : "Could not read the page");
                bad.Error = true;
                bad.Untrusted = true;
                bad.Block = d.Block;
                bad.Status = d.Status;
                bad.Host = BlockCheck.HostOf(url);
                return bad;
            }
            StringBuilder sb = new StringBuilder(instead != null ? instead + "\n" : "").Append(d.Head()).Append('\n');
            string note = null;
            if (find.Length > 0) sb.Append(About(find, d.Blocks, d.Text, room, true)).Append('\n');
            else
            {
                List<string> parts = Pages(d.Text, room);
                int n = Math.Max(1, Math.Min(part, parts.Count));
                sb.Append(parts[n - 1].Trim()).Append('\n');
                if (part > parts.Count) note = "there are only " + parts.Count + (parts.Count == 1 ? " part" : " parts") + "; this is the last one";
                if (parts.Count > 1)
                {
                    int seen = 0, from = 0;
                    for (int i = 0; i < n; i++) seen += parts[i].Length;
                    while (from < d.Blocks.Count && seen > 0) { seen -= d.Blocks[from].Text.Length + 2; from++; }
                    string plan = n < parts.Count ? Passages.Outline(d.Blocks, from, 500) : "";
                    sb.Append("\n(Part ").Append(n).Append(" of ").Append(parts.Count).Append(".").Append(plan.Length > 0 ? " Further on: " + plan + "." : "").Append(n < parts.Count ? " part=" + (n + 1) + " reads on, find goes straight to something.)\n" : ")\n");
                }
                if (d.Hidden > 2 && !links && n == 1) sb.Append("(").Append(d.Hidden).Append(" links inside the text are without their address; links=true shows them.)\n");
            }
            if (d.Block == "js") sb.Append("(The page shows next to nothing to a reader: it may need a sign-in or a click").Append(browserFallback ? ". Open it in the browser if you need it.)\n" : ".)\n");
            string kind = d.IsFile ? DocKind("x\n" + d.Text) : null;
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), "Read " + (kind != null ? Article(kind) + kind + " from " : "") + Host(url) + (d.Block == "js" ? " (almost no text)" : "") + (part > 1 ? " (part " + part + ")" : ""));
            if (note != null) o.AddNote(note);
            o.Untrusted = true;
            o.Block = d.Block;
            o.Status = d.Status;
            o.Host = BlockCheck.HostOf(url);
            return o;
        }
    }

    partial class WebSearchTool
    {
        public override string Description
        {
            get
            {
                return (inBrowser ? "Search the web in the built-in browser pane (Google; Bing or DuckDuckGo when Google has nothing or its check is skipped). " : "Search the web (DuckDuckGo, or Bing when DuckDuckGo has nothing). ") +
                       "Give read and Mingent also opens the best results at once and brings back the passages that answer it, with address and date: the quickest way to find something out, and more reliable than snippets. " +
                       "Without read you get titles, addresses and short snippets. show finds pictures or videos. For news, versions, prices and whatever changes, set recent or put the year in the query.";
            }
        }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> r = P("string", "Only results from the past day, week, month or year");
                r["enum"] = Json.A("day", "week", "month", "year");
                Dictionary<string, object> show = P("string", "pictures or videos: comes back as a numbered sheet to look at, each with its address");
                show["enum"] = Json.A("pictures", "videos");
                return Obj("query", P("string", "Search words. Up to 4 different searches at once, one on each line"), true,
                           "read", P("string", "What you want to know, as a question"), false,
                           "show", show, false,
                           "recent", r, false);
            }
        }

        static List<string> Queries(Dictionary<string, object> a)
        {
            List<string> l = new List<string>();
            object v = a == null || !a.ContainsKey("query") ? null : a["query"];
            List<object> many = v as List<object>;
            List<string> raw = new List<string>();
            if (many != null) foreach (object o in many) raw.Add(o as string ?? "");
            else raw.AddRange((v as string ?? "").Split('\n'));
            foreach (string s in raw) { string t = Regex.Replace(s, @"^\s*(?:[-*\u2022]|\d+[.)])\s+", "").Trim(); if (t.Length > 0 && !l.Exists(delegate(string x) { return string.Equals(x, t, StringComparison.OrdinalIgnoreCase); })) l.Add(t); }
            return l;
        }

        public override string Label(Dictionary<string, object> a)
        {
            List<string> q = Queries(a);
            string first = q.Count == 0 ? "" : q[0].Length > 70 ? q[0].Substring(0, 70) + "\u2026" : q[0];
            string show = (S(a, "show") ?? "").Trim().ToLowerInvariant();
            return (show.Length == 0 ? "Search the web for \u201C" : Regex.IsMatch(show, "video|film|clip|record") ? "Search for videos of \u201C" : "Search for pictures of \u201C") + first + "\u201D" + (q.Count > 1 ? " and " + (q.Count - 1) + " more" : "") + ((S(a, "read") ?? "").Trim().Length > 0 ? " and read the best pages" : "");
        }

        public override bool Untrusted { get { return true; } }

        static readonly Regex Unread = new Regex(@"(^|\.)(facebook|instagram|tiktok|linkedin|pinterest|threads|youtube|x|twitter)(\.[a-z.]+)?$|(^|\.)youtu\.be$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Same(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return url;
            string h = u.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? u.Host.Substring(4) : u.Host;
            return (h + u.AbsolutePath.TrimEnd('/') + u.Query).ToLowerInvariant();
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            List<string> queries = Queries(a);
            if (queries.Count == 0) return ToolOutcome.Fail("query is required");
            if (queries.Count > 4) queries.RemoveRange(4, queries.Count - 4);
            string all = string.Join(" / ", queries.ToArray()), read = (S(a, "read") ?? "").Trim();
            if (Net.Offline) { ToolOutcome off = ToolOutcome.Fail(Net.OfflineMessage); off.Denied = true; return off; }
            string no = WebAccess.Allow(ctx, "Search the web for: " + all + (read.Length > 0 ? " and read the best pages" : ""));
            if (no != null) { ToolOutcome d = ToolOutcome.Fail(no); d.Denied = true; return d; }
            string ex = WebAccess.ExfilText(ctx, all, "Search the web with a very long query", "Sent to the search engine");
            if (ex != null) { ToolOutcome d2 = ToolOutcome.Fail(ex); d2.Denied = true; return d2; }
            string recent = (S(a, "recent") ?? "").Trim().ToLowerInvariant(), show = (S(a, "show") ?? "").Trim().ToLowerInvariant();
            if (recent.Length > 0 && recent != "day" && recent != "week" && recent != "month" && recent != "year") return ToolOutcome.Fail("recent must be day, week, month or year");
            if (show.Length > 0) return Seen(ctx, queries, Regex.IsMatch(show, "video|film|clip|record"), recent);
            List<List<Web.Hit>> found = new List<List<Web.Hit>>(), side = new List<List<Web.Hit>>();
            StringBuilder said = new StringBuilder();
            string state = "ok", res = null, bad = null;
            int total = 0;
            bool pane = inBrowser && WebFetchTool.Paned(ctx), alone = queries.Count == 1;
            List<string> heads = new List<string>();
            Asked[] asks = new Asked[queries.Count];
            for (int i = 0; i < asks.Length; i++) asks[i] = new Asked { Query = queries[i] };
            if (pane) Together(ctx, asks, recent, read.Length > 0 || Web.Shortens || queries.Count < 3);
            foreach (Asked k in asks)
            {
                if (pane)
                {
                    state = k.State;
                    if (state == "stopped" || ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.").Brief("Stopped");
                    if (state == "captcha") return HandCheck(ctx, k.Said);
                }
                res = k.Said;
                int n = k.Count;
                if (n == 0 && k.Beside.Count > 0)
                {
                    k.Hits.AddRange(k.Beside);
                    n = k.Hits.Count;
                    res = "Results for \"" + k.Query + "\" from Bing:\n";
                }
                heads.Add(n > 0 ? res : null);
                if (res == null) { k.Hits.Clear(); res = Web.Search(k.Query, recent, ctx.Ct, k.Hits, out n, out state); }
                if (n == 0 || alone && heads[0] == null) said.Append(said.Length > 0 ? "\n" : "").Append(res);
                if (n == 0) bad = state;
                total += n;
                found.Add(k.Hits);
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.").Brief("Stopped");
                Web.Shortens |= k.Hits.Exists(delegate (Web.Hit h) { return h.Closed; });
                Web.Addresses(k.Hits, k.Beside);
                if (read.Length == 0) continue;
                HashSet<string> have = new HashSet<string>();
                foreach (Web.Hit h in k.Hits) have.Add(Same(h.Url));
                foreach (Web.Hit h in Web.OnTopic(k.Query, k.Beside)) if (have.Add(Same(h.Url))) k.Hits.Add(h);
            }
            if (alone && heads[0] != null) said.Append(heads[0]).Append(Web.Format(found[0].GetRange(0, Math.Min(10, found[0].Count))));
            if (total == 0)
            {
                state = bad ?? state;
                ToolOutcome none = ToolOutcome.Ok(said.ToString(), state == "refused" ? "Search engines refused" : state == "unrelated" ? "Only unrelated results, left out" : state == "offline" ? "Search engines unreachable" : "No results");
                none.Untrusted = true;
                none.Error = true;
                none.Block = state == "refused" || state == "unrelated" ? "engines" : state;
                return none;
            }
            List<Web.Hit> hits1 = new List<Web.Hit>();
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < 12; i++) foreach (List<Web.Hit> l in found) if (i < l.Count && seen.Add(Same(l[i].Url))) hits1.Add(l[i]);
            string when = recent.Length > 0 ? " (from the past " + recent + ")" : "", asked = "\"" + string.Join("\", \"", queries.ToArray()) + "\"";
            ToolOutcome o = read.Length > 0 ? Read(ctx, hits1, read, asked + when, said.Length > 0 && queries.Count > 1 ? said.ToString() : "") : null;
            if (o == null)
            {
                string text = queries.Count == 1 ? said.ToString() : "Results for " + asked + when + ":\n" + Web.Format(hits1.GetRange(0, Math.Min(16, hits1.Count))) + (said.Length > 0 ? said + "\n" : "");
                if (read.Length > 0) text = "None of the pages could be opened, so these are only the search results.\n" + text;
                o = ToolOutcome.Ok(text, total + " results");
            }
            o.Untrusted = true;
            return o;
        }

        static DateTime handsOff = DateTime.MinValue;

        sealed class Asked
        {
            public string Query, Said, State = "browser";
            public int Count;
            public readonly List<Web.Hit> Hits = new List<Web.Hit>(), Beside = new List<Web.Hit>(), Late = new List<Web.Hit>();
            public volatile bool Done;
        }

        static void Together(ToolContext ctx, Asked[] asks, string recent, bool both)
        {
            List<Action> jobs = new List<Action>();
            object gate = new object();
            bool told = false, asker = ctx.Browser != null && (ctx.Session == null || !ctx.Session.IsHelper);
            Web.CheckAnswer answer = Web.CheckAnswer.Skipped;
            both &= DateTime.UtcNow >= Web.SecondRest;
            foreach (Asked x in asks)
            {
                Asked k = x;
                jobs.Add(delegate
                {
                    try
                    {
                        if (DateTime.UtcNow < handsOff) return;
                        IBrowserBridge br = WebShelf.Pane(ctx);
                        string state;
                        int n;
                        List<Web.Hit> hits = new List<Web.Hit>();
                        string res = Web.BrowserSearch(br.OpenSearch, !asker ? (Web.GoogleCheck)null : delegate(CancelToken c)
                        {
                            string at = br.CurrentUrl;
                            lock (gate) { if (!told) { answer = GoogleCheck(ctx, at); told = true; } return answer; }
                        }, k.Query, recent, ctx.Ct, hits, out n, out state);
                        if (state == "captcha") handsOff = DateTime.UtcNow.AddSeconds(90);
                        k.Hits.AddRange(hits);
                        k.Count = n;
                        k.State = state;
                        k.Said = n == 0 && state == "browser" ? null : res;
                    }
                    finally { k.Done = true; }
                });
                if (both) jobs.Add(delegate
                {
                    string state;
                    int n;
                    List<Web.Hit> hits = new List<Web.Hit>();
                    Web.BrowserSearch(WebShelf.Pane(ctx).OpenSearch, null, k.Query, recent, ctx.Ct, hits, "Bing", out n, out state);
                    if (state == "refused") Web.SecondRest = DateTime.UtcNow.AddMinutes(10);
                    lock (k.Late) k.Late.AddRange(hits);
                });
            }
            int next = 0;
            List<Thread> lanes = new List<Thread>();
            for (int i = 0; i < Math.Min(3, jobs.Count); i++)
            {
                Thread t = new Thread(delegate()
                {
                    if (!WebShelf.TakePane(3, ctx.Ct)) return;
                    try
                    {
                        while (true)
                        {
                            int k = Interlocked.Increment(ref next) - 1;
                            if (k >= jobs.Count || ctx.Ct.IsCancelled) break;
                            try { jobs[k](); } catch (Exception) { }
                        }
                    }
                    finally { WebShelf.LeavePane(); }
                });
                t.IsBackground = true;
                t.Start();
                lanes.Add(t);
            }
            Stopwatch since = null;
            while (lanes.Exists(delegate(Thread t) { return t.IsAlive; }) && !ctx.Ct.IsCancelled)
            {
                Thread.Sleep(20);
                if (!Array.TrueForAll(asks, delegate(Asked k) { return k.Done; })) continue;
                if (since == null) since = Stopwatch.StartNew();
                if (since.ElapsedMilliseconds > 1500) break;
            }
            foreach (Asked k in asks) lock (k.Late) k.Beside.AddRange(k.Late);
        }

        static void Drawn(ToolContext ctx, List<Web.Hit> more, int most, List<Web.Hit> open, List<WebDoc> all, List<Web.Hit> rest)
        {
            if (more.Count == 0) return;
            if (ctx.Ui != null) ctx.Ui.Phase("Reading " + more.Count + (more.Count == 1 ? " more page" : " more pages"));
            WebDoc[] docs = new WebDoc[more.Count];
            List<Thread> lanes = new List<Thread>();
            for (int i = 0; i < docs.Length; i++)
            {
                int k = i;
                Thread t = new Thread(delegate()
                {
                    try { docs[k] = more[k].Closed ? WebShelf.ByClick(ctx, more[k]) : WebShelf.FromPane(ctx, more[k].Address, false); }
                    catch (Exception) { }
                });
                t.IsBackground = true;
                t.Start();
                lanes.Add(t);
            }
            Stopwatch clock = Stopwatch.StartNew();
            foreach (Thread t in lanes) while (t.IsAlive && clock.ElapsedMilliseconds < most && !ctx.Ct.IsCancelled) t.Join(30);
            WebDoc[] now = (WebDoc[])docs.Clone();
            for (int i = 0; i < now.Length; i++)
            {
                if (now[i] == null || !now[i].Ok) continue;
                rest.Remove(more[i]);
                more[i].Snippet = more[i].Snippet.Replace("(could not be opened) ", "");
                open.Add(more[i]);
                all.Add(now[i]);
            }
            if (ctx.Ui != null) ctx.Ui.Phase("");
        }

        ToolOutcome Read(ToolContext ctx, List<Web.Hit> hits, string what, string asked, string notes)
        {
            List<Web.Hit> open = new List<Web.Hit>(), rest = new List<Web.Hit>();
            Dictionary<string, int> hosts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (Web.Hit h in hits)
            {
                string host = h.Host;
                int n;
                hosts.TryGetValue(host, out n);
                if (h.Closed && Web.Guess(h) == null) rest.Add(h);
                else if (open.Count < 7 && n < 2 && host.Length > 0 && !Unread.IsMatch(host) && !Net.IsLocal(h.Url)) { hosts[host] = n + 1; open.Add(h); }
                else rest.Add(h);
            }
            if (open.Count == 0 && !WebFetchTool.Paned(ctx)) return null;
            if (ctx.Ui != null && open.Count > 0) ctx.Ui.Phase("Reading " + open.Count + (open.Count == 1 ? " page" : " pages"));
            WebDoc[] docs = WebFetchTool.Load(ctx, open.ConvertAll(delegate(Web.Hit h) { return h.Address; }), null, false, 5500, false, 4);
            if (ctx.Ui != null) ctx.Ui.Phase("");
            if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.").Brief("Stopped");
            StringBuilder sb = new StringBuilder("Searched for ").Append(asked).Append(" and read the best pages for: ").Append(what).Append('\n');
            if (notes.Length > 0) sb.Append(notes).Append('\n');
            int good = 0, at = 0;
            HashSet<string> read = new HashSet<string>();
            HashSet<string> said = new HashSet<string>();
            List<string> twice = new List<string>();
            List<WebDoc> all = new List<WebDoc>(docs);
            List<Web.Hit> later = new List<Web.Hit>();
            bool again = false;
            for (int i = 0; ; i++)
            {
                if (i >= open.Count)
                {
                    if (again || good >= 2 || !WebFetchTool.Paned(ctx) || ctx.Ct.IsCancelled) break;
                    again = true;
                    List<Web.Hit> more = later.GetRange(0, Math.Min(3, later.Count));
                    foreach (Web.Hit x in rest) if (more.Count < 3 && x.Closed && x.From != null && !Unread.IsMatch(x.Host) && !open.Contains(x) && !more.Contains(x)) more.Add(x);
                    Drawn(ctx, more, good == 0 ? 7000 : 4000, open, all, rest);
                    if (i >= open.Count) break;
                }
                WebDoc d = all[i];
                Web.Hit h = open[i];
                int found = 0;
                string got = null;
                if (!again && !h.Closed && (d.Ok ? !d.Drawn && d.Page != null && d.Page.Hollow && !d.Page.Facts.Exists(delegate(string x) { return x.StartsWith("Product", StringComparison.Ordinal); }) : d.Block == "limited" || d.Block == "refused" || d.Block == "bot"))
                {
                    if (!WebShelf.Shut(h.Address)) later.Add(h);
                    rest.Insert(Math.Min(at++, rest.Count), h);
                    if (!d.Ok) h.Snippet = "(could not be opened) " + h.Snippet;
                    continue;
                }
                if (d.Ok && !read.Add(Same(d.Final ?? d.Url))) continue;
                if (d.Ok && good < 5 && d.Text.Length > 150) { got = d.Text.Length < 1500 ? d.Text : Passages.Find(d.Blocks, what, good < 2 ? 1900 : 1300, out found); if (d.Text.Length >= 1500 && found == 0) got = null; }
                string link = h.Closed ? d.Final ?? d.Url : h.Url;
                if (got != null && (got = SeenPages.Fresh(ctx, link, got)) == null) { twice.Add("- " + (h.Title.Length > 0 ? h.Title : link) + ", " + link); continue; }
                if (got != null)
                {
                    string gist = Regex.Replace(got, @"\W+", "").ToLowerInvariant();
                    if (gist.Length > 80 && !said.Add(gist.Length > 300 ? gist.Substring(0, 300) : gist)) { twice.Add("- " + (h.Title.Length > 0 ? h.Title : link) + ", " + link); continue; }
                }
                if (got == null) { rest.Insert(Math.Min(at++, rest.Count), h); if (!d.Ok && d.Block != null) h.Snippet = "(could not be opened) " + h.Snippet; continue; }
                good++;
                string date = d.Page == null ? "" : d.Page.Modified.Length > 0 ? "updated " + d.Page.Modified : d.Page.Published.Length > 0 ? "published " + d.Page.Published : "";
                if (date.Length == 0 && h.Date != null) date = h.Date;
                sb.Append('\n').Append(good).Append(". ").Append(h.Title.Length > 0 ? h.Title : d.Page != null ? d.Page.Title : h.Address).Append(date.Length > 0 ? " (" + date + ")" : "").Append('\n').Append(link).Append('\n');
                if (d.Page != null) foreach (string f in d.Page.Facts) sb.Append(f.Length > 400 ? f.Substring(0, 400) + "..." : f).Append('\n');
                sb.Append(got.Trim()).Append('\n');
            }
            if (good == 0 && twice.Count == 0) return null;
            if (twice.Count > 0) sb.Append("\nRead too, and what they say about this stands in the other web results here:\n").Append(string.Join("\n", twice.ToArray())).Append('\n');
            if (rest.Count > 0)
            {
                sb.Append("\nNot read").Append(rest.GetRange(0, Math.Min(6, rest.Count)).Exists(delegate(Web.Hit h) { return h.Closed; }) ? " (" + Web.ShortNote + ")" : "").Append(":\n");
                for (int i = 0; i < Math.Min(6, rest.Count); i++) sb.Append("- ").Append(rest[i].Title).Append(", ").Append(rest[i].Address).Append(rest[i].Snippet.Length > 0 ? ": " + (rest[i].Snippet.Length > 140 ? rest[i].Snippet.Substring(0, 140) + "..." : rest[i].Snippet) : "").Append('\n');
            }
            return ToolOutcome.Ok(sb.ToString(), "Read " + good + (good == 1 ? " page" : " pages"));
        }
    }
}
