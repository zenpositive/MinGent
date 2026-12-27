namespace MinGent
{
    static class GraphGuide
    {
        public const string Text = @"# A chart that says something

Work in this order: what should people know after three seconds, which comparison shows it, which form makes that comparison easiest, and only then the words and the one colour.

## Which form answers which question
- What changed over time: line. A single stretch with few points: column. Total and parts over time: area or stacked, with at most four parts.
- Which is biggest: bar (long names lie down by themselves), sorted, unless the order means something.
- Before and after, plan and real, two groups per name: dots. Two points in time for several things: slope.
- How a whole splits up: share for several wholes, bar for one whole. A pie only for two or three parts that differ a lot.
- How two things go together: scatter, with trend: true when there is one.
- How values are spread: histogram for one group, box for several (it shows the values themselves when they are few).
- What led from one amount to the next: waterfall, with the changes as values.
- Two directions at once (weekday and hour, product and month): heat.
- Many lines: highlight one or two and leave the rest grey, or split into small charts with the same scale.

## Words
- title: the finding, as a sentence somebody could repeat: ""Rent takes a third of the budget"". Never the topic (""Budget overview"").
- note: what is counted, where, when, and anything people have to know (""Net sales, Finland, 2024 to 2026, without returns"").
- unit on the numbers. For money the currency, for shares %.
- notes: [{""at"": ""2026-03"", ""text"": ""New shop opened""}] explains a jump right where it happens. One or two, short.
- rules: a goal, a limit, the average: [{""at"": 20000, ""name"": ""Goal""}], [{""at"": ""average""}], [{""at"": ""2026-03"", ""name"": ""New price""}].
- source, when the numbers come from somewhere other than the user.

## Colour
One thing in colour, everything else grey: name it in highlight, or name it in the title and it is found. Several colours only when people have to tell several things apart. The same thing keeps its colour in every chart. Red only when red means bad. Set color or colors only for a meaning or a given brand.

## Honest numbers
- Bars start at zero, always. A line may start higher when the change itself is the point.
- Compare like with like: whole months with whole months, per person or per day when the groups differ in size, the same season of the year.
- Two measures of different size go into two charts (split with own_scales), never onto two axes.
- Say what was done to the data: averages or sums, what was left out, how many cases there are.
- Few cases or a sample: show the range (low and high, or error) and say what it means. test in query_data tells whether a difference is more than chance.
- A forecast is a guess with a range: say how far off the method was on the past.

## Options
type, title, note, unit, source, highlight, notes, rules, sort (down, up), forecast (steps ahead, or the label from which your own values are a forecast), split, file, width, height.
From files: files, sql, x, y (one or several columns), by (column that gives the series), names (scatter: column with the names of the points), low and high (columns).
Typed: labels, series [{name, values, x, sizes, points, low, high, error, color}].
options: bands [{from, to, name}] for a stretch of time, log, trend (true, or 2 for a curve), own_scales, values_shown, bins, decimals, from, to, colors, x_unit, x_title, y_title, language, dark, ground, accent, font.
Names that are dates (2026-03, 2026-03-14, 2026 Q1, March 2026) become a real time axis with gaps where data is missing.

## Then look at it
Look at the picture as somebody who sees it for the first time. Is the finding visible without the title? Does anything touch or repeat? Would one series less say more? Fix it with a second call to the same file.

For a page, a document or slides, take the colours, the ground and the typeface from the design (accent, ground, font), and the size of the place it goes to (width, height).
";
    }
}
