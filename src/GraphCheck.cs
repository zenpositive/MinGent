using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class GraphTable
    {
        public static string Read(Graph g, string lang)
        {
            StringBuilder sb = new StringBuilder();
            GraphNumbers num = Numbers(g, lang);
            int n = Math.Min(40, g.Xy ? 0 : g.Labels.Count);
            foreach (GraphSeries s in g.Series)
            {
                if (sb.Length > 0) sb.Append(". ");
                if (s.Name.Length > 0) sb.Append(s.Name).Append(": ");
                if (g.Xy) { sb.Append(s.Y.Length).Append(" points"); continue; }
                for (int i = 0; i < n; i++) sb.Append(i == 0 ? "" : ", ").Append(g.Labels[i]).Append(' ').Append(double.IsNaN(s.At(i)) ? "\u2013" : num.Full(s.At(i)));
            }
            return sb.ToString();
        }

        public static GraphNumbers Numbers(Graph g, string lang)
        {
            List<double> all = new List<double>();
            foreach (GraphSeries s in g.Series) all.AddRange(s.Y);
            return new GraphNumbers(GraphWords.Detect(g, lang), g.Unit, g.Format, g.Decimals, all);
        }
    }

    static class GraphCheck
    {
        static string N(double v) { return v.ToString(Math.Abs(v) >= 1000 ? "#,0" : "#,0.##", CultureInfo.InvariantCulture); }

        public static string Facts(Graph g)
        {
            if (g.Xy || g.Kind == "histogram" || g.Kind == "box" || g.Kind == "heat") return Spread(g);
            StringBuilder sb = new StringBuilder();
            bool order = GraphTime.InOrder(g.Labels, GraphWords.Detect(g, "en"));
            GraphTime time = order ? GraphTime.Read(g.Labels, g.Language) : null;
            int gap, round = time == null ? 0 : time.Round(out gap);
            int known = g.Forecast.Length > 0 ? g.Labels.IndexOf(g.Forecast) : -1;
            for (int s = 0; s < Math.Min(6, g.Series.Count); s++)
            {
                double[] y = g.Series[s].Y;
                int hi = -1, lo = -1, first = -1, last = -1, n = 0;
                double sum = 0;
                for (int i = 0; i < (known > 1 ? Math.Min(known, y.Length) : y.Length); i++)
                {
                    if (double.IsNaN(y[i])) continue;
                    if (first < 0) first = i;
                    last = i;
                    n++;
                    sum += y[i];
                    if (hi < 0 || y[i] > y[hi]) hi = i;
                    if (lo < 0 || y[i] < y[lo]) lo = i;
                }
                if (n < 2) continue;
                bool share = g.Unit.IndexOf('%') >= 0 && Math.Abs(sum - 100) > 1.5;
                if (sb.Length > 0) sb.Append("\n");
                if (g.Series.Count > 1) sb.Append(g.Series[s].Name.Length > 0 ? g.Series[s].Name : "Series " + (s + 1)).Append(": ");
                double mid = Workspace.Stats.Median(known > 1 && known < y.Length ? Array.FindAll(y, delegate(double v) { return Array.IndexOf(y, v) < known; }) : y);
                sb.Append("highest ").Append(g.Labels[hi]).Append(' ').Append(N(y[hi])).Append(mid > 0 && n > 2 ? " (" + (y[hi] / mid).ToString("0.0", CultureInfo.InvariantCulture) + " times the middle value)" : "").Append(", lowest ").Append(g.Labels[lo]).Append(' ').Append(N(y[lo])).Append(share ? "" : ", total " + N(sum) + ", mean " + N(sum / n));
                if (order && round > 1 && last + 1 >= 2 * round && n == last + 1)
                {
                    double late = 0, early = 0;
                    for (int i = 0; i < round; i++) { late += y[last - i]; early += y[last - round - i]; }
                    if (share) { late /= round; early /= round; }
                    if (early > 0) sb.Append(share ? ", mean of the last " : ", the last ").Append(round).Append(share ? " " : " together ").Append(N(late)).Append(" against ").Append(N(early)).Append(" in the ").Append(round).Append(" before (").Append(late >= early ? "+" : "").Append(((late / early - 1) * 100).ToString("0.#", CultureInfo.InvariantCulture)).Append(" %)");
                }
                else if (order && y[first] > 0) sb.Append(", from ").Append(g.Labels[first]).Append(" to ").Append(g.Labels[last]).Append(' ').Append(y[last] >= y[first] ? "+" : "").Append(((y[last] / y[first] - 1) * 100).ToString("0.#", CultureInfo.InvariantCulture)).Append(" %");
                else if (!order && !share && sum > 0 && lo >= 0 && y[lo] >= 0) sb.Append(", the highest is ").Append((y[hi] / sum * 100).ToString("0.#", CultureInfo.InvariantCulture)).Append(" % of all");
            }
            bool mixed;
            string pair = Against(g, out mixed);
            if (pair.Length > 0) sb.Append(sb.Length > 0 ? "\n" : "").Append(pair);
            return sb.ToString();
        }

        static string Against(Graph g, out bool mixed)
        {
            mixed = false;
            if (g.Xy || g.Series.Count != 2 || g.Kind == "histogram" || g.Kind == "box" || g.Kind == "heat" || g.Kind == "stacked" || g.Kind == "share") return "";
            List<string> over = new List<string>(), under = new List<string>();
            int even = 0;
            for (int i = 0; i < g.Labels.Count; i++)
            {
                double a = g.Series[0].At(i), b = g.Series[1].At(i);
                if (double.IsNaN(a) || double.IsNaN(b)) continue;
                if (a == b) even++;
                else (b > a ? over : under).Add(g.Labels[i]);
            }
            int n = over.Count + under.Count + even;
            if (n < 4 || g.Series[0].Name.Length == 0 || g.Series[1].Name.Length == 0) return "";
            bool first = under.Count > over.Count;
            List<string> most = first ? under : over, less = first ? over : under;
            string x = g.Series[first ? 0 : 1].Name, y = g.Series[first ? 1 : 0].Name;
            mixed = less.Count + even > 0;
            string but = less.Count == 0 ? "" : less.Count <= 6 ? ", below it in " + string.Join(", ", less.ToArray()) : ", below it in " + less.Count;
            return x + " is above " + y + " in " + (most.Count == n ? "all " + n : most.Count + " of " + n) + but + (even > 0 ? ", the same in " + even : "");
        }

        static readonly Regex Whole = new Regex(@"\b(every|each|all|always|whole|throughout|entire|never|any|joka|kaikki|koko|aina|jeder|jede|jeden|immer|ganze[nrs]?|alle)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Spread(Graph g)
        {
            StringBuilder sb = new StringBuilder();
            for (int s = 0; s < Math.Min(8, g.Series.Count); s++)
            {
                double[] y = g.Series[s].Y;
                if (Workspace.Stats.Count(y) < 2) continue;
                if (sb.Length > 0) sb.Append("\n");
                if (g.Series.Count > 1) sb.Append(g.Series[s].Name).Append(": ");
                sb.Append(Workspace.Stats.Count(y)).Append(" values, median ").Append(N(Workspace.Stats.Median(y))).Append(", middle half ").Append(N(Workspace.Stats.Percentile(y, 25))).Append(" to ").Append(N(Workspace.Stats.Percentile(y, 75))).Append(", from ").Append(N(Workspace.Stats.Min(y))).Append(" to ").Append(N(Workspace.Stats.Max(y)));
                if (g.Series[s].X != null) sb.Append(", correlation ").Append(Workspace.Stats.Correlation(g.Series[s].X, y).ToString("0.00", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        public static List<string> Look(Graph g, List<string> told, DateTime now)
        {
            List<string> l = new List<string>();
            if (told != null) l.AddRange(told);
            int n = g.Xy ? 0 : g.Labels.Count, m = g.Series.Count, points = g.Count;
            bool parts = g.Kind == "share" || g.Kind == "pie" || g.Kind == "donut", spread = g.Kind == "histogram" || g.Kind == "box";
            double top = 0, low = double.MaxValue;
            int missing = 0;
            List<string> gaps = new List<string>();
            foreach (GraphSeries s in g.Series)
                for (int i = 0; i < points; i++)
                {
                    double v = s.At(i);
                    if (double.IsNaN(v)) { if (!g.Xy && !spread) { missing++; if (gaps.Count < 6) gaps.Add((m > 1 ? s.Name + " " : "") + (i < n ? g.Labels[i] : (i + 1).ToString(CultureInfo.InvariantCulture))); } continue; }
                    top = Math.Max(top, Math.Abs(v));
                    low = Math.Min(low, Math.Abs(v));
                }
            if (g.Title.Length == 0) l.Add("No title. Say in it what came out, in one sentence.");
            else if (g.Title.Split(' ').Length <= 5 && !Regex.IsMatch(g.Title, @"\d") && !g.Labels.Exists(delegate(string x) { return x.Length > 2 && g.Title.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0; }))
                l.Add("The title \"" + g.Title + "\" only names the topic. Say what came out (\"December sold twice as much as any other month\") and put what is counted, where and when into note.");
            if (g.Unit.Length == 0 && g.Format.Length == 0 && g.Note.Length == 0 && g.YName.Length == 0 && !parts) l.Add("Nothing says what the numbers are. Give unit (\"\u20ac\", \"%\", \"kWh\") or name what is counted in note.");
            else if (g.Unit.Length == 0 && Regex.IsMatch(g.Title + " " + g.Note + " " + g.YName, @"\b(revenue|sales|price|prices|cost|costs|profit|spend|spending|income|salary|budget|turnover|liikevaihto|myynti|hinta|kulut|umsatz|preis|kosten|oms\u00e4ttning)\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(g.Title + " " + g.Note + " " + g.YName, @"[\u20ac$\u00a3\u00a5%]|\b(euro|eur|usd|dollar|pound|units|pieces|kpl|st\u00fcck|thousand|million|sek|nok|dkk)", RegexOptions.IgnoreCase)) l.Add("These look like amounts of money without a currency. Give unit.");
            if (!g.Xy && !spread && n * m <= 2 && g.Kind != "slope") l.Add("Two numbers or fewer read better as a sentence than as a chart.");
            if ((g.Kind == "line" || g.Kind == "area") && m > 5 && !g.Split && g.Mark.Count == 0) l.Add(m + " lines are hard to follow. Name the one or two that matter in highlight (the others turn grey), or set split so each gets its own small chart.");
            if ((g.Kind == "bar" || g.Kind == "column" || g.Kind == "row") && m > 3 && !g.Split) l.Add("Groups of " + m + " bars are hard to compare. Use lines over time, dots for two or more values per name, split, or fewer series.");
            if ((g.Kind == "stacked" || g.Kind == "share") && m > 5) l.Add(m + " layers are too many to tell apart. Keep the four that matter and add the rest up as \"Other\".");
            if (g.Kind == "line" && n > 2 && !g.Xy && !GraphTime.InOrder(g.Labels, GraphWords.Detect(g, "en"))) l.Add("The labels have no order, so a line between them says nothing. Use bar.");
            if ((g.Kind == "bar" || g.Kind == "row") && m == 1 && n > 3 && g.Sort.Length == 0 && !GraphTime.InOrder(g.Labels, GraphWords.Detect(g, "en")))
            {
                bool down = true, up = true;
                for (int i = 1; i < n; i++) { if (Graph.IsRest(g.Labels[i])) continue; double a = g.Series[0].At(i - 1), b = g.Series[0].At(i); if (b > a) down = false; if (b < a) up = false; }
                if (!down && !up) l.Add("The bars stand in the order they were given. If that order means nothing, set sort: \"down\".");
            }
            if (missing > 0) l.Add(missing + (missing == 1 ? " value is" : " values are") + " missing (" + string.Join(", ", gaps.ToArray()) + (missing > gaps.Count ? ", ..." : "") + "). The chart leaves a gap there. If you know why, say it in note.");
            if (parts && g.Unit.Trim() == "%")
                for (int i = 0; i < (g.Kind == "share" ? n : 1); i++)
                {
                    double sum = 0;
                    if (g.Kind == "share") foreach (GraphSeries s in g.Series) sum += double.IsNaN(s.At(i)) ? 0 : s.At(i); else foreach (double v in g.Series[0].Y) sum += double.IsNaN(v) ? 0 : v;
                    if (Math.Abs(sum - 100) > 1.5) { l.Add("The parts" + (g.Kind == "share" ? " of " + g.Labels[i] : "") + " add up to " + N(sum) + " %, not 100. Check the numbers, or add what is missing as \"Other\"."); break; }
                }
            if (m > 1 && !g.Split && !g.Xy && !spread && !parts && g.Kind != "heat" && g.Kind != "stacked")
            {
                double most = 0, least = double.MaxValue;
                foreach (GraphSeries s in g.Series) { double x = 0; foreach (double v in s.Y) if (!double.IsNaN(v)) x = Math.Max(x, Math.Abs(v)); most = Math.Max(most, x); if (x > 0) least = Math.Min(least, x); }
                if (least < double.MaxValue && most > least * 25) l.Add("The series are of very different size (up to " + N(most) + " and up to " + N(least) + "), so the small one lies flat at the bottom. Set split with own_scales, or show the change in %.");
            }
            if (m == 1 && !g.Xy && !spread && n > 4)
            {
                double mid = Workspace.Stats.Median(g.Series[0].Y);
                if (mid > 0 && top > mid * 12) l.Add("One value (" + N(top) + ") is " + (top / mid).ToString("0", CultureInfo.InvariantCulture) + " times the middle one. Make sure it is right. If it is, say so in a note at that point.");
            }
            HashSet<string> seen = new HashSet<string>();
            if (!g.Xy && !spread) foreach (string x in g.Labels) if (x.Length > 0 && !seen.Add(x)) { l.Add("\"" + x + "\" stands there twice."); break; }
            GraphTime t = g.Xy ? null : GraphTime.Read(g.Labels, g.Language);
            if (t != null && !t.Bare && g.Forecast.Length == 0 && t.At.Length > 2)
            {
                DateTime last = t.At[t.At.Length - 1], end = t.Step == 'y' ? last.AddYears(1) : t.Step == 'q' ? last.AddMonths(3) : t.Step == 'm' ? last.AddMonths(1) : last.AddDays(1);
                if (last <= now && end > now.Date && (end - now).TotalDays > 0.035 * (end - last).TotalDays && t.Step != 'h' && t.Step != 'd') l.Add(g.Labels[n - 1] + " isn't over yet, so its value is too low to compare. Leave it out, or say \"until now\" in a note at that point.");
                else if (last > now) l.Add("The labels go into the future. If those values are a forecast, set forecast to the first of them.");
            }
            bool mixed;
            string pair = Against(g, out mixed);
            if (mixed && Whole.IsMatch(g.Title)) l.Add("Is the title true? " + pair + ". If it says more than that, draw it again with a title that fits.");
            foreach (GraphSeries s in g.Series) if (m > 1 && s.Name.Length == 0) { l.Add("A series has no name, so nobody knows what it is."); break; }
            return l;
        }

        public static string Report(Graph g, List<string> told, bool facts)
        {
            StringBuilder sb = new StringBuilder();
            List<string> l = Look(g, told, DateTime.Now);
            string f = facts ? Facts(g) : "";
            if (g.Found.Count > 0)
            {
                foreach (string s in g.Found) sb.Append(s).Append('\n');
                if (g.Forecast.Length > 0)
                {
                    int from = g.Find(g.Forecast);
                    foreach (GraphSeries s in g.Series)
                    {
                        if (g.Series.Count > 1) sb.Append(s.Name).Append(": ");
                        for (int i = from; i >= 0 && i < Math.Min(g.Labels.Count, from + 60); i++) sb.Append(i > from ? "; " : "").Append(g.Labels[i]).Append(' ').Append(N(s.At(i))).Append(s.Ranged(i) ? " (" + N(s.Low[i]) + " to " + N(s.High[i]) + ")" : "");
                        sb.Append('\n');
                    }
                    sb.Append("The shaded range holds 4 of 5 outcomes if things go on as before. Say that, and how far off the method was on the past, next to the chart, and round a forecast the way people say it (about 300, not 300.44).\n");
                }
            }
            if (f.Length > 0) sb.Append("Worked out from the data (use these figures in the title and the text): ").Append(f).Append('\n');
            if (l.Count > 0) { sb.Append("Chart check:\n"); foreach (string s in l) sb.Append("- ").Append(s).Append('\n'); }
            else sb.Append("Chart check: nothing to change.\n");
            return sb.ToString();
        }
    }
}
