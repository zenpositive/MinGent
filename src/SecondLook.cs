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

    static class SecondLook
    {
        public const string Lead = "A second designer who saw only the request and the pictures says:";
        const int Rounds = 3, Seconds = 150;
        public const string IdeaLead = "A proposal from a second designer for this job. The user's own words and any look the project already has come first; otherwise build this, or something better:";

        public const string PartMaker = "You design things that are made on a 3D printer, and people buy them because they work well and look good.";
        public const string PartIdea = "First go through how it is used: what it holds or touches, how that goes in and comes out, what pulls and pushes on it, and what keeps it from falling out, tipping over, slipping or filling with water. Then think of three quite different basic shapes that do this, at most one of them the usual one. Choose the one that does the job best and that people would like to own. Keep all that to yourself: your answer describes only the chosen one, in at most 150 words, so that a modeller can build it: how it does its job, the main form and how it is made (revolved, swept, lofted, one bent ribbon, a shell), the main sizes in mm, which side lies on the printer, and the one detail people will remember. One piece if it can be done, otherwise as few as possible. No boards and posts, no box on a box, no discs on a pole. If it is a plain technical part, describe the simplest sound shape instead.";

        public const string Part = "You design things that are made on a 3D printer, and people buy them because they work well and look good. Someone else modelled a part. You see what was asked for, how the maker describes it, and pictures.";
        public const string PartAsk = "Judge it like a customer who likes the idea and has the printed thing in hand. What has to change before you would buy it? At most three points, the worst first, each with the place, what is wrong and the smallest change that puts it right. What counts, in this order:\n" +
            "1. It can't do its job. Go through how it is used: how things go in and come out, what keeps them there, what tips, slips, snags, blocks or collects water.\n" +
            "2. Something looks broken or unfinished: steps, slivers, spikes, gaps, bits that float or poke out, edges left raw.\n" +
            "3. Something is clumsy: too thick, too thin, out of proportion, stuck on instead of growing out of the rest.\n" +
            "Stay with the maker's idea. Another concept, another style or other sizes for their own sake are not your job, and neither are wall thickness, strength and supports, which are measured. If it is good, answer only: Good as it is.";

        public const string DesignMaker = "You are an art director with your own taste. No two of your designs look alike.";

        public static string DesignIdea(string kind)
        {
            if (kind == "page")
                return "Plan this page in at most 180 words, so that someone can build it. A layout program works the first screen out from one photograph, and all colours come from that photograph, so don't describe layout or colours. Say:\n" +
                    "- the photograph: one clear subject seen whole with calm ground around it, taken from this subject's own world and not the first one everybody would take, and two or three plain English words to search for it\n" +
                    "- the headline: at most six words that say what it is, like a sign over the door, not a slogan; the one sentence of facts below it; what the button says. In the language of the page\n" +
                    "- the typefaces: one with character for the headlines that belongs to this subject, one for the text, both on Google Fonts, with weights\n" +
                    "- the sections in order, one line each: what it says and in which form (price list, text, steps in a real order, a picture beside text, things with a picture each, opening hours, questions, contact). Only what the user asked for and what visitors need to decide. The last one is what people should do\n" +
                    "- one detail people would show others, made of real content, if one fits. No decoration, no gadgets\n" +
                    "The user's own words and any look the project already has come first. Invent no facts, no introduction, no alternatives.";
            if (kind == "sheet" || kind == "slides")
                return (kind == "sheet" ? "Plan this sheet in at most 150 words, so that someone can build it. A layout program works it out from one photograph, and the colours come from that photograph, so don't describe layout or colours. Say:\n" : "Plan this presentation in at most 220 words, so that someone can build it. A layout program works the title slide out from one photograph, and the colours come from that photograph, so don't describe its layout or colours. Say:\n") +
                    "- the photograph" + (kind == "slides" ? " for the title" : "") + ": one clear subject seen whole with calm ground around it, taken from this subject's own world and not the first one everybody would take, and two or three plain English words to search for it. If a photograph is wrong here, say so and give ground, text and accent as hex values instead\n" +
                    "- the headline: " + (kind == "sheet" ? "one to four words, huge; then the facts people need, in the order they need them" : "at most five words") + ". In the language of the " + (kind == "sheet" ? "sheet" : "talk") + "\n" +
                    "- the typefaces: one with character for the headlines that belongs to this subject, one for the text, both on Google Fonts, with weights\n" +
                    (kind == "slides" ? "- the slides after the title, one line each: the thought as a sentence, and what shows it (a chart of what, a photograph of what, one number, a few short points, a comparison). What people should remember comes last\n" : "- if it is a sheet with a lot of text, like a menu or a programme: how the text is ordered and what is set largest\n") +
                    "The user's own words and any look the project already has come first. Invent no facts and no figures, no introduction, no alternatives.";
            if (kind == "video")
                return "Plan this video in at most 200 words, so that someone can cut it together from recordings, photographs and short lines of text. Say:\n" +
                    "- what people should have seen at the end, in one sentence, and how long the video is\n" +
                    "- the shots in order, one line each: seconds, what fills the frame and how close, what moves, the words on screen if any (at most six), what is heard. The first shot shows the thing itself. Lengths differ. The last one is the result\n" +
                    "- the one shot people would show others\n" +
                    "- the typeface for the words and the kind of music, both from this subject's own world\n" +
                    "The user's own words and recordings come first. Invent no facts and nothing that would have to be filmed if the user has no such recording. No introduction, no alternatives.";
            if (kind == "picture")
                return "Say in at most 90 words what a picture editor should do with this picture so that people stop and look: what it is about, the crop, the light, the colour, what goes. No effects, nothing people would notice as edited. If the user asked for one exact change, say only how to do that well.";
            if (kind == "app")
                return "Plan this app in at most 200 words, so that someone can build it. Familiar kinds of screens keep the layout people know, and a layout program works each one out from its content, so don't describe layout. Say:\n" +
                    "- who opens it, in what moment, and the one thing they want to see or do first. That is the first screen, as one of these: list (things and what is in the chosen one), dashboard (one big figure and others), table (many records), board (things that move through stages), calendar, settings, focus (one thing huge: a countdown, a timer, a result), steps (one question after the other), chat, editor (something people make, tools at the edges)\n" +
                    "- what stands on it, in the words of the people who do this work, and what the one main button says\n" +
                    "- the other screens, only those that are needed, one line each\n" +
                    "- what the app does by itself so that people don't have to: what it fills in, suggests, remembers, notices\n" +
                    "- ground, text and one accent as hex values. They belong to this subject: its material, its light, its paint, the place and hour it is used in. Say in a few words where each comes from\n" +
                    "- one typeface with character for headings and big figures and one that reads well when small, both on Google Fonts\n" +
                    "- the one moment people would show others: what happens when a task is done or when they touch their own data\n" +
                    "The user's own words and any look the project already has come first. Invent no facts, no introduction, no alternatives.";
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

        public static string Critic(string kind) { return "You are an art director with your own taste. Someone else made a " + kind + ". You see what the customer asked for and pictures of it."; }

        public static string CriticAsk(string kind)
        {
            return "Judge it like the customer who pays for it and likes the idea. What has to change before it goes out? At most four points, the worst first, each with the place, what is wrong and the smallest change that puts it right. What counts, in this order:\n" +
                "1. People don't see within seconds what this is and what to do, or several things are equally loud. Say what should be biggest and what can go.\n" +
                "2. Something looks broken or careless: crowded, loose, the same gap everywhere, out of line, cut off, too small, text on a busy place (ask for another place, another crop or a darker picture, never for a box, band or strip behind words on a photograph), a picture that doesn't fit or is drawn in code.\n" +
                "3. A part of it could stand on anyone's " + kind + ", or says in another form what already stands there: say what of the subject belongs in its place, or that it goes. Taking something out is often the best change.\n" +
                (kind == "web app" ? "4. People can't see how to do the one thing they came for, a control does nothing or doesn't say what it does, a state is missing (empty, chosen, done), or the phone version is only squeezed.\n"
                    : kind == "web page" ? "4. The phone version is only stacked, not designed, or the opening is slow, jumpy or pointless.\n"
                    : kind == "slide deck" ? "4. A slide carries more than one thought, or can't be read from the back of the room.\n"
                    : kind == "printed sheet or post" ? "4. What, when, where or how much is missing, or it doesn't work from a distance.\n"
                    : kind == "video" ? "4. The first two seconds give no reason to stay, a shot goes on after it has been understood or ends before, all shots feel alike, words can't be read on a phone, or the end just stops.\n"
                    : kind == "picture" ? "4. The edit shows: a hard or frayed edge, light from two sides, colours that don't belong together, skin or sky that looks treated.\n"
                    : kind == "program window" ? "4. The main action or the thing people work on is not the clearest part of the window.\n"
                    : "4. A page looks grey: no order between headings, text, tables and margins.\n") +
                "Stay with the maker's idea; another concept or style for its own sake is not your job. Someone else reads the wording. If it is good, answer only: Good as it is.";
        }

        const string Two = "The first picture is the version before, the ones after it are the new version. Begin your answer with one word, BEFORE or AFTER, for the version you would rather have. Then go on with the new version.\n";

        internal static bool Able(ToolContext ctx)
        {
            if (ctx == null || ctx.Session == null || ctx.Cfg.Backend == null || ctx.Cfg.ContextTokens < 16000 || ctx.Cfg.Model == null) return false;
            if (ctx.Session.SilentLooks > 0 || ctx.Session.HelperKind == "review" || ctx.Session.HelperKind == "explore") return false;
            string p = ctx.Cfg.Model.Provider;
            return p != "engine" && p != "lmstudio" && p != GeminiWeb.Provider;
        }

        public static bool Wanted(ToolContext ctx, string name)
        {
            Seen s;
            return Able(ctx) && ctx.Cfg.Vision && (!ctx.Session.Looks.TryGetValue(name, out s) || s.Times < Rounds);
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

        public static string Idea(ToolContext ctx, string who, string ask, string brief, string more)
        {
            if (!Able(ctx)) return "";
            string said = Ask(ctx, who, ask, "The maker's notes:\n" + (brief.Length > 2000 ? brief.Substring(0, 2000) + " ..." : brief) + (more == null ? "" : "\n" + more.TrimEnd()), null, "Asking a second designer for ideas");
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

        internal static string Ask(ToolContext ctx, string who, string ask, string about, List<ImageData> pictures, string phase, bool quick)
        {
            string wish = null;
            if (!quick) foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "user" && !m.Hidden && !string.IsNullOrEmpty(m.Text)) wish = m.Text;
            if (wish != null && wish.StartsWith("[", StringComparison.Ordinal))
            {
                int end = wish.IndexOf('\n');
                if (end > 0 && wish.Substring(0, end).TrimEnd().EndsWith("]", StringComparison.Ordinal)) wish = wish.Substring(end).Trim();
            }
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
            req.MaxTokens = Math.Max(6000, Math.Min(ctx.Cfg.MaxOutput, 24000));
            req.Effort = quick ? ctx.Cfg.Model == null ? effort : EffortLevels.Nearest("low", ctx.Cfg.Model.ReasoningOptions) ?? effort : effort == "max" || effort == "xhigh" ? "high" : effort == "high" ? "medium" : effort;
            req.ShowThinking = false;
            CancelToken stop = new CancelToken();
            if (ctx.Ct != null) ctx.Ct.Register(stop.Cancel);
            using (new System.Threading.Timer(delegate { stop.Cancel(); }, null, Seconds * 1000, System.Threading.Timeout.Infinite))
            {
                if (ctx.Ui != null) ctx.Ui.Phase(phase);
                try
                {
                    LlmResult r = ctx.Cfg.Backend.Stream(req, null, stop);
                    string t = r.Error != null || r.Cancelled ? "" : (r.Text ?? "").Trim();
                    if (t.Length < (quick ? 4 : 8) && !ctx.Ct.IsCancelled) ctx.Session.SilentLooks++;
                    return t.Length < (quick ? 4 : 8) ? null : t.Length > 4000 ? t.Substring(0, 4000) + " ..." : t;
                }
                catch (Exception) { ctx.Session.SilentLooks++; return null; }
                finally { if (ctx.Ui != null) ctx.Ui.Phase(""); }
            }
        }
    }
}
