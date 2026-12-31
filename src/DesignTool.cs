using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    class DesignTool : BrowserTool
    {
        public override string Name { get { return "design"; } }
        public override string Description { get { return "Design what people look at, and check it: web pages, app screens, Windows programs, posters, flyers, posts, slides, documents, PDFs, videos, edited pictures. You are the designer; this tool takes work off you and shows you the result. Before you design or restyle something send only brief and kind: it answers with the guide, which also says what goes into each option below. Small fixes in something that exists need no brief. When it is built send path or window: it opens it, measures it, reads the words and shows it to you with what is wrong, what looks or sounds generated, and what a second designer and a copy editor say. save_as turns an HTML sheet, slides or document, also one that is there already, into .pdf, .png, or a .docx or .pptx that can be edited and looks the same."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> view = P("string", "Web pages: both sizes (default), phone or desktop"), kind = P("string", "app: people work in it (a panel, a tool, an editor), also in a browser. page: people visit it. sheet: poster, flyer, post, menu, cover, every picture with words on it. picture: a photo without words"), look = P("string"), screen = P("string");
                look["enum"] = Json.A("loud", "plain", "quiet");
                view["enum"] = Json.A("both", "phone", "desktop");
                kind["enum"] = Json.A("page", "app", "sheet", "slides", "document", "video", "picture");
                screen["enum"] = Json.A("table", "people", "list", "record", "form", "settings", "signin", "plan", "dashboard", "board", "calendar", "steps", "chat", "focus", "tool", "editor", "control");
                return Obj("brief", P("string", "First, with kind: what it is, who sees it, what they should do, wishes about its look. Answers with the guide and a proposal"), false,
                           "kind", kind, false,
                           "pictures", P("string", "Two or three plain words, like \"bread dough\", or the name of a place or thing with its capital: finds pictures of it, shown numbered"), false,
                           "free", P("boolean", "With pictures, when the user asks for free-to-use ones"), false,
                           "take", P("string", "Numbers of the pictures to save, like \"2, 5\""), false,
                           "icons", P("string", "Names in plain English, like \"server, wheelchair\": answers with SVG icons in one style; with path they go into that page"), false,
                           "fonts", P("string", "Google Fonts to save, headline first, like \"Family 700, Other Family 400 600\""), false,
                           "parts", P("string", "Names of tested blocks the guide lists, like \"prices, contact\". With path their styles go into the page"), false,
                           "headline", P("string", "Writes a start into path: a page's first screen, a sheet, a title slide or, with screen, a whole screen of an app or program. The guide says what the options from here to lang take"), false,
                           "screen", screen, false,
                           "look", look, false,
                           "name", P("string"), false,
                           "line", P("string"), false,
                           "button", P("string"), false,
                           "links", P("string"), false,
                           "list", P("string", "What stands on it, one entry per line"), false,
                           "columns", P("string"), false,
                           "facts", P("string"), false,
                           "second", P("string"), false,
                           "watch", P("string"), false,
                           "points", P("string"), false,
                           "done", P("string"), false,
                           "invented", P("boolean"), false,
                           "sign", P("string"), false,
                           "picture", P("string"), false,
                           "alt", P("string"), false,
                           "colours", P("string"), false,
                           "format", P("string"), false,
                           "pages", P("integer"), false,
                           "lang", P("string"), false,
                           "layout", P("integer", "Afterwards, on its own: the number of another layout from the last sheet"), false,
                           "path", P("string", "What to check: an .html file, an address like http://localhost:3000, a .pdf, .docx, .pptx, picture or video. With headline the .html or .cs file to write"), false,
                           "window", P("string", "A program's window to check: part of its title"), false,
                           "view", view, false,
                           "close_up", P("string", "A CSS selector, or a text on the page, to see up close as well"), false,
                           "wanted", P("string", "Only if the user asked for something the check objects to: their own words, copied exactly"), false,
                           "folder", P("string", "With take or fonts: where to save"), false,
                           "save_as", P("string", "With path to an HTML sheet, slides or document: the .pdf, .png, .docx or .pptx to make, with real text, tables, charts and form fields"), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            string p = S(a, "path"), w = S(a, "window"), s = S(a, "save_as"), q = S(a, "pictures"), t = S(a, "fonts");
            if (!string.IsNullOrEmpty(q)) return "Look for pictures of " + q;
            if (Making(a)) { string s2 = S(a, "screen"), h = S(a, "headline"); return (S(a, "kind") == "document" ? "Set the document" : string.IsNullOrEmpty(s2) ? "Design the first screen" : "Design the screen" + (string.IsNullOrEmpty(h) ? "" : " " + h)) + (string.IsNullOrEmpty(p) ? "" : " of " + ReadFileTool.Short(p)); }
            if (!string.IsNullOrEmpty(S(a, "take"))) return "Save the chosen pictures";
            if (!string.IsNullOrEmpty(S(a, "icons"))) return "Get icons: " + ReadFileTool.Short(S(a, "icons"));
            if (!string.IsNullOrEmpty(t)) return "Get the typefaces " + t;
            if (!string.IsNullOrEmpty(p) && !string.IsNullOrEmpty(S(a, "parts"))) return "Add ready blocks to " + ReadFileTool.Short(p);
            if (!string.IsNullOrEmpty(p)) return !string.IsNullOrEmpty(s) ? "Make " + ReadFileTool.Short(s) : "Check the design of " + ReadFileTool.Short(p);
            if (!string.IsNullOrEmpty(w)) return "Check the design of " + w;
            return !string.IsNullOrEmpty(S(a, "parts")) && string.IsNullOrEmpty(S(a, "brief")) ? "Get ready design blocks" : "Plan the design";
        }

        public override bool Untrusted { get { return false; } }

        static bool Begins(Dictionary<string, object> a, string k)
        {
            foreach (KeyValuePair<string, object> e in a) if (e.Value != null && e.Key.StartsWith(k, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(Convert.ToString(e.Value, CultureInfo.InvariantCulture))) return true;
            return false;
        }

        static bool Making(Dictionary<string, object> a) { return a.ContainsKey("opening") || Begins(a, "headline") || Begins(a, "screen") || Begins(a, "layout"); }

        static Dictionary<string, object> Whole(Dictionary<string, object> a)
        {
            Dictionary<string, object> o = null;
            foreach (string k in new[] { "opening", "app", "screen" })
            {
                object v;
                if (!a.TryGetValue(k, out v)) continue;
                if (v is string && ((string)v).TrimStart().StartsWith("{", StringComparison.Ordinal)) v = Json.TryParse((string)v);
                if (o == null) o = v as Dictionary<string, object>;
            }
            Dictionary<string, object> all = o == null ? new Dictionary<string, object>() : new Dictionary<string, object>(o);
            foreach (KeyValuePair<string, object> e in a) if (e.Value != null && !(e.Value is Dictionary<string, object>) && !all.ContainsKey(e.Key) && e.Key != "opening" && e.Key != "app") all[e.Key] = e.Value;
            foreach (string k in new[] { "headline", "name", "line", "button", "links", "list", "columns", "points", "done", "watch" }) if (all.ContainsKey(k)) all[k] = Curl(all[k]);
            return all;
        }

        static object Curl(object o)
        {
            string s = o as string;
            if (s != null)
            {
                if (s.IndexOf('\'') < 0 && s.IndexOf('"') < 0 || s.TrimStart().StartsWith("[", StringComparison.Ordinal) || s.TrimStart().StartsWith("{", StringComparison.Ordinal)) return s;
                s = Regex.Replace(s, @"(?<=\p{L})'(?=\p{L}|\s|$)", "\u2019");
                s = Regex.Replace(s, @"(^|[\s(\u2014\u2013])""(?=\S)", "$1\u201C", RegexOptions.Multiline);
                return Regex.Replace(s, @"(?<=[\p{L}\p{P}\d])""", "\u201D");
            }
            List<object> l = o as List<object>;
            if (l != null) return l.ConvertAll<object>(Curl);
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d == null) return o;
            Dictionary<string, object> made = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> e in d) made[e.Key] = e.Key == "src" || e.Key == "file" || e.Key == "picture" ? e.Value : Curl(e.Value);
            return made;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string pictures = (S(a, "pictures") ?? "").Trim(), take = (S(a, "take") ?? "").Trim(), parts = (S(a, "parts") ?? "").Trim(), path = (S(a, "path") ?? "").Trim(), window = (S(a, "window") ?? "").Trim(), brief = (S(a, "brief") ?? "").Trim();
            string wanted = (S(a, "wanted") ?? "").Trim();
            if (wanted.Length > 0 && !DesignGuide.Asked(ctx, wanted)) return ToolOutcome.Fail("wanted has to be the user's own words, copied from one of their messages in this chat, and \"" + wanted + "\" isn't in any of them. Without them leave wanted out.");
            if (a.ContainsKey("free")) ctx.Session.FreeOnly = OfficeArgs.Bool(a, "free") && FreeAsked(ctx);
            if (pictures.Length > 0 && (take.Length == 0 || !ctx.Session.Looked.Contains(pictures)))
            {
                ToolOutcome seen = Pictures(ctx, pictures, OfficeArgs.Bool(a, "free"));
                if (take.Length > 0 && !seen.Error) seen.AddNote("Nothing is saved yet: this search is new, so take could not mean its pictures. Choose from the sheet and send take with their numbers.");
                return seen;
            }
            if (take.Length > 0) return Take(ctx, take, S(a, "folder"));
            string fonts = (S(a, "fonts") ?? "").Trim(), tired = fonts.Length > 0 ? WebFonts.Tired(ctx, fonts) : null;
            if (tired != null) return ToolOutcome.Fail(tired);
            bool program0 = window.Length > 0 && Regex.IsMatch(path, @"\.cs$", RegexOptions.IgnoreCase) && !There(ctx, path);
            if ((Making(a) || program0) && (brief.Length == 0 || DesignGuide.Known(ctx) || S(a, "kind") == "document" && DesignGuide.Said(ctx, PaperGuide.Title)))
            {
                Dictionary<string, object> o = Whole(a);
                string size = S(a, "format") ?? "", what = S(a, "kind") ?? "";
                if ((what == "document" || what.Length == 0 && ctx.Session.SheetWanted == "document") && !o.ContainsKey("screen") && !o.ContainsKey("layout") && !Regex.IsMatch(size, @"slide|poster|banner|post|a3|a2", RegexOptions.IgnoreCase)) return PaperStart.Begin(ctx, o, path, fonts);
                bool app = what == "app" || what.Length == 0 && ctx.Session.SheetWanted == "app" && !o.ContainsKey("format") && !o.ContainsKey("picture") && !o.ContainsKey("look");
                if (app && !o.ContainsKey("screen") && !o.ContainsKey("layout"))
                {
                    if (o.ContainsKey("columns")) o["screen"] = "table";
                    else if (o.ContainsKey("points")) o["screen"] = "dashboard";
                    else return ToolOutcome.Fail("Say which kind of screen it is: send the same call with screen (table, people, list, record, form, settings, signin, plan, dashboard, board, calendar, steps, chat, focus, tool, editor or control). If this is a page that people visit, send look instead.");
                }
                if (!app && !o.ContainsKey("format")) o["format"] = size.Length > 0 ? size : what == "slides" ? "slides" : what == "sheet" ? "A3" : ctx.Session.SheetWanted == "app" || ctx.Session.SheetWanted == "document" ? "" : ctx.Session.SheetWanted ?? "";
                bool program = path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
                if (program && fonts.Length > 0) o["face"] = fonts;
                ToolOutcome got = fonts.Length > 0 && !program ? WebFonts.Save(ctx, fonts, Regex.IsMatch(path, @"[\\/][^\\/]+\.html?$", RegexOptions.IgnoreCase) ? Path.Combine(Path.GetDirectoryName(path), "fonts") : null) : null;
                if (got != null && got.Error) return got;
                got = PageComposer.Run(ctx, o, path, parts);
                BrowserPane front = ctx.Browser as BrowserPane;
                if (got.Show != null && front != null) front.Present(got.Show, false);
                string sort = o.ContainsKey("screen") ? "app" : S(o, "format") == "slides" ? "slides" : string.IsNullOrEmpty(S(o, "format")) ? "page" : "sheet", fill = DesignGuide.Filling(sort, S(o, "screen"));
                if (fill.Length > 0 && !DesignGuide.Said(ctx, fill.Substring(0, Math.Min(60, fill.Length)))) got.Text += "\n\n" + (sort == "app" ? "How this screen is filled: " + fill : fill);
                return got;
            }
            string icons = (S(a, "icons") ?? "").Trim();
            if (icons.Length > 0) return Icons(ctx, icons, path);
            if (fonts.Length > 0) return WebFonts.Save(ctx, fonts, S(a, "folder"));
            if (parts.Length > 0 && path.Length > 0)
            {
                string bad, mine = AgentPaths.Resolve(path, ctx.Workspace, out bad), held = mine != null && File.Exists(mine) && ctx.CheckRead(mine) == null ? File.ReadAllText(mine) : "";
                if (PageComposer.Ours(held)) return PageComposer.More(ctx, mine, held, parts);
                ToolOutcome put = held.Length > 0 && Regex.IsMatch(mine, @"\.html?$", RegexOptions.IgnoreCase) ? PageComposer.Into(ctx, mine, held, parts) : null;
                if (put != null) return put;
            }
            else if (path.Length > 0 && (window.Length == 0 || !Regex.IsMatch(path, @"\.(cs|xaml|exe)$", RegexOptions.IgnoreCase) && There(ctx, path))) return Check(ctx, a, path);
            if (window.Length > 0) return new WindowLook().Look(ctx, window, wanted.Length > 0);
            if (parts.Length > 0)
            {
                List<string> got, unknown;
                string code = DesignParts.Get(parts, DesignGuide.Said(ctx, "=== base"), out got, out unknown);
                if (got.Count == 0) return ToolOutcome.Fail("There is no block called " + string.Join(" or ", unknown.ToArray()) + ". There are:" + DesignParts.List());
                return ToolOutcome.Ok((path.Length > 0 ? "Nothing is saved yet: put this into " + ReadFileTool.Short(path) + " yourself, filled in, in one go.\n" : "") + code + (unknown.Count > 0 ? "\n\nNot there: " + string.Join(", ", unknown.ToArray()) : ""), got.Count == 1 ? "Got the block " + got[0] : "Got " + got.Count + " blocks");
            }
            if (brief.Length == 0) return ToolOutcome.Fail("send brief to start a design, path or window to check one, pictures to find photographs, or parts for ready blocks");
            string given = (S(a, "kind") ?? "").Trim(), kind = DesignGuide.Kind(brief, given), turned = given.Length > 0 || kind != "page" && kind != "app" ? "" : kind == "page"
                ? "No kind was given, so this is taken as a page people visit. If people work in it (a panel, a dashboard, a tool), send brief again with kind: app.\n\n"
                : "No kind was given, so this is taken as something people work in. If people only visit and read it, send brief again with kind: page.\n\n";
            if ((kind == "picture" || kind == "sheet") && Modelled.IsMatch(brief) && !DesignGuide.Said(ctx, ModelPhotoLead)) return ToolOutcome.Ok(ModelPhotoLead + " from the real model: call it with path = the .scad or .3mf and photo = \"wall\" or \"table\" (a colour behind it paints that surface, like \"wall #7c8f87\"), look_from for the side. Give the parts their real colours in the code with color(); what only belongs into the picture (what a screen shows, a cable, a coat) goes into the code as part(\"...\", print=false). One call, no page needed. For words, sizes or several views around it make the photos first, then send this brief again.", "Read how to photograph the model");
            if (brief.Length > 0) ctx.Session.DesignBrief = brief;
            ctx.Session.SheetWanted = kind == "slides" ? "slides" : kind == "sheet" ? PaperSize.In(brief) : kind == "app" ? "app" : kind == "document" ? "document" : null;
            string guide = DesignGuide.For(ctx, kind), starts = DesignGuide.Starts(kind);
            string idea = kind == "app" ? "" : SecondLook.Idea(ctx, SecondLook.DesignMaker, SecondLook.DesignIdea(kind), brief, kind == "document" ? "" : (kind == "video" ? Filmed(ctx) : "") + "Drawn at random, to get away from habits. Use what fits, drop the rest:" + starts, kind == "video" ? Frames(ctx) : null);
            if (kind == "video") idea = Shades.Painted(idea, brief);
            if (kind == "video") ctx.Session.FilmPlan = idea.Length > 0 ? idea.Substring(idea.IndexOf(SecondLook.IdeaLead, StringComparison.Ordinal) + SecondLook.IdeaLead.Length).Trim() : null;
            if (kind == "video" && idea.Length > 0) idea += "\n\nIt is a proposal, bend it where you know better. Search for the videos first and look at them; what is really in them decides the rest.";
            if (idea.Length == 0 && kind != "document") idea = "\n\nIf the subject doesn't suggest anything, here are starting points drawn at random for this job. Use one, bend it, or drop them:" + starts;
            return ToolOutcome.Ok(turned + guide + idea, "Read the design guide");
        }

        const string ModelPhotoLead = "model_3d makes a picture like that itself,";
        static readonly Regex Modelled = new Regex(@"\.(?:3mf|stl|scad|step|stp)\b|\b3d[ -]?(?:model|print|printed|printable|part)s?\b|\bmodel_3d\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static List<Msg> Recordings(ToolContext ctx)
        {
            List<Msg> l = new List<Msg>();
            if (ctx.Session == null) return l;
            Msg[] all = ctx.Session.History.ToArray();
            for (int i = all.Length - 1; i >= 0 && l.Count < 3; i--)
                if (all[i].Role == "tool" && !all[i].Cut && (all[i].ToolName == "edit_media" || all[i].ToolName == "watch_video") && Regex.IsMatch(all[i].Text ?? "", @"^(?!Storyboard of |Saved )(1\. )?\S.*: \d+:\d")) l.Insert(0, all[i]);
            return l;
        }

        static string Filmed(ToolContext ctx)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Msg m in Recordings(ctx)) sb.Append(m.Text.Length > 5000 ? m.Text.Substring(0, 5000) + " ..." : m.Text).Append('\n');
            return sb.Length == 0 ? "No recording has been looked at yet. The editor finds videos of the subject on the web, so plan with what is seen moving in them.\n\n" : "What is in the recordings (the pictures show frames of them, each with its time):\n" + sb + "\n";
        }

        static List<ImageData> Frames(ToolContext ctx)
        {
            List<ImageData> l = new List<ImageData>();
            foreach (Msg m in Recordings(ctx)) if (m.Images != null) foreach (ImageData d in m.Images) if (l.Count < 4) l.Add(d);
            return l.Count == 0 ? null : l;
        }

        static ToolOutcome Icons(ToolContext ctx, string icons, string path)
        {
            List<string> names = new List<string>(), added = new List<string>(), unknown = new List<string>();
            foreach (string n in icons.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)) if (n.Trim().Length > 0 && names.Count < 60) names.Add(n.Trim());
            StringBuilder sb = new StringBuilder();
            ToolOutcome o;
            if (path.Length > 0 && Regex.IsMatch(path, @"\.html?$", RegexOptions.IgnoreCase))
            {
                string err, full = AgentPaths.Resolve(path, ctx.Workspace, out err);
                if (full == null) return ToolOutcome.Fail(err);
                if (!File.Exists(full)) return ToolOutcome.Fail("file not found: " + full);
                string deny = ctx.CheckRead(full);
                if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
                string html = File.ReadAllText(full), now = PageIcons.Fill(html, names, added, unknown);
                if (now != html)
                {
                    ToolOutcome fail;
                    string target = FileJobTool.Output(ctx, full, null, out fail);
                    if (target == null) return fail;
                    File.WriteAllText(target, now, new UTF8Encoding(false));
                }
                sb.Append(added.Count == 0 ? "Nothing new was needed in " : "In ").Append(FileJobTool.Rel(ctx, full)).Append(added.Count == 0 ? "." : " now: " + string.Join(", ", added.ToArray()) + ".");
                sb.Append(" Write them like <svg class=\"i\" aria-hidden=\"true\"><use href=\"#i-").Append(names.Count > 0 ? Regex.Replace(names[0].ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-') : "clock").Append("\"/></svg>. They take the colour and the size of the text around them; width and height on .i make one bigger. A button with only an icon needs aria-label.");
                o = ToolOutcome.Ok("", "Added " + added.Count + (added.Count == 1 ? " icon" : " icons"));
                o.Paths = new List<string> { full };
            }
            else
            {
                string code = PageIcons.Code(names, out unknown);
                sb.Append(code.Length == 0 ? "" : "Put this once into the page, then write <svg class=\"i\" aria-hidden=\"true\"><use href=\"#i-name\"/></svg> where you want one. Tabler icons, MIT licence.\n" + code);
                o = ToolOutcome.Ok("", "Got " + (names.Count - unknown.Count) + " icons");
            }
            foreach (string u in unknown) { string near = PageIcons.Near(u); sb.Append("\nNo icon for ").Append(u).Append(near.Length > 0 ? ". There are: " + near : "").Append('.'); }
            o.Text = sb.ToString().Trim();
            return unknown.Count == names.Count && names.Count > 0 ? ToolOutcome.Fail(o.Text) : o;
        }

        static ToolOutcome Pictures(ToolContext ctx, string what, bool asked)
        {
            if (Net.Offline) { ToolOutcome off = ToolOutcome.Fail(Net.OfflineMessage); off.Denied = true; return off; }
            string no = WebAccess.Allow(ctx, "Look for pictures of: " + what);
            if (no != null) { ToolOutcome d = ToolOutcome.Fail(no); d.Denied = true; return d; }
            string ex = WebAccess.ExfilText(ctx, what, "Look for pictures with a very long query", "Sent to the picture search");
            if (ex != null) { ToolOutcome d = ToolOutcome.Fail(ex); d.Denied = true; return d; }
            List<string> named = Named(what);
            bool part;
            bool free = ctx.Session.FreeOnly;
            List<FoundPicture> found = PictureSearch.Find(what, named.Count > 0, ctx.Ct, out part, free, ctx.Quiet as BrowserPane, Regex.IsMatch(ctx.Session.SheetWanted ?? "", @"\b[AB][0-5]\b|letter|tabloid|legal|\d\s*(?:mm|cm|in)\b|poster|banner", RegexOptions.IgnoreCase) ? "custom_2000_2000" : "custom_1600_900");
            if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
            if (found.Count == 0 && part) return ToolOutcome.Fail("Wikimedia Commons, the largest source, is busy and gave no answer, so this says nothing about whether there are pictures of \"" + what + "\". Do something else first and send the same words again.");
            if (found.Count == 0) return ToolOutcome.Fail("No picture found for \"" + what + "\". Try the thing itself in one or two plain English words, or something else that belongs to the subject.");
            List<FoundPicture> all = ctx.Session.Pictures;
            if (all.Count > 200) all.Clear();
            string shown = "";
            List<FoundPicture> news = found.FindAll(delegate(FoundPicture p) { return !all.Exists(delegate(FoundPicture q) { return q.Title == p.Title && q.From == p.From; }); });
            ctx.Session.Looked.Add(what);
            if (news.Count == 0) return ToolOutcome.Fail("\"" + what + "\" finds only pictures you have seen already. Take one of them, search for something else that belongs to the subject, or leave the picture out.");
            if (news.Count < found.Count)
            {
                List<string> old = new List<string>();
                foreach (FoundPicture p in found) if (!news.Contains(p)) old.Add((all.FindIndex(delegate(FoundPicture q) { return q.Title == p.Title && q.From == p.From; }) + 1).ToString(CultureInfo.InvariantCulture));
                shown = "Found again and left out here: " + string.Join(", ", old.ToArray()) + ".\n";
                found = news;
            }
            string model = Array.Find(what.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries), delegate(string x) { return x.Length > 2 && Regex.IsMatch(x, @"\d") && !Regex.IsMatch(x, @"^(1[0-9]|20)\d\ds?$"); });
            if (free && model != null && named.Count > 0 && !found.Exists(delegate(FoundPicture p) { return Flat(p.Title).IndexOf(Flat(model), StringComparison.OrdinalIgnoreCase) >= 0; }))
                return ToolOutcome.Fail("None of the free pictures shows " + what + ": no title names " + model + ". These libraries hold few products.");
            int first = all.Count + 1;
            all.AddRange(found);
            StringBuilder sb = new StringBuilder((asked && !free ? "free was left out: the user didn't ask for free-to-use pictures, so these come from the whole web, whatever fits best.\n" : "") + (free ? "Free pictures" : "Pictures") + " for \"" + what + "\"" + (ctx.Cfg.Vision ? ", numbered as on the sheet below" : "") + ":\n");
            for (int i = 0; i < found.Count; i++)
            {
                FoundPicture p = found[i];
                sb.Append(first + i).Append(". ").Append(p.Title);
                if (p.Width > 0) sb.Append(", ").Append(p.Width).Append(" x ").Append(p.Height);
                if (p.Rights.Length > 0) sb.Append(", ").Append(p.Rights);
                sb.Append(" (").Append(p.From).Append(p.Marked ? ", a preview with a watermark" : p.Made ? ", made by AI" : "").Append(')');
                if (named.Count > 0 && Flat(p.Title).IndexOf(Flat(named[0]), StringComparison.OrdinalIgnoreCase) < 0) sb.Append(", its title doesn't name ").Append(named[0]);
                sb.Append('\n');
            }
            sb.Append(shown);
            if (part) sb.Append("Wikimedia Commons was busy, so some are missing: the same words again in a minute find more.\n");
            sb.Append("A place, building, person or product with a name is only shown by a picture that names it: people who know it see any other at once. Search by the name first. If there is no good one, take a picture that claims nothing (water, sky, a rope, hands at work) and tell the user that a photograph of their own belongs there.\n");
            sb.Append("Choose like a picture editor: one clear subject, good light, room for the headline, nothing that looks like a stock agency. Save with take. If none is right, search again with other plain words for the thing itself.");
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), found.Count + " pictures");
            if (ctx.Cfg.Vision) using (Bitmap sheet = PictureSearch.Sheet(found, first, ctx.Ct)) o.Images = new List<ImageData> { ImageTools.Encode(sheet, 1560) };
            return o;
        }

        static bool There(ToolContext ctx, string path)
        {
            string err, full = AgentPaths.Resolve(path, ctx.Workspace, out err);
            return full != null && File.Exists(full);
        }

        static readonly Regex FreeWords = new Regex(@"copyright|licen[cs]|royalt|\bcc0\b|\bcc[ -]by\b|creative commons|public domain|free[ -]to[ -]use|free (?:stock |to use )?(?:photo|picture|image|footage|video|music|sound|material|clip)|stock (?:photo|picture|image|footage)|commercial|\brights\b|tekij\u00E4noike|lisens|vapaa(?:sti|t|ta|na|lla)?\b.{0,24}(?:kuv|video|musiik|materiaal|k\u00E4yt)|ilmais\w* (?:kuv|video|musiik)|kaupalli|lizenz|urheberrecht|gemeinfrei|upphovsr|royaltyfri|fria bilder|opphavsrett|ophavsret|droits?\b|libre de|domaine public|derechos|libres? de|dominio p\u00FAblico|direitos|diritti|dominio pubblico|auteursrecht|rechtenvrij|licencj|praw autorsk|autorsk|\u043B\u0438\u0446\u0435\u043D\u0437|\u0430\u0432\u0442\u043E\u0440\u0441\u043A|\u7248\u6743|\u514D\u8D39|\u8457\u4F5C\u6A29|\u30D5\u30EA\u30FC\u7D20\u6750|\uC800\uC791\uAD8C", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static bool FreeAsked(ToolContext ctx)
        {
            if (ctx == null || ctx.Session == null) return false;
            foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "user" && !m.Hidden && FreeWords.IsMatch(m.Compact ?? m.Text ?? "")) return true;
            return FreeWords.IsMatch(ctx.Cfg.CustomInstructions + "\n" + ProjectNotes.Read(ctx.Workspace) + "\n" + (ctx.Cfg.MemoryOff == null ? MemoryStore.ForPrompt(4000) : ""));
        }

        static List<string> Named(string what)
        {
            string[] w = what.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> big = new List<string>();
            foreach (string x in w) if (x.Length > 2 && char.IsUpper(x[0])) big.Add(x);
            return big.Count == 0 || big.Count == w.Length && Flat(what) == what ? new List<string>() : big;
        }

        static string Flat(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (s ?? "").Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }

        static ToolOutcome Take(ToolContext ctx, string which, string folder)
        {
            List<FoundPicture> all = ctx.Session.Pictures, want = new List<FoundPicture>();
            if (all.Count == 0) return ToolOutcome.Fail("Search with pictures first.");
            if (Net.Offline) { ToolOutcome off = ToolOutcome.Fail(Net.OfflineMessage); off.Denied = true; return off; }
            Match big = Regex.Match(which, @"\bat (\d{3,4})\b", RegexOptions.IgnoreCase);
            int wide = big.Success ? Math.Max(600, Math.Min(5000, int.Parse(big.Groups[1].Value, CultureInfo.InvariantCulture))) : 1920;
            foreach (Match m in Regex.Matches(big.Success ? which.Substring(0, big.Index) : which, @"\d{1,3}"))
            {
                int n = int.Parse(m.Value, CultureInfo.InvariantCulture);
                if (n < 1 || n > all.Count) return ToolOutcome.Fail("There is no picture " + n + ". The numbers go from 1 to " + all.Count + ".");
                if (!want.Contains(all[n - 1])) want.Add(all[n - 1]);
            }
            if (want.Count == 0) return ToolOutcome.Fail("take needs numbers, like \"2, 5\"");
            if (want.Count > 12) return ToolOutcome.Fail("take at most 12 at a time");
            string no = WebAccess.Allow(ctx, "Download " + want.Count + (want.Count == 1 ? " picture" : " pictures"));
            if (no != null) { ToolOutcome d = ToolOutcome.Fail(no); d.Denied = true; return d; }
            StringBuilder sb = new StringBuilder();
            ToolOutcome o = ToolOutcome.Ok("", "");
            o.Paths = new List<string>();
            int owed = 0;
            foreach (FoundPicture p in want)
            {
                string told, trouble;
                int whole = p.Width;
                byte[] data = PictureSearch.Fetch(p, wide, ctx.Ct, out told, out trouble);
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                if (data == null) { sb.Append("Not saved: ").Append(p.Title).Append(", ").Append(trouble).Append('\n'); continue; }
                ToolOutcome fail;
                string name = PictureSearch.FileName(p), full = FileJobTool.Output(ctx, Path.Combine(string.IsNullOrEmpty(folder) ? "img" : folder, name), null, out fail);
                if (full == null) return fail;
                for (int i = 2; File.Exists(full) && i < 50 && !Same(full, data); i++)
                {
                    full = FileJobTool.Output(ctx, Path.Combine(string.IsNullOrEmpty(folder) ? "img" : folder, Path.GetFileNameWithoutExtension(name) + "-" + i + ".jpg"), null, out fail);
                    if (full == null) return fail;
                }
                try { File.WriteAllBytes(full, data); }
                catch (Exception e) { return ToolOutcome.Fail("could not save " + full + ": " + e.Message); }
                o.Paths.Add(full);
                ctx.Changes.Part(full, true);
                ctx.Session.Taken.RemoveAll(delegate(SavedPicture x) { return string.Equals(x.File, full, StringComparison.OrdinalIgnoreCase); });
                ctx.Session.Taken.Add(new SavedPicture { File = full, From = p });
                sb.Append("Saved ").Append(FileJobTool.Rel(ctx, full)).Append(", ").Append(p.Width).Append(" x ").Append(p.Height);
                if (whole > p.Width * 1.3) sb.Append(" (for print there is more: take \"").Append(all.IndexOf(p) + 1).Append(" at ").Append(Math.Min(5000, whole)).Append("\")");
                sb.Append("; ").Append(told).Append('\n');
                if (p.Owed && ctx.Session.FreeOnly)
                {
                    sb.Append("  Credit: ").Append(p.Credit).Append(". Source: ").Append(p.Page);
                    if (p.RightsUrl.Length > 0) sb.Append(", licence: ").Append(p.RightsUrl);
                    sb.Append('\n');
                }
                if (p.Owed && ctx.Session.FreeOnly) owed++;
            }
            if (o.Paths.Count == 0) return ToolOutcome.Fail(sb.ToString().Trim());
            ctx.Session.Lead = o.Paths[0];
            if (owed > 0) sb.Append("Put the credit in small type at the foot of the page or beside the picture, with links to the source and the licence. ");
            sb.Append("Now take the colours of the design out of the picture. To let its subject stand in front of the headline, cut it out with the image tool: cutout X Y W H, saved as .png. Pictures the design doesn't use are deleted when you finish.");
            o.Text = sb.ToString();
            o.Summary = o.Paths.Count == 1 ? "Saved " + Path.GetFileName(o.Paths[0]) : "Saved " + o.Paths.Count + " pictures";
            return o;
        }

        static bool Same(string file, byte[] data)
        {
            try { return new FileInfo(file).Length == data.Length; } catch (IOException) { return false; }
        }

        static bool AppFile(string url)
        {
            try { return url.StartsWith("file:", StringComparison.OrdinalIgnoreCase) && PageComposer.App(File.ReadAllText(new Uri(url).LocalPath)); }
            catch (Exception) { return false; }
        }

        ToolOutcome Check(ToolContext ctx, Dictionary<string, object> a, string path)
        {
            string low = path.ToLowerInvariant(), url, name, save = (S(a, "save_as") ?? "").Trim(), ext = "", made = null;
            List<string> drawn = new List<string>(), blank = new List<string>(), models = new List<string>(), blankModels = new List<string>();
            bool web = low.StartsWith("http://", StringComparison.Ordinal) || low.StartsWith("https://", StringComparison.Ordinal), paperPage = false;
            if (!web && (low.StartsWith("localhost", StringComparison.Ordinal) || low.StartsWith("127.0.0.1", StringComparison.Ordinal))) { path = "http://" + path; web = true; }
            if (web)
            {
                Uri u;
                if (!Uri.TryCreate(path, UriKind.Absolute, out u)) return ToolOutcome.Fail("that is not a valid address");
                url = u.GetLeftPart(UriPartial.Query);
                name = url;
                string ex = WebAccess.ExfilCheck(ctx, url);
                if (ex != null) { ToolOutcome d1 = ToolOutcome.Fail(ex); d1.Denied = true; return d1; }
            }
            else
            {
                string target, suffix, err;
                LocalUrl.Split(path, out target, out suffix);
                string full = AgentPaths.Resolve(target, ctx.Workspace, out err);
                if (full == null) return ToolOutcome.Fail(err);
                if (!File.Exists(full))
                    return ToolOutcome.Fail("there is no " + full + " yet, and path here is a file to check. To begin it, write it with write_file, or send headline (the words of the first " + (S(a, "kind") == "slides" ? "slide" : "screen") + ") together with kind and path, and the first one is laid out in that file.");
                string deny = ctx.CheckRead(full);
                if (deny != null) { ToolOutcome d0 = ToolOutcome.Fail(deny); d0.Denied = true; return d0; }
                ext = Path.GetExtension(full).ToLowerInvariant();
                if (FlatCheck.Film(ext)) return Watched(ctx, full);
                if (ext == ".docx" || ext == ".pptx") return Worded(ctx, full, ext);
                if (ext == ".pdf" || ToolKit.IsImagePath(full)) return Finished(ctx, full, ext);
                if (ext != ".html" && ext != ".htm") return ToolOutcome.Fail("path must be an .html file, the address where the page runs, a .pdf, .docx, .pptx, a picture or a video. For a program give window.");
                if (ctx.Browser == null || !ctx.Browser.Available) return ToolOutcome.Fail("The built-in browser is not available on this PC, so this can't be checked here.");
                PageComposer.Complete(ctx, full);
                try
                {
                    string head = File.ReadAllText(full), filled = PageIcons.Fill(head, null, drawn, blank);
                    paperPage = Printed(head);
                    ToolOutcome no;
                    bool turns = head.IndexOf("data-model", StringComparison.OrdinalIgnoreCase) > 0;
                    string mineToo = filled == head && !turns ? null : FileJobTool.Output(ctx, full, null, out no);
                    if (mineToo == null) drawn.Clear();
                    else
                    {
                        if (turns) filled = PageModels.Fill(filled, Path.GetDirectoryName(full), ctx.CheckRead, models, blankModels);
                        if (filled != head) File.WriteAllText(mineToo, filled, new UTF8Encoding(false));
                    }
                }
                catch (IOException) { }
                ctx.Browser.AllowFolder(Path.GetDirectoryName(full));
                url = new Uri(full).AbsoluteUri;
                name = Path.GetFileName(full);
            }
            string saveExt = save.Length > 0 ? Path.GetExtension(save).ToLowerInvariant() : null;
            bool office = saveExt == ".pptx" || saveExt == ".docx";
            if (saveExt != null && saveExt != ".pdf" && saveExt != ".png" && !office) return ToolOutcome.Fail("save_as must end in .pdf, .png, .pptx or .docx");
            string g = Gate(ctx, url);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            BrowserPane pane = ctx.Browser as BrowserPane;
            if (pane == null) return ToolOutcome.Fail("The built-in browser is not available here, so this can't be checked.");
            BrowserPane front = pane;
            if (!web || Net.IsLocal(url))
            {
                pane = front.Backstage;
                if (!web) pane.AllowFolder(Path.GetDirectoryName(new Uri(url).LocalPath));
            }
            string view = (S(a, "view") ?? "both").Trim().ToLowerInvariant();
            List<int> widths = view == "phone" ? new List<int> { 390 } : view == "desktop" ? new List<int> { 1440 } : new List<int> { 390, 1440 };
            List<PageLook> looks = new List<PageLook>();
            List<ImageData> shown = new List<ImageData>();
            try
            {
                ImageData near = null, strip = null;
                object paper = null;
                List<string> files = new List<string>();
                if (paperPage || saveExt != null)
                {
                    byte[] pdf;
                    List<byte[]> pngs;
                    OfficeArt art = new OfficeArt();
                    object pages;
                    string bad = pane.InspectPaper(url, saveExt, S(a, "close_up"), ctx.Ct, looks, art, out paper, out pdf, out pngs, out pages, out near);
                    if (bad != null) return ToolOutcome.Fail(bad);
                    if (Json.Bool(paper, "flow")) Pages(pdf, looks[0], paper);
                    if (saveExt != null)
                    {
                        string told = null;
                        List<byte[]> data = saveExt == ".pdf" ? new List<byte[]> { pdf } : pngs;
                        if (office)
                        {
                            if ((Json.List(pages, "slides") ?? new List<object>()).Count == 0) return ToolOutcome.Fail(saveExt == ".pptx" ? "Only a page with .slide sections can be saved as .pptx." : "There is nothing on this page that could go into a Word file.");
                            data = new List<byte[]> { DesignOffice.Make(ctx, saveExt, pages, art, looks.Count > 0 ? Json.Str(looks[0].Found, "title") : null, out told) };
                        }
                        for (int i = 0; i < data.Count; i++)
                        {
                            ToolOutcome fail;
                            string full = FileJobTool.Output(ctx, data.Count == 1 ? save : Path.ChangeExtension(save, null) + "-" + (i + 1) + saveExt, null, out fail);
                            if (full == null) return fail;
                            try { File.WriteAllBytes(full, data[i]); }
                            catch (Exception e) { return ToolOutcome.Fail("could not save " + full + ": " + e.Message); }
                            files.Add(full);
                        }
                        made = "Saved " + string.Join(", ", files.ConvertAll(delegate(string f) { return FileJobTool.Rel(ctx, f); }).ToArray()) + (told == null ? (saveExt == ".pdf" && pane.Fields > 0 ? ", with " + pane.Fields + (pane.Fields == 1 ? " field" : " fields") + " that can be filled in on the screen" : "") + ".\n" : ": " + told + "\n");
                        if (pane != front) front.Again(url);
                        int here = (int)Json.Num(paper, "pages");
                        string had = web ? null : Print(new Uri(url).LocalPath), kept;
                        bool same = had != null && ctx.Session.Clean.TryGetValue(new Uri(url).LocalPath, out kept) && kept == had;
                        if (office)
                        {
                            List<int> which;
                            int count;
                            List<ImageData> own = OfficePages.Pictures(ctx, files[0], null, null, 12, out which, out count);
                            if (own != null)
                            {
                                if (here > 0 && count != here) made += "It comes out with " + count + (count == 1 ? " page" : " pages") + ", the design with " + here + ". Word breaks lines a little differently, so if the number of pages matters, take a little text or space out where a page is full.\n";
                                ToolOutcome done = ToolOutcome.Ok(made + OfficePages.Say(which, count, saveExt == ".pptx").TrimStart() + (same ? "" : "\nCheck the page itself with path as well, you changed it since the last check."), made.Trim());
                                done.Paths = files;
                                done.Page = new Uri(url).LocalPath;
                                done.Images = own;
                                return done;
                            }
                        }
                        else if (same)
                        {
                            ToolOutcome done = ToolOutcome.Ok(made + (here > 0 ? "It has " + here + (here == 1 ? " page. " : " pages. ") : "") + "It is the design as you checked it last, so it is ready and needs no further check.", made.Trim());
                            done.Paths = files;
                            done.Page = new Uri(url).LocalPath;
                            return done;
                        }
                    }
                }
                else
                {
                    string bad = pane.Inspect(url, widths, S(a, "close_up"), ctx.Ct, looks, out near, out strip);
                    if (bad != null && bad.StartsWith(BrowserPane.Slow, StringComparison.Ordinal) && !ctx.Ct.IsCancelled) { foreach (PageLook l in looks) l.Dispose(); looks.Clear(); bad = pane.Inspect(url, widths, S(a, "close_up"), ctx.Ct, looks, out near, out strip); }
                    if (bad != null) { ToolOutcome no = ToolOutcome.Fail(bad); no.Dark = bad == BrowserPane.NotDrawn; return no; }
                }
                ctx.Session.BrowserMovedTo = null;
                int faults;
                bool draft = !Shown(ctx, "Checked " + name);
                string left, page = web ? url : new Uri(url).LocalPath;
                bool wished = ctx.Session.Wished, mine = wished ? false : web ? Net.IsLocal(url) && ctx.Session.Made.Count > 0 : Own(ctx, page);
                string text = PageReport.Of(name, looks, paper, mine, out faults, out left);
                if (!web) { string mark = Print(page); if (mark != null && faults == 0) ctx.Session.Clean[page] = mark; else ctx.Session.Clean.Remove(page); }
                if (pane != front && files.Count == 0) front.Present(url, !web && Json.Bool(paper, "flow"));
                bool several = looks.Exists(delegate(PageLook l) { return l.Screen != looks[0].Screen; });
                if (several) foreach (Bitmap b in PageLook.Together(looks)) using (b) shown.Add(ImageTools.Encode(b, 1560));
                else foreach (PageLook l in looks) if (l.Sheet != null) shown.Add(ImageTools.Encode(l.Sheet, 1560));
                PageLook opening = looks.Find(delegate(PageLook l) { return !l.Phone; }) ?? (looks.Count > 0 ? looks[0] : null);
                if (!web && opening != null) ctx.Session.KeepLook(new Uri(url).LocalPath, opening.First());
                bool app = paper == null && (AppFile(url) || ctx.Session.SheetWanted == "app");
                string kind = app ? "web app" : paper == null ? "web page" : Json.Bool(paper, "slides") ? "slide deck" : Json.Bool(paper, "flow") ? "document" : "printed sheet or post";
                string about = paper == null
                    ? (several ? "The pictures: every screen of it on a phone (390 px wide), then on a desktop (1440 px wide), each with its name above it." : looks.Count > 1 ? "The pictures: the whole page on a phone (390 px wide), then on a desktop (1440 px wide), both cut into columns that read from left to right." : "The picture: the whole page, cut into columns that read from left to right.") + " The red numbers are marks of a checking tool, not part of the page." + (strip != null ? " The last picture shows how the page opens, from left to right, with the time under each moment." : "")
                    : "The picture: " + (kind == "slide deck" ? "all slides" : kind == "document" ? "the pages" : "the sheet, or all sheets") + " in reading order. The red numbers are marks of a checking tool, not part of it.";
                List<WordLine> words = Wording.Lines(Json.Get(paper ?? looks[looks.Count - 1].Found, "words"));
                if (several)
                {
                    words = new List<WordLine>();
                    HashSet<string> had = new HashSet<string>();
                    foreach (PageLook l in looks) if (l.Phone == looks[looks.Count - 1].Phone) foreach (WordLine k in Wording.Lines(Json.Get(l.Found, "words"))) if (had.Add(k.Text)) words.Add(k);
                }
                bool all = paper != null || looks.Count > 1;
                if (models.Count > 0) made = "Made " + string.Join(", ", models.ConvertAll(delegate(string m) { return m + ".js"; }).ToArray()) + ", which the page needs to show the " + (models.Count == 1 ? "model" : "models") + ".\n" + made;
                foreach (string b in blankModels) made += "- The 3D model " + b + ".\n";
                if (drawn.Count > 0) made = "Added the icons " + string.Join(", ", drawn.ToArray()) + ".\n" + made;
                foreach (string b in blank) { string near2 = PageIcons.Near(b); made += "- There is no icon called " + b + ", so nothing shows there" + (near2.Length > 0 ? ". There are: " + near2 : "") + ".\n"; }
                text = (made ?? "") + text + Eyes(ctx, name, kind, words, all && shown.Count > 0, about, shown, strip, draft, web ? !Net.IsLocal(url) : AgentPaths.Foreign(new Uri(url).LocalPath));
                if (!string.IsNullOrEmpty(S(a, "close_up")) && near == null && files.Count == 0) text += "close_up: nothing on the page matches \"" + S(a, "close_up") + "\"\n";
                ToolOutcome o = ToolOutcome.Ok(text, files.Count > 0 ? made.Trim() : faults == 0 ? "No problems found" : faults + (faults == 1 ? " thing to fix" : " things to fix"));
                o.Untrusted = web ? !Net.IsLocal(url) : AgentPaths.Foreign(new Uri(url).LocalPath);
                if (files.Count > 0) o.Paths = files;
                o.Page = page;
                o.Left = mine ? left : null;
                if (ctx.Cfg.Vision)
                {
                    if (strip != null) shown.Add(strip);
                    if (near != null) shown.Add(near);
                    o.Images = shown;
                }
                return o;
            }
            finally { foreach (PageLook l in looks) l.Dispose(); }
        }

        static bool Own(ToolContext ctx, string page)
        {
            string at = Path.GetDirectoryName(page);
            foreach (string m in ctx.Session.Made) if (string.Equals(m, page, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetDirectoryName(m), at, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal static string Eyes(ToolContext ctx, string name, string kind, List<WordLine> words, bool judge, string about, List<ImageData> shown, ImageData strip, bool draft) { return Eyes(ctx, name, kind, words, judge, about, shown, strip, draft, false); }

        internal static string Eyes(ToolContext ctx, string name, string kind, List<WordLine> words, bool judge, string about, List<ImageData> shown, ImageData strip, bool draft, bool foreign)
        {
            string edit = "", second = "", soon = "";
            Thread reader = null;
            bool beside = kind != "video" && !foreign && SecondLook.Beside(ctx);
            if (words.Count > 0 && !beside)
            {
                reader = new Thread(delegate() { try { edit = Wording.Edit(ctx, kind, words); } catch (Exception) { edit = ""; } });
                reader.IsBackground = true;
                reader.Start();
            }
            if (judge && SecondLook.Wanted(ctx, name))
            {
                List<ImageData> sheets = new List<ImageData>(shown);
                ImageData face = sheets[sheets.Count - 1];
                if (strip != null) sheets.Add(strip);
                if (kind == "web page" && ctx.Session.Plan != null) about += " The first screen (menu, headline, picture, line and button) was chosen by another designer and is settled, so don't mention it. The two columns, the wide distances and the coloured end belong to the design as well. Good photographs of the subject stay. Judge whether each section below the first screen earns its place, is in the right order and form, and is complete and tidy. Text in [brackets] waits for facts from the customer.";
                if (beside) { soon = SecondLook.Soon(ctx, name, "the " + kind, SecondLook.Critic(kind), SecondLook.CriticAsk(kind), about, sheets, delegate(ToolContext own) { return words.Count == 0 ? "" : Wording.Edit(own, kind, words, null); }); beside = false; }
                else second = SecondLook.See(ctx, name, "the " + kind, SecondLook.Critic(kind), SecondLook.CriticAsk(kind), about, sheets, face);
            }
            if (beside && words.Count > 0) SecondLook.Soon(ctx, null, "", null, null, null, null, delegate(ToolContext own) { return Wording.Edit(own, kind, words, null); });
            if (reader != null) while (!reader.Join(200)) if (ctx.Ct.IsCancelled) break;
            string text = Wording.Note(Wording.Signs(words, ctx));
            if (ctx.Cfg.Vision)
                text += "Pictures below. " + (draft && second.Length == 0 && soon.Length == 0
                    ? "This is the first draft, so look at it like a picky art director: does it stand in the subject's own world, or could it be anyone's? Is one thing clearly the biggest? What can go? Is something crowded, loose, out of line or the wrong size? Put that and what is listed above right, then check again before you answer."
                    : "Look at it like someone who has never seen it: is it clear what it is and what to do, does it look finished and like nothing else? Put right what you find and check again.");
            return text + second + edit + soon;
        }

        static void Pages(byte[] pdf, PageLook look, object paper)
        {
            if (pdf == null) return;
            string temp = Path.Combine(Path.GetTempPath(), "mingent-" + Guid.NewGuid().ToString("N") + ".pdf");
            try
            {
                File.WriteAllBytes(temp, pdf);
                int n = Workspace.WinRt.PdfPageCount(temp, null);
                List<double[]> sizes;
                List<int> which = new List<int>();
                for (int i = 0; i < Math.Min(n, 12); i++) which.Add(i);
                List<byte[]> pages = Workspace.WinRt.PdfPages(temp, null, which, 700, out sizes);
                look.Sheet = Together(pages);
                Dictionary<string, object> d = paper as Dictionary<string, object>;
                if (d != null) d["pages"] = (double)n;
            }
            catch (Exception) { }
            finally { try { File.Delete(temp); } catch (IOException) { } }
        }

        internal static Bitmap Together(List<byte[]> pages)
        {
            List<Bitmap> l = new List<Bitmap>();
            try
            {
                foreach (byte[] p in pages) using (MemoryStream ms = new MemoryStream(p)) using (Image img = Image.FromStream(ms)) l.Add(new Bitmap(img));
                if (l.Count == 0) return null;
                double w = 1, h = 1, best = 0;
                foreach (Bitmap b in l) { w = Math.Max(w, b.Width); h = Math.Max(h, b.Height); }
                int columns = 1;
                for (int n = 1; n <= Math.Min(6, l.Count); n++)
                {
                    int rows = (l.Count + n - 1) / n;
                    double s = Math.Min(1.6, Math.Min((1560 - (n - 1) * 16) / (n * w), (1180 - (rows - 1) * 16) / (rows * h)));
                    if (s > best * 1.02) { best = s; columns = n; }
                }
                int cw = (int)(w * best), ch = (int)(h * best), down = (l.Count + columns - 1) / columns;
                Bitmap all = new Bitmap(columns * cw + (columns - 1) * 16, down * ch + (down - 1) * 16, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(all))
                {
                    g.Clear(Color.FromArgb(120, 124, 130));
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    for (int i = 0; i < l.Count; i++) g.DrawImage(l[i], new Rectangle(i % columns * (cw + 16), i / columns * (ch + 16), (int)(l[i].Width * best), (int)(l[i].Height * best)));
                }
                return all;
            }
            finally { foreach (Bitmap b in l) b.Dispose(); }
        }

        ToolOutcome Finished(ToolContext ctx, string full, string ext) { return Finished(ctx, full, ext, full); }

        ToolOutcome Finished(ToolContext ctx, string full, string ext, string source)
        {
            string name = Path.GetFileName(source), kind = "document";
            List<WordLine> words = new List<WordLine>();
            List<string> faults;
            Bitmap sheet = null;
            int n = 1;
            if (ctx.Ui != null) ctx.Ui.Phase("Looking at " + name);
            try
            {
                if (ext == ".pdf")
                {
                    n = Workspace.WinRt.PdfPageCount(full, null);
                    List<int> which = new List<int>();
                    for (int i = 0; i < Math.Min(n, 12); i++) which.Add(i);
                    List<double[]> sizes;
                    List<byte[]> pages = Workspace.WinRt.PdfPages(full, null, which, 1400, out sizes);
                    sheet = Together(pages);
                    faults = FlatCheck.Pages(pages, sizes);
                    string err;
                    DocInfo doc = DocText.Read(full, ctx.Ct, out err);
                    if (doc != null && doc.Text != null) words = Wording.Split(doc.Text);
                }
                else
                {
                    using (Workspace.Picture p = Workspace.Picture.Load(full)) sheet = p.OnChecks();
                    faults = FlatCheck.Picture(sheet, words);
                    int said = 0;
                    foreach (WordLine l in words) said += l.Text.Split(' ').Length;
                    kind = said >= 4 ? "printed sheet or post" : "picture";
                }
            }
            catch (Exception e) { return ToolOutcome.Fail("could not open " + name + ": " + e.Message); }
            finally { if (ctx.Ui != null) ctx.Ui.Phase(""); }
            using (sheet)
            {
                if (sheet == null) return ToolOutcome.Fail(name + " has no pages to show");
                List<ImageData> shown = new List<ImageData> { ImageTools.Encode(sheet, 1560) };
                bool draft = !Shown(ctx, "Checked " + name);
                string text = "Checked " + name + (ext == ".pdf" ? ", " + n + (n == 1 ? " page" : " pages") + (n > 12 ? ", the first 12 shown" : "") : ", " + sheet.Width + " x " + sheet.Height) + ".\n" + FlatCheck.Faults(faults)
                    + Eyes(ctx, name, kind, words, true, "The picture: " + (ext == ".pdf" ? "the pages in reading order." : "the finished piece."), shown, null, draft);
                return Judged(ctx, source, text, faults.Count, shown);
            }
        }

        static ToolOutcome Judged(ToolContext ctx, string full, string text, int faults, List<ImageData> shown)
        {
            ToolOutcome o = ToolOutcome.Ok(text, faults == 0 ? "Looked at " + Path.GetFileName(full) : faults + (faults == 1 ? " thing to fix" : " things to fix"));
            o.Untrusted = AgentPaths.Foreign(full);
            if (ctx.Cfg.Vision && shown != null) o.Images = shown;
            return o;
        }

        ToolOutcome Watched(ToolContext ctx, string full)
        {
            string name = Path.GetFileName(full);
            FilmLook f;
            if (ctx.Ui != null) ctx.Ui.Phase("Watching " + name);
            try { f = FlatCheck.Film(full, delegate { return ctx.Ct != null && ctx.Ct.IsCancelled; }); }
            catch (MediaException e) { return ToolOutcome.Fail(e.Message); }
            finally { if (ctx.Ui != null) ctx.Ui.Phase(""); }
            if (ctx.Ct != null && ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
            using (f.Sheet)
            {
                if (f.Sheet == null) return ToolOutcome.Fail(name + " has no pictures to look at");
                List<ImageData> shown = new List<ImageData> { ImageTools.Encode(f.Sheet, 1560) };
                bool draft = !Shown(ctx, "Checked " + name);
                string report = FlatCheck.Report(f, name);
                return Judged(ctx, full, report + FlatCheck.Faults(f.Faults) + Eyes(ctx, name, "video", f.Words, true, "The picture: frames of the video in order, the time under each. " + report.Substring(report.IndexOf(": ", StringComparison.Ordinal) + 2).Trim(), shown, null, draft), f.Faults.Count, shown);
            }
        }

        ToolOutcome Worded(ToolContext ctx, string full, string ext)
        {
            string err, name = Path.GetFileName(full);
            DocInfo doc = DocText.Read(full, ctx.Ct, out err);
            if (doc == null || err != null) return ToolOutcome.Fail(err ?? "could not read " + name);
            if (ctx.Cfg.Vision || ctx.Browser != null)
            {
                string trouble;
                byte[] pdf = OfficePages.Pdf(ctx.Browser as BrowserPane, ctx.Ct, full, out trouble);
                if (pdf != null)
                {
                    string at = OfficePages.File2(pdf, full);
                    try { ToolOutcome seen = Finished(ctx, at, ".pdf", full); seen.Text += "\nThe pages are drawn by Mingent; " + (ext == ".pptx" ? "PowerPoint" : "Word") + " can break a line a little differently."; return seen; }
                    finally { try { Directory.Delete(Path.GetDirectoryName(at), true); } catch (Exception) { } }
                }
            }
            List<WordLine> words = Wording.Split(doc.Text);
            string text = Wording.Note(Wording.Signs(words, ctx)) + Wording.Edit(ctx, ext == ".pptx" ? "slide deck" : "document", words);
            return Judged(ctx, full, "Checked the words of " + name + ".\n" + (text.Length == 0 ? "They read well.\n" : text) + "Its pages could not be drawn here.", 0, null);
        }

        static string Print(string page)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                string dir = Path.GetDirectoryName(page), html = File.ReadAllText(page);
                using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create()) sb.Append(Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(html))));
                foreach (Match m in Regex.Matches(html, @"(?:src|href)\s*=\s*[""']([^""'#?:]+)[""']|url\(\s*[""']?([^""')#?:]+)", RegexOptions.IgnoreCase))
                {
                    string f = Path.Combine(dir, Uri.UnescapeDataString(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(f)) sb.Append('|').Append(new FileInfo(f).Length).Append(':').Append(File.GetLastWriteTimeUtc(f).Ticks);
                }
                return sb.ToString();
            }
            catch (Exception) { return null; }
        }

        static bool Printed(string html) { return Regex.IsMatch(html, @"class=[""'][^""']*\b(sheet|slide)\b") || Regex.IsMatch(html, @"@page\b[^{]*\{[^}]*size\s*:"); }

        internal static bool OnlyPrinted(ToolContext ctx)
        {
            if (ctx.Changes == null || !Shown(ctx, "Checked ")) return false;
            bool any = false;
            foreach (string f in ctx.Changes.NetPaths())
            {
                string e = Path.GetExtension(f).ToLowerInvariant();
                bool saved = e == ".pdf" || e == ".docx" || e == ".pptx";
                if (e == ".css" || e == ".svg" || !saved && !Helpers.CodeExt.Contains(e)) continue;
                if (!saved && e != ".html" && e != ".htm") return false;
                try { if (!saved && !Printed(File.ReadAllText(f))) return false; } catch (IOException) { return false; }
                any = true;
            }
            return any;
        }

        internal static bool Shown(ToolContext ctx, string text)
        {
            if (ctx == null || ctx.Session == null) return false;
            foreach (Msg m in ctx.Session.History.ToArray())
                if (m.Role == "tool" && m.ToolName == "design" && !m.Cut && m.Text.Contains(text)) return true;
            return false;
        }
    }

    static class Shades
    {
        static double Linear(double v) { v /= 255; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }

        public static string Kind(Color c)
        {
            double r = Linear(c.R), g = Linear(c.G), b = Linear(c.B);
            double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0), m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0), s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
            double light = 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, x = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s, y = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;
            double strong = Math.Sqrt(x * x + y * y), hue = (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360;
            if (light > 0.85 && strong > 0.007 && strong < 0.062 && (hue < 115 || hue > 345)) return "cream";
            if (light > 0.9 && strong > 0.007 && strong < 0.028) return "wash";
            if (light >= 0.62 && light < 0.87 && strong > 0.02 && strong < 0.085 && hue > 20 && hue < 115) return "cream";
            if (light > 0.15 && light < 0.62 && strong > 0.011 && hue > 20 && hue < 110 && strong < (hue < 35 ? 0.1 : 0.12)) return "mud";
            return "";
        }

        public static string Worn(Color c)
        {
            double r = Linear(c.R), g = Linear(c.G), b = Linear(c.B);
            double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0), m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0), s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
            double light = 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, x = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s, y = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;
            double strong = Math.Sqrt(x * x + y * y), hue = (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360;
            if (light > 0.8 && strong > 0.012 && strong < (light > 0.84 ? 0.125 : 0.11) && hue > 25 && hue < 112) return "cream";
            return light >= 0.2 && light <= 0.8 && strong > 0.02 && strong < (hue < 30 ? 0.1 : light < 0.72 ? 0.15 : 0.11) && hue > 22 && hue < 112 ? "brown" : "";
        }

        static double Part(double v) { return v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055; }

        static bool Mixed(double light, double strong, double hue, out Color c)
        {
            double x = strong * Math.Cos(hue * Math.PI / 180), y = strong * Math.Sin(hue * Math.PI / 180);
            double l = Math.Pow(light + 0.3963377774 * x + 0.2158037573 * y, 3), m = Math.Pow(light - 0.1055613458 * x - 0.0638541728 * y, 3), s = Math.Pow(light - 0.0894841775 * x - 1.2914855480 * y, 3);
            double r = 4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s, g = -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s, b = -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s;
            c = Color.Black;
            if (Math.Min(r, Math.Min(g, b)) < -0.0005 || Math.Max(r, Math.Max(g, b)) > 1.0005) return false;
            Func<double, int> one = delegate(double v) { return (int)Math.Round(255 * Part(Math.Max(0, Math.Min(1, v)))); };
            c = Color.FromArgb(one(r), one(g), one(b));
            return true;
        }

        public static Color Clear(Color c)
        {
            double r = Linear(c.R), g = Linear(c.G), b = Linear(c.B);
            double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0), m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0), s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
            double light = 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, x = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s, y = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;
            double strong = Math.Sqrt(x * x + y * y), hue = (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360;
            string worn = Worn(c);
            if (worn == "cream") return Color.White;
            if (light < 0.2 && strong < 0.035) return strong < 0.006 ? c : Color.FromArgb(12, 12, 13);
            if (worn.Length == 0 && !(light < 0.52 && strong < 0.1 && strong > 0.03) && !(light < 0.2 && strong >= 0.035)) return c;
            double to = hue < 35 || hue > 320 ? 0.57 : hue < 70 ? 0.74 : hue < 112 ? 0.87 : hue < 170 ? 0.57 : hue < 235 ? 0.65 : hue < 285 ? 0.47 : 0.5;
            Color best;
            for (double k = 0.21; k > 0.03; k -= 0.005) if (Mixed(to, k, hue, out best)) return best;
            return c;
        }

        const string Hues = "green|blue|red|orange|yellow|pink|purple|violet|teal|turquoise|petrol|navy|gold|emerald|lime|cyan|burgundy|maroon|magenta|black";
        static readonly Regex Hue = new Regex(@"(?<![\w-])(?:(pitch|grass|deep|dark|bright|light|forest|racing|bottle|royal|sky|midnight|navy|sea|signal|brick|wine|cherry|emerald|lime|clear|strong|rich|warm|pure|jet|ice)[ -])?(" + Hues + @")(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Hex(string shade, string hue)
        {
            bool dark = Regex.IsMatch(shade, "^(?:deep|dark|forest|racing|bottle|midnight|navy|wine)$"), light = Regex.IsMatch(shade, "^(?:light|sky|ice|bright)$");
            switch (hue)
            {
                case "green": return shade == "emerald" ? "#059669" : shade == "lime" ? "#65A30D" : dark ? "#14532D" : light ? "#22C55E" : shade == "pitch" || shade == "grass" ? "#1F8A3B" : "#15803D";
                case "blue": return dark || shade == "sea" ? "#172554" : light ? "#38BDF8" : shade == "royal" ? "#1E40AF" : "#1D4ED8";
                case "red": return dark ? "#7F1D1D" : shade == "brick" ? "#B23A2E" : "#DC2626";
                case "orange": return light || shade == "signal" ? "#FF6A00" : "#EA580C";
                case "yellow": return "#FACC15";
                case "gold": return "#EAB308";
                case "pink": return "#EC4899";
                case "magenta": return "#C026D3";
                case "purple": case "violet": return "#7C3AED";
                case "teal": case "turquoise": case "petrol": return "#0F766E";
                case "navy": return "#172554";
                case "emerald": return "#059669";
                case "lime": return "#65A30D";
                case "cyan": return "#06B6D4";
                case "burgundy": case "maroon": return "#7F1D1D";
            }
            return "#000000";
        }

        public static List<string> Named(string brief)
        {
            List<string> l = new List<string>();
            foreach (Match m in Regex.Matches(brief ?? "", @"#[0-9a-fA-F]{6}\b")) if (l.Count < 4 && !l.Contains(m.Value)) l.Add(m.Value);
            if (l.Count > 0) return l;
            bool strong = false;
            foreach (string part in Regex.Split(brief ?? "", @"[.;\n!?]"))
            {
                bool about = Regex.IsMatch(part, @"\b(?:colou?rs?|palette|accent|ground|background)\b", RegexOptions.IgnoreCase), pair = Regex.IsMatch(part, @"\b(?:" + Hues + @"|white)\s*(?:and|on|&|\+|/)\s*(?:\w+[ -])?(?:" + Hues + @"|white)\b", RegexOptions.IgnoreCase);
                foreach (Match m in Hue.Matches(part))
                {
                    string shade = m.Groups[1].Value.ToLowerInvariant(), hue = m.Groups[2].Value.ToLowerInvariant();
                    if (!about && !pair && shade.Length == 0 && hue != "navy" || shade == "warm" && hue != "red") continue;
                    if (Regex.IsMatch(part.Substring(0, m.Index), @"\b(?:no|not|never|avoid|without|instead of|rather than|isn't|don't)\b[^,]{0,40}$", RegexOptions.IgnoreCase)) continue;
                    string hex = Hex(shade, hue);
                    if (l.Count < 4 && !l.Contains(hex)) { l.Add(hex); strong |= hue != "black"; }
                }
            }
            if (!strong) l.Clear();
            return l;
        }

        public static string Painted(string plan, string brief)
        {
            if (string.IsNullOrEmpty(plan) || Regex.IsMatch(brief ?? "", @"\b(cream|beige|brown|sand|ochre|sepia|navy|petrol|dark blue|dark green|earthy)\b", RegexOptions.IgnoreCase)) return plan;
            return Regex.Replace(plan, "#([0-9A-Fa-f]{6})(?![0-9A-Za-z])", delegate(Match m)
            {
                if ((brief ?? "").IndexOf(m.Value, StringComparison.OrdinalIgnoreCase) >= 0) return m.Value;
                Color c = Clear(ColorTranslator.FromHtml(m.Value));
                return "#" + (c.ToArgb() & 0xFFFFFF).ToString("X6");
            });
        }

        public static string Muddy(Bitmap b, double least)
        {
            Dictionary<int, int> n = new Dictionary<int, int>();
            int step = Math.Max(1, (int)Math.Sqrt(b.Width * (double)b.Height / 40000)), all = 0;
            for (int y = 2; y < b.Height - 2; y += step) for (int x = 2; x < b.Width - 2; x += step) { int k = b.GetPixel(x, y).ToArgb(), c; n.TryGetValue(k, out c); n[k] = c + 1; all++; }
            List<KeyValuePair<int, int>> bad = new List<KeyValuePair<int, int>>();
            foreach (KeyValuePair<int, int> p in n) if (p.Value > all * least && Kind(Color.FromArgb(p.Key)).Length > 0) bad.Add(p);
            if (bad.Count == 0) return null;
            bad.Sort(delegate(KeyValuePair<int, int> p, KeyValuePair<int, int> q) { return q.Value.CompareTo(p.Value); });
            Color worst = Color.FromArgb(bad[0].Key);
            string kind = Kind(worst), hex = "#" + (worst.ToArgb() & 0xFFFFFF).ToString("X6");
            return (kind == "cream" ? "cream or beige" : kind == "wash" ? "an almost white tint" : "a brownish colour") + " (" + hex + ") covers " + (100 * bad[0].Value / Math.Max(1, all)) + " % of it: people take it for a generated design. Use plain white or black, or a full colour of the subject";
        }
    }

    class WindowLook : AppTool
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [System.Runtime.InteropServices.DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

        public override string Name { get { return "design"; } }
        public override string Description { get { return ""; } }
        public override Dictionary<string, object> Schema { get { return Obj(); } }
        public override string Label(Dictionary<string, object> a) { return ""; }
        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a) { return Look(ctx, S(a, "window"), false); }

        static double Light(Color c)
        {
            Func<double, double> f = delegate(double v) { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); };
            return 0.2126 * f(c.R) + 0.7152 * f(c.G) + 0.0722 * f(c.B);
        }

        static double Ratio(Color a, Color b) { double x = Light(a), y = Light(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }

        static Color Most(Bitmap b, Rectangle r, out Color far)
        {
            Dictionary<int, int> n = new Dictionary<int, int>();
            r.Intersect(new Rectangle(0, 0, b.Width, b.Height));
            far = Color.Black;
            if (r.Width < 2 || r.Height < 2) return Color.Black;
            int step = Math.Max(1, (int)Math.Sqrt(r.Width * r.Height / 5000.0));
            for (int y = r.Top; y < r.Bottom; y += step)
                for (int x = r.Left; x < r.Right; x += step) { int k = b.GetPixel(x, y).ToArgb(), c; n.TryGetValue(k, out c); n[k] = c + 1; }
            int best = 0, top = 0;
            foreach (KeyValuePair<int, int> p in n) if (p.Value > top) { top = p.Value; best = p.Key; }
            Color ground = Color.FromArgb(best);
            double most = 0;
            far = ground;
            foreach (KeyValuePair<int, int> p in n) { Color c = Color.FromArgb(p.Key); double q = Ratio(c, ground); if (q > most && p.Value > 1) { most = q; far = c; } }
            return ground;
        }

        static string Named(AppElement e) { string n = (e.Name.Length > 0 ? e.Name : e.Value).Trim(); return "\"" + (n.Length > 34 ? n.Substring(0, 32) + "\u2026" : n) + "\""; }

        public ToolOutcome Look(ToolContext ctx, string title, bool asked)
        {
            string err;
            AppWindow w = Find(ctx, Json.O("window", title), out err);
            if (w == null) return ToolOutcome.Fail(err + " Name the program by the path of its .exe in the app tool first; that starts it.");
            string g = Gate(ctx, w, false);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = g.StartsWith("The user", StringComparison.Ordinal); return d; }
            AppControl.Unminimize(w, ctx.Ct);
            for (int i = 0; i < 40 && !ctx.Ct.IsCancelled && AppControl.Hung(w); i++) ctx.Ct.Sleep(250);
            Bitmap shot = AppControl.Capture(w);
            if (shot == null) return ToolOutcome.Fail("the window did not respond to the screenshot (the program may be busy or frozen)");
            Rectangle at = w.Rect, inner = AppControl.Visible(w);
            if (inner.Size != shot.Size && new Rectangle(Point.Empty, shot.Size).Contains(inner))
            {
                Bitmap cut = shot.Clone(inner, shot.PixelFormat);
                shot.Dispose();
                shot = cut;
                at = new Rectangle(at.X + inner.X, at.Y + inner.Y, inner.Width, inner.Height);
            }
            using (shot)
            {
                bool whole;
                List<AppElement> all = AppControl.Elements(w, 400, ctx.Ct, out whole);
                double s = 1;
                try { s = Math.Max(1, GetDpiForWindow(w.Hwnd) / 96.0); } catch (EntryPointNotFoundException) { }
                List<string> fix = new List<string>(), also = new List<string>(), weak = new List<string>(), small = new List<string>(), mute = new List<string>();
                try
                {
                    uint mx, my;
                    if (GetDpiForMonitor(MonitorFromWindow(w.Hwnd, 2), 0, out mx, out my) == 0 && mx > GetDpiForWindow(w.Hwnd) + 4)
                        fix.Add("Windows blurs it on this screen (" + Math.Round(mx / 0.96) + " % scaling): make the program per-monitor DPI aware");
                }
                catch (Exception) { }
                Color far, body = Most(shot, new Rectangle(shot.Width / 12, shot.Height / 4, shot.Width * 5 / 6, shot.Height * 2 / 3), out far), bar = Most(shot, new Rectangle(shot.Width / 3, 6, shot.Width / 4, (int)(18 * s)), out far);
                if (body.ToArgb() == Color.FromArgb(240, 240, 240).ToArgb()) fix.Add("it still has the grey of an untouched Windows form: give it its own ground, light and dark");
                if (Light(body) < 0.08 && Light(bar) > 0.5) fix.Add("a light title bar sits on a dark window (DwmSetWindowAttribute 20 makes it dark)");
                string muddy = asked ? null : Shades.Muddy(shot, 0.07);
                if (muddy != null) fix.Add(muddy);
                List<WordLine> words = new List<WordLine>();
                HashSet<string> had = new HashSet<string>();
                foreach (AppElement e in all)
                {
                    Rectangle r = new Rectangle(e.Rect.X - at.X, e.Rect.Y - at.Y, e.Rect.Width, e.Rect.Height);
                    bool button = e.Role == 43 || e.Role == 44 || e.Role == 45 || e.Role == 30 || e.Role == 37, caption = r.Top < 32 * s && r.Height < 40 * s && (e.Role == 43 || e.Role == 1);
                    if (r.Width <= 0 || r.Height <= 0 || caption || r.Bottom < 0 || r.Top > shot.Height) continue;
                    string n = e.Name.Trim();
                    if (n.Length > 1 && had.Add(n)) words.Add(new WordLine(e.Role == 43 ? "button" : "text", n));
                    if (button && n.Length == 0) mute.Add("a control at " + r.X + ", " + r.Y);
                    if (button && e.Role != 30 && Math.Min(r.Width, r.Height) < 22 * s && small.Count < 5) small.Add(Named(e) + " " + Math.Round(r.Width / s) + " x " + Math.Round(r.Height / s));
                    if ((e.Role == 41 || e.Role == 43 || e.Role == 34) && n.Length > 2 && r.Height > 8 && r.Height < 90 * s && r.Width > 12 && (e.State & 1) == 0)
                    {
                        Color ground = Most(shot, r, out far);
                        double q = Ratio(ground, far);
                        bool drawn = e.Role == 43 && r.Width < 48 * s && r.Height < 48 * s && n.Length * 5 * s > r.Width;
                        if (q > 1.05 && q < (drawn ? 1.9 : 4.2) && weak.Count < 5) weak.Add(Named(e) + " " + q.ToString("0.#", CultureInfo.InvariantCulture) + ":1");
                    }
                }
                List<string> glued = new List<string>();
                foreach (WordLine l in words) if (glued.Count < 3 && l.Text.Length < 120 && System.Text.RegularExpressions.Regex.IsMatch(l.Text, @"\S\s+[\u00B7\u2022|]\s+\S|[^\d\s]\s+[\u2013\u2014]\s+[^\d\s]")) glued.Add("\"" + l.Text + "\"");
                if (glued.Count > 0) also.Add("scraps glued together with dots, bars or dashes, a sign of generated designs: " + string.Join(", ", glued.ToArray()) + ". Write a short sentence, or give each its own place");
                if (weak.Count > 0) fix.Add("text too weak on its ground, 4.5:1 is needed: " + string.Join(", ", weak.ToArray()));
                if (small.Count > 0) also.Add("small to hit (24 px and more): " + string.Join(", ", small.ToArray()));
                if (mute.Count > 0) also.Add(mute.Count + " controls say nothing to a screen reader: give them a name, like " + mute[0]);
                string name = w.Title.Length > 0 ? w.Title : w.Process, key = "window " + name;
                bool draft = !DesignTool.Shown(ctx, "Checked the window \"" + name);
                StringBuilder sb = new StringBuilder("Checked the window \"" + name + "\", " + Math.Round(shot.Width / s) + " x " + Math.Round(shot.Height / s) + ".\n");
                sb.Append(fix.Count == 0 ? "The checks found nothing that has to be fixed.\n" : "Fix first:\n- " + string.Join("\n- ", fix.ToArray()) + "\n");
                if (also.Count > 0) sb.Append("Also:\n- ").Append(string.Join("\n- ", also.ToArray())).Append('\n');
                List<ImageData> shown = new List<ImageData> { ImageTools.Encode(shot, 1560) };
                string exe = AppControl.ExePath(w.Pid);
                if (exe != null && AgentPaths.IsInside(exe, ctx.Workspace))
                    using (MemoryStream png = new MemoryStream()) { shot.Save(png, ImageFormat.Png); ctx.Session.KeepLook(exe, png.ToArray()); }
                sb.Append(DesignTool.Eyes(ctx, key, "program window", words, true, "The picture: the program's window as it opens.", shown, null, draft));
                ToolOutcome o = ToolOutcome.Ok(sb.ToString(), fix.Count == 0 ? "No problems found" : fix.Count + (fix.Count == 1 ? " thing to fix" : " things to fix"));
                o.Untrusted = !OwnWork(ctx, w);
                if (ctx.Cfg.Vision) o.Images = shown;
                return o;
            }
        }
    }
}
