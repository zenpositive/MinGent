using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class DesignGuide
    {
        public const string Title = "Design guide";

        internal static bool Said(ToolContext ctx, string text)
        {
            if (ctx == null || ctx.Session == null) return false;
            foreach (Msg m in ctx.Session.History.ToArray())
                if (m.Role == "tool" && !m.Cut && m.Text.Contains(text)) return true;
            return false;
        }

        static string Plain(string s) { return Regex.Replace(s ?? "", @"[\s""'\u201c\u201d\u2018\u2019.,!?]+", " ").Trim().ToLowerInvariant(); }

        internal static bool Asked(ToolContext ctx, string words)
        {
            if (ctx == null || ctx.Session == null) return false;
            string w = Plain(words);
            if (w.Length > 3)
                foreach (Msg m in ctx.Session.History.ToArray())
                    if (m.Role == "user" && !m.Hidden && Plain(m.Text).Contains(w)) { ctx.Session.Wished = true; return true; }
            return ctx.Session.Wished;
        }

        static readonly Regex Worn = new Regex(@"^(inter|inter tight|inter display|roboto|arial|open sans|lato|poppins|montserrat|manrope|dm sans|dm serif display|space grotesk|space mono|playfair display|instrument serif|instrument sans|fraunces|newsreader|geist|geist mono|bricolage grotesque|jetbrains mono|plus jakarta sans|syne)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static bool Tired(string family) { return Worn.IsMatch((family ?? "").Trim()); }

        internal static bool InUse(ToolContext ctx, string family)
        {
            Regex set = new Regex(@"font(?:-family|Family)?[""']?\s*[:=][^;\n]{0,60}" + Regex.Escape(family), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "tool" && !m.Cut && !m.Text.Contains(Title + "\n") && set.IsMatch(m.Text)) return true;
            return false;
        }

        internal static string Others() { return Some(Faces, new Random(), 3); }

        internal static string AllFaces() { return string.Join("; ", Faces); }

        public static bool Known(ToolContext ctx) { return Said(ctx, Title + "\n"); }

        static readonly KeyValuePair<string, Regex>[] Words =
        {
            new KeyValuePair<string, Regex>("video", new Regex(@"\b(video|film|clip|reel|short|trailer|teaser|footage|movie|montage)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
            new KeyValuePair<string, Regex>("picture", new Regex(@"\b(photo edit|retouch\w*|collage|edit (?:the|this|my|a) (?:photo|picture|image)|photo ?montage)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
            new KeyValuePair<string, Regex>("slides", new Regex(@"\b(slides?|slide ?deck|deck|presentation|keynote|talk|pitch)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
            new KeyValuePair<string, Regex>("sheet", new Regex(@"\b(poster|flyer|leaflet|business card|banner|invitation|thumbnail|cover|social (media )?post|instagram|story|label|sticker|menu (?:card|to print)|(?:printed|restaurant) menu|price list|timetable|programme|ticket|certificate|sign)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
            new KeyValuePair<string, Regex>("document", new Regex(@"\b(report|document|letter|cv|resume|r\u00e9sum\u00e9|proposal|invoice|brochure|handout|white ?paper|pdf)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
            new KeyValuePair<string, Regex>("app", new Regex(@"\b(program|desktop|windows app|wpf|winforms|tkinter|gui|ui|interface|dashboard|(?:web ?)?app|admin panel|control panel|back ?office|crm|inbox|kanban|tool window|settings|editor|tracker|player|planner|to-?do list|calculator|converter|timer|stopwatch|countdown|chat window|login|sign-?up form|booking form)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
            new KeyValuePair<string, Regex>("page", new Regex(@"\b(web ?site|web ?page|landing page|home ?page|page|site|shop|blog|portfolio|html)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        };

        public static string Kind(string brief, string given)
        {
            string g = (given ?? "").Trim().ToLowerInvariant();
            if (Kinds.ContainsKey(g)) return g;
            string best = "page";
            int at = int.MaxValue;
            foreach (KeyValuePair<string, Regex> w in Words)
            {
                Match m = w.Value.Match(brief ?? "");
                if (m.Success && m.Index < at) { at = m.Index; best = w.Key; if (Regex.IsMatch(brief.Substring(m.Index + m.Length), @"^s?\s+(?:\w+\s+)?(?:app|tracker|editor|dashboard|planner|manager|program|tool|maker|player|viewer|organi[sz]er)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) best = "app"; }
            }
            return best;
        }

        static readonly Regex Visited = new Regex(@"\b(web ?site|landing page|home ?page|blog|portfolio|online shop|web ?shop)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly Regex[] Jobs =
        {
            new Regex(@"\b(front ?desk|reception(?: desk)?|back ?office|admin|staff|employees|(?:my|our|the) team|(?:for|at) (?:the|our) (?:office|counter|till|workshop|warehouse|kitchen))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            new Regex(@"\b(look(?:ing)?(?: \w+){1,3} up|look(?:ing)?[ -]?up|find (?:a|the|any) (?:member|customer|client|patient|order|guest|student|tenant)|search (?:for|through|by) )", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            new Regex(@"\b(mark(?:ing|ed)?\b.{0,40}\b(?:paid|done|sent|returned|finished|ready|completed?|read|shipped|arrived|watered)|check(?:ing)?(?: \w+){0,3} (?:in|off)\b|tick(?:ing)?(?: \w+){0,3} off)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            new Regex(@"\b(overdue|unpaid|(?:is|are|who(?:'s|\u2019s)?|which(?: \w+){0,2}) late|late (?:with|on|payments?|returns?|fees?)|due (?:today|back|this week)|(?:hasn|haven)['\u2019]t paid|who (?:still )?owes?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            new Regex(@"\b(keep(?:ing)? track|track(?:ing)? (?:my|our|the|which|who|what|how)|manag(?:e|ing) (?:my|our|the)|log (?:my|our|the|each|every)|inventory|stock levels?|roster|what (?:is|are|\w+) (?:running )?low)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            new Regex(@"\b(add|enter|edit|change|update|remove|delete)(?:, \w+)*,? (?:and|or) (?:add|edit|change|update|remove|delete)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            new Regex(@"\bwho (?:has|have|is|are|comes?|works?|needs?)\b.{0,40}\b(today|tonight|tomorrow|this week|now)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
        };

        internal static bool Worked(ToolContext ctx, string brief)
        {
            StringBuilder said = new StringBuilder(brief ?? "");
            if (ctx != null && ctx.Session != null) foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "user" && !m.Hidden && m.Text != null && m.Text.Length < 6000) said.Append('\n').Append(m.Text);
            return Worked(said.ToString());
        }

        internal static bool Worked(string text)
        {
            if (Visited.IsMatch(text)) return false;
            int n = 0;
            foreach (Regex r in Jobs) if (r.IsMatch(text)) n++;
            return n > 1;
        }

        public static string For(ToolContext ctx, string kind)
        {
            bool known = Known(ctx), told = Said(ctx, "\n" + Kinds[kind].Substring(0, Kinds[kind].IndexOf('\n') + 1));
            if (known && told) return "You have the design guide above. Decide this one's own world and look first, then build it.";
            return known ? Kinds[kind] : Title + "\n\n" + Common + "\n\n" + Kinds[kind] + "\n\n" + (Finished.Contains(kind) ? "" : Build + DesignParts.List() + "\n") + After;
        }

        public static string Sample(bool program)
        {
            return program ? "{\"screen\": \"focus\", \"headline\": \"Days left\", \"name\": \"Days left\", \"button\": \"Add a date\", \"list\": \"Lapland by train | 18 days | Tuesday 12 January\\nAino's birthday | 40 days | 3 February, turns 7\", \"path\": \"DaysLeft.cs\"}"
                : "{\"screen\": \"table\", \"headline\": \"Invoices\", \"name\": \"Kontti\", \"links\": \"Invoices, Customers, Settings\", \"button\": \"New invoice\", \"columns\": \"Customer, For, Amount, Status\", \"list\": \"Lumi Oy | Web design, November | 1 240.00 \u20ac | paid\\nKahvila Runo | Menu, spring | 320.00 \u20ac | overdue\", \"fonts\": \"Familjen Grotesk 400 700\", \"path\": \"index.html\"}";
        }

        public static string Late(ToolContext ctx, string file, string content)
        {
            if (!ctx.Cfg.BrowserAllowed || ctx.Cfg.ContextTokens < 16000 || content == null || content.Length < 2500) return null;
            string f = file.ToLowerInvariant(), low = content.ToLowerInvariant();
            if (f.EndsWith(".cs", StringComparison.Ordinal) && Known(ctx) && Regex.IsMatch(content, @"\bXamlReader\b|\bApplication\.Run\(") && Regex.IsMatch(content, @"static (?:void|int) Main\(") && ctx.Session.Nudged.Add("scratch"))
                return "This window was written from scratch, and those come out like everyone's. Unless the user described exactly this look, send design with screen, headline, name, list, button and a new .cs file as path, move your logic into the program it writes, and delete this one. Like this: " + Sample(true);
            if (!f.EndsWith(".html", StringComparison.Ordinal) && !f.EndsWith(".htm", StringComparison.Ordinal)) return null;
            if (low.IndexOf("<body", StringComparison.Ordinal) < 0 || (low.IndexOf("<style", StringComparison.Ordinal) < 0 && low.IndexOf("stylesheet", StringComparison.Ordinal) < 0 && low.IndexOf("tailwind", StringComparison.Ordinal) < 0)) return null;
            bool known = Known(ctx);
            if (known && (ctx.Session.Plan != null || !ctx.Session.Nudged.Add("scratch"))) return null;
            bool made = Regex.IsMatch(low, @"localstorage|<dialog|contenteditable|draggable|<input|<textarea|<select") && Regex.IsMatch(low, @"addeventlistener|onclick|onsubmit");
            string kind = Regex.IsMatch(low, @"class=.(slide|deck)\b") ? "slides" : Regex.IsMatch(low, @"class=.sheet\b") ? "sheet" : low.IndexOf("@page", StringComparison.Ordinal) >= 0 ? "document" : made ? "app" : "page";
            string again = kind == "document" ? "Check this against it, improve it, then check it with design before you answer." :
                "Pages written from scratch come out like everyone's, so don't polish this one. Unless the user described exactly this look, send design with " + (kind == "app" ? "screen, headline, name, list with real content, links, button" : "headline, name, line, button" + (kind == "page" ? ", links" : ", format") + ", with a photograph found by pictures") + ", fonts and a new path, move your content and your logic into the file it writes, and delete this one.";
            if (known) return kind == "document" ? null : again + (kind == "app" ? " Like this: " + Sample(false) : "");
            return "You haven't read the design guide in this chat, so here it is. " + again + "\n\n" + For(ctx, kind);
        }

        const string Common = @"What decides, in this order: what the user asked for; the look the project already has (design.md or a similar file, its CSS, components, colours, fonts); then this guide. In an existing project read its styles first and stay inside them.
Beautiful first, unusual second. Screens people know from elsewhere (a shop, an inbox, settings, a player) keep the layout people know.

The way, in this order
1. Strip. One message and one main action for each screen or sheet. Before adding anything ask what can go: a second button, a line that repeats the heading, a label above it, boxes, dividers, an icon beside every text. Ask what the thing can do by itself: send after the last digit, fill in what is known, suggest a value.
2. Put it in its own world. The subject becomes the ground everything stands on: a run lies on its map, a flight in its sky, a thank-you note is a letter, a concert is the instrument seen from above. Test it: with another name on it, would it still work? Then it is too general.
3. Order. Work it out in plain boxes before choosing colours and typefaces. The one thing that matters is much bigger than feels normal; the rest is small, quiet, at the edges. Half close your eyes: one thing stands out, not three.
4. Craft: colour, type and space as below.
5. Movement, planned together with the layout and not added at the end. It is half of what makes a design feel finished: how a screen opens, how it answers the hand, how it shows what changed, and one big moment, mostly where a task ends.
6. One detail people want to show others. Only one, and only this subject could have it.

Pictures
- Real photographs, prints or paintings. The user's own first. Otherwise call design with pictures and two or three plain words for the thing itself: it finds free ones, shows them to you and saves the ones you take, with their credit.
- Code may draw flat surfaces (water, land, areas of a plan), icons, charts and diagrams. It never draws things everybody knows: boats, people, animals, tools, food, buildings. The more parts a thing has and the bigger it stands, the sooner it looks fake. Take a photograph of it, cut out with the image tool (cutout) if it has to stand free, or leave it out.
- One big picture beats five small ones. If it carries the design it fills the screen or sheet to its edges, and the headline stands inside it: in a calm place (take says where), or partly behind the subject. The call with headline does all that for websites, posters and title slides. By hand: lay the cut-out subject over the headline in the same position and cover at most a third of the letters. Never a box behind the headline: if no place is calm, darken or lighten the picture itself towards that side, or choose another picture.
- Choose the picture before the colours and take them from it. Crop hard. Pictures in one design get the same treatment.

Colour
- White (#fff) or a real black (#0c0c0d) fills 60 to 86 % of the screen, a plain shade of exactly that 8 to 36 %, one strong colour 1 to 8 %, and that one only marks what can be pressed. Or one full, clear colour is the whole ground, with real black or white on it.
- Never cream, beige, sand, brown, a pastel haze or an almost white tint, unless the user asked for it. Text is real black or real white, not dark grey or dark brown on something pale.
- The colour comes from the subject itself: its sign, its paint, its material. Flat and strong. Greys on white and black are plain, without a tint; on a coloured ground the quieter text is black or white with a little of the ground showing through.
- Contrast 4.5:1 for text, 3:1 for large text and the edges of controls, over pictures too.
- On dark grounds what lies in front is lighter, with a thin light edge. On light ones a soft shadow of several layers, only under what really floats. No glow.

Type
- One or two families with clear jobs, chosen for the subject. Every size comes from one scale: 16 px for text, bigger steps times 1.5 (24, 36, 54, 81, 122), smaller ones divided by 1.2 (13.5), and as few of them as possible. Set sizes far apart: the title or the figure huge, its label small and quiet beside or under it. Line height 1.1 for headlines, 1.3 for small headings, 1.6 for text.
- Text on the left, 45 to 75 characters a line, regular weight; bold only where it has to stand out. No word alone on the last line of a heading (text-wrap: balance). Figures in columns: tabular, on the right.
- These make a design look generated: Inter, Roboto, Arial, Open Sans, Lato, Poppins, Montserrat, DM Sans, Manrope, Plus Jakarta Sans, Geist, Space Grotesk, Space Mono, JetBrains Mono, Syne, Instrument Serif, Instrument Sans, Newsreader, Fraunces, Playfair Display, DM Serif Display, Bricolage Grotesque.

Space
- Never the same gap everywhere: between groups at least twice the gap inside one, more above a heading than below it. Steps from one list: 4 8 12 16 24 32 48 64 96 128.
- As few left edges as possible: move things onto a line that is already there. Menu, sections and the foot of a page start on the same one. Centre icons by eye, with a little less padding on the side where one sits.
- A corner inside a corner: outer radius minus border minus padding, but not under half the outer one. Separate with space first, then a tone, then a line that is partly transparent.
- Empty space is what makes people look at the one thing. Hide everything else for a moment: if it gets stronger, leave things out.

Movement. A design in which things only appear and disappear is not finished. Plan these five before you build, then build all of them
- The opening, once, about a second and a half: the ground first and settling, then the parts, the headline last with its lines rising out of a mask. Every move begins before the last one ends.
- Answering the hand: buttons give way to .97, menus and dialogs grow out of the button that opened them and go back into it, one tooltip travels from button to button, what is dragged follows the finger while its neighbours make room, layers part with the pointer, pointing at one row lets the others step back.
- Showing what changed: digits roll, a curve bends into its new values, a new row opens the gap it lands in, a deleted one falls out, sorting moves the rows to their places, what was chosen becomes the headline of the page it opens, steps slide in from the side they come from, a tick draws itself, a wrong entry shakes.
- Moving through a page: the big picture goes slower than the page and the subject in front of it faster, and one scene is driven by scrolling. Not everything fading in.
- The moment: one, that only this subject could have and that people show to others. The form becomes the ticket, colour spreads from the finger, the letter slides into its envelope.
- Everyday answers stay under 300 ms, and leaving is faster than coming; the opening and the moment may take longer. Ease-out for what comes and goes, ease-in-out for what travels, a spring only after dragging, own curves, paths in an arc, from scale .95 and never from 0. Move with transform and opacity. Keys and what people do a hundred times a day answer at once. With animations switched off everything is still there and looks finished.

Words. People notice machine text at once
- Write what a person who does this work would tell a customer: what it is, what happens, how long, how much, when, where. Every line carries a fact, a step or a choice. A line that only sounds good goes.
- Never: saying first what it is not (""not just X, but Y"", ""No X. No Y. Just Z.""); sayings that sound deep (""at its core"", ""where X meets Y""); run-ups (""Meet"", ""Introducing"", ""Whether you're""); three adjectives in a row; a line under a heading that says the heading again; praise without a fact (seamless, effortless, crafted, curated, thoughtful, genuine, timeless, elevate, unlock); endings like "", ensuring ...""; dashes as glue; exclamation marks.
- Headings say the thing itself, in sentence case, without a full stop. Buttons say what happens. Call sections and buttons what people look for (Opening hours, Prices, Book a time), never something clever that only makes sense afterwards. Sentences differ in length. Use the words of the trade and an odd true detail.
- Never invent customers, quotations, ratings, figures, awards, prices or addresses. Leave a visible gap like [price] and list the gaps in your answer.

Signs of a generated design. Leave them out unless the user asks for them
- Purple to blue; cream, beige or paper tones, with or without a serif; near-black with one neon colour; dark gradient heroes, glows, liquid glass, dot grids.
- Small spaced-out capitals above headings, pills and tags, one word of a headline in italics or another colour, a line under every title, 01 02 03 where nothing is a sequence, monospace labels.
- Three equal cards with icons, everything in bordered boxes, a coloured bar down the side, rows of big numbers, decorative flow charts, invented dashboards.
- Pulsing dots, sparkles, emoji, an arrow on every button, dots between words, strips that scroll forever, everything fading in, cards that lift. Or no movement at all.
- The first letter of the name on a coloured square as logo or icon. Without a real logo the name stands in its typeface, and the icon shows the thing itself.
- Dithering, ASCII art, pixel loaders, Renaissance or Monet pictures, disco balls: used up.";

        static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>
        {
            { "page", @"Web pages
- The way: find the photograph (pictures, take). Then one call with headline, name, line, button, links, fonts, parts and path: it works the first screen out from the photograph in several layouts, the best one is taken, and the page is written with typefaces, colours, type sizes and distances for everything below. Write the sections into it with edit_file, then check it with path. In a project with its own framework give a file of that project as path and you get the code instead. Nothing to photograph? Leave picture out and send colours, then big letters carry it.
- A page about an app, a program or a site shows the thing itself, never a stock photograph of somebody holding a device. Is there one already, take a screenshot of it. If not, make its main screen first: screen, headline and list with entries people would really have, in a file of its own (path app.html). Then send the call for the page with picture: app.html. For a phone app it stands there as a phone.
- The photograph decides how good the page gets: one clear subject seen whole (somebody at work, an animal, the thing itself), calm ground around it, 1400 px wide or more. No office stock, no crowd of small things. Look twice if the first search has nothing like that.
- The headline says what it is, and where if that matters, the way a sign over the door would: at most seven words, no slogan. The line below it carries the facts.
- Sections: only as many as there is something to say, each in the form its content asks for. A price list or menu: prices. Text: words. A real order of things: steps. A second good photograph: split or wide. Things with a picture each: catalogue. Questions people really ask: accordion. The last one stands in <footer class=""end"">: what people should do (contact, or booking when they choose a day) or when and where they find it (hours, address).
- Say each thing once: a price, a time, an address stands in one place of the page. With few facts the first screen and the contact are the whole page. A form without an address sends nothing and says so by itself: ask the user for the address in your answer.
- Movement that is there already: the opening, layers that part with the pointer, a headline that sinks behind the subject, photographs that drift in split and wide, price lists whose other rows step back, an end that is uncovered, a form that turns into its confirmation. Don't add an entrance to every section.
- The moment is yours to choose, as one of the parts, right after the first or second section. Before and after (painting, restoring, cleaning, hair): divider. One place in two states (day and night, outside and inside): lens. Three to six things with a good picture each: fan. More pictures: zoom. A list of names with a picture each: follow. Departures, a programme, today's prices: flap. Something made in steps: stage. A route or a development: scrub. Something visitors work out: a small calculator with numbers. Nothing to show? Then the opening is the moment, and that is enough.
- Anything you add: laid out at 360 px first, grids with minmax(min(100%, 18rem), 1fr), no fixed widths, media with width and height, 44 px to hit, hover only inside @media (hover: hover), colours and distances from the variables that are there.
- Links go somewhere. A button that sends can't be pressed twice. An error stands at its field and says what to do. An empty screen offers the first step. One h1, headings in order." },
            { "app", @"Web apps, panels, interfaces and programs
- The way for anything that runs in a browser: one call with screen, headline, name, list (real content, all of it), links, button, fonts and path. It works the screen out in several looks, a second designer chooses one, and the file is written with typefaces, colours, icons, menu, phone version, movement and what people expect to work: menus, dialogs, search, dragging, undo, keeping what was entered. Then one call for every other entry of the menu, all in one turn, with the same path. An admin panel is dashboard, table, people, record, settings and signin. Never write a screen by hand that one of these makes. If some state has to be seen at once (what is late, what is unpaid), give watch. Like this:
{""screen"": ""table"", ""headline"": ""Orders"", ""name"": ""Pelikaani"", ""links"": ""Orders, Products, Customers, Settings"", ""button"": ""New order"", ""columns"": ""Order, Customer, Total, Status"", ""list"": ""2291 | Amara Okafor | 184.00 € | paid\n2290 | Jun Watanabe | 72.00 € | sent"", ""fonts"": ""Familjen Grotesk 400 700"", ""path"": ""index.html""}
Then build the logic in it with edit_file and check it with path. In a project with its own framework give a file of that project as path and you get the code instead.
- Write down first what people come to do, what they do most often, and what they must never lose. The first screen is that task, not a welcome page and not an overview nobody asked for. If they come to read one thing (how long until, how much is left, what now, what is playing), it is focus: the nearest or present one huge, the others small below it, and adding and taking away in the same place. A dashboard only if somebody decides something from the figures.
- The thing people work on fills the window: the map, the page, the list. Controls float on it or keep to one edge. One main button per screen; what is needed once a month goes into a menu.
- Take work away before you design it: send after the last digit, fill in what is known, suggest the usual value, remember the last choice, notice pasted text. Undo instead of asking whether they are sure. Settings that nobody would change stay out.
- States are part of the design: empty with the first step in place, loading that keeps the place, an error at its field that says what to do, done. What people do shows at once and is saved behind it, and it is still there after a reload.
- What you add moves like what is there: flip moves things to their new places, drop lets one fall out, roll turns figures, shake says no, tell shows what happened with a way back. The best moment belongs to the finished task: build it for this app (the parcel closes, the plan locks into place, the day fills with colour).
- Everything works with the keyboard: Tab in order, Enter, Esc, the shortcuts people try. Rows 36 to 56 px, the chosen one in a tone, not in a box. Long names are cut, file names in the middle. Figures on the right, same width, the unit once.
- What to leave out: a card around everything, a card inside a card or a tinted column (in a board the cards stand free on the ground), a coloured icon in a tile beside every heading, four figures in a row at the top, a chart without a question, an avatar for people who aren't there, badges, greetings with the time of day.
- A program with a window of its own on Windows: the same call with a new .cs file as path (no fonts needed). It writes a complete WPF program that compiles with the csc every Windows has, with the window worked out in several looks, light and dark by the Windows setting, its own controls and a small window for adding things. list, table, dashboard, settings and focus are ready made. Most small programs are one of two: focus (one thing huge, the rest below it) or list and table (many things to keep). A program that is there already keeps its framework: the parts wpf, winforms and tkinter bring what makes it sharp and calm." },
            { "sheet", @"Posters, flyers, posts, covers
- The way: find the photograph (pictures, take). Then one call with headline, line (the facts separated by semicolons), format and fonts: it works the sheet out from the photograph in several layouts, a second designer chooses one, and the finished sheet is written. No photograph fits? Leave picture out and send colours, then the letters fill the sheet.
- One subject, one to four words huge, the facts at the foot. What, when, where, how much: check that all that people need are there. It has to work from across the street and again up close.
- A menu, a price list, a programme, a timetable: the same call with list, which holds every entry, and pages. It fits the type to the pages and works out several layouts, with the photograph if there is one, or with colours and big letters.
- Other sheets with a lot of text (a business card, an invitation, a leaflet) are set by hand: one HTML file with a <section class=""sheet""> in its real size (part: sheet), one typeface used well, big differences in size, everything on two or three left edges, prices and times in a column of their own. A photograph fills one side or half of it to the edges, or stays out.
- Sizes: A3 297 x 420 mm, A4 210 x 297, A5 148 x 210, card 85 x 55, US letter 8.5 x 11 in; post 1080 x 1350 px, square 1080 x 1080, story 1080 x 1920, link picture 1200 x 630. At least 7 pt on paper, 2 % of the width on screens.
- Check it with path, then save it with save_as: .pdf for printing, .png for screens." },
            { "slides", @"Slides
- The way: work out what people should know at the end and the five to twelve thoughts that lead there. Find a photograph for the title (pictures, take). Then one call with headline, line, format ""slides"" and fonts: it writes the file with the title slide and the styles for all kinds of slides, and shows you the kinds. Add the others with edit_file.
- One thought per slide, and the title says it as a sentence, not as a topic. Under 40 words. The evidence is the slide: one chart from real figures, one photograph, one number, large. Label a line at the line instead of in a legend.
- Change the kind of slide: a loud one after two or three quiet ones, a picture where one says more than text. Never two text slides in a row.
- Charts are SVG from real figures with viewBox=""0 0 1152 460"", text in it 20 px or more, lines and marks in var(--accent), the rest in var(--ink) and var(--soft), room for every label.
- A drawing explains one relation: what pushes what, what turns around what. Check the facts first: where does each arrow really begin and end, what is far bigger than what. It fills the frame to its edges, text in it is 24 px or more and stands beside its thing without a line leading there, arrows only where something moves. The same thing has the same size, place and colour on every slide that shows it.
- Check it with path, then save it with save_as as .pdf. If the user wants to go on editing it in PowerPoint, write Markdown to a .pptx file instead." },
            { "document", @"Documents
- Long text for paper or PDF: the part report. 10 to 11 pt, 60 to 70 characters a line, margins of 20 mm and more, page numbers from page two.
- The first page says what came out, not what follows. Headings carry the message. Tables with few lines, figures on the right, the unit in the heading, a caption that says what to see.
- Check it with path, then save it with save_as as .pdf. If the user wants to go on editing it in Word, write Markdown to a .docx file instead.
- A PDF somebody already has can't be restyled in place. Read its text with read_file, take its pictures out with the pdf tool, and set it new." },
            { "video", @"Videos
- First write down the one thing people should have seen at the end, then the shots that show it, each with its length. For a page or a feed 15 to 40 seconds. The first two seconds show the thing itself: no logo, no title card, no empty desktop.
- One thing per shot, and it fills the frame: go closer than feels normal, crop away what isn't needed. Cut as soon as it is understood. Lengths differ, from about 1.5 to 5 seconds: long where there is something to watch, short in a row where it speeds up. Cut in a movement. Plain cuts; fade only where time passes.
- Real recordings beat stills. A still picture stays short, and not every still gets the same slow zoom.
- Words only where the picture doesn't say it: at most six at a time, one typeface, one place, at least 5 % of the height (4 % in vertical videos), long enough to read them twice. Dark or light by what lies behind them, never in a box. In vertical videos keep the top 8 % and the bottom 17 % free, because the apps put their buttons there.
- What people see they should hear: a click, a door, water. Recorded sounds, not synthetic beeps. Music begins with the first picture, lies well under a voice, and ends on purpose with the last picture instead of being cut off.
- The end is the reward: the finished thing, still for two or three seconds, with the name or the address if people need it.
- edit_media puts it together. Check the finished file with path: it lists the shots, shows frames and says what drags." },
            { "picture", @"Edited pictures
- Decide what the picture is about and crop until that is clearly the biggest thing. Leave room in the direction somebody looks or moves. Don't crop through joints, tips or letters. Level the horizon.
- Light first, then contrast, then a little colour, and stop before anybody sees that something was done: skin stays skin, white stays white, no bright line along edges. Pictures of one set get the same treatment.
- A subject put on another ground needs clean edges, light from the same side, the same sharpness and warmth as the ground, and a soft shadow where it stands. If those don't fit, choose another ground instead of forcing it.
- Pictures with words (a thumbnail, a post, a cover) are designed as a sheet: headline with the picture and the format. The image tool sets plain type only.
- The original stays as it is. Save at the size it is used in, at least 1080 px wide for screens and 300 px for every 25 mm on paper. Check it with path." }
        };

        static readonly HashSet<string> Finished = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "video", "picture" };

        public static string Nudge(ToolContext ctx, string kind)
        {
            if (ctx == null || ctx.Session == null || ctx.Session.IsHelper || !ctx.Cfg.BrowserAllowed || ctx.Cfg.ContextTokens < 16000 || Known(ctx) || !ctx.Session.Nudged.Add(kind)) return "";
            if (kind == "document") return "\ndesign with path shows its pages and says what is wrong with them. Worth it when other people get this document.";
            return "\nIf people are going to look at this: design with a brief and kind \"" + kind + "\" gives the guide, and design with path says what is wrong with the result.";
        }

        const string Build = @"Building it
- Ready parts are tested code for what is easy to get wrong, movement included. Ask for the ones you need with parts: ""prices, contact"":";
        const string After = @"- When it is built call design with path (the file, its local address, or window for a program). It opens it, measures it, reads the words, shows it to you, and a second designer and a copy editor say what they think. Put it right and check again before you answer.
- Your answer says what you made, where it is and what you still need from the user. The checks, the second designer and the copy editor stay out of it.";

        static readonly string[] Faces =
        {
            "Familjen Grotesk throughout",
            "EB Garamond with IBM Plex Sans for controls",
            "Anton, very large, with Work Sans",
            "Jost throughout",
            "Big Shoulders with Libre Franklin",
            "Nunito with Nunito Sans",
            "Libre Franklin throughout, very heavy headlines",
            "Archivo Narrow with Source Sans 3",
            "Archivo 800 wide with Archivo",
            "Abril Fatface with Karla",
            "Rozha One with Work Sans",
            "Ultra with Overpass",
            "Zilla Slab with Fira Sans",
            "Chivo throughout, black headlines",
            "IBM Plex Mono for figures with IBM Plex Sans"
        };

        internal static readonly string[] ProgramFaces = { "Archivo 800", "Zilla Slab 700", "Big Shoulders 800", "Nunito 900", "Libre Franklin 900", "Abril Fatface 400", "Familjen Grotesk 700", "Jost 700", "Josefin Sans 700", "Chivo 900", "Alegreya Sans 800", "Rajdhani 700", "BioRhyme 800", "Overpass 900", "Work Sans 800", "Eczar 800", "Archivo Narrow 700", "Fira Sans 800", "Karla 800", "PT Serif 700" };

        static readonly string[] Colours =
        {
            "midnight #0A1533 and tangerine #FF8F45",
            "navy #053142 and turquoise #50E7D4",
            "plum #441C3B and persimmon #F2733F",
            "emerald #0C3F31 and mint #60DFB4",
            "black cherry #3D0D13 and coral #F4737E",
            "cobalt #122A96 and ice #9FE6FF",
            "black #0C0C0D and red #E4002B",
            "sea chart: blue #0B2F4F, land yellow #FFD02E, magenta #D4006F",
            "black #0A0A0B and signal yellow #FFC400",
            "deep green #00382A and signal green #19C37D"
        };

        public static string Starts(string kind)
        {
            Random pick = new Random();
            StringBuilder sb = new StringBuilder();
            if (kind == "picture") return "";
            sb.Append("\n- typefaces on Google Fonts: ").Append(Three(Faces, pick));
            if (kind != "page") sb.Append("\n- colours, if the subject has none of its own: ").Append(Some(Colours, pick, 4));
            return sb.ToString();
        }

        static string Three(string[] from, Random pick) { return Some(from, pick, 3); }

        static string Some(string[] from, Random pick, int count)
        {
            List<string> l = new List<string>(from), r = new List<string>();
            for (int i = 0; i < count; i++) { int k = pick.Next(l.Count); r.Add(l[k]); l.RemoveAt(k); }
            return string.Join("; ", r.ToArray());
        }
    }
}
