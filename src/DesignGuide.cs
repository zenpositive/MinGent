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

        public static string For(ToolContext ctx, string kind)
        {
            bool known = Known(ctx), told = Said(ctx, "\n" + Kinds[kind].Substring(0, Kinds[kind].IndexOf('\n') + 1));
            if (known && told) return "You have the design guide above. Decide this one's own world and look first, then build it.";
            return known ? Kinds[kind] : Title + "\n\n" + Common + "\n\n" + Kinds[kind] + "\n\n" + (Finished.Contains(kind) ? "" : Build + DesignParts.List() + "\n") + After;
        }

        public static string Sample(bool program)
        {
            return program ? "{\"opening\": {\"screen\": \"focus\", \"headline\": \"Days left\", \"name\": \"Days left\", \"button\": \"Add a date\", \"list\": \"Lapland by train | 18 days | Tuesday 12 January\\nAino's birthday | 40 days | 3 February, turns 7\"}, \"path\": \"DaysLeft.cs\"}"
                : "{\"opening\": {\"screen\": \"table\", \"headline\": \"Invoices\", \"name\": \"Kontti\", \"links\": \"Invoices, Customers, Settings\", \"button\": \"New invoice\", \"columns\": \"Customer, For, Status, Amount\", \"list\": \"Lumi Oy | 1 240.00 | Web design, November | paid\\nKahvila Runo | 320.00 | Menu, spring | overdue\"}, \"fonts\": \"Archivo 600, Hanken Grotesk 400 600\", \"path\": \"index.html\"}";
        }

        public static string Late(ToolContext ctx, string file, string content)
        {
            if (!ctx.Cfg.BrowserAllowed || ctx.Cfg.ContextTokens < 16000 || content == null || content.Length < 2500) return null;
            string f = file.ToLowerInvariant(), low = content.ToLowerInvariant();
            if (f.EndsWith(".cs", StringComparison.Ordinal) && Known(ctx) && Regex.IsMatch(content, @"\bXamlReader\b|\bApplication\.Run\(") && Regex.IsMatch(content, @"static (?:void|int) Main\(") && ctx.Session.Nudged.Add("scratch"))
                return "This window was written from scratch, and those come out like everyone's. Unless the user described exactly this look, send design with opening and a new .cs file as path, move your logic into the program it writes, and delete this one. Like this: " + Sample(true);
            if (!f.EndsWith(".html", StringComparison.Ordinal) && !f.EndsWith(".htm", StringComparison.Ordinal)) return null;
            if (low.IndexOf("<body", StringComparison.Ordinal) < 0 || (low.IndexOf("<style", StringComparison.Ordinal) < 0 && low.IndexOf("stylesheet", StringComparison.Ordinal) < 0 && low.IndexOf("tailwind", StringComparison.Ordinal) < 0)) return null;
            bool known = Known(ctx);
            if (known && (ctx.Session.Plan != null || !ctx.Session.Nudged.Add("scratch"))) return null;
            bool made = Regex.IsMatch(low, @"localstorage|<dialog|contenteditable|draggable|<input|<textarea|<select") && Regex.IsMatch(low, @"addeventlistener|onclick|onsubmit");
            string kind = Regex.IsMatch(low, @"class=.(slide|deck)\b") ? "slides" : Regex.IsMatch(low, @"class=.sheet\b") ? "sheet" : low.IndexOf("@page", StringComparison.Ordinal) >= 0 ? "document" : made ? "app" : "page";
            string again = kind == "document" ? "Check this against it, improve it, then check it with design before you answer." :
                "Pages written from scratch come out like everyone's, so don't polish this one. Unless the user described exactly this look, send design with opening (" + (kind == "app" ? "screen, headline, name, list with real content, links, button, colours" : "headline, name, line, button" + (kind == "page" ? ", links" : ", format") + ", with a photograph found by pictures") + ") and fonts, with a new path, move your content and your logic into the file it writes, and delete this one.";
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
5. Motion that means something: where a thing came from, what has changed. The end of a task is the best moment, so make that the reward.
6. One detail people want to show others. Only one, and only this subject could have it.

Pictures
- Real photographs, prints or paintings. The user's own first. Otherwise call design with pictures and two or three plain words for the thing itself: it finds free ones, shows them to you and saves the ones you take, with their credit.
- Never draw a picture in code. SVG or CSS landscapes, objects, people, blobs and patterns give a design away at once. Code draws icons, charts, diagrams and maps from real data. If no picture fits, type and colour carry it.
- One big picture beats five small ones. If it carries the design it fills the screen or sheet to its edges, and the headline stands inside it: in a calm place (take says where), or partly behind the subject. opening does all that for websites, posters and title slides. By hand: free the subject with the image tool (cutout), lay it over the headline in the same position and cover at most a third of the letters. Never a box behind the headline: if no place is calm, darken or lighten the picture itself towards that side, or choose another picture.
- Choose the picture before the colours. Its deep shade, its light one and its strongest tone, or the opposite of that, become text, ground and accent. Crop hard. Pictures in one design get the same treatment.

Colour
- About 60 % ground, 30 % a shade of that ground, 10 % one accent. The accent marks what can be pressed or what should be seen first, and nothing else.
- Find the accent in the subject itself (its paint, its fabric, its light), on the other side of the colour wheel: cool on a warm ground, warm on a cool one, bright on dark, deep on light. Use it once and big. If two colours fight, take chroma out of one of them.
- One hue through all shades of a colour, with a little more chroma as they darken. Mix in oklch. Greys carry a trace of the ground; on a coloured ground tint the text instead of using grey.
- Contrast 4.5:1 for text, 3:1 for large text and the edges of controls, over pictures too.
- On dark grounds what lies in front is lighter, with a thin light edge, and colours are calmer. On light ones a soft shadow of several layers, tinted by the ground, only under what really floats.

Type
- One or two families with clear jobs, chosen for the subject. One base size, 18 px for web pages on a computer; bigger steps times 1.5, smaller ones divided by 1.2, five or six sizes in all, and nothing people read under 14 px. Line height 1.05 to 1.1 for headlines, 1.3 for small headings, 1.6 for text.
- Text on the left, 45 to 75 characters a line, regular weight; bold only where it has to stand out. No word alone on the last line of a heading (text-wrap: balance). Figures in columns: tabular, on the right.
- These make a design look generated: Inter, Roboto, Poppins, Montserrat, DM Sans, Geist, Space Grotesk, Space Mono, JetBrains Mono, Instrument Serif, Instrument Sans, Fraunces, Playfair Display, Bricolage Grotesque.

Space
- Never the same gap everywhere: between groups at least twice the gap inside one, more above a heading than below it. Steps from one list: 4 8 12 16 24 32 48 64 96 128.
- As few left edges as possible: move things onto a line that is already there. Menu, sections and the foot of a page start on the same one. Centre icons by eye, with a little less padding on the side where one sits.
- A corner inside a corner: outer radius minus border minus padding, but not under half the outer one. Separate with space first, then a tone, then a line that is partly transparent.
- Empty space is what makes people look at the one thing. Hide everything else for a moment: if it gets stronger, leave things out.

Motion
- Under 300 ms for what people use: menus 150 to 250, leaving a fifth shorter than coming. Ease-out for what comes and goes, ease-in-out for what travels, own curves, no bounce. From scale .95 and opacity 0, out of the thing that was pressed and back into it. Pressed buttons shrink to .97. The new state comes in while the old one leaves. Rows arrive 30 ms apart. Figures roll.
- Nothing moves for the keyboard or for what people do all day. Everything has to look right with animations switched off as well.

Words. People notice machine text at once
- Write what a person who does this work would tell a customer: what it is, what happens, how long, how much, when, where. Every line carries a fact, a step or a choice. A line that only sounds good goes.
- Never: saying first what it is not (""not just X, but Y"", ""No X. No Y. Just Z.""); sayings that sound deep (""at its core"", ""where X meets Y""); run-ups (""Meet"", ""Introducing"", ""Whether you're""); three adjectives in a row; a line under a heading that says the heading again; praise without a fact (seamless, effortless, crafted, curated, thoughtful, genuine, timeless, elevate, unlock); endings like "", ensuring ...""; dashes as glue; exclamation marks.
- Headings say the thing itself, in sentence case, without a full stop. Buttons say what happens. Call sections and buttons what people look for (Opening hours, Prices, Book a time), never something clever that only makes sense afterwards. Sentences differ in length. Use the words of the trade and an odd true detail.
- Never invent customers, quotations, ratings, figures, awards, prices or addresses. Leave a visible gap like [price] and list the gaps in your answer.

Signs of a generated design. Leave them out unless the user asks for them
- Purple to blue, and what came after it: cream with a serif and terracotta, near-black with one neon colour, dark gradient heroes, glows, liquid glass, dot grids.
- Small spaced-out capitals above headings, pills and tags, one word of a headline in italics or another colour, a line under every title, 01 02 03 where nothing is a sequence, monospace labels.
- Three equal cards with icons, everything in bordered boxes, a coloured bar down the side, rows of big numbers, decorative flow charts, invented dashboards.
- Pulsing dots, sparkles, emoji, an arrow on every button, dots between words, strips that scroll forever, everything fading in, cards that lift.
- Dithering, ASCII art, pixel loaders, Renaissance or Monet pictures, disco balls: used up.";

        static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>
        {
            { "page", @"Web pages
- The way: find the photograph (pictures, take). Then one call with opening, fonts, parts and path: opening works the first screen out from the photograph in several layouts, a second designer chooses one, and the page is written with typefaces, colours, type sizes and distances for everything below. Write the sections into it with edit_file, then check it with path. In a project with its own framework give a file of that project as path and you get the code instead. Nothing to photograph? For a program give a screenshot of its window as picture; otherwise leave picture out and send colours, then big letters carry it.
- The photograph decides how good the page gets: one clear subject seen whole (somebody at work, an animal, the thing itself), calm ground around it, 1400 px wide or more. No office stock, no crowd of small things. Look twice if the first search has nothing like that.
- The headline says what it is, and where if that matters, the way a sign over the door would: at most seven words, no slogan. The line below it carries the facts.
- Sections: only as many as there is something to say, each in the form its content asks for. A price list or menu: prices. Text: words. A real order of things: steps. A second good photograph: split or wide. Things with a picture each: catalogue. Questions people really ask: accordion. The last one stands in <footer class=""end"">: what people should do (contact) or when and where they find it (hours, address).
- Say each thing once. Something to try (a calculator, a finder) only where visitors have something to work out.
- If one big moment fits, name it and build that one: a lens that opens a second picture, a picture that stays while the text scrolls, a divider between before and after.
- Anything you add: laid out at 360 px first, grids with minmax(min(100%, 18rem), 1fr), no fixed widths, media with width and height, 44 px to hit, hover only inside @media (hover: hover), colours and distances from the variables that are there.
- Links go somewhere. A button that sends can't be pressed twice. An error stands at its field and says what to do. An empty screen offers the first step. One h1, headings in order." },
            { "app", @"Web apps, interfaces and programs
- The way for anything that runs in a browser: one call with opening (screen, headline, name, list with real content, links, button, colours), fonts and path. It works the screen out in several looks, a second designer chooses one, and the file is written with typefaces, colours, icons, menu, phone version and what people expect to work. Send opening again with another screen and the same path for the next one: Settings, Customers. Like this:
{""opening"": {""screen"": ""calendar"", ""headline"": ""My week"", ""name"": ""My week"", ""button"": ""Add"", ""list"": ""# Mon 4\nMorning run | 07:00-08:00 | Park\n# Tue 5 (today)\nDentist | 10:30-11:00 | Centre""}, ""fonts"": ""Familjen Grotesk 400 600"", ""path"": ""index.html""}
Then build the logic in it with edit_file and check it with path. In a project with its own framework give a file of that project as path and you get the code instead.
- Write down first what people come to do, what they do most often, and what they must never lose. The first screen is that task, not a welcome page and not an overview nobody asked for. If they come to read one thing (how long until, how much is left, what now, what is playing), it is focus: the nearest or present one huge, the others small below it, and adding and taking away in the same place. A dashboard only if somebody decides something from the figures.
- The thing people work on fills the window: the map, the page, the list. Controls float on it or keep to one edge. One main button per screen; what is needed once a month goes into a menu.
- Take work away before you design it: send after the last digit, fill in what is known, suggest the usual value, remember the last choice, notice pasted text. Undo instead of asking whether they are sure. Settings that nobody would change stay out.
- States are part of the design: empty with the first step in place, loading that keeps the place, an error at its field that says what to do, done. What people do shows at once and is saved behind it, and it is still there after a reload.
- Movement shows where something went: a new row opens the gap it lands in, a finished one leaves, a figure rolls to its new value, a dialog grows out of its button. The best moment belongs to the finished task. Nothing moves for the keyboard.
- Everything works with the keyboard: Tab in order, Enter, Esc, the shortcuts people try. Rows 36 to 56 px, the chosen one in a tone, not in a box. Long names are cut, file names in the middle. Figures on the right, same width, the unit once.
- What to leave out: a card around everything, a card inside a card or a tinted column (in a board the cards stand free on the ground), a coloured icon in a tile beside every heading, four figures in a row at the top, a chart without a question, an avatar for people who aren't there, badges, greetings with the time of day.
- A program with a window of its own on Windows: the same call with a new .cs file as path (no fonts needed). It writes a complete WPF program that compiles with the csc every Windows has, with the window worked out in several looks, light and dark by the Windows setting, its own controls and a small window for adding things. list, table, dashboard, settings and focus are ready made. Most small programs are one of two: focus (one thing huge, the rest below it) or list and table (many things to keep). A program that is there already keeps its framework: the parts wpf, winforms and tkinter bring what makes it sharp and calm." },
            { "sheet", @"Posters, flyers, posts, covers
- The way: find the photograph (pictures, take). Then one call with opening (headline, line with the facts separated by semicolons, format) and fonts: it works the sheet out from the photograph in several layouts, a second designer chooses one, and the finished sheet is written. No photograph fits? Leave picture out and send colours, then the letters fill the sheet.
- One subject, one to four words huge, the facts at the foot. What, when, where, how much: check that all that people need are there. It has to work from across the street and again up close.
- A menu, a price list, a programme, a timetable: the same call with list, which holds every entry, and pages. It fits the type to the pages and works out several layouts, with the photograph if there is one, or with colours and big letters.
- Other sheets with a lot of text (a business card, an invitation, a leaflet) are set by hand: one HTML file with a <section class=""sheet""> in its real size (part: sheet), one typeface used well, big differences in size, everything on two or three left edges, prices and times in a column of their own. A photograph fills one side or half of it to the edges, or stays out.
- Sizes: A3 297 x 420 mm, A4 210 x 297, A5 148 x 210, card 85 x 55, US letter 8.5 x 11 in; post 1080 x 1350 px, square 1080 x 1080, story 1080 x 1920, link picture 1200 x 630. At least 7 pt on paper, 2 % of the width on screens.
- Check it with path, then save it with save_as: .pdf for printing, .png for screens." },
            { "slides", @"Slides
- The way: work out what people should know at the end and the five to twelve thoughts that lead there. Find a photograph for the title (pictures, take). Then one call with opening (headline, line, format ""slides"") and fonts: it writes the file with the title slide and the styles for all kinds of slides, and shows you the kinds. Add the others with edit_file.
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
- Pictures with words (a thumbnail, a post, a cover) are designed as a sheet: opening with the picture and the format. The image tool sets plain type only.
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

        static readonly string[] Shapes =
        {
            "a Swiss exhibition poster",
            "a page from a field guide",
            "a departure board",
            "a record sleeve",
            "a mission patch and its manual",
            "a museum wall with labels",
            "an old catalogue with numbered plates",
            "a boarding pass",
            "a cinema front",
            "a botanical plate",
            "a nautical chart",
            "a matchbox label",
            "a technical data sheet",
            "a shop window at night",
            "a contact sheet of photographs",
            "a seed packet",
            "a road sign",
            "a magazine cover",
            "a workshop manual",
            "a concert ticket"
        };

        static readonly string[] Materials =
        {
            "wet ink on uncoated paper",
            "enamel on steel",
            "frosted glass",
            "two inks printed slightly out of register",
            "brushed aluminium",
            "linen and thread",
            "light behind film",
            "blueprint paper",
            "letterpress in thick card",
            "chalk on slate",
            "varnished wood",
            "metal foil",
            "rice paper",
            "raw concrete",
            "newsprint",
            "engraved copper",
            "rubber and safety paint",
            "glazed tiles"
        };

        static readonly string[] Faces =
        {
            "Archivo at its widest and heaviest, with Archivo for text",
            "Familjen Grotesk throughout",
            "EB Garamond with Hanken Grotesk for controls",
            "Bodoni Moda, very large, with Onest",
            "Barlow Condensed with Barlow",
            "Newsreader with Schibsted Grotesk for controls",
            "Gabarito with Nunito Sans",
            "Zilla Slab with Public Sans",
            "a little Unbounded with Onest",
            "Besley with Hanken Grotesk",
            "Rethink Sans throughout",
            "Libre Caslon Condensed with Albert Sans",
            "Red Hat Display with Red Hat Text",
            "Sofia Sans Extra Condensed, huge, with Sofia Sans",
            "Literata for reading, Albert Sans for the rest",
            "Libre Franklin throughout, very heavy headlines",
            "Gloock with Figtree",
            "Big Shoulders Display with Public Sans",
            "Anybody, wide, with Commissioner",
            "Young Serif with Figtree"
        };

        static readonly string[] Colours =
        {
            "whitewash #F3F5F1, olive black #2B3018, bougainvillea pink #C2187B",
            "deep plum #2A0F22, rice white #F1EBE4, matcha #A8C64A",
            "butter yellow #F6DD8F, dark chocolate #2E1A10, cobalt #1F3FC4",
            "emerald #0E3B2C, bone #ECE8DC, vermilion #FF5A36",
            "sand #E6CFAE, burnt clay #4A1F12, cobalt #1E49C8",
            "night blue #0E1A3A, snow #E9F0FA, amber #FFB23E",
            "dove grey #DDE0E2, carbon #17191B, signal red #C81E1A",
            "chalk #EFF3F1, bottle green #12352A, crimson #BE1622",
            "storm grey #C6CFD5, navy #12233D, cherry red #B00E28",
            "peach plaster #F1C6AB, aubergine #3A1130, ultramarine #2B3FD6",
            "ice blue #DFEEF4, ink blue #0C2A3A, burnt orange #C2410C",
            "moss #323F24, oat #EAE4D3, lilac #C9A7F0",
            "deep teal #06343A, pale mint #E3F1EE, coral #FF8A73",
            "lemon #FFE94A, charcoal #1F1F1D, royal blue #1746D1",
            "lavender grey #DAD8E6, dark plum #2C1936, bottle green #0F5A43",
            "oxblood #3B0A12, plaster pink #F2D9D3, sky blue #8CC8F0",
            "forest #16301F, stone #E4E4DB, sulphur yellow #E8D33F",
            "dusty rose #E7BDBB, oxblood #3E0C16, leaf green #14622F",
            "cloud white #F6F8FA, graphite #1C2733, petrol #006D77",
            "apricot #F6B27A, espresso #2B1408, deep petrol #0B4F5C"
        };

        public static string Starts(string kind)
        {
            Random pick = new Random();
            StringBuilder sb = new StringBuilder();
            if (kind == "picture") return "";
            if (kind == "sheet" || kind == "slides") sb.Append("\n- if no photograph carries it, the shape of one and the material of another: ").Append(Two(pick));
            if (kind != "app") sb.Append("\n- typefaces on Google Fonts: ").Append(Three(Faces, pick));
            if (kind != "page") sb.Append("\n- ground, text, accent, if one of them belongs to the subject: ").Append(Some(Colours, pick, 7));
            return sb.ToString();
        }

        static string Two(Random pick) { return Shapes[pick.Next(Shapes.Length)] + " in " + Materials[pick.Next(Materials.Length)]; }

        static string Three(string[] from, Random pick) { return Some(from, pick, 3); }

        static string Some(string[] from, Random pick, int count)
        {
            List<string> l = new List<string>(from), r = new List<string>();
            for (int i = 0; i < count; i++) { int k = pick.Next(l.Count); r.Add(l[k]); l.RemoveAt(k); }
            return string.Join("; ", r.ToArray());
        }
    }
}
