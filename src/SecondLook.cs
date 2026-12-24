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

        internal static string Ask(ToolContext ctx, string who, string ask, string about, List<ImageData> pictures, string phase)
        {
            string wish = null;
            foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "user" && !m.Hidden && !string.IsNullOrEmpty(m.Text)) wish = m.Text;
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
            req.Effort = effort == "max" || effort == "xhigh" ? "high" : effort == "high" ? "medium" : effort;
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
                    if (t.Length < 8 && !ctx.Ct.IsCancelled) ctx.Session.SilentLooks++;
                    return t.Length < 8 ? null : t.Length > 4000 ? t.Substring(0, 4000) + " ..." : t;
                }
                catch (Exception) { ctx.Session.SilentLooks++; return null; }
                finally { if (ctx.Ui != null) ctx.Ui.Phase(""); }
            }
        }
    }
}
