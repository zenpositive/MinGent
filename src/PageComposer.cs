using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class SavedFace
    {
        public string Name, Stretch = "", Sheet;
        public readonly List<int> Weights = new List<int>();

        public int Heavy { get { int n = 0; foreach (int w in Weights) n = Math.Max(n, w); return n == 0 ? 700 : n; } }

        public int Plain
        {
            get
            {
                int best = 0;
                foreach (int w in Weights) if (best == 0 || Math.Abs(w - 400) < Math.Abs(best - 400)) best = w;
                return best == 0 ? 400 : best;
            }
        }
    }

    sealed class SavedPicture { public string File, Shows; public FoundPicture From; public bool Told; }

    sealed class PageLayout { public string Name, Vars, Css, Html, Js = "", Id = "", Entry = "", Nav = "", Kind = "", Code, Used, Skin, Part, Page; public List<object> Badge; public double Score; }

    sealed class PagePlan
    {
        public readonly List<PageLayout> Layouts = new List<PageLayout>();
        public string File, Picture, Model, Paint, Fonts, Name, Headline, Line, Lang, Accent, OnAccent, Screen, Look, Sign, About, Tone = "loud", Typed = "";
        public bool Echo;
        public byte[] Letters;
        public List<object> Links;
        public List<object> Facts;
        public bool Calm { get { return Tone != "loud"; } }
        public byte[] Front;
        public bool Invented, Screened;
        public PaperSize Paper;
        public List<object> Groups, Colours;
        public int Pages = 1;
    }

    sealed class PaperSize
    {
        public double W, H;
        public string Unit = "px";
        public bool Slide;

        public double Px { get { return Unit == "mm" ? 96 / 25.4 : Unit == "in" ? 96 : 1; } }
        public string Css(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture) + Unit; }

        static readonly string[] Named = { "a2 420 594 mm", "a3 297 420 mm", "a4 210 297 mm", "a5 148 210 mm", "a6 105 148 mm", "letter 8.5 11 in", "tabloid 11 17 in", "square 1080 1080 px", "post 1080 1350 px", "portrait 1080 1350 px", "story 1080 1920 px", "thumbnail 1280 720 px", "banner 1500 500 px", "link 1200 630 px" };

        public static string In(string text)
        {
            Match m = Regex.Match(text ?? "", @"\b(a[2-6]|letter|tabloid)( landscape)?\b|\b\d{2,4} ?(mm|cm|in|px)? ?[x\u00d7] ?\d{2,4} ?(mm|cm|in|px)?\b|\b(story|square|thumbnail|banner)\b|\b(instagram|social) (post|picture)\b", RegexOptions.IgnoreCase);
            return !m.Success ? "A3" : m.Groups[6].Success ? "post" : m.Value;
        }

        public static PaperSize Read(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0) return null;
            if (Regex.IsMatch(s, @"\b(slides?|deck|presentation|16 ?[:x\u00d7/] ?9)\b")) return new PaperSize { W = 1280, H = 720, Slide = true };
            PaperSize p = null;
            Match m = Regex.Match(s, @"(\d+(?:[.,]\d+)?)\s*(mm|cm|in|px)?\s*[x\u00d7*]\s*(\d+(?:[.,]\d+)?)\s*(mm|cm|in|px)?");
            if (m.Success)
            {
                p = new PaperSize { W = double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture), H = double.Parse(m.Groups[3].Value.Replace(',', '.'), CultureInfo.InvariantCulture) };
                string u = m.Groups[4].Success ? m.Groups[4].Value : m.Groups[2].Success ? m.Groups[2].Value : p.W < 600 && p.H < 900 ? "mm" : "px";
                if (u == "cm") { p.W *= 10; p.H *= 10; u = "mm"; }
                p.Unit = u;
            }
            else
                foreach (string n in Named)
                {
                    string[] q = n.Split(' ');
                    if (!Regex.IsMatch(s, @"\b" + q[0] + @"\b")) continue;
                    p = new PaperSize { W = double.Parse(q[1], CultureInfo.InvariantCulture), H = double.Parse(q[2], CultureInfo.InvariantCulture), Unit = q[3] };
                    break;
                }
            if (p == null) p = new PaperSize { W = 297, H = 420, Unit = "mm" };
            if (Regex.IsMatch(s, @"\b(landscape|horizontal)\b") && p.H > p.W) { double t = p.W; p.W = p.H; p.H = t; }
            return p.W * p.Px < 60 || p.H * p.Px < 60 || p.W * p.Px > 9000 || p.H * p.Px > 9000 ? null : p;
        }
    }

    static class SheetList
    {
        static readonly string[] Known = { "vegan|V|vegan", "vegetarian|VG|vegetarian", "gluten|G|gluten free", "lactose|L|lactose free", "milk|M|milk free", "dairy|M|dairy free", "nut|N|contains nuts", "organic|O|organic", "new|NEW|new" };

        public static List<object> Read(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            List<object> groups = new List<object>(), items = null;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string l = raw.Trim().TrimStart('-', '*').Trim();
                if (l.Length == 0) continue;
                string[] p = l.Split('|');
                if (l.StartsWith("#", StringComparison.Ordinal) || p.Length == 1 && l.EndsWith(":", StringComparison.Ordinal))
                {
                    items = new List<object>();
                    groups.Add(Json.O("title", l.Trim('#', ':', ' '), "items", items));
                    continue;
                }
                if (items == null) { items = new List<object>(); groups.Add(Json.O("title", "", "items", items)); }
                if (l.StartsWith(">", StringComparison.Ordinal) && items.Count > 0)
                {
                    Dictionary<string, object> last = (Dictionary<string, object>)items[items.Count - 1];
                    if (!last.ContainsKey("body")) last["body"] = new List<object>();
                    ((List<object>)last["body"]).Add(l.TrimStart('>', ' '));
                    continue;
                }
                Dictionary<string, object> it = Json.O("name", p[0].Trim(), "price", p.Length > 1 ? p[1].Trim() : "", "note", p.Length > 2 ? p[2].Trim() : "", "cells", new List<object>(Array.ConvertAll(p, delegate(string x) { return (object)x.Trim(); })));
                List<object> marks = new List<object>();
                if (p.Length > 3)
                    foreach (string m in p[3].Split(',', ';'))
                    {
                        string t = m.Trim().ToLowerInvariant();
                        Match hot = Regex.Match(t, @"^(?:hot|chill?i(?:es)?|spicy)\D*(\d)?|^(\d)\D*(?:hot|chill?i)");
                        if (hot.Success) { int n; it["hot"] = (double)(int.TryParse(hot.Groups[1].Success ? hot.Groups[1].Value : hot.Groups[2].Value, out n) ? Math.Max(0, Math.Min(3, n)) : 1); continue; }
                        if (t.Length == 0) continue;
                        string known = Array.Find(Known, delegate(string k) { return t.Contains(k.Split('|')[0]); });
                        marks.Add(known != null ? new List<object> { known.Split('|')[1], known.Split('|')[2] } : new List<object> { t.Substring(0, 1).ToUpperInvariant(), t });
                    }
                it["marks"] = marks;
                if (p[0].Trim().Length > 0) items.Add(it);
            }
            groups.RemoveAll(delegate(object g) { return Json.List(g, "items").Count == 0; });
            return groups.Count == 0 ? null : groups;
        }
    }

    static partial class PageComposer
    {
        internal const string Quiet = "<script>{const m=matchMedia;matchMedia=q=>/reduced-motion/.test(q)?{matches:/reduce\\)/.test(q),addEventListener(){}}:m.call(window,q);}</script>";
        const string PictureMark = "@picture@", FrontMark = "@front@";
        const int Wide = 1440, High = 900, Phone = 390, PhoneHigh = 844;

        static string S(object o, string k)
        {
            object v = Json.Get(o, k);
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (v == null && d != null) foreach (KeyValuePair<string, object> e in d) if (e.Key.StartsWith(k, StringComparison.OrdinalIgnoreCase) || (k.Length > 4 && e.Key.EndsWith(k, StringComparison.OrdinalIgnoreCase))) { v = e.Value; break; }
            List<object> l = v as List<object>;
            if (l != null) return string.Join(", ", l.ConvertAll(delegate(object x) { return Convert.ToString(x, CultureInfo.InvariantCulture); }).ToArray());
            string s = v == null || v is Dictionary<string, object> ? "" : Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
            return s != "X" && Filler.IsMatch(s) ? "" : s;
        }

        static readonly Regex Filler = new Regex(@"^(?:x{1,3}|unused|none|null|n/?a|undefined|string|placeholder|not used|tbd|todo|[-.\u2026]+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static ToolOutcome Run(ToolContext ctx, object want, string path, string parts)
        {
            PagePlan plan = ctx.Session.Plan;
            int layout;
            int.TryParse(S(want, "layout"), NumberStyles.Integer, CultureInfo.InvariantCulture, out layout);
            if (layout > 0 && S(want, "headline").Length == 0)
            {
                if (ctx.Session.WindowPlan != null && (plan == null || (path ?? "").Trim().EndsWith(".cs", StringComparison.OrdinalIgnoreCase))) return PageComposer.OtherLook(ctx, ctx.Session.WindowPlan, layout);
                if (plan == null) return ToolOutcome.Fail("There are no layouts yet. Send headline, name, line, button and fonts first.");
                if (layout > plan.Layouts.Count) return ToolOutcome.Fail("There is no layout " + layout + ". The sheet has 1 to " + plan.Layouts.Count + ".");
                if (plan.Screen == null) return Write(ctx, plan, layout - 1, path, parts, null, null);
                if (plan.File == null || !File.Exists(plan.File)) return ToolOutcome.Fail("There is no page yet that could take this look. Send screen, headline and list first.");
                if (plan.Layouts[layout - 1].Kind != plan.Screen) return ToolOutcome.Fail("Layout " + layout + " is a " + plan.Layouts[layout - 1].Kind + " screen and the page is a " + plan.Screen + ". For that one send the call again with screen: " + plan.Layouts[layout - 1].Kind + " and another path.");
                return Built(ctx, plan, layout - 1, plan.File, File.ReadAllText(plan.File), null, null);
            }
            string screen = S(want, "screen");
            if (screen.Length > 0) return Interface(ctx, want, screen, path);
            if (plan != null && plan.Screen != null) plan = null;
            string headline = S(want, "headline").TrimEnd('.'), line = S(want, "line"), button = S(want, "button"), name = S(want, "name");
            PaperSize paper = PaperSize.Read(S(want, "format"));
            if (paper != null && headline.Length == 0) return ToolOutcome.Fail("headline is missing: one to seven words, set huge.");
            string tone = Tone(S(want, "look"));
            if (paper == null && headline.Length == 0) return ToolOutcome.Fail("headline is missing: a few words that say what it is.");
            if (paper == null && tone == null)
            {
                Dictionary<string, object> mild = want as Dictionary<string, object>;
                if (mild == null) return ToolOutcome.Fail("look is missing: loud, plain or quiet.");
                mild = new Dictionary<string, object>(mild);
                mild["look"] = "plain";
                ToolOutcome made0 = Run(ctx, mild, path, parts);
                if (!made0.Error) made0.Text += "\nlook wasn't given, so this is plain: a title of normal size and what people need at once. Send the call again with look loud (one picture or huge letters fill the first screen) or quiet (for reading) if that suits the subject better.";
                return made0;
            }
            bool calm = paper == null && tone != "loud";
            List<object> groups = paper != null && !paper.Slide || calm ? SheetList.Read(Lines(want, "list")) : null;
            int pages;
            if (!int.TryParse(Regex.Match(S(want, "pages"), @"\d+").Value, out pages) || pages < 1) pages = 1;
            if (calm ? headline.Length > 110 : headline.Split(' ').Length > 9 || headline.Length > 64) return ToolOutcome.Fail(calm ? "The headline is too long. Say what it is in one short line, the rest goes into line." : "The headline is too long to be set large. Say what it is in at most seven words, the rest goes into line.");
            if (paper == null && Regex.IsMatch(line, @"\b(?:below|scroll(?: down)?|(?:on )?this (?:page|site|website)|further down|see more|read on|here you(?:'ll| will)? find)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return ToolOutcome.Fail("line talks about the page itself. Say the facts instead: what exactly, where, when, how much.");
            string pic = S(want, "picture"), full = null;
            List<object> colours = new List<object>();
            foreach (Match m in Regex.Matches(S(want, "colours") + " " + S(want, "colors"), @"#[0-9a-fA-F]{6}\b")) if (colours.Count < 4) colours.Add(m.Value);
            if (colours.Count == 0) foreach (string h in Shades.Named(S(want, "brief").Length > 0 ? S(want, "brief") : ctx.Session.DesignBrief)) colours.Add(h);
            bool bare = Regex.IsMatch(pic, @"^(no|none|without|-|no picture|no photo(graph)?)$", RegexOptions.IgnoreCase);
            if (pic.Length == 0 || bare)
            {
                if (!bare && ctx.Session.Taken.Count > 0) full = ctx.Session.Lead ?? ctx.Session.Taken[ctx.Session.Taken.Count - 1].File;
            }
            else
            {
                string err;
                full = AgentPaths.Resolve(pic, ctx.Workspace, out err);
                if (full == null) return ToolOutcome.Fail(err);
                string deny = ctx.CheckRead(full);
                if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
            }
            if (full != null && !File.Exists(full)) return ToolOutcome.Fail("picture not found: " + full);
            bool screened = full != null && Regex.IsMatch(full, @"\.html?$", RegexOptions.IgnoreCase);
            if (ctx.Session.Faces.Count == 0) return ToolOutcome.Fail("Choose the typefaces first: send the same call together with fonts that suit this subject, written like these: " + DesignGuide.Pairs(calm) + ". The first one is for headlines, the second for text.");
            BrowserPane pane = ctx.Browser as BrowserPane;
            if (pane != null && pane.Available) pane = pane.Backstage;
            if (pane == null || !pane.Available) return ToolOutcome.Fail("The built-in browser is not available on this PC, so the first screen can't be worked out here. Build it from the parts base and page.");
            List<object> facts = calm ? Facts(want) : null;
            List<string> twice = new List<string>();
            bool echo = false;
            if (calm)
            {
                Action<string> drop = delegate(string said)
                {
                    HashSet<string> there = new HashSet<string>(Kernels(said));
                    facts.RemoveAll(delegate(object x)
                    {
                        List<string> k = Kernels(Json.Str(x, "value"));
                        if (k.Count == 0 || !k.TrueForAll(delegate(string w) { return there.Contains(w); })) return false;
                        twice.Add(Json.Str(x, "label"));
                        return true;
                    });
                };
                drop(headline + " " + name);
                echo = Echoes(line, headline, facts);
                if (!echo) drop(headline + " " + name + " " + line);
                if (tone == "plain" && facts.Count == 0 && groups == null && full == null && ctx.Session.Nudged.Add("beside"))
                    return ToolOutcome.Fail((twice.Count > 0 ? "The facts (" + string.Join(", ", twice.ToArray()) + ") only say again what the headline and the line say, so nothing stands beside the headline and half of the first screen would be empty." : "Nothing stands beside the headline, so half of the first screen would be empty.") +
                        " Send the same call again with facts: three to five things people ask first and the headline doesn't say, one per line as label | value | icon (open, price from, how long it takes, what is included, how to begin; a [gap] for what you don't know), or with list: what there is to choose from, or what is on.");
            }
            string model = PageModels.Is(full) ? full : null;
            if (model != null) full = null;
            PagePlan made = new PagePlan { Model = model, Echo = echo, Facts = facts, Tone = calm ? tone : "loud", Sign = S(want, "sign"), About = S(want, "alt"), Picture = full, Name = name.Length > 0 ? name : headline, Headline = headline, Line = line, Lang = S(want, "lang"), Paper = paper, Groups = groups, Pages = groups == null ? 1 : Math.Min(6, pages) };
            string temp = Path.Combine(Path.GetTempPath(), "mingent-design-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            try
            {
                Directory.CreateDirectory(temp);
                foreach (string old in Directory.GetDirectories(Path.GetTempPath(), "mingent-design-*")) if (old != temp && Directory.GetCreationTimeUtc(old) < DateTime.UtcNow.AddHours(-6)) try { Directory.Delete(old, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                if (screened)
                {
                    string none, words = headline + " " + line + " " + (ctx.Session.DesignBrief ?? ""), shown = Shown(ctx, pane, full, temp, Regex.IsMatch(words, @"\b(?:phone|mobile|ios|iphone|android|puhelin\w*|mobiili\w*|telefon\w*|mobil\w*|handy\w*|m\u00f3vil\w*|cellulare|telem\u00f3vel)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), out none);
                    if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                    if (shown == null) return ToolOutcome.Fail(none);
                    made.Picture = shown;
                    made.Screened = true;
                }
                if (model != null)
                {
                    string none, dir = Path.Combine(Path.GetTempPath(), "mingent-design-" + Guid.NewGuid().ToString("N").Substring(0, 12));
                    made.Paint = "#b9bdc3";
                    foreach (string c in colours.ConvertAll(delegate(object x) { return (string)x; })) { Color k = ColorTranslator.FromHtml(c); if (Math.Max(k.R, Math.Max(k.G, k.B)) - Math.Min(k.R, Math.Min(k.G, k.B)) > 50) { made.Paint = c; break; } }
                    Directory.CreateDirectory(dir);
                    if (ctx.Ui != null) ctx.Ui.Phase("Looking at " + Path.GetFileName(model));
                    made.Picture = PageModels.Still(pane, model, made.Paint, dir, ctx.Ct, out none);
                    if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                    if (made.Picture == null) return ToolOutcome.Fail(none);
                }
                ImageData sheet;
                int pick;
                string said, bad = Compose(ctx, pane, made, want, button, colours, temp, out sheet, out pick, out said);
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                if (bad != null) return ToolOutcome.Fail(bad);
                if (plan != null && string.IsNullOrEmpty(path) && (plan.Paper == null) == (paper == null) && (paper == null || paper.Slide == plan.Paper.Slide)) made.File = plan.File;
                ctx.Session.Plan = made;
                if (pick < 0)
                {
                    if (!string.IsNullOrEmpty(path) && made.File == null) { string wrong; made.File = AgentPaths.Resolve(path, ctx.Workspace, out wrong); }
                    ToolOutcome no = ToolOutcome.Ok("None of the layouts works" + (made.Picture == null ? "" : " with this picture") + ", says a second designer who saw them: " + said + "\nTake " + (made.Picture == null ? "a" : "another") + " picture and send the call again" + (made.Layouts.Count > 0 ? ", or choose one from the sheet with {\"layout\": N}." : "."), "No layout is good enough" + (made.Picture == null ? "" : " with this picture"));
                    if (ctx.Cfg.Vision && sheet != null) no.Images = new List<ImageData> { sheet };
                    return no;
                }
                return Write(ctx, made, pick, path, parts, sheet, said);
            }
            catch (IOException e) { return ToolOutcome.Fail(e.Message); }
        }

        static string Shown(ToolContext ctx, BrowserPane pane, string page, string temp, bool phone, out string trouble)
        {
            int w = phone ? 390 : 1280, h = phone ? 844 : 800;
            double by = phone ? 2.6 : 1.5;
            string html = File.ReadAllText(page), extra = "<base href=\"" + new Uri(page).AbsoluteUri + "\"><style>::-webkit-scrollbar { display: none; }</style>";
            int head = html.IndexOf("<head>", StringComparison.OrdinalIgnoreCase);
            File.WriteAllText(Path.Combine(temp, "app.html"), head < 0 ? extra + html : html.Insert(head + 6, extra));
            File.WriteAllText(Path.Combine(temp, "shot.html"), "<!doctype html><body style=\"margin:0;overflow:hidden\"><iframe src=\"app.html\" style=\"border:0;width:" + w + "px;height:" + h + "px;transform:scale(" + N(by) + ");transform-origin:0 0\"></iframe>");
            object found;
            Bitmap shot;
            trouble = pane.Work(Path.Combine(temp, "shot.html"), (int)(w * by), (int)(h * by), "new Promise(r=>setTimeout(()=>r(1),1800))", true, ctx.Ct, out found, out shot);
            if (trouble == null && shot == null) trouble = "the screen could not be pictured";
            if (trouble != null) return null;
            using (shot)
            {
                ToolOutcome fail;
                string file = FileJobTool.Output(ctx, Path.Combine("img", Path.GetFileNameWithoutExtension(page) + "-screen.png"), null, out fail);
                if (file == null) { trouble = fail.Text; return null; }
                shot.Save(file, ImageFormat.Png);
                ctx.Changes.Part(file, true);
                return file;
            }
        }

        internal static bool Screenshot(Bitmap b)
        {
            int same = 0, all = 0;
            for (int y = 4; y < b.Height; y += Math.Max(1, b.Height / 60))
                for (int x = 1; x < b.Width; x += Math.Max(1, b.Width / 160)) { all++; if (b.GetPixel(x, y) == b.GetPixel(x - 1, y)) same++; }
            return all > 0 && same > all * 0.62;
        }

        static string Compose(ToolContext ctx, BrowserPane pane, PagePlan plan, object want, string button, List<object> colours, string temp, out ImageData sheet, out int pick, out string said)
        {
            sheet = null;
            pick = 0;
            said = null;
            Dictionary<string, object> spec = Json.O("headline", plan.Headline, "word", plan.Name, "name", plan.Name, "line", plan.Echo ? "" : plan.Line, "button", button, "links", Links(want), "alt", S(want, "alt").Length > 0 ? S(want, "alt") : About(ctx, plan), "seed", Seed(plan.Name + plan.Headline));
            if (colours.Count > 0) spec["colours"] = colours;
            spec["free"] = ctx.Session.Wished;
            if (plan.Paper != null) spec["format"] = Json.O("w", plan.Paper.W, "h", plan.Paper.H, "slide", plan.Paper.Slide, "unit", plan.Paper.Unit, "px", plan.Paper.Px);
            if (plan.Groups != null) { spec["groups"] = plan.Groups; spec["pages"] = plan.Pages; }
            if (plan.Calm)
            {
                string second = S(want, "second");
                spec["tone"] = plan.Tone;
                spec["facts"] = plan.Facts;
                spec["second"] = second;
                spec["secondIcon"] = Regex.IsMatch(second, @"^[+\d][\d\s()-]{5,}$") ? PageIcons.Draw("phone") : second.IndexOf('@') > 0 ? PageIcons.Draw("mail") : "";
                spec["symbol"] = plan.Sign.Length > 0 && Seed(plan.Name) % 2 == 1 ? PageIcons.Draw(plan.Sign) : "";
                foreach (object g in plan.Groups ?? new List<object>())
                    foreach (object o in Json.List(g, "items"))
                    {
                        List<object> cells = Json.List(o, "cells");
                        Dictionary<string, object> it = (Dictionary<string, object>)o;
                        it["d"] = cells != null && cells.Count > 3 ? PageIcons.Draw(Convert.ToString(cells[3], CultureInfo.InvariantCulture)) : "";
                    }
            }
            int w, h;
            string frontFile = null;
            if (plan.Picture != null) using (Bitmap pic = Load(plan.Picture))
            {
                if (pic == null) return "the picture can't be read: " + plan.Picture;
                w = pic.Width;
                h = pic.Height;
                if (w < 700 || h < 500) return "the picture is too small for a first screen (" + w + " x " + h + "). Take one that is at least 1400 wide.";
                bool screen = plan.Model == null && (plan.Screened || Screenshot(pic));
                spec["picture"] = Json.O("src", PictureMark, "w", w, "h", h, "small", Small(pic, ImageFormat.Jpeg));
                if (screen) spec["shot"] = Json.O("src", PictureMark, "w", w, "h", h);
                double[] box = screen || plan.Model != null ? null : SecondLook.Box(ctx, ImageTools.Encode(pic, 1024));
                if (ctx.Ct.IsCancelled) return "Stopped.";
                if (box != null)
                    using (Bitmap front = Copy(pic, 1920))
                    {
                        double share;
                        if (Workspace.Cutout.Best(front, box[0], box[1], box[2], box[3], delegate(string phase) { if (ctx.Ui != null) ctx.Ui.Phase(phase); }, ctx.Ct, out share) == null && share > 0.01 && share < 0.8)
                        {
                            frontFile = Path.Combine(temp, "front.png");
                            front.Save(frontFile, ImageFormat.Png);
                            plan.Front = File.ReadAllBytes(frontFile);
                            spec["front"] = Json.O("src", FrontMark, "small", Small(front, ImageFormat.Png));
                        }
                    }
            }
            SavedFace head = ctx.Session.Faces[0], text = ctx.Session.Faces.Find(delegate(SavedFace x) { return x != head && (ctx.Session.Wished || !Coded.IsMatch(x.Name)); }) ?? head, typed = ctx.Session.Wished || text != head ? null : ctx.Session.Faces.Find(delegate(SavedFace x) { return x != head; });
            plan.Typed = typed == null ? "" : "\n" + typed.Name + " is a typewriter face, made for code, so the texts and figures stand in " + head.Name + ".";
            plan.Fonts = head.Sheet;
            Dictionary<string, object> hf = Json.O("family", head.Name, "weight", head.Heavy);
            if (head.Stretch.Length > 0) hf["stretch"] = head.Stretch;
            spec["head"] = hf;
            spec["text"] = Json.O("family", text.Name, "weight", text.Plain);
            string links = Styles(ctx), host = Path.Combine(temp, "host.html");
            File.WriteAllText(host, "<!doctype html><meta charset=\"utf-8\">" + links + "<body>");
            if (ctx.Ui != null) ctx.Ui.Phase("Working out the first screen from the picture");
            object found;
            Bitmap shot;
            string err = pane.Work(host, 1200, 800, "(async()=>{" + ComposeScript.Code + "\nreturn await " + (plan.Calm ? "plainly(" : "openings(") + Json.Write(spec) + ");})()", false, ctx.Ct, out found, out shot);
            if (err != null) return err;
            foreach (object o in Json.List(found, "list") ?? new List<object>())
                plan.Layouts.Add(new PageLayout { Name = Json.Str(o, "name") ?? "", Vars = Json.Str(o, "vars") ?? "", Css = Json.Str(o, "css") ?? "", Html = Json.Str(o, "html") ?? "", Score = Json.Num(o, "score") });
            if (plan.Layouts.Count == 0 && plan.Groups != null) return "the list doesn't fit on " + plan.Pages + (plan.Pages == 1 ? " page" : " pages") + " in a size people can read. Send pages: " + (plan.Pages + 1) + ", a larger format, or shorter notes.";
            if (plan.Layouts.Count == 0) return "no layout fits this picture and headline. Try a shorter headline, or a picture with one clear subject or a calm part.";
            object tones = Json.Get(found, "about", "colours");
            plan.Accent = Json.Str(tones, "accent") ?? "#333";
            plan.OnAccent = Json.Str(tones, "onAccent") ?? "#fff";
            string html, css, js, picUrl = plan.Picture == null ? "" : new Uri(plan.Picture).AbsoluteUri, frontUrl = frontFile == null ? "" : new Uri(frontFile).AbsoluteUri;
            DesignParts.Piece("base", out html, out css, out js);
            string size = plan.Paper == null ? "" : "*, ::before, ::after { box-sizing: border-box; margin: 0; } body { font: var(--text); } .sheet, .slide { position: relative; overflow: hidden; width: " + plan.Paper.Css(plan.Paper.W) + "; height: " + plan.Paper.Css(plan.Paper.H) + "; background: var(--ground); color: var(--ink); }\n" + (plan.Pages > 1 ? "body { display: flex; gap: 12px; width: max-content; background: #74787e; } .sheet { flex: none; } " : "");
            for (int i = 0; i < plan.Layouts.Count; i++)
            {
                PageLayout l = plan.Layouts[i];
                File.WriteAllText(Path.Combine(temp, (i + 1) + ".html"), "<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" + links + "<style>" + (plan.Paper == null ? Based(css, l.Vars) : l.Vars + "\n" + size) + l.Css +
                    "*, ::before, ::after { animation: none !important; } ::-webkit-scrollbar { display: none; }</style>" + Quiet + "<body>" + l.Html.Replace(PictureMark, picUrl).Replace(FrontMark, frontUrl));
            }
            int down;
            File.WriteAllText(Path.Combine(temp, "sheet.html"), plan.Paper == null ? Sheet(plan.Layouts.Count, out down) : Sheet(plan.Layouts.Count, plan.Paper, plan.Pages, out down));
            err = pane.Work(Path.Combine(temp, "sheet.html"), 1560, down, "document.fonts.ready.then(()=>new Promise(r=>setTimeout(()=>r(1),450)))", true, ctx.Ct, out found, out shot);
            if (err != null) return err;
            if (shot == null) return "the layouts could not be drawn";
            using (shot) sheet = ImageTools.Encode(shot, 1560);
            int top = 0;
            for (int i = 1; i < plan.Layouts.Count; i++) if (plan.Layouts[i].Score > plan.Layouts[top].Score) top = i;
            double best = plan.Layouts[top].Score, next = 0;
            string own = plan.Layouts[top].Name.Split(',')[0];
            for (int i = 0; i < plan.Layouts.Count; i++) if (plan.Layouts[i].Name.Split(',')[0] != own) next = Math.Max(next, plan.Layouts[i].Score);
            if (plan.Paper == null && !plan.Calm && plan.Picture != null && best >= 3.2 && best - next >= 0.35) { pick = top; return null; }
            pick = SecondLook.Choose(ctx, sheet, plan.Layouts.Count, plan.Paper == null ? "The sheet shows the same first screen of a website in " + plan.Layouts.Count + " layouts, numbered, each on a computer and beside it on a phone." : plan.Groups != null ? "The sheet shows the same printed list (" + plan.Headline + ") in " + plan.Layouts.Count + " layouts, numbered" + (plan.Pages > 1 ? ", with its pages side by side" : "") + ". Every name and price has to be found and read at once." : "The sheet shows the same " + (plan.Paper.Slide ? "title slide of a presentation" : "poster or post") + " in " + plan.Layouts.Count + " layouts, numbered.", out said) - 1;
            if (plan.Paper == null && !plan.Calm && plan.Picture != null && pick >= 0 && plan.Layouts[pick].Score < best - 0.6) { pick = top; said = null; }
            return null;
        }

        static string Sheet(int count, out int down)
        {
            const int Gap = 20, Head = 30, Total = 1560;
            double s = (Total - Gap) / 2.0 / (Wide + 24 + Phone * (High / (double)PhoneHigh)), high = High * s, ps = high / PhoneHigh;
            down = (int)Math.Ceiling((count + 1) / 2 * (high + Head + 14));
            StringBuilder sb = new StringBuilder("<!doctype html><meta charset=\"utf-8\"><style>body{margin:0;background:#74787e;position:relative;height:" + down + "px;overflow:hidden}iframe{position:absolute;border:0;transform-origin:0 0;background:#fff}b{position:absolute;font:700 20px 'Segoe UI',sans-serif;color:#fff}</style>");
            for (int i = 0; i < count; i++)
            {
                double x = i % 2 * ((Total - Gap) / 2.0 + Gap), y = i / 2 * (high + Head + 14) + Head;
                sb.Append("<b style=\"left:").Append(N(x + 2)).Append("px;top:").Append(N(y - Head + 1)).Append("px\">").Append(i + 1).Append("</b>");
                sb.Append("<iframe src=\"").Append(i + 1).Append(".html\" width=\"").Append(Wide).Append("\" height=\"").Append(High).Append("\" style=\"left:").Append(N(x)).Append("px;top:").Append(N(y)).Append("px;transform:scale(").Append(N(s)).Append(")\"></iframe>");
                sb.Append("<iframe src=\"").Append(i + 1).Append(".html\" width=\"").Append(Phone).Append("\" height=\"").Append(PhoneHigh).Append("\" style=\"left:").Append(N(x + (Wide + 24) * s)).Append("px;top:").Append(N(y)).Append("px;transform:scale(").Append(N(ps)).Append(")\"></iframe>");
            }
            return sb.ToString();
        }

        static string Sheet(int count, PaperSize p, int pages, out int down)
        {
            const int Gap = 16, Head = 28, Total = 1560;
            double w = p.W * p.Px * pages + 12 * (pages - 1), h = p.H * p.Px, best = 0;
            int columns = 1;
            for (int n = 1; n <= count; n++)
            {
                int rows = (count + n - 1) / n;
                double k = Math.Min((Total - (n - 1) * Gap) / (n * w), (1240.0 / rows - Head - Gap) / h);
                if (k > best) { best = k; columns = n; }
            }
            down = (int)Math.Ceiling((count + columns - 1) / columns * (h * best + Head + Gap));
            StringBuilder sb = new StringBuilder("<!doctype html><meta charset=\"utf-8\"><style>body{margin:0;background:#74787e;position:relative;height:" + down + "px;overflow:hidden}iframe{position:absolute;border:0;transform-origin:0 0;background:#fff}b{position:absolute;font:700 20px 'Segoe UI',sans-serif;color:#fff}</style>");
            for (int i = 0; i < count; i++)
            {
                double x = i % columns * (w * best + Gap), y = i / columns * (h * best + Head + Gap) + Head;
                sb.Append("<b style=\"left:").Append(N(x + 2)).Append("px;top:").Append(N(y - Head + 1)).Append("px\">").Append(i + 1).Append("</b><iframe src=\"").Append(i + 1).Append(".html\" width=\"").Append(N(Math.Round(w))).Append("\" height=\"").Append(N(Math.Round(h)))
                  .Append("\" style=\"left:").Append(N(x)).Append("px;top:").Append(N(y)).Append("px;transform:scale(").Append(N(best)).Append(")\"></iframe>");
            }
            return sb.ToString();
        }

        static string N(double v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }

        internal static int Seed(string s) { int n = 7; foreach (char c in s) n = unchecked(n * 31 + c) & 0xFFFF; return n; }

        static string Tone(string s)
        {
            s = s.Trim().ToLowerInvariant();
            if (Regex.IsMatch(s, "loud|poster|bold|big|huge|hero")) return "loud";
            if (Regex.IsMatch(s, "quiet|read|text|doc|editorial|minimal")) return "quiet";
            return Regex.IsMatch(s, "plain|calm|every|normal|casual|simple|useful") ? "plain" : null;
        }

        static readonly HashSet<string> Fillers = new HashSet<string>("a an the of in at to and or for is are on with by from every each our your we you it its this that all as be".Split(' '));

        static bool Echoes(string line, string headline, List<object> facts)
        {
            if (line.Length == 0 || facts.Count == 0) return false;
            StringBuilder sb = new StringBuilder(headline);
            foreach (object f in facts) sb.Append(' ').Append(Json.Str(f, "label")).Append(' ').Append(Json.Str(f, "value"));
            HashSet<string> there = new HashSet<string>(Kernels(sb.ToString()));
            List<string> said = Kernels(line);
            return said.Count > 0 && said.FindAll(delegate(string w) { return there.Contains(w); }).Count * 5 >= said.Count * 4;
        }

        static List<string> Kernels(string s)
        {
            List<string> l = new List<string>();
            foreach (Match m in Regex.Matches(s.ToLowerInvariant(), @"\d+(?:[.:,]\d+)*|\p{L}+"))
            {
                string w = m.Value;
                if (Fillers.Contains(w)) continue;
                if (char.IsDigit(w[0])) w = Regex.Replace(w, "[.:]00$", "");
                else if (w.Length > 4 && w.EndsWith("s", StringComparison.Ordinal)) w = w.Substring(0, w.Length - 1);
                l.Add(w);
            }
            return l;
        }

        static List<object> Facts(object want)
        {
            List<object> l = new List<object>();
            foreach (string raw in Lines(want, "facts").Replace("\r", "").Split('\n'))
            {
                string[] p = raw.Trim().TrimStart('-', '*').Trim().Split('|');
                if (p.Length < 2 && raw.IndexOf(": ", StringComparison.Ordinal) > 0) p = raw.Split(new[] { ": " }, 2, StringSplitOptions.None);
                if (p.Length < 2 || p[1].Trim().Length == 0 || l.Count == 6) continue;
                l.Add(Json.O("label", p[0].Trim(), "value", p[1].Trim(), "d", PageIcons.Fact(p[0], p[1], p.Length > 2 ? p[2] : "")));
            }
            foreach (object o in l) if (((string)((Dictionary<string, object>)o)["d"]).Length == 0) ((Dictionary<string, object>)o)["d"] = PageIcons.Fact((string)((Dictionary<string, object>)o)["value"]);
            if (l.Exists(delegate(object o) { return ((string)((Dictionary<string, object>)o)["d"]).Length == 0; })) foreach (object o in l) ((Dictionary<string, object>)o)["d"] = "";
            return l;
        }

        static List<object> Links(object want)
        {
            List<object> l = new List<object>();
            foreach (string s in S(want, "links").Split(new[] { ',', ';', '\n', '|' }, StringSplitOptions.RemoveEmptyEntries)) if (s.Trim().Length > 0 && l.Count < 6) l.Add(s.Trim());
            return l;
        }

        static string About(ToolContext ctx, PagePlan plan)
        {
            SavedPicture p = ctx.Session.Taken.Find(delegate(SavedPicture x) { return string.Equals(x.File, plan.Picture, StringComparison.OrdinalIgnoreCase); });
            return p != null && p.From != null && p.From.Title.Length > 0 ? p.From.Title : plan.Headline;
        }

        static string Styles(ToolContext ctx)
        {
            List<string> l = new List<string>();
            foreach (SavedFace f in ctx.Session.Faces) if (f.Sheet != null && !l.Contains(f.Sheet)) l.Add(f.Sheet);
            return string.Join("", l.ConvertAll(delegate(string f) { return "<link rel=\"stylesheet\" href=\"" + new Uri(f).AbsoluteUri + "\">"; }).ToArray());
        }

        static Bitmap Load(string file)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(file)))
                using (Image img = Image.FromStream(ms)) return Copy(img, 4000);
            }
            catch (ArgumentException) { return null; }
            catch (OutOfMemoryException) { return null; }
        }

        internal static Bitmap Copy(Image img, int most)
        {
            double s = Math.Min(1, most / (double)Math.Max(img.Width, img.Height));
            Bitmap b = new Bitmap(Math.Max(1, (int)Math.Round(img.Width * s)), Math.Max(1, (int)Math.Round(img.Height * s)), PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(img, new Rectangle(0, 0, b.Width, b.Height));
            }
            return b;
        }

        internal static string Small(Bitmap b, ImageFormat f)
        {
            using (Bitmap s = Copy(b, 480))
            using (MemoryStream ms = new MemoryStream()) { s.Save(ms, f); return "data:image/" + (f == ImageFormat.Png ? "png" : "jpeg") + ";base64," + Convert.ToBase64String(ms.ToArray()); }
        }

        static readonly Regex Root = new Regex(@"^:root \{.*?^\}\n?", RegexOptions.Singleline | RegexOptions.Multiline | RegexOptions.CultureInvariant);

        static string Based(string css, string vars) { return Root.Replace(css, "", 1).Insert(0, vars + "\n"); }

        static string Esc(string s) { return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace("\"", "&quot;"); }

        static string From(string folder, string file)
        {
            string a = Path.GetFullPath(folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return Uri.UnescapeDataString(new Uri(a).MakeRelativeUri(new Uri(Path.GetFullPath(file))).ToString());
        }

        static string Icon(PagePlan p)
        {
            Sign sign = Signs.For(p.Sign, p.Screen, p.Name, p.Headline, p.About);
            string svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 32 32'><rect width='32' height='32' rx='7' fill='" + p.Accent + "'/>" + (sign == null ? "" : sign.Svg(16, 21, p.OnAccent)) + "</svg>";
            return "data:image/svg+xml," + svg.Replace("%", "%25").Replace("#", "%23").Replace("<", "%3C").Replace(">", "%3E");
        }

        static string Credits(ToolContext ctx, List<string> used)
        {
            List<string> l = new List<string>();
            foreach (SavedPicture p in ctx.Session.Taken)
            {
                if (p.From == null || (used != null && !used.Exists(delegate(string u) { return string.Equals(u, p.File, StringComparison.OrdinalIgnoreCase); }))) continue;
                FoundPicture f = p.From;
                string by = Regex.Replace(f.By.Length > 0 ? f.By : f.From, @"^(.+?) (\S+)$", delegate(Match m) { return string.Equals(m.Groups[1].Value.Replace(" ", ""), m.Groups[2].Value.Trim('@', '(', ')'), StringComparison.OrdinalIgnoreCase) ? m.Groups[1].Value : m.Value; }), s = "<a href=\"" + Esc(f.Page) + "\">" + Esc(by) + "</a>" + (f.Owed ? ", " + (f.RightsUrl.Length > 0 ? "<a href=\"" + Esc(f.RightsUrl) + "\">" + Esc(f.Rights) + "</a>" : Esc(f.Rights)) : "");
                if (!l.Contains(s)) l.Add(s);
            }
            return l.Count == 0 ? "" : (l.Count == 1 ? "Photo: " : "Photos: ") + string.Join("; ", l.ToArray());
        }

        static readonly Regex First = new Regex(@"<style id=""first"">.*?</style>", RegexOptions.Singleline | RegexOptions.CultureInvariant), Head = new Regex(@"<header class=""opening"".*?</header>\n?|<section class=""(?:sheet|slide) cover"">.*?</section>\n?", RegexOptions.Singleline | RegexOptions.CultureInvariant),
            Base = new Regex(@"<style id=""base"">\n?(.*?)</style>", RegexOptions.Singleline | RegexOptions.CultureInvariant), Code = new Regex(@"<script id=""parts"">\n?(.*?)</script>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

        public static bool Ours(string html) { return html.Contains("<style id=\"first\">") && html.Contains("<style id=\"base\">") && Head.IsMatch(html); }

        static readonly Regex Still = new Regex("<img class=\"photo arrive\" style=\"([^\"]*?)(?:; object-position: [^\";]*)?\" src=\"" + Regex.Escape(PictureMark) + "\"[^>]*>", RegexOptions.CultureInvariant);

        static ToolOutcome Write(ToolContext ctx, PagePlan plan, int pick, string path, string parts, ImageData sheet, string said)
        {
            PageLayout l = plan.Layouts[pick];
            string err, full = string.IsNullOrEmpty(path) ? plan.File ?? AgentPaths.Resolve(plan.Paper == null ? "index.html" : plan.Paper.Slide ? "slides.html" : "poster.html", ctx.Workspace, out err) : AgentPaths.Resolve(path, ctx.Workspace, out err);
            if (full == null) return ToolOutcome.Fail("path must be the .html file to write");
            string ext = Path.GetExtension(full).ToLowerInvariant(), had = null;
            bool page = ext == ".html" || ext == ".htm";
            if (File.Exists(full)) { string deny = ctx.CheckRead(full); if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; } had = File.ReadAllText(full); }
            bool foreign = had != null && !Ours(had);
            ToolOutcome fail;
            List<string> written = new List<string>();
            string folder = Path.GetDirectoryName(page ? full : AgentPaths.Resolve("index.html", ctx.Workspace, out err)), front = "";
            if (page) plan.Fonts = WebFonts.Beside(ctx, folder, plan.Fonts);
            if (l.Html.Contains(FrontMark))
            {
                front = Path.Combine(Path.GetDirectoryName(plan.Picture), Path.GetFileNameWithoutExtension(plan.Picture) + "-front");
                byte[] webp = Webp(ctx, plan.Front);
                front = FileJobTool.Output(ctx, front + (webp != null ? ".webp" : ".png"), null, out fail);
                if (front == null) return fail;
                File.WriteAllBytes(front, webp ?? plan.Front);
                ctx.Changes.Part(front, true);
                written.Add(front);
            }
            string seen = plan.Picture, turned = null, look = "";
            if (plan.Model != null && page)
            {
                bool own = string.Equals(Path.GetDirectoryName(plan.Model), folder, StringComparison.OrdinalIgnoreCase);
                turned = own ? plan.Model : FileJobTool.Output(ctx, Path.Combine(folder, Path.GetFileName(plan.Model)), null, out fail);
                if (turned == null) return ToolOutcome.Fail("the model can't be put next to the page");
                if (!own) { File.Copy(plan.Model, turned, true); ctx.Changes.Part(turned, true); }
                if (!Still.IsMatch(l.Html))
                {
                    seen = FileJobTool.Output(ctx, Path.Combine(folder, "img", Path.GetFileName(plan.Picture)), null, out fail);
                    if (seen == null) return fail;
                    File.Copy(plan.Picture, seen, true);
                    ctx.Changes.Part(seen, true);
                }
                else look = ".opening canvas.photo { display: block; background: var(--shade); cursor: grab; touch-action: pan-y; }\n.opening canvas.photo:focus-visible { outline: 2px solid var(--accent); outline-offset: 4px; }\n";
            }
            string pic = seen == null ? "" : From(folder, seen), html = l.Html.Replace(FrontMark, front.Length > 0 ? Esc(From(folder, front)) : "");
            if (look.Length > 0) html = Still.Replace(html, "<canvas class=\"photo arrive\" style=\"$1\" data-model=\"" + Esc(Path.GetFileName(turned)) + "\" data-colour=\"" + plan.Paint + "\" role=\"img\" tabindex=\"0\" aria-label=\"" + Esc((plan.About.Length > 0 ? plan.About : plan.Name).TrimEnd('.')) + ". Drag to turn it\"></canvas>");
            html = html.Replace(PictureMark, Esc(pic));
            if (look.Length > 0 && !l.Css.Contains("canvas.photo")) l.Css += look;
            List<string> unknown, wanted = DesignParts.Names(parts, out unknown);
            foreach (string there in new[] { "base", "page", "header" }) wanted.Remove(there);
            if (plan.Paper != null) wanted.Clear();
            string shapes = plan.Paper != null ? "" : Shapes(wanted);
            StringBuilder told = new StringBuilder();
            if (foreign || !page)
            {
                told.Append(page ? FileJobTool.Rel(ctx, full) + " is a page of its own, so nothing was changed in it." : "This is not an HTML page, so here is the code.").Append(" Put the first screen in place of the one that is there. Its colours, type and distances are variables; the sections below follow them.\n<link rel=\"stylesheet\" href=\"").Append(Esc(From(folder, plan.Fonts))).Append("\">\n<style>\n");
                string b, h2, j2;
                DesignParts.Piece("base", out h2, out b, out j2);
                told.Append(Based(b, l.Vars)).Append(l.Css).Append("</style>\n").Append(html);
            }
            else
            {
                string text = had != null ? Swap(had, l, html, wanted) : plan.Paper != null ? Paper(ctx, plan, l, html, folder) : Whole(ctx, plan, l, html, folder, wanted);
                string target = FileJobTool.Output(ctx, full, null, out fail);
                if (target == null) return fail;
                if (look.Length > 0)
                {
                    List<string> filled = new List<string>(), poor = new List<string>();
                    text = PageModels.Fill(text, folder, null, filled, poor);
                    if (poor.Count > 0) return ToolOutcome.Fail(string.Join("; ", poor.ToArray()));
                }
                File.WriteAllText(target, text, new UTF8Encoding(false));
                plan.File = full;
                written.Add(full);
                string rel = FileJobTool.Rel(ctx, full);
                if (plan.Paper != null) Printed(ctx, plan, pick, rel, had == null, sheet, said, told);
                else told.Append(rel).Append(had == null ? " is written, with typefaces, colours, sizes, the first screen (layout " : " has a new first screen now (layout ").Append(pick + 1).Append(") and the styles of the parts.");
                if (plan.Paper == null && !string.IsNullOrEmpty(said)) told.Append(" A second designer chose it: ").Append(said);
                told.Append(plan.Typed);
                if (look.Length > 0) told.Append("\nThe model itself stands in the first screen and people can turn it, so it needs no second place further down. Buttons anywhere below it in the same section or on the page change it without a script: <button data-show-colour=\"#17181a\">Black</button>, <button data-show-view=\"90,10\">Side</button> (degrees around, 0 is the front; degrees from above). The chosen one gets aria-pressed.");
                if (plan.Paper == null && sheet != null && plan.Layouts.Count > 1) told.Append(ctx.Cfg.Vision ? "\nThe sheet shows every layout on a computer and on a phone. If you would rather have another one, send {\"layout\": N}; the sections stay as they are." : "");
                if (plan.Paper == null) told.Append(plan.Echo ? "\nThe line said what the facts beside it say, so it only stands in the description for search engines. If there is something else worth saying (what people do there, who it is for, what to bring), add it under the headline as <p class=\"line\">." : "").Append("\nColours, sizes and distances are variables at the top of the page. It is your page now: change what doesn't fit the subject.");
                if (had == null && plan.Paper == null) told.Append("\nNow write the sections with edit_file; you don't have to read the page first. The end of it is exactly this:\n").Append(Rest(ctx, plan)).Append("The sections go into <main>. The last one (contact, booking or opening hours) goes into the footer above <div class=\"print\">, where the ground is the accent. Links in the menu lead to the id of a section. A second good photograph further down does the page good. The check saves the opening as share.jpg, the picture that other apps show under a link; once the site is online, its full address goes in front of that name in og:image.");
            }
            if (had == null && page && !foreign && plan.Paper == null) told.Append(plan.Calm ? "\nPeople come here to look things up, so write out what they ask before they decide, in the order they ask it, and give each thing the form it needs: topics, plans, facts, prices, people, steps, table, accordion with full answers, hours, contact. Icons: write <svg class=\"i\" aria-hidden=\"true\"><use href=\"#i-clock\"/></svg> with any plain English name; the check with path draws them in." : Moment(ctx, plan, parts));
            if (shapes.Length > 0) told.Append("\nReplace everything in [brackets]. What you don't know stays in brackets and is named in your answer.").Append(shapes);
            else if (had == null && page && !foreign && plan.Paper == null) told.Append(" Write them yourself, or get the usual ones with parts and path: prices, words, steps, split, wide, catalogue, hours, contact, booking (people choose a day), accordion and the others in the guide.");
            if (unknown.Count > 0) told.Append("\n\nThere is no part called ").Append(string.Join(" or ", unknown.ToArray())).Append('.');
            string thing = plan.Paper == null ? "the first screen" : plan.Paper.Slide ? "the title slide" : "the sheet";
            ToolOutcome o = ToolOutcome.Ok(told.ToString(), (had == null ? "Built " : "Changed ") + thing);
            o.Paths = written;
            if (written.Count > 0) o.Show = new Uri(written[written.Count - 1]).AbsoluteUri;
            if (sheet != null && ctx.Cfg.Vision) o.Images = new List<ImageData> { sheet };
            return o;
        }

        static readonly string[][] Moments =
        {
            new[] { @"\b(before and after|renovat|restor|repaint|paint(?:er|ing) (?:service|work|house|wall)|house painter|clean(?:er|ing)|detailing|hair|barber|upholster|refurbish|landscap|remodel)", "divider", "before and after under one line that is dragged" },
            new[] { @"\b(timetable|departure|ferry|ferries|bus|train|tram|schedule|programme|program of|sessions?|screenings?|cinema|line-?up|market day)", "flap", "a split-flap board with the times" },
            new[] { @"\b(portfolio|photograph(?:er|y)|gallery|artist|tattoo|architect|illustrat|wedding|ceramic|jewel|exhibition)", "zoom", "the pictures fly into the middle" },
            new[] { @"\b(route|trail|river|coast|hik(?:e|ing)|tour|expedition|pilgrim|cycling|marathon)", "scrub", "the route draws itself while people scroll" },
            new[] { @"\b(museum|histor|old town|day and night|summer and winter|sauna|planetari|observator)", "lens", "the pointer opens the same place in another state" },
            new[] { @"\b(bak(?:e|ery|ing)|brew|roast|distill|workshop|forge|loom|how it is made|step by step|process)", "stage", "how it is made: the picture changes while the text scrolls" },
            new[] { @"\b(rooms?|cabins?|hotel|hostel|courses?|coaches|trainers|team|dishes|menu|breeds?|boats?)", "fan", "three to six tall pictures, one opens wide" },
            new[] { @"\b(wines?|records?|books?|works|projects?|collection|walks?|varieties)", "follow", "a list of names, and their pictures follow the pointer" }
        };

        static string Moment(ToolContext ctx, PagePlan plan, string parts)
        {
            foreach (string p in new[] { "divider", "fan", "follow", "zoom", "flap", "stage", "scrub", "lens", "depth", "gallery", "numbers" }) if (Regex.IsMatch(parts ?? "", @"\b" + p + @"\b")) return "";
            string words = plan.Name + " " + plan.Headline + " " + plan.Line + " " + (ctx.Session.DesignBrief ?? "");
            string[] fits = Array.Find(Moments, delegate(string[] m) { return Regex.IsMatch(words, m[0], RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); });
            return "\nMovement is in it already: the opening, layers that part with the pointer, photographs that drift, rows that step back, an end that is uncovered, a form that turns into its confirmation. What is still missing is the moment, one thing people show to others. " +
                (fits != null ? "For this page that could be the part " + fits[1] + " (" + fits[2] + ") if you have what it needs, or another one from the guide." : "Choose the part that has something real to show here: divider, lens, fan, zoom, follow, flap, stage or scrub. If none has, leave it at the opening.");
        }

        static void Printed(ToolContext ctx, PagePlan plan, int pick, string rel, bool first, ImageData sheet, string said, StringBuilder told)
        {
            string html, css, js;
            told.Append(rel).Append(first ? " is written: " : " has a new layout now: ").Append(plan.Paper.Slide ? "the title slide" : "the finished sheet, " + plan.Paper.Css(plan.Paper.W) + " x " + plan.Paper.Css(plan.Paper.H)).Append(", layout ").Append(pick + 1).Append('.');
            if (!string.IsNullOrEmpty(said)) told.Append(" A second designer chose it: ").Append(said);
            if (sheet != null && ctx.Cfg.Vision && plan.Layouts.Count > 1) told.Append("\nThe sheet shows every layout. If you would rather have another one, send {\"layout\": N}.");
            if (plan.Paper.Slide)
            {
                DesignParts.Piece("slides", out html, out css, out js);
                if (first) told.Append("\nNow add the other slides with edit_file; you don't have to read the file first: put them before </main>. Their styles are in the file. One thought per slide, the title says it as a sentence, and most of the slides show something: a chart from real figures, a photograph, one big number. Change the kind of slide often. These kinds are there:\n").Append(html);
            }
            else if (plan.Groups != null) told.Append("\nIt is complete: every line of the list stands in the file, sized to fill ").Append(plan.Pages == 1 ? "the page" : plan.Pages + " pages").Append(". Small changes to the text go in with edit_file; for a longer list send the call again. Check it with path, then save it with save_as as .pdf.");
            else told.Append("\nIt is complete. Look at it, check it with path, and save it with save_as (.pdf for printing, .png for screens). If there is more to say than the line at the foot holds, add it there, not on the picture.");
            string credits = plan.Picture == null ? "" : Regex.Replace(Credits(ctx, new List<string> { plan.Picture }), "<[^>]+>", "");
            if (credits.Length > 0) told.Append("\nThe picture has to be credited, small, ").Append(plan.Paper.Slide ? "on the last slide: " : "at the edge of the sheet: ").Append(credits);
        }

        static string Paper(ToolContext ctx, PagePlan plan, PageLayout l, string html, string folder)
        {
            string shape, css, js, w = plan.Paper.Css(plan.Paper.W), h = plan.Paper.Css(plan.Paper.H);
            DesignParts.Piece(plan.Paper.Slide ? "slides" : "sheet", out shape, out css, out js);
            if (!plan.Paper.Slide) css = css.Replace("size: 297mm 420mm", "size: " + w + " " + h).Replace("--w: 297mm; --h: 420mm", "--w: " + w + "; --h: " + h);
            if (plan.Groups != null) css = "@page { size: " + w + " " + h + "; margin: 0; }\n*, ::before, ::after { box-sizing: border-box; margin: 0; }\nbody { font: var(--text); line-height: 1.4; }\n.sheet { position: relative; width: " + w + "; height: " + h + "; overflow: hidden; break-after: page; break-inside: avoid; background: var(--ground); color: var(--ink); -webkit-print-color-adjust: exact; print-color-adjust: exact; }\n.sheet:last-child { break-after: auto; }\n@media screen {\n  body { display: grid; justify-content: center; gap: 32px; padding: 32px; background: #85888d; }\n  .sheet { box-shadow: 0 10px 50px rgb(0 0 0 / .3); }\n}\n";
            string lang = Regex.IsMatch(plan.Lang ?? "", @"^[a-zA-Z]{2,3}(-[a-zA-Z]{2,4})?$") ? plan.Lang : "en";
            return "<!doctype html>\n<html lang=\"" + lang + "\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n<title>" + Esc(plan.Headline) + "</title>\n<link rel=\"stylesheet\" href=\"" + Esc(From(folder, plan.Fonts)) + "\">\n<style id=\"base\">\n" + l.Vars + "\n" + css +
                "</style>\n<style id=\"first\">\n" + l.Css + "</style>\n</head>\n<body>\n" + (plan.Paper.Slide ? "<main class=\"deck\">\n" + html + "</main>\n<script id=\"parts\">\n" + js + "</script>\n" : html) + "</body>\n</html>\n";
        }

        static byte[] Webp(ToolContext ctx, byte[] png)
        {
            BrowserPane pane = ctx.Browser as BrowserPane;
            if (pane == null) return null;
            pane = pane.Backstage;
            object found;
            string err = pane.Evaluate("(async()=>{const i=new Image();await new Promise((y,n)=>{i.onload=y;i.onerror=n;i.src='data:image/png;base64," + Convert.ToBase64String(png) + "'});const c=document.createElement('canvas');c.width=i.naturalWidth;c.height=i.naturalHeight;c.getContext('2d').drawImage(i,0,0);return c.toDataURL('image/webp',.9)})()", ctx.Ct, out found);
            string s = found as string;
            return err != null || s == null || !s.StartsWith("data:image/webp;base64,", StringComparison.Ordinal) ? null : Convert.FromBase64String(s.Substring(23));
        }

        static string Shapes(List<string> wanted)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string n in wanted)
            {
                string html, css, js;
                if (DesignParts.Piece(n, out html, out css, out js)) sb.Append("\n\n=== ").Append(n).Append(" ===\n").Append(DesignParts.About(n)).Append(html);
            }
            return sb.ToString();
        }

        static void Add(List<string> wanted, ref string css, ref string js)
        {
            foreach (string n in wanted)
            {
                string h, c, j;
                if (!DesignParts.Piece(n, out h, out c, out j)) continue;
                if (n == "field") c = css.Contains("\n.form {") ? "" : string.Join("\n", Array.FindAll(c.Split('\n'), delegate(string x) { return x.StartsWith(".form", StringComparison.Ordinal); })) + "\n";
                if (c.Length > 0 && !css.Contains(c)) css += c;
                if (j.Length > 0 && !js.Contains(j)) js += j;
            }
        }

        static string Rest(ToolContext ctx, PagePlan plan)
        {
            string credits = plan.Picture == null ? "" : Credits(ctx, new List<string> { plan.Picture });
            return "<main>\n</main>\n<footer class=\"end\">\n  <div class=\"print\"><p>[Address or area]</p>" + (credits.Length > 0 ? "<p>" + credits + "</p>" : "") + "</div>\n</footer>\n";
        }

        public const string Shared = "share.jpg";

        static string Whole(ToolContext ctx, PagePlan plan, PageLayout l, string html, string folder, List<string> wanted)
        {
            string h, css, js, page, x, script = "";
            DesignParts.Piece("base", out h, out css, out js);
            DesignParts.Piece("page", out h, out page, out x);
            css = Based(css, l.Vars) + page;
            Add(wanted, ref css, ref script);
            string lang = Regex.IsMatch(plan.Lang ?? "", @"^[a-zA-Z]{2,3}(-[a-zA-Z]{2,4})?$") ? plan.Lang : "en", title = Title(plan.Name, plan.Headline);
            return "<!doctype html>\n<html lang=\"" + lang + "\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n<title>" + Esc(title) + "</title>\n<meta name=\"description\" content=\"" + Esc(plan.Line) +
                "\">\n" + "<meta property=\"og:title\" content=\"" + Esc(title) + "\">\n<meta property=\"og:image\" content=\"" + Shared + "\">\n<meta property=\"og:image:width\" content=\"1200\">\n<meta property=\"og:image:height\" content=\"630\">\n<meta name=\"twitter:card\" content=\"summary_large_image\">\n" + "<link rel=\"icon\" href=\"" + Icon(plan) + "\">\n<link rel=\"stylesheet\" href=\"" + Esc(From(folder, plan.Fonts)) + "\">\n<style id=\"base\">\n" + css + "</style>\n<style id=\"first\">\n" + l.Css + "</style>\n</head>\n<body>\n" + html +
                Rest(ctx, plan) + (script.Length > 0 ? "<script id=\"parts\">\n" + script + "</script>\n" : "") + "</body>\n</html>\n";
        }

        static string Title(string name, string headline)
        {
            if (headline.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return headline;
            List<string> a = Words(name), b = Words(headline);
            int same = a.FindAll(delegate(string w) { return b.Contains(w); }).Count;
            return a.Count > 1 && same * 3 >= a.Count * 2 ? name : name + ": " + headline;
        }

        static List<string> Words(string s)
        {
            List<string> l = new List<string>();
            foreach (Match m in Regex.Matches((s ?? "").ToLowerInvariant(), @"[\p{L}\p{N}]{3,}")) if (!l.Contains(m.Value)) l.Add(m.Value);
            return l;
        }

        static string Swap(string had, PageLayout l, string html, List<string> wanted)
        {
            string css = Base.Match(had).Groups[1].Value, script = Code.Match(had).Groups[1].Value;
            css = Based(css, l.Vars);
            Add(wanted, ref css, ref script);
            return Put(First.Replace(Head.Replace(had, delegate(Match m) { return html; }, 1), delegate(Match m) { return "<style id=\"first\">\n" + l.Css + "</style>"; }, 1), css, script);
        }

        static string Put(string page, string css, string script)
        {
            page = Base.Replace(page, delegate(Match m) { return "<style id=\"base\">\n" + css + "</style>"; }, 1);
            if (script.Length == 0) return page;
            if (Code.IsMatch(page)) return Code.Replace(page, delegate(Match m) { return "<script id=\"parts\">\n" + script + "</script>"; }, 1);
            int end = page.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
            return page.Insert(end < 0 ? page.Length : end, "<script id=\"parts\">\n" + script + "</script>\n");
        }

        static readonly Regex Blocks = new Regex(@"<style id=""blocks"">\n?(.*?)</style>\n?", RegexOptions.Singleline | RegexOptions.CultureInvariant);

        public static ToolOutcome Into(ToolContext ctx, string full, string html, string parts)
        {
            List<string> unknown, wanted = DesignParts.Names(parts, out unknown);
            wanted.RemoveAll(delegate(string n) { return n != "base" && DesignParts.Stands(n); });
            if (wanted.Count == 0) return null;
            ToolOutcome fail;
            string target = FileJobTool.Output(ctx, full, null, out fail);
            if (target == null) return fail;
            File.WriteAllText(target, Filled(html, wanted), new UTF8Encoding(false));
            wanted.Remove("base");
            ToolOutcome o = ToolOutcome.Ok("The styles and scripts of " + (wanted.Count == 0 ? "base" : string.Join(", ", wanted.ToArray())) + " are in " + FileJobTool.Rel(ctx, full) + " now, before the page's own styles, so the page's own rules still win. Write only their markup into the page, with real content in place of everything in [brackets]." + Shapes(wanted) + (unknown.Count > 0 ? "\n\nThere is no part called " + string.Join(" or ", unknown.ToArray()) + "." : ""), "Added " + string.Join(", ", wanted.ToArray()));
            o.Paths = new List<string> { full };
            return o;
        }

        static string Filled(string html, List<string> wanted)
        {
            string css = Blocks.Match(html).Groups[1].Value, script = Code.Match(html).Groups[1].Value;
            bool based = Regex.IsMatch(html, @"--ground\s*:") && Regex.IsMatch(html, @"--accent\s*:");
            if (!based && css.Length == 0) { string h, c, j; DesignParts.Piece("base", out h, out c, out j); css = c; }
            List<string> own = new List<string>(wanted);
            own.Remove("base");
            Add(own, ref css, ref script);
            foreach (string known in own) { string h, c, j; if (DesignParts.Piece(known, out h, out c, out j) && j.Length > 0 && html.Contains(j.Substring(0, Math.Min(60, j.Length)))) script = script.Replace(j, ""); }
            if (css.Length > 0)
            {
                string style = "<style id=\"blocks\">\n" + css + "</style>\n";
                if (Blocks.IsMatch(html)) html = Blocks.Replace(html, delegate(Match m) { return style; }, 1);
                else
                {
                    Match first = Regex.Match(html, @"<style\b|<link\b[^>]*stylesheet|</head>|<body\b", RegexOptions.IgnoreCase);
                    html = html.Insert(first.Success ? first.Index : 0, style);
                }
            }
            if (script.Trim().Length == 0) return html;
            string code = "<script id=\"parts\">\n" + script + "</script>";
            if (Code.IsMatch(html)) return Code.Replace(html, delegate(Match m) { return code; }, 1);
            Match own1 = Regex.Match(html, @"<script\b(?![^>]*\bsrc=)", RegexOptions.IgnoreCase);
            int end = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase), body = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
            int at = own1.Success && own1.Index > body ? own1.Index : end < 0 ? html.Length : end;
            return html.Insert(at, code + "\n");
        }

        public static bool Complete(ToolContext ctx, string full)
        {
            try
            {
                if (!Regex.IsMatch(full, @"\.html?$", RegexOptions.IgnoreCase) || !File.Exists(full) || new FileInfo(full).Length > 3000000 || ctx.CheckRead(full) != null) return false;
                string html = File.ReadAllText(full);
                if (!Regex.IsMatch(html, @"<[^>]*\sdata-chart\s*=\s*['""]") || html.Contains("data-chart]") || html.Contains("dataset.chart") || Regex.IsMatch(html, @"<script\b[^>]*\bsrc=['""](?!https?:)", RegexOptions.IgnoreCase)) return false;
                ToolOutcome fail;
                string target = FileJobTool.Output(ctx, full, null, out fail);
                if (target == null) return false;
                File.WriteAllText(target, Filled(html, new List<string> { "chart" }), new UTF8Encoding(false));
                return true;
            }
            catch { return false; }
        }

        public static ToolOutcome More(ToolContext ctx, string full, string html, string parts)
        {
            List<string> unknown, wanted = DesignParts.Names(parts, out unknown);
            foreach (string there in new[] { "base", "page", "header" }) wanted.Remove(there);
            if (wanted.Count == 0 && unknown.Count == 0) return ToolOutcome.Fail("The page has that already: its menu, its lines and distances.");
            if (wanted.Count == 0) return ToolOutcome.Fail("There is no block called " + string.Join(" or ", unknown.ToArray()) + ". There are:" + DesignParts.List());
            string css = Base.Match(html).Groups[1].Value, script = Code.Match(html).Groups[1].Value;
            Add(wanted, ref css, ref script);
            ToolOutcome fail;
            string target = FileJobTool.Output(ctx, full, null, out fail);
            if (target == null) return fail;
            File.WriteAllText(target, Put(html, css, script), new UTF8Encoding(false));
            ToolOutcome o = ToolOutcome.Ok("The styles and scripts of " + string.Join(", ", wanted.ToArray()) + " are in " + FileJobTool.Rel(ctx, full) + " now. Write only their markup into the page, with real content in place of everything in [brackets]." + Shapes(wanted) + (unknown.Count > 0 ? "\n\nThere is no part called " + string.Join(" or ", unknown.ToArray()) + "." : ""), "Added " + string.Join(", ", wanted.ToArray()));
            o.Paths = new List<string> { full };
            return o;
        }
    }
}
