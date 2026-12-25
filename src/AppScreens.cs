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
            "list inbox mail feed reader notes articles", "dashboard overview figures stats statistics analytics metrics report", "table records grid admin crud", "board kanban pipeline stages", "calendar week schedule booking planner",
            "settings preferences options", "focus countdown timer player calculator counter converter single", "steps form wizard onboarding checkout questions quiz", "chat conversation messages assistant", "editor canvas drawing"
        };

        static readonly Dictionary<string, string> Works = new Dictionary<string, string>
        {
            { "list", "choosing an entry with the mouse and the arrow keys, the search, and on a phone the way in and back" },
            { "dashboard", "reading single values off the curve with the mouse, if points were given with names" },
            { "table", "sorting by every column, the search, the filter by state, and on a phone each row as a block of its own" },
            { "board", "moving cards with the mouse and with Ctrl and the arrow keys" },
            { "calendar", "the layout for any number of days and hours: --at is the hour an entry begins, counted from the first one shown, --long how many hours it lasts" },
            { "settings", "the switches, the choices and the short message that something is saved" },
            { "focus", "taking an entry away" },
            { "steps", "going on and back, waiting for an answer, the summary at the end" },
            { "chat", "writing with Enter and Shift+Enter, new messages at the end" },
            { "editor", "choosing a tool, the sliders" }
        };

        const string Pieces = "Ready in the styles: .button (with .quiet or .bare), .input (also around a select or textarea), .field (label, field, <small class=\"wrong\"> for an error; two side by side in .pair), .pick for two to five choices, .switch, .mark with style=\"--tone: var(--good)\" (or --warn, --bad), .toast, .empty for a screen without content, .huge, .num, .soft, " +
            "<dialog><h2>New invoice</h2><form method=\"dialog\"><label class=\"field\">Customer <span class=\"input\"><input></span></label><div class=\"ends\"><button class=\"button quiet\" value=\"cancel\">Cancel</button><button class=\"button\">Save</button></div></form></dialog> and <div class=\"menu\" popover id=\"more\"><button>Rename</button></div>. " +
            "Colours are variables: --ground, --panel, --raised, --ink, --soft, --line, --fill, --tint, --accent, --on-accent, --good, --warn, --bad.";

        static string Screen(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0) return null;
            foreach (string l in Screens) if (l.Split(' ')[0] == s) return s;
            foreach (string l in Screens) foreach (string w in l.Split(' ')) if (Regex.IsMatch(s, @"\b" + w + @"s?\b")) return l.Split(' ')[0];
            return "";
        }

        static string Names() { return string.Join(", ", Array.ConvertAll(Screens, delegate(string l) { return l.Split(' ')[0]; })); }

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

        static readonly Regex Entry = new Regex(@"<li><a href=""#([^""]+)""[^>]*>.*?<span>(.*?)</span></a></li>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

        public static bool App(string html) { return html.Contains("<style id=\"base\">") && html.Contains("<style id=\"first\">") && Regex.IsMatch(html, "<div class=\"(?:app|app plain|editor)\">|<main class=\"stage\">|<form class=\"steps\""); }

        static string Text(string html) { return Regex.Replace(html, "<[^>]+>", "").Replace("&lt;", "<").Replace("&quot;", "\"").Replace("&amp;", "&").Trim(); }

        static ToolOutcome Interface(ToolContext ctx, object want, string screen, string path)
        {
            string kind = Screen(screen);
            if (string.IsNullOrEmpty(kind)) return ToolOutcome.Fail("screen is one of: " + Names() + ".");
            string headline = S(want, "headline").TrimEnd('.'), name = S(want, "name");
            PagePlan plan = ctx.Session.Plan != null && ctx.Session.Plan.Screen != null ? ctx.Session.Plan : null;
            if (headline.Length == 0) return ToolOutcome.Fail("opening needs headline: what stands at the top of this screen, like \"Invoices\". For the screens " + Names() + " it is the name of the screen.");
            List<object> groups = SheetList.Read(Lines(want, "list"));
            if (groups == null) return ToolOutcome.Fail("opening with screen needs list: what stands on it, one entry per line as name | value or time | note | state, with # headings where it has groups. Content as it will really look, so that the layout fits it. The whole call looks like this, with your own words: " + DesignGuide.Sample((path ?? "").EndsWith(".cs", StringComparison.OrdinalIgnoreCase)));
            BrowserPane pane = ctx.Browser as BrowserPane;
            if (pane == null || !pane.Available) return ToolOutcome.Fail("The built-in browser is not available on this PC, so the screen can't be worked out here. Build it by hand with the guide.");
            string err, full = string.IsNullOrEmpty(path) ? plan != null && plan.File != null ? plan.File : AgentPaths.Resolve("index.html", ctx.Workspace, out err) : AgentPaths.Resolve(path, ctx.Workspace, out err), ext, had = null;
            if (full == null) return ToolOutcome.Fail("path must be the .html file to write");
            ext = Path.GetExtension(full).ToLowerInvariant();
            bool page = ext == ".html" || ext == ".htm", program = ext == ".cs";
            if (program && File.Exists(full)) return ToolOutcome.Fail(FileJobTool.Rel(ctx, full) + " exists already. Give the new program a file of its own, or change that one with edit_file.");
            if (!program && ctx.Session.Faces.Count == 0) return ToolOutcome.Fail("Choose the typefaces first: send opening again together with fonts, like \"Archivo 700, Hanken Grotesk 400 600\". The first one is for headings and big figures, the second for everything else; one family can do both.");
            bool alone = kind == "focus" || kind == "steps" || kind == "editor";
            if (File.Exists(full)) { string deny = ctx.CheckRead(full); if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; } had = File.ReadAllText(full); }
            bool add = had != null && page && App(had);
            if (add && (alone || !Regex.IsMatch(had, "<div class=\"app( plain)?\">"))) return ToolOutcome.Fail((alone ? "A " + kind + " screen fills a window of its own" : FileJobTool.Rel(ctx, full) + " holds a screen that fills the window by itself") + ", so give the new one a path of its own. It keeps the look.");
            List<object> colours = new List<object>(), links = Links(want);
            foreach (Match m in Regex.Matches(S(want, "colours") + " " + S(want, "colors"), @"#[0-9a-fA-F]{6}\b")) if (colours.Count < 3) colours.Add(m.Value);
            if (add)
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
            PagePlan made = new PagePlan { Name = name, Headline = headline, Lang = S(want, "lang"), Screen = kind };
            Dictionary<string, object> spec = Json.O("screen", kind, "headline", headline, "name", name, "line", S(want, "line"), "button", S(want, "button"), "links", links, "alt", "", "groups", groups, "points", Points(want), "columns", Columns(want), "seed", Seed(name), "add", add, "bare", add && had.IndexOf("<ul class=\"nav\">", StringComparison.Ordinal) < 0);
            if (colours.Count == 3) spec["colours"] = colours;
            else if (plan != null && plan.Colours != null) spec["colours"] = colours = plan.Colours;
            made.Colours = colours.Count == 3 ? colours : null;
            if (plan != null && plan.Look != null && S(want, "colours").Length + S(want, "colors").Length == 0) spec["skin"] = plan.Look;
            if (program) spec["program"] = true;
            string temp = Path.Combine(Path.GetTempPath(), "mingent-design-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            try
            {
                Directory.CreateDirectory(temp);
                ImageData sheet = null;
                int pick = 0;
                string said = null, bad = Drawn(ctx, pane, made, spec, temp, add, out sheet, out pick, out said);
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                if (bad != null) return ToolOutcome.Fail(bad);
                if (add)
                {
                    PageLayout l = made.Layouts[0];
                    if (had.Contains("<main id=\"" + l.Id + "\"")) return ToolOutcome.Fail("The screen " + headline + " is in " + FileJobTool.Rel(ctx, full) + " already. Change it with edit_file" + (plan != null ? ", or give the whole app another look with {\"opening\": {\"layout\": N}}" : "") + ".");
                    return Added(ctx, full, had, l, kind, headline);
                }
                bool other = made.Layouts[pick].Kind != kind;
                if (other) made.Screen = made.Layouts[pick].Kind;
                if (program) return Program(ctx, made, pick, full, sheet, said, made.Screen);
                ctx.Session.Plan = made;
                return Built(ctx, made, pick, full, had, sheet, said);
            }
            catch (IOException e) { return ToolOutcome.Fail(e.Message); }
        }

        static List<object> Columns(object want)
        {
            List<object> l = new List<object>();
            foreach (string s in S(want, "columns").Split(new[] { ',', ';', '\n', '|' }, StringSplitOptions.RemoveEmptyEntries)) if (s.Trim().Length > 0 && l.Count < 5) l.Add(s.Trim());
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
                SavedFace head = ctx.Session.Faces[0], text = ctx.Session.Faces.Count > 1 ? ctx.Session.Faces[1] : head;
                plan.Fonts = head.Sheet;
                Dictionary<string, object> hf = Json.O("family", head.Name, "weight", head.Heavy);
                if (head.Stretch.Length > 0) hf["stretch"] = head.Stretch;
                spec["head"] = hf;
                spec["text"] = Json.O("family", text.Name, "weight", text.Plain);
            }
            string links = program ? "" : Styles(ctx), host = Path.Combine(temp, "host.html");
            File.WriteAllText(host, "<!doctype html><meta charset=\"utf-8\">" + links + "<body>");
            if (ctx.Ui != null) ctx.Ui.Phase("Working out the screen " + plan.Headline);
            object found;
            Bitmap shot;
            string err = pane.Work(host, 1200, 800, "(async()=>{" + ComposeScript.Code + "\n" + (program ? ComposeScript.Programs + "\n" : "") + ComposeScript.Screens + "\nreturn await interfaces(" + Json.Write(spec) + ");})()", false, ctx.Ct, out found, out shot);
            if (err != null) return err;
            foreach (object o in Json.List(found, "list") ?? new List<object>())
                plan.Layouts.Add(new PageLayout { Name = Json.Str(o, "name") ?? "", Vars = Json.Str(o, "vars") ?? "", Css = Json.Str(o, "css") ?? "", Html = Json.Str(o, "html") ?? "", Js = Json.Str(o, "js") ?? "", Id = Json.Str(o, "id") ?? "", Entry = Json.Str(o, "entry") ?? "", Nav = Json.Str(o, "nav") ?? "", Kind = Json.Str(o, "kind") ?? plan.Screen, Code = Json.Str(o, "code"), Used = Json.Str(o, "used") });
            if (plan.Layouts.Count == 0) return "the screen could not be worked out";
            object tones = Json.Get(found, "about", "colours");
            plan.Accent = Json.Str(tones, "accent") ?? "#333";
            plan.OnAccent = Json.Str(tones, "onAccent") ?? "#fff";
            if (add) return null;
            for (int i = 0; i < plan.Layouts.Count; i++)
            {
                PageLayout l = plan.Layouts[i];
                File.WriteAllText(Path.Combine(temp, (i + 1) + ".html"), "<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" + links + "<style>" + l.Vars + "\n" + ComposeScript.App + l.Css +
                    "*, ::before, ::after { animation: none !important; transition: none !important; } ::-webkit-scrollbar { display: none; }</style><body>" + l.Html + "<script>" + l.Js + "</script>");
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
            string ext = Path.GetExtension(full).ToLowerInvariant(), rel = FileJobTool.Rel(ctx, full), err, folder = Path.GetDirectoryName(ext == ".html" || ext == ".htm" ? full : AgentPaths.Resolve("index.html", ctx.Workspace, out err)), fonts = "<link rel=\"stylesheet\" href=\"" + Esc(From(folder, plan.Fonts)) + "\">\n";
            StringBuilder told = new StringBuilder();
            List<string> written = new List<string>();
            plan.Look = l.Name;
            if (ext != ".html" && ext != ".htm" || had != null && !App(had))
                told.Append(had == null || ext != ".html" && ext != ".htm" ? "This is not an HTML page, so here is the code to build it from in the project's own way." : rel + " is a page of its own, so nothing was changed in it. Here is the code.").Append('\n').Append(fonts).Append("<style>\n").Append(l.Vars).Append('\n').Append(ComposeScript.App).Append(l.Css).Append("</style>\n").Append(l.Html).Append("<script>\n").Append(l.Js).Append("</script>");
            else
            {
                string text;
                if (had != null) text = Base.Replace(had, delegate(Match m) { return "<style id=\"base\">\n" + Based(m.Groups[1].Value, l.Vars) + "</style>"; }, 1);
                else
                {
                    string lang = Regex.IsMatch(plan.Lang ?? "", @"^[a-zA-Z]{2,3}(-[a-zA-Z]{2,4})?$") ? plan.Lang : "en";
                    text = "<!doctype html>\n<html lang=\"" + lang + "\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1, viewport-fit=cover\">\n<title>" + Esc(plan.Name) + "</title>\n<link rel=\"icon\" href=\"" + Icon(plan) + "\">\n" + fonts +
                        "<style id=\"base\">\n" + l.Vars + "\n" + ComposeScript.App + "</style>\n<style id=\"first\">\n" + l.Css + "</style>\n</head>\n<body>\n" + l.Html + "<script id=\"parts\">\n" + l.Js + "</script>\n</body>\n</html>\n";
                }
                ToolOutcome fail;
                string target = FileJobTool.Output(ctx, full, null, out fail);
                if (target == null) return fail;
                File.WriteAllText(target, text, new UTF8Encoding(false));
                plan.File = full;
                written.Add(full);
                told.Append(rel).Append(had == null ? " is written: the " + plan.Screen + " screen " + plan.Headline + " with its typefaces, colours, icons and the version for phones, look " : " has another look now: ").Append(pick + 1).Append(had == null ? "." : ". Everything else in it stays as it was.");
                if (!string.IsNullOrEmpty(said)) told.Append(" A second designer chose it: ").Append(said);
                if (sheet != null && ctx.Cfg.Vision && plan.Layouts.Count > 1) told.Append("\nThe sheet shows every look on a computer and on a phone. If you would rather have another one, send {\"opening\": {\"layout\": N}}; only colours, corners and distances change, your code stays.");
                if (had == null)
                {
                    told.Append("\n\nWorks already: ").Append(Works[plan.Screen]).Append(plan.Screen == "focus" || plan.Screen == "steps" || plan.Screen == "editor" ? "." : ", and the menu: an entry opens the <main> whose id stands in its link.").Append(" The rest is yours to build with edit_file: what the buttons do, keeping and loading the data, the empty screen. Every control on it has to do something; take out the ones this app doesn't need.");
                    List<string> open = Open(text);
                    if (open.Count > 0) told.Append("\nMenu entries without a screen: ").Append(string.Join(", ", open.ToArray())).Append(". For each one that is needed send opening again with screen, headline (the entry's name), list and the same path: it goes into the file in the same look. Take the others out.");
                    told.Append("\nRead the file once before you write the logic. ").Append(Pieces);
                }
            }
            ToolOutcome o = ToolOutcome.Ok(told.ToString(), had == null ? "Built the screen " + plan.Headline : "Changed the look");
            o.Paths = written;
            if (sheet != null && ctx.Cfg.Vision) o.Images = new List<ImageData> { sheet };
            return o;
        }

        static ToolOutcome Program(ToolContext ctx, PagePlan plan, int pick, string full, ImageData sheet, string said, string kind)
        {
            PageLayout l = plan.Layouts[pick];
            ToolOutcome fail;
            string target = FileJobTool.Output(ctx, full, null, out fail), rel = FileJobTool.Rel(ctx, full), exe = Path.GetFileNameWithoutExtension(full) + ".exe";
            if (target == null) return fail;
            File.WriteAllText(target, l.Code.Replace("\r", "").Replace("\n", "\r\n"), new UTF8Encoding(true));
            ctx.Session.Nudged.Add("scratch");
            StringBuilder told = new StringBuilder(rel);
            told.Append(" is written: a complete Windows program (WPF, C# 5) with the window ").Append(plan.Headline).Append(", look ").Append(pick + 1).Append(", light and dark by the Windows setting, title bar included.");
            if (!string.IsNullOrEmpty(said)) told.Append(" A second designer chose it: ").Append(said);
            if (l.Used != null && l.Used != kind) told.Append("\nFor windows there is no ready ").Append(kind).Append(", so it has the frame of a ").Append(l.Used).Append(". Build the ").Append(kind).Append(" in its place, like the one on the sheet.");
            string csc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Microsoft.NET\Framework64\v4.0.30319");
            told.Append("\nIt compiles as it is, in PowerShell:\n& \"").Append(csc).Append("\\csc.exe\" /nologo /target:winexe /out:").Append(exe.IndexOf(' ') >= 0 ? "\"" + exe + "\"" : exe).Append(" /lib:\"").Append(csc).Append("\\WPF\" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll ").Append(rel.IndexOf(' ') >= 0 ? "\"" + rel + "\"" : rel);
            told.Append("\n\nHow it is made: Program.Main holds the entries and what the controls do, View.Window is the XAML of the window (names by x:Name, found with window.FindName), and the class Look at the end holds colours, styles and Look.Ask, a small window with fields for adding and changing things. You don't have to read or change Look. Read the rest once before you write the logic.");
            told.Append("\nWorks already: the list, ").Append(l.Used == "focus" ? "taking entries away, " : l.Used == "settings" ? "the switches and choices, " : l.Used == "dashboard" ? "" : "the search, ").Append(l.Used == "settings" || l.Used == "dashboard" ? "" : "adding an entry with Look.Ask, ").Append("the size of the window. Yours to build: real values instead of the examples, keeping them (a file in %AppData%), the empty window, the other entries of the menu, an icon of its own (/win32icon). Every control has to do something; take out what this program doesn't need.");
            told.Append("\nReady styles: Button (Style Quiet or Bare), TextBox (Tag is the hint in an empty one), CheckBox (a switch), RadioButtons in a StackPanel in a Border with Style Pick, ComboBox, ListBox, ContextMenu, ToolTip, ProgressBar, TextBlock with Style Title, Huge or Small. Brushes by DynamicResource: Ground, Panel, Raised, Ink, Soft, Line, Fill, Tint, Accent, OnAccent, Good, Warn, Bad. DatePicker has no style of its own here: a TextBox that understands a typed date is quicker and looks better.\nWhen it runs, check it with window: \"").Append(plan.Name).Append("\".");
            ToolOutcome o = ToolOutcome.Ok(told.ToString(), "Built the window " + plan.Headline);
            o.Paths = new List<string> { full };
            if (sheet != null && ctx.Cfg.Vision) o.Images = new List<ImageData> { sheet };
            return o;
        }

        static List<string> Open(string html)
        {
            List<string> l = new List<string>();
            foreach (Match m in Entry.Matches(html)) if (!html.Contains("<main id=\"" + m.Groups[1].Value + "\"")) l.Add(Text(m.Groups[2].Value));
            return l;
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
            ToolOutcome o = ToolOutcome.Ok("The screen " + headline + " is in " + FileJobTool.Rel(ctx, full) + " now, as <main id=\"" + l.Id + "\">, in the same look. Works already: " + Works[kind] + ". Its code stands in a block of its own in the script, where main is that screen." + (open.Count > 0 ? " Menu entries still without a screen: " + string.Join(", ", open.ToArray()) + "." : ""), "Added the screen " + headline);
            o.Paths = new List<string> { full };
            return o;
        }
    }
}
