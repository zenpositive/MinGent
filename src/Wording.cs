using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class WordLine
    {
        public string Kind, Text;
        public WordLine(string kind, string text) { Kind = kind; Text = text; }
        public bool Title { get { return Kind == "heading" || Kind == "button" || Kind == "label"; } }
    }

    static class Wording
    {
        const RegexOptions On = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        static readonly KeyValuePair<string, Regex>[] Shapes =
        {
            Sign("says what it is not first", @"\bnot (?:just|only|merely|simply) [^.!?]{3,60}(?:[,;]| but\b|\. )|\b(?:isn't|is not|aren't) (?:just |only |about )[^.!?]{3,60}[.,;] ?(?:it's|it is|they're)\b|\bless [\w ]{3,20}, more [\w ]{3,20}|\bmore than (?:just )?an? [\w ]{3,24}[.,:;] (?:it's|it is|they're|we're|this is)\b|\brather than (?:just|simply)\b"),
            Sign("counts up what is missing", @"\bno [\w' -]{2,30}(?:[.,]|,? and) (?:and )?(?:no|nothing|zero)\b|(?:^|[.!] )(?:zero|no) [\w-]+(?: [\w-]+)?[.!]$|\bno [\w' ]{2,20}, just\b|\bwithout the (?:hassle|fuss|stress|noise|guesswork|headache)"),
            Sign("sounds deep instead of saying something", @"\bat its core\b|\bat the heart of\b|\bwhat (?:really|truly) matters\b|\bthat's the (?:point|magic|beauty|whole idea)\b|\bthe real (?:win|magic|question)\b|\bwhere [\w' ]{3,24} meets? [\w' ]{3,24}|\bthe (?:art|power|future|science) of [\w ]{3,24}|\ba (?:testament|love letter|celebration) (?:to|of)\b"),
            Sign("announces instead of telling", @"^(?:meet|introducing|say hello to|imagine|welcome to|discover|experience|explore)\b|\bhere's the thing\b|\bthe good news\b|\blet's (?:dive|explore|face it)\b|\bwhether you're\b|\bready to [\w ]{3,40}\?|\blook no further\b"),
            Sign("a phrase from advertising", @"\b(?:built|made|designed|engineered) (?:for|to) (?:low|speed|scale|last|performance|simplicity|comfort|perform|impress)\b|\b(?:to|at) the next level\b|\bstart your journey\b|\bpeace of mind\b|\bmade (?:simple|easy)\b|\bevery (?:detail|step of the way)\b|\bwith (?:care|love|intention|you in mind)\b|\bin today's\b|\bworld[- ]class\b|\bstate[- ]of[- ]the[- ]art\b|\bcutting[- ]edge\b|\bgame[- ]chang\w+|\bone[- ]stop\b|\ball in one place\b|\bnestled in\b|\bin plain terms\b|\bwhat comes next\b|\ba real difference\b"),
            Sign("three words because three sound good", @"^\W*[a-z]+(?:[.,] | and )[a-z]+(?:[.,] (?:and )?| and )[a-z]+\W*$"),
            Sign("an ending that only comments", @", (?:ensuring|making sure|allowing you|helping you|giving you|creating a|reflecting|highlighting|underscoring|showcasing|fostering) [^.!?]{8,}"),
            Sign("a claim nobody can check", @"\b(?:trusted|loved) by\b|\bjoin (?:over )?[\d,.]+k?\+?\b|\b[\d,.]+k?\+ (?:happy|users|customers|teams|clients)\b|\b(?:industry|market)[- ]leading\b|\baward[- ]winning\b|\b(?:4\.\d|5)\s?/\s?5\b"),
            Sign("a leftover or a stand-in", @"\blorem ipsum\b|\b(?:john|jane) doe\b|\bacme\b|\b123 main\b|\byour (?:text|tagline|company name) here\b|\bi hope this helps\b|\bas an ai\b|\bcertainly!|\bgreat question\b")
        };

        static readonly Regex Worn = new Regex(@"\b(seamless(?:ly)?|effortless(?:ly)?|elevat(?:e|es|ed|ing)|unlock\w*|unleash\w*|empower\w*|streamlin\w+|harness\w*|leverag\w+|robust|genuine(?:ly)?|thoughtful(?:ly)?|meaningful(?:ly)?|quietly|dependable|timeless|bespoke|curated|crafted|handcrafted|tailored|holistic|vibrant|pivotal|crucial|delve\w*|showcas\w+|underscor\w+|foster\w*|tapestry|testament|landscape of|reimagin\w+|redefin\w+|revolutioni[sz]\w*|supercharg\w+|unparalleled|meticulous(?:ly)?|intentional(?:ly)?|polished|steady|clarity|journey)\b", On);
        static readonly Regex Dash = new Regex(@"\s\u2014\s|\w\u2014\w|\s\u2013\s(?!\d)", On);
        static readonly Regex Picture = new Regex(@"[\u2600-\u27BF]|\uD83C[\uDC00-\uDFFF]|\uD83D[\uDC00-\uDFFF]|\uD83E[\uDD00-\uDFFF]", RegexOptions.CultureInvariant);

        static KeyValuePair<string, Regex> Sign(string what, string pattern) { return new KeyValuePair<string, Regex>(what, new Regex(pattern, On)); }

        static string Quote(string s) { return "\"" + (s.Length > 64 ? s.Substring(0, 62).TrimEnd() + "\u2026" : s) + "\""; }

        static bool Given(ToolContext ctx, string text)
        {
            if (ctx == null || ctx.Session == null) return false;
            StringBuilder said = new StringBuilder();
            foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "user" && !m.Hidden) said.Append(' ').Append((m.Text ?? "").ToLowerInvariant());
            string all = said.ToString();
            foreach (Match w in Regex.Matches(text.ToLowerInvariant(), @"\p{L}{3,}")) if (w.Value != "and" && all.IndexOf(w.Value, StringComparison.Ordinal) < 0) return false;
            return true;
        }

        public static List<string> Signs(List<WordLine> lines, ToolContext ctx)
        {
            List<string> found = new List<string>();
            foreach (KeyValuePair<string, Regex> s in Shapes)
            {
                List<string> hits = new List<string>();
                foreach (WordLine l in lines)
                {
                    Match m = s.Value.Match(l.Text);
                    if (!m.Success || hits.Count == 3) continue;
                    if (s.Key.StartsWith("three words", StringComparison.Ordinal) && (!l.Title && l.Text.Length > 60 || Given(ctx, m.Value))) continue;
                    hits.Add(Quote(l.Text.Length <= 64 ? l.Text : m.Value.Trim()));
                }
                if (hits.Count > 0) found.Add(s.Key + ": " + string.Join(", ", hits.ToArray()));
            }
            List<string> worn = new List<string>();
            int dashes = 0, length = 0, loud = 0, pictures = 0;
            List<string> stops = new List<string>(), capitals = new List<string>();
            foreach (WordLine l in lines)
            {
                foreach (Match m in Worn.Matches(l.Text)) { string w = m.Value.ToLowerInvariant(); if (!worn.Contains(w)) worn.Add(w); }
                dashes += Dash.Matches(l.Text).Count;
                length += l.Text.Length;
                if (l.Text.EndsWith("!", StringComparison.Ordinal)) loud++;
                if (l.Title && Picture.IsMatch(l.Text)) pictures++;
                string t = l.Text.Trim();
                if (l.Kind == "heading" && Regex.IsMatch(t, @"[^.]\.$") && t.IndexOf(". ", StringComparison.Ordinal) < 0 && t.Length < 90) stops.Add(t);
                if (l.Kind == "heading")
                {
                    string[] w = t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    int big = 0, all = 0;
                    for (int i = 1; i < w.Length; i++) { if (w[i].Length < 4 || !char.IsLetter(w[i][0])) continue; all++; if (char.IsUpper(w[i][0]) && !char.IsUpper(w[i][w[i].Length - 1])) big++; }
                    if (all >= 2 && big == all) capitals.Add(t);
                }
            }
            List<WordLine> items = lines.FindAll(delegate(WordLine l) { return l.Kind == "item"; });
            int same = 0;
            foreach (WordLine l in items) { Match m = Regex.Match(l.Text, @"^([^.!?]{8,70})[.!?] \S"); if (m.Success && m.Groups[1].Value.Split(' ').Length <= 10) same++; }
            if (items.Count >= 5 && same * 5 >= items.Count * 3) found.Add("every point of the list is built the same way, a short claim and then a sentence that reassures: " + Quote(items[0].Text));
            if (worn.Count > 1) found.Add("worn-out words: " + string.Join(", ", worn.GetRange(0, Math.Min(8, worn.Count)).ToArray()));
            if (dashes > 2 && dashes > length / 500) found.Add(dashes + " dashes that glue sentences together: use a full stop, a comma or \"because\"");
            if (stops.Count > 1) found.Add("full stops after headings: " + Quote(stops[0]) + ", " + Quote(stops[1]));
            if (capitals.Count > 1) found.Add("Headings With Capitals Like This: " + Quote(capitals[0]));
            if (loud > 2) found.Add(loud + " exclamation marks");
            if (pictures > 0) found.Add("emoji in headings or buttons");
            return found;
        }

        public static List<WordLine> Lines(object found)
        {
            List<WordLine> l = new List<WordLine>();
            foreach (object o in found as List<object> ?? new List<object>())
            {
                List<object> p = o as List<object>;
                if (p == null || p.Count < 2) continue;
                string t = Regex.Replace(p[1] as string ?? "", @"\s+", " ").Trim();
                if (t.Length > 0) l.Add(new WordLine(p[0] as string ?? "text", t));
            }
            return l;
        }

        public static List<WordLine> Split(string text)
        {
            List<WordLine> l = new List<WordLine>();
            bool code = false;
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                string t = raw.Trim();
                if (t.StartsWith("```", StringComparison.Ordinal)) { code = !code; continue; }
                if (code || t.Length < 2 || Regex.IsMatch(t, @"^[|\s:-]+$|^!\[|^<")) continue;
                bool head = t.StartsWith("#", StringComparison.Ordinal), item = Regex.IsMatch(t, @"^[-*+]\s");
                t = Regex.Replace(t, @"^(#+|[-*+]|\d+[.)]|>)\s+", "");
                t = Regex.Replace(t, @"\[([^\]]*)\]\([^)]*\)", "$1").Replace("**", "").Replace("`", "");
                if (t.StartsWith("|", StringComparison.Ordinal)) continue;
                if (t.Length > 1) l.Add(new WordLine(head ? "heading" : item ? "item" : "text", t));
            }
            return l;
        }

        const int Most = 110, Room = 9000;

        public const string Editor = "You are a copy editor. After you, a text sounds like a person wrote it who does this work every day, in the language it is written in.";

        const string Ask = "Read it the way a customer would. Change a line only when it sounds like advertising or like a machine:\n" +
            "- it first says what the thing is not, or counts up what is missing (\"not just X, but Y\", \"No X. No Y. Just Z.\", \"more than an X\")\n" +
            "- it sounds deep, announces something or praises, and gives no fact (\"at its core\", \"where X meets Y\", \"Meet\", \"Whether you're\", seamless, effortless, crafted, thoughtful, genuine, elevate, unlock)\n" +
            "- it tells a little story or builds up to a punchline where the fact would do (\"Somebody sent in a fix. The fix was a backdoor.\", \"If you count them all, it's more than 1,500\"): the fact comes first\n" +
            "- three words stand in a row only because three sound good, or a clause at the end only comments (\", ensuring ...\")\n" +
            "- it repeats the heading above it, or it could stand in front of any other business\n" +
            "- every point of a list has the same shape (a short claim, then a sentence that reassures), or a selling point has no verb (\"720p to 4K, built for low delay\")\n" +
            "- a heading, menu entry or button is clever instead of clear, so that people only understand it afterwards\n" +
            "- dashes hold it together, or a heading or button ends with a full stop\n" +
            "Write instead what someone who does this work would tell a customer: what it is, what happens, how long, how much, when, where. Plain words, the words of the trade, sentences of different length. Titles in sentence case.\n" +
            "Leave alone: facts, names, numbers, prices, quotations, contracts and legal lines, addresses and contact lines, labels, the customer's own wording, gaps like [price], and every line that is fine. The entries of a CV, a form, a table, a programme or a price list are short and need no verb (\"Repair of packaging machines, Finland and Estonia\"). Never add a fact. Stay at about the same length, so that it still fits its place. If a line has nothing to say, put - and it is taken out.\n" +
            "Answer only with the lines you change, each as its number, a colon and the new text. If all of it reads well, answer only: Good as it is.";

        public static string Edit(ToolContext ctx, string kind, List<WordLine> lines) { return Edit(ctx, kind, lines, "Checking how the text reads"); }

        public static string Edit(ToolContext ctx, string kind, List<WordLine> lines, string phase)
        {
            if (!SecondLook.Able(ctx)) return "";
            List<WordLine> todo = new List<WordLine>();
            int room = Room, words = 0;
            HashSet<string> read;
            lock (ctx.Session.Read) read = new HashSet<string>(ctx.Session.Read);
            foreach (WordLine l in lines)
            {
                if (l.Text.Length < 3 || !Regex.IsMatch(l.Text, @"\p{L}{2}") || read.Contains(l.Text)) continue;
                if (todo.Count == Most || (room -= l.Text.Length + 14) < 0) break;
                if (todo.Exists(delegate(WordLine x) { return x.Text == l.Text; })) continue;
                todo.Add(l);
                words += l.Text.Split(' ').Length;
            }
            if (words < 12) return "";
            lock (ctx.Session.Read)
            {
                if (ctx.Session.Read.Count > 4000) ctx.Session.Read.Clear();
                foreach (WordLine l in todo) ctx.Session.Read.Add(l.Text);
            }
            StringBuilder sb = new StringBuilder("All the words of a " + kind + ", in reading order:\n");
            for (int i = 0; i < todo.Count; i++) sb.Append(i + 1).Append(" [").Append(todo[i].Kind).Append("] ").Append(todo[i].Text).Append('\n');
            if (todo.Exists(delegate(WordLine x) { return x.Kind == "voice"; }))
            {
                StringBuilder around = new StringBuilder();
                foreach (WordLine l in lines) if (l.Kind == "voice" && around.Length < 3000 && !todo.Exists(delegate(WordLine x) { return x.Text == l.Text; })) around.Append("- ").Append(l.Text).Append('\n');
                if (around.Length > 0) sb.Append("\nThis is spoken in it too. It was read before and stays, so no other line says it again:\n").Append(around);
            }
            string said = SecondLook.Ask(ctx, Editor, Ask, sb.ToString().TrimEnd(), null, phase);
            if (said == null) return "";
            StringBuilder r = new StringBuilder();
            int n = 0;
            foreach (Match m in Regex.Matches(said, @"^\s*(\d{1,3})\s*(?:\[\w+\])?\s*[:.)]\s*(.+?)\s*$", RegexOptions.Multiline))
            {
                int k;
                if (!int.TryParse(m.Groups[1].Value, out k) || k < 1 || k > todo.Count) continue;
                string now = Regex.Replace(m.Groups[2].Value.Trim(), @"^\[\w+\]\s*", ""), old = todo[k - 1].Text;
                if (now == old || now.Length > old.Length * 2.2 + 60 || old.Length > 160 && now.Length > 2 && now.Length < old.Length * 0.4) continue;
                bool gone = now == "-" || now == "\u2013" || now == "\u2014";
                if (!gone) lock (ctx.Session.Read) ctx.Session.Read.Add(now);
                r.Append("- \"").Append(old).Append("\" -> ").Append(gone ? "take it out" : "\"" + now + "\"").Append('\n');
                n++;
            }
            return n == 0 ? "" : "\nA copy editor went over the words. Put these in, unless one changes a fact or goes against what the user wrote:\n" + r;
        }

        public static string Note(List<string> signs)
        {
            return signs.Count == 0 ? "" : "The words sound generated here. Say it plainly, or leave it out:\n- " + string.Join("\n- ", signs.ToArray()) + "\n";
        }

        public static string Document(ToolContext ctx, string file, string text)
        {
            string f = file.ToLowerInvariant();
            string kind = f.EndsWith(".docx", StringComparison.Ordinal) || f.EndsWith(".pdf", StringComparison.Ordinal) ? "document" : f.EndsWith(".pptx", StringComparison.Ordinal) ? "slide deck" : null;
            if (kind == null || ctx.Session == null || ctx.Session.IsHelper) return "";
            List<WordLine> l = Split(text);
            string signs = Note(Signs(l, ctx)), edit = Edit(ctx, kind, l);
            return signs.Length + edit.Length == 0 ? "" : "\n\n" + (signs + edit).Trim();
        }
    }
}
