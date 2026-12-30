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
            new KeyValuePair<string, Regex>("document", new Regex(@"\b(report|document|letter|cv|resume|r\u00e9sum\u00e9|proposal|invoice|receipt|quote|quotation|offer|brochure|handout|white ?paper|contract|agreement|terms|minutes|manual|instructions|handbook|memo|application form|registration form|form to (?:print|fill)|worksheet|statement|pdf|word (?:file|document)|docx)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
            new KeyValuePair<string, Regex>("app", new Regex(@"\b(program|desktop|windows app|wpf|winforms|tkinter|gui|ui|interface|dashboard|(?:web ?)?app|(?:admin|control|server|host(?:ing)?|management|user|client|customer) (?:panel|console|area|portal)|panel|console|monitor(?:ing)?|manager|back ?office|crm|inbox|kanban|tool window|settings|editor|tracker|player|planner|to-?do list|calculator|converter|timer|stopwatch|countdown|chat window|login|sign-?up form|booking form)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
            new KeyValuePair<string, Regex>("page", new Regex(@"\b(web ?site|web ?page|landing page|home ?page|page|site|shop|blog|portfolio|html)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        };

        static readonly Regex Lettered = new Regex(@"\b(cover|poster|flyer|leaflet|banner|thumbnail|invitation|business card|album|book|podcast)\b[\s\S]*\b(title|headline|name|words?|text|called|says?|saying)\b|\b(title|headline|name|words?|text)\b[\s\S]*\b(cover|poster|flyer|leaflet|banner|thumbnail|invitation|business card)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Kind(string brief, string given)
        {
            string g = (given ?? "").Trim().ToLowerInvariant();
            if (g == "picture" && Lettered.IsMatch(brief ?? "") && !Regex.IsMatch(brief, @"\b(?:no|without) (?:any )?(?:words?|text|title|writing|letters)\b", RegexOptions.IgnoreCase)) return "sheet";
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
            if (kind == "video") return FilmGuide.For(ctx, ctx.Session.DesignBrief ?? "");
            if (kind == "picture") return PhotoGuide.For(ctx);
            if (kind == "document") return Said(ctx, PaperGuide.Title + "\n") ? "You have the guide for documents above." : PaperGuide.For(ctx);
            bool known = Known(ctx), told = Said(ctx, "\n" + Kinds[kind].Substring(0, Kinds[kind].IndexOf('\n') + 1));
            if (known && told) return "You have the design guide above. Decide this one's own world and look first, then build it.";
            string own = Kinds[kind] + (Filling(kind, null).Length > 0 ? "\n\n" + Filling(kind, null) : "");
            return known ? own : Title + "\n\n" + Common + "\n\n" + own + "\n\n" + (Finished.Contains(kind) ? "" : Build + DesignParts.List() + "\n") + After;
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
                return "If this is a design of your own, or the user described this look, go on and check it with window when it runs. If it came out like everyone's window, design has a start: screen, headline, name, list, button and a new .cs file as path give a program with its own controls, light and dark, and your logic moves into it. Like this: " + Sample(true);
            if (!f.EndsWith(".html", StringComparison.Ordinal) && !f.EndsWith(".htm", StringComparison.Ordinal)) return null;
            if (Regex.IsMatch(content, @"\bfilm\.(to|from|fromTo|set|cue|draw|view|at|pointer|flow|count|type|frame|beat|sound|seconds|width|height)\b") && Said(ctx, FilmGuide.Title + "\n")) return null;
            if (low.IndexOf("<body", StringComparison.Ordinal) < 0 || (low.IndexOf("<style", StringComparison.Ordinal) < 0 && low.IndexOf("stylesheet", StringComparison.Ordinal) < 0 && low.IndexOf("tailwind", StringComparison.Ordinal) < 0)) return null;
            bool known = Known(ctx);
            bool made = Regex.IsMatch(low, @"localstorage|<dialog|contenteditable|draggable|<input|<textarea|<select") && Regex.IsMatch(low, @"addeventlistener|onclick|onsubmit");
            bool paper = low.IndexOf("@page", StringComparison.Ordinal) >= 0, slides = Regex.Matches(low, @"class=.(?:[\w-]+ )*slide\b").Count > 1;
            if (known || paper && !slides && Said(ctx, PaperGuide.Title + "\n")) return null;
            string kind = slides ? "slides" : Regex.IsMatch(low, @"class=.sheet\b") ? "sheet" : paper ? "document" : made ? "app" : "page";
            return "You haven't read the design guide in this chat, so here it is. Keep what is good in the page, put the rest right with it, and check the page with design before you answer.\n\n" + For(ctx, kind);
        }

        const string Common = @"What decides, in this order: what the user asked for; the look the project already has (design.md or a similar file, its CSS, components, colours, fonts); then this guide. In an existing project read its styles first and stay inside them.
Beautiful first, unusual second. Screens people know from elsewhere (a shop, an inbox, settings, a player) keep the layout people know.
You are the designer. The starts and parts in here are finished work for what should look ordinary because people know it that way: a settings page, a list of customers, a form, opening hours. Nothing here is a kit to put together, and nothing obliges you to use it. What this subject has that others of its kind don't, you lay out and write yourself, and you take a start apart where it stands in your way. Put your own layout on solid ground: the part base (colours, sizes, distances, buttons, focus), typefaces saved with fonts, icons from icons, and in an app the frame of a start with your screen as a <main> of its own. Then the idea is yours and the craft is not left to chance. The check looks at the result, not at how it was made.

Three decisions first. They are yours, and they come from the subject and from why people come, never from habit
1. What it is. Either people work in it (a panel, a dashboard, an editor, an inbox, a tool, also in a browser): then it opens with the work itself, in rows, controls and states, without a title picture. Or people visit it to see, look up or read something: then it is a page, a sheet, slides.
2. How loud. Loud is for what wants to be noticed by strangers: a concert, a festival, a brand, a launch, food, a place to travel to. One picture or huge letters fill the first screen. Plain is for what people look up: a club, a school, a clinic, a craftsman, a service, hosting, a neighbourhood, a hobby. A title of 32 to 50 px, what people need at once, a photograph beside it if there is a good one. Quiet is for reading and for work: titles of 20 to 32 px, and the content starts right away. Most things are plain. A dog park that opens like a fashion brand is as wrong as a concert that looks like a form.
3. How much. Some things win from being short: a sauna, a café, one evening. One screen, the facts, the way there. Others look empty that way, because people come to compare, to look things up and to check before they trust: hosting, a clinic, a school, a shop, an association. They get everything people ask, in good order: the offers line by line, what is included, how it goes, limits, who is behind it, questions, contact.
Test it: with another name on it, would it still fit? Then it is too general. Two subjects never end up with the same page.

From the subject to the idea. This is how the best designers get there. Learn the thinking, not the examples, and then do the best you can for this one
- They look at what the subject itself is made of and let that be the screen. The summary of a run is its map, as big as the window, with three figures on it. Signing in to a flight service happens above the clouds. A thank-you is a letter, not a box with a tick.
- They find the one thing people came for and give it the room others give to five. The rest is small and calm, and there when it is wanted.
- They take steps away: a form that fills itself in, a choice in place of typing, the result before anybody presses a button.
- They let one control belong to the subject, so that using it is a pleasure: the hour that is dragged along the curve of the day, the seat that is picked on the plan.
- They make the end the best part. The booking turns into the ticket, the last task clears the day.
- They draw several answers that are really different, keep the one that would look wrong for anybody else, and work on it until no gap, edge or movement is left to chance. An ordinary answer is right where people want something ordinary, and it is finished with the same care.

Then
- Every line, picture and control is there because somebody needs it. No second button that does the same, no line that repeats the heading, no label above it, no box around what space already separates. Ask what the thing can do by itself: send after the last digit, fill in what is known, suggest a value.
- One thing on each screen is clearly the most important, by its size, place or colour. In a loud design it is huge. In a plain one it is simply first and clear, and the rest is easy to scan.
- A subject has a world: its colour, its material, its words, its signs. Take from there. A loud design can stand in it altogether (a flight in its sky, a thank-you note as a letter); a plain one needs only the right colour, the right words and one detail that shows somebody knows the subject.
- Movement is planned together with the layout and not added at the end.

Pictures and icons
- A photograph is worth its place when it shows what people want to see, and only a good one: the thing itself, this kind of place, somebody at work. For one particular game, program or product take pictures of exactly that one, never those of something similar. The user's own first; pictures finds others, shows them and saves the ones you take, and image takes any address on the web. If there is no good one of exactly this, leave it out. A page stands well on type, colour, icons, a list of real things, a table or a chart, and a photograph that only half fits makes it look bought.
- icons gives you any number of icons by name, all in one line weight that follows the typeface. They help people find their way: beside facts (when, where, how much), at the ways into a site, on controls and states, in what is included. One style, one size in a row. Not a coloured tile with an icon above every heading.
- Code may draw flat surfaces (water, land, areas of a plan), icons, charts and diagrams. It never draws things everybody knows: boats, people, animals, tools, food, buildings. The more parts a thing has and the bigger it stands, the sooner it looks fake.
- A picture that carries a loud design fills the screen or sheet to its edges, with the headline inside it: in a calm place (take says where), or partly behind the subject. Never a box behind the headline: if no place is calm, darken or lighten the picture itself towards that side, or choose another picture. In plain and quiet designs a picture stands beside or under the words in its own proportions.
- Choose the picture before the colours and take them from it. Crop hard. Pictures in one design get the same treatment.

Colour
- White (#fff) or a real black (#0c0c0d) fills 60 to 86 % of the screen, a plain shade of exactly that 8 to 36 %, one strong colour 1 to 8 %, and that one only marks what can be pressed. Or one full, clear colour is the whole ground, with real black or white on it.
- Never cream, beige, sand, brown, a pastel haze or an almost white tint, unless the user asked for it. Text is real black or real white, not dark grey or dark brown on something pale.
- The colour comes from the subject itself: its sign, its paint, its material. Flat and strong. Greys on white and black are plain, without a tint; on a coloured ground the quieter text is black or white with a little of the ground showing through.
- Contrast 4.5:1 for text, 3:1 for large text and the edges of controls, over pictures too.
- On dark grounds what lies in front is lighter, with a thin light edge. On light ones a soft shadow of several layers, only under what really floats. No glow.

Type
- One or two families with clear jobs, chosen for the subject. Every size comes from one scale: 16 px for text, smaller ones divided by 1.2 (13.5), bigger steps times 1.5 in loud designs (24, 36, 54, 81, 122) and times 1.25 in plain and quiet ones (20, 25, 31, 39, 49), and as few of them as possible. In a loud design sizes stand far apart: the title or the figure huge, its label small and quiet beside or under it. Heavy, narrow and very wide faces are for loud designs; plain and quiet ones take one calm family, bold only in the headings. Line height 1.1 for headlines, 1.3 for small headings, 1.6 for text.
- Text on the left, 45 to 75 characters a line, regular weight; bold only where it has to stand out. No word alone on the last line of a heading (text-wrap: balance). Figures in columns: tabular, on the right.
- These make a design look generated: Inter, Roboto, Arial, Open Sans, Lato, Poppins, Montserrat, DM Sans, Manrope, Plus Jakarta Sans, Geist, Space Grotesk, Space Mono, JetBrains Mono, Syne, Instrument Serif, Instrument Sans, Newsreader, Fraunces, Playfair Display, DM Serif Display, Bricolage Grotesque.

Space
- Never the same gap everywhere: between groups at least twice the gap inside one, more above a heading than below it. Steps from one list: 4 8 12 16 24 32 48 64 96 128.
- As few left edges as possible: move things onto a line that is already there. Menu, sections and the foot of a page start on the same one. Centre icons by eye, with a little less padding on the side where one sits.
- A corner inside a corner: outer radius minus border minus padding, but not under half the outer one. Separate with space first, then a tone, then a line that is partly transparent.
- Empty space is what makes people look at the one thing. Hide everything else for a moment: if it gets stronger, leave things out.

Movement. A design in which things only appear and disappear is not finished. Loud designs get all five of these, plain ones the second and third and a short, calm first, tools the second and third
- The opening, once, about a second and a half: the ground first and settling, then the parts, the headline last with its lines rising out of a mask. Every move begins before the last one ends.
- Answering the hand: buttons give way to .97, menus and dialogs grow out of the button that opened them and go back into it, one tooltip travels from button to button, what is dragged follows the finger while its neighbours make room, layers part with the pointer, pointing at one row lets the others step back.
- Showing what changed: digits roll, a curve bends into its new values, a new row opens the gap it lands in, a deleted one falls out, sorting moves the rows to their places, what was chosen becomes the headline of the page it opens, steps slide in from the side they come from, a tick draws itself, a wrong entry shakes.
- Moving through a page: the big picture goes slower than the page and the subject in front of it faster, and one scene is driven by scrolling. Not everything fading in.
- The moment: one, that only this subject could have and that people show to others. The form becomes the ticket, colour spreads from the finger, the letter slides into its envelope.
- Everyday answers stay under 300 ms, and leaving is faster than coming; the opening and the moment may take longer. Ease-out for what comes and goes, ease-in-out for what travels, a spring only after dragging, own curves, paths in an arc, from scale .95 and never from 0. Move with transform and opacity. Keys and what people do a hundred times a day answer at once. With animations switched off everything is still there and looks finished.
- Browsers do most of this by themselves now, without a library: view transitions between states and pages, movement tied to scrolling (animation-timeline), coming from and going to display: none (@starting-style, allow-discrete), growing to auto (interpolate-size), menus fixed to their button (popover, anchor positioning), springs with linear(). Put what a browser may lack inside @supports, so that the page is complete without it.

Words. People notice machine text at once
- Write what a person who does this work would tell a customer: what it is, what happens, how long, how much, when, where. Every line carries a fact, a step or a choice. A line that only sounds good goes.
- Never: saying first what it is not (""not just X, but Y"", ""No X. No Y. Just Z.""); sayings that sound deep (""at its core"", ""where X meets Y""); run-ups (""Meet"", ""Introducing"", ""Whether you're""); three adjectives in a row; a line under a heading that says the heading again; a little story with a turn at the end (""Somebody sent in a fix. The fix was a backdoor."") where the fact would do (""Backdoor in the package for a year""); praise without a fact (seamless, effortless, crafted, curated, thoughtful, genuine, timeless, elevate, unlock); endings like "", ensuring ...""; dashes as glue; exclamation marks.
- State facts, never a story. What happened comes first, how it came about after it. No build-up to a punchline (""If you count every package, it's more than 1,500"", ""Four hours later ...""): ""More than 1,500 packages got hijacked"".
- A figure people first have to add up, divide or know the background of says nothing to them. Say how often, how long or compared with what: ""every five days"" rather than ""69 in 2026"".
- Headings say the thing itself, in sentence case, without a full stop. Buttons say what happens. Call sections and buttons what people look for (Opening hours, Prices, Book a time), never something clever that only makes sense afterwards. Sentences differ in length. Use the words of the trade and an odd true detail.
- Never invent customers, quotations, ratings, figures, awards, prices or addresses. Leave a visible gap like [price] and list the gaps in your answer.

Signs of a generated design. Leave them out unless the user asks for them
- Purple to blue; cream, beige or paper tones, with or without a serif; near-black with one neon colour; dark gradient heroes, glows, liquid glass, dot grids.
- Small spaced-out capitals above headings, pills and tags, one word of a headline in italics or another colour, a line under every title, 01 02 03 where nothing is a sequence, monospace labels, calendar sheets and dates that flip over or tear off.
- Three equal cards with icons, everything in bordered boxes, a coloured bar down the side, rows of big numbers, decorative flow charts, invented dashboards.
- Pulsing dots, sparkles, emoji, an arrow on every button, dots between words, strips that scroll forever, everything fading in, cards that lift. Or no movement at all.
- The same opening for every subject: a huge headline over a photograph for a dentist or a club. A page with three lines and a button where people came to compare.
- The first letter of the name on a coloured square as logo or icon. Without a real logo the name stands in its typeface, and the icon shows the thing itself.
- Dithering, ASCII art, pixel loaders, Renaissance or Monet pictures, disco balls: used up.";

        static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>
        {
            { "page", @"Web pages
- Decide what, how loud and how much, then how you build it. If you have an idea for this subject, make the layout yourself in one file: the part base holds the colours, sizes and distances as variables, and other parts come in where they save you work. If an ordinary page is the right answer, there is a start: one call with headline, look, name, line, button, links, fonts, parts and path works the first screen out in several layouts for that look, and writes the page with typefaces, colours, sizes and distances for everything below. A start is yours to change. In a project with its own framework give a file of that project as path and you get the code instead.
- look loud: with a photograph (pictures, take) the screen is built from it; without one, send colours and big letters carry it. look plain: add facts (Open, Address, Price ...) and list (what is on, what there is to choose from), so that people have what they came for at first glance; picture only if there is a good one. look quiet: the text or the list begins at once.
- A page about an app, a program or a site shows the thing itself, never a stock photograph of somebody holding a device. Is there one already, take a screenshot of it. If not, make its main screen first: screen, headline and list with entries people would really have, in a file of its own (path app.html). Then give it to the page as picture: app.html. For a phone app it stands there as a phone.
- The headline says what it is, and where if that matters, the way a sign over the door would. No slogan. The line below it carries the facts.
- Sections: what people need, in the order they ask for it, each in the form its content asks for. Ways into a site that holds a lot: topics. Offers to compare: plans. A price list or menu: prices. When, where, how much: facts. Who does what: people. Text: words. A real order of things: steps. A good photograph: split or wide. Things with a picture each: catalogue. Many entries people look through: table. Questions people really ask, with full answers: accordion. These are the usual forms. If the content asks for another one, write it. The last one stands in <footer class=""end"">: what people should do (contact, or booking when they choose a day) or when and where they find it (hours, address).
- Say each thing once: a price, a time, an address stands in one place of the page. A form without an address sends nothing and says so by itself: ask the user for the address in your answer.
- Movement that is there already: the opening, photographs that drift in split and wide, price lists whose other rows step back, answers that open smoothly, a form that turns into its confirmation. Don't add an entrance to every section.
- In a loud page one thing is the moment that people show to others, made of real content: divider (before and after), lens (one place in two states), fan (three to six things with a good picture each), zoom, follow, flap (departures, a programme, today's prices), stage (made in steps), scrub (a route, a development). In a plain page the better idea is something that helps: a small calculator with numbers, what is open right now, the next date on top, a search over the list. If nothing fits, leave it.
- Anything you add: laid out at 360 px first, grids with minmax(min(100%, 18rem), 1fr), no fixed widths, media with width and height, 44 px to hit, hover only inside @media (hover: hover), colours and distances from the variables that are there.
- Links go somewhere. A button that sends can't be pressed twice. An error stands at its field and says what to do. An empty screen offers the first step. One h1, headings in order." },
            { "app", @"Web apps, panels, interfaces and programs
- Write down first what people come to do, what they do most often, and what they must never lose. The first screen is that task, not a welcome page and not an overview nobody asked for. What is special about this tool (the console of a server, the map of a fleet, the timeline of an editor) gets the most room, and you design it yourself.
- For the ordinary screens there is a start, and it mixes with your own work: it gives the frame (menu, typefaces, colours, phones), and the screen you design stands beside the ready ones as a <main> of its own with the same variables. One call with screen, headline, name, list (real content, all of it), links, button, fonts and path. It works the screen out in several looks and writes the file with typefaces, colours, icons, menu, phone version, movement and what people expect to work: menus, dialogs, search, dragging, undo, keeping what was entered. Then one call for every other entry of the menu, all in one turn, with the same path. An admin panel is dashboard, table, people, record, settings and signin. Something that runs and is watched (a server, a printer, a heating) is control. Build your own parts into the same file, with its variables and icons. If some state has to be seen at once (what is late, what is unpaid), give watch. Like this:
{""screen"": ""table"", ""headline"": ""Orders"", ""name"": ""Pelikaani"", ""links"": ""Orders, Products, Customers, Settings"", ""button"": ""New order"", ""columns"": ""Order, Customer, Total, Status"", ""list"": ""2291 | Amara Okafor | 184.00 € | paid\n2290 | Jun Watanabe | 72.00 € | sent"", ""fonts"": ""Familjen Grotesk 400 700"", ""path"": ""index.html""}
Then build the logic in it with edit_file and check it with path. In a project with its own framework give a file of that project as path and you get the code instead.
- If they come to read one thing (how long until, how much is left, what now, what is playing), it is focus: the nearest or present one huge, the others small below it, and adding and taking away in the same place. A dashboard only if somebody decides something from the figures.
- The thing people work on fills the window: the map, the page, the list. Controls float on it or keep to one edge. One main button per screen; what is needed once a month goes into a menu.
- Take work away before you design it: send after the last digit, fill in what is known, suggest the usual value, remember the last choice, notice pasted text. Undo instead of asking whether they are sure. Settings that nobody would change stay out.
- States are part of the design: empty with the first step in place, loading that keeps the place, an error at its field that says what to do, done. What people do shows at once and is saved behind it, and it is still there after a reload.
- What you add moves like what is there: flip moves things to their new places, drop lets one fall out, roll turns figures, shake says no, tell shows what happened with a way back. The best moment belongs to the finished task: build it for this app (the parcel closes, the plan locks into place, the day fills with colour).
- Everything works with the keyboard: Tab in order, Enter, Esc, the shortcuts people try. Rows 36 to 56 px, the chosen one in a tone, not in a box. Long names are cut, file names in the middle. Figures on the right, same width, the unit once.
- What to leave out: a card around everything, a card inside a card or a tinted column (in a board the cards stand free on the ground), a coloured icon in a tile beside every heading, four figures in a row at the top, a chart without a question, an avatar for people who aren't there, badges, greetings with the time of day.
- A program with a window of its own on Windows: the same call with a new .cs file as path (no fonts needed). It writes a complete WPF program that compiles with the csc every Windows has, with the window worked out in several looks, light and dark by the Windows setting, its own controls and a small window for adding things. list, table, dashboard, settings and focus are ready made. Most small programs are one of two: focus (one thing huge, the rest below it) or list and table (many things to keep). A program that is there already keeps its framework: the parts wpf, winforms and tkinter bring what makes it sharp and calm." },
            { "sheet", @"Posters, flyers, posts, covers
- If you have an idea of your own for this subject, set it yourself: one HTML file with a <section class=""sheet""> in its real size (part: sheet). Otherwise find the photograph (pictures, take), then one call with headline, line (the facts separated by semicolons), format and fonts: it works the sheet out from the photograph in several layouts, a second designer chooses one, and the finished sheet is written. No photograph fits? Leave picture out and send colours, then the letters fill the sheet.
- One subject, one to four words huge, the facts at the foot. What, when, where, how much: check that all that people need are there. It has to work from across the street and again up close.
- A menu, a price list, a programme, a timetable: the same call with list, which holds every entry, and pages. It fits the type to the pages and works out several layouts, with the photograph if there is one, or with colours and big letters.
- Other sheets with a lot of text (a business card, an invitation, a leaflet) are set by hand: one HTML file with a <section class=""sheet""> in its real size (part: sheet), one typeface used well, big differences in size, everything on two or three left edges, prices and times in a column of their own. A photograph fills one side or half of it to the edges, or stays out.
- Sizes: A3 297 x 420 mm, A4 210 x 297, A5 148 x 210, card 85 x 55, US letter 8.5 x 11 in; post 1080 x 1350 px, square 1080 x 1080, story 1080 x 1920, link picture 1200 x 630. At least 7 pt on paper, 2 % of the width on screens.
- Check it with path, then save it with save_as: .pdf for printing, .png for screens." },
            { "slides", @"Slides
- The way: work out what people should know at the end and the five to twelve thoughts that lead there. Find a photograph for the title (pictures, take). Then one call with headline, line, format ""slides"" and fonts: it writes the file with the title slide and the styles for all kinds of slides, and shows you the kinds. Add the others with edit_file. A thought that needs a slide of its own kind gets one you design.
- One thought per slide, and the title says it as a sentence, not as a topic. Under 40 words. The evidence is the slide: one chart from real figures, one photograph, one number, large. Label a line at the line instead of in a legend.
- Change the kind of slide: a loud one after two or three quiet ones, a picture where one says more than text. Never two text slides in a row.
- A chart is the part chart in the <figure>: it draws from the figures you give it, and in PowerPoint it becomes a real chart with its table. The title says what it shows, mark stresses the one bar that matters, show puts the values on the bars in place of an axis.
- A drawing explains one relation: what pushes what, what turns around what. Check the facts first: where does each arrow really begin and end, what is far bigger than what. It fills the frame to its edges, text in it is 24 px or more and stands beside its thing without a line leading there, arrows only where something moves. The same thing has the same size, place and colour on every slide that shows it.
- What the speaker says stands in <aside class=""notes""> inside the slide. It doesn't show, and PowerPoint has it as speaker notes.
- Check it with path, then save it with save_as: .pptx gives a real PowerPoint file in which texts, shapes, tables, charts and drawings can be changed, .pdf is for sending and showing. If the user didn't say, save the .pptx, and the .pdf too when it goes to other people." },
            { "document", "Documents\n" },
            { "video", "Videos\n" },
            { "picture", @"Edited pictures
- Decide what the picture is about and crop until that is clearly the biggest thing. Leave room in the direction somebody looks or moves. Don't crop through joints, tips or letters. Level the horizon.
- Light first, then contrast, then a little colour, and stop before anybody sees that something was done: skin stays skin, white stays white, no bright line along edges. Pictures of one set get the same treatment.
- A subject put on another ground needs clean edges, light from the same side, the same sharpness and warmth as the ground, and a soft shadow where it stands. If those don't fit, choose another ground instead of forcing it.
- Pictures with words (a thumbnail, a post, a cover) are designed as a sheet: headline with the picture and the format. The image tool sets plain type only.
- The original stays as it is. Save at the size it is used in, at least 1080 px wide for screens and 300 px for every 25 mm on paper. Check it with path." }
        };

        const string Everywhere = @"sign: one plain English word for what it is about, like bicycle, bread or mountains; its symbol becomes the icon, never a letter. colours: one to four strong hex values of the subject (its sign, its material, its brand); left out, clear ones are chosen. lang: like en or fi; the ready-made words (Search, Save, dates) come in it too.";

        static readonly Dictionary<string, string> Fill = new Dictionary<string, string>
        {
            { "app", @"What a start with screen takes
- path: .html, or .cs for a Windows program; the same path again adds the next screen. headline: what stands at the top, like Invoices. name: of the app. links: its screens, up to seven. icons: one for each of them in order, or left out. button: the one main button. look: only loud, for a huge title. " + Everywhere + @" invented: true with a .cs path if the entries in list are made up: they disappear as soon as the person adds the first own one.
- list, always: everything that stands on the screen, one entry per line, and all of them when their number is known (40 bikes are 40 lines). It depends on screen:
- table (many records) and people (members with roles): the values in the order of columns (three to seven headings, like Customer, For, Amount, Status), like Lumi Oy | Menu | 320 € | Paid, empty where there is nothing. When something is due goes in as 2 Jan, tomorrow or today 17:00: the table finds out by itself what is late and by how much. Things that are lent, rented or booked and come back: the free ones stand in the list too, with their state Free and the rest left empty, and button is what the free ones get, like Rent out. watch: the state that has to be seen at once, and the words for when there is none, like late | Nothing is late: the headline counts it live and those entries stand first. done: the word for finished, like Sent or Paid: every open row gets a button that sets it, so add none of your own.
- list (things beside the chosen one: an inbox, orders) and board (things that move through stages, # for each stage): name | value or time | note | state, longer text below as > lines.
- record (one thing in detail): # Order, Customer | Amara Okafor | amara@okafor.fi, then up to three groups, one with times is the history.
- dashboard (one big figure, its curve, others): # Now with the big figure first, then up to two groups. points: the real values of the curve, one per line, like 1 Nov | 1240; if they are not the development of the big figure, begin with what they are, like # Average load, %. columns: periods to switch between, like Month, Week.
- control (things that run and are watched: servers, printers): a # heading for each with State | running, its figures (Memory | 5.2 / 8 GB) and facts, and # Console with the last lines. Gives start, stop, restart, meters and a console.
- calendar: # Tue 5 (today), Board meeting | 10:00-11:30 | Room 3.
- settings: # Group, Theme | System / Light* / Dark, Summary | on | Every Monday, Wait | 10 min, Name | Night owls, Delete this shop.
- form (adding or changing one): Name | [Winter market], Kind | Concert / Market*, Returns | on.
- signin: Email | | The one you signed up with, Password, then # Other ways, Create an account.
- plan (what people pay for): # Plans, Studio | 18 € / 180 € | 50 projects | current, # Used, Projects | 31 of 50, # Invoices.
- steps (one question after the other): each # is a question, below it the answers or Phone | [040 123 4567].
- chat: Olli | 09:12 | The text, own ones as Me.
- focus (one thing huge, others small below it: days until, a timer, what is left): Lapland by train | 18 days | Tuesday 12 January.
- tool (values in, result out): # Given, Amount | 12000 € (1000 to 50000), # Result, A month | 225.91 €.
- editor: the thing people make in the middle, tools at the edges." },
            { "page", @"What a start with headline takes
- path: .html. headline: a few words that say what it is, like Dog walks in Tampere. name: of the business, place or thing. look: loud (one picture or huge letters fill the first screen), plain (a title of normal size and what people need at once) or quiet (for reading). fonts, always: like Familjen Grotesk 700, Libre Franklin 400 600.
- line: one sentence of facts: what exactly, where, when. Nothing about the page itself, no praise. button: what the one main button says. links: two to four menu entries, like Walks, Prices, Contact.
- For plain and quiet pages: facts: what people ask first, one per line, label | value | icon, like Open | Mon to Fri 8-16 | clock. second: a quiet link beside the button (a phone number, an email, a section). list: what is on or what there is, name | price or date | one fact | icon, # for a heading.
- picture: the saved photograph (left out: the first of those taken last; none: no picture); for a page about an app or program the .html of its main screen (made with screen first) or a screenshot of it; for a page about one object its 3D model (.stl, .3mf, .step), which people can turn in the calm looks. alt: what the photograph shows, for people who can't see it. " + Everywhere },
            { "sheet", @"What a start with headline takes
- path: .html. format: A3, A4 landscape, 1080x1350, story, square. headline, name. line: the facts at its foot, separated by semicolons. picture: the saved photograph (left out: the first of those taken last). alt: what it shows. fonts. " + Everywhere + @"
- For a menu, price list, programme or timetable: list: name | price or time | short note | marks (hot 1 to hot 3, vegan, vegetarian, gluten free), section headings as # Starters. pages: on how many (default 1)." },
            { "slides", @"What a start with headline takes
- path: .html, format: slides. headline, name, line, picture, alt, fonts. " + Everywhere }
        };

        public static string Filling(string kind, string screen)
        {
            string t;
            if (!Fill.TryGetValue(kind, out t)) return "";
            t = t.Replace("\\u20ac", "\u20ac");
            if (string.IsNullOrEmpty(screen)) return t;
            foreach (string line in t.Split('\n')) if (Regex.IsMatch(line, @"^- (?:\w+ \([^)]*\) and )?" + Regex.Escape(screen) + @"\b")) return line.Trim();
            return "";
        }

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

        static readonly string[] LoudPairs = { "Big Shoulders 800, Libre Franklin 400 600", "Anton 400, Work Sans 400 600", "Archivo 900 wide, Archivo 400 600", "Ultra 400, Overpass 400 600", "Abril Fatface 400, Karla 400 700", "Rozha One 400, Work Sans 400 600", "Libre Franklin 400 900", "Chivo 400 900", "Alfa Slab One 400, Fira Sans 400 600", "Bowlby One 400, Karla 400 700", "League Gothic 400, Source Sans 3 400 600", "Unbounded 800, Golos Text 400 600" };
        static readonly string[] PlainPairs = { "Familjen Grotesk 700, Libre Franklin 400 600", "Hanken Grotesk 400 700", "Albert Sans 400 700", "Schibsted Grotesk 400 700", "Golos Text 400 700", "Zilla Slab 700, Libre Franklin 400 600", "Literata 600, Source Sans 3 400 600", "Red Hat Text 400 700", "Rethink Sans 400 700", "Gabarito 700, Hanken Grotesk 400 600", "Atkinson Hyperlegible Next 400 700", "PT Serif 700, PT Sans 400 700", "Merriweather Sans 400 700", "Fira Sans 400 700", "Asap 400 700", "Epilogue 700, Epilogue 400", "Karla 400 700", "Andada Pro 700, Libre Franklin 400 600" };
        internal static string Pairs(bool calm) { return Some(calm ? PlainPairs : LoudPairs, new Random(), 3); }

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

        static readonly string[] Paints =
        {
            "white and post-box red #D7261E", "white and cobalt #0047BB", "white and grass green #0E9F4F", "white and signal orange #FF6B00", "white and raspberry #D1124F",
            "black #0C0C0D and lemon #FFD60A", "black #0C0C0D and turquoise #2CE0C8", "black #0C0C0D and tomato #FF4A2E", "black #0C0C0D and sky blue #5BB8FF",
            "tram green #00854A and white", "tram green #00854A and lemon #FFE14D", "grass green #23A455 and black", "pool blue #009FDB and black", "pool blue #009FDB and white", "sky blue #5BB8FF and black", "sky blue #5BB8FF and tomato #E6391F",
            "cobalt #0047BB and ice #BDE8FF", "cobalt #0047BB and coral #FF7A6B", "turquoise #00B3A4 and black", "lemon #FFD60A and black", "lemon #FFD60A and cobalt #0047BB", "signal orange #FF6B00 and black", "tomato #E6391F and white", "raspberry #C9184A and white", "raspberry #C9184A and ice #BDE8FF", "pink #FF6F9C and black", "pink #FF6F9C and tomato #D7261E"
        };

        static readonly string[] Threads =
        {
            "the last picture comes first, and the film goes back to how it began", "one object goes through every scene and is never lost from sight", "everything happens on one table, seen from above", "the same corner early in the morning, at noon and at night",
            "only hands, no faces, and every step has its own sound", "a question on the first picture, its answer only on the last", "two halves of the screen, how it was and how it is now, running side by side", "one long move of the camera through a big map or drawing",
            "a clock or a count goes on in one corner while the pictures change", "a real order, message or letter is read line by line, and each line becomes a picture", "it goes wrong first, then it is put right", "the thing is taken apart and comes together again",
            "one sentence is said, and each part of it gets its own picture", "so close at first that nobody knows what it is, then a step back each time", "one person answers three short questions", "everything is seen through the thing itself: a window, a lens, a door, a screen",
            "a list is ticked off while the work is done", "the sound comes first, the picture a moment later", "the quiet minute before it starts", "one task from beginning to end without a cut inside it"
        };
        static readonly string[] Paces =
        {
            "a long first shot, then a run of short ones, then stillness", "a cut on every second beat and one shot held for four", "no cut at all in the first eight seconds", "hard cuts between two clear grounds", "the picture fills the frame, words stand only in one fixed corner",
            "very large letters that the recording plays inside of", "a split screen that changes its proportions", "each scene leaves through the place where the next one comes in", "every shot closer than the one before", "the camera never stops, the things do"
        };

        public static string Starts(string kind)
        {
            Random pick = new Random();
            StringBuilder sb = new StringBuilder();
            if (kind == "picture") return "";
            if (kind == "video") sb.Append("\n- what could hold it together: ").Append(Three(Threads, pick)).Append("\n- how it could move: ").Append(Some(Paces, pick, 2));
            sb.Append("\n- typefaces on Google Fonts: ").Append(Three(Faces, pick));
            if (kind != "page") sb.Append("\n- colours, if the subject has none of its own: ").Append(Some(kind == "video" ? Paints : Colours, pick, 4));
            return sb.ToString();
        }

        static string Three(string[] from, Random pick) { return Some(from, pick, 3); }

        internal static string Some(string[] from, Random pick, int count)
        {
            List<string> l = new List<string>(from), r = new List<string>();
            for (int i = 0; i < count; i++) { int k = pick.Next(l.Count); r.Add(l[k]); l.RemoveAt(k); }
            return string.Join("; ", r.ToArray());
        }
    }
}
