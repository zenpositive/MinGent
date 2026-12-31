using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class Seen
    {
        public int Times;
        public ImageData Best;
    }

    sealed class Aside
    {
        public string Text = "";
        public Action Drop;
        public volatile bool Done;
    }

    static class SecondLook
    {
        [ThreadStatic] public static string Wished;
        public const string Lead = "A second designer who saw only the request and the pictures says:";
        const int Rounds = 1, Seconds = 150;
        public const string IdeaLead = "A proposal from a second designer for this job. The user's own words and any look the project already has come first; otherwise build this, or something better:";

        public const string PartMaker = "You design things that are made on a 3D printer, and people buy them because they work well and look good.";
        public const string PartIdea = "First go through how it is used: what it holds or touches, how that goes in and comes out, what pulls and pushes on it, and what keeps it from falling out, tipping over, slipping or filling with water. Then think of three quite different basic shapes that do this, at most one of them the usual one. Choose the one that does the job best and that people would like to own. Keep all that to yourself: your answer describes only the chosen one, in at most 150 words, so that a modeller can build it: how it does its job, the main form and how it is made (revolved, swept, lofted, one bent ribbon, a shell), the main sizes in mm, which side lies on the printer, and the one detail people will remember. One piece if it can be done, otherwise as few as possible. No boards and posts, no box on a box, no discs on a pole. If it is a plain technical part, describe the simplest sound shape instead.";

        public const string ShopMaker = "You design things that people build at home from boards, sheets, bought hardware and printed parts, and they do it because the result works well and looks good.";
        public const string ShopIdea = "First go through how it is used: what it holds or touches, how that goes in and comes out, what pulls and pushes on it, and what keeps it from tipping over, leaning sideways, sagging or rotting. Then think of three quite different ways to build it, at most one of them the usual one. Choose the one that works best, that can be built with the tools the request names (otherwise a saw, a drill and a screwdriver), and that people would like to have around. Keep all that to yourself: your answer describes only the chosen one, in at most 170 words, so that a modeller can build it: how it does its job, every part with its material and main sizes in mm, how the parts are joined, and the one detail people will remember. As few parts and as few different materials as possible, in sizes that shops sell.";

        public const string Part = "You design things that are made on a 3D printer, and people buy them because they work well and look good. Someone else modelled a part. You see what was asked for, how the maker describes it, and pictures.";
        public const string PartAsk = "Judge it like a customer who likes the idea and has the printed thing in hand. What has to change before you would buy it? At most three points, the worst first, each with the place, what is wrong and the smallest change that puts it right. What counts, in this order:\n" +
            "1. It can't do its job. Go through how it is used: how things go in and come out, what keeps them there, what tips, slips, snags, blocks or collects water.\n" +
            "2. Something looks broken or unfinished: steps, slivers, spikes, gaps, bits that float or poke out, edges left raw.\n" +
            "3. Something is clumsy: too thick, too thin, out of proportion, stuck on instead of growing out of the rest.\n" +
            "Stay with the maker's idea. Another concept, another style or other sizes for their own sake are not your job, and neither are wall thickness, strength and supports, which are measured. If it is good, answer only: Good as it is.";

        public const string DesignMaker = "You plan and choose designs for a customer. You go by the subject, by the people who use it and by the rules you are given, not by your own taste.";

        public static string DesignIdea(string kind)
        {
            if (kind == "page")
                return "Plan this page in at most 200 words, so that someone can build it. Decide from the subject and from why people come, not from habit: two different subjects must not end up with the same page. Say:\n" +
                    "- what people come for, and whether they fall for it (a concert, a brand, food, a place to stay), look something up and compare (a club, a clinic, a school, a service, hosting, a shop) or read\n" +
                    "- how loud: loud (one picture or huge letters fill the first screen), plain (a title of normal size and what people need at once) or quiet (for reading). Most everyday things are plain\n" +
                    "- how much: only one screen, the facts and the way there, or everything people ask before they decide. Then the sections in order, one line each, with what really stands in them (offers line by line, what is included, how it goes, times, prices, people, questions)\n" +
                    "- what it shows. A photograph only if there can be a good one of exactly this, then with two or three plain English words to search for it. Anything that is software shows its own main screen: say which one, with five to eight entries as people would really have them. Otherwise icons (name four to eight), a list of real things, a table or a chart of real figures\n" +
                    "- the headline in the words a sign over the door would have, and one strong colour that belongs to the subject, as hex\n" +
                    "- the typefaces: the entry of this list that fits best, a calm one for plain and quiet pages: " + DesignGuide.AllFaces() + "\n" +
                    "- one small thing people will like about it, made of real content: in a loud page a moment to show others (before and after under a line that is dragged, a list whose pictures follow the pointer, a split-flap board, a route that draws itself), in a plain one something that helps (what is open now, a small calculator, the next date on top). Only if it fits\n" +
                    "The user's own words and any look the project already has come first. Invent no facts, no introduction, no alternatives.";
            if (kind == "sheet" || kind == "slides")
                return (kind == "sheet" ? "Plan this sheet in at most 150 words, so that someone can build it. A layout program works it out from one photograph, and the colours come from that photograph, so don't describe layout or colours. Say:\n" : "Plan this presentation in at most 220 words, so that someone can build it. A layout program works the title slide out from one photograph, and the colours come from that photograph, so don't describe its layout or colours. Say:\n") +
                    "- the photograph" + (kind == "slides" ? " for the title" : "") + ": one clear subject seen whole with calm ground around it, taken from this subject's own world and not the first one everybody would take, and two or three plain English words to search for it. If a photograph is wrong here, say so and give ground, text and accent as hex values instead\n" +
                    "- the headline: " + (kind == "sheet" ? "one to four words, huge; then the facts people need, in the order they need them" : "at most five words") + ". In the language of the " + (kind == "sheet" ? "sheet" : "talk") + "\n" +
                    "- the typefaces: the entry of this list that fits the subject best: " + DesignGuide.AllFaces() + "\n" +
                    (kind == "slides" ? "- the slides after the title, one line each: the thought as a sentence, and what shows it (a chart of what, a photograph of what, one number, a few short points, a comparison). What people should remember comes last\n" : "- if it is a sheet with a lot of text, like a menu or a programme: how the text is ordered and what is set largest\n") +
                    "The user's own words and any look the project already has come first. Invent no facts and no figures, no introduction, no alternatives.";
            if (kind == "video") return FilmGuide.Idea();
            if (kind == "picture")
                return "Say in at most 90 words what a picture editor should do with this picture so that people stop and look: what it is about, the crop, the light, the colour, what goes. No effects, nothing people would notice as edited. If the user asked for one exact change, say only how to do that well.";
            if (kind == "document")
                return "Plan this document in at most 150 words, so that someone can set it. It is paper for people who read it to know or decide something: black on white, one or two typefaces, order by space, alignment and the weight of the type. No title picture, no coloured or tinted ground, no boxes, no columns of three, no numbers like 01 in front of things. Say:\n" +
                    "- the first lines, word for word: what came out or what is asked for\n" +
                    "- then the order of the rest, one line each, and which form each takes: a sentence, a table (which columns) or a chart (of what, and what it should show). A chart only where the shape of the figures matters\n" +
                    "- the one thing that is found first, and what makes it so: its size, its weight or its place\n" +
                    "- how many pages, and what belongs at the foot of the last one\n" +
                    "- one strong colour from the subject or the sender as hex, and the one or two places for it, or none\n" +
                    "The user's own words and the look of papers they already have come first. Invent no facts and no figures, no introduction, no alternatives.";
            string what = kind == "sheet" ? "printed sheet or post" : kind == "slides" ? "slide deck" : kind == "document" ? "document" : "page";
            string space = kind == "sheet" ? "sheet" : kind == "slides" ? "slide" : "screen";
            return "Think of three quite different ideas for how this " + what + " could look, each taken from the subject's own world and none of them the usual one. Choose the one that makes people stop and look and that comes out beautiful with real photographs or prints, type, colour and space alone. Describe only that one, in at most 190 words, so that someone can build it:\n" +
                "- the idea in one sentence: what the ground is that everything stands on\n" +
                "- what is huge, what stands beside it, how the rest is laid out" + (kind == "slides" ? ", for the loud slides and the quiet ones" : "") + "\n" +
                (kind == "document" ? "" :
                    "- the picture, as two or three plain words to look for a real photograph or an old print with (nothing is drawn in code), and how it is used. A picture that carries the design fills the " + space + " to its edges, with the type in its calm places or partly behind the subject; a framed picture under a headline is what everyone does\n") +
                "- the typefaces, and ground, text and one accent as hex values. They belong to this subject: its season, its light, its material, its paint" + (kind == "document" ? "" : ". If a photograph carries the design, name the tones you expect in it, because the final values are taken out of the picture") + "\n" +
                "- the one detail people would show others\n" +
                "The user's own words and any look the project already has come first. Invent no facts, no introduction, no alternatives.";
        }

        public static string Critic(string kind) { return "You check a " + kind + " for a customer before it goes out. You go by what can be seen in the pictures and by the rules you are given. Your own taste doesn't count."; }

        public static string CriticAsk(string kind)
        {
            if (kind == "video") return FilmGuide.Ask;
            return "What has to change before it goes out? At most three points, the worst first, each with the place, what is wrong and the smallest change that puts it right. What counts, in this order:\n" +
                "1. People don't see within seconds what this is and what to do, or its loudness doesn't fit the subject: an everyday thing that opens like a fashion brand, an event that looks like a form, a page with next to nothing on it where people came to compare. Say what should change.\n" +
                "2. Something looks broken or careless: crowded, loose, the same gap everywhere, out of line, cut off, too small, text on a busy place (ask for another place, another crop or a darker picture, never for a box, band or strip behind words on a photograph), a picture that doesn't fit or is drawn in code.\n" +
                "3. A part of it could stand on anyone's " + kind + ", or says in another form what already stands there: say what of the subject belongs in its place, or that it goes. " + (kind == "web page" ? "In a page where people look things up it is usually better to answer one of their questions there than to leave a heading with a single sentence" : "Taking something out is often the best change") + ".\n" +
                (kind == "web app" ? "4. People can't see how to do the one thing they came for, a control does nothing or doesn't say what it does, a state is missing (empty, chosen, done), or the phone version is only squeezed.\n"
                    : kind == "web page" ? "4. People came to look something up or to compare, and what they ask before they decide stays open: how it works, what it includes, who it is for, when, where exactly, how to begin. Name the question and the section where the answer goes. What only the customer can know stands there as a gap in [brackets], and gaps are fine: don't report them. A page that was asked for as simple or that only announces one thing may be short.\n5. The phone version is only stacked, not designed, or the first screen could belong to anyone. You see still pictures, so say nothing about movement.\n"
                    : kind == "slide deck" ? "4. A slide carries more than one thought, or can't be read from the back of the room.\n"
                    : kind == "printed sheet or post" ? "4. What, when, where or how much is missing, or it doesn't work from a distance.\n"
                    : kind == "picture" ? "4. The edit shows: a hard or frayed edge, light from two sides, colours that don't belong together, skin or sky that looks treated.\n"
                    : kind == "program window" ? "4. The main action or the thing people work on is not the clearest part of the window.\n"
                    : "4. It looks like a website that was printed: a huge title, cards, buttons, coloured bands, big empty areas. Or a page looks grey: no order between headings, text, tables and margins. Or a heading stands alone at the foot of a page, a table is torn, the last page holds two lines.\n") +
                "Not your job: other colours, other typefaces, more decoration, more pictures, another concept or style. They are chosen already. You see one piece of the work: other files the user asked for, like an icon or a second format, are made separately, so say nothing about them. Don't ask for something to be added unless people can't do what they came for without it. Someone else reads the wording. If it is good, answer only: Good as it is.";
        }

        const string Two = "The first picture is the version before, the ones after it are the new version. Begin your answer with one word, BEFORE or AFTER, for the version you would rather have. Then go on with the new version.\n";

        internal static bool Able(ToolContext ctx)
        {
            if (ctx == null || ctx.Session == null || ctx.Cfg.Backend == null || ctx.Cfg.ContextTokens < 16000 || ctx.Cfg.Model == null) return false;
            if (ctx.Session.SilentLooks > 1 || ctx.Session.HelperKind == "review" || ctx.Session.HelperKind == "explore") return false;
            string p = ctx.Cfg.Model.Provider;
            return p != "engine" && p != "lmstudio" && !ctx.Cfg.Model.Free;
        }

        public static bool Wanted(ToolContext ctx, string name)
        {
            Seen s;
            return Able(ctx) && ctx.Cfg.Vision && (!ctx.Session.Looks.TryGetValue(name, out s) || s.Times < (name.StartsWith("film:", StringComparison.Ordinal) ? 2 : Rounds));
        }

        public static string See(ToolContext ctx, string name, string it, string who, string ask, string about, List<ImageData> pictures, ImageData face)
        {
            Seen s;
            bool again = ctx.Session.Looks.TryGetValue(name, out s) && s.Best != null;
            if (!again) { if (ctx.Session.Looks.Count > 5) ctx.Session.Looks.Clear(); ctx.Session.Looks[name] = s = new Seen(); }
            List<ImageData> all = new List<ImageData>(pictures);
            if (again) all.Insert(0, s.Best);
            string said = Ask(ctx, who, ask, (again ? Two : "") + about, all, "Reviewing how " + it + " looks");
            if (said == null) return "";
            s.Times++;
            Match m = again ? Regex.Match(said, @"\A\W*(BEFORE|AFTER)\b[\W_]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) : Match.Empty;
            bool worse = m.Success && string.Equals(m.Groups[1].Value, "before", StringComparison.OrdinalIgnoreCase);
            if (m.Success) said = said.Substring(m.Length).Trim();
            if (!worse) s.Best = face;
            string note = "\n" + (worse ? "A second designer who saw both versions would rather have the one before this. Go back to its code and change only what was wrong with it. About this one:" : Lead) + "\n" + (said.Length == 0 ? "Good as it is." : said) + "\n";
            if (said.Length < 60 && said.IndexOf("Good as it is", StringComparison.OrdinalIgnoreCase) >= 0) return note;
            return note + "You know the task and the numbers, so skip a point that is wrong or goes against the user's wishes. Put the rest right without giving up the idea" + (again ? ". A point that comes back wasn't solved by making it smaller: change it for good, or take that part out" : "") + ". Then check again.\n";
        }

        public static bool Beside(ToolContext ctx) { return Able(ctx) && Helpers.Parallel(ctx.Cfg) && ctx.RunCt != null; }

        public static string Soon(ToolContext ctx, string name, string it, string who, string ask, string about, List<ImageData> pictures, Func<ToolContext, string> more)
        {
            bool look = name != null;
            if (look)
            {
                if (ctx.Session.Looks.Count > 5) ctx.Session.Looks.Clear();
                ctx.Session.Looks[name] = new Seen { Times = 1 };
            }
            ToolContext own = ctx.CopyFor(ctx.Call);
            CancelToken stop = new CancelToken();
            ctx.RunCt.Register(stop.Cancel);
            own.Ct = stop;
            List<ImageData> all = pictures == null ? null : new List<ImageData>(pictures);
            string file = look ? name.TrimEnd('/', '\\') : "";
            file = file.Substring(file.LastIndexOfAny(new[] { '/', '\\' }) + 1);
            ctx.Session.Beside(Wish(ctx), delegate
            {
                string rest = "", wished = Wished;
                System.Threading.Thread other = more == null || !look ? null : new System.Threading.Thread(delegate() { Wished = wished; try { rest = more(own) ?? ""; } catch (Exception) { } });
                if (other != null) { other.IsBackground = true; other.Start(); }
                else if (more != null) rest = more(own) ?? "";
                string said = look ? Ask(own, who, ask, about, all, null) : null;
                if (other != null) while (!other.Join(200)) if (own.Ct.IsCancelled) return "";
                if (said != null && said.Length < 60 && said.IndexOf("Good as it is", StringComparison.OrdinalIgnoreCase) >= 0) said = null;
                return (said == null ? "" : "Meanwhile a second designer, who saw only the request and the pictures, has looked at " + it + (file.Length > 0 && it.IndexOf(file, StringComparison.OrdinalIgnoreCase) < 0 ? " (" + file + ")" : "") + " as it was at that check, and says:\n" + AgentSession.Defang(said)
                    + "\nYou know the task, the numbers and what has changed since, so skip a point that is wrong, goes against the user's wishes or is put right already. Put the rest right without giving up the idea.") + (rest.Trim().Length > 0 ? (said == null ? "" : "\n\n") + rest.Trim() : "");
            }, stop.Cancel);
            return "\nA second designer is looking at " + it + " too. What they say comes with one of your next results, so go on with what you see yourself.\n";
        }

        public static string Idea(ToolContext ctx, string who, string ask, string brief, string more) { return Idea(ctx, who, ask, brief, more, null); }

        public static List<ImageData> Given(ToolContext ctx, int most)
        {
            List<ImageData> l = new List<ImageData>();
            if (!ctx.Cfg.Vision || ctx.Session == null) return l;
            Msg[] h = ctx.Session.History.ToArray();
            for (int i = h.Length - 1; i >= 0; i--)
            {
                bool theirs = h[i].Role == "user" && !h[i].Hidden;
                if (h[i].Images != null && (theirs || h[i].Role == "tool" && h[i].ToolName == "read_file"))
                    foreach (ImageData d in h[i].Images) if (l.Count < most) l.Add(d);
                if (theirs) break;
            }
            return l;
        }

        public static string Idea(ToolContext ctx, string who, string ask, string brief, string more, List<ImageData> pictures)
        {
            if (!Able(ctx)) return "";
            string said = Ask(ctx, who, ask, "The maker's notes:\n" + (brief.Length > 2000 ? brief.Substring(0, 2000) + " ..." : brief) + (more == null ? "" : "\n" + more.TrimEnd()), ctx.Cfg.Vision ? pictures : null, ask.StartsWith("Plan this film", System.StringComparison.Ordinal) ? "Planning the film" : "Asking a second designer for ideas");
            return said == null ? "" : "\n\n" + IdeaLead + "\n" + said;
        }

        public static double[] Box(ToolContext ctx, ImageData picture)
        {
            if (!Able(ctx) || !ctx.Cfg.Vision) return null;
            string said = Ask(ctx, "You find things in photographs and measure exactly.", "What is this photograph about: which one person, animal, thing or close group? Give the box that just holds all of it, with everything that belongs to it (what it holds, leads, handles, a hat, feet), in percent of the picture's width and height. Answer with four numbers and nothing else: left, top, width, height. If it has no such subject, like a landscape, a room, a pattern or many equal things, or if most of the subject is cut off by the edges, answer: none", null, new List<ImageData> { picture }, "Looking for the subject of the picture", true);
            MatchCollection m = Regex.Matches(said ?? "", @"\d+(?:\.\d+)?");
            if (m.Count < 4) return null;
            double[] v = new double[4];
            for (int i = 0; i < 4; i++) v[i] = double.Parse(m[m.Count - 4 + i].Value, System.Globalization.CultureInfo.InvariantCulture) / 100;
            double x0 = Math.Max(0, v[0] - 0.012), y0 = Math.Max(0, v[1] - 0.012), x1 = Math.Min(1, v[0] + v[2] + 0.012), y1 = Math.Min(1, v[1] + v[3] + 0.012);
            return x1 - x0 < 0.05 || y1 - y0 < 0.05 || (x1 - x0) * (y1 - y0) > 0.94 ? null : new[] { x0, y0, x1 - x0, y1 - y0 };
        }

        public static int Choose(ToolContext ctx, ImageData sheet, int count, string what, out string why)
        {
            why = null;
            if (!Able(ctx) || !ctx.Cfg.Vision) return 1;
            string said = Ask(ctx, DesignMaker, what + " Which one goes out? What counts, in this order: the headline can be read at once; the subject of the picture is well seen, not cut badly and not covered; the edges of a subject that was cut out look clean; it looks bold and made by hand, not like a template. Begin with the number, then one sentence on why. If all of them look bad because the picture is the wrong one, begin with 0 and say in one sentence what the picture should show instead.", null, new List<ImageData> { sheet }, "A second designer chooses a layout", false);
            Match m = Regex.Match(said ?? "", @"\d+");
            int n;
            if (!m.Success || !int.TryParse(m.Value, out n) || n > count) return 1;
            why = Regex.Replace(said.Substring(m.Index + m.Length), @"^[\s.:,)*\u2013\u2014-]+", "").Trim();
            return n;
        }

        public static int Look(ToolContext ctx, ImageData sheet, int count, bool program, bool mixed, out string why)
        {
            why = null;
            if (!Able(ctx) || !ctx.Cfg.Vision) return 1;
            string said = Ask(ctx, DesignMaker, "The sheet shows " + (program ? "the same window of a Windows program in " + count + " looks, numbered" : "the same screen of an app in " + count + " looks, numbered, each on a computer and beside it on a phone") + ". " + (mixed ? "They are built in two ways. Decide first which way fits: what people open it for has to be the biggest thing on it, readable from across the room. Then choose the look. " : "The layout is the same in all of them; you choose the look people will have before their eyes. ") + "What counts, in this order: it belongs to this subject and to the people who use it, at the time of day and in the place where they do; everything can be read without effort, also after an hour; the thing people work on stands out and the rest steps back; it has a character of its own that people would remember. Begin with the number, then one sentence on why.", null, new List<ImageData> { sheet }, "A second designer chooses a look", false);
            Match m = Regex.Match(said ?? "", @"\d+");
            int n;
            if (!m.Success || !int.TryParse(m.Value, out n) || n < 1 || n > count) return 1;
            why = Regex.Replace(said.Substring(m.Index + m.Length), @"^[\s.:,)*\u2013\u2014-]+", "").Trim();
            return n;
        }

        internal static string Ask(ToolContext ctx, string who, string ask, string about, List<ImageData> pictures, string phase) { return Ask(ctx, who, ask, about, pictures, phase, false); }

        internal static string Ask(ToolContext ctx, string who, string ask, string about, List<ImageData> pictures, string phase, bool quick) { return Ask(ctx, who, ask, about, pictures, phase, quick, quick ? 4 : 8); }

        static string Wish(ToolContext ctx)
        {
            string wish = "";
            foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "user" && !m.Hidden && !string.IsNullOrEmpty(m.Text)) wish = m.Text;
            if (!wish.StartsWith("[", StringComparison.Ordinal)) return wish;
            int end = wish.IndexOf('\n');
            return end > 0 && wish.Substring(0, end).TrimEnd().EndsWith("]", StringComparison.Ordinal) ? wish.Substring(end).Trim() : wish;
        }

        internal static string Ask(ToolContext ctx, string who, string ask, string about, List<ImageData> pictures, string phase, bool quick, int least)
        {
            string wish = quick ? null : Wished ?? Wish(ctx);
            if (wish != null && wish.Length == 0) wish = null;
            StringBuilder sb = new StringBuilder();
            if (wish != null) sb.Append("What the customer asked for:\n").Append(wish.Length > 3000 ? wish.Substring(0, 3000) + " ..." : wish).Append("\n\n");
            if (!string.IsNullOrEmpty(about)) sb.Append(about).Append("\n\n");
            sb.Append(ask);
            Msg q = new Msg("user", sb.ToString());
            q.Images = pictures;
            LlmRequest req = new LlmRequest();
            req.System = who;
            req.Messages = new List<Msg> { q };
            string effort = ctx.Cfg.Effort;
            List<string> levels = ctx.Cfg.Model == null ? null : ctx.Cfg.Model.ReasoningOptions;
            string middle = levels != null && !levels.Contains("medium") && levels.Contains("low") ? "low" : "medium";
            req.MaxTokens = Math.Max(6000, Math.Min(ctx.Cfg.MaxOutput, phase == null ? 48000 : 24000));
            req.Effort = quick ? ctx.Cfg.Model == null ? effort : EffortLevels.Nearest("low", levels) ?? effort : effort == "max" || effort == "xhigh" || effort == "high" ? middle : effort;
            req.ShowThinking = false;
            CancelToken stop = new CancelToken();
            if (ctx.Ct != null) ctx.Ct.Register(stop.Cancel);
            using (new System.Threading.Timer(delegate { stop.Cancel(); }, null, (phase == null ? 2 : 1) * Seconds * 1000, System.Threading.Timeout.Infinite))
            {
                if (ctx.Ui != null && phase != null) ctx.Ui.Phase(phase);
                try
                {
                    LlmResult r = ctx.Cfg.Backend.Stream(req, null, stop);
                    string t = r.Error != null || r.Cancelled ? "" : (r.Text ?? "").Trim();
                    if (t.Length < least && !ctx.Ct.IsCancelled) ctx.Session.SilentLooks++;
                    return t.Length < least ? null : t.Length > 4000 ? t.Substring(0, 4000) + " ..." : t;
                }
                catch (Exception) { ctx.Session.SilentLooks++; return null; }
                finally { if (ctx.Ui != null && phase != null) ctx.Ui.Phase(""); }
            }
        }
    }
}
