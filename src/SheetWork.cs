using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed partial class SheetCalc
    {
        sealed class Lambda { public string[] Names; public SheetNode Body; public Dictionary<string, object> Outer; }

        object Arg(SheetNode[] a, int i) { return i < a.Length ? Eval(a[i]) : null; }
        object One(SheetNode[] a, int i) { return i < a.Length ? Single(Eval(a[i])) : null; }
        bool Has(SheetNode[] a, int i) { return i < a.Length && a[i].Kind != SheetNode.Missing; }

        double Num(SheetNode[] a, int i, double none)
        {
            if (!Has(a, i)) return none;
            double d;
            XlError e = ToNumber(One(a, i), out d);
            if (e != null) throw new Stop(e);
            return d;
        }

        string Str(SheetNode[] a, int i, string none)
        {
            if (!Has(a, i)) return none;
            object v = One(a, i);
            if (v is XlError) throw new Stop((XlError)v);
            return Text(v);
        }

        bool Yes(object v)
        {
            v = Single(v);
            if (v is XlError) throw new Stop((XlError)v);
            if (v is bool) return (bool)v;
            if (v is double) return (double)v != 0;
            if (v == null) return false;
            string s = (string)v;
            if (s.Equals("TRUE", StringComparison.OrdinalIgnoreCase)) return true;
            if (s.Equals("FALSE", StringComparison.OrdinalIgnoreCase)) return false;
            throw new Stop(XlError.Value);
        }

        bool Yes(SheetNode[] a, int i, bool none) { return Has(a, i) ? Yes(Eval(a[i])) : none; }

        sealed class Stop : Exception { public readonly XlError Error; public Stop(XlError e) { Error = e; } }

        void Each(object v, bool direct, Action<object, bool> use)
        {
            List<object> many = v as List<object>;
            if (many != null) { foreach (object o in many) Each(o, false, use); return; }
            SheetArea a = v as SheetArea;
            if (a != null)
            {
                a = Trim(a);
                if (a.High * (long)a.Wide > 4 * (long)a.Sheet.Cells.Count + 100)
                {
                    List<long> keys = new List<long>();
                    foreach (long k in a.Sheet.Cells.Keys) { int c = (int)(k & 0xFFFFF), r = (int)(k >> 20); if (c >= a.C1 && c <= a.C2 && r >= a.R1 && r <= a.R2) keys.Add(k); }
                    keys.Sort();
                    foreach (long k in keys) use(Read(a.Sheet, (int)(k & 0xFFFFF), (int)(k >> 20)), true);
                    return;
                }
                for (int r = a.R1; r <= a.R2; r++) for (int c = a.C1; c <= a.C2; c++) use(Read(a.Sheet, c, r), true);
                return;
            }
            object[,] g = v as object[,];
            if (g != null) { foreach (object o in g) use(o, true); return; }
            use(v, !direct);
        }

        List<double> Nums(SheetNode[] a, int from)
        {
            List<double> l = new List<double>();
            for (int i = from; i < a.Length; i++) Add(l, a[i]);
            return l;
        }

        void Add(List<double> l, SheetNode n)
        {
            Each(Eval(n), true, delegate(object v, bool part)
            {
                if (v is XlError) throw new Stop((XlError)v);
                if (v is double) { l.Add((double)v); return; }
                if (part || v == null) return;
                double d;
                XlError e = ToNumber(v, out d);
                if (e != null) throw new Stop(e);
                l.Add(d);
            });
        }

        object[,] Box(object v)
        {
            v = Flat(v);
            object[,] g = v as object[,];
            return g ?? new object[1, 1] { { v } };
        }

        static List<object> Line(object[,] g) { List<object> l = new List<object>(); foreach (object o in g) l.Add(o); return l; }

        static bool Like(string pattern, string text)
        {
            StringBuilder sb = new StringBuilder("^");
            for (int i = 0; i < pattern.Length; i++)
            {
                char c = pattern[i];
                if (c == '~' && i + 1 < pattern.Length) sb.Append(Regex.Escape(pattern[++i].ToString()));
                else if (c == '*') sb.Append(".*"); else if (c == '?') sb.Append('.'); else sb.Append(Regex.Escape(c.ToString()));
            }
            return Regex.IsMatch(text, sb.Append('$').ToString(), RegexOptions.IgnoreCase | RegexOptions.Singleline);
        }

        Predicate<object> Rule(object want)
        {
            want = Single(want);
            if (want is XlError) { XlError w = (XlError)want; return delegate(object v) { return v == w; }; }
            if (want == null) want = 0.0;
            string s = want as string;
            if (s == null) return delegate(object v) { return v != null && !(v is XlError) && (v is string && want is double ? Read((string)v, out same) && same == (double)want : Rank(v) == Rank(want) && Order(v, want) == 0); };
            Match m = Regex.Match(s, "^(<=|>=|<>|<|>|=)?(.*)$", RegexOptions.Singleline);
            string op = m.Groups[1].Value, rest = m.Groups[2].Value;
            double d;
            bool number = Read(rest, out d);
            object flag = rest.Equals("TRUE", StringComparison.OrdinalIgnoreCase) ? (object)true : rest.Equals("FALSE", StringComparison.OrdinalIgnoreCase) ? (object)false : null;
            if (op == "" || op == "=" || op == "<>")
            {
                Predicate<object> eq;
                if (rest.Length == 0) eq = delegate(object v) { return op == "" ? v == null || v is string && ((string)v).Length == 0 : v == null; };
                else if (number) eq = delegate(object v) { double x; return v is double ? Order(v, d) == 0 : v is string && Read((string)v, out x) && x == d; };
                else if (flag != null) eq = delegate(object v) { return v is bool && (bool)v == (bool)flag; };
                else if (XlError.Of(rest) != null) { XlError e = XlError.Of(rest); eq = delegate(object v) { return v == e; }; }
                else eq = delegate(object v) { return v is string && Like(rest, (string)v); };
                if (op == "<>") return delegate(object v) { return !eq(v); };
                return eq;
            }
            return delegate(object v)
            {
                if (number ? !(v is double) : !(v is string)) return false;
                int k = Order(v, number ? (object)d : rest);
                return op == "<" ? k < 0 : op == ">" ? k > 0 : op == "<=" ? k <= 0 : k >= 0;
            };
        }

        double same;

        List<int> Fits(SheetNode[] a, int from, out int high, out int wide)
        {
            high = wide = -1;
            List<object[,]> areas = new List<object[,]>();
            List<Predicate<object>> rules = new List<Predicate<object>>();
            for (int i = from; i + 1 < a.Length; i += 2)
            {
                object v = Eval(a[i]);
                SheetArea q = v as SheetArea;
                if (q != null && q.High > 5000 && i > from) { SheetArea t = new SheetArea { Sheet = q.Sheet, C1 = q.C1, C2 = q.C2, R1 = q.R1, R2 = q.R1 + high - 1 }; areas.Add(Raw(t)); }
                else if (q != null && q.High > 5000) { int most = 1; for (int k = i; k + 1 < a.Length; k += 2) { SheetArea z = Eval(a[k]) as SheetArea; if (z != null) most = Math.Max(most, Math.Min(z.R2, z.Sheet.Rows) - z.R1 + 1); } SheetArea t = new SheetArea { Sheet = q.Sheet, C1 = q.C1, C2 = q.C2, R1 = q.R1, R2 = q.R1 + most - 1 }; areas.Add(Raw(t)); }
                else areas.Add(Box(v));
                rules.Add(Rule(Eval(a[i + 1])));
                int h = areas[areas.Count - 1].GetLength(0), w = areas[areas.Count - 1].GetLength(1);
                if (high < 0) { high = h; wide = w; } else if (h != high || w != wide) throw new Stop(XlError.Value);
            }
            List<int> l = new List<int>();
            for (int r = 0; r < high; r++)
                for (int c = 0; c < wide; c++)
                {
                    bool ok = true;
                    for (int k = 0; k < areas.Count && ok; k++) ok = rules[k](areas[k][r, c]);
                    if (ok) l.Add(r * wide + c);
                }
            return l;
        }

        object[,] Raw(SheetArea a)
        {
            object[,] g = new object[a.High, a.Wide];
            for (int r = 0; r < a.High; r++) for (int c = 0; c < a.Wide; c++) g[r, c] = Read(a.Sheet, a.C1 + c, a.R1 + r);
            return g;
        }

        List<double> Chosen(SheetNode n, List<int> at, int wide, int high)
        {
            object v = Eval(n);
            SheetArea a = v as SheetArea;
            List<double> l = new List<double>();
            object[,] g = a == null ? Box(v) : null;
            foreach (int k in at)
            {
                int r = k / wide, c = k % wide;
                object o = a != null ? Read(a.Sheet, a.C1 + c, a.R1 + r) : r < g.GetLength(0) && c < g.GetLength(1) ? g[r, c] : null;
                if (o is XlError) throw new Stop((XlError)o);
                if (o is double) l.Add((double)o);
            }
            return l;
        }

        static double Total(List<double> l) { double s = 0, c = 0; foreach (double d in l) { double y = d - c, t = s + y; c = t - s - y; s = t; } return s; }

        static double Rounded(double v, int places, int way)
        {
            if (v == 0 || Math.Abs(v) > 1e25) return v;
            decimal m;
            try { m = (decimal)v; } catch (OverflowException) { return v; }
            decimal p = 1;
            for (int i = 0; i < Math.Min(20, Math.Abs(places)); i++) p *= 10;
            decimal x = places >= 0 ? m * p : m / p;
            x = way == 0 ? Math.Round(x, MidpointRounding.AwayFromZero) : way < 0 ? decimal.Truncate(x) : x >= 0 ? decimal.Ceiling(x) : decimal.Floor(x);
            return (double)(places >= 0 ? x / p : x * p);
        }

        object Spread(string f, SheetNode[] a)
        {
            int from = f == "COUNTIF" || f == "COUNTIFS" || f == "SUMIF" || f == "AVERAGEIF" ? 1 : 2;
            bool many = f.EndsWith("IFS", StringComparison.Ordinal);
            for (int i = from; i < a.Length && (many || i == 1); i += 2)
            {
                SheetNode n = a[i];
                if (n.Kind == SheetNode.Const || n.Kind == SheetNode.Ref && !n.Area) continue;
                object[,] g = Flat(Eval(n)) as object[,];
                if (g == null || g.Length < 2) continue;
                int at = i;
                Dictionary<string, object> had = new Dictionary<string, object>();
                return Map(g, delegate(object v)
                {
                    string k = (v == null ? "" : v.GetType().Name) + Text(v);
                    object r;
                    if (had.TryGetValue(k, out r)) return r;
                    SheetNode[] b = (SheetNode[])a.Clone();
                    b[at] = new SheetNode { Value = v };
                    return had[k] = Single(Invoke(f, b));
                });
            }
            return null;
        }

        object Invoke(string f, SheetNode[] a)
        {
            try
            {
                if (f.EndsWith("IF", StringComparison.Ordinal) && f.Length > 2 || f.EndsWith("IFS", StringComparison.Ordinal) && f.Length > 3) { object all = Spread(f, a); if (all != null) return all; }
                return Do(f, a);
            }
            catch (Stop e) { return e.Error; }
            catch (ArgumentException) { return XlError.Num; }
            catch (ArithmeticException) { return XlError.Num; }
        }

        object Lift(SheetNode[] a, int count, Func<object[], object> f)
        {
            object[] v = new object[Math.Max(a.Length, count)];
            int h = 1, w = 1;
            bool many = false;
            for (int i = 0; i < a.Length; i++)
            {
                v[i] = Eval(a[i]);
                SheetArea q = v[i] as SheetArea;
                if (q != null) v[i] = Flat(q);
                object[,] g = v[i] as object[,];
                if (g != null) { many = true; h = Math.Max(h, g.GetLength(0)); w = Math.Max(w, g.GetLength(1)); }
            }
            Func<int, int, object> at = delegate(int r, int c)
            {
                object[] x = new object[v.Length];
                for (int i = 0; i < v.Length; i++) { object[,] g = v[i] as object[,]; x[i] = g == null ? v[i] : g[g.GetLength(0) == 1 ? 0 : Math.Min(r, g.GetLength(0) - 1), g.GetLength(1) == 1 ? 0 : Math.Min(c, g.GetLength(1) - 1)]; if (x[i] is XlError) return x[i]; }
                try { return f(x); } catch (Stop e) { return e.Error; } catch (ArgumentException) { return XlError.Value; }
            };
            if (!many) return at(0, 0);
            object[,] o = new object[h, w];
            for (int r = 0; r < h; r++) for (int c = 0; c < w; c++) o[r, c] = at(r, c);
            return o;
        }

        double D(object v) { double d; XlError e = ToNumber(v, out d); if (e != null) throw new Stop(e); return d; }

        object Maths(SheetNode[] a, Func<double, double> f) { return Lift(a, 1, delegate(object[] x) { double r = f(D(x[0])); return double.IsNaN(r) || double.IsInfinity(r) ? (object)XlError.Num : r; }); }

        DateTime Date(object v) { double d = D(v); if (d < 0 || d > 2958465.999) throw new Stop(XlError.Num); return CellFormat.Day(d); }

        object Do(string f, SheetNode[] a)
        {
            List<double> l;
            int h, w;
            switch (f)
            {
                case "IF": { object t = Eval(a[0]); object[,] g = Flat(t) as object[,]; if (g != null && g.Length > 1) { object y = Has(a, 1) ? Flat(Eval(a[1])) : 0.0, n = Has(a, 2) ? Flat(Eval(a[2])) : a.Length > 2 ? (object)0.0 : false; object p = Zip(g, y, delegate(object c, object v) { return c is XlError ? c : Yes(c) ? new KeyValuePair<bool, object>(true, v) : new KeyValuePair<bool, object>(false, null); }); return Zip(p, n, delegate(object c, object v) { return c is KeyValuePair<bool, object> ? ((KeyValuePair<bool, object>)c).Key ? ((KeyValuePair<bool, object>)c).Value : v : c; }); } return Yes(t) ? Has(a, 1) ? Eval(a[1]) : 0.0 : a.Length > 2 ? Has(a, 2) ? Eval(a[2]) : 0.0 : (object)false; }
                case "IFERROR": case "IFNA": { object v = Flat(Eval(a[0])); if (v is object[,]) { object e = Flat(Arg(a, 1)); return Zip(v, e, delegate(object x, object y) { return x is XlError && (f == "IFERROR" || x == XlError.NA) ? y ?? "" : x; }); } return v is XlError && (f == "IFERROR" || v == XlError.NA) ? Arg(a, 1) ?? (Has(a, 1) ? 0.0 : (object)"") : v; }
                case "IFS": for (int i = 0; i + 1 < a.Length; i += 2) if (Yes(Eval(a[i]))) return Eval(a[i + 1]); return XlError.NA;
                case "SWITCH": { object v = One(a, 0); if (v is XlError) return v; int i = 1; for (; i + 1 < a.Length; i += 2) { object c = One(a, i); if (!(c is XlError) && Rank(c) == Rank(v) && Order(v, c) == 0) return Eval(a[i + 1]); } return i < a.Length ? Eval(a[i]) : XlError.NA; }
                case "CHOOSE": { int i = (int)Num(a, 0, 0); return i < 1 || i >= a.Length ? XlError.Value : Eval(a[i]); }
                case "AND": case "OR": case "XOR": { bool any = false, all = true, some = false, odd = false; foreach (SheetNode n in a) Each(Eval(n), true, delegate(object v, bool part) { if (v is XlError) throw new Stop((XlError)v); if (v == null || v is string && part) return; bool b = Yes(v); any = true; all &= b; some |= b; odd ^= b; }); return !any ? (object)XlError.Value : f == "AND" ? all : f == "OR" ? some : odd; }
                case "NOT": return Lift(a, 1, delegate(object[] x) { return !Yes(x[0]); });
                case "TRUE": return true;
                case "FALSE": return false;
                case "LET": { Dictionary<string, object> d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase); lets.Add(d); try { int i = 0; for (; i + 2 < a.Length || i + 1 < a.Length && a.Length % 2 == 1 && i + 1 < a.Length - 0 && i < a.Length - 1; i += 2) { object v = Eval(a[i + 1]); d[a[i].Text ?? ""] = v; } object r = Eval(a[a.Length - 1]); return r; } finally { lets.Remove(d); } }
                case "LAMBDA": { List<string> names = new List<string>(); for (int i = 0; i < a.Length - 1; i++) names.Add(a[i].Text ?? ""); return new Lambda { Names = names.ToArray(), Body = a[a.Length - 1] }; }
                case "MAP": case "BYROW": case "BYCOL": case "REDUCE": case "SCAN": return Applied(f, a);

                case "SUM": return Total(Nums(a, 0));
                case "AVERAGE": l = Nums(a, 0); return l.Count == 0 ? (object)XlError.Div : Total(l) / l.Count;
                case "COUNT": { int n = 0; foreach (SheetNode q in a) Each(Eval(q), true, delegate(object v, bool part) { double d; if (v is double || !part && v != null && !(v is XlError) && ToNumber(v, out d) == null) n++; }); return (double)n; }
                case "COUNTA": { int n = 0; foreach (SheetNode q in a) Each(Eval(q), true, delegate(object v, bool part) { if (v != null) n++; }); return (double)n; }
                case "COUNTBLANK": { SheetArea q = Eval(a[0]) as SheetArea; if (q == null) return XlError.Value; long full = 0; Each(q, true, delegate(object v, bool part) { if (v != null && !(v is string && ((string)v).Length == 0)) full++; }); return (double)(q.High * (long)q.Wide - full); }
                case "MAX": l = Nums(a, 0); { double m = l.Count == 0 ? 0 : l[0]; foreach (double d in l) m = Math.Max(m, d); return m; }
                case "MIN": l = Nums(a, 0); { double m = l.Count == 0 ? 0 : l[0]; foreach (double d in l) m = Math.Min(m, d); return m; }
                case "PRODUCT": l = Nums(a, 0); { double m = l.Count == 0 ? 0 : 1; foreach (double d in l) m *= d; return m; }
                case "SUMSQ": { double m = 0; foreach (double d in Nums(a, 0)) m += d * d; return m; }
                case "AVERAGEA": case "MAXA": case "MINA": case "STDEVA": { l = new List<double>(); foreach (SheetNode n in a) Each(Eval(n), true, delegate(object v, bool part) { if (v is XlError) throw new Stop((XlError)v); if (v == null) return; l.Add(v is double ? (double)v : v is bool ? (bool)v ? 1 : 0 : part ? 0 : D(v)); }); if (l.Count == 0) return f == "AVERAGEA" ? (object)XlError.Div : 0.0; double[] x = l.ToArray(); return f == "AVERAGEA" ? Total(l) / l.Count : f == "MAXA" ? Workspace.Stats.Max(x) : f == "MINA" ? Workspace.Stats.Min(x) : Workspace.Stats.StdDev(x); }
                case "SUMIF": case "AVERAGEIF": { List<int> at = Fits(new[] { a[0], a[1] }, 0, out h, out w); l = Chosen(Has(a, 2) ? a[2] : a[0], at, w, h); return f == "SUMIF" ? Total(l) : l.Count == 0 ? (object)XlError.Div : Total(l) / l.Count; }
                case "COUNTIF": case "COUNTIFS": { List<int> at = Fits(a, 0, out h, out w); return (double)at.Count; }
                case "SUMIFS": case "AVERAGEIFS": case "MAXIFS": case "MINIFS": { List<int> at = Fits(a, 1, out h, out w); l = Chosen(a[0], at, w, h); double[] x = l.ToArray(); return f == "SUMIFS" ? Total(l) : l.Count == 0 ? f == "AVERAGEIFS" ? (object)XlError.Div : 0.0 : f == "AVERAGEIFS" ? Total(l) / l.Count : f == "MAXIFS" ? Workspace.Stats.Max(x) : Workspace.Stats.Min(x); }
                case "SUMPRODUCT": { object[,] m = null; foreach (SheetNode n in a) { object[,] g = Box(Eval(n)); foreach (object o in g) if (o is XlError) return o; if (m == null) { m = (object[,])g.Clone(); for (int r = 0; r < m.GetLength(0); r++) for (int c = 0; c < m.GetLength(1); c++) m[r, c] = m[r, c] is double ? m[r, c] : 0.0; if (a.Length == 1) for (int r = 0; r < m.GetLength(0); r++) for (int c = 0; c < m.GetLength(1); c++) m[r, c] = g[r, c] is double ? g[r, c] : 0.0; continue; } if (g.GetLength(0) != m.GetLength(0) || g.GetLength(1) != m.GetLength(1)) return XlError.Value; for (int r = 0; r < m.GetLength(0); r++) for (int c = 0; c < m.GetLength(1); c++) m[r, c] = (double)m[r, c] * (g[r, c] is double ? (double)g[r, c] : 0); } double s = 0; foreach (object o in m) s += (double)o; return s; }
                case "SUBTOTAL": case "AGGREGATE":
                    {
                        int k = (int)Num(a, 0, 0), skip = f == "AGGREGATE" ? (int)Num(a, 1, 0) : 0;
                        if (k > 100) k -= 100;
                        l = new List<double>();
                        int all = 0;
                        int last = f == "AGGREGATE" && k >= 14 ? 3 : a.Length;
                        for (int i = f == "AGGREGATE" ? 2 : 1; i < last; i++)
                        {
                            object v = Eval(a[i]);
                            SheetArea q = v as SheetArea;
                            if (q != null) { q = Trim(q); for (int r = q.R1; r <= q.R2; r++) for (int c = q.C1; c <= q.C2; c++) { SheetCell cell = q.Sheet.At(c, r); if (cell == null || cell.Formula != null && Regex.IsMatch(cell.Formula, @"\b(SUBTOTAL|AGGREGATE)\(", RegexOptions.IgnoreCase)) continue; object o = Read(q.Sheet, c, r); if (o is XlError) { if (skip == 2 || skip == 3 || skip == 6 || skip == 7) continue; return o; } if (o != null) all++; if (o is double) l.Add((double)o); } }
                            else Each(v, true, delegate(object o, bool part) { if (o is XlError) { if (skip == 2 || skip == 3 || skip == 6 || skip == 7) return; throw new Stop((XlError)o); } if (o != null) all++; if (o is double) l.Add((double)o); });
                        }
                        double[] x = l.ToArray();
                        switch (k)
                        {
                            case 1: return l.Count == 0 ? (object)XlError.Div : Total(l) / l.Count;
                            case 2: return (double)l.Count;
                            case 3: return (double)all;
                            case 4: return l.Count == 0 ? 0 : Workspace.Stats.Max(x);
                            case 5: return l.Count == 0 ? 0 : Workspace.Stats.Min(x);
                            case 6: { double m = l.Count == 0 ? 0 : 1; foreach (double d in l) m *= d; return m; }
                            case 7: return Workspace.Stats.StdDev(x);
                            case 8: return Workspace.Stats.StdDevPop(x);
                            case 9: return Total(l);
                            case 10: return Workspace.Stats.Variance(x);
                            case 11: return Workspace.Stats.VariancePop(x);
                            case 12: return l.Count == 0 ? (object)XlError.Num : Workspace.Stats.Median(x);
                            case 14: case 15: { int q = (int)Num(a, 3, 1); l.Sort(); return q < 1 || q > l.Count ? (object)XlError.Num : k == 14 ? l[l.Count - q] : l[q - 1]; }
                            case 16: return Workspace.Stats.Percentile(x, Num(a, 3, 0) * 100);
                        }
                        return XlError.Value;
                    }

                case "ABS": return Maths(a, Math.Abs);
                case "SQRT": return Maths(a, Math.Sqrt);
                case "EXP": return Maths(a, Math.Exp);
                case "LN": return Maths(a, delegate(double x) { return x <= 0 ? double.NaN : Math.Log(x); });
                case "LOG10": return Maths(a, delegate(double x) { return x <= 0 ? double.NaN : Math.Log10(x); });
                case "LOG": return Lift(a, 2, delegate(object[] x) { double v = D(x[0]), b = x[1] == null ? 10 : D(x[1]); return v <= 0 || b <= 0 ? XlError.Num : b == 1 ? XlError.Div : b == 10 ? (object)Math.Log10(v) : Math.Log(v) / Math.Log(b); });
                case "SIN": return Maths(a, Math.Sin);
                case "COS": return Maths(a, Math.Cos);
                case "TAN": return Maths(a, Math.Tan);
                case "ASIN": return Maths(a, Math.Asin);
                case "ACOS": return Maths(a, Math.Acos);
                case "ATAN": return Maths(a, Math.Atan);
                case "SINH": return Maths(a, Math.Sinh);
                case "COSH": return Maths(a, Math.Cosh);
                case "TANH": return Maths(a, Math.Tanh);
                case "ASINH": return Maths(a, delegate(double x) { return Math.Sign(x) * Math.Log(Math.Abs(x) + Math.Sqrt(x * x + 1)); });
                case "ACOSH": return Maths(a, delegate(double x) { return x < 1 ? double.NaN : Math.Log(x + Math.Sqrt(x * x - 1)); });
                case "ATANH": return Maths(a, delegate(double x) { return 0.5 * Math.Log((1 + x) / (1 - x)); });
                case "ATAN2": { double x = Num(a, 0, 0), y = Num(a, 1, 0); return x == 0 && y == 0 ? (object)XlError.Div : Math.Atan2(y, x); }
                case "DEGREES": return Maths(a, delegate(double x) { return x * 180 / Math.PI; });
                case "RADIANS": return Maths(a, delegate(double x) { return x * Math.PI / 180; });
                case "PI": return Math.PI;
                case "SIGN": return Maths(a, delegate(double x) { return Math.Sign(x); });
                case "INT": return Maths(a, delegate(double x) { double r = Math.Round(x); return Math.Abs(x - r) < 1e-12 * Math.Max(1, Math.Abs(x)) ? r : Math.Floor(x); });
                case "TRUNC": return Lift(a, 2, delegate(object[] x) { return Rounded(D(x[0]), x[1] == null ? 0 : (int)D(x[1]), -1); });
                case "ROUND": return Lift(a, 2, delegate(object[] x) { return Rounded(D(x[0]), (int)D(x[1]), 0); });
                case "ROUNDDOWN": return Lift(a, 2, delegate(object[] x) { return Rounded(D(x[0]), (int)D(x[1]), -1); });
                case "ROUNDUP": return Lift(a, 2, delegate(object[] x) { return Rounded(D(x[0]), (int)D(x[1]), 1); });
                case "MROUND": return Lift(a, 2, delegate(object[] x) { double v = D(x[0]), m = D(x[1]); return m == 0 ? 0.0 : v * m < 0 ? (object)XlError.Num : Rounded(Math.Round(v / m, MidpointRounding.AwayFromZero) * m, 12, 0); });
                case "CEILING": case "FLOOR": case "CEILING.MATH": case "FLOOR.MATH": case "CEILING.PRECISE": case "FLOOR.PRECISE": case "ISO.CEILING":
                    return Lift(a, 3, delegate(object[] x)
                    {
                        double v = D(x[0]), m = x[1] == null ? 1 : D(x[1]);
                        bool up = f.IndexOf("CEIL", StringComparison.Ordinal) >= 0, old = f == "CEILING" || f == "FLOOR";
                        if (m == 0) return up || !old ? 0.0 : (object)XlError.Div;
                        if (old && v > 0 && m < 0) return XlError.Num;
                        double s = Math.Abs(m), q = v / s, n = Math.Round(q);
                        bool away = old ? v < 0 && m < 0 : v < 0 && x[2] != null && D(x[2]) != 0;
                        double r = Math.Abs(q - n) < 1e-11 * Math.Max(1, Math.Abs(q)) ? n : up != away ? Math.Ceiling(q) : Math.Floor(q);
                        return Rounded(r * s, 12, 0);
                    });
                case "MOD": return Lift(a, 2, delegate(object[] x) { double v = D(x[0]), m = D(x[1]); if (m == 0) return XlError.Div; double r = v - m * Math.Floor(v / m); return Math.Abs(r - m) < 1e-12 * Math.Abs(m) ? 0.0 : Math.Abs(r) < 1e-12 * Math.Abs(m) ? 0.0 : r; });
                case "QUOTIENT": { double y = Num(a, 1, 0); return y == 0 ? (object)XlError.Div : Math.Truncate(Num(a, 0, 0) / y); }
                case "POWER": return Lift(a, 2, delegate(object[] x) { return Work(D(x[0]), D(x[1]), "^"); });
                case "EVEN": return Maths(a, delegate(double x) { return Math.Sign(x) * Math.Ceiling(Math.Abs(x) / 2) * 2; });
                case "ODD": return Maths(a, delegate(double x) { if (x == 0) return 1; double r = Math.Ceiling(Math.Abs(x)); if (r % 2 == 0) r++; return Math.Sign(x) * r; });
                case "FACT": return Maths(a, delegate(double x) { x = Math.Floor(x); if (x < 0) return double.NaN; double r = 1; for (int i = 2; i <= x; i++) r *= i; return r; });
                case "COMBIN": { double n = Math.Floor(Num(a, 0, 0)), k = Math.Floor(Num(a, 1, 0)); if (k < 0 || n < k) return XlError.Num; double r = 1; k = Math.Min(k, n - k); for (int i = 1; i <= k; i++) r = r * (n - k + i) / i; return Math.Round(r); }
                case "COMBINA": { double n = Math.Floor(Num(a, 0, 0)), k = Math.Floor(Num(a, 1, 0)); n = n + k - 1; if (k < 0 || n < k) return k == 0 ? 1.0 : (object)XlError.Num; double r = 1; for (int i = 1; i <= k; i++) r = r * (n - k + i) / i; return Math.Round(r); }
                case "PERMUT": { double n = Math.Floor(Num(a, 0, 0)), k = Math.Floor(Num(a, 1, 0)); if (k < 0 || n < k) return XlError.Num; double r = 1; for (int i = 0; i < k; i++) r *= n - i; return r; }
                case "GCD": { double g = 0; foreach (double d in Nums(a, 0)) { double x = Math.Floor(Math.Abs(d)), y = g; while (y != 0) { double t = x % y; x = y; y = t; } g = x; } return g; }
                case "LCM": { double r = 1; foreach (double d in Nums(a, 0)) { double x = Math.Floor(Math.Abs(d)); if (x == 0) return 0.0; double p = x, q = r; while (q != 0) { double t = p % q; p = q; q = t; } r = r / p * x; } return r; }
                case "RAND": return dice.NextDouble();
                case "RANDBETWEEN": { double lo = Math.Ceiling(Num(a, 0, 0)), hi = Math.Floor(Num(a, 1, 0)); return hi < lo ? (object)XlError.Num : lo + Math.Floor(dice.NextDouble() * (hi - lo + 1)); }
                case "BASE": { double v = Math.Floor(Num(a, 0, 0)); int b = (int)Num(a, 1, 10), n = (int)Num(a, 2, 0); string s = ""; if (v == 0) s = "0"; while (v > 0) { int q = (int)(v % b); s = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ"[q] + s; v = Math.Floor(v / b); } return s.PadLeft(n, '0'); }
                case "DECIMAL": { double r = 0; int b = (int)Num(a, 1, 10); foreach (char c in Str(a, 0, "").Trim().ToUpperInvariant()) { int q = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ".IndexOf(c); if (q < 0 || q >= b) return XlError.Num; r = r * b + q; } return r; }
                case "SERIESSUM": { double x = Num(a, 0, 0), n = Num(a, 1, 0), m = Num(a, 2, 0), r = 0; int i = 0; foreach (object o in Box(Eval(a[3]))) r += D(o) * Math.Pow(x, n + m * i++); return r; }

                case "MEDIAN": l = Nums(a, 0); return l.Count == 0 ? (object)XlError.Num : Workspace.Stats.Median(l.ToArray());
                case "MODE": case "MODE.SNGL": { l = Nums(a, 0); Dictionary<double, int> n = new Dictionary<double, int>(); int best = 1; double m = double.NaN; foreach (double d in l) { int k; n.TryGetValue(d, out k); n[d] = k + 1; } foreach (double d in l) if (n[d] > best) { best = n[d]; m = d; } return double.IsNaN(m) ? (object)XlError.NA : m; }
                case "STDEV": case "STDEV.S": l = Nums(a, 0); return l.Count < 2 ? (object)XlError.Div : Workspace.Stats.StdDev(l.ToArray());
                case "STDEVP": case "STDEV.P": l = Nums(a, 0); return l.Count < 1 ? (object)XlError.Div : Workspace.Stats.StdDevPop(l.ToArray());
                case "VAR": case "VAR.S": l = Nums(a, 0); return l.Count < 2 ? (object)XlError.Div : Workspace.Stats.Variance(l.ToArray());
                case "VARP": case "VAR.P": l = Nums(a, 0); return l.Count < 1 ? (object)XlError.Div : Workspace.Stats.VariancePop(l.ToArray());
                case "AVEDEV": { l = Nums(a, 0); if (l.Count == 0) return XlError.Num; double m = Total(l) / l.Count, s = 0; foreach (double d in l) s += Math.Abs(d - m); return s / l.Count; }
                case "DEVSQ": { l = Nums(a, 0); if (l.Count == 0) return XlError.Num; double m = Total(l) / l.Count, s = 0; foreach (double d in l) s += (d - m) * (d - m); return s; }
                case "GEOMEAN": { l = Nums(a, 0); double s = 0; foreach (double d in l) { if (d <= 0) return XlError.Num; s += Math.Log(d); } return l.Count == 0 ? (object)XlError.Num : Math.Exp(s / l.Count); }
                case "HARMEAN": { l = Nums(a, 0); double s = 0; foreach (double d in l) { if (d <= 0) return XlError.Num; s += 1 / d; } return l.Count == 0 ? (object)XlError.Num : l.Count / s; }
                case "SKEW": { l = Nums(a, 0); double n = l.Count, m = Total(l) / n, sd = Workspace.Stats.StdDev(l.ToArray()), s = 0; if (n < 3 || sd == 0) return XlError.Div; foreach (double d in l) s += Math.Pow((d - m) / sd, 3); return s * n / ((n - 1) * (n - 2)); }
                case "KURT": { l = Nums(a, 0); double n = l.Count, m = Total(l) / n, sd = Workspace.Stats.StdDev(l.ToArray()), s = 0; if (n < 4 || sd == 0) return XlError.Div; foreach (double d in l) s += Math.Pow((d - m) / sd, 4); return s * n * (n + 1) / ((n - 1) * (n - 2) * (n - 3)) - 3 * (n - 1) * (n - 1) / ((n - 2) * (n - 3)); }
                case "LARGE": case "SMALL": { l = new List<double>(); Add(l, a[0]); l.Sort(); return Map(Eval(a[1]), delegate(object v) { int k = (int)Math.Ceiling(D(v)); return k < 1 || k > l.Count ? (object)XlError.Num : f == "SMALL" ? l[k - 1] : l[l.Count - k]; }); }
                case "PERCENTILE": case "PERCENTILE.INC": case "QUARTILE": case "QUARTILE.INC": { l = new List<double>(); Add(l, a[0]); double p = Num(a, 1, 0); if (f[0] == 'Q') p = Math.Floor(p) / 4; return l.Count == 0 || p < 0 || p > 1 ? (object)XlError.Num : Workspace.Stats.Percentile(l.ToArray(), p * 100); }
                case "PERCENTILE.EXC": case "QUARTILE.EXC": { l = new List<double>(); Add(l, a[0]); l.Sort(); double p = Num(a, 1, 0); if (f[0] == 'Q') p = Math.Floor(p) / 4; double at = p * (l.Count + 1); if (at < 1 || at > l.Count) return XlError.Num; int k = (int)Math.Floor(at); return k >= l.Count ? l[l.Count - 1] : l[k - 1] + (at - k) * (l[k] - l[k - 1]); }
                case "PERCENTRANK": case "PERCENTRANK.INC": { l = new List<double>(); Add(l, a[0]); l.Sort(); double x = Num(a, 1, 0); int n = l.Count; if (n == 0 || x < l[0] || x > l[n - 1]) return XlError.NA; int k = l.FindIndex(delegate(double d) { return d >= x; }); double r = l[k] == x ? n == 1 ? 1 : k / (n - 1.0) : (k - 1 + (x - l[k - 1]) / (l[k] - l[k - 1])) / (n - 1); return Rounded(r, (int)Num(a, 2, 3), -1); }
                case "RANK": case "RANK.EQ": case "RANK.AVG": { l = new List<double>(); Add(l, a[1]); bool up = Num(a, 2, 0) != 0; return Map(Eval(a[0]), delegate(object v) { double x = D(v); int before = 0, eq = 0; foreach (double d in l) { if (d == x) eq++; else if (up ? d < x : d > x) before++; } return eq == 0 ? (object)XlError.NA : before + 1 + (f == "RANK.AVG" ? (eq - 1) / 2.0 : 0); }); }
                case "TRIMMEAN": { l = new List<double>(); Add(l, a[0]); l.Sort(); int k = (int)Math.Floor(l.Count * Num(a, 1, 0) / 2); l = l.GetRange(k, l.Count - 2 * k); return l.Count == 0 ? (object)XlError.Num : Total(l) / l.Count; }
                case "CORREL": case "PEARSON": case "RSQ": case "SLOPE": case "INTERCEPT": case "COVAR": case "COVARIANCE.P": case "COVARIANCE.S": case "STEYX":
                    {
                        double[] y, x;
                        Pairs(a[0], a[1], out y, out x);
                        if (x.Length < 1) return XlError.Div;
                        if (f == "COVAR" || f == "COVARIANCE.P") return x.Length == 1 ? 0.0 : Workspace.Stats.Covariance(x, y) * (x.Length - 1) / x.Length;
                        if (x.Length < 2) return XlError.Div;
                        if (f == "COVARIANCE.S") return Workspace.Stats.Covariance(x, y);
                        double r = Workspace.Stats.Correlation(x, y);
                        if (f == "CORREL" || f == "PEARSON") return double.IsNaN(r) ? (object)XlError.Div : r;
                        if (f == "RSQ") return double.IsNaN(r) ? (object)XlError.Div : r * r;
                        double vx = Workspace.Stats.Variance(x);
                        if (vx == 0) return XlError.Div;
                        double b = Workspace.Stats.Covariance(x, y) / vx, c0 = Workspace.Stats.Mean(y) - b * Workspace.Stats.Mean(x);
                        if (f == "STEYX") { double s = 0; for (int i = 0; i < x.Length; i++) s += Math.Pow(y[i] - c0 - b * x[i], 2); return x.Length < 3 ? (object)XlError.Div : Math.Sqrt(s / (x.Length - 2)); }
                        return f == "SLOPE" ? b : c0;
                    }
                case "FORECAST": case "FORECAST.LINEAR": { double[] y, x; Pairs(a[1], a[2], out y, out x); double vx = Workspace.Stats.Variance(x); if (x.Length < 2 || vx == 0) return XlError.Div; double b = Workspace.Stats.Covariance(x, y) / vx, c0 = Workspace.Stats.Mean(y) - b * Workspace.Stats.Mean(x); return Map(Eval(a[0]), delegate(object v) { return c0 + b * D(v); }); }
                case "TREND": case "GROWTH":
                    {
                        object[,] ys = Box(Eval(a[0]));
                        int n = ys.Length;
                        List<object> yl = Line(ys), xl = Has(a, 1) ? Line(Box(Eval(a[1]))) : null;
                        double[] y = new double[n], x = new double[n];
                        for (int i = 0; i < n; i++) { y[i] = D(yl[i]); if (f == "GROWTH") y[i] = Math.Log(y[i]); x[i] = xl == null ? i + 1 : D(xl[i]); }
                        double vx = Workspace.Stats.Variance(x), b = Workspace.Stats.Covariance(x, y) / vx, c0 = Workspace.Stats.Mean(y) - b * Workspace.Stats.Mean(x);
                        object to = Has(a, 2) ? Eval(a[2]) : null;
                        if (to == null) { object[,] g = new object[ys.GetLength(0), ys.GetLength(1)]; int i = 0; for (int r = 0; r < g.GetLength(0); r++) for (int c = 0; c < g.GetLength(1); c++) g[r, c] = x[i++]; to = Has(a, 1) ? Eval(a[1]) : g; }
                        return Map(to, delegate(object v) { double r = c0 + b * D(v); return f == "GROWTH" ? Math.Exp(r) : r; });
                    }
                case "STANDARDIZE": return (Num(a, 0, 0) - Num(a, 1, 0)) / Num(a, 2, 1);
                case "NORM.DIST": case "NORMDIST": { double x = (Num(a, 0, 0) - Num(a, 1, 0)) / Num(a, 2, 1); return Yes(a, 3, true) ? Workspace.Chance.Normal(x) : Math.Exp(-x * x / 2) / Math.Sqrt(2 * Math.PI) / Num(a, 2, 1); }
                case "NORM.S.DIST": case "NORMSDIST": { double x = Num(a, 0, 0); return Yes(a, 1, true) ? Workspace.Chance.Normal(x) : Math.Exp(-x * x / 2) / Math.Sqrt(2 * Math.PI); }
                case "NORM.S.INV": case "NORMSINV": case "NORM.INV": case "NORMINV": { double p = Num(a, 0, 0); if (p <= 0 || p >= 1) return XlError.Num; double z = p == 0.5 ? 0 : (p < 0.5 ? -1 : 1) * Workspace.Chance.NormalAt(2 * Math.Min(p, 1 - p)); return f.IndexOf(".S.", StringComparison.Ordinal) >= 0 || f == "NORMSINV" ? z : Num(a, 1, 0) + z * Num(a, 2, 1); }
                case "CONFIDENCE": case "CONFIDENCE.NORM": return Workspace.Chance.NormalAt(Num(a, 0, 0.05)) * Num(a, 1, 0) / Math.Sqrt(Num(a, 2, 1));
                case "CONFIDENCE.T": return Workspace.Chance.TAt(Num(a, 0, 0.05), Num(a, 2, 2) - 1) * Num(a, 1, 0) / Math.Sqrt(Num(a, 2, 1));
                case "T.INV.2T": case "TINV": return Workspace.Chance.TAt(Num(a, 0, 0.05), Num(a, 1, 1));
                case "T.DIST.2T": return Workspace.Chance.TP(Num(a, 0, 0), Num(a, 1, 1));
                case "CHISQ.DIST.RT": case "CHIDIST": return Workspace.Chance.ChiP(Num(a, 0, 0), Num(a, 1, 1));
                case "F.DIST.RT": case "FDIST": return Workspace.Chance.FP(Num(a, 0, 0), Num(a, 1, 1), Num(a, 2, 1));
                case "T.TEST": case "TTEST": { List<double> p = new List<double>(), q = new List<double>(); Add(p, a[0]); Add(q, a[1]); int tails = (int)Num(a, 2, 2), kind = (int)Num(a, 3, 3); double v; if (kind == 1) v = Workspace.Stats.Paired(p.ToArray(), q.ToArray()).P; else if (kind == 2) { double[] x = p.ToArray(), y = q.ToArray(); double sp = ((x.Length - 1) * Workspace.Stats.Variance(x) + (y.Length - 1) * Workspace.Stats.Variance(y)) / (x.Length + y.Length - 2); v = Workspace.Chance.TP((Workspace.Stats.Mean(x) - Workspace.Stats.Mean(y)) / Math.Sqrt(sp * (1.0 / x.Length + 1.0 / y.Length)), x.Length + y.Length - 2); } else { Workspace.Outcome o = Workspace.Stats.Compare(p.ToArray(), q.ToArray()); v = Workspace.Chance.TP(o.Statistic, o.Df); } return tails == 1 ? v / 2 : v; }
                case "FREQUENCY": { l = new List<double>(); Add(l, a[0]); List<double> b = new List<double>(); Add(b, a[1]); object[,] g = new object[b.Count + 1, 1]; double[] n = new double[b.Count + 1]; List<double> s = new List<double>(b); s.Sort(); foreach (double d in l) { int k = s.FindIndex(delegate(double e) { return d <= e; }); n[k < 0 ? b.Count : b.IndexOf(s[k])]++; } for (int i = 0; i < n.Length; i++) g[i, 0] = n[i]; return g; }

                case "LEN": return Lift(a, 1, delegate(object[] x) { return (double)Text(x[0]).Length; });
                case "LEFT": return Lift(a, 2, delegate(object[] x) { string s = Text(x[0]); int n = x[1] == null ? 1 : (int)D(x[1]); return n < 0 ? (object)XlError.Value : s.Substring(0, Math.Min(n, s.Length)); });
                case "RIGHT": return Lift(a, 2, delegate(object[] x) { string s = Text(x[0]); int n = x[1] == null ? 1 : (int)D(x[1]); return n < 0 ? (object)XlError.Value : s.Substring(Math.Max(0, s.Length - n)); });
                case "MID": return Lift(a, 3, delegate(object[] x) { string s = Text(x[0]); int i = (int)D(x[1]), n = (int)D(x[2]); return i < 1 || n < 0 ? (object)XlError.Value : i > s.Length ? "" : s.Substring(i - 1, Math.Min(n, s.Length - i + 1)); });
                case "UPPER": return Lift(a, 1, delegate(object[] x) { return Text(x[0]).ToUpperInvariant(); });
                case "LOWER": return Lift(a, 1, delegate(object[] x) { return Text(x[0]).ToLowerInvariant(); });
                case "PROPER": return Lift(a, 1, delegate(object[] x) { return Regex.Replace(Text(x[0]).ToLowerInvariant(), @"(?<!\p{L})\p{L}", delegate(Match m) { return m.Value.ToUpperInvariant(); }); });
                case "TRIM": return Lift(a, 1, delegate(object[] x) { return Regex.Replace(Text(x[0]), " +", " ").Trim(' '); });
                case "CLEAN": return Lift(a, 1, delegate(object[] x) { return Regex.Replace(Text(x[0]), "[\\x00-\\x1F]", ""); });
                case "CONCATENATE": case "CONCAT": { StringBuilder sb = new StringBuilder(); foreach (SheetNode n in a) Each(Eval(n), true, delegate(object v, bool part) { if (v is XlError) throw new Stop((XlError)v); sb.Append(Text(v)); }); return sb.ToString(); }
                case "TEXTJOIN": { string by = Str(a, 0, ""); bool skip = Yes(a, 1, true); List<string> s = new List<string>(); for (int i = 2; i < a.Length; i++) Each(Eval(a[i]), true, delegate(object v, bool part) { if (v is XlError) throw new Stop((XlError)v); string t = Text(v); if (t.Length > 0 || !skip) s.Add(t); }); return string.Join(by, s.ToArray()); }
                case "REPT": return Lift(a, 2, delegate(object[] x) { int n = (int)D(x[1]); string s = Text(x[0]); if (n < 0 || n * (long)s.Length > 32767) return XlError.Value; StringBuilder sb = new StringBuilder(); for (int i = 0; i < n; i++) sb.Append(s); return sb.ToString(); });
                case "FIND": case "SEARCH": return Lift(a, 3, delegate(object[] x) { string n = Text(x[0]), s = Text(x[1]); int i = x[2] == null ? 1 : (int)D(x[2]); if (i < 1 || i > s.Length + 1) return XlError.Value; if (f == "FIND") { int k = s.IndexOf(n, i - 1, StringComparison.Ordinal); return k < 0 ? (object)XlError.Value : k + 1.0; } StringBuilder p = new StringBuilder(); for (int q = 0; q < n.Length; q++) { if (n[q] == '~' && q + 1 < n.Length) p.Append(Regex.Escape(n[++q].ToString())); else p.Append(n[q] == '*' ? ".*?" : n[q] == '?' ? "." : Regex.Escape(n[q].ToString())); } Match m = new Regex(p.ToString(), RegexOptions.IgnoreCase | RegexOptions.Singleline).Match(s, i - 1); return m.Success ? m.Index + 1.0 : (object)XlError.Value; });
                case "SUBSTITUTE": return Lift(a, 4, delegate(object[] x) { string s = Text(x[0]), o = Text(x[1]), n = Text(x[2]); if (o.Length == 0) return s; if (x[3] == null) return s.Replace(o, n); int k = (int)D(x[3]), at = -1; if (k < 1) return XlError.Value; for (int i = 0; i < k; i++) { at = s.IndexOf(o, at + 1, StringComparison.Ordinal); if (at < 0) return s; } return s.Substring(0, at) + n + s.Substring(at + o.Length); });
                case "REPLACE": return Lift(a, 4, delegate(object[] x) { string s = Text(x[0]); int i = (int)D(x[1]), n = (int)D(x[2]); if (i < 1 || n < 0) return XlError.Value; i = Math.Min(i - 1, s.Length); return s.Substring(0, i) + Text(x[3]) + s.Substring(Math.Min(s.Length, i + n)); });
                case "EXACT": return Lift(a, 2, delegate(object[] x) { return Text(x[0]) == Text(x[1]); });
                case "CHAR": case "UNICHAR": return Lift(a, 1, delegate(object[] x) { int n = (int)D(x[0]); return n < 1 ? (object)XlError.Value : f == "CHAR" ? Encoding.GetEncoding(1252).GetString(new[] { (byte)n }) : char.ConvertFromUtf32(n); });
                case "CODE": case "UNICODE": return Lift(a, 1, delegate(object[] x) { string s = Text(x[0]); return s.Length == 0 ? (object)XlError.Value : f == "CODE" ? Encoding.GetEncoding(1252).GetBytes(s)[0] : (double)char.ConvertToUtf32(s, 0); });
                case "VALUE": return Lift(a, 1, delegate(object[] x) { return D(x[0]); });
                case "NUMBERVALUE": return Lift(a, 3, delegate(object[] x) { string s = Text(x[0]).Replace(" ", ""), dec = x[1] == null ? "." : Text(x[1]), grp = x[2] == null ? "," : Text(x[2]); if (grp.Length > 0) s = s.Replace(grp.Substring(0, 1), ""); if (dec.Length > 0) s = s.Replace(dec[0], '.'); int pc = 0; while (s.EndsWith("%", StringComparison.Ordinal)) { s = s.Substring(0, s.Length - 1); pc++; } double d; return !double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? s.Length == 0 ? 0.0 : (object)XlError.Value : d / Math.Pow(100, pc); });
                case "T": { object v = One(a, 0); return v is string || v is XlError ? v : ""; }
                case "N": { object v = One(a, 0); return v is double || v is XlError ? v : v is bool ? (bool)v ? 1.0 : 0.0 : 0.0; }
                case "TEXT": return Lift(a, 2, delegate(object[] x) { string c, code = Text(x[1]); object v = x[0] ?? 0.0; if (v is string) { double d; if (Read((string)v, out d)) v = d; } return CellFormat.Show(v, code, CultureInfo.InvariantCulture, out c).Replace("\u0002", ""); });
                case "FIXED": { double v = Num(a, 0, 0); int p = (int)Num(a, 1, 2); bool plain = Yes(a, 2, false); string c; return CellFormat.Show(Rounded(v, p, 0), (plain ? "0" : "#,##0") + (p > 0 ? "." + new string('0', p) : ""), CultureInfo.InvariantCulture, out c); }
                case "DOLLAR": { int p = (int)Num(a, 1, 2); string c, code = "$#,##0" + (p > 0 ? "." + new string('0', p) : ""); return CellFormat.Show(Rounded(Num(a, 0, 0), p, 0), code + ";(" + code + ")", CultureInfo.InvariantCulture, out c); }
                case "TEXTBEFORE": case "TEXTAFTER": return Lift(a, 6, delegate(object[] x) { string s = Text(x[0]), by = Text(x[1]); int n = x[2] == null ? 1 : (int)D(x[2]); StringComparison how = x[3] != null && D(x[3]) != 0 ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal; int at = -1; if (n > 0) { for (int i = 0; i < n; i++) { at = s.IndexOf(by, at + 1, how); if (at < 0) return x[5] ?? XlError.NA; } } else { at = s.Length; for (int i = 0; i > n; i--) { at = at <= 0 ? -1 : s.LastIndexOf(by, at - 1, how); if (at < 0) return x[5] ?? XlError.NA; } } return f == "TEXTBEFORE" ? s.Substring(0, at) : s.Substring(at + by.Length); });
                case "TEXTSPLIT": { string s = Str(a, 0, ""), c = Has(a, 1) ? Str(a, 1, "") : null, r = Has(a, 2) ? Str(a, 2, "") : null; bool skip = Yes(a, 3, false); List<string[]> rows = new List<string[]>(); foreach (string line in r == null ? new[] { s } : s.Split(new[] { r }, skip ? StringSplitOptions.RemoveEmptyEntries : StringSplitOptions.None)) rows.Add(c == null ? new[] { line } : line.Split(new[] { c }, skip ? StringSplitOptions.RemoveEmptyEntries : StringSplitOptions.None)); int m = 1; foreach (string[] q in rows) m = Math.Max(m, q.Length); object[,] g = new object[rows.Count, m]; for (int i = 0; i < rows.Count; i++) for (int j = 0; j < m; j++) g[i, j] = j < rows[i].Length ? rows[i][j] : (object)XlError.NA; return g; }

                case "ISBLANK": { SheetArea q = Arg(a, 0) as SheetArea; return Map(Arg(a, 0), delegate(object v) { return v == null; }); }
                case "ISNUMBER": return Map(Arg(a, 0), delegate(object v) { return v is double; });
                case "ISTEXT": return Map(Arg(a, 0), delegate(object v) { return v is string; });
                case "ISNONTEXT": return Map(Arg(a, 0), delegate(object v) { return !(v is string); });
                case "ISLOGICAL": return Map(Arg(a, 0), delegate(object v) { return v is bool; });
                case "ISERROR": return Map(Arg(a, 0), delegate(object v) { return v is XlError; });
                case "ISERR": return Map(Arg(a, 0), delegate(object v) { return v is XlError && v != XlError.NA; });
                case "ISNA": return Map(Arg(a, 0), delegate(object v) { return v == XlError.NA; });
                case "ISEVEN": return Lift(a, 1, delegate(object[] x) { return Math.Truncate(D(x[0])) % 2 == 0; });
                case "ISODD": return Lift(a, 1, delegate(object[] x) { return Math.Truncate(D(x[0])) % 2 != 0; });
                case "ISREF": return Arg(a, 0) is SheetArea;
                case "ISFORMULA": { SheetArea q = Arg(a, 0) as SheetArea; if (q == null) return XlError.NA; SheetCell c = q.Sheet.At(q.C1, q.R1); return c != null && c.Formula != null; }
                case "NA": return XlError.NA;
                case "ERROR.TYPE": { object v = One(a, 0); int k = Array.IndexOf(new object[] { XlError.Null, XlError.Div, XlError.Value, XlError.Ref, XlError.Name, XlError.Num, XlError.NA }, v); return k < 0 ? (object)XlError.NA : k + 1.0; }
                case "TYPE": { object v = Arg(a, 0); SheetArea q = v as SheetArea; if (q != null && q.High * q.Wide > 1 || v is object[,]) return 64.0; v = Single(v); return v is string ? 2.0 : v is bool ? 4.0 : v is XlError ? 16.0 : 1.0; }

                case "ROW": case "COLUMN": { if (a.Length == 0) return f == "ROW" ? hr : hc + 1.0; SheetArea q = Eval(a[0]) as SheetArea; if (q == null) return XlError.Value; if (q.High * (long)q.Wide == 1) return f == "ROW" ? q.R1 : q.C1 + 1.0; int n = f == "ROW" ? Math.Min(q.High, 100000) : q.Wide; object[,] g = f == "ROW" ? new object[n, 1] : new object[1, n]; for (int i = 0; i < n; i++) if (f == "ROW") g[i, 0] = (double)(q.R1 + i); else g[0, i] = (double)(q.C1 + i + 1); return g; }
                case "ROWS": case "COLUMNS": { object v = Eval(a[0]); SheetArea q = v as SheetArea; if (q != null) return (double)(f == "ROWS" ? q.High : q.Wide); return (double)Box(v).GetLength(f == "ROWS" ? 0 : 1); }
                case "INDEX": return Index(a);
                case "MATCH": { object want = Single(Eval(a[0])); object many = Flat(Eval(a[0])); int kind = (int)Num(a, 2, 1); List<object> x = Run(Eval(a[1])); if (many is object[,] && ((object[,])many).Length > 1) return Map(many, delegate(object v) { return Match(v, x, kind == 0 ? 0 : kind > 0 ? -1 : 1, kind == 0, false); }); return Match(want, x, kind == 0 ? 0 : kind > 0 ? -1 : 1, kind == 0, false); }
                case "XMATCH": { List<object> x = Run(Eval(a[1])); int kind = (int)Num(a, 2, 0); bool back = Num(a, 3, 1) < 0 && Num(a, 3, 1) > -2; return Map(Eval(a[0]), delegate(object v) { return Match(v, x, kind == 2 ? 0 : kind, kind == 2, back); }); }
                case "VLOOKUP": case "HLOOKUP":
                    {
                        object t = Eval(a[1]);
                        SheetArea q = t as SheetArea;
                        bool v0 = f == "VLOOKUP", near = Yes(a, 3, true);
                        if (q != null) q = Trim(q);
                        object[,] g = q == null ? Box(t) : null;
                        int n = v0 ? q == null ? g.GetLength(0) : q.High : q == null ? g.GetLength(1) : q.Wide, m = v0 ? q == null ? g.GetLength(1) : q.Wide : q == null ? g.GetLength(0) : q.High;
                        int k = (int)Num(a, 2, 1);
                        if (k < 1) return XlError.Value;
                        if (k > m) return XlError.Ref;
                        List<object> x = new List<object>();
                        for (int i = 0; i < n; i++) x.Add(q != null ? Read(q.Sheet, v0 ? q.C1 : q.C1 + i, v0 ? q.R1 + i : q.R1) : v0 ? g[i, 0] : g[0, i]);
                        return Map(Eval(a[0]), delegate(object want) { object p = Match(want, x, near ? -1 : 0, !near, false); if (!(p is double)) return p; int i = (int)(double)p - 1; object r = q != null ? Read(q.Sheet, v0 ? q.C1 + k - 1 : q.C1 + i, v0 ? q.R1 + i : q.R1 + k - 1) : v0 ? g[i, k - 1] : g[k - 1, i]; return r ?? 0.0; });
                    }
                case "XLOOKUP":
                    {
                        List<object> x = Run(Eval(a[1]));
                        object ret = Eval(a[2]);
                        object[,] g = Box(ret);
                        int kind = (int)Num(a, 4, 0);
                        bool back = Num(a, 5, 1) == -1, across = g.GetLength(1) == x.Count && g.GetLength(0) != x.Count;
                        return Map(Eval(a[0]), delegate(object want)
                        {
                            object p = Match(want, x, kind == 2 ? 0 : kind, kind == 2, back);
                            if (!(p is double)) return p == XlError.NA && Has(a, 3) ? Single(Eval(a[3])) : p;
                            int i = (int)(double)p - 1;
                            int wide = across ? g.GetLength(0) : g.GetLength(1);
                            if (wide == 1 || Flat(Eval(a[0])) is object[,]) return (across ? g[0, i] : i < g.GetLength(0) ? g[i, 0] : XlError.Value) ?? 0.0;
                            object[,] r = across ? new object[wide, 1] : new object[1, wide];
                            for (int j = 0; j < wide; j++) if (across) r[j, 0] = g[j, i]; else r[0, j] = g[i, j];
                            return r;
                        });
                    }
                case "LOOKUP": { List<object> x = Run(Eval(a[1])); object t = Eval(a[1]); List<object> y; if (Has(a, 2)) y = Run(Eval(a[2])); else { object[,] g = Box(t); y = new List<object>(); x = new List<object>(); bool tall = g.GetLength(0) >= g.GetLength(1); for (int i = 0; i < (tall ? g.GetLength(0) : g.GetLength(1)); i++) { x.Add(tall ? g[i, 0] : g[0, i]); y.Add(tall ? g[i, g.GetLength(1) - 1] : g[g.GetLength(0) - 1, i]); } } return Map(Eval(a[0]), delegate(object v) { object p = Match(v, x, -1, false, false); return p is double ? (int)(double)p <= y.Count ? y[(int)(double)p - 1] ?? 0.0 : XlError.Ref : p; }); }
                case "OFFSET": { SheetArea q = Eval(a[0]) as SheetArea; if (q == null) return XlError.Value; int r = q.R1 + (int)Num(a, 1, 0), c = q.C1 + (int)Num(a, 2, 0), hh = (int)Num(a, 3, q.High), ww = (int)Num(a, 4, q.Wide); if (hh == 0 || ww == 0) return XlError.Ref; if (hh < 0) { r += hh + 1; hh = -hh; } if (ww < 0) { c += ww + 1; ww = -ww; } return r < 1 || c < 0 ? (object)XlError.Ref : new SheetArea { Sheet = q.Sheet, R1 = r, C1 = c, R2 = r + hh - 1, C2 = c + ww - 1 }; }
                case "INDIRECT": { string s = Str(a, 0, ""); if (!Yes(a, 1, true)) throw new FormulaException("INDIRECT with R1C1 addresses isn't worked out here"); try { SheetNode n = SheetParser.Parse(s, hc, hr); if (n.Kind != SheetNode.Ref && n.Kind != SheetNode.Name && n.Kind != SheetNode.Table && n.Kind != SheetNode.Op) return XlError.Ref; return Eval(n) is SheetArea ? Eval(n) : XlError.Ref; } catch (FormulaException) { return XlError.Ref; } }
                case "ADDRESS": { int r = (int)Num(a, 0, 1), c = (int)Num(a, 1, 1), k = (int)Num(a, 2, 1); if (r < 1 || c < 1) return XlError.Value; string s = (k == 1 || k == 3 ? "$" : "") + OfficeChart.Col(c - 1) + (k == 1 || k == 2 ? "$" : "") + r; string sh = Has(a, 4) ? Str(a, 4, "") : ""; return sh.Length > 0 ? (Regex.IsMatch(sh, @"^[A-Za-z_][A-Za-z0-9_.]*$") ? sh : "'" + sh.Replace("'", "''") + "'") + "!" + s : s; }
                case "HYPERLINK": return Has(a, 1) ? One(a, 1) : One(a, 0);
                case "TRANSPOSE": { object[,] g = Box(Eval(a[0])); object[,] r = new object[g.GetLength(1), g.GetLength(0)]; for (int i = 0; i < g.GetLength(0); i++) for (int j = 0; j < g.GetLength(1); j++) r[j, i] = g[i, j]; return r; }
                case "MMULT": { object[,] p = Box(Eval(a[0])), q = Box(Eval(a[1])); if (p.GetLength(1) != q.GetLength(0)) return XlError.Value; object[,] r = new object[p.GetLength(0), q.GetLength(1)]; for (int i = 0; i < r.GetLength(0); i++) for (int j = 0; j < r.GetLength(1); j++) { double s = 0; for (int k = 0; k < p.GetLength(1); k++) s += D(p[i, k]) * D(q[k, j]); r[i, j] = s; } return r; }
                case "SHEET": { SheetArea q = a.Length > 0 ? Eval(a[0]) as SheetArea : null; return (q == null ? here : q.Sheet).Index + 1.0; }
                case "SHEETS": return (double)Sheets.Count;
                case "CELL": case "INFO": throw new FormulaException(f + " isn't worked out here");
            }
            return More(f, a);
        }

        void Pairs(SheetNode p, SheetNode q, out double[] y, out double[] x)
        {
            List<object> a = Line(Box(Eval(p))), b = Line(Box(Eval(q)));
            if (a.Count != b.Count) throw new Stop(XlError.NA);
            List<double> l = new List<double>(), m = new List<double>();
            for (int i = 0; i < a.Count; i++) { if (a[i] is XlError) throw new Stop((XlError)a[i]); if (b[i] is XlError) throw new Stop((XlError)b[i]); if (a[i] is double && b[i] is double) { l.Add((double)a[i]); m.Add((double)b[i]); } }
            y = l.ToArray();
            x = m.ToArray();
        }

        List<object> Run(object v)
        {
            SheetArea a = v as SheetArea;
            if (a != null) { a = Trim(a); List<object> l = new List<object>(); for (int r = a.R1; r <= a.R2; r++) for (int c = a.C1; c <= a.C2; c++) l.Add(Read(a.Sheet, c, r)); return l; }
            return Line(Box(v));
        }

        object Match(object want, List<object> x, int near, bool wild, bool back)
        {
            if (want is XlError) return want;
            if (want == null) want = 0.0;
            if (near == 0)
            {
                string s = want as string;
                bool pattern = wild && s != null && s.IndexOfAny(new[] { '*', '?', '~' }) >= 0;
                for (int k = 0; k < x.Count; k++)
                {
                    int i = back ? x.Count - 1 - k : k;
                    object v = x[i];
                    if (v == null || v is XlError) continue;
                    if (pattern ? v is string && Like(s, (string)v) : Rank(v) == Rank(want) && Order(v, want) == 0) return i + 1.0;
                }
                return XlError.NA;
            }
            int best = -1;
            bool sorted = !wild;
            for (int i = 0; i < x.Count; i++)
            {
                object v = x[i];
                if (v == null || v is XlError || Rank(v) != Rank(want)) continue;
                int k = Order(v, want);
                if (near < 0 ? k <= 0 : k >= 0) { if (best < 0 || (near < 0 ? Order(v, x[best]) >= 0 : Order(v, x[best]) <= 0)) best = i; }
                else if (sorted && near < 0 && best >= 0 && k > 0) break;
            }
            return best < 0 ? (object)XlError.NA : best + 1.0;
        }

        object Index(SheetNode[] a)
        {
            object v = Eval(a[0]);
            SheetArea q = v as SheetArea;
            object[,] g = q == null ? Box(v) : null;
            int high = q != null ? q.High : g.GetLength(0), wide = q != null ? q.Wide : g.GetLength(1);
            object rows = Has(a, 1) ? Flat(Eval(a[1])) : null;
            if (rows is object[,] && ((object[,])rows).Length > 1 && !Has(a, 2))
                return Map(rows, delegate(object n) { int k = (int)D(n); return k < 1 || k > (high == 1 ? wide : high) ? XlError.Ref : (q != null ? Read(q.Sheet, high == 1 ? q.C1 + k - 1 : q.C1, high == 1 ? q.R1 : q.R1 + k - 1) : high == 1 ? g[0, k - 1] : g[k - 1, 0]) ?? 0.0; });
            int r = (int)Num(a, 1, 0), c = (int)Num(a, 2, 0);
            if (!Has(a, 2) && high == 1 && wide > 1) { c = r; r = 1; }
            else if (!Has(a, 2) && wide == 1) c = 1;
            if (r < 0 || c < 0) return XlError.Value;
            if (r > high || c > wide) return XlError.Ref;
            if (q != null) return new SheetArea { Sheet = q.Sheet, R1 = r == 0 ? q.R1 : q.R1 + r - 1, R2 = r == 0 ? q.R2 : q.R1 + r - 1, C1 = c == 0 ? q.C1 : q.C1 + c - 1, C2 = c == 0 ? q.C2 : q.C1 + c - 1 };
            if (r > 0 && c > 0) return g[r - 1, c - 1];
            object[,] o = new object[r == 0 ? high : 1, c == 0 ? wide : 1];
            for (int i = 0; i < o.GetLength(0); i++) for (int j = 0; j < o.GetLength(1); j++) o[i, j] = g[r == 0 ? i : r - 1, c == 0 ? j : c - 1];
            return o;
        }

        object Call(object f, params object[] v)
        {
            Lambda m = f as Lambda;
            if (m == null || m.Names.Length != v.Length) return XlError.Value;
            Dictionary<string, object> d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < v.Length; i++) d[m.Names[i]] = v[i];
            lets.Add(d);
            try { return Eval(m.Body); } finally { lets.Remove(d); }
        }

        object Applied(string f, SheetNode[] a)
        {
            object fn = Eval(a[a.Length - 1]);
            if (f == "MAP") { object[,] g = Box(Eval(a[0])); object[,] r = new object[g.GetLength(0), g.GetLength(1)]; object[,] g2 = a.Length > 2 ? Box(Eval(a[1])) : null; for (int i = 0; i < r.GetLength(0); i++) for (int j = 0; j < r.GetLength(1); j++) r[i, j] = Single(g2 == null ? Call(fn, g[i, j]) : Call(fn, g[i, j], g2[i, j])); return r; }
            if (f == "BYROW" || f == "BYCOL")
            {
                object[,] g = Box(Eval(a[0]));
                bool row = f == "BYROW";
                int n = g.GetLength(row ? 0 : 1), m = g.GetLength(row ? 1 : 0);
                object[,] r = row ? new object[n, 1] : new object[1, n];
                for (int i = 0; i < n; i++) { object[,] p = row ? new object[1, m] : new object[m, 1]; for (int j = 0; j < m; j++) if (row) p[0, j] = g[i, j]; else p[j, 0] = g[j, i]; object v = Single(Call(fn, (object)p)); if (row) r[i, 0] = v; else r[0, i] = v; }
                return r;
            }
            object acc = One(a, 0);
            object[,] x = Box(Eval(a[1])), o = new object[x.GetLength(0), x.GetLength(1)];
            for (int i = 0; i < x.GetLength(0); i++) for (int j = 0; j < x.GetLength(1); j++) o[i, j] = acc = Single(Call(fn, acc, x[i, j]));
            return f == "SCAN" ? o : acc;
        }
    }
}
