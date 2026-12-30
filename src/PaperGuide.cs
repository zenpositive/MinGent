using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class PaperGuide
    {
        public const string Title = "How to make documents (for this chat)";

        static readonly string[] Faces =
        {
            "Libre Franklin throughout", "Source Serif 4 with Libre Franklin for headings and tables", "Public Sans throughout", "Literata throughout", "IBM Plex Sans throughout", "Spectral with Familjen Grotesk for headings",
            "Familjen Grotesk for headings with Libre Franklin", "Zilla Slab throughout", "Commissioner throughout", "Alegreya with Alegreya Sans for tables", "Gentium Book Plus throughout", "STIX Two Text with IBM Plex Sans for tables", "Figtree throughout", "Atkinson Hyperlegible Next throughout", "Libre Caslon Text with Public Sans for tables"
        };

        const string Text = @"What decides, in this order: what the user asked for; the house style they already have (the last letter or invoice, a Word template, a logo: open it and take over its typefaces, colours, order and words); then this guide. You are the designer. The parts below are a start for what should look ordinary, not a kit. What this document has that others of its kind don't, you lay out yourself.

Who reads it, and what do they do then? That decides the order and the length
- It is read once and answered (a letter, an application, an offer): one page, and the request or the answer in the first lines.
- Somebody enters or pays it (an invoice, an order, a form): number, dates, amount and account stand where a clerk looks for them, and the total and the due date are the biggest things after the name.
- It is looked up (a contract, a manual, minutes, a price list): numbers, headings that name the thing, the same order in every section, a contents list from about eight pages.
- One person skims it and another one checks it (a report, a proposal, a study): the first page says what came out, what it costs and what is asked for. Proof and method come after it.

It is paper, not a website
- No title picture with a slogan, no cards, no rounded boxes, no buttons, no icons in front of headings, no coloured bands across the page, no shadows, nothing three times side by side. A photograph is there to show something the text speaks of, with a caption.
- What orders a page is space, one or two left edges and the weight of the type. Text stands on one edge; dates, numbers or labels may have a narrow column of their own beside it.
- Black text on white. One colour, taken from the sender's sign or the subject, in one or two places: the name, the title, the one figure that counts. A pale tone only behind the one thing that must be found. It has to work on a black and white printer.

Type
- One family, two at most. Text 10 to 11.5 pt, lines 135 to 150 %, 60 to 75 characters. With margins of 20 to 25 mm the text is narrower than the page, and the rest stays empty.
- Title 18 to 28 pt, sections 13 to 15 pt, below that the size of the text in bold. Three levels at most, twice as much space above a heading as below it, and never a heading alone at the foot of a page.
- Bold or italics to stress a word, not both, never underlined, no capitals for whole lines, nothing centred but a certificate. Ragged on the right, hyphenation on, the right lang on <html>.
- Paragraphs are separated by a little space or by an indent, not by both.
- Figures in columns on the right, tabular, all with the same number of decimals, the unit once in the heading. Dates, sums, decimal signs and the size of the page (A4, or Letter in North America) as people write them where the reader lives.

Tables, charts, pictures
- A table has a line under its head and thin ones between the rows, or only space. No boxes around cells, no dark head, no stripes under ten rows. It repeats its head on the next page.
- A chart when the shape matters, a table when somebody needs the figures, a sentence when there are three of them. Real numbers only: the part chart keeps them, so Word and PowerPoint get a real chart.
- Every table and picture has a caption that says what to see in it, and the text speaks of it before it comes.
- Work sums out with code, never in your head, and check that rows, totals and percentages fit together.

Words
- The first sentence says what this is about. Headings of a report are its results as sentences; headings of a contract or manual name the topic. Read alone, one after the other, they tell the whole thing.
- Whole sentences where thoughts belong together. A list only for things that really are a list, without a bold word and a colon at the start of every line. Who does what, how much, until when.
- Nothing that could stand in any document: no ""I hope this finds you well"", ""it is important to note"", ""in conclusion"", ""comprehensive"", ""leverage"", no summary of what was just said, no exclamation marks, no dashes as glue, no emoji.
- Never invent names, numbers, dates, addresses, tax numbers, accounts, references, results or clauses. Leave a visible gap like [tax number], and list the gaps in your answer.

Signs of a machine-made document: a heading over every paragraph, bullets with bold starts everywhere, a cover page and a contents list for three pages, Prepared for and Prepared by, Executive Summary, Introduction and Conclusion around two pages of text, Title Case, lines between all sections, a coloured bar at the top, boxes with key figures, a closing paragraph that says it all again.

The kinds
- Letter: sender, then the address of the reader on the left where the window of an envelope shows it, date, subject in bold (in the US without one, with Re: if needed), greeting, the matter in the first sentence, one thought per paragraph, what happens next and until when, closing, room for the signature, name, enclosures. One page.
- Application and CV: name, what the person does, how to reach them. The latest thing first, dates in a column of their own, and under each job what came of it, with figures where there are some, instead of duties. One page, two after ten years of work. No photo, birth date or marital status unless it is usual there and the user gave it. No bars, stars or percentages for skills, no icons. Software reads it first: ordinary headings, real text, one order.
- Invoice: the word Invoice, seller and buyer with address, tax number, invoice number, date, date of the work, lines with number, unit price and amount, net, tax rate and tax, total, due date, account and reference. Ask for what the law there wants and the user didn't give.
- Offer and proposal: what they get, what it costs and until when on the first page. Then what is included and what isn't, the steps with dates, who does it, terms, a line to sign.
- Report: result, evidence, what follows from it, what is still open. Sources beside the figures.
- Contract, terms, rules: parties with short names, numbered clauses (1, 1.1), one rule in each, must for duties and may for rights, amounts and dates written out, signatures kept together. Say in your answer that somebody who knows the law there should read it.
- Minutes: when, where, who. Decisions first, then a table with who does what until when, then the few lines of discussion somebody will ask about.
- Manual: numbered steps, one action in each, what one sees after it, the warning before the step it belongs to, pictures of the real thing, and at the end what to do when it doesn't work.
- Form: a label above each field, 8 mm of height to write by hand, boxes to tick, who gets it at the end. With real <input>, <textarea>, <select> and checkboxes the PDF and the Word file can be filled in on the screen; both come from this one page. One answer out of several, yes or no too, takes radio buttons with the same name, so that only one can be ticked. No example text inside the fields: it is in the way on paper.

How it is made
- One HTML file in the work folder of this chat. It is your draft: only the finished files (PDF, Word) go where the user wants to have them. Begin with kind document, headline, path and, when you know them, fonts, line, facts and list (one entry per line, cells with |): that writes the paper with its page, typefaces, sizes and tables. Add letter, invoice, cv, clauses, contents, blanks or chart where it fits, and write the rest yourself. Everything in one file, pictures beside it.
- Check it with path: that shows its pages. Look at page breaks, the last page, half-empty pages and the foot of each page.
- save_as gives the finished file from the same page: .pdf to send, print or sign; .docx when somebody goes on writing in it, with styles, real lists, tables, page numbers and typefaces; .pptx for slides. Save both when the user may need both. A quick note for the user alone needs none of this: Markdown written to a .docx or .pdf file is enough.
- A file the user already has stays what it is: change a .docx or .pptx with the office tool and a PDF with the pdf tool, in its own style, and don't set it new unless they want that.";

        public static string For(ToolContext ctx)
        {
            string faces = "\n\nTypefaces for reading that aren't on every generated page, for example: " + DesignGuide.Some(Faces, new Random(), 4) + ". Take the one that fits the sender.";
            return Title + "\n\n" + Text + faces + "\n\nParts (action part):" + DesignParts.PaperList();
        }
    }

    static class PaperStart
    {
        static readonly string[][] Pairs =
        {
            new[] { "Libre Franklin", "Libre Franklin" }, new[] { "Source Serif 4", "Libre Franklin" }, new[] { "Public Sans", "Public Sans" }, new[] { "Literata", "Literata" },
            new[] { "IBM Plex Sans", "IBM Plex Sans" }, new[] { "STIX Two Text", "IBM Plex Sans" }, new[] { "Commissioner", "Commissioner" }, new[] { "Gentium Book Plus", "Gentium Book Plus" }
        };
        static readonly Regex Serif = new Regex(@"\bserif\b|literata|stix|spectral|alegreya(?! sans)|gentium|slab|garamond|\blora\b|merriweather(?! sans)|newsreader|crimson|caslon|baskerville|petrona|vollkorn|cardo|bitter|playfair|fraunces", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Figure = new Regex(@"^[^\p{L}\d]*\d[\d\s.,'\u2019\u00a0\u202f:/\u2212\u2013-]*(?:\s?(?:%|\u20ac|\$|\u00a3|kr|EUR|USD|kg|g|t|h|min|km|m|cm|mm|kWh|pcs|kpl))?[^\p{L}\d]*$", RegexOptions.CultureInvariant);

        static string E(string s) { return (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;"); }

        static string Table(List<string[]> rows, string[] heads)
        {
            int wide = heads == null ? 0 : heads.Length;
            foreach (string[] r in rows) wide = Math.Max(wide, r.Length);
            bool[] num = new bool[wide];
            for (int c = 1; c < wide; c++)
            {
                bool any = false, all = true;
                foreach (string[] r in rows) if (c < r.Length && r[c].Length > 0) { any = true; all &= Figure.IsMatch(r[c]); }
                num[c] = any && all;
            }
            StringBuilder sb = new StringBuilder("<figure><table>");
            if (heads != null)
            {
                sb.Append("<thead><tr>");
                for (int c = 0; c < wide; c++) sb.Append(num[c] ? "<th class=\"n\">" : "<th>").Append(E(c < heads.Length ? heads[c] : "")).Append("</th>");
                sb.Append("</tr></thead>");
            }
            sb.Append("<tbody>\n");
            foreach (string[] r in rows)
            {
                sb.Append("<tr>");
                for (int c = 0; c < wide; c++) sb.Append(num[c] ? "<td class=\"n\">" : "<td>").Append(E(c < r.Length ? r[c] : "")).Append("</td>");
                sb.Append("</tr>\n");
            }
            return sb.Append("</tbody></table></figure>\n").ToString();
        }

        static string Set(string text, string[] heads)
        {
            StringBuilder sb = new StringBuilder();
            List<string[]> rows = new List<string[]>();
            List<string> points = new List<string>();
            Action close = delegate
            {
                if (rows.Count > 0) { sb.Append(Table(rows, heads != null && heads.Length == rows[0].Length ? heads : null)); rows.Clear(); }
                if (points.Count == 1 || points.Count > 0 && points.Exists(delegate(string p) { return p.Length > 160; })) foreach (string p in points) sb.Append("<p>").Append(E(p)).Append("</p>\n");
                else if (points.Count > 0) { sb.Append("<ul>\n"); foreach (string p in points) sb.Append("<li>").Append(E(p)).Append("</li>\n"); sb.Append("</ul>\n"); }
                points.Clear();
            };
            foreach (string raw in (text ?? "").Replace("\r", "").Split('\n'))
            {
                string l = raw.Trim().TrimStart('-', '*').Trim();
                if (l.Length == 0) { close(); continue; }
                string[] cells = Array.ConvertAll(l.Split('|'), delegate(string c) { return c.Trim(); });
                if (l.StartsWith("#", StringComparison.Ordinal) || cells.Length == 1 && l.EndsWith(":", StringComparison.Ordinal) && l.Length < 80) { close(); sb.Append("<h2>").Append(E(l.Trim('#', ':', ' '))).Append("</h2>\n"); }
                else if (cells.Length == 1) { if (rows.Count > 0) close(); points.Add(l); }
                else if (cells.Length == 2 && cells[1].Length > 60) { close(); sb.Append("<h3>").Append(E(cells[0])).Append("</h3>\n<p>").Append(E(cells[1])).Append("</p>\n"); }
                else { if (points.Count > 0) close(); rows.Add(cells); }
            }
            close();
            return sb.ToString();
        }

        static string One(Dictionary<string, object> o, string k)
        {
            object v;
            if (!o.TryGetValue(k, out v) || v == null) return "";
            List<object> l = v as List<object>;
            if (l == null) return Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
            return string.Join("\n", l.ConvertAll(delegate(object x)
            {
                List<object> cells = x as List<object>;
                Dictionary<string, object> named = x as Dictionary<string, object>;
                if (cells == null && named != null) cells = new List<object>(named.Values);
                return cells == null ? Convert.ToString(x, CultureInfo.InvariantCulture) : string.Join(" | ", cells.ConvertAll(delegate(object c) { return Convert.ToString(c, CultureInfo.InvariantCulture); }).ToArray());
            }).ToArray());
        }

        static List<string> Names(string fonts)
        {
            List<string> l = new List<string>();
            foreach (string part in Regex.Split(fonts ?? "", "[,;\n]+"))
            {
                string n = Regex.Replace(part, @"\b(?:[1-9]00|italics?|wide(?:st)?|and|with|throughout|for \w+.*)\b", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                n = Regex.Replace(n, @"\s+", " ").Trim(' ', '"', '\'', '+');
                if (n.Length > 0 && !l.Contains(n)) l.Add(n);
            }
            return l;
        }

        public static ToolOutcome Begin(ToolContext ctx, Dictionary<string, object> o, string path, string fonts)
        {
            string title = One(o, "headline").TrimEnd('.'), err;
            if (title.Length == 0) return ToolOutcome.Fail("headline is missing: what this document is, as people would call it.");
            string wants = Path.GetExtension(path ?? "").ToLowerInvariant(), full = AgentPaths.Resolve(string.IsNullOrEmpty(path) ? "document.html" : path, ctx.Workspace, out err);
            if (full == null) return ToolOutcome.Fail(err);
            if (wants != ".html" && wants != ".htm") full = Path.ChangeExtension(full, ".html");
            int sum = 0;
            foreach (char c in title) sum += c;
            string[] pair = Pairs[sum % Pairs.Length];
            List<string> faces = Names(fonts);
            string text = faces.Count == 0 ? pair[0] : faces.Find(delegate(string n) { return faces.Count > 1 && Serif.IsMatch(n); }) ?? faces[faces.Count - 1], head = faces.Count == 0 ? pair[1] : faces.Find(delegate(string n) { return n != text; }) ?? text;
            ToolOutcome fail;
            string target = FileJobTool.Output(ctx, full, null, out fail);
            if (target == null) return fail;
            string note = "", want = !string.IsNullOrEmpty(fonts) ? fonts : text == head ? text + " 400 400 italic 600 700" : text + " 400 600, " + head + " 400 600 700";
            if (string.IsNullOrEmpty(fonts)) want = want.Replace("400 400 italic", "400");
            ToolOutcome got = WebFonts.Save(ctx, want, Path.Combine(Path.GetDirectoryName(target), "fonts"));
            if (got.Error) { if (!string.IsNullOrEmpty(fonts)) return got; note = "\nThe typefaces could not be saved, so it stands in the ones of this computer: name others with fonts."; }
            string line = One(o, "line"), lang = One(o, "lang"), size = One(o, "size");
            string[] heads = One(o, "columns").Length == 0 ? null : Array.ConvertAll(One(o, "columns").Split(One(o, "columns").IndexOf('|') >= 0 ? '|' : ','), delegate(string c) { return c.Trim(); });
            string body = "<h1>" + E(title) + "</h1>\n" + (line.Length > 0 ? "<p class=\"lead\">" + E(line) + "</p>\n" : "") + Set(One(o, "facts"), heads) + Set(One(o, "list"), heads), html = DesignParts.Paper;
            html = Regex.Replace(html, @"<body>[\s\S]*</body>", delegate(Match m) { return "<body>\n" + body + "</body>"; });
            html = html.Replace("[What it is, as people would call the file]", E(title)).Replace("<html lang=\"en\">", "<html lang=\"" + (Regex.IsMatch(lang, "^[A-Za-z]{2,3}(-[A-Za-z]{2,4})?$") ? lang : "en") + "\">");
            string kind = Serif.IsMatch(text) ? "serif" : "sans-serif";
            html = Regex.Replace(html, @"--text: ([^;]*?)""Text face"", sans-serif", delegate(Match m) { return "--text: " + m.Groups[1].Value + "\"" + text + "\", " + kind; });
            html = html.Replace("\"Text face\"", "\"" + head + "\"");
            if (Serif.IsMatch(head)) html = html.Replace("\"" + head + "\", sans-serif", "\"" + head + "\", serif");
            if (head != text) html = html.Replace("table { width: 100%;", "table, small, figcaption { font-family: \"" + head + "\", sans-serif; }\ntable { width: 100%;");
            if (Regex.IsMatch(size + " " + One(o, "format"), @"\bletter\b", RegexOptions.IgnoreCase)) html = html.Replace("size: A4;", "size: letter;").Replace("210mm", "8.5in");
            File.WriteAllText(target, html, new UTF8Encoding(false));
            string said = FileJobTool.Rel(ctx, target) + " is written as paper: an " + (html.Contains("size: letter") ? "8.5 x 11 in" : "A4") + " page with margins, page numbers, sizes for headings, lists, tables and figures, and " + (text == head ? text : text + " with " + head + " for headings and tables") + ". What you gave stands in it; the rest is yours to write and to order.\nThe body is exactly this now, so go on with edit_file without reading it first:\n" +
                (body.Length > 6000 ? body.Substring(0, 6000) + "\n(and so on)" : body) +
                "Classes that are ready: .lead, .n (figures on the right), .note (a pale ground for the one thing that must be found), .page (begins a new page), figure with figcaption. A real chart: parts chart with this path. For a letter, an invoice, a CV, clauses, a contents list or fields to fill in take that part. Then check it with path, and save_as makes the " + (wants == ".docx" ? "Word file" : "PDF or the Word file") + " from it." + note;
            ToolOutcome r = ToolOutcome.Ok(said, "Wrote " + Path.GetFileName(target));
            r.Paths = new List<string> { target };
            return r;
        }
    }

    static partial class DesignParts
    {
        internal static string Paper { get { return Papers[0][2]; } }
        internal static readonly string[] PaperNames = { "paper", "letter", "invoice", "cv", "clauses", "contents", "blanks" };

        static readonly string[][] Papers =
        {
            new[] { "paper", "the file to begin with: page, sizes, headings, lists, tables, figures, page numbers", @"<!DOCTYPE html>
<html lang=""en"">
<head>
<meta charset=""utf-8"">
<title>[What it is, as people would call the file]</title>
<link rel=""stylesheet"" href=""fonts/fonts.css"">
<style>
:root { --ink: #000; --soft: #58585b; --line: #c8c8cb; --accent: #000; --tint: #f1f1f2; --text: 400 10.5pt/1.48 ""Text face"", sans-serif; --head: 700 1em/1.15 ""Text face"", sans-serif; }
@page { size: A4; margin: 22mm 24mm 24mm; @bottom-right { content: counter(page) "" / "" counter(pages); font: 8.5pt/1 ""Text face""; color: #58585b; } }
@page :first { @bottom-right { content: none; } }
*, ::before, ::after { box-sizing: border-box; margin: 0; }
body { background: #fff; color: var(--ink); font: var(--text); -webkit-print-color-adjust: exact; print-color-adjust: exact; }
h1, h2, h3 { font: var(--head); text-wrap: balance; break-after: avoid; }
h1 { max-width: 20em; margin-bottom: 5mm; font-size: 22pt; line-height: 1.1; }
h2 { margin: 9mm 0 2.4mm; font-size: 14pt; }
h3 { margin: 5.5mm 0 1mm; font-size: 1em; }
p, li, dd, blockquote { max-width: 38em; text-wrap: pretty; hyphens: auto; orphans: 3; widows: 3; }
p + p { margin-top: 2.6mm; }
ul, ol { margin: 2.6mm 0; padding-left: 5mm; }
li + li { margin-top: 1mm; }
.lead { font-size: 1.25em; line-height: 1.4; }
small, figcaption { font-size: .85em; line-height: 1.4; color: var(--soft); }
blockquote { margin: 4mm 0; padding-left: 5mm; }
figure { margin: 6mm 0; break-inside: avoid; }
figure > img { display: block; width: 100%; height: auto; }
figcaption { margin-top: 2mm; }
table { width: 100%; border-collapse: collapse; font-size: .94em; font-variant-numeric: tabular-nums; }
thead { display: table-header-group; }
th, td { padding: 1.6mm 5mm 1.6mm 0; border-bottom: .3pt solid var(--line); text-align: left; vertical-align: top; }
th { font-weight: 600; }
thead th { border-bottom: .7pt solid var(--ink); vertical-align: bottom; }
tr { break-inside: avoid; }
.n { text-align: right; white-space: nowrap; }
tr > :last-child { padding-right: 0; }
a { color: inherit; }
.note { margin: 6mm 0; padding: 4mm 5mm; background: var(--tint); break-inside: avoid; }
.page { break-before: page; }
@media screen { html { background: #85888d; } body { width: 210mm; margin: 32px auto; padding: 22mm 24mm; zoom: min(1, (100vw - 40px) / 210mm); box-shadow: 0 10px 50px rgb(0 0 0 / .3); } }
</style>
</head>
<body>
<h1>[Title]</h1>
<p class=""lead"">[What came out, or what this is about, in one or two sentences]</p>
<h2>[Heading]</h2>
<p>[...]</p>
<figure><table><thead><tr><th>[...]</th><th class=""n"">[..., unit]</th></tr></thead><tbody><tr><td>[...]</td><td class=""n"">[...]</td></tr></tbody></table><figcaption>Table 1. [What to see in it.]</figcaption></figure>
</body>
</html>" },
            new[] { "letter", "a letter: sender, address for a window envelope, date, subject, signature", @"<article class=""letter"">
  <header><p class=""from"">[Sender]</p><p class=""reach"">[Telephone]<br>[email]</p></header>
  <address class=""to"">[Name]<br>[Street]<br>[Town]</address>
  <p class=""day"">[Date]</p>
  <h1>[What it is about]</h1>
  <p>[Greeting]</p>
  <p>[...]</p>
  <p>[Closing]</p>
  <p class=""sign"">[Name]<br>[What they do]</p>
</article>
<style>
@page { size: A4; margin: 20mm 25mm 25mm; @bottom-left { content: ""[Sender, address, register]""; font: 8pt/1.3 ""Text face""; color: #58585b; } @bottom-right { content: none; } }
.letter header { display: flex; justify-content: space-between; align-items: baseline; }
.letter .from { font: var(--head); font-size: 14pt; color: var(--accent); }
.letter .reach { font-size: 9pt; color: var(--soft); text-align: right; }
.letter .to { height: 40mm; margin-top: 18mm; font-style: normal; }
.letter .day { margin-bottom: 8mm; }
.letter h1 { margin-bottom: 4.5mm; font-size: 1em; line-height: 1.48; }
.letter p + p { margin-top: 3.2mm; }
.letter .sign { margin-top: 18mm; }
</style>" },
            new[] { "invoice", "an invoice: both sides, dates, lines, tax, total, how to pay", @"<article class=""invoice"">
  <header><p class=""from""><b>[Seller]</b>[What they do]<br>[Address]</p><div><h1>Invoice</h1><p>[Number]</p></div></header>
  <div class=""who""><div><h2>For</h2><p>[Buyer]<br>[Address]</p></div><dl><dt>Date</dt><dd>[...]</dd><dt>Pay by</dt><dd><b>[...]</b></dd><dt>Work done</dt><dd>[...]</dd><dt>VAT number</dt><dd>[...]</dd></dl></div>
  <table>
    <thead><tr><th>Work</th><th class=""n"">Number</th><th class=""n"">Price</th><th class=""n"">Amount</th></tr></thead>
    <tbody><tr><td>[What]<small>[Which, when]</small></td><td class=""n"">[2]</td><td class=""n"">[0.00]</td><td class=""n"">[0.00]</td></tr></tbody>
    <tfoot><tr><td colspan=""3"" class=""n"">Without VAT</td><td class=""n"">[0.00]</td></tr><tr><td colspan=""3"" class=""n"">VAT [21 %]</td><td class=""n"">[0.00]</td></tr><tr class=""total""><td colspan=""3"" class=""n"">To pay</td><td class=""n"">[0.00]</td></tr></tfoot>
  </table>
  <h2>How to pay</h2>
  <p>[Account, name, reference. Who to ask.]</p>
</article>
<style>
.invoice header { display: grid; grid-template-columns: 1fr auto; margin-bottom: 16mm; }
.invoice .from b { display: block; font: var(--head); font-size: 15pt; }
.invoice h1 { margin: 0; font-size: 24pt; text-align: right; }
.invoice h1 + p { text-align: right; color: var(--soft); }
.invoice .who { display: grid; grid-template-columns: 1fr 64mm; gap: 10mm; margin-bottom: 14mm; }
.invoice h2 { margin: 0 0 1mm; font-size: 1em; }
.invoice table + h2 { margin-top: 16mm; }
.invoice dl { display: grid; grid-template-columns: auto auto; gap: .6mm 6mm; align-content: start; }
.invoice dt { color: var(--soft); }
.invoice dd { text-align: right; font-variant-numeric: tabular-nums; }
.invoice table { font-size: 1em; }
.invoice td { padding-block: 2.6mm; }
.invoice td small { display: block; }
.invoice .n { padding: 2.6mm 0 2.6mm 6mm; }
.invoice thead .n { padding-block: 1.6mm; }
.invoice tfoot td { padding-block: 1.4mm; border: 0; }
.invoice tfoot tr:first-child td { padding-top: 4mm; }
.invoice tfoot .total td { padding-top: 2.6mm; border-top: .7pt solid var(--ink); font-size: 1.3em; font-weight: 700; }
</style>" },
            new[] { "cv", "a CV: dates in a column of their own", @"<article class=""cv"">
  <h1>[Name]</h1>
  <p class=""what"">[What they do]</p>
  <p class=""reach"">[Town, country]<br>[Telephone, email]</p>
  <section><h2>Work</h2>
    <p class=""when"">[2021 to now]</p><div><h3>[Position, employer, town]</h3><ul><li>[What came of it]</li></ul></div>
    <p class=""when"">[2017 to 2021]</p><div><h3>[...]</h3><ul><li>[...]</li></ul></div>
  </section>
  <section><h2>Education</h2>
    <p class=""when"">[2017]</p><div><h3>[Degree, school, town]</h3><p>[...]</p></div>
  </section>
</article>
<style>
.cv h1 { margin: 0; font-size: 26pt; line-height: 1.05; }
.cv .what { margin-top: 1.5mm; font-size: 1.2em; color: var(--soft); }
.cv .reach { margin: 5mm 0 9mm; }
.cv section { display: grid; grid-template-columns: 34mm 1fr; gap: 4.5mm 6mm; padding-top: 3mm; border-top: .5pt solid var(--ink); }
.cv section + section { margin-top: 8mm; }
.cv h2 { grid-column: 1 / -1; margin: 0 0 -1.5mm; font-size: 1.2em; }
.cv h3 { margin: 0; font-weight: 600; }
.cv .when { margin: 0; color: var(--soft); font-variant-numeric: tabular-nums; }
.cv ul { margin: 1mm 0 0; padding-left: 4mm; }
.cv li + li { margin-top: .5mm; }
</style>" },
            new[] { "clauses", "numbered clauses for contracts, terms and rules, with lines to sign", @"<article class=""clauses"">
  <h1>[Agreement on ...]</h1>
  <p>Between [name, address] (the [short name]) and [name, address] (the [short name]).</p>
  <ol>
    <li><h2>[Topic]</h2><ol><li>[One rule.]</li><li>[One rule.]</li></ol></li>
    <li><h2>[Topic]</h2><ol><li>[One rule.]</li></ol></li>
  </ol>
  <div class=""signs""><div><p></p><small>For the [...], place and date</small></div><div><p></p><small>For the [...], place and date</small></div></div>
</article>
<style>
.clauses h1 { margin-bottom: 8mm; font-size: 18pt; }
.clauses ol { margin: 0; padding: 0; list-style: none; }
.clauses > ol { margin-top: 6mm; counter-reset: a; }
.clauses > ol > li { counter-increment: a; margin-top: 6mm; }
.clauses h2 { margin: 0; font-size: 1em; }
.clauses h2::before { content: counter(a) "".""; display: inline-block; width: 11mm; }
.clauses ol ol { margin-top: 1.5mm; counter-reset: b; }
.clauses ol ol > li { position: relative; counter-increment: b; margin-top: 1.5mm; padding-left: 11mm; max-width: 40em; }
.clauses ol ol > li::before { content: counter(a) ""."" counter(b); position: absolute; left: 0; }
.clauses .signs { display: grid; grid-template-columns: 1fr 1fr; gap: 14mm; margin-top: 16mm; break-inside: avoid; }
.clauses .signs p { padding-top: 16mm; border-bottom: .5pt solid var(--ink); }
.clauses .signs small { display: block; margin-top: 1.5mm; }
</style>" },
            new[] { "contents", "a contents list; the page numbers fill themselves in when it is saved, and Word gets a real one", @"<nav class=""toc"">
  <h2>Contents</h2>
  <a href=""#[id of the heading]"">[The heading, word for word]</a>
  <a class=""sub"" href=""#[id]"">[A heading of the next level]</a>
</nav>
<style>
.toc { margin: 10mm 0 12mm; break-inside: avoid; }
.toc a { display: grid; grid-template-columns: 1fr auto; gap: 8mm; max-width: 125mm; padding: .9mm 0; text-decoration: none; }
.toc a::after { content: attr(data-page); font-variant-numeric: tabular-nums; }
.toc .sub { padding-left: 6mm; color: var(--soft); }
</style>" },
            new[] { "blanks", "a form: fields to fill in by hand or on the screen", @"<form class=""form"">
  <label>Name <input name=""name""></label>
  <label class=""half"">Date of birth <input name=""born""></label><label class=""half"">Telephone <input name=""telephone""></label>
  <fieldset><legend>[One question]</legend><label class=""tick""><input type=""checkbox"" name=""[answer]""> [Answer]</label><label class=""tick""><input type=""checkbox"" name=""[other]""> [Other answer]</label></fieldset>
  <fieldset><legend>[Yes or no question]</legend><label class=""tick""><input type=""radio"" name=""[question]"" value=""yes""> [Yes]</label><label class=""tick""><input type=""radio"" name=""[question]"" value=""no""> [No]</label></fieldset>
  <label>[What we should know] <textarea name=""notes"" rows=""4""></textarea></label>
</form>
<style>
.form { display: grid; grid-template-columns: 1fr 1fr; gap: 5mm 8mm; margin-top: 6mm; }
.form > * { grid-column: 1 / -1; min-width: 0; padding: 0; border: 0; }
.form > .half { grid-column: auto; }
.form label, .form legend { font-size: .9em; }
.form legend { margin-bottom: 1.5mm; }
.form input, .form textarea { display: block; width: 100%; height: 8mm; margin-top: 1mm; padding: 0 1.5mm; border: 0; border-bottom: .5pt solid var(--ink); border-radius: 0; background: none; font: inherit; }
.form textarea { height: auto; min-height: 30mm; border: .5pt solid var(--line); resize: none; }
.form .tick { display: flex; align-items: center; gap: 2.5mm; min-height: 7mm; font-size: 1em; }
.form + * { margin-top: 7mm; }
.form .tick input { flex: none; appearance: none; width: 4mm; height: 4mm; margin: 0; padding: 0; border: .5pt solid var(--ink); }
.form .tick input[type=""radio""] { border-radius: 50%; }
</style>" }
        };

        public static string PaperList()
        {
            StringBuilder sb = new StringBuilder();
            foreach (string[] p in Papers) sb.Append("\n- ").Append(p[0]).Append(": ").Append(p[1]);
            sb.Append("\n- chart: ").Append(Array.Find(All, delegate(string[] x) { return x[0] == "chart"; })[1]);
            return sb.ToString();
        }
    }
}
