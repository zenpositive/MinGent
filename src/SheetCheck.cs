using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class SheetCheck
    {
        static string At(SheetGrid g, int col, int row, bool named) { string a = BookEdit.Name(col, row); return named ? (Regex.IsMatch(g.Name, @"^[\p{L}_][\p{L}\d_.]*$") ? g.Name : "'" + g.Name + "'") + "!" + a : a; }

        static string List(List<string> l, int most) { return string.Join(", ", l.GetRange(0, Math.Min(most, l.Count)).ToArray()) + (l.Count > most ? " and " + (l.Count - most) + " more" : ""); }

        static void Walk(SheetNode n, Action<SheetNode> use)
        {
            use(n);
            if (n.Args != null) foreach (SheetNode a in n.Args) Walk(a, use);
        }

        static SheetArea Place(SheetCalc c, SheetGrid here, int col, int row, SheetNode n)
        {
            SheetGrid s = n.Sheet == null ? here : c.Sheet(n.Sheet);
            if (s == null) return null;
            int c1 = n.C1 + (n.AC1 ? 0 : col), c2 = n.C2 + (n.AC2 ? 0 : col), r1 = n.R1 + (n.AR1 ? 0 : row), r2 = n.R2 + (n.AR2 ? 0 : row);
            return new SheetArea { Sheet = s, C1 = Math.Min(c1, c2), C2 = Math.Max(c1, c2), R1 = Math.Min(r1, r2), R2 = Math.Max(r1, r2) };
        }

        static bool Heading(SheetGrid g, int col, int row)
        {
            double v = (double)g.At(col, row).Value;
            if (v < 1900 || v > 2100 || v != Math.Floor(v)) return false;
            for (int c = 0; c < Math.Min(g.Cols, 60); c++) { SheetCell o = g.At(c, row); if (o != null && o.Value is string && ((string)o.Value).Trim().Length > 0) return true; }
            return false;
        }

        internal static string Shape(SheetNode n)
        {
            if (n.Kind == SheetNode.Ref) return (n.Sheet ?? "") + "!" + (n.AC1 ? "$" : "") + n.C1 + "," + (n.AR1 ? "$" : "") + n.R1 + (n.Area ? ":" + (n.AC2 ? "$" : "") + n.C2 + "," + (n.AR2 ? "$" : "") + n.R2 : "");
            StringBuilder sb = new StringBuilder().Append(n.Kind).Append(n.Text).Append(n.Kind == SheetNode.Const ? Convert.ToString(n.Value, CultureInfo.InvariantCulture) : "").Append('(');
            if (n.Args != null) foreach (SheetNode a in n.Args) sb.Append(Shape(a)).Append(';');
            return sb.Append(')').ToString();
        }

        static readonly string[] Finders = { "COUNTIF", "COUNTIFS", "SUMIF", "SUMIFS", "AVERAGEIF", "AVERAGEIFS", "MAXIFS", "MINIFS", "VLOOKUP", "HLOOKUP", "XLOOKUP", "LOOKUP", "MATCH", "XMATCH", "INDEX", "RANK", "RANK.EQ", "RANK.AVG", "LARGE", "SMALL", "PERCENTILE", "PERCENTILE.INC", "PERCENTRANK" };
        static readonly HashSet<double> Common = new HashSet<double> { 0, 1, 2, 3, 4, 5, 6, 7, 10, 12, 24, 30, 31, 52, 60, 90, 100, 360, 365, 366, 1000, 1440, 3600, 10000, 1000000, 0.5, -1 };

        public static List<string> Look(SheetBook b)
        {
            SheetCalc c = b.Calc;
            List<string> said = new List<string>();
            bool named = c.Sheets.Count > 1;
            Dictionary<string, List<string>> wrong = new Dictionary<string, List<string>>(), cannot = new Dictionary<string, List<string>>(), typed = new Dictionary<string, List<string>>();
            Dictionary<string, List<int>> slides = new Dictionary<string, List<int>>();
            Dictionary<string, string> slid = new Dictionary<string, string>();
            List<string> loops = new List<string>(), hollow = new List<string>(), missed = new List<string>(), odd = new List<string>(), fixedIn = new List<string>(), text = new List<string>(), long1 = new List<string>();
            int follow = 0, formulas = 0;
            foreach (SheetGrid g in c.Sheets)
            {
                Dictionary<int, List<int>> perCol = new Dictionary<int, List<int>>();
                foreach (KeyValuePair<long, SheetCell> kv in g.Cells)
                {
                    int col = (int)(kv.Key & 0xFFFFF), row = (int)(kv.Key >> 20);
                    SheetCell s = kv.Value;
                    if (s.Formula == null) continue;
                    formulas++;
                    List<int> l;
                    if (!perCol.TryGetValue(col, out l)) perCol[col] = l = new List<int>();
                    l.Add(row);
                    string at = At(g, col, row, named);
                    if (s.Problem != null)
                    {
                        if (s.Problem == "it refers to itself") loops.Add(at);
                        else if (s.Problem.IndexOf("depends on", StringComparison.Ordinal) < 0) { if (!cannot.TryGetValue(s.Problem, out l0)) cannot[s.Problem] = l0 = new List<string>(); l0.Add(at); }
                        if (s.Node == null) continue;
                    }
                    XlError e = s.Value as XlError;
                    bool passed = false;
                    if (s.Node == null) continue;
                    Walk(s.Node, delegate(SheetNode n)
                    {
                        if (n.Kind == SheetNode.Const && n.Value is double && !Common.Contains((double)n.Value) && !Common.Contains(-(double)n.Value) && !((double)n.Value >= 1900 && (double)n.Value <= 2100 && (double)n.Value == Math.Floor((double)n.Value)))
                        {
                            string k = ((double)n.Value).ToString("R", CultureInfo.InvariantCulture);
                            List<string> q;
                            if (!typed.TryGetValue(k, out q)) typed[k] = q = new List<string>();
                            if (!q.Contains(at)) q.Add(at);
                        }
                        if (n.Kind == SheetNode.Call && Array.IndexOf(Finders, n.Text) >= 0)
                            foreach (SheetNode q in n.Args)
                                if (q.Kind == SheetNode.Ref && q.Area && !q.WholeCol && !q.WholeRow && !q.AR1 && !q.AR2 && q.R2 - q.R1 >= 2)
                                {
                                    string k = g.Name + "|" + col + "|" + Shape(s.Node);
                                    if (!slides.ContainsKey(k)) slides[k] = new List<int>();
                                    if (!slides[k].Contains(row)) slides[k].Add(row);
                                    SheetArea w = Place(c, g, col, row, q);
                                    if (w != null && !slid.ContainsKey(k)) slid[k] = BookEdit.Name(w.C1, w.R1) + ":" + BookEdit.Name(w.C2, w.R2);
                                }
                        if (n.Kind != SheetNode.Ref) return;
                        SheetArea a = Place(c, g, col, row, n);
                        if (a == null || a.C1 < 0 || a.R1 < 1) return;
                        if (e != null && !passed && a.High * (long)a.Wide < 20000) for (int r = a.R1; r <= a.R2 && !passed; r++) for (int k = a.C1; k <= a.C2; k++) { SheetCell o = a.Sheet.At(k, r); if (o != null && o != s && o.Value is XlError) { passed = true; break; } }
                        if (!n.Area && (n.AC1 && n.AR1 || n.Sheet != null)) { SheetCell o = a.Sheet.At(a.C1, a.R1); if (o == null || o.Value == null && o.Formula == null) hollow.Add(at + " uses " + At(a.Sheet, a.C1, a.R1, n.Sheet != null || named)); }
                    });
                    if (e != null)
                    {
                        if (passed) follow++;
                        else { List<string> q; if (!wrong.TryGetValue(e.Code, out q)) wrong[e.Code] = q = new List<string>(); q.Add(at + " =" + (s.Formula.Length > 60 ? s.Formula.Substring(0, 59) + "\u2026" : s.Formula) + (s.Blocked == null ? "" : " (" + s.Blocked + ")")); }
                    }
                    if (s.Node.Kind == SheetNode.Call && (s.Node.Text == "SUM" || s.Node.Text == "SUBTOTAL") && s.Node.Args.Length > 0)
                    {
                        SheetNode n = s.Node.Args[s.Node.Args.Length - 1];
                        SheetArea a = n.Kind == SheetNode.Ref && n.Area && !n.WholeCol && !n.WholeRow ? Place(c, g, col, row, n) : null;
                        if (a != null && a.Sheet == g && a.C1 == col && a.C2 == col && a.R2 < row)
                        {
                            int gap = 0, before = 0;
                            for (int r = a.R2 + 1; r < row; r++) { SheetCell o = g.At(col, r); if (o != null && o.Value is double) gap++; }
                            for (int r = a.R1 - 1; r > 0; r--) { SheetCell o = g.At(col, r); if (o == null || !(o.Value is double) || o.Formula != null || Heading(g, col, r)) break; before++; }
                            if (gap > 0) missed.Add(at + " =" + s.Formula + " leaves out " + gap + (gap == 1 ? " number" : " numbers") + " between " + BookEdit.Name(col, a.R2 + 1) + " and " + BookEdit.Name(col, row - 1));
                            else if (before > 0 && before < 4) missed.Add(at + " =" + s.Formula + " starts below " + (before == 1 ? "a number" : before + " numbers") + " (" + BookEdit.Name(col, a.R1 - before) + ")");
                        }
                    }
                }
                foreach (KeyValuePair<int, List<int>> kv in perCol)
                {
                    List<int> rows = kv.Value;
                    if (rows.Count < 5) continue;
                    rows.Sort();
                    Dictionary<string, List<int>> shapes = new Dictionary<string, List<int>>();
                    foreach (int r in rows) { SheetCell s = g.At(kv.Key, r); if (s.Node == null) continue; string k = Shape(s.Node); List<int> q; if (!shapes.TryGetValue(k, out q)) shapes[k] = q = new List<int>(); q.Add(r); }
                    List<int> most = null;
                    foreach (List<int> q in shapes.Values) if (most == null || q.Count > most.Count) most = q;
                    if (most == null || most.Count < 4 || most.Count < rows.Count * 0.6) continue;
                    int first = most[0], last = most[most.Count - 1];
                    foreach (List<int> q in shapes.Values) if (q != most && q.Count <= 2) foreach (int r in q) if (r > first && r < last) odd.Add(At(g, kv.Key, r, named) + " (=" + g.At(kv.Key, r).Formula + ")");
                    for (int r = first + 1; r < last; r++) { SheetCell s = g.At(kv.Key, r); if (s != null && s.Formula == null && s.Value is double && !s.Spilled) fixedIn.Add(At(g, kv.Key, r, named)); }
                }
                for (int col = 0; col < Math.Min(g.Cols, 200); col++)
                {
                    int nums = 0, plain = 0;
                    List<string> bad = new List<string>();
                    int from = 0, to = 0;
                    for (int r = 1; r <= Math.Min(g.Rows, 20000); r++)
                    {
                        SheetCell s = g.At(col, r);
                        if (s == null || s.Value == null) continue;
                        if (s.Value is double)
                        {
                            nums++;
                            double d = (double)s.Value;
                            if ((s.Style >= b.Formats.Count || b.Formats[s.Style] == "General") && d != Math.Round(d, 4) && Math.Abs(d) < 1e9) { plain++; if (from == 0) from = r; to = r; }
                            continue;
                        }
                        string t = s.Value as string;
                        double v;
                        if (t != null && s.Formula == null && t.Trim().Length > 0 && Regex.IsMatch(t, @"^\s*[-+]?[\d\s.,]*\d\s*$") && t.Length < 16 && Workspace.Values.TryNumber(t, false, out v) && !Regex.IsMatch(t, @"^0\d")) bad.Add(At(g, col, r, named));
                    }
                    if (bad.Count > 0 && nums > bad.Count) text.AddRange(bad);
                    if (plain > 0) long1.Add(At(g, col, from, named) + (to > from ? ":" + BookEdit.Name(col, to) : ""));
                }
            }
            foreach (KeyValuePair<string, List<string>> kv in wrong)
                said.Add(kv.Key + " in " + List(kv.Value, 5) + "." + (kv.Key == "#DIV/0!" ? " Something is divided by an empty cell or by 0: catch it with IF." : kv.Key == "#REF!" ? " It points to a cell or sheet that isn't there." : kv.Key == "#SPILL!" ? " The formula fills several cells: clear what is in the way or move one of them." : kv.Key == "#CALC!" ? " Nothing matches, so there is nothing to show: FILTER takes a third argument for that." : kv.Key == "#NAME?" ? " A name in it isn't known." : kv.Key == "#N/A" ? " The value looked for isn't in the list." : kv.Key == "#VALUE!" ? " It calculates with text." : ""));
            if (follow > 0) said.Add(follow + (follow == 1 ? " more cell shows" : " more cells show") + " an error only because of that.");
            foreach (KeyValuePair<string, List<string>> kv in cannot) said.Add("Not worked out here, Excel does it on opening: " + List(kv.Value, 4) + " (" + kv.Key + ").");
            if (loops.Count > 0) said.Add("Circular: " + List(loops, 6) + (loops.Count == 1 ? " refers" : " refer") + " to " + (loops.Count == 1 ? "itself" : "themselves") + ", directly or through other cells.");
            foreach (string m in missed.GetRange(0, Math.Min(5, missed.Count))) said.Add(m + ".");
            foreach (KeyValuePair<string, List<int>> kv in slides)
            {
                kv.Value.Sort();
                if (kv.Value.Count < 2 || kv.Value[1] != kv.Value[0] + 1) continue;
                string[] p = kv.Key.Split('|');
                string r = slid[kv.Key];
                said.Add("The range " + r + " in " + At(c.Sheet(p[0]), int.Parse(p[1], CultureInfo.InvariantCulture), kv.Value[0], named) + " slides down with every row below it, so later rows look in the wrong place. Pin it: " + Regex.Replace(r, @"([A-Z]+)(\d+)", "$1$$$2") + ".");
            }
            if (odd.Count > 0) said.Add("Different from the formulas above and below: " + List(odd, 5) + ". Meant that way?");
            if (fixedIn.Count > 0 && fixedIn.Count <= 12) said.Add("A typed number stands between formulas in " + List(fixedIn, 6) + ". Meant that way?");
            if (text.Count > 0) said.Add("Numbers stored as text, so sums skip them: " + List(text, 6) + ".");
            if (hollow.Count > 0) said.Add("Formulas that use an empty cell: " + List(hollow, 5) + ".");
            foreach (KeyValuePair<string, List<string>> kv in typed) if (kv.Value.Count >= 3) said.Add(kv.Key + " is typed into " + kv.Value.Count + " formulas (" + List(kv.Value, 3) + "). Give it a cell of its own with a label, so it can be changed in one place.");
            if (long1.Count > 0) said.Add("No number format, so long decimals show: " + List(long1, 5) + ".");
            if (formulas > 0 && said.Count == 0) said.Add("All " + formulas.ToString("#,0", CultureInfo.InvariantCulture) + (formulas == 1 ? " formula works" : " formulas work") + ", nothing odd found.");
            return said;
        }

        [ThreadStatic] static List<string> l0;

        public static string Report(byte[] xlsx, out byte[] done)
        {
            done = xlsx;
            SheetBook b = new SheetBook(new OfficePackage(xlsx));
            if (!b.Formulas) return "";
            b.Calc.All();
            b.Keep();
            done = b.Pkg.Save();
            return Say(Look(b));
        }

        public static string Say(List<string> said)
        {
            if (said.Count == 0) return "";
            if (said.Count == 1 && said[0].StartsWith("All ", StringComparison.Ordinal)) return "Spreadsheet check: " + said[0] + "\n";
            StringBuilder sb = new StringBuilder("Spreadsheet check:\n");
            foreach (string s in said.GetRange(0, Math.Min(16, said.Count))) sb.Append("- ").Append(s).Append('\n');
            return sb.ToString();
        }
    }
}
