using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class OldName : AgentTool
    {
        readonly AgentTool old;
        readonly Func<ToolContext, AgentTool, Dictionary<string, object>, ToolOutcome> run;
        public readonly string Of;
        public OldName(AgentTool old, string of, Func<ToolContext, AgentTool, Dictionary<string, object>, ToolOutcome> run) { this.old = old; Of = of; this.run = run; }
        public AgentTool Old { get { return old; } }
        public override string Name { get { return old.Name; } }
        public override string Description { get { return old.Description; } }
        public override Dictionary<string, object> Schema { get { return old.Schema; } }
        bool shown;
        public void ForCaptchas() { if (Name == "browser_click" || Name == "browser_screenshot" || Name == "browser_type" || Name == "browser_drag") shown = true; }
        public override bool Quiet { get { return !shown; } }
        public override bool Untrusted { get { return old.Untrusted; } }
        public override bool UntrustedFor(Dictionary<string, object> args) { return old.UntrustedFor(args); }
        public override string Label(Dictionary<string, object> args) { return old.Label(args); }
        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> args) { return run(ctx, old, args); }
    }

    class BrowseTool : BrowserTool
    {
        public const int View = 12000;
        readonly bool vision;
        readonly BrowserNavigateTool open = new BrowserNavigateTool();
        readonly BrowserReadTool read = new BrowserReadTool();
        readonly BrowserClickTool click;
        readonly BrowserTypeTool type = new BrowserTypeTool();
        readonly BrowserKeyTool key = new BrowserKeyTool();
        readonly BrowserScrollTool scroll;
        readonly BrowserHoverTool hover;
        readonly BrowserDragTool drag;
        readonly BrowserScreenshotTool picture = new BrowserScreenshotTool();
        readonly BrowserUploadTool upload = new BrowserUploadTool();

        public BrowseTool(bool vision)
        {
            this.vision = vision;
            click = new BrowserClickTool(vision);
            scroll = new BrowserScrollTool(vision);
            hover = new BrowserHoverTool(vision);
            drag = new BrowserDragTool(vision);
        }

        public override string Name { get { return "browser"; } }

        public override string Description
        {
            get
            {
                return "Use web pages in Mingent's built-in browser, which the user can watch: sites that need clicking, typing or a sign-in, and local .html files to try out. " +
                       "Does several steps in one call, in order, and stops at the first that fails; send every step you already know together, such as a whole form with its button. Each step waits by itself until the page is ready, so leave out fixed waits. " +
                       "You get the page as text, with refs like e12 for its links, buttons and fields, then only what changed on it. Without steps it reads the open page.";
            }
        }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> button = P("string", "");
                button["enum"] = Json.A("right", "middle");
                Dictionary<string, object> one = Json.O(
                    "open", P("string", "Address or local file; back, forward or reload"),
                    "click", P("string", "A ref, the words it shows" + (vision ? ", or x,y in the last picture" : "")),
                    "button", button,
                    "if_there", P("boolean", "Skip this step when it isn't there, such as a cookie notice"),
                    "double", P("boolean", ""),
                    "dialog", P("string", "Answer to a dialog the click opens: cancel, or the text for a prompt (default OK)"),
                    "type", P("string", "Text; also picks from a list or sets a date, slider or colour"),
                    "field", P("string", "With type or upload: which field, by ref or label"),
                    "enter", P("boolean", "With type: press Enter after it"),
                    "add", P("boolean", "With type: keep what the field holds"),
                    "key", P("string", "Such as Escape, ctrl+a or W+D"),
                    "hold_ms", P("integer", "With click or key"),
                    "scroll", P("string", "down, up, left, right, bottom, or a ref or words to bring into view"),
                    "in", P("string", "With scroll: the list or panel, by ref" + (vision ? " or x,y" : "")),
                    "hover", P("string", "Like click"),
                    "drag", P("string", "Like click"),
                    "to", P("string", "With drag: where"),
                    "upload", P("string", "Path of a file to give to the page"),
                    "size", P("string", "See and use the page as on a phone (touch, 390 x 844), a tablet, or WxH; normal goes back"),
                    "wait", P("string", "Words to wait for, or seconds for something slow"),
                    "gone", P("string", "Words to wait for until they disappear"),
                    "close", P("boolean", "Close the browser pane"));
                Dictionary<string, object> steps = P("array", "One action each, with its options, like {\"type\": \"Oslo\", \"field\": \"From\"}");
                steps["items"] = Json.O("type", "object", "properties", one);
                List<object> l = new List<object> { "steps", steps, false };
                if (vision)
                {
                    Dictionary<string, object> look = P("string", "What to get back (default page). picture is a screenshot, to judge looks or see what text can't tell");
                    look["enum"] = Json.A("page", "picture", "both", "none");
                    l.AddRange(new object[] { "look", look, false });
                }
                l.AddRange(new object[] { "find", P("string", "Get only the parts of the page about this; name everything you need at once"), false, "part", P("integer", "The next part of a long page"), false, "links", P("boolean", "Show the addresses of links"), false });
                return Obj(l.ToArray());
            }
        }

        static string Look(Dictionary<string, object> a)
        {
            string s = (S(a, "look") ?? "").Trim().ToLowerInvariant();
            return s == "picture" || s == "screenshot" || s == "image" ? "picture" : s == "both" ? "both" : s == "none" || s == "nothing" ? "none" : "page";
        }

        public override string Label(Dictionary<string, object> a)
        {
            string wrong;
            List<UseStep> l = StepReader.Read(a, out wrong);
            string find = (S(a, "find") ?? "").Trim();
            if (l.Count > 0) return StepReader.Label(l, "web");
            if (find.Length > 0) return "Look for \u201C" + StepReader.Cut(find, 50) + "\u201D on the page";
            int part = I(a, "part", 1);
            return Look(a) == "picture" ? "Look at the page" : "Read the page" + (part > 1 ? " (part " + part + ")" : "");
        }

        public override bool Untrusted { get { return true; } }

        public override bool UntrustedFor(Dictionary<string, object> args)
        {
            string wrong;
            List<UseStep> l = StepReader.Read(args, out wrong);
            return l.Count == 0 || l[l.Count - 1].Do != "close";
        }

        public static bool OnlyLooks(Dictionary<string, object> args)
        {
            string wrong;
            foreach (UseStep s in StepReader.Read(args, out wrong)) if (s.Do != "open" && s.Do != "scroll" && s.Do != "size" && s.Do != "wait" && s.Do != "gone" && s.Do != "close") return false;
            return true;
        }

        public static string FirstUrl(Dictionary<string, object> args)
        {
            string wrong;
            foreach (UseStep s in StepReader.Read(args, out wrong)) if (s.Do == "open") return s.Value;
            return null;
        }

        public ToolOutcome RunOld(ToolContext ctx, AgentTool old, Dictionary<string, object> a)
        {
            bool looks = old is BrowserReadTool || old is BrowserScreenshotTool;
            ToolOutcome o = null;
            Work w = new Work { Ctx = ctx, Look = old is BrowserScreenshotTool ? "picture" : "page", Part = old is BrowserReadTool ? Math.Max(1, I(a, "part", 1)) : 1, Find = "" };
            if (old is BrowserReadTool && BrowserReadTool.Pause(a) > 0) ctx.Ct.Sleep(BrowserReadTool.Pause(a) * 1000);
            if (!looks)
            {
                Fresh(ctx);
                o = old.Run(ctx, a);
                w.Take(o, null);
                if (o.Error) { w.Failed = true; w.Said.Append(Bare(o.Text)).Append('\n'); }
                else w.Said.Append(Lead(o.Text)).Append('\n');
                w.Sum = o.Summary;
            }
            return Finish(w, o, looks ? 0 : 1, 1);
        }

        sealed class Work
        {
            public ToolContext Ctx;
            public string Look, Find, Sum, Logged;
            public int Part = 1;
            public bool Links, Failed, Denied, Again;
            public readonly StringBuilder Said = new StringBuilder();
            public readonly List<string> Notes = new List<string>();
            public readonly List<ImageData> Pictures = new List<ImageData>();
            public List<string> Paths;
            public ToolOutcome Last;

            public void Take(ToolOutcome o, string first)
            {
                Last = o;
                if (o.Denied) Denied = true;
                if (first != null && !Notes.Contains(first)) Notes.Add(first);
                foreach (string n in (o.Note ?? "").Split('\n')) if (n.Trim().Length > 0 && !Notes.Contains(n)) Notes.Add(n);
                Log(o.Logged);
                if (o.Images != null) Pictures.AddRange(o.Images);
                if (o.Paths != null) { if (Paths == null) Paths = new List<string>(); Paths.AddRange(o.Paths); }
            }

            public void Log(string lines)
            {
                if (string.IsNullOrEmpty(lines) || Logged != null && Logged.Length > 1500) return;
                Logged = Logged == null ? lines : Logged + "\n" + lines;
            }
        }

        static void Fresh(ToolContext ctx)
        {
            BrowserPane p = ctx.Browser as BrowserPane;
            if (p != null) p.PageBody = null;
        }

        static readonly Regex PageStart = new Regex(@"(?:^|\n)Page: [^\n]*\nURL: ", RegexOptions.CultureInvariant);

        static string Lead(string text)
        {
            string t = text ?? "";
            Match page = PageStart.Match(t);
            if (page.Success) t = t.Substring(0, page.Index);
            t = t.Trim();
            return t.Length > 1500 ? t.Substring(0, 1500) + "..." : t;
        }

        static string Bare(string text) { string t = (text ?? "").Trim(); return t.StartsWith("Error: ", StringComparison.Ordinal) ? t.Substring(7) : t; }

        static readonly string[] Passed = { "button", "double", "clicks", "modifiers", "hold_ms", "dialog", "points", "right", "repeat", "pixels", "field" };

        static Dictionary<string, object> Pass(UseStep s)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            bool changed = false;
            Dictionary<string, object> from = new Dictionary<string, object>(s.A);
            if (s.Do == "click" || s.Do == "key") ArgFixer.HoldArgs(from, ref changed);
            object v;
            foreach (string k in Passed) if (from.TryGetValue(k, out v) && v != null) d[k] = v;
            return d;
        }

        static bool Shows(ToolContext ctx, string words)
        {
            string r;
            int places;
            return ctx.Browser.TextRef(words, ctx.Ct, out r, out places) == null;
        }

        static bool Gone(string err) { return err != null && err.IndexOf(" is no longer on the page", StringComparison.Ordinal) > 0; }

        [ThreadStatic] static bool missing;

        string Place(ToolContext ctx, string words, bool field, int patience, out string r, out string note)
        {
            missing = false;
            note = null;
            r = StepReader.IsRef(words) ?? "";
            if (r.Length > 0) return null;
            DateTime until = DateTime.UtcNow.AddMilliseconds(patience), still = DateTime.UtcNow;
            BrowserPane pane = ctx.Browser as BrowserPane;
            string pulse = null;
            while (true)
            {
                int places;
                string first = field ? ctx.Browser.FieldRef(words, ctx.Ct, out r, out places) : ctx.Browser.TextRef(words, ctx.Ct, out r, out places);
                if (first == null)
                {
                    if (places > 1) note = "The page has \u201C" + StepReader.Cut(words, 60) + "\u201D " + places + " times; the first one in view was used. If you meant another, give its ref or more of its words.";
                    return null;
                }
                int one;
                if (!field && ctx.Browser.FieldRef(words, ctx.Ct, out r, out one) == null) return null;
                string beat = pane == null ? null : pane.Pulse(ctx.Ct);
                if (beat != pulse) { pulse = beat; still = DateTime.UtcNow; }
                if (beat != null && beat.StartsWith("complete", StringComparison.Ordinal) && (DateTime.UtcNow - still).TotalMilliseconds > 1800) { missing = true; return first; }
                if (DateTime.UtcNow >= until || !ctx.Ct.Sleep(90)) { missing = true; return first; }
            }
        }

        ToolOutcome Try(ToolContext ctx, UseStep s, bool later, out string note)
        {
            note = null;
            int patience = s.Maybe ? later ? 1500 : 700 : later ? 6000 : 0;
            ToolOutcome stale = s.Do == "open" || s.Do == "size" || s.Do == "wait" || s.Do == "gone" || s.Do == "close" ? null : Stale(ctx);
            if (stale != null) return stale;
            if (s.Do != "open" && s.Do != "close")
            {
                string g = Gate(ctx, null);
                if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            }
            Dictionary<string, object> a = Pass(s);
            string r = s.Ref, err;
            switch (s.Do)
            {
                case "open": return Opened(ctx, s.Value, out note);
                case "close": return open.Run(ctx, Json.O("url", "close"));
                case "click":
                case "hover":
                    if (s.Words.Length > 0 && (err = Place(ctx, s.Words, false, patience, out r, out note)) != null) return ToolOutcome.Fail(err);
                    if (r.Length > 0) a["ref"] = r; else if (s.At) { a["x"] = s.X; a["y"] = s.Y; }
                    return s.Do == "click" ? click.Run(ctx, a) : hover.Run(ctx, a);
                case "drag":
                    string to = s.ToRef;
                    if (s.Words.Length > 0 && (err = Place(ctx, s.Words, false, patience, out r, out note)) != null) return ToolOutcome.Fail(err);
                    if (s.ToWords.Length > 0 && (err = Place(ctx, s.ToWords, false, patience, out to, out note)) != null) return ToolOutcome.Fail(err);
                    if (r.Length > 0) a["ref"] = r; else { a["x"] = s.X; a["y"] = s.Y; }
                    if (to.Length > 0) a["to_ref"] = to; else { a["to_x"] = s.ToX; a["to_y"] = s.ToY; }
                    return drag.Run(ctx, a);
                case "type":
                    BrowserPane here = ctx.Browser as BrowserPane;
                    if (s.HasInto && (err = Place(ctx, s.Into, true, patience, out r, out note)) != null)
                    {
                        string by = here != null && missing && PageManners.Searching.IsMatch(s.Into) ? here.Unfold(ctx.Ct, true) : null;
                        if (by == null) return ToolOutcome.Fail(err);
                        DateTime from = DateTime.UtcNow;
                        while (Place(ctx, s.Into, true, 0, out r, out note) != null && !here.CanType(ctx.Ct) && (DateTime.UtcNow - from).TotalMilliseconds < 2000 && ctx.Ct.Sleep(80)) { }
                        if (r.Length == 0 && !here.CanType(ctx.Ct)) return ToolOutcome.Fail(err);
                        note = "The search field was folded away, so Mingent opened it with \u201C" + StepReader.Cut(by, 80) + "\u201D first.";
                    }
                    else if (s.HasInto && here != null && here.WeakField && StepReader.IsRef(s.Into) == null)
                    {
                        here.TurnDown(ctx.Ct);
                        string by = here.Unfold(ctx.Ct), other = "", first = r, second;
                        DateTime from = DateTime.UtcNow;
                        bool found = false;
                        while (!found && (DateTime.UtcNow - from).TotalMilliseconds < (by != null ? 1300 : 900) && ctx.Ct.Sleep(80)) found = Place(ctx, s.Into, true, 0, out other, out second) == null && !here.WeakField && !string.IsNullOrEmpty(other);
                        if (found && by != null) note = "The search field was folded away, so Mingent opened it with \u201C" + StepReader.Cut(by, 40) + "\u201D first.";
                        r = found ? other : first;
                    }
                    if (!s.HasInto && here != null && !here.CanType(ctx.Ct))
                    {
                        int places;
                        string which = here.FieldRef("", ctx.Ct, out r, out places);
                        if (which != null && which.IndexOf("no text field", StringComparison.Ordinal) < 0) return ToolOutcome.Fail(which);
                        if (which == null) note = "No field was active, so the text went into the only text field of the page, " + r + ".";
                    }
                    if (r.Length > 0) a["ref"] = r;
                    a["text"] = s.Value;
                    a["submit"] = StepReader.Yes(s.A, "enter") || StepReader.Yes(s.A, "submit");
                    a["clear"] = !(StepReader.Yes(s.A, "add") || s.A.ContainsKey("clear") && !StepReader.Yes(s.A, "clear"));
                    return type.Run(ctx, a);
                case "key":
                    a["key"] = s.Value;
                    return key.Run(ctx, a);
                case "size":
                    BrowserPane sized = ctx.Browser as BrowserPane;
                    string says = null;
                    err = sized == null ? "the size can't be changed here" : sized.ViewAs(s.Value, ctx.Ct, out says);
                    return err != null ? ToolOutcome.Fail(err) : ToolOutcome.Ok(says, "Changed the view");
                case "scroll":
                    if (s.Words.Length > 0 && (err = Place(ctx, s.Words, false, patience, out r, out note)) != null) return ToolOutcome.Fail(err);
                    if (s.Value.Length == 0)
                    {
                        err = ctx.Browser.ShowRef(r, ctx.Ct);
                        return err != null ? ToolOutcome.Fail(err) : ToolOutcome.Ok("Scrolled to " + (s.Words.Length > 0 ? "\u201C" + StepReader.Cut(s.Words, 60) + "\u201D" : r) + ".", "Scrolled");
                    }
                    a["direction"] = s.Value;
                    if (r.Length > 0) a["ref"] = r; else if (s.At) { a["x"] = s.X; a["y"] = s.Y; }
                    return scroll.Run(ctx, a);
                case "upload":
                    if (s.Into.Length > 0 && (err = Place(ctx, s.Into, true, patience, out r, out note)) != null && (err = Place(ctx, s.Into, false, patience, out r, out note)) != null) return ToolOutcome.Fail(err);
                    a["path"] = s.Value;
                    if (r.Length > 0) a["ref"] = r;
                    return upload.Run(ctx, a);
                case "wait":
                case "gone": return Wait(ctx, s);
            }
            return ToolOutcome.Fail(s.Do + " is not something the browser does");
        }

        static string HeadLine(string head)
        {
            Match m = Regex.Match(head ?? "", @"^Page: (.+)$", RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value : "";
        }

        ToolOutcome Opened(ToolContext ctx, string url, out string note)
        {
            note = null;
            ToolOutcome o = open.Run(ctx, Json.O("url", url));
            BrowserPane pane = ctx.Browser as BrowserPane;
            if (o.Error || o.Denied || o.WaitsOnUser || o.HostBlocked || pane == null || pane.OwnPage) return o;
            string at = pane.CurrentUrl ?? "";
            if (!at.StartsWith("http", StringComparison.OrdinalIgnoreCase) || Net.IsLocal(at) || at.IndexOf('/', 9) < 0) return o;
            string low = (url ?? "").Trim().ToLowerInvariant();
            if (low == "back" || low == "forward" || low == "reload") return o;
            int status = pane.PageStatus(ctx.Ct);
            bool gone = status == 404 || status == 410;
            if (!gone && (status == 0 || status >= 400 || !WebFetchTool.Gone(HeadLine(pane.PageHead), pane.PageBody ?? ""))) return o;
            string closest, better = WebFetchTool.Instead(ctx, at, out closest);
            string said = "There is no page at " + PageTrim.Brief(at) + (gone ? " (HTTP " + status + ")" : "");
            if (better == null)
            {
                if (closest.Length > 0) note = said + ". On this site these come closest:" + closest;
                return o;
            }
            ToolOutcome there = open.Run(ctx, Json.O("url", better));
            if (there.Error || there.Denied) return o;
            note = said + ", so Mingent opened the page of this site that fits it.";
            return there;
        }

        static ToolOutcome Wait(ToolContext ctx, UseStep s)
        {
            if (s.Words.Length == 0)
            {
                BrowserPane there = ctx.Browser as BrowserPane;
                if (there != null && !there.OwnPage && s.Seconds >= 0.6) return ToolOutcome.Ok(there.WaitFor(s.Seconds, ctx.Ct), "Waited");
                ctx.Ct.Sleep((int)(s.Seconds * 1000));
                return ToolOutcome.Ok("Waited " + s.Seconds.ToString("0.#", CultureInfo.InvariantCulture) + " s.", "Waited");
            }
            double most = s.Seconds > 0 ? s.Seconds : 30;
            DateTime from = DateTime.UtcNow, still = from;
            BrowserPane pane = ctx.Browser as BrowserPane;
            string pulse = null;
            string says = "\u201C" + StepReader.Cut(s.Words, 60) + "\u201D";
            ctx.Ui.Phase(s.Do == "wait" ? "Waiting for " + says : "Waiting until " + says + " is gone");
            try
            {
                while (true)
                {
                    string r;
                    int places;
                    bool there = ctx.Browser.TextRef(s.Words, ctx.Ct, out r, out places) == null;
                    if (there == (s.Do == "wait")) return ToolOutcome.Ok(says + (there ? " came" : " is gone") + " after " + (DateTime.UtcNow - from).TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture) + " s.", "Waited");
                    if ((DateTime.UtcNow - from).TotalSeconds >= most) return ToolOutcome.Fail(says + (there ? " is still there" : " did not come") + " after " + most.ToString("0", CultureInfo.InvariantCulture) + " s");
                    string beat = pane == null || s.Seconds > 0 ? null : pane.Pulse(ctx.Ct);
                    if (beat != pulse) { pulse = beat; still = DateTime.UtcNow; }
                    if (beat != null && beat.StartsWith("complete", StringComparison.Ordinal) && (DateTime.UtcNow - still).TotalSeconds > 7) return ToolOutcome.Fail(says + (there ? " is still there" : " did not come") + ", and nothing on the page has moved for 7 s. Give seconds with the step to wait longer");
                    if (!ctx.Ct.Sleep(120)) return ToolOutcome.Fail("Stopped.");
                }
            }
            finally { ctx.Ui.Phase(""); }
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string wrong;
            a = StepReader.Lift(a);
            List<UseStep> steps = StepReader.Read(a, out wrong);
            if (wrong != null) return ToolOutcome.Fail(wrong);
            Work w = new Work { Ctx = ctx, Look = vision ? Look(a) : Look(a) == "none" ? "none" : "page", Find = (S(a, "find") ?? "").Trim(), Part = Math.Max(1, I(a, "part", 1)), Links = B(a, "links", false) };
            if (w.Look == "none" && (w.Links || w.Find.Length > 0 || w.Part > 1)) w.Look = "page";
            BrowserPane asked = ctx.Browser as BrowserPane;
            if (asked != null) asked.Asked(steps.TrueForAll(delegate(UseStep x) { return x.Do == "wait"; }));
            if (steps.Count == 0) Fresh(ctx);
            ToolOutcome last = null;
            int done = 0;
            for (int i = 0; i < steps.Count; i++)
            {
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.").Brief("Stopped");
                UseStep s = steps[i];
                if (steps.Count > 1 && i > 0) ctx.Ui.Phase(s.Name("web"));
                BrowserPane pane = ctx.Browser as BrowserPane;
                SeenText half = ctx.Session.PageSeen;
                if (i + 1 == steps.Count && pane != null && half != null && half.Partly && half.Stands(ctx.Session) && Array.IndexOf(new[] { "open", "close", "size", "wait", "gone" }, s.Do) < 0)
                {
                    string all;
                    if (pane.Read(ctx.Ct, out all) == null && pane.PageBody != null) { half.Lines = Since.Cut(PageTrim.Lists(pane.PageBody.Trim())); half.Where = pane.CurrentUrl ?? ""; }
                }
                Fresh(ctx);
                string note;
                if (pane != null && i > 0 && s.At && !steps[i - 1].At && s.Do != "scroll" && (steps[i - 1].Do == "click" || steps[i - 1].Do == "key" || steps[i - 1].Do == "type")) { bool soon; pane.WaitCalm(1.5, 200, ctx.Ct, out soon); }
                if (pane != null) { pane.Brisk = i + 1 < steps.Count && s.Do != "open"; pane.Reading = i + 1 == steps.Count && w.Look != "picture" && w.Look != "both"; pane.Seeing = i + 1 == steps.Count && !pane.Reading; }
                missing = false;
                if (s.Maybe && s.Do == "click" && s.Words.Length > 0 && pane != null && PageManners.Cookies.IsMatch(s.Words) && !Shows(ctx, s.Words) && (pane.TurnDown(ctx.Ct) || pane.Refused || !ctx.Ct.Sleep(250) || !Shows(ctx, s.Words)))
                {
                    w.Said.Append(steps.Count > 1 ? (i + 1) + ". " : "").Append(pane.Refused ? "Skipped: the optional cookies are turned down already.\n" : "Skipped: no question about cookies is open.\n");
                    last = ToolOutcome.Ok("Skipped", "Skipped, done already");
                    done++;
                    pane.Brisk = pane.Reading = pane.Seeing = false;
                    continue;
                }
                try { last = Try(ctx, s, i > 0, out note); }
                finally { if (pane != null) pane.Brisk = pane.Reading = pane.Seeing = false; }
                if (last.Error && !last.Denied && pane != null && last.Text.IndexOf("is hidden behind another element", StringComparison.Ordinal) > 0 && pane.TurnDown(ctx.Ct))
                {
                    if (s.Maybe && PageManners.Cookies.IsMatch(s.Words)) last = ToolOutcome.Ok("Skipped: the optional cookies are turned down already.", "Turned down the optional cookies");
                    else last = Try(ctx, s, true, out note);
                }
                if (last.Error && !last.Denied && !s.Maybe && missing && pane != null && pane.TurnDown(ctx.Ct)) last = Try(ctx, s, true, out note);
                if (last.Error && !last.Denied && Gone(last.Text) && s.Do != "open")
                {
                    string ignore;
                    if (ctx.Browser.Read(ctx.Ct, out ignore) == null)
                    {
                        string gone = Regex.Match(last.Text, @"\b(e\d+) is no longer on the page", RegexOptions.CultureInvariant).Groups[1].Value, now = pane == null || gone.Length == 0 ? null : pane.NewRef(gone);
                        ToolOutcome again = Try(ctx, now == null ? s : s.Swap(gone, now), i > 0, out note);
                        if (!again.Error) last = again;
                    }
                }
                if (last.Error && !last.Denied && s.Maybe && (missing || Gone(last.Text)))
                {
                    last = ToolOutcome.Ok("Skipped: it isn\u2019t there.", "Skipped, not there");
                    w.Said.Append(steps.Count > 1 ? (i + 1) + ". " : "").Append("Skipped: ").Append(s.Name("web")).Append(". It isn\u2019t there.\n");
                    done++;
                    continue;
                }
                for (int k = 0; k < 26 && i > 0 && last.Error && BrowserPane.WasDisabled(Bare(last.Text)) && ctx.Ct.Sleep(150); k++) last = Try(ctx, s, true, out note);
                w.Take(last, note);
                string number = steps.Count > 1 ? (i + 1) + ". " : "";
                if (last.Error)
                {
                    w.Failed = true;
                    w.Said.Append(number).Append(steps.Count > 1 ? "Not done: " + s.Name("web") + ": " : "").Append(Bare(last.Text)).Append('\n');
                    if (i + 1 < steps.Count) w.Said.Append("Not run: step").Append(i + 2 < steps.Count ? "s " + (i + 2) + " to " + steps.Count : " " + steps.Count).Append(".\n");
                    break;
                }
                done++;
                string lead = Lead(last.Text);
                if (lead.Length > 0 && s.Do == "open" && (last.Summary ?? "").StartsWith("Opened ", StringComparison.Ordinal) && !lead.StartsWith("Opened ", StringComparison.Ordinal)) lead = last.Summary + ". " + lead;
                w.Said.Append(number).Append(lead.Length > 0 ? lead : last.Summary).Append('\n');
                if (s.Do == "close") { ToolOutcome c = ToolOutcome.Ok(w.Said.ToString().Trim(), last.Summary); return c; }
                if ((last.WaitsOnUser || last.HostBlocked) && i + 1 < steps.Count)
                {
                    w.Said.Append("Not run: step").Append(i + 2 < steps.Count ? "s " + (i + 2) + " to " + steps.Count : " " + steps.Count).Append(", since the page needs the user first.\n");
                    break;
                }
            }
            if (steps.Count > 1) ctx.Ui.Phase("");
            w.Sum = steps.Count == 0 ? null : w.Failed ? steps.Count == 1 ? last.Summary : done + " of " + steps.Count + " steps, then: " + StepReader.Cut(Bare(last.Summary), 90) : steps.Count == 1 ? last.Summary : "Did " + done + " steps";
            return Finish(w, last, steps.Count, done);
        }

        ToolOutcome Finish(Work w, ToolOutcome last, int steps, int done)
        {
            ToolContext ctx = w.Ctx;
            BrowserPane pane = ctx.Browser as BrowserPane;
            bool stop = w.Denied || ctx.Browser == null || !ctx.Browser.Available || w.Failed && done == 0 && last != null && last.Text.IndexOf("could not be opened", StringComparison.Ordinal) >= 0;
            string page = "";
            SeenText seen = null;
            bool whole = false;
            if (!stop && w.Look != "none" && w.Look != "picture" || w.Failed && !stop)
            {
                if (pane == null || pane.PageBody == null || w.Links)
                {
                    if (pane != null) pane.WithLinks = w.Links;
                    ToolOutcome r;
                    try { r = read.Run(ctx, new Dictionary<string, object>()); }
                    finally { if (pane != null) pane.WithLinks = false; }
                    w.Take(r, null);
                    if (last == null) last = r;
                    if (r.Error && !w.Failed) { w.Failed = true; w.Said.Append(Bare(r.Text)).Append('\n'); w.Sum = r.Summary; }
                    if (r.Error || pane == null) { stop = true; if (!r.Error) page = r.Text; }
                }
                if (!stop) page = Page(w, pane, steps, out seen, out whole);
            }
            bool anew = pane != null && pane.WantsPicture() && w.Failed && ctx.Cfg.Vision;
            if (!stop && anew && w.Pictures.Count == 0)
            {
                ToolOutcome p = picture.Run(ctx, new Dictionary<string, object>());
                if (!p.Error)
                {
                    w.Take(p, null);
                    w.Said.Replace(BrowserPane.NewPicture, "A new one is below: use positions from it");
                    w.Said.Append(Bare(p.Text)).Append('\n');
                }
            }
            if (!stop && (w.Look == "picture" || w.Look == "both") && !w.Failed && w.Pictures.Count == 0)
            {
                ToolOutcome p = picture.Run(ctx, new Dictionary<string, object>());
                w.Take(p, null);
                if (last == null) last = p;
                w.Said.Append(Bare(p.Text)).Append('\n');
                if (p.Error) { w.Failed = true; w.Sum = p.Summary; }
                else if (steps == 0) w.Sum = "Looked at the page";
            }
            string down = pane != null ? pane.TurnedDown() : null;
            if (down != null) w.Said.Append("Mingent turned down this site's optional cookies (\u201C").Append(down).Append("\u201D).\n");
            string said = w.Said.ToString().Trim(), at = pane != null ? PageTrim.Brief(pane.CurrentUrl ?? "") : "";
            if (at.Length > 0 && page.IndexOf("URL: " + at + "\n", StringComparison.Ordinal) >= 0) said = said.Replace(" The browser is now at " + at + ".", " That opened the page below.");
            ToolOutcome o = new ToolOutcome();
            o.Text = said + (said.Length > 0 && page.Length > 0 ? "\n\n" : "") + page;
            string late = null;
            if (ctx.Browser != null && !w.Denied) { string more = ctx.Browser.ConsoleNews(out late); if (more != null && !w.Notes.Contains(more)) w.Notes.Add(more); }
            w.Log(late);
            if (w.Logged != null) o.Text = o.Text.TrimEnd() + "\n\nThe page's console says:\n" + w.Logged;
            if (w.Failed && o.Text.Length > 0) o.Text = "Error: " + o.Text;
            o.Error = w.Failed;
            o.Denied = w.Denied;
            o.Summary = w.Sum ?? (w.Find.Length > 0 ? "Looked for it on the page" : "Read the page");
            foreach (string n in w.Notes) o.AddNote(n);
            if (w.Pictures.Count > 0) o.Images = w.Pictures;
            if (w.Paths != null) o.Paths = w.Paths;
            if (last != null) { o.WaitsOnUser = last.WaitsOnUser; o.HostBlocked = last.HostBlocked; o.Host = last.Host; o.Block = last.Block; o.Status = last.Status; }
            o.Untrusted = !(w.Denied && done == 0);
            o.Snapshot = whole;
            if (seen != null) { o.Seen = seen; seen.Give(); }
            return o;
        }

        static string Page(Work w, BrowserPane pane, int steps, out SeenText seen, out bool whole)
        {
            seen = null;
            whole = false;
            AgentSession session = w.Ctx.Session;
            string body = (pane.PageBody ?? "").Trim(), head = (pane.PageHead ?? "").Trim();
            string brief = w.Links ? body : PageTrim.Lists(body);
            List<string> now = Since.Cut(brief);
            SeenText was = session.PageSeen;
            string where = pane.CurrentUrl ?? "";
            if (w.Find.Length > 0)
            {
                if (was == null || was.Partly || !was.Stands(session))
                {
                    seen = new SeenText { Where = where, Lines = now, Whole = Math.Min(View, brief.Length), Partly = true };
                    session.PageSeen = seen;
                }
                return head + "\n\n" + About(body, w.Find);
            }
            body = brief;
            if (w.Part <= 1 && !w.Links && was != null && was.Stands(session) && (!was.Partly || steps > 0))
            {
                string news = Since.Of(was.Lines, now, Math.Max(400, Math.Min(View, Math.Max(was.Whole, body.Length)) / 2), was.Partly);
                if (news != null && was.Grown + news.Length <= Math.Max(6000, was.Whole) && !(steps == 0 && news.Length == 0 && was.Asked > 0))
                {
                    if (steps == 0) was.Asked++; else was.Asked = 0;
                    was.Lines = now;
                    was.Grown += news.Length;
                    string move = where != was.Where ? Regex.Match(head, "^Page: .*$", RegexOptions.Multiline).Value.Trim() + "\nURL: " + PageTrim.Brief(where) + "\n" : "";
                    move = move.TrimStart('\n');
                    was.Where = where;
                    seen = was;
                    string top = "";
                    foreach (string line in head.Split('\n')) if (line.StartsWith("Note: ", StringComparison.Ordinal)) top += line + "\n";
                    if (news.Length == 0) return move + top + (steps == 0 ? "The page is the same as when you last saw it." : "The page's text and controls are the same as before.");
                    return move + top + (was.Partly ? "Changed on the page (~ now reads, + new, - gone). You have seen only parts of it; without steps you get all of it:\n"
                                                    : "Changed on the page since you last saw it (~ now reads, + new, - gone; the rest is the same and its refs still work):\n") + news;
                }
            }
            List<string> parts = WebFetchTool.Pages(body, View);
            int n = Math.Min(w.Part, parts.Count);
            string text = head + "\n\n" + (parts[n - 1].Trim().Length > 0 ? parts[n - 1].Trim() : "(the page shows no text)");
            if (parts.Count > 1)
            {
                int shown = 0;
                for (int i = 0; i < n; i++) shown += parts[i].Length;
                string plan = n < parts.Count ? Heads(body.Substring(Math.Min(shown, body.Length)), 400) : "";
                text += "\n\n(Part " + n + " of " + parts.Count + (pane.PageCut ? " or more" : "") + "." + (plan.Length > 0 ? " Further on: " + plan + "." : "") + (n < parts.Count ? " part=" + (n + 1) + " reads on, find goes straight to something.)" : ")");
            }
            if (w.Part > 1 || w.Links) return text;
            whole = true;
            seen = new SeenText { Where = where, Lines = now, Whole = Math.Min(View, body.Length) };
            session.PageSeen = seen;
            return text;
        }

        static string Heads(string text, int most)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string l in text.Split('\n'))
            {
                Match m = Regex.Match(l, @"^#{1,3} (.+)$");
                if (!m.Success) continue;
                string t = Regex.Replace(m.Groups[1].Value, @"\[[ea]\d+ [a-z-]+ ""([^""]*)""[^\]]*\]", "$1").Trim();
                if (t.Length > 60) t = t.Substring(0, 57) + "...";
                if (sb.Length + t.Length > most) { sb.Append("; ..."); break; }
                sb.Append(sb.Length > 0 ? "; " : "").Append(t);
            }
            return sb.ToString();
        }

        public static string About(string body, string find)
        {
            List<WebBlock> l = new List<WebBlock>();
            string under = "";
            foreach (string line in Since.Cut(body))
            {
                Match h = Regex.Match(line, @"^(#{1,6}) (.+)$");
                WebBlock b = new WebBlock { Kind = h.Success ? 'h' : 'p', Level = h.Success ? h.Groups[1].Length : 0, Text = h.Success ? h.Groups[2].Value : line, Path = under };
                if (h.Success) { b.Path = ""; under = b.Text.Length > 90 ? b.Text.Substring(0, 87) + "..." : b.Text; }
                l.Add(b);
            }
            int found;
            string got = Passages.Find(l, find, 6000, 3, 1500, out found);
            if (found > 0) return "The parts about \u201C" + find + "\u201D:\n" + got;
            string plan = Heads(body, 500);
            return "Nothing on the page is about \u201C" + find + "\u201D (" + body.Length.ToString("N0", CultureInfo.InvariantCulture) + " characters)." + (plan.Length > 0 ? " Its headings: " + plan : "");
        }
    }
}
