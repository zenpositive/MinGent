using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static partial class PageComposer
    {
        static readonly string[] Screens =
        {
            "list inbox mail feed reader notes articles", "dashboard overview figures stats statistics analytics metrics report", "table records grid admin crud", "people users members team staff customers roles accounts", "board kanban pipeline stages", "calendar week schedule booking planner",
            "settings preferences options", "signin login signup register password", "form create add edit", "record detail details order invoice profile", "plan pricing billing subscription",
            "focus countdown timer player single", "tool calculator converter counter configurator generator", "steps wizard onboarding checkout questions quiz", "chat conversation messages assistant", "editor canvas drawing", "control server console machine device terminal service"
        };

        static readonly Dictionary<string, string> Works = new Dictionary<string, string>
        {
            { "list", "choosing an entry with the mouse and the arrow keys, the search, adding one, done and delete with undo, and on narrow windows the way in and back" },
            { "dashboard", "the periods, and reading single values off the curve with the mouse, if points were given with names" },
            { "table", "sorting by every column, the search, the filter by state, the menu of a row, choosing several, adding, deleting with undo, the count and the sum" },
            { "people", "sorting, the search, the filter by state, changing a role, choosing several, inviting, removing with undo" },
            { "board", "moving cards with the mouse, by the menu of a card and with Ctrl and the arrow keys, adding and deleting with undo" },
            { "calendar", "going from week to week, opening an entry, adding one with the button or by a click on a free hour, entries side by side when they overlap: --at is the hour an entry begins, counted from the first one shown, --long how many hours it lasts" },
            { "settings", "the switches, choices and steppers, saving a text field, the question before something is deleted" },
            { "signin", "going from one step to the next, showing the password, saying what is wrong. right() decides whether an answer is accepted and next is where it leads: connect those two" },
            { "form", "the switches and choices, saying at the field what is missing, sending" },
            { "record", "editing the facts in place with undo, the main button with an entry in the history" },
            { "plan", "the period, choosing another plan with undo" },
            { "focus", "adding an entry, taking one away, the next one moving up" },
            { "tool", "all controls and the rolling result. work(given) gets the values by name and returns the results in order: write the calculation there" },
            { "steps", "going on and back, waiting for an answer, the summary and the end" },
            { "chat", "writing with Enter and Shift+Enter, sending a file by its name, new messages at the end" },
            { "editor", "choosing a tool, the zoom, the values with undo and redo" },
            { "control", "start, stop and restart with the state between, the console with its input and the arrow keys for earlier commands, copying an address, and with several machines choosing one and adding one. Connect the real thing in the script: server (with several machines servers, a list) has name, write(line) for a line in the console, meter(name, text), become(true or false, word) for the state, and send.start, send.stop, send.command(text) and send.own (your own button), which the buttons and the input call" }
        };

        const string Pieces = "Ready in the styles: .button (with .quiet, .bare or .danger), .input (also around a select or textarea), .field (label, field, <small class=\"wrong\"> for an error; two side by side in .pair), .pick for two to five choices, .switch, .step, .mark with style=\"--tone: var(--good)\" (or --warn, --bad), .empty for a screen without content, .huge, .num, .soft, " +
            "<dialog class=\"add\"> with a form and <div class=\"ends\"> for its buttons, and <div class=\"menu\" popover>. Ready in the script: $ and $$ (find one, find all), tell(text, undo) for the short message, asks(main, save) for the dialog that adds something, sure(question, verb, then) before something is lost for good, openMenu(menu, button), roll(element, text) for figures, flip(items, change) when things change places, drop(element, then) when one goes, shake(element). Use them, so that everything moves the same way. " +
            "Colours are variables: --ground, --ink, --soft, --line, --fill, --press and --on-press for what is pressed, --flat and --on-flat for the strong colour, --raised, --good, --warn, --bad.";

        static string Screen(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0) return null;
            foreach (string l in Screens) if (l.Split(' ')[0] == s) return s;
            foreach (string l in Screens) foreach (string w in l.Split(' ')) if (Regex.IsMatch(s, @"\b" + w + @"s?\b")) return l.Split(' ')[0];
            return "";
        }

        static string Names() { return string.Join(", ", Array.ConvertAll(Screens, delegate(string l) { return l.Split(' ')[0]; })); }

        static readonly Dictionary<string, string> Like = new Dictionary<string, string>
        {
            { "table", "Lumi Oy | Web design, November | 1 240.00 \u20ac | paid\nKahvila Runo | Menu, spring | 320.00 \u20ac | overdue" },
            { "people", "Aino Virtanen | aino@runo.fi | Owner | Now\nOlli Rask | olli@runo.fi | Editor | Yesterday" },
            { "list", "Maija Virtanen | 09:12 | Rear brake squeals | new\n> The rear brake squeals and the gears skip. Wants it back by Friday.\nOlli Rask | 08:40 | Front wheel out of true | waiting" },
            { "record", "# Order\nCustomer | Amara Okafor | amara@okafor.fi\nTotal | 184.00 \u20ac\n# Items\nWool blanket, grey | 1 | 129.00 \u20ac\n# History\nPaid by card | 12 Dec, 14:20" },
            { "form", "# What\nName | [Winter market]\nKind | Concert / Market* / Match\n# When\nDate | [12.1.2027]\nTickets at the door | on" },
            { "settings", "# General\nName | Night owls\nTheme | System / Light* / Dark\nQuiet hours | on | Nobody gets a sound between 23 and 7\nWait before writing | 10 min\n# Leaving\nDelete this shop" },
            { "signin", "Email | | The one you signed up with\nPassword\n# Other ways\nCreate an account" },
            { "plan", "# Plans\nFree | 0 \u20ac | 3 projects\nStudio | 18 \u20ac / 180 \u20ac | 50 projects | current\n# Used\nProjects | 31 of 50" },
            { "dashboard", "# Now\nListening tonight | 861 | 59 more than last Saturday\nLongest visit | 3 h 12 min\n# Next on air\nNight train | 21:00 | Host: Sari Lehto\nSlow jazz | 23:00" },
            { "board", "# To do\nNew brake pads | Olli | by Friday\n# In work\nWheel, front | Maija | today\n# Ready\nYearly service | Sari" },
            { "calendar", "# Mon 4\nTeam meeting | 09:00-10:00 | Room 3\n# Tue 5 (today)\nBoard | 10:00-11:30 | Room 1" },
            { "steps", "# What is broken?\nA wheel\nThe brakes\n# How can we reach you?\nPhone | [040 123 4567]" },
            { "chat", "Olli | 09:12 | Is the bike ready?\nMe | 09:14 | At four today." },
            { "focus", "Lapland by train | 18 days | Tuesday 12 January\nAino's birthday | 40 days | 3 February, turns 7" },
            { "tool", "# Given\nAmount | 12000 \u20ac (1000 to 50000)\nYears | 5 (1 to 15)\n# Result\nA month | 225.91 \u20ac" },
            { "editor", "# Layers\nHeadline\nPhotograph\n# Size\nWidth | 1080 px\nHeight | 1350 px" },
            { "control", "# Survival\nState | running | for 14 hours\nCPU | 38 %\nMemory | 5.2 / 8 GB\nPlayers | 7 / 20\nAddress | play.example.com\n# Creative\nState | stopped | since yesterday\nCPU | 0 %\nMemory | 0 / 4 GB\nPlayers | 0 / 20\nAddress | creative.example.com\n# Console Survival\n[09:12:40] Aino joined the game\n[10:03:17] Can't keep up! Is the server overloaded?" }
        };

        static readonly string[] Known = { "screen", "headline", "name", "line", "button", "links", "picture", "colours", "colors", "alt", "lang", "format", "pages", "points", "columns", "done", "layout", "list", "sign", "face", "invented", "watch", "brief", "kind", "fonts", "parts", "path", "view", "close", "save", "wanted", "take", "folder", "window", "opening", "app" };

        static string Listed(object want)
        {
            string text = Lines(want, "list");
            Dictionary<string, object> d = want as Dictionary<string, object>;
            if (text.Length > 0 || d == null) return text;
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<string, object> e in d)
            {
                if (Array.Exists(Known, delegate(string k) { return e.Key.StartsWith(k, StringComparison.OrdinalIgnoreCase); })) continue;
                Dictionary<string, object> one = new Dictionary<string, object> { { "list", e.Value } };
                string held = Lines(one, "list");
                if (!(e.Value is List<object>) && held.IndexOf('|') < 0 && held.IndexOf('\n') < 0) continue;
                if (!held.StartsWith("#", StringComparison.Ordinal)) sb.Append("# ").Append(e.Key.Substring(0, 1).ToUpperInvariant()).Append(e.Key.Substring(1).Replace('_', ' ')).Append('\n');
                sb.Append(held).Append('\n');
            }
            return sb.ToString();
        }

        static string Again(object want, string kind, string path)
        {
            Dictionary<string, object> o = Json.O("screen", kind);
            foreach (string k in new[] { "headline", "name", "links", "button", "columns", "watch", "points", "colours", "fonts" }) { string v = S(want, k); if (v.Length > 0) o[k] = v; }
            if (!o.ContainsKey("headline")) o["headline"] = "Invoices";
            if (!o.ContainsKey("name")) o["name"] = "Kontti";
            o["list"] = Like[kind];
            o["path"] = string.IsNullOrEmpty(path) ? "index.html" : path;
            return Json.Write(o);
        }

        static string Lines(object want, string k)
        {
            List<object> l = Json.Get(want, k) as List<object>;
            if (l == null) return S(want, k);
            StringBuilder sb = new StringBuilder();
            foreach (object o in l)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                List<object> inner = d == null ? null : Json.List(d, "items");
                if (d == null) sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture)).Append('\n');
                else if (inner != null) sb.Append("# ").Append(S(d, "title")).Append('\n').Append(Lines(d, "items")).Append('\n');
                else sb.Append(string.Join(" | ", new List<object>(d.Values).ConvertAll(delegate(object v) { return Convert.ToString(v, CultureInfo.InvariantCulture); }).ToArray())).Append('\n');
            }
            return sb.ToString();
        }

        static List<object> Points(object want)
        {
            List<object> l = new List<object>();
            string all = Lines(want, "points");
            foreach (string part in all.Split(all.IndexOf('\n') >= 0 ? new[] { '\n' } : all.IndexOf(';') >= 0 ? new[] { ';' } : new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Match m = Regex.Match(part.Trim(), @"^(.*?)[\s:|=]*(-?\d[\d\u00a0]*(?:[.,]\d+)?)\s*\D{0,3}$");
                double v;
                if (m.Success && double.TryParse(m.Groups[2].Value.Replace("\u00a0", "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) l.Add(new List<object> { m.Groups[1].Value.Trim(), v });
            }
            return l;
        }

        static readonly Regex Coded = new Regex(@"\b(Mono|Code|Courier|Typewriter)\b", RegexOptions.CultureInvariant);
        static readonly Regex Look = new Regex(@"<style id=""look"">.*?</style>", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        static readonly Regex Entry = new Regex(@"<li><a href=""#([^""]+)""[^>]*>.*?<span[^>]*>(.*?)</span></a></li>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

        public static bool App(string html) { return html.Contains("<style id=\"base\">") && html.Contains("<style id=\"first\">") && Regex.IsMatch(html, "<div class=\"(?:app|app plain|editor)\">|<main class=\"(?:stage|door)\">|<form class=\"steps\""); }

        static string Text(string html) { return Regex.Replace(html, "<[^>]+>", "").Replace("&lt;", "<").Replace("&quot;", "\"").Replace("&amp;", "&").Trim(); }

        static readonly Regex Nameless = new Regex(@"^(?:index|page|main|app|application|program|project|screen|window|start|home|test|design|demo|untitled|form|new|code|source|file)[-_ ]?\d*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Stands(string name, PagePlan plan, string path)
        {
            if (name.Length > 0) return name;
            string file = string.IsNullOrEmpty(path) ? "" : Path.GetFileNameWithoutExtension(path.Trim().TrimEnd('\\', '/')).Replace('_', ' ').Replace('-', ' ').Trim();
            if (file.Length > 2 && !Nameless.IsMatch(file)) return file.Substring(0, 1).ToUpperInvariant() + file.Substring(1);
            return plan != null ? plan.Name ?? "" : "";
        }

        static ToolOutcome Interface(ToolContext ctx, object want, string screen, string path)
        {
            ToolOutcome o = Drafted(ctx, want, screen, path);
            if (o != null && !o.Error && S(want, "headline").Length == 0) o.AddNote("headline was left out, so the name stands at the top of the screen. Change that text in the file if it should say what stands there, like \"Invoices\".");
            return o;
        }

        static ToolOutcome Drafted(ToolContext ctx, object want, string screen, string path)
        {
            string kind = Screen(screen);
            if (string.IsNullOrEmpty(kind)) return ToolOutcome.Fail("screen is one of: " + Names() + ".");
            string headline = S(want, "headline").TrimEnd('.'), name = S(want, "name");
            PagePlan plan = ctx.Session.Plan != null && ctx.Session.Plan.Screen != null ? ctx.Session.Plan : null;
            if (headline.Length == 0) headline = Stands(name, plan, path);
            if (headline.Length == 0) return ToolOutcome.Fail("headline is missing: what stands at the top of this screen, like \"Invoices\". Send the same call again like this:\n" + Again(want, kind, path));
            string listed = Listed(want);
            int wide = kind == "table" || kind == "people" ? Columns(want).Count : 0;
            if (wide > 1) listed = Barred(listed, wide);
            if (wide > 2 && listed.Trim().Length > 0 && listed.IndexOf('|') < 0) return ToolOutcome.Fail("The values of a row can't be told apart. Put | between them, in the order of columns, and send the same call again with list like this:\n" + string.Join(" | ", Columns(want).ConvertAll(delegate(object c) { return "[" + c + "]"; }).ToArray()));
            List<object> groups = SheetList.Read(listed);
            if (groups == null) return ToolOutcome.Fail("One field is missing: list, everything that stands on the screen, one entry per line, with # headings where it has groups. This is your call with the list filled in as an example. Put the real content there and send it:\n" + Again(want, kind, path));
            BrowserPane pane = ctx.Browser as BrowserPane;
            if (pane == null || !pane.Available) return ToolOutcome.Fail("The built-in browser is not available on this PC, so the screen can't be worked out here. Build it by hand with the guide.");
            pane = pane.Backstage;
            string err, full = string.IsNullOrEmpty(path) ? plan != null && plan.File != null ? plan.File : AgentPaths.Resolve("index.html", ctx.Workspace, out err) : AgentPaths.Resolve(path, ctx.Workspace, out err), ext, had = null;
            if (full == null) return ToolOutcome.Fail("path must be the .html file to write");
            ext = Path.GetExtension(full).ToLowerInvariant();
            bool page = ext == ".html" || ext == ".htm", program = ext == ".cs";
            string shared = program ? Path.Combine(Path.GetDirectoryName(full), Path.GetFileNameWithoutExtension(full) + ".Look.cs") : null;
            string[] mark = null;
            if (program && File.Exists(full))
            {
                string deny = ctx.CheckRead(full);
                if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
                Match m = File.Exists(shared) ? Marked.Match(File.ReadAllText(shared)) : Match.Empty;
                had = File.ReadAllText(full);
                if (!m.Success || !Paged.IsMatch(had)) return ToolOutcome.Fail(FileJobTool.Rel(ctx, full) + " exists already and wasn't written by this call. Give the new program a file of its own, or change that one with edit_file.");
                mark = m.Groups[1].Value.Split('|');
            }
            if (!program && ctx.Session.Faces.Count == 0) return ToolOutcome.Fail("Choose the typefaces first: send the same call together with fonts that suit this one, written like these: " + DesignGuide.Pairs(true) + ". The first one is for headings and big figures, the second for everything else; one family can do both.");
            bool alone = kind == "focus" || kind == "steps" || kind == "editor" || kind == "signin";
            if (!program && File.Exists(full)) { string deny = ctx.CheckRead(full); if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; } had = File.ReadAllText(full); }
            bool add = mark != null || had != null && page && App(had);
            if (add && !program && !Look.IsMatch(had)) return ToolOutcome.Fail(FileJobTool.Rel(ctx, full) + " was made by an older Mingent. Change it with edit_file in its own styles, or build the new screens in a file of their own.");
            if (add && !program && (alone || !Regex.IsMatch(had, "<div class=\"app( plain)?\">"))) return ToolOutcome.Fail((alone ? "A " + kind + " screen fills a window of its own" : FileJobTool.Rel(ctx, full) + " holds a screen that fills the window by itself") + ", so give the new one a path of its own. It keeps the look.");
            List<object> colours = new List<object>(), links = Links(want);
            foreach (Match m in Regex.Matches(S(want, "colours") + " " + S(want, "colors"), @"#[0-9a-fA-F]{6}\b")) if (colours.Count < 4) colours.Add(m.Value);
            if (mark != null)
            {
                if (links.Count == 0) { foreach (Match m in Paged.Matches(had)) links.Add(m.Groups[1].Value); links.Add(headline); links.Add("Settings"); }
                name = Regex.Match(had, "\\bTitle='([^']*)'").Groups[1].Value.Replace("&amp;", "&").Replace("&apos;", "'").Replace("\"\"", "\"");
                colours.Clear();
                foreach (Match m in Regex.Matches(mark[1], "#[0-9a-fA-F]{6}")) colours.Add(m.Value);
            }
            else if (add)
            {
                links.Clear();
                foreach (Match m in Entry.Matches(had)) links.Add(Text(m.Groups[2].Value));
                if (links.Count == 0)
                {
                    foreach (Match m in Regex.Matches(had, "<main id=\"[^\"]+\".*?<h1>(.*?)</h1>", RegexOptions.Singleline)) links.Add(Text(m.Groups[1].Value));
                    links.Add(headline);
                }
                if (name.Length == 0) name = Text(Regex.Match(had, "<a class=\"brand\"[^>]*>(.*?)</a>").Groups[1].Value);
            }
            else if (name.Length == 0) name = plan != null ? plan.Name : headline;
            string lang = "";
            if (mark != null) { Match m = Regex.Match(File.ReadAllText(shared), "Tongue = System\\.Globalization\\.CultureInfo\\.GetCultureInfo\\(\"([A-Za-z-]+)\"\\)"); lang = m.Success ? m.Groups[1].Value : "en"; }
            else if (add) { Match m = Regex.Match(had, "<html[^>]*\\blang=\"([A-Za-z-]+)\""); lang = m.Success ? m.Groups[1].Value : ""; }
            if (lang.Length == 0) lang = Tongues.Of(S(want, "lang"), headline + "\n" + S(want, "line") + "\n" + S(want, "button") + "\n" + S(want, "watch") + "\n" + S(want, "done") + "\n" + Lines(want, "links") + "\n" + Lines(want, "columns") + "\n" + Lines(want, "list"));
            PagePlan made = new PagePlan { Name = name, Headline = headline, Lang = lang, Screen = kind, Sign = S(want, "sign"), About = S(want, "line"), Invented = string.Equals(S(want, "invented"), "true", StringComparison.OrdinalIgnoreCase) };
            Dictionary<string, object> spec = Json.O("screen", kind, "headline", headline, "name", name, "line", S(want, "line"), "button", S(want, "button"), "links", links, "alt", "", "groups", groups, "points", Points(want), "columns", Columns(want), "seed", Seed(name), "add", add, "done", S(want, "done"), "free", ctx.Session.Wished, "bare", add && !program && had.IndexOf("<ul class=\"nav\">", StringComparison.Ordinal) < 0);
            spec["lang"] = lang;
            bool drawn = !add || mark == null && Regex.IsMatch(had, "<ul class=\"nav\">\\s*<li><a [^>]*><svg");
            List<object> entries = new List<object>(links);
            if (add && !entries.Exists(delegate(object x) { return string.Equals(Convert.ToString(x, CultureInfo.InvariantCulture).Trim(), headline.Trim(), StringComparison.OrdinalIgnoreCase); })) entries.Add(headline);
            List<object> marks = drawn ? PageIcons.Menu(entries, S(want, "icons")) : null;
            if (marks != null) spec["icons"] = marks;
            Dictionary<string, object> words = Tongues.For(ctx, lang);
            if (words != null) spec["words"] = words;
            if (made.Invented) spec["invented"] = true;
            if (Tone(S(want, "look")) == "loud") spec["loud"] = true;
            if (S(want, "watch").Length > 0) spec["watch"] = S(want, "watch");
            Match over = Regex.Match(Lines(want, "points"), @"\A\s*#+\s*([^\n]{2,60})");
            if (over.Success) spec["curve"] = over.Groups[1].Value.Trim();
            if (colours.Count > 0) spec["colours"] = colours;
            else if (!program && plan != null && plan.Colours != null) spec["colours"] = colours = plan.Colours;
            made.Colours = colours.Count > 0 ? colours : null;
            if (mark != null) spec["skin"] = mark[0];
            else if (!program && plan != null && plan.Look != null && S(want, "colours").Length + S(want, "colors").Length == 0) spec["skin"] = plan.Look;
            if (program)
            {
                spec["program"] = true;
                if (Native.Animations && !Native.WindowsMoves) spec["moves"] = true;
                Sign sign = Signs.For(made.Sign, kind, name, headline, made.About);
                if (sign != null) spec["sign"] = sign.Json;
            }
            string temp = Path.Combine(Path.GetTempPath(), "mingent-design-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            try
            {
                Directory.CreateDirectory(temp);
                byte[] letters = null;
                if (program)
                {
                    int weight = 0;
                    string family = null;
                    if (mark != null && mark.Length > 3) { family = mark[2]; int.TryParse(mark[3], out weight); letters = Packed(Path.ChangeExtension(full, ".resources")); }
                    else letters = Face(ctx, S(want, "face"), Seed(name), out family, out weight);
                    if (letters != null) { File.WriteAllBytes(Path.Combine(temp, "head.ttf"), letters); spec["head"] = Json.O("family", family, "weight", weight); }
                }
                ImageData sheet = null;
                int pick = 0;
                string said = null, bad = Drawn(ctx, pane, made, spec, temp, add, out sheet, out pick, out said);
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                if (bad != null) return ToolOutcome.Fail(bad);
                if (mark != null) return Paged2(ctx, full, had, made.Layouts[0], kind);
                if (add)
                {
                    PageLayout l = made.Layouts[0];
                    if (had.Contains("<main id=\"" + l.Id + "\"")) return ToolOutcome.Fail("The screen " + headline + " is in " + FileJobTool.Rel(ctx, full) + " already. Change it with edit_file" + (plan != null ? ", or give the whole app another look with {\"layout\": N}" : "") + ".");
                    return Added(ctx, full, had, l, kind, headline);
                }
                bool other = made.Layouts[pick].Kind != kind;
                if (other) made.Screen = made.Layouts[pick].Kind;
                if (program) return Program(ctx, made, pick, full, sheet, said, made.Screen, letters, links);
                ctx.Session.Plan = made;
                return Built(ctx, made, pick, full, had, sheet, said);
            }
            catch (IOException e) { return ToolOutcome.Fail(e.Message); }
        }

        static string Barred(string list, int wide)
        {
            string[] lines = list.Replace("\r", "").Split('\n');
            Predicate<string> real = delegate(string l) { l = l.Trim(); return l.Length > 0 && l[0] != '#' && l[0] != '>'; };
            string[] rows = Array.FindAll(lines, real);
            if (rows.Length == 0 || Array.Exists(rows, delegate(string l) { return l.IndexOf('|') >= 0; })) return list;
            foreach (string gap in new[] { @"\t", @"\s*;\s*", @",\s+", @"\s*,\s*" })
            {
                if (Array.FindAll(rows, delegate(string l) { return Regex.Split(l.Trim(), gap).Length == wide; }).Length * 10 < rows.Length * 6) continue;
                return string.Join("\n", Array.ConvertAll(lines, delegate(string l)
                {
                    if (!real(l)) return l;
                    List<string> p = new List<string>(Regex.Split(l.Trim(), gap));
                    while (p.Count > wide) { p[1] += ", " + p[2]; p.RemoveAt(2); }
                    return string.Join(" | ", p.ToArray());
                }));
            }
            return list;
        }

        static List<object> Columns(object want)
        {
            List<object> l = new List<object>();
            foreach (string s in S(want, "columns").Split(new[] { ',', ';', '\n', '|' }, StringSplitOptions.RemoveEmptyEntries)) if (s.Trim().Length > 0 && l.Count < 7) l.Add(s.Trim());
            return l;
        }

        static string Drawn(ToolContext ctx, BrowserPane pane, PagePlan plan, Dictionary<string, object> spec, string temp, bool add, out ImageData sheet, out int pick, out string said)
        {
            sheet = null;
            pick = 0;
            said = null;
            bool program = spec.ContainsKey("program");
            if (!program)
            {
                SavedFace head = ctx.Session.Faces[0], code = ctx.Session.Faces.Find(delegate(SavedFace x) { return Coded.IsMatch(x.Name); }), text = ctx.Session.Faces.Find(delegate(SavedFace x) { return x != head && (ctx.Session.Wished || !Coded.IsMatch(x.Name)); }) ?? head;
                if (code != null) spec["mono"] = code.Name;
                plan.Fonts = head.Sheet;
                Dictionary<string, object> hf = Json.O("family", head.Name, "weight", head.Heavy);
                if (head.Stretch.Length > 0) hf["stretch"] = head.Stretch;
                spec["head"] = hf;
                spec["text"] = Json.O("family", text.Name, "weight", text.Plain);
            }
            object face = program ? Json.Get(spec, "head") : null;
            string links = program ? face == null ? "" : "<style>@font-face { font-family: \"" + Json.Str(face, "family") + "\"; font-weight: " + Json.Num(face, "weight") + "; src: url(\"head.ttf\"); }</style>" : Styles(ctx), host = Path.Combine(temp, "host.html");
            File.WriteAllText(host, "<!doctype html><meta charset=\"utf-8\">" + links + "<body>");
            if (ctx.Ui != null) ctx.Ui.Phase("Working out the screen " + plan.Headline);
            object found;
            Bitmap shot;
            string err = pane.Work(host, 1200, 800, "(async()=>{" + ComposeScript.Code + "\n" + (program ? ComposeScript.Programs + "\n" : "") + ComposeScript.Moves + ComposeScript.Screens + "\nreturn await interfaces(" + Json.Write(spec) + ");})()", false, ctx.Ct, out found, out shot);
            if (err != null) return err;
            foreach (object o in Json.List(found, "list") ?? new List<object>())
                plan.Layouts.Add(new PageLayout { Name = Json.Str(o, "name") ?? "", Vars = Json.Str(o, "vars") ?? "", Css = Json.Str(o, "css") ?? "", Html = Json.Str(o, "html") ?? "", Js = Json.Str(o, "js") ?? "", Id = Json.Str(o, "id") ?? "", Entry = Json.Str(o, "entry") ?? "", Nav = Json.Str(o, "nav") ?? "", Kind = Json.Str(o, "kind") ?? plan.Screen, Code = Json.Str(o, "code"), Used = Json.Str(o, "used"), Skin = Json.Str(o, "look"), Part = Json.Str(o, "part"), Page = Json.Str(o, "page"), Badge = Json.List(o, "icon") });
            if (plan.Layouts.Count == 0) return "the screen could not be worked out";
            object tones = Json.Get(found, "about", "colours");
            plan.Accent = Json.Str(tones, "accent") ?? "#333";
            plan.OnAccent = Json.Str(tones, "onAccent") ?? "#fff";
            if (add) return null;
            for (int i = 0; i < plan.Layouts.Count; i++)
            {
                PageLayout l = plan.Layouts[i];
                File.WriteAllText(Path.Combine(temp, (i + 1) + ".html"), "<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" + links + "<style>" + ComposeScript.App + l.Css + l.Vars + "\n" +
                    "*, ::before, ::after { animation: none !important; transition: none !important; } ::-webkit-scrollbar { display: none; }</style>" + Quiet + "<body>" + l.Html + "<script>" + l.Js + "</script>");
            }
            int down;
            File.WriteAllText(Path.Combine(temp, "sheet.html"), program ? Sheet(plan.Layouts.Count, new PaperSize { W = plan.Screen == "focus" ? 860 : 1180, H = plan.Screen == "focus" ? 660 : 760 }, 1, out down) : Sheet(plan.Layouts.Count, out down));
            err = pane.Work(Path.Combine(temp, "sheet.html"), 1560, down, "document.fonts.ready.then(()=>new Promise(r=>setTimeout(()=>r(1),450)))", true, ctx.Ct, out found, out shot);
            if (err != null) return err;
            if (shot == null) return "the screens could not be drawn";
            using (shot) sheet = ImageTools.Encode(shot, 1560);
            if (plan.Layouts.Count > 1) pick = SecondLook.Look(ctx, sheet, plan.Layouts.Count, program, plan.Layouts.Exists(delegate(PageLayout x) { return x.Kind != plan.Layouts[0].Kind; }), out said) - 1;
            return null;
        }

        static ToolOutcome Built(ToolContext ctx, PagePlan plan, int pick, string full, string had, ImageData sheet, string said)
        {
            PageLayout l = plan.Layouts[pick];
            string ext = Path.GetExtension(full).ToLowerInvariant(), rel = FileJobTool.Rel(ctx, full), err, folder = Path.GetDirectoryName(ext == ".html" || ext == ".htm" ? full : AgentPaths.Resolve("index.html", ctx.Workspace, out err));
            if (ext == ".html" || ext == ".htm") plan.Fonts = WebFonts.Beside(ctx, folder, plan.Fonts);
            string fonts = "<link rel=\"stylesheet\" href=\"" + Esc(From(folder, plan.Fonts)) + "\">\n";
            StringBuilder told = new StringBuilder();
            List<string> written = new List<string>();
            plan.Look = l.Name;
            if (ext != ".html" && ext != ".htm" || had != null && !App(had))
                told.Append(had == null || ext != ".html" && ext != ".htm" ? "This is not an HTML page, so here is the code to build it from in the project's own way." : rel + " is a page of its own, so nothing was changed in it. Here is the code.").Append('\n').Append(fonts).Append("<style>\n").Append(ComposeScript.App).Append(l.Css).Append(l.Vars).Append("\n</style>\n").Append(l.Html).Append("<script>\n").Append(l.Js).Append("</script>");
            else
            {
                string text;
                if (had != null) text = Look.Replace(had, delegate(Match m) { return "<style id=\"look\">\n" + l.Vars + "\n</style>"; }, 1);
                else
                {
                    string lang = Regex.IsMatch(plan.Lang ?? "", @"^[a-zA-Z]{2,3}(-[a-zA-Z]{2,4})?$") ? plan.Lang : "en";
                    text = "<!doctype html>\n<html lang=\"" + lang + "\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1, viewport-fit=cover\">\n<title>" + Esc(plan.Name) + "</title>\n<link rel=\"icon\" href=\"" + Icon(plan) + "\">\n" + fonts +
                        "<style id=\"base\">\n" + ComposeScript.App + "</style>\n<style id=\"first\">\n" + l.Css + "</style>\n<style id=\"look\">\n" + l.Vars + "\n</style>\n</head>\n<body>\n" + l.Html + "<script id=\"parts\">\n" + l.Js + "</script>\n</body>\n</html>\n";
                }
                ToolOutcome fail;
                string target = FileJobTool.Output(ctx, full, null, out fail);
                if (target == null) return fail;
                File.WriteAllText(target, text, new UTF8Encoding(false));
                plan.File = full;
                written.Add(full);
                told.Append(rel).Append(had == null ? " is written: the " + plan.Screen + " screen " + plan.Headline + " with its typefaces, colours, icons and the version for phones, look " : " has another look now: ").Append(pick + 1).Append(had == null ? "." : ". Everything else in it stays as it was.");
                if (!string.IsNullOrEmpty(said)) told.Append(" A second designer chose it: ").Append(said);
                if (sheet != null && ctx.Cfg.Vision && plan.Layouts.Count > 1) told.Append("\nThe sheet shows every look on a computer and on a phone. If you would rather have another one, send {\"layout\": N}; only colours, corners and distances change, your code stays.");
                if (had == null)
                {
                    told.Append("\n\nWorks already: ").Append(Works[plan.Screen]).Append(Knows(l.Js)).Append(plan.Screen == "focus" || plan.Screen == "steps" || plan.Screen == "editor" || plan.Screen == "signin" ? "." : ", and the menu: an entry opens the <main> whose id stands in its link.").Append(plan.Screen == "steps" || plan.Screen == "editor" || plan.Screen == "signin" || plan.Screen == "form" || plan.Screen == "dashboard" ? "" : " What people enter is kept in their browser and is there again after a reload.");
                    List<string> open = Open(text);
                    if (open.Count > 0) told.Append("\n\nNext: the other entries of the menu. The one that is special about this app you design and write yourself, as a <main> of its own in this file with the same variables, its own version for phones and its own way to add, find and undo. The ordinary ones come from the same call. ").Append(Rest(open, rel)).Append(" Take entries out of the menu that nobody needs.");
                    told.Append("\n\nThen edit_file for the rest: real data in place of the examples, links between the screens, what this app does beyond that. Every control on it has to do something; take out the ones this app doesn't need. Data of your own goes into store (localStorage).").Append(" Try things out at ").Append(new Uri(full).AbsoluteUri).Append("?trial: what is entered there is not kept.");
                    told.Append("\nRead the file once before you write the logic. ").Append(Pieces);
                }
            }
            ToolOutcome o = ToolOutcome.Ok(told.ToString(), had == null ? "Built the screen " + plan.Headline : "Changed the look");
            o.Paths = written;
            if (sheet != null && ctx.Cfg.Vision) o.Images = new List<ImageData> { sheet };
            if (written.Count > 0) o.Show = Trial(full);
            return o;
        }

        static readonly Regex Marked = new Regex("const string Made = @\"([^\"]*)\";", RegexOptions.CultureInvariant);
        static readonly Regex Paged = new Regex("\\{ \"([^\"]+)\", (\\w+)\\.Open \\}", RegexOptions.CultureInvariant);

        static readonly Dictionary<string, string> Runs = new Dictionary<string, string>
        {
            { "focus", "adding an entry, taking one away with undo, the next one moving up" },
            { "list", "the search, choosing with the mouse and the arrow keys, adding, done and delete with undo" },
            { "table", "sorting by every column, the search, the filter by state, the menu of a row, adding and changing in a small window, deleting with undo, the count" },
            { "dashboard", "reading single values off the curve with the mouse, and the periods" },
            { "settings", "the switches, choices, steppers and text fields" },
            { "tool", "all controls and the rolling result: write the calculation in work, which gets the values by name and returns the results in order" }
        };

        static byte[] Face(ToolContext ctx, string wanted, int seed, out string family, out int weight)
        {
            family = wanted.Length > 0 ? WebFonts.First(wanted, out weight) : WebFonts.First(DesignGuide.ProgramFaces[seed % DesignGuide.ProgramFaces.Length], out weight);
            if (family == null || Net.Offline || WebAccess.Allow(ctx, "Download " + family + " from Google Fonts") != null) return null;
            byte[] b = WebFonts.One(family, weight, ctx.Ct);
            if (b == null && wanted.Length > 0) { family = WebFonts.First(DesignGuide.ProgramFaces[seed % DesignGuide.ProgramFaces.Length], out weight); b = WebFonts.One(family, weight, ctx.Ct); }
            return b;
        }

        static byte[] Packed(string file)
        {
            if (!File.Exists(file)) return null;
            using (System.Resources.ResourceReader r = new System.Resources.ResourceReader(file))
                foreach (System.Collections.DictionaryEntry e in r)
                {
                    Stream s = e.Value as Stream;
                    if (s == null) continue;
                    using (MemoryStream ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
                }
            return null;
        }

        static byte[] Ico(List<object> badge)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write((short)0);
                w.Write((short)1);
                w.Write((short)badge.Count);
                int at = 6 + 16 * badge.Count;
                List<byte[]> data = badge.ConvertAll(delegate(object o) { return Convert.FromBase64String(Json.Str(o, "d")); });
                for (int i = 0; i < data.Count; i++)
                {
                    int s = Json.Int(badge[i], "s");
                    w.Write((byte)(s % 256));
                    w.Write((byte)(s % 256));
                    w.Write((short)0);
                    w.Write((short)1);
                    w.Write((short)32);
                    w.Write(data[i].Length);
                    w.Write(at);
                    at += data[i].Length;
                }
                foreach (byte[] d in data) w.Write(d);
                w.Flush();
                return ms.ToArray();
            }
        }

        static string Compile(string full)
        {
            string name = Path.GetFileNameWithoutExtension(full), at = Path.GetDirectoryName(full), csc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Microsoft.NET\Framework64\v4.0.30319");
            Func<string, string> q = delegate(string s) { return s.IndexOf(' ') >= 0 ? "\"" + s + "\"" : s; };
            return "cd \"" + at + "\"; & \"" + csc + "\\csc.exe\" /nologo /target:winexe /out:" + q(name + ".exe") + (File.Exists(Path.Combine(at, name + ".ico")) ? " /win32icon:" + q(name + ".ico") : "") + (File.Exists(Path.Combine(at, name + ".resources")) ? " /resource:" + q(name + ".resources") + "," + q(name + ".g.resources") : "") +
                " /lib:\"" + csc + "\\WPF\" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll " + q(name + ".cs") + " " + q(name + ".*.cs");
        }

        const string Tools = "Ready in the look, use them so that everything moves the same way:\n" +
            "string[] Look.Ask(Window, string title, string verb, string[] labels, string[] values, Func<int, string[]> choices, Func<string[], int> wrong): a small window with fields; null when cancelled. choices gives the list for a field whose answers are known (how often, which kind, which day), so that people pick; a label never explains what to type. A value like 2026-12-25 becomes a field with a calendar and comes back in the same form (choices gives back Look.Days for one that is still empty). wrong gives the number of the field that is wrong, or -1.\n" +
            "Keep days as 2026-12-25 (Look.Today, Look.Iso(DateTime), bool Look.Dated(string, out DateTime)) and show them with Look.Day: Today, Tomorrow, 25 Dec.\n" +
            "bool Look.Sure(Window, string question, string verb) before something is lost for good. void Look.Tell(Window, string text, Action undo) shows the short message. void Look.Menu(Button at, Dictionary<string, Action> entries).\n" +
            "void Look.Roll(Panel, string text) a figure whose digits roll. void Look.Arrive(FrameworkElement row) and void Look.Leave(FrameworkElement row, Action then) for what comes and goes.\n" +
            "List<T> Look.Kept<T>(string what, Converter<string[], T> read), null if nothing is kept yet, and void Look.Keep<T>(string what, IEnumerable<T> all, Converter<T, string[]> write) for entries. void Look.Remember(FrameworkElement page, string what) for the values of all named controls.\n" +
            "void Look.Remind(Window, Func<string> due): call it in Open of the first screen when the program should remind people or tell them when it's time. due gives back what to say now, such as \"Fern and Basil need water today\", or an empty text. It brings the bell in the title bar, the question on the first closing, the place beside the clock, the start with Windows and a notification every day at the hour they choose. void Look.Notify(Window, string text) shows a notification at once, for a timer that ran out. A program that only shows what is due when it is opened doesn't remind anybody.\n" +
            "Styles: Button (Style Quiet, Bare or Danger; in the rows of a list it is quiet by itself and loud where the item has Watched true), TextBox (Tag is the hint in an empty one, Search gives it the glass), CheckBox (a switch), RadioButtons in a StackPanel in a Border with Style Pick, ComboBox, Slider, ListBox (ItemContainerStyle Ruled for lines), ProgressBar, ToolTip, TextBlock with Style Title or Small. " +
            "Colours by DynamicResource: Ground, Raised, Field, Ink, Soft, Faint, Line, Fill, FillMore, Press and OnPress for what is pressed, Flat and OnFlat for the strong colour, Good, Warn, Bad. HeadFont is the typeface of the headings. No DatePicker: Look.Ask has its own calendar.";

        public static ToolOutcome OtherLook(ToolContext ctx, PagePlan plan, int layout)
        {
            if (layout > plan.Layouts.Count) return ToolOutcome.Fail("There is no look " + layout + ". The sheet has 1 to " + plan.Layouts.Count + ".");
            string rel = FileJobTool.Rel(ctx, plan.File), now = File.Exists(plan.File) ? File.ReadAllText(plan.File).Replace("\r", "") : null;
            if (now == null) return ToolOutcome.Fail(rel + " isn\u2019t there any more. Send screen, headline and list again.");
            if (!plan.Layouts.Exists(delegate(PageLayout x) { return x.Code != null && x.Code.Replace("\r", "") == now; })) return ToolOutcome.Fail(rel + " holds your own work by now, and another look would write over it. Keep a copy under another name first, or change the look in " + Path.GetFileNameWithoutExtension(plan.File) + ".Look.cs.");
            return Program(ctx, plan, layout - 1, plan.File, null, null, plan.Layouts[layout - 1].Kind ?? plan.Screen, plan.Letters, plan.Links);
        }

        static ToolOutcome Program(ToolContext ctx, PagePlan plan, int pick, string full, ImageData sheet, string said, string kind, byte[] letters, List<object> links)
        {
            PageLayout l = plan.Layouts[pick];
            string at = Path.GetDirectoryName(full), name = Path.GetFileNameWithoutExtension(full), rel = FileJobTool.Rel(ctx, full);
            List<string> written = new List<string>();
            List<KeyValuePair<string, byte[]>> files = new List<KeyValuePair<string, byte[]>>();
            Func<string, byte[]> code = delegate(string s) { byte[] b = Encoding.UTF8.GetBytes(s.Replace("\r", "").Replace("\n", "\r\n")), o1 = new byte[b.Length + 3]; o1[0] = 0xEF; o1[1] = 0xBB; o1[2] = 0xBF; Buffer.BlockCopy(b, 0, o1, 3, b.Length); return o1; };
            files.Add(new KeyValuePair<string, byte[]>(full, code(l.Code)));
            files.Add(new KeyValuePair<string, byte[]>(Path.Combine(at, name + ".Look.cs"), code(l.Skin)));
            if (l.Badge != null && l.Badge.Count > 0) files.Add(new KeyValuePair<string, byte[]>(Path.Combine(at, name + ".ico"), Ico(l.Badge)));
            if (letters != null)
                using (MemoryStream ms = new MemoryStream())
                {
                    using (System.Resources.ResourceWriter w = new System.Resources.ResourceWriter(ms)) { w.AddResource("fonts/head.ttf", new MemoryStream(letters)); w.Generate(); files.Add(new KeyValuePair<string, byte[]>(Path.Combine(at, name + ".resources"), ms.ToArray())); }
                }
            foreach (KeyValuePair<string, byte[]> f in files)
            {
                ToolOutcome fail;
                string target = FileJobTool.Output(ctx, f.Key, null, out fail);
                if (target == null) return fail;
                File.WriteAllBytes(target, f.Value);
                written.Add(target);
                if (f.Key != full) ctx.Changes.Part(target, false);
            }
            ctx.Session.Nudged.Add("scratch");
            plan.File = full;
            plan.Letters = letters;
            plan.Links = links;
            ctx.Session.WindowPlan = plan;
            StringBuilder told = new StringBuilder(rel);
            told.Append(" is written: a Windows program (WPF, C# 5) with the screen ").Append(plan.Headline).Append(", look ").Append(pick + 1).Append(", light and dark by the Windows setting, with its own title bar, icon and typeface.");
            if (!string.IsNullOrEmpty(said)) told.Append(" A second designer chose the look: ").Append(said);
            if (plan.Layouts.Count > 1 && !string.IsNullOrEmpty(said)) told.Append("\nTo take another look of the sheet, send layout with its number and this path before you change the file.");
            if (l.Used != null && l.Used != kind) told.Append("\nFor windows there is no ready ").Append(kind).Append(", so it has the frame of a ").Append(l.Used).Append(". Build the ").Append(kind).Append(" in its place, like the one on the sheet.");
            told.Append("\nIt compiles as it is, in PowerShell:\n").Append(Compile(full));
            told.Append("\n\nWorks already: ").Append(Runs[l.Used ?? kind]).Append(Knows(l.Code)).Append(". What people enter is kept in %AppData% and is there again after a start. Try it out with the app tool as ").Append(name).Append(".exe --trial: then your entries go into a folder trial beside it and never into the user's own list; delete that folder at the end. After a change, close it, compile and open it again in one turn. Yours to build: what this program does beyond that, and real content instead of the examples.").Append(plan.Invented ? " The invented entries disappear by themselves when the first own one is added." : " An empty array is right if people start with nothing.");
            told.Append("\nHow it is made: Program shows the window, and each screen is a class of its own with Open (what it does) and Sheet (its XAML, names by x:Name, found with page.FindName). ").Append(name).Append(".Look.cs holds colours, styles, movement and the small windows: you don't have to read or change it. Read ").Append(Path.GetFileName(full)).Append(" once before you write the logic.");
            List<string> open = new List<string>();
            foreach (object e in links) if (!string.Equals(e as string, plan.Headline, StringComparison.OrdinalIgnoreCase)) open.Add(e as string);
            if (open.Count > 0) told.Append("\nNot there yet: ").Append(string.Join(", ", open.ToArray())).Append(". For each one that is needed send screen, headline, list and the same path: it gets a file of its own and its place in the menu. The menu shows only screens that exist.");
            told.Append('\n').Append(Tools).Append("\nWhen it runs, check it with window: \"").Append(plan.Name).Append("\".");
            ToolOutcome o = ToolOutcome.Ok(told.ToString(), "Built the window " + plan.Headline);
            o.Paths = new List<string> { full };
            if (sheet != null && ctx.Cfg.Vision) o.Images = new List<ImageData> { sheet };
            return o;
        }

        static ToolOutcome Paged2(ToolContext ctx, string full, string had, PageLayout l, string kind)
        {
            string file = Path.Combine(Path.GetDirectoryName(full), Path.GetFileNameWithoutExtension(full) + "." + l.Page + ".cs"), space = Regex.Match(had, @"namespace (\w+)").Groups[1].Value;
            MatchCollection all = Paged.Matches(had);
            foreach (Match m in all) if (string.Equals(m.Groups[1].Value, l.Entry, StringComparison.OrdinalIgnoreCase) || m.Groups[2].Value == l.Page) return ToolOutcome.Fail("The screen " + l.Entry + " is in the program already. Change it with edit_file.");
            if (File.Exists(file)) return ToolOutcome.Fail(FileJobTool.Rel(ctx, file) + " exists already.");
            Match last = all[all.Count - 1];
            string text = had.Insert(last.Index + last.Length, ",\r\n                { \"" + l.Entry.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\", " + l.Page + ".Open }"), part = Regex.Replace(l.Part, @"namespace \w+", "namespace " + space, RegexOptions.None);
            ToolOutcome fail;
            string target = FileJobTool.Output(ctx, full, null, out fail);
            if (target == null) return fail;
            string second = FileJobTool.Output(ctx, file, null, out fail);
            if (second == null) return fail;
            File.WriteAllText(second, part.Replace("\r", "").Replace("\n", "\r\n"), new UTF8Encoding(true));
            File.WriteAllText(target, text, new UTF8Encoding(true));
            ToolOutcome o = ToolOutcome.Ok("The screen " + l.Entry + " is in the program now, in " + FileJobTool.Rel(ctx, file) + ", with its place in the menu and in the same look. Works already: " + Runs[l.Used ?? kind] + Knows(l.Part) + ", and what people enter is kept." +
                (l.Used != null && l.Used != kind ? " For windows there is no ready " + kind + ", so it has the frame of a " + l.Used + ": build the " + kind + " in its place." : "") + " Read it once before you write its logic. The line that compiles the program stays the same.", "Added the screen " + l.Entry);
            o.Paths = new List<string> { full, file };
            return o;
        }

        static readonly string[][] Guess =
        {
            new[] { "settings", @"setting|prefer|asetuk|einstell|r\u00e9glage" }, new[] { "control", @"\bconsole|\bserver\b|terminal|konsoli" }, new[] { "signin", @"log ?in|sign ?in" }, new[] { "dashboard", @"overview|dashboard|report|statistic|insight|analytic|raport|yhteenveto" },
            new[] { "people", @"customer|client|member|user|team|staff|people|contact|patient|student|asiak|j\u00e4sen|kunde|mitglied" }, new[] { "list", @"ticket|inbox|message|mail|request|repair|support|note|viesti|nachricht" },
            new[] { "calendar", @"calendar|schedule|booking|rota|shift|kalenteri|varau|termin" }, new[] { "board", @"board|pipeline|task|to-?do|kanban|project" }, new[] { "plan", @"billing|subscription|\bplan\b" }, new[] { "chat", @"\bchat" }
        };

        static string Rest(List<string> open, string rel)
        {
            List<string> l = new List<string>();
            foreach (string e in open)
            {
                string kind = "table";
                foreach (string[] g in Guess) if (Regex.IsMatch(e, g[1], RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) { kind = g[0]; break; }
                l.Add("{\"screen\": \"" + kind + "\", \"headline\": \"" + e.Replace("\"", "") + "\", \"list\": \"...\"" + (kind == "table" || kind == "people" ? ", \"columns\": \"...\"" : "") + (kind == "settings" || kind == "dashboard" || kind == "signin" ? "" : ", \"button\": \"...\"") + ", \"path\": \"" + rel.Replace('\\', '/') + "\"}");
            }
            return "Send one design call for each, all in one turn, with real content in list. They go into the same file in the same look:\n" + string.Join("\n", l.ToArray()) + "\n";
        }

        internal static string Trial(string file)
        {
            string at = new Uri(file).AbsoluteUri;
            try { return Regex.IsMatch(file, @"\.html?$", RegexOptions.IgnoreCase) && File.Exists(file) && File.ReadAllText(file).Contains("const TRIAL =") ? at + "?trial" : at; }
            catch (IOException) { return at; }
            catch (UnauthorizedAccessException) { return at; }
        }

        static List<string> Open(string html)
        {
            List<string> l = new List<string>();
            foreach (Match m in Entry.Matches(html)) if (!html.Contains("<main id=\"" + m.Groups[1].Value + "\"")) l.Add(Text(m.Groups[2].Value));
            return l;
        }

        static string Knows(string code)
        {
            bool clock = code.Contains("const DUE = ") || code.Contains("public bool Late "), home = code.Contains("const HOME = ") || code.Contains("public Visibility Home ");
            return (clock ? ", the clock (what is open and past its time becomes late by itself, says by how much and stands first, also while it stays open)" : "") +
                   (home ? ", handing out and taking back (one click makes a thing free again and empties what belonged to the loan; a free one is handed out in a small window that asks only for what is missing)" : "");
        }

        static ToolOutcome Added(ToolContext ctx, string full, string had, PageLayout l, string kind, string headline)
        {
            string css = Regex.Match(had, "<style id=\"first\">\n?(.*?)</style>", RegexOptions.Singleline).Groups[1].Value, text = had;
            int last = text.LastIndexOf("</main>", StringComparison.Ordinal);
            if (last < 0) return ToolOutcome.Fail("there is no <main> left in " + FileJobTool.Rel(ctx, full) + " to put the screen beside");
            text = text.Insert(last + 7, "\n" + l.Html.TrimEnd('\n'));
            if (!css.Contains(l.Css)) text = First.Replace(text, delegate(Match m) { return "<style id=\"first\">\n" + css + l.Css + "</style>"; }, 1);
            if (l.Nav.Length > 0 && text.IndexOf("<ul class=\"nav\">", StringComparison.Ordinal) < 0) text = text.Insert(text.IndexOf("<main", StringComparison.Ordinal), l.Nav.TrimStart()+ "  ").Replace("<div class=\"app plain\">", "<div class=\"app\">");
            Match nav = Regex.Match(text, "<ul class=\"nav\">.*?\n?[ ]*</ul>", RegexOptions.Singleline);
            if (nav.Success && l.Entry.Length > 0) text = text.Insert(nav.Index + nav.Value.LastIndexOf("</ul>", StringComparison.Ordinal), "  " + l.Entry + "\n    ");
            if (l.Js.Length > 0) text = Code.IsMatch(text) ? Code.Replace(text, delegate(Match m) { return "<script id=\"parts\">\n" + m.Groups[1].Value + l.Js + "</script>"; }, 1) : text.Insert(text.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase), "<script>\n" + l.Js + "</script>\n");
            ToolOutcome fail;
            string target = FileJobTool.Output(ctx, full, null, out fail);
            if (target == null) return fail;
            File.WriteAllText(target, text, new UTF8Encoding(false));
            List<string> open = Open(text);
            ToolOutcome o = ToolOutcome.Ok("The screen " + headline + " is in " + FileJobTool.Rel(ctx, full) + " now, as <main id=\"" + l.Id + "\">, in the same look. Works already: " + Works[kind] + Knows(l.Js) + ". Its code stands in a block of its own in the script, where main is that screen." + (open.Count > 0 ? " Menu entries still without a screen: " + string.Join(", ", open.ToArray()) + "." : " Every entry of the menu has its screen now. Read the file once, then build what is left with edit_file."), "Added the screen " + headline);
            o.Paths = new List<string> { full };
            o.Show = Trial(full) + "#" + l.Id;
            return o;
        }
    }
}
