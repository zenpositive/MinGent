using System;
using System.Collections.Generic;

namespace MinGent
{
    static class OfficeGuide
    {
        const string Word = @"Edits for this Word file (each is an object with op):
- replace {find, with, all}: keeps the formatting of the words.
- insert {after or before: text in a paragraph or its ¶ number, or at: start/end, text: lines (# heading, - bullet, 1. numbered, **bold**, *italic*), style}
- delete {find or paragraph, through}
- table {table: number or text in it, set: [[row, col, text]], add_rows: [[...]], after_row or before_row, delete_rows: [n]}
- format {find: words, or paragraph, through; bold, italic, underline, strike, color, highlight, size, font, align, style, before, after, line, indent, keep_next, page_break}
- picture {path, after or before, width in cm, align, caption, alt, or replace: picture number}
- header, footer {text with {page} and {pages}, align}
- comment {find, text}: the person who gets the file reads it, so write it as the user would say it to them, polite and with what is asked for instead. delete_comments {id}
- accept_changes, reject_changes
- chart_data {chart: number, labels, series: [{name, values}], title}: new data for a native chart
With track: true text changes are tracked changes that somebody accepts or refuses in Word: right for contracts and for other people's texts.
";

        const string Slides = @"Edits for this PowerPoint file (each is an object with op):
- replace {find, with, all}
- text {slide, shape: id, name, title, subtitle or body (or find: text in it), text: lines, 2 spaces of indent per level}
- format {slide, shape, find, bold, italic, underline, color, size, font, align, fill}
- place {slide, shape, x, y, width, height in cm}, delete_shape {slide, shape}
- picture {slide, path, x, y, width, height in cm, or shape: replace this shape or picture and fill its place, alt}
- add_slide {layout: a layout name of this deck, title, text, to}, duplicate_slide {slide, to}, move_slide {slide, to}, delete_slide {slide}
- notes {slide, text}
- chart_data {slide, chart: number, labels, series: [{name, values}], title}: new data for a native chart
";

        const string Cells = @"Edits for this Excel file (each is an object with op, and sheet unless it is the first one):
- set {cells: {""B4"": 12.5, ""C4"": ""=B4*2"", ""D4"": ""2026-03-14"", ""E2:E306"": ""=C2*D2""}} (a range takes one value or formula for all its cells; write the formula for the first cell, it moves along as in Excel) or {range: ""B4"", values: [[...]]}
- append_rows {rows} (goes above a total row), insert_rows {before: row, rows, col}: formulas, sums, charts and tables below move along, a null value keeps the formula of the row next to it. delete_rows {rows: ""5-8""}
- replace {find, with, all}, add_sheet {name, rows, and everything a sheet can have}
- format, size, merge, view, condition, choices, name, inputs, print, chart: the options stand in guide ""excel"".
Every change is worked out and checked, and the changed sheets are shown to you. what_if: true beside edits shows the results and saves nothing: right for trying a model with other numbers.
";

        const string Excel = @"# A workbook people can trust and change

What should somebody see first, and which numbers will they want to change? Plan the sheets from that.

## Build
- Numbers that may change stand once, in labelled cells (their own sheet when there are many), and everything else is a formula that points to them. Never type a result you worked out: write the formula, so the file goes on working when a number changes.
- One table per block: headings in one row, one kind of thing per column, no empty rows or merged cells inside. Raw data on its own sheet, the answer on the first.
- The same formula all along a row or column. Pin what must not move with $. Catch an empty cell or zero before dividing (IF). Totals with SUM over the whole block.
- FILTER, SORT, UNIQUE, SEQUENCE and the like stand in one cell and fill the cells below and beside it by themselves: leave those empty, D2# means all of them. They, XLOOKUP and LET need Excel 2021, 365 or LibreOffice 24.8, so leave them out for somebody with an older one. =HYPERLINK(""https://..."", ""text"") makes a link.
- A date as 2026-03-14, a share as 12.5%, money with its sign (€45.00): Mingent turns them into real dates and numbers, shown the way the user's PC writes them.

## Look
- Calm: a title, headings that stand out a little, totals with a line above. No frame around every cell, one colour at most. Column widths, number formats, bold totals and fixed headings come by themselves. Set only what should be different.
- As many decimals as somebody needs to decide something, the same all through a table. Big amounts without cents.
- A model people play with: inputs: true writes typed numbers in blue and links to other sheets in green, the way accountants know it.
- Colour a cell only when it asks for something (late, over budget): a condition does it by itself when the numbers change.
- A tracker: choices gives lists to pick from. Something to print: print.
- A chart when a picture says it faster. Its title is what came out, not the topic. Put it beside or under its table.

## Writing it: write_file to a path ending in .xlsx
A plain table: CSV or a Markdown table. Everything else JSON:
{""sheets"": [{""name"": ""Budget"", ""rows"": [[""Budget 2027""], [], [""Item"", ""Jan"", ""Feb""], [""Rent"", ""€900"", ""=B4""], [""Total"", ""=SUM(B4:B4)"", ""=SUM(C4:C4)""]],
 ""columns"": {""A"": 28, ""B:C"": 12},
 ""format"": [{""range"": ""B4:C5"", ""format"": ""#,##0 \""€\""""}, {""range"": ""A5:C5"", ""fill"": ""#EEF4F0""}],
 ""conditions"": [{""range"": ""B5:C5"", ""type"": "">"", ""value"": 1000, ""color"": ""#B42318""}],
 ""charts"": [{""type"": ""column"", ""labels"": ""B3:C3"", ""values"": ""B5:C5"", ""title"": ""February costs the same"", ""at"": ""E3""}],
 ""freeze"": ""B4""}]}
Everything but rows is optional. Rows can be objects too, then their keys are the headings.

## What a sheet can have (the same words are edits for a file that exists: {""op"": ""format"", ""sheet"": ""Budget"", ""range"": ...})
- format: range (""A1:F1"", ""C:D"", ""5"", or several), bold, italic, underline, strike, size, color, font, fill, align, valign, wrap, indent, rotate, border (""bottom"", ""top medium #1F2328"", ""outline"", ""rows"", ""none""), format (a number format: ""#,##0"", ""0.0%"", ""0.00 \""kg\"""", ""d mmm yyyy"", ""date"")
- size: columns {""A"": 24, ""B:E"": 12, ""F"": ""auto""}, rows {""1"": 30}; 0 hides. In a new sheet: columns and heights.
- merge {range}, unmerge
- view: freeze (the first cell that scrolls), grid: false, filter (""A3:F40""), tab (a colour), zoom, hidden. In a new sheet directly.
- condition: range, type (>, <, >=, <=, =, <>, between, text, duplicate, top, bottom, formula, bar, scale), value, to, formula written for the first cell (""=$D5<TODAY()""), color, fill, bold, colors for scale. In a new sheet: conditions.
- choices: range, list ([""Open"", ""Paid""] or ""=Lists!A2:A9""), or from and to for numbers, help
- name: name, refers (""Inputs!B3""), then formulas can say =Tax*B4. In a new sheet: names {""Tax"": ""B3""}
- inputs {range}: typed numbers blue, links green
- print: landscape, fit (""width"" or ""page""), repeat (""1:3""), area, header, footer with {page} and {pages}
- chart: type (column, bar, hbar, stacked, line, area, pie, donut, scatter), range with names in its first row and labels in its first column, or labels and values (one or several ranges); title, highlight (a label), at, to, width and height in px, format, colors. A chart at the cell where one stands replaces it. In a new sheet: charts.

## Afterwards
Mingent works out every formula itself, new functions too, tells you what looks wrong and shows you the sheets, so the first file can be the real one: no test file is needed. Fix it with office on the same file. Then tell the user what the numbers say, and which cells to change.
";

        static string here;

        static string Seen(string key, string value)
        {
            foreach (Microsoft.Win32.RegistryView v in new[] { Microsoft.Win32.RegistryView.Registry64, Microsoft.Win32.RegistryView.Registry32 })
                foreach (Microsoft.Win32.RegistryHive h in new[] { Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryHive.CurrentUser })
                    try
                    {
                        using (Microsoft.Win32.RegistryKey b = Microsoft.Win32.RegistryKey.OpenBaseKey(h, v))
                        using (Microsoft.Win32.RegistryKey k = b.OpenSubKey(key))
                        {
                            string s = k == null ? null : k.GetValue(value) as string;
                            if (!string.IsNullOrEmpty(s)) return s;
                        }
                    }
                    catch (Exception) { }
            return null;
        }

        static string Here()
        {
            if (here != null) return here;
            string name = null, exe = Seen(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\excel.exe", ""), free = Seen(@"SOFTWARE\LibreOffice\UNO\InstallPath", "");
            bool all = false;
            try
            {
                if (exe != null && System.IO.File.Exists(exe.Trim('"')))
                {
                    string ids = Seen(@"SOFTWARE\Microsoft\Office\ClickToRun\Configuration", "ProductReleaseIds") ?? "";
                    foreach (string y in new[] { "2024", "2021", "2019", "2016" }) if (name == null && ids.IndexOf(y, StringComparison.Ordinal) >= 0) name = "Excel " + y;
                    if (name == null || ids.IndexOf("365", StringComparison.Ordinal) >= 0) name = ids.IndexOf("365", StringComparison.Ordinal) >= 0 ? "Excel from Microsoft 365" : System.Diagnostics.FileVersionInfo.GetVersionInfo(exe.Trim('"')).FileMajorPart >= 16 ? "Excel 2016" : "an old Excel";
                    all = name.EndsWith("365", StringComparison.Ordinal) || name.EndsWith("2021", StringComparison.Ordinal) || name.EndsWith("2024", StringComparison.Ordinal);
                }
                else if (free != null && System.IO.File.Exists(System.IO.Path.Combine(free, "soffice.exe")))
                {
                    System.Diagnostics.FileVersionInfo v = System.Diagnostics.FileVersionInfo.GetVersionInfo(System.IO.Path.Combine(free, "soffice.exe"));
                    name = "LibreOffice " + v.FileMajorPart + "." + v.FileMinorPart;
                    all = v.FileMajorPart > 24 || v.FileMajorPart == 24 && v.FileMinorPart >= 8;
                }
            }
            catch (Exception) { }
            return here = name == null ? "No program for spreadsheets was found on this PC. Mingent shows workbooks itself and knows all of the functions above.\n" :
                "On this PC workbooks open in " + name + (all ? ", which knows all of the functions above.\n" : ", which doesn't know FILTER, SORT, UNIQUE, SEQUENCE, XLOOKUP and LET.\n");
        }

        public static string Of(string kind)
        {
            string k = (kind ?? "").Trim().ToLowerInvariant();
            if (k.StartsWith("excel", StringComparison.Ordinal) || k.StartsWith("xls", StringComparison.Ordinal) || k.StartsWith("sheet", StringComparison.Ordinal) || k.StartsWith("spread", StringComparison.Ordinal) || k == "true") return Excel + Here();
            if (k.StartsWith("word", StringComparison.Ordinal) || k.StartsWith("doc", StringComparison.Ordinal)) return Word.Replace("this Word file", "a Word file");
            if (k.StartsWith("power", StringComparison.Ordinal) || k.StartsWith("ppt", StringComparison.Ordinal) || k.StartsWith("slide", StringComparison.Ordinal)) return Slides.Replace("this PowerPoint file", "a PowerPoint file");
            return null;
        }

        public static string Once(ToolContext ctx, string kind)
        {
            string text = kind == "word" ? Word : kind == "excel" ? Cells : Slides;
            if (DesignGuide.Said(ctx, text.Substring(Math.Max(0, text.Length - 80)).Replace("\r", ""))) return "";
            return "\n" + text;
        }

        public static string Help(string kind) { return kind == "word" ? "word" : kind == "excel" ? "excel" : "powerpoint"; }
    }
}
