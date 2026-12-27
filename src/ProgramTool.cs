using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    class ProgramTool : AppTool
    {
        readonly bool vision;
        public bool Others, Sandboxed;
        readonly AppOpenTool open = new AppOpenTool();
        readonly AppAccessTool access = new AppAccessTool();
        readonly AppReadTool read = new AppReadTool();
        readonly ScreenLookTool screen = new ScreenLookTool();
        readonly AppScreenshotTool picture = new AppScreenshotTool();
        readonly AppClickTool click = new AppClickTool();
        readonly AppTypeTool type = new AppTypeTool();
        readonly AppKeyTool key = new AppKeyTool();
        readonly AppScrollTool scroll = new AppScrollTool();
        readonly AppHoverTool hover = new AppHoverTool();
        readonly AppDragTool drag = new AppDragTool();

        public ProgramTool(bool vision)
        {
            this.vision = vision;
            Blind = !vision;
        }

        public List<AgentTool> Olds()
        {
            List<AgentTool> l = new List<AgentTool>(new AgentTool[] { open, read, click, type, key, scroll, hover, drag });
            if (vision) { l.Add(screen); l.Add(picture); }
            foreach (AgentTool t in l) { AppTool p = t as AppTool; if (p != null) p.Blind = Blind; }
            return l;
        }

        public AgentTool Access { get { return access; } }

        public void AllowOthers() { Others = open.Others = screen.Others = read.Others = true; }

        public override string Name { get { return "app"; } }

        public override string Description
        {
            get
            {
                return "Use a desktop program like a person: open it, read its window, click, type and press keys. For programs you built (start them with run_command background=true) and the ones on this PC, which it opens by name" +
                       (Others ? "; for one the user already has open it asks them first" : "") + ". Does several steps in one call, in order, and stops at the first that fails; send every step you already know together. Each step waits by itself until the window is ready, so leave out fixed waits. " +
                       "You get the window's controls with refs like a5, then only what changed.";
            }
        }

        public override Dictionary<string, object> Schema
        {
            get
            {
                string spot = vision ? "x,y in the last picture" : "x,y in the window";
                Dictionary<string, object> button = P("string", "");
                button["enum"] = Json.A("right", "middle");
                Dictionary<string, object> one = Json.O(
                    "click", P("string", "A ref, the control's name, or " + spot),
                    "button", button,
                    "double", P("boolean", ""),
                    "modifiers", P("string", "Held while clicking, such as ctrl or shift"),
                    "type", P("string", "Text"),
                    "field", P("string", "With type: which field, by ref or name; else where the cursor is"),
                    "if_there", P("boolean", "Skip this step when it isn't there, such as a question that only comes sometimes"),
                    "enter", P("boolean", "With type: press Enter after it"),
                    "add", P("boolean", "With type: keep what the field holds"),
                    "key", P("string", "Such as Escape, ctrl+s, alt+F4 or W+D"),
                    "hold_ms", P("integer", "With click or key"),
                    "scroll", P("string", "up, down, left or right"),
                    "notches", P("integer", "With scroll, default 5"),
                    "in", P("string", "With scroll: where, by ref or " + spot),
                    "hover", P("string", "Like click"),
                    "by", P("string", "With hover, for games: move the mouse by dx,dy"),
                    "drag", P("string", "Like click"),
                    "to", P("string", "With drag: where"),
                    "wait", P("string", "Words to wait for in the window, or seconds for something slow"),
                    "gone", P("string", "Words to wait for until they disappear"));
                Dictionary<string, object> steps = P("array", "One action each, with its options, like {\"type\": \"Oslo\", \"field\": \"City\", \"enter\": true}");
                steps["items"] = Json.O("type", "object", "properties", one);
                Dictionary<string, object> look = P("string", "What to get back (default controls)." + (vision ? " picture is a screenshot of the window, screen shows all windows you may use;" : "") + " programs lists what can be opened" + (Others ? " or asked for" : ""));
                look["enum"] = vision ? Json.A("controls", "picture", "both", "screen", "programs", "none") : Json.A("controls", "programs", "none");
                List<object> l = new List<object> {
                    "app", P("string", "The program's name, such as Calculator, the path of an .exe (with its arguments if it needs some), or a window like w2; default is the one used last"), false,
                    "steps", steps, false, "look", look, false };
                if (vision) l.AddRange(new object[] { "zoom", P("string", "With picture: a ref, or x,y,width,height in the last picture, to see that part enlarged"), false });
                l.AddRange(new object[] { "second", P("boolean", "Open another one even though the user has one open"), false, "find", P("string", "Get only the controls about this"), false, "part", P("integer", "The next controls of a big window"), false,
                                          "reason", P("string", "For the user, when a program is opened" + (Others ? " or asked for" : "") + ": one short sentence what it is for"), false });
                return Obj(l.ToArray());
            }
        }

        static string Look(Dictionary<string, object> a)
        {
            string s = (S(a, "look") ?? "").Trim().ToLowerInvariant();
            return s == "picture" || s == "screenshot" || s == "image" ? "picture" : s == "both" ? "both" : s == "none" || s == "nothing" ? "none" : s == "screen" ? "screen" : s == "programs" || s == "apps" ? "programs" : "controls";
        }

        static readonly Regex WindowId = new Regex(@"^w\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public override string Label(Dictionary<string, object> a)
        {
            string wrong, app = (S(a, "app") ?? "").Trim(), look = Look(a), find = (S(a, "find") ?? "").Trim();
            List<UseStep> l = StepReader.Read(a, out wrong);
            string where = app.Length > 0 && !WindowId.IsMatch(app) ? app : "";
            if (l.Count > 0) return StepReader.Label(l, "app") + (where.Length > 0 ? " in " + StepReader.Cut(where, 40) : " in the app");
            if (look == "programs") return "List the programs on this PC";
            if (look == "screen") return "Look at the screen";
            string what = where.Length > 0 ? StepReader.Cut(where, 40) : "the app window";
            return find.Length > 0 ? "Look for \u201C" + StepReader.Cut(find, 40) + "\u201D in " + what : (S(a, "zoom") ?? "").Length > 0 ? "Look closer at " + what : look == "picture" ? "Look at " + what : where.Length > 0 ? "Use " + what : "Read " + what;
        }

        public override bool Untrusted { get { return true; } }

        public static bool OnlyLooks(Dictionary<string, object> args)
        {
            string wrong;
            foreach (UseStep s in StepReader.Read(args, out wrong)) if (s.Do != "scroll" && s.Do != "wait" && s.Do != "gone") return false;
            return true;
        }

        public static bool Touches(Dictionary<string, object> args)
        {
            string wrong;
            foreach (UseStep s in StepReader.Read(args, out wrong)) if (s.Do != "wait" && s.Do != "gone" && s.Do != "open") return true;
            return false;
        }

        sealed class Work
        {
            public string Look, Find, Zoom, Sum, Window;
            public int Part = 1;
            public bool Failed, Denied, Own = true, Any, Mixed;
            public string App;
            public readonly StringBuilder Said = new StringBuilder();
            public readonly List<string> Notes = new List<string>();
            public readonly List<ImageData> Pictures = new List<ImageData>();

            public void Take(ToolContext ctx, ToolOutcome o)
            {
                if (o.Denied) Denied = true;
                if (o.App != null || o.Error || ctx.AppOwn)
                {
                    if (!ctx.AppOwn) Own = false;
                    Any = true;
                }
                if (o.App != null) { if (App != null && App != o.App) Mixed = true; App = o.App; }
                foreach (string n in (o.Note ?? "").Split('\n')) if (n.Trim().Length > 0 && !Notes.Contains(n)) Notes.Add(n);
                if (o.Images != null) Pictures.AddRange(o.Images);
            }
        }

        static string Bare(string text) { string t = (text ?? "").Trim(); return t.StartsWith("Error: ", StringComparison.Ordinal) ? t.Substring(7) : t; }

        static string WindowRef(ToolContext ctx, IntPtr hwnd)
        {
            List<AppWindow> all = All(ctx);
            foreach (AppWindow w in all) if (hwnd != IntPtr.Zero && w.Hwnd == hwnd) return w.Ref(all);
            return null;
        }

        static readonly Regex Command = new Regex(@"^\s*""?(?<exe>[^""]+?\.exe)""?(?:\s+(?<rest>\S.*?))?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Dictionary<int, string> startedWith = new Dictionary<int, string>();

        static bool With(int pid, string rest)
        {
            string had;
            lock (startedWith) return rest.Length == 0 || startedWith.TryGetValue(pid, out had) && had == rest;
        }

        static string FileOf(ToolContext ctx, string app, out string rest)
        {
            rest = "";
            Match m = Command.Match(app);
            if (m.Success) { app = m.Groups["exe"].Value; rest = m.Groups["rest"].Value; }
            if (app.IndexOf('\\') < 0 && app.IndexOf('/') < 0 && !app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            string err, full = AgentPaths.Resolve(app, ctx.Workspace, out err);
            if (full == null) return null;
            if (!full.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) full += ".exe";
            return File.Exists(full) ? full : null;
        }

        string Start(ToolContext ctx, string file, string rest, Work w, out ToolOutcome stop)
        {
            stop = null;
            string name = Path.GetFileName(file);
            HashSet<IntPtr> before = new HashSet<IntPtr>();
            foreach (AppWindow x in All(ctx)) before.Add(x.Hwnd);
            RunCommandTool runner = new RunCommandTool { Sandboxed = Sandboxed };
            ToolOutcome o = runner.Run(ctx, Json.O("command", "Start-Process -FilePath '" + file.Replace("'", "''") + "'" + (rest.Length > 0 ? " -ArgumentList '" + rest.Replace("'", "''") + "'" : "") + " -WorkingDirectory '" + Path.GetDirectoryName(file).Replace("'", "''") + "'", "background", true, "description", "Start " + name));
            if (o.Denied || o.Error || (o.Text ?? "").StartsWith("Not run yet", StringComparison.Ordinal)) { stop = o; return null; }
            DateTime until = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < until && !ctx.Ct.IsCancelled)
            {
                List<AppWindow> all = All(ctx);
                AppWindow mine = all.Find(delegate(AppWindow x) { return !x.Veiled && !before.Contains(x.Hwnd) && string.Equals(AppControl.ExePath(x.Pid), file, StringComparison.OrdinalIgnoreCase); });
                if (mine != null)
                {
                    ctx.Ct.Sleep(250);
                    lock (startedWith) startedWith[mine.Pid] = rest;
                    w.Said.Append("Started ").Append(name).Append(rest.Length > 0 ? " " + rest : "").Append(".\n");
                    w.Sum = "Started " + name;
                    State(ctx).Opened = mine.Hwnd;
                    return mine.Ref(all);
                }
                ctx.Ct.Sleep(200);
            }
            stop = ToolOutcome.Fail(name + " was started, but none of its windows showed up within 15 s. It may still be loading, run without a window, or have ended.");
            return null;
        }

        string Which(ToolContext ctx, string app, string reason, bool second, bool acts, Work w, out ToolOutcome stop)
        {
            stop = null;
            AppSession st = State(ctx);
            if (app.Length == 0) return WindowRef(ctx, st.Shown) ?? "";
            string err;
            List<AppWindow> all = All(ctx);
            AppWindow hit = all.Count > 0 ? AppControl.Pick(all, app, ctx.Cfg.OtherApps, out err) : null;
            if (hit == null) hit = all.Find(delegate(AppWindow x) { return !x.Veiled && string.Equals(x.Process, app, StringComparison.OrdinalIgnoreCase); });
            string rest = "", file = hit == null ? FileOf(ctx, app, out rest) : null;
            if (file != null && !second) hit = all.Find(delegate(AppWindow x) { return !x.Veiled && With(x.Pid, rest) && string.Equals(AppControl.ExePath(x.Pid), file, StringComparison.OrdinalIgnoreCase); });
            AppWindow asks = hit != null && acts ? AppControl.BlockingDialog(hit, all) : null;
            if (asks != null)
            {
                w.Said.Append("\u201C").Append(hit.Title).Append("\u201D waits for its dialog \u201C").Append(asks.Title).Append("\u201D, so this went to the dialog.\n");
                return asks.Ref(all);
            }
            if (hit != null) return hit.Ref(all);
            if (WindowId.IsMatch(app)) { stop = ToolOutcome.Fail("there is no window " + app + " now, it may have closed." + (all.Count > 0 ? " Windows you can use:\n" + AppControl.ListText(all) : "")); return null; }
            if (ctx.Session.Perms.Planning) { stop = ToolOutcome.Fail("Not run: plan mode is on, so no program is opened now."); return null; }
            if (file != null) return Start(ctx, file, rest, w, out stop);
            ToolOutcome o = null;
            st.Opened = IntPtr.Zero;
            if (Others && !second)
            {
                OtherApp there = AppControl.FindApp(AppControl.OtherApps(), app);
                if (there != null && there.Tier != AppTier.Never) o = access.Run(ctx, Json.O("app", app, "reason", reason));
            }
            if (o == null) o = open.Run(ctx, Json.O("name", app, "reason", reason, "second", second));
            w.Take(ctx, o);
            string id = o.Error ? null : WindowRef(ctx, st.Opened);
            if (id == null) { stop = o; return null; }
            string first = (o.Text ?? "").Split('\n')[0];
            int cut = first.IndexOf(" Its window", StringComparison.Ordinal);
            w.Said.Append(cut > 0 ? first.Substring(0, cut) : first).Append('\n');
            w.Sum = o.Summary;
            return id;
        }

        static AppElement ByName(AppSession st, string words, bool field, out string r, out string note)
        {
            r = "";
            note = null;
            string q = Plain(words);
            AppElement best = null;
            int top = 0, many = 0;
            foreach (KeyValuePair<string, AppElement> kv in st.Refs)
            {
                string n = Plain(AppControl.IsCell(kv.Value) && kv.Value.Value.Length > 0 ? kv.Value.Value : kv.Value.Name);
                if (n.Length == 0) continue;
                int s = n == q ? 100 : n.StartsWith(q, StringComparison.Ordinal) ? 60 : n.IndexOf(q, StringComparison.Ordinal) >= 0 ? 45 : n.Length > 3 && q.IndexOf(n, StringComparison.Ordinal) >= 0 && n.Length * 2 > q.Length ? 25 : 0;
                if (s == 0) continue;
                if (field) s += AppControl.IsEdit(kv.Value) ? 60 : AppControl.IsTextField(kv.Value) ? 50 : -20;
                if (s == top) { many++; continue; }
                if (s < top) continue;
                top = s;
                many = 1;
                best = kv.Value;
                r = kv.Key;
            }
            if (many > 1) note = "The window has \u201C" + StepReader.Cut(words, 50) + "\u201D " + many + " times; the first was used. If you meant another, give its ref.";
            return best;
        }

        static string Plain(string s)
        {
            string t = (s ?? "").Replace("&", "").Replace('\u2019', '\'').Replace('\u2018', '\'').Replace('\u201C', '"').Replace('\u201D', '"').Replace('\u2013', '-').Replace('\u00A0', ' ').ToLowerInvariant();
            return Regex.Replace(t, @"\s+", " ").Trim().TrimEnd(':', '.', '\u2026');
        }

        ToolOutcome Again(ToolContext ctx, string window)
        {
            ToolOutcome o = read.Run(ctx, Json.O("window", window.Length > 0 ? window : null));
            return o.Error && window.Length > 0 && !All(ctx).Exists(delegate(AppWindow x) { return x.Ref(All(ctx)) == window; }) ? read.Run(ctx, new Dictionary<string, object>()) : o;
        }

        [ThreadStatic] static bool missing;

        string Place(ToolContext ctx, string words, bool field, string window, int patience, out string r, out string note)
        {
            missing = false;
            AppSession st = State(ctx);
            note = null;
            r = StepReader.IsRef(words) ?? "";
            if (r.Length > 0)
            {
                if (!st.Refs.ContainsKey(r) && st.Knew(r)) Again(ctx, window);
                return null;
            }
            DateTime until = DateTime.UtcNow.AddMilliseconds(patience);
            bool looked = false;
            IntPtr want = IntPtr.Zero;
            List<AppWindow> all = All(ctx);
            foreach (AppWindow x in all) if (window.Length > 0 && x.Ref(all) == window) want = x.Hwnd;
            while (true)
            {
                if (st.Refs.Count > 0 && (want == IntPtr.Zero || st.RefsWindow == want || looked) && ByName(st, words, field, out r, out note) != null) return null;
                if (looked && (DateTime.UtcNow >= until || !ctx.Ct.Sleep(130))) break;
                ToolOutcome o = Again(ctx, window);
                looked = true;
                if (o.Error) return Bare(o.Text);
            }
            missing = true;
            List<string> names = new List<string>();
            foreach (AppElement e in st.Refs.Values) if (e.Name.Length > 0 && e.Name.Length < 40 && names.Count < 24 && !names.Contains(e.Name) && (!field || AppControl.IsEdit(e) || AppControl.IsTextField(e))) names.Add(e.Name);
            return "the window has no " + (field ? "field" : "control") + " called \"" + StepReader.Cut(words, 60) + "\" right now." + (names.Count > 0 ? " It has: " + string.Join(", ", names.ToArray()) + "." : "");
        }

        ToolOutcome Try(ToolContext ctx, UseStep s, string window, bool later, string reason, out string note)
        {
            note = null;
            Dictionary<string, object> a = new Dictionary<string, object>(), from = new Dictionary<string, object>(s.A);
            if (window.Length > 0) a["window"] = window;
            bool changed = false;
            if (s.Do == "click" || s.Do == "key") ArgFixer.HoldArgs(from, ref changed);
            object v;
            foreach (string k in new[] { "button", "double", "clicks", "modifiers", "hold_ms", "right", "repeat", "notches" }) if (from.TryGetValue(k, out v) && v != null) a[k] = v;
            string r = s.Ref, err;
            int patience = s.Maybe ? later ? 1500 : 500 : later ? 6000 : 0;
            switch (s.Do)
            {
                case "open": return ToolOutcome.Fail("name the program in app, not in a step");
                case "close": a["key"] = "alt+F4"; return key.Run(ctx, a);
                case "click":
                case "hover":
                    if (s.Do == "hover" && from.TryGetValue("by", out v))
                    {
                        Match m = Regex.Match(Convert.ToString(v, CultureInfo.InvariantCulture), @"(-?\d+(?:\.\d+)?)\s*[,;\s]\s*(-?\d+(?:\.\d+)?)");
                        if (m.Success) { a["dx"] = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); a["dy"] = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture); return hover.Run(ctx, a); }
                    }
                    if (s.Words.Length > 0 && (err = Place(ctx, s.Words, false, window, patience, out r, out note)) != null) return ToolOutcome.Fail(err);
                    if (r.Length > 0) a["ref"] = r; else { a["x"] = s.X; a["y"] = s.Y; }
                    if (r.Length > 0) a.Remove("window");
                    return s.Do == "click" ? click.Run(ctx, a) : hover.Run(ctx, a);
                case "drag":
                    string to = s.ToRef;
                    if (s.Words.Length > 0 && (err = Place(ctx, s.Words, false, window, patience, out r, out note)) != null) return ToolOutcome.Fail(err);
                    if (s.ToWords.Length > 0 && (err = Place(ctx, s.ToWords, false, window, patience, out to, out note)) != null) return ToolOutcome.Fail(err);
                    if (r.Length > 0) a["ref"] = r; else { a["x"] = s.X; a["y"] = s.Y; }
                    if (to.Length > 0) a["to_ref"] = to; else { a["to_x"] = s.ToX; a["to_y"] = s.ToY; }
                    if (r.Length > 0 || to.Length > 0) a.Remove("window");
                    return drag.Run(ctx, a);
                case "type":
                    if (s.HasInto && (err = Place(ctx, s.Into, true, window, patience, out r, out note)) != null) return ToolOutcome.Fail(err);
                    if (r.Length > 0) { a["ref"] = r; a.Remove("window"); }
                    a["text"] = s.Value;
                    a["enter"] = StepReader.Yes(s.A, "enter") || StepReader.Yes(s.A, "submit");
                    if (StepReader.Yes(s.A, "add")) a["clear"] = false; else if (s.A.ContainsKey("clear")) a["clear"] = StepReader.Yes(s.A, "clear");
                    if (reason.Length > 0) a["description"] = reason;
                    return type.Run(ctx, a);
                case "key":
                    a["key"] = s.Value;
                    if (reason.Length > 0) a["description"] = reason;
                    return key.Run(ctx, a);
                case "scroll":
                    if (s.Value.Length == 0) return ToolOutcome.Fail("scroll takes up, down, left or right; to scroll inside a list, add in with its ref");
                    if (s.Words.Length > 0 && (err = Place(ctx, s.Words, false, window, patience, out r, out note)) != null) return ToolOutcome.Fail(err);
                    a["direction"] = s.Value;
                    if (r.Length > 0) { a["ref"] = r; a.Remove("window"); } else if (s.At) { a["x"] = s.X; a["y"] = s.Y; }
                    return scroll.Run(ctx, a);
                case "wait":
                case "gone": return Wait(ctx, s, window);
            }
            return ToolOutcome.Fail(s.Do + " is not something a program step does");
        }

        ToolOutcome Wait(ToolContext ctx, UseStep s, string window)
        {
            if (s.Words.Length == 0)
            {
                bool early = false;
                double took = s.Seconds;
                AppWindow at = Current(ctx, window);
                if (at == null || s.Seconds < 0.6 || OwnWork(ctx, at)) ctx.Ct.Sleep((int)(s.Seconds * 1000));
                else
                {
                    AppSession was = State(ctx);
                    bool turn = was.Turns.Contains(at.Pid);
                    took = turn ? Changed(ctx, at, s.Seconds, out early) : Settled(ctx, at, s.Seconds, 300 + (int)(Math.Min(10, s.Seconds) * 70), out early);
                    if (early && !turn) was.CutShort = at.Pid;
                    if (early && turn) return ToolOutcome.Ok("Waited " + took.ToString("0.#", CultureInfo.InvariantCulture) + " s, then something changed.", "Waited");
                }
                return ToolOutcome.Ok("Waited " + took.ToString("0.#", CultureInfo.InvariantCulture) + " s" + (early ? ", then the window was ready." : "."), "Waited");
            }
            AppSession st = State(ctx);
            double most = s.Seconds > 0 ? s.Seconds : 30;
            DateTime from = DateTime.UtcNow;
            string says = "\u201C" + StepReader.Cut(s.Words, 60) + "\u201D";
            ctx.Ui.Phase(s.Do == "wait" ? "Waiting for " + says : "Waiting until " + says + " is gone");
            try
            {
                while (true)
                {
                    ToolOutcome o = read.Run(ctx, window.Length > 0 ? Json.O("window", window) : new Dictionary<string, object>());
                    if (o.Error) return o;
                    bool there = (st.Body ?? "").IndexOf(s.Words, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (there == (s.Do == "wait")) { o.Text = says + (there ? " came" : " is gone") + " after " + (DateTime.UtcNow - from).TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture) + " s.\n" + st.Body; o.Summary = "Waited"; st.Head = o.Text.Split('\n')[0]; return o; }
                    if ((DateTime.UtcNow - from).TotalSeconds >= most) return ToolOutcome.Fail(says + (there ? " is still there" : " did not come") + " after " + most.ToString("0", CultureInfo.InvariantCulture) + " s");
                    if (!ctx.Ct.Sleep(150)) return ToolOutcome.Fail("Stopped.");
                }
            }
            finally { ctx.Ui.Phase(""); }
        }

        AppWindow Current(ToolContext ctx, string window)
        {
            List<AppWindow> all = All(ctx);
            IntPtr shown = State(ctx).Shown;
            foreach (AppWindow x in all) if (window.Length > 0 ? x.Ref(all) == window : x.Hwnd == shown) return x;
            return all.Count > 0 ? all[0] : null;
        }

        static double Changed(ToolContext ctx, AppWindow w, double seconds, out bool early)
        {
            bool still;
            DateTime from = DateTime.UtcNow;
            Settled(ctx, w, seconds, 250, out still);
            early = false;
            int[] last = null;
            while (!ctx.Ct.IsCancelled && (DateTime.UtcNow - from).TotalSeconds < seconds && !early)
            {
                int[] now = null;
                using (Bitmap b = AppControl.Exists(w.Hwnd) ? AppControl.Capture(w, false) : null) if (b != null) now = Sampled(b);
                if (now == null) break;
                if (last != null && Apart(now, last)) early = true;
                if (last == null) last = now;
                if (!early) ctx.Ct.Sleep(90);
            }
            if (early) Settled(ctx, w, Math.Max(0.4, Math.Min(2, seconds - (DateTime.UtcNow - from).TotalSeconds)), 300, out still);
            return (DateTime.UtcNow - from).TotalSeconds;
        }

        static double Settled(ToolContext ctx, AppWindow w, double seconds, int calm, out bool early)
        {
            early = false;
            DateTime from = DateTime.UtcNow, still = from;
            int[] last = null;
            int count = -1;
            while (!ctx.Ct.IsCancelled)
            {
                double gone = (DateTime.UtcNow - from).TotalMilliseconds;
                if (gone >= seconds * 1000) break;
                List<AppWindow> all = All(ctx);
                AppWindow at = null;
                foreach (AppWindow x in all) if (x.Hwnd == w.Hwnd) at = x;
                foreach (AppWindow x in all) if (x.Pid == w.Pid && !x.Veiled && (at == null || x.Hwnd == AppControl.Foreground())) at = x;
                if (at == null) { early = true; break; }
                int[] now = null;
                using (Bitmap b = AppControl.Capture(at, false)) if (b != null) now = Sampled(b);
                DateTime t = DateTime.UtcNow;
                if (now == null || last == null || all.Count != count || Apart(now, last)) still = t;
                else if ((t - still).TotalMilliseconds >= calm) { early = (t - from).TotalSeconds < seconds - 0.15; break; }
                last = now;
                count = all.Count;
                ctx.Ct.Sleep(60);
            }
            return (DateTime.UtcNow - from).TotalSeconds;
        }

        static int[] Sampled(Bitmap b)
        {
            const int step = 5;
            int w = b.Width / step, h = b.Height / step;
            int[] s = new int[w * h + 1], line = new int[b.Width];
            s[w * h] = b.Width * 10007 + b.Height;
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * step * d.Stride), line, 0, b.Width);
                    for (int x = 0; x < w; x++) s[y * w + x] = line[x * step];
                }
            }
            finally { b.UnlockBits(d); }
            return s;
        }

        static bool Apart(int[] a, int[] b)
        {
            if (a.Length != b.Length || a[a.Length - 1] != b[b.Length - 1]) return true;
            int off = 0;
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] != b[i] && Math.Abs((a[i] >> 16 & 255) - (b[i] >> 16 & 255)) + Math.Abs((a[i] >> 8 & 255) - (b[i] >> 8 & 255)) + Math.Abs((a[i] & 255) - (b[i] & 255)) > 24) off++;
            return off > Math.Max(12, a.Length / 1500);
        }

        static bool Needs(UseStep s) { return s.Words.Length > 0 || s.ToWords.Length > 0 || s.HasInto && StepReader.IsRef(s.Into) == null || s.Do == "wait" || s.Do == "gone"; }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return ToolOutcome.Fail("app control only works on Windows");
            a = StepReader.Lift(a);
            string wrong, look = Look(a), app = (S(a, "app") ?? "").Trim().Trim('"'), reason = (S(a, "reason") ?? "").Trim();
            List<UseStep> steps = StepReader.Read(a, out wrong);
            if (wrong != null) return ToolOutcome.Fail(wrong);
            if (steps.Count == 0 && look == "programs") return Programs(ctx);
            if (steps.Count == 0 && look == "screen") return vision ? screen.Run(ctx, new Dictionary<string, object>()) : ToolOutcome.Fail("The current model can't see pictures.");
            if (steps.Count > 0 && steps[0].Do == "open") { if (app.Length == 0) app = steps[0].Value; steps.RemoveAt(0); }
            Work w = new Work { Look = vision ? look : look == "none" ? "none" : "controls", Find = (S(a, "find") ?? "").Trim(), Zoom = (S(a, "zoom") ?? "").Trim(), Part = Math.Max(1, I(a, "part", 1)) };
            if (w.Zoom.Length > 0 && w.Look != "both") w.Look = "picture";
            AppSession st = State(ctx);
            if (st.CutShort != 0 && steps.TrueForAll(delegate(UseStep x) { return x.Do == "wait"; })) st.Turns.Add(st.CutShort);
            st.CutShort = 0;
            ToolOutcome stop;
            string window = Which(ctx, app, reason, B(a, "second", false), steps.Count > 0, w, out stop);
            if (stop != null)
            {
                if (steps.Count > 0 && !stop.Error) { stop.Error = true; stop.Text = "Error: " + stop.Text.TrimEnd() + "\nNone of the steps were run."; }
                return stop;
            }
            st.Body = null;
            int done = 0;
            ToolOutcome last = null;
            for (int i = 0; i < steps.Count; i++)
            {
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.").Brief("Stopped");
                UseStep s = steps[i];
                if (steps.Count > 1 && i > 0) ctx.Ui.Phase(s.Name("app"));
                bool final = i + 1 == steps.Count;
                string note;
                ctx.AppOwn = false;
                if (i > 0 && s.At && !steps[i - 1].At && s.Do != "scroll" && (steps[i - 1].Do == "click" || steps[i - 1].Do == "key"))
                {
                    bool soon;
                    AppWindow at = Current(ctx, window);
                    if (at != null) Settled(ctx, at, 1, 150, out soon);
                }
                st.Quick = !final && !Needs(steps[i + 1]) && !Needs(s) && s.Do != "scroll";
                st.Soon = !final && s.Do != "scroll";
                AppControl.Hurry = st.Soon;
                missing = false;
                try { last = Try(ctx, s, window, i > 0, reason, out note); }
                finally { st.Quick = st.Soon = AppControl.Hurry = false; }
                if (last.Error && !last.Denied && s.Maybe && missing)
                {
                    last = ToolOutcome.Ok("Skipped: it isn\u2019t there.", "Skipped, not there");
                    w.Said.Append(steps.Count > 1 ? (i + 1) + ". " : "").Append("Skipped: ").Append(s.Name("app")).Append(". It isn\u2019t there.\n");
                    done++;
                    continue;
                }
                for (int k = 0; k < 20 && i > 0 && last.Error && last.Text.IndexOf(" is disabled, so ", StringComparison.Ordinal) > 0 && ctx.Ct.Sleep(150); k++) last = Try(ctx, s, window, true, reason, out note);
                w.Take(ctx, last);
                if (note != null && !w.Notes.Contains(note)) w.Notes.Add(note);
                string number = steps.Count > 1 ? (i + 1) + ". " : "";
                if (last.Error)
                {
                    w.Failed = true;
                    w.Said.Append(number).Append(steps.Count > 1 ? "Not done: " + s.Name("app") + ": " : "").Append(Bare(last.Text)).Append('\n');
                    if (!final) w.Said.Append("Not run: step").Append(i + 2 < steps.Count ? "s " + (i + 2) + " to " + steps.Count : " " + steps.Count).Append(".\n");
                    break;
                }
                done++;
                string lead = st.Body != null && !string.IsNullOrEmpty(st.Head) && last.Text.StartsWith(st.Head, StringComparison.Ordinal) ? st.Head : last.Text;
                w.Said.Append(number).Append(StepReader.Cut(lead, 900)).Append('\n');
                string now = WindowRef(ctx, st.Shown);
                if (now != null) window = now;
                else if (window.Length > 0 && !final && All(ctx).Count == 0)
                {
                    w.Said.Append("Not run: step").Append(i + 2 < steps.Count ? "s " + (i + 2) + " to " + steps.Count : " " + steps.Count).Append(", since the program has no window now.\n");
                    break;
                }
            }
            if (steps.Count > 1) ctx.Ui.Phase("");
            if (steps.Count > 0) w.Sum = w.Failed ? steps.Count == 1 ? last.Summary : done + " of " + steps.Count + " steps, then: " + StepReader.Cut(Bare(last.Summary), 90) : steps.Count == 1 ? last.Summary : "Did " + done + " steps";
            w.Window = window;
            return Finish(ctx, w, steps.Count, done);
        }

        public ToolOutcome RunOld(ToolContext ctx, AgentTool old, Dictionary<string, object> a)
        {
            if (old is AppOpenTool || old is AppAccessTool || old is ScreenLookTool || Environment.OSVersion.Platform != PlatformID.Win32NT) return old.Run(ctx, a);
            AppSession st = State(ctx);
            Work w = new Work { Look = old is AppScreenshotTool ? "picture" : "controls", Find = "", Zoom = "", Window = "" };
            st.Body = null;
            ToolOutcome o = old.Run(ctx, a);
            if (old is AppScreenshotTool) return o;
            w.Take(ctx, o);
            w.Sum = o.Summary;
            if (o.Error) { w.Failed = true; w.Said.Append(Bare(o.Text)).Append('\n'); if (st.Body == null) return o; }
            else if (st.Body != null && !string.IsNullOrEmpty(st.Head)) w.Said.Append(st.Head).Append('\n');
            else if (st.Body == null) return o;
            return Finish(ctx, w, old is AppReadTool ? 0 : 1, 1);
        }

        ToolOutcome Programs(ToolContext ctx)
        {
            StringBuilder sb = new StringBuilder();
            bool outside = false;
            List<AppWindow> all = All(ctx);
            if (all.Count > 0) { sb.Append("Windows you can use now:\n").Append(AppControl.ListText(all)).Append('\n'); outside = true; }
            if (Others) { ToolOutcome o = access.Run(ctx, new Dictionary<string, object>()); if (!o.Error) { sb.Append(o.Text.Trim()).Append("\n\n"); outside |= o.Untrusted; } }
            ToolOutcome p = open.Run(ctx, new Dictionary<string, object>());
            sb.Append(Bare(p.Text));
            ToolOutcome r = ToolOutcome.Ok(sb.ToString(), p.Error ? p.Summary : "Listed the programs");
            r.Error = p.Error && !outside;
            r.Untrusted = outside;
            return r;
        }

        ToolOutcome Finish(ToolContext ctx, Work w, int steps, int done)
        {
            AppSession st = State(ctx);
            string text = "";
            SeenText seen = null;
            bool wants = w.Look == "controls" || w.Look == "both" || w.Failed;
            bool open = All(ctx).Count > 0;
            if (wants && !w.Denied && (open || steps == 0))
            {
                if (st.Body == null || w.Part > 1)
                {
                    Dictionary<string, object> ask = new Dictionary<string, object>();
                    if (!string.IsNullOrEmpty(w.Window)) ask["window"] = w.Window;
                    if (w.Part > 1) ask["part"] = (double)w.Part;
                    ToolOutcome r = read.Run(ctx, ask);
                    w.Take(ctx, r);
                    if (r.Error) { if (!w.Failed) { w.Failed = true; w.Sum = r.Summary; w.Said.Append(Bare(r.Text)).Append('\n'); } }
                    else
                    {
                        if (w.Sum == null) w.Sum = r.Summary;
                        if (!string.IsNullOrEmpty(st.Head) && st.Head != st.ToldHead)
                        {
                            string before = w.Said.ToString();
                            foreach (string line in st.Head.Trim().Split('\n')) if (before.IndexOf(line.Trim(), StringComparison.Ordinal) < 0) w.Said.Append(line).Append('\n');
                            st.ToldHead = st.Head;
                        }
                    }
                }
                if (st.Body != null) text = Window(ctx, w, st, steps, out seen);
            }
            if (!w.Failed && (w.Look == "picture" || w.Look == "both" || w.Look == "screen") && w.Pictures.Count == 0)
            {
                Dictionary<string, object> ask = new Dictionary<string, object>();
                if (!string.IsNullOrEmpty(w.Window)) ask["window"] = w.Window;
                string zr = StepReader.IsRef(w.Zoom);
                if (zr != null) { ask["ref"] = zr; ask.Remove("window"); } else if (w.Zoom.Length > 0) ask["zoom"] = w.Zoom;
                ToolOutcome p = w.Look == "screen" ? screen.Run(ctx, ask) : picture.Run(ctx, ask);
                w.Take(ctx, p);
                w.Said.Append(Bare(p.Text)).Append('\n');
                if (p.Error) { w.Failed = true; w.Sum = p.Summary; }
                else if (steps == 0 && w.Sum == null) w.Sum = p.Summary;
            }
            string said = w.Said.ToString().Trim();
            ToolOutcome o = new ToolOutcome();
            o.Text = (w.Failed ? "Error: " : "") + said + (said.Length > 0 && text.Length > 0 ? "\n\n" : "") + text;
            o.Error = w.Failed;
            o.Denied = w.Denied;
            o.Summary = w.Sum ?? "Read the window";
            foreach (string n in w.Notes) o.AddNote(n);
            if (w.Pictures.Count > 0) o.Images = w.Pictures;
            o.App = w.Mixed ? null : w.App;
            o.Untrusted = w.App != null || !w.Failed;
            ctx.AppOwn = w.Any && w.Own;
            if (seen != null) { o.Seen = seen; seen.Give(); }
            return o;
        }

        static string Window(ToolContext ctx, Work w, AppSession st, int steps, out SeenText seen)
        {
            seen = null;
            AgentSession session = ctx.Session;
            string body = st.Body.Trim();
            int nl = body.IndexOf('\n');
            string head = nl > 0 && body.StartsWith("Window \"", StringComparison.Ordinal) ? body.Substring(0, nl) : "", rest = head.Length > 0 ? body.Substring(nl + 1) : body;
            string id = WindowRef(ctx, st.Shown);
            if (id != null && head.StartsWith("Window \"", StringComparison.Ordinal)) head = "Window " + id + head.Substring(6);
            if (w.Find.Length > 0) return head + "\n" + BrowseTool.About(rest, w.Find).Replace("on the page", "in the window");
            if (w.Part > 1) return head + "\n" + rest;
            List<string> now = Since.Cut(rest);
            string where = st.Shown.ToString();
            if (session.WindowsSeen == null) session.WindowsSeen = new Dictionary<string, SeenText>();
            SeenText was;
            if (session.WindowsSeen.TryGetValue(where, out was) && was.Stands(session))
            {
                string news = Since.Of(was.Lines, now, Math.Max(400, Math.Max(was.Whole, rest.Length) / 2));
                if (news != null && was.Grown + news.Length <= Math.Max(1500, was.Whole) && !(steps == 0 && news.Length == 0 && was.Asked > 0))
                {
                    if (steps == 0) was.Asked++; else was.Asked = 0;
                    was.Lines = now;
                    was.Grown += news.Length;
                    seen = was;
                    string title = head != was.Title ? head + "\n" : "Window " + id + ": ";
                    was.Title = head;
                    if (news.Length == 0) return title + (steps == 0 ? "its controls are the same as when you last saw them." : "its controls read the same as before." + (ctx.Cfg.Vision ? " A program that draws its own picture only shows a change in one: look=picture." : ""));
                    return title + "changed since you last saw it (~ now reads, + new, - gone; the rest is the same and its refs still work):\n" + news;
                }
            }
            seen = new SeenText { Where = where, Title = head, Lines = now, Whole = rest.Length };
            session.WindowsSeen[where] = seen;
            return head + "\n" + rest;
        }
    }
}
