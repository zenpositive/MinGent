using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class XlError
    {
        public readonly string Code;
        XlError(string code) { Code = code; }
        public override string ToString() { return Code; }
        public static readonly XlError Div = new XlError("#DIV/0!"), Value = new XlError("#VALUE!"), Ref = new XlError("#REF!"), Name = new XlError("#NAME?"), Num = new XlError("#NUM!"), NA = new XlError("#N/A"), Null = new XlError("#NULL!"), Spill = new XlError("#SPILL!"), Calc = new XlError("#CALC!");
        public static XlError Of(string s)
        {
            foreach (XlError e in new[] { Div, Value, Ref, Name, Num, NA, Null, Spill, Calc }) if (string.Equals(e.Code, s, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }
    }

    sealed class SheetCell
    {
        public object Value;
        public string Formula, Problem, Blocked;
        public SheetNode Node;
        public int State, Style, SpanCols = 1, SpanRows = 1;
        public bool Array, Dynamic, Spilled;
        public object Cached, Was;
        public SheetCell Of;
        public int[] Old;
    }

    sealed class SheetGrid
    {
        public string Name = "";
        public int Index, Rows, Cols;
        public bool Hidden;
        public readonly Dictionary<long, SheetCell> Cells = new Dictionary<long, SheetCell>(MinGent.Workspace.LongKeys.Mixed);

        public static long Key(int col, int row) { return (long)row << 20 | (uint)col; }

        public SheetCell At(int col, int row) { SheetCell c; return Cells.TryGetValue(Key(col, row), out c) ? c : null; }

        public SheetCell Put(int col, int row)
        {
            SheetCell c;
            if (!Cells.TryGetValue(Key(col, row), out c)) Cells[Key(col, row)] = c = new SheetCell();
            Rows = Math.Max(Rows, row);
            Cols = Math.Max(Cols, col + 1);
            return c;
        }
    }

    sealed class SheetArea
    {
        public SheetGrid Sheet;
        public int C1, R1, C2, R2;
        public int Wide { get { return C2 - C1 + 1; } }
        public int High { get { return R2 - R1 + 1; } }
    }

    sealed class SheetNode
    {
        public const int Const = 0, Ref = 1, Name = 2, Call = 3, Op = 4, Unary = 5, Percent = 6, Array = 7, Missing = 8, Table = 9, Spill = 10, Union = 11;
        public int Kind;
        public object Value;
        public string Text, Sheet;
        public SheetNode[] Args;
        public int C1, R1, C2, R2;
        public bool AC1, AR1, AC2, AR2, WholeCol, WholeRow, Area;
    }

    sealed class FormulaException : Exception { public FormulaException(string m) : base(m) { } }

    sealed class SheetParser
    {
        readonly string s;
        readonly int hc, hr;
        int i;

        SheetParser(string text, int col, int row) { s = text; hc = col; hr = row; }

        public static SheetNode Parse(string formula, int col, int row)
        {
            string f = formula.Trim();
            if (f.StartsWith("=", StringComparison.Ordinal)) f = f.Substring(1);
            f = Regex.Replace(f, @"_xlfn\.|_xlws\.|_xlpm\.", "", RegexOptions.IgnoreCase);
            SheetParser p = new SheetParser(f, col, row);
            SheetNode n = p.Compare();
            p.Space();
            if (p.i < f.Length) throw new FormulaException("unexpected \"" + f.Substring(p.i, Math.Min(12, f.Length - p.i)) + "\"");
            return n;
        }

        void Space() { while (i < s.Length && (s[i] == ' ' || s[i] == '\n' || s[i] == '\r' || s[i] == '\t')) i++; }
        char Peek() { Space(); return i < s.Length ? s[i] : '\0'; }
        bool Take(char c) { if (Peek() != c) return false; i++; return true; }
        void Need(char c) { if (!Take(c)) throw new FormulaException("a \"" + c + "\" is missing"); }

        static SheetNode Two(string op, SheetNode a, SheetNode b) { return new SheetNode { Kind = SheetNode.Op, Text = op, Args = new[] { a, b } }; }

        SheetNode Compare()
        {
            SheetNode a = Join();
            while (true)
            {
                char c = Peek();
                if (c != '=' && c != '<' && c != '>') return a;
                string op = c.ToString();
                i++;
                if (i < s.Length && (s[i] == '=' || s[i] == '>' && c == '<')) op += s[i++];
                a = Two(op, a, Join());
            }
        }

        SheetNode Join() { SheetNode a = Sum(); while (Take('&')) a = Two("&", a, Sum()); return a; }

        SheetNode Sum()
        {
            SheetNode a = Times();
            while (true) { char c = Peek(); if (c != '+' && c != '-') return a; i++; a = Two(c.ToString(), a, Times()); }
        }

        SheetNode Times()
        {
            SheetNode a = Power();
            while (true) { char c = Peek(); if (c != '*' && c != '/') return a; i++; a = Two(c.ToString(), a, Power()); }
        }

        SheetNode Power() { SheetNode a = Sign(); while (Take('^')) a = Two("^", a, Sign()); return a; }

        SheetNode Sign()
        {
            char c = Peek();
            if (c == '-' || c == '+') { i++; SheetNode x = Sign(); return c == '+' ? x : new SheetNode { Kind = SheetNode.Unary, Args = new[] { x } }; }
            if (c == '@') { i++; return Sign(); }
            SheetNode a = Colon();
            while (Take('%')) a = new SheetNode { Kind = SheetNode.Percent, Args = new[] { a } };
            return a;
        }

        SheetNode Colon()
        {
            SheetNode a = Atom();
            while (Peek() == ':' ) { i++; a = Two(":", a, Atom()); }
            if (i < s.Length && s[i] == '#') { i++; a = new SheetNode { Kind = SheetNode.Spill, Args = new[] { a } }; }
            return a;
        }

        static readonly Regex Num = new Regex(@"\G(\d+(\.\d*)?|\.\d+)([eE][-+]?\d+)?", RegexOptions.CultureInvariant);
        static readonly Regex Cell = new Regex(@"\G(\$?)([A-Za-z]{1,3})(\$?)(\d{1,7})(?::(\$?)([A-Za-z]{1,3})(\$?)(\d{1,7}))?(?![A-Za-z0-9_.(])", RegexOptions.CultureInvariant);
        static readonly Regex Cols = new Regex(@"\G(\$?)([A-Za-z]{1,3}):(\$?)([A-Za-z]{1,3})(?![A-Za-z0-9_.(])", RegexOptions.CultureInvariant);
        static readonly Regex Lines = new Regex(@"\G(\$?)(\d{1,7}):(\$?)(\d{1,7})(?![A-Za-z0-9_.(])", RegexOptions.CultureInvariant);
        static readonly Regex Plain = new Regex(@"\G([A-Za-z_\u0080-\uFFFF\\][A-Za-z0-9_.\u0080-\uFFFF\\]*(?::[A-Za-z_\u0080-\uFFFF][A-Za-z0-9_.\u0080-\uFFFF]*)?)!", RegexOptions.CultureInvariant);
        static readonly Regex Word = new Regex(@"\G[A-Za-z_\u0080-\uFFFF\\][A-Za-z0-9_.\u0080-\uFFFF\\?]*", RegexOptions.CultureInvariant);
        static readonly Regex Wrong = new Regex(@"\G#(DIV/0!|VALUE!|REF!|NAME\?|NUM!|N/A|NULL!|SPILL!|CALC!)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        SheetNode Atom()
        {
            char c = Peek();
            if (c == '\0') throw new FormulaException("it ends too early");
            if (c == '(')
            {
                i++;
                SheetNode a = Compare();
                if (Peek() == ',') { List<SheetNode> l = new List<SheetNode> { a }; while (Take(',')) l.Add(Compare()); a = new SheetNode { Kind = SheetNode.Union, Args = l.ToArray() }; }
                Need(')');
                return a;
            }
            if (c == '"')
            {
                StringBuilder sb = new StringBuilder();
                for (i++; ; i++)
                {
                    if (i >= s.Length) throw new FormulaException("a text is not closed");
                    if (s[i] == '"') { if (i + 1 < s.Length && s[i + 1] == '"') { sb.Append('"'); i++; continue; } i++; break; }
                    sb.Append(s[i]);
                }
                return new SheetNode { Value = sb.ToString() };
            }
            if (c == '{') return Braces();
            Match m;
            if (c == '#' && (m = Wrong.Match(s, i)).Success) { i += m.Length; return new SheetNode { Value = XlError.Of(m.Value) }; }
            string sheet = null;
            if (c == '\'')
            {
                StringBuilder sb = new StringBuilder();
                for (i++; ; i++)
                {
                    if (i >= s.Length) throw new FormulaException("a sheet name is not closed");
                    if (s[i] == '\'') { if (i + 1 < s.Length && s[i + 1] == '\'') { sb.Append('\''); i++; continue; } i++; break; }
                    sb.Append(s[i]);
                }
                if (i >= s.Length || s[i] != '!') throw new FormulaException("a \"!\" is missing after the sheet name");
                i++;
                sheet = sb.ToString();
            }
            else if ((m = Plain.Match(s, i)).Success) { sheet = m.Groups[1].Value; i += m.Length; }
            if (sheet != null && sheet.IndexOf('[') >= 0) throw new FormulaException("it points to another file");
            if ((m = Lines.Match(s, i)).Success)
            {
                i += m.Length;
                SheetNode n = new SheetNode { Kind = SheetNode.Ref, Sheet = sheet, Area = true, WholeRow = true, AR1 = m.Groups[1].Length > 0, AR2 = m.Groups[3].Length > 0, C1 = 0, C2 = 16383, AC1 = true, AC2 = true };
                n.R1 = Row(m.Groups[2].Value, n.AR1);
                n.R2 = Row(m.Groups[4].Value, n.AR2);
                return n;
            }
            if (sheet == null && (m = Num.Match(s, i)).Success) { i += m.Length; return new SheetNode { Value = double.Parse(m.Value, CultureInfo.InvariantCulture) }; }
            if ((m = Cell.Match(s, i)).Success)
            {
                i += m.Length;
                SheetNode n = new SheetNode { Kind = SheetNode.Ref, Sheet = sheet, AC1 = m.Groups[1].Length > 0, AR1 = m.Groups[3].Length > 0, Area = m.Groups[6].Success };
                n.C1 = Col(m.Groups[2].Value, n.AC1);
                n.R1 = Row(m.Groups[4].Value, n.AR1);
                n.AC2 = n.Area ? m.Groups[5].Length > 0 : n.AC1;
                n.AR2 = n.Area ? m.Groups[7].Length > 0 : n.AR1;
                n.C2 = n.Area ? Col(m.Groups[6].Value, n.AC2) : n.C1;
                n.R2 = n.Area ? Row(m.Groups[8].Value, n.AR2) : n.R1;
                return n;
            }
            if ((m = Cols.Match(s, i)).Success)
            {
                i += m.Length;
                SheetNode n = new SheetNode { Kind = SheetNode.Ref, Sheet = sheet, Area = true, WholeCol = true, AC1 = m.Groups[1].Length > 0, AC2 = m.Groups[3].Length > 0, R1 = 1, R2 = 1048576, AR1 = true, AR2 = true };
                n.C1 = Col(m.Groups[2].Value, n.AC1);
                n.C2 = Col(m.Groups[4].Value, n.AC2);
                return n;
            }
            if ((m = Word.Match(s, i)).Success)
            {
                string w = m.Value;
                i += m.Length;
                if (i < s.Length && s[i] == '(')
                {
                    i++;
                    List<SheetNode> l = new List<SheetNode>();
                    if (Peek() == ')') { i++; return new SheetNode { Kind = SheetNode.Call, Text = w.ToUpperInvariant(), Args = l.ToArray() }; }
                    while (true)
                    {
                        char q = Peek();
                        if (q == ',' || q == ')') l.Add(new SheetNode { Kind = SheetNode.Missing }); else l.Add(Compare());
                        if (Take(',')) continue;
                        Need(')');
                        break;
                    }
                    return new SheetNode { Kind = SheetNode.Call, Text = w.ToUpperInvariant(), Args = l.ToArray() };
                }
                if (i < s.Length && s[i] == '[')
                {
                    int deep = 0, from = i;
                    for (; i < s.Length; i++) { if (s[i] == '\'' && i + 1 < s.Length) { i++; continue; } if (s[i] == '[') deep++; else if (s[i] == ']' && --deep == 0) { i++; break; } }
                    return new SheetNode { Kind = SheetNode.Table, Text = w, Value = s.Substring(from + 1, Math.Max(0, i - from - 2)) };
                }
                if (sheet == null && w.Equals("TRUE", StringComparison.OrdinalIgnoreCase)) return new SheetNode { Value = true };
                if (sheet == null && w.Equals("FALSE", StringComparison.OrdinalIgnoreCase)) return new SheetNode { Value = false };
                return new SheetNode { Kind = SheetNode.Name, Text = w, Sheet = sheet };
            }
            if (sheet != null && (m = Wrong.Match(s, i)).Success) { i += m.Length; return new SheetNode { Value = XlError.Ref }; }
            if (c == '[') throw new FormulaException("it points to another file");
            throw new FormulaException("unexpected \"" + s.Substring(i, Math.Min(10, s.Length - i)) + "\"");
        }

        int Col(string letters, bool fix) { return BookEdit.ColIndex(letters) - (fix ? 0 : hc); }
        int Row(string digits, bool fix) { return int.Parse(digits, CultureInfo.InvariantCulture) - (fix ? 0 : hr); }

        SheetNode Braces()
        {
            i++;
            List<List<object>> rows = new List<List<object>> { new List<object>() };
            while (true)
            {
                SheetNode n = Sign();
                object v = n.Kind == SheetNode.Const ? n.Value : n.Kind == SheetNode.Unary && n.Args[0].Value is double ? (object)(-(double)n.Args[0].Value) : XlError.Value;
                rows[rows.Count - 1].Add(v);
                if (Take(',') || Take('\\')) continue;
                if (Take(';')) { rows.Add(new List<object>()); continue; }
                Need('}');
                break;
            }
            int w = 0;
            foreach (List<object> r in rows) w = Math.Max(w, r.Count);
            object[,] a = new object[rows.Count, w];
            for (int r = 0; r < rows.Count; r++) for (int c = 0; c < w; c++) a[r, c] = c < rows[r].Count ? rows[r][c] : XlError.NA;
            return new SheetNode { Kind = SheetNode.Array, Value = a };
        }
    }

    sealed class SheetTable { public string Name; public SheetGrid Sheet; public int C1, R1, C2, R2, Head = 1, Foot; public List<string> Columns = new List<string>(); }

    sealed partial class SheetCalc
    {
        public readonly List<SheetGrid> Sheets = new List<SheetGrid>();
        public readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<SheetTable> Tables = new List<SheetTable>();
        public readonly HashSet<string> Unknown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public DateTime Now = DateTime.Now;
        public bool Date1904;
        readonly Dictionary<string, SheetNode> named = new Dictionary<string, SheetNode>(StringComparer.OrdinalIgnoreCase);
        readonly List<Dictionary<string, object>> lets = new List<Dictionary<string, object>>();
        readonly Random dice = new Random(7);
        SheetGrid here;
        int hc, hr, depth;

        public SheetGrid Sheet(string name)
        {
            foreach (SheetGrid s in Sheets) if (string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)) return s;
            return null;
        }

        public void All()
        {
            System.Threading.Thread t = new System.Threading.Thread(Rounds, 256 * 1024 * 1024);
            t.IsBackground = true;
            t.Start();
            t.Join();
        }

        public object Try(SheetGrid s, int col, int row, SheetNode n)
        {
            SheetGrid was = here;
            int wc = hc, wr = hr;
            here = s; hc = col; hr = row;
            try
            {
                object v = Eval(n);
                SheetArea a = v as SheetArea;
                if (a != null) v = Cross(a);
                object[,] g = v as object[,];
                return Fixed(g != null ? g.Length > 0 ? g[0, 0] : null : v);
            }
            catch (FormulaException) { return null; }
            catch (InvalidCastException) { return null; }
            finally { here = was; hc = wc; hr = wr; }
        }

        object Settle(SheetGrid s, int col, int row, SheetCell c)
        {
            if (c.Formula == null || c.State == 2) return c.Value;
            if (c.State == 1) { c.Problem = "it refers to itself"; return c.Value = 0.0; }
            c.State = 1;
            SheetGrid was = here;
            int wc = hc, wr = hr;
            here = s; hc = col; hr = row;
            try
            {
                if (c.Node == null) c.Node = SheetParser.Parse(c.Formula, col, row);
                object v = Eval(c.Node);
                object[,] grid = v as object[,];
                SheetArea area = v as SheetArea;
                if (area != null) { if (c.Array || area.Wide * (long)area.High == 1) grid = area.Wide * (long)area.High == 1 ? null : Grid(area); v = area.Wide * (long)area.High == 1 ? Read(area.Sheet, area.C1, area.R1) : c.Array ? null : Cross(area); }
                if (c.Dynamic)
                {
                    XlError full = Spread(s, col, row, c, grid);
                    if (full != null) { v = full; grid = null; }
                }
                if (grid != null)
                {
                    int h = grid.GetLength(0), w = grid.GetLength(1);
                    if (c.Array && !c.Dynamic)
                    {
                        int sr = c.SpanRows, sc = c.SpanCols;
                        for (int r = 0; r < sr; r++) for (int k = 0; k < sc; k++)
                            {
                                if (r == 0 && k == 0) continue;
                                SheetCell o = s.Put(col + k, row + r);
                                if (o.Formula != null) continue;
                                o.Spilled = true;
                                o.Value = Fixed(r < h || h == 1 ? k < w || w == 1 ? grid[h == 1 ? 0 : r, w == 1 ? 0 : k] : XlError.NA : XlError.NA);
                            }
                    }
                    v = h > 0 && w > 0 ? grid[0, 0] : XlError.Calc;
                    c.Cached = grid;
                }
                c.Value = Fixed(v ?? 0.0);
            }
            catch (FormulaException e) { c.Problem = e.Message; c.Value = null; }
            catch (InvalidCastException) { c.Value = XlError.Value; }
            finally { here = was; hc = wc; hr = wr; c.State = 2; }
            return c.Value;
        }

        static XlError Spread(SheetGrid s, int col, int row, SheetCell c, object[,] grid)
        {
            if (c.Old == null) c.Old = new[] { c.SpanRows, c.SpanCols };
            for (int r = 0; r < c.SpanRows; r++) for (int k = 0; k < c.SpanCols; k++)
                {
                    SheetCell o = r == 0 && k == 0 ? null : s.At(col + k, row + r);
                    if (o == null || o.Formula != null || o.Of != c && o.Of != null) continue;
                    if (o.Of == null) o.Was = o.Value;
                    o.Spilled = true;
                    o.Of = c;
                    o.Value = null;
                }
            c.SpanRows = c.SpanCols = 1;
            c.Blocked = null;
            if (grid == null) return null;
            int h = grid.GetLength(0), w = grid.GetLength(1);
            if (h * (long)w > 1000000) return XlError.Num;
            for (int r = 0; r < h; r++) for (int k = 0; k < w; k++)
                {
                    SheetCell o = r == 0 && k == 0 ? null : s.At(col + k, row + r);
                    if (o != null && o.Of != c && (o.Formula != null || o.Value != null)) { c.Blocked = "It needs " + BookEdit.Name(col, row) + ":" + BookEdit.Name(col + w - 1, row + h - 1) + " and " + BookEdit.Name(col + k, row + r) + " isn't empty"; return XlError.Spill; }
                }
            for (int r = 0; r < h; r++) for (int k = 0; k < w; k++)
                {
                    if (r == 0 && k == 0) continue;
                    SheetCell o = s.Put(col + k, row + r);
                    o.Spilled = true;
                    o.Of = c;
                    o.Value = Fixed(grid[r, k] ?? 0.0);
                }
            c.SpanRows = h;
            c.SpanCols = w;
            return null;
        }

        void Every() { foreach (SheetGrid s in Sheets) foreach (KeyValuePair<long, SheetCell> kv in new List<KeyValuePair<long, SheetCell>>(s.Cells)) Settle(s, (int)(kv.Key & 0xFFFFF), (int)(kv.Key >> 20), kv.Value); }

        long Spills()
        {
            long sum = 0;
            foreach (SheetGrid s in Sheets) foreach (KeyValuePair<long, SheetCell> kv in s.Cells) if (kv.Value.Dynamic && kv.Value.SpanRows * (long)kv.Value.SpanCols > 1) sum = unchecked(sum * 31 + kv.Key * 7 + kv.Value.SpanRows * 1009L + kv.Value.SpanCols);
            return sum;
        }

        void Rounds()
        {
            Every();
            long was = Spills();
            for (int i = 0; i < 3 && was != 0; i++)
            {
                foreach (SheetGrid s in Sheets) foreach (SheetCell c in s.Cells.Values) if (c.Formula != null) { c.State = 0; c.Cached = null; c.Problem = null; }
                Every();
                long now = Spills();
                if (now == was) break;
                was = now;
            }
        }

        public SheetArea Area(SheetGrid s, int col, int row, SheetNode n)
        {
            SheetGrid was = here;
            int wc = hc, wr = hr;
            here = s; hc = col; hr = row;
            try { return Eval(n) as SheetArea; }
            catch (FormulaException) { return null; }
            catch (InvalidCastException) { return null; }
            finally { here = was; hc = wc; hr = wr; }
        }

        static object Fixed(object v)
        {
            if (v is double) { double d = (double)v; if (double.IsNaN(d) || double.IsInfinity(d)) return XlError.Num; }
            return v is DateTime ? XlError.Value : v;
        }

        object Read(SheetGrid s, int col, int row)
        {
            SheetCell c = s.At(col, row);
            if (c == null) return null;
            if (c.Formula != null && c.State != 2)
            {
                if (++depth > 60000) { depth--; throw new FormulaException("the chain of formulas is too long"); }
                try { Settle(s, col, row, c); } finally { depth--; }
            }
            if (c.Formula != null && c.Value == null && c.Problem != null) throw new FormulaException("it depends on a formula that can't be worked out here");
            return c.Value;
        }

        object Cross(SheetArea a)
        {
            if (a.Wide == 1 && hr >= a.R1 && hr <= a.R2) return Read(a.Sheet, a.C1, hr);
            if (a.High == 1 && hc >= a.C1 && hc <= a.C2) return Read(a.Sheet, hc, a.R1);
            return Read(a.Sheet, a.C1, a.R1);
        }

        SheetArea Trim(SheetArea a)
        {
            if (a.High < 5000 && a.Wide < 200) return a;
            return new SheetArea { Sheet = a.Sheet, C1 = a.C1, R1 = a.R1, C2 = Math.Max(a.C1, Math.Min(a.C2, a.Sheet.Cols - 1)), R2 = Math.Max(a.R1, Math.Min(a.R2, a.Sheet.Rows)) };
        }

        object[,] Grid(SheetArea a)
        {
            a = Trim(a);
            object[,] g = new object[a.High, a.Wide];
            for (int r = 0; r < a.High; r++) for (int c = 0; c < a.Wide; c++) g[r, c] = Read(a.Sheet, a.C1 + c, a.R1 + r);
            return g;
        }

        SheetArea Place(SheetNode n)
        {
            SheetGrid s = n.Sheet == null ? here : Sheet(n.Sheet);
            if (s == null) return null;
            int c1 = n.C1 + (n.AC1 ? 0 : hc), c2 = n.C2 + (n.AC2 ? 0 : hc), r1 = n.R1 + (n.AR1 ? 0 : hr), r2 = n.R2 + (n.AR2 ? 0 : hr);
            if (c1 < 0 || c2 < 0 || r1 < 1 || r2 < 1) return null;
            return new SheetArea { Sheet = s, C1 = Math.Min(c1, c2), C2 = Math.Max(c1, c2), R1 = Math.Min(r1, r2), R2 = Math.Max(r1, r2) };
        }

        object Eval(SheetNode n)
        {
            switch (n.Kind)
            {
                case SheetNode.Const: case SheetNode.Array: return n.Value;
                case SheetNode.Missing: return null;
                case SheetNode.Ref: return (object)Place(n) ?? XlError.Ref;
                case SheetNode.Name:
                    {
                        for (int i = lets.Count - 1; i >= 0; i--) { object v; if (lets[i].TryGetValue(n.Text, out v)) return v; }
                        string f;
                        SheetNode q;
                        string key = (n.Sheet ?? here.Name) + "!" + n.Text;
                        if (!Names.TryGetValue(key, out f)) { key = n.Text; if (!Names.TryGetValue(key, out f)) { SheetTable t = Tables.Find(delegate(SheetTable x) { return string.Equals(x.Name, n.Text, StringComparison.OrdinalIgnoreCase); }); return t == null ? (object)XlError.Name : new SheetArea { Sheet = t.Sheet, C1 = t.C1, C2 = t.C2, R1 = t.R1 + t.Head, R2 = t.R2 - t.Foot }; } }
                        if (!named.TryGetValue(key, out q)) named[key] = q = SheetParser.Parse(f, 0, 1);
                        if (depth > 60000) return XlError.Ref;
                        depth++;
                        try { return Eval(q); } finally { depth--; }
                    }
                case SheetNode.Table: return Structured(n);
                case SheetNode.Spill:
                    {
                        SheetArea a = Eval(n.Args[0]) as SheetArea;
                        if (a == null) return XlError.Ref;
                        Read(a.Sheet, a.C1, a.R1);
                        SheetCell c = a.Sheet.At(a.C1, a.R1);
                        return c != null && c.Cached is object[,] ? c.Cached : a;
                    }
                case SheetNode.Union:
                    {
                        List<object> l = new List<object>();
                        foreach (SheetNode a in n.Args) l.Add(Eval(a));
                        return l;
                    }
                case SheetNode.Unary: return Map(Eval(n.Args[0]), delegate(object v) { double d; XlError e = ToNumber(v, out d); return e ?? (object)(-d); });
                case SheetNode.Percent: return Map(Eval(n.Args[0]), delegate(object v) { double d; XlError e = ToNumber(v, out d); return e ?? (object)(d / 100); });
                case SheetNode.Op:
                    if (n.Text == ":")
                    {
                        SheetArea a = Eval(n.Args[0]) as SheetArea, b = Eval(n.Args[1]) as SheetArea;
                        if (a == null || b == null || a.Sheet != b.Sheet) return XlError.Ref;
                        return new SheetArea { Sheet = a.Sheet, C1 = Math.Min(a.C1, b.C1), R1 = Math.Min(a.R1, b.R1), C2 = Math.Max(a.C2, b.C2), R2 = Math.Max(a.R2, b.R2) };
                    }
                    return Pair(Eval(n.Args[0]), Eval(n.Args[1]), n.Text);
                case SheetNode.Call: return Invoke(n.Text, n.Args);
            }
            throw new FormulaException("it can't be read");
        }

        object Structured(SheetNode n)
        {
            SheetTable t = Tables.Find(delegate(SheetTable x) { return string.Equals(x.Name, n.Text, StringComparison.OrdinalIgnoreCase); });
            if (t == null) return XlError.Ref;
            string q = (string)n.Value;
            int c1 = t.C1, c2 = t.C2, r1 = t.R1 + t.Head, r2 = t.R2 - t.Foot;
            bool row = false;
            List<string> parts = new List<string>();
            if (q.IndexOf('[') >= 0) foreach (Match m in Regex.Matches(q, @"\[((?:[^\[\]']|'.)*)\]")) parts.Add(m.Groups[1].Value); else if (q.Length > 0) parts.Add(q);
            if (q.StartsWith("@", StringComparison.Ordinal)) { row = true; if (parts.Count == 1 && parts[0].StartsWith("@", StringComparison.Ordinal)) parts[0] = parts[0].Substring(1); if (parts.Count == 1 && parts[0].Length == 0) parts.Clear(); }
            List<int> cols = new List<int>();
            foreach (string p in parts)
            {
                string w = Regex.Replace(p, "'(.)", "$1").Trim();
                if (w.Equals("#All", StringComparison.OrdinalIgnoreCase)) { r1 = t.R1; r2 = t.R2; }
                else if (w.Equals("#Data", StringComparison.OrdinalIgnoreCase)) { }
                else if (w.Equals("#Headers", StringComparison.OrdinalIgnoreCase)) { r1 = t.R1; r2 = t.R1; }
                else if (w.Equals("#Totals", StringComparison.OrdinalIgnoreCase)) { if (t.Foot == 0) return XlError.Ref; r1 = r2 = t.R2; }
                else if (w.Equals("#This Row", StringComparison.OrdinalIgnoreCase)) row = true;
                else { int k = t.Columns.FindIndex(delegate(string x) { return string.Equals(x, w, StringComparison.OrdinalIgnoreCase); }); if (k < 0) return XlError.Ref; cols.Add(t.C1 + k); }
            }
            if (cols.Count > 0) { cols.Sort(); c1 = cols[0]; c2 = cols[cols.Count - 1]; }
            if (row) { if (hr < r1 || hr > r2) return XlError.Value; r1 = r2 = hr; }
            return new SheetArea { Sheet = t.Sheet, C1 = c1, C2 = c2, R1 = r1, R2 = r2 };
        }

        object Single(object v)
        {
            SheetArea a = v as SheetArea;
            if (a != null) return a.Wide == 1 && a.High == 1 ? Read(a.Sheet, a.C1, a.R1) : Cross(a);
            object[,] g = v as object[,];
            if (g != null) return g.Length > 0 ? g[0, 0] : XlError.Calc;
            return v is List<object> ? XlError.Value : v;
        }

        object Flat(object v) { SheetArea a = v as SheetArea; if (a == null) return v; return a.Wide == 1 && a.High == 1 ? Read(a.Sheet, a.C1, a.R1) : Grid(a); }

        object Map(object v, Func<object, object> f)
        {
            v = Flat(v);
            object[,] g = v as object[,];
            if (g == null) return f(v);
            object[,] r = new object[g.GetLength(0), g.GetLength(1)];
            for (int i = 0; i < r.GetLength(0); i++) for (int j = 0; j < r.GetLength(1); j++) r[i, j] = f(g[i, j]);
            return r;
        }

        object Pair(object a, object b, string op)
        {
            a = Flat(a);
            b = Flat(b);
            object[,] x = a as object[,], y = b as object[,];
            if (x == null && y == null) return Work(a, b, op);
            return Zip(a, b, delegate(object p, object q) { return Work(p, q, op); });
        }

        static object Zip(object a, object b, Func<object, object, object> f)
        {
            object[,] x = a as object[,], y = b as object[,];
            int h1 = x == null ? 1 : x.GetLength(0), w1 = x == null ? 1 : x.GetLength(1), h2 = y == null ? 1 : y.GetLength(0), w2 = y == null ? 1 : y.GetLength(1), h = Math.Max(h1, h2), w = Math.Max(w1, w2);
            if (h == 1 && w == 1) return f(x == null ? a : x[0, 0], y == null ? b : y[0, 0]);
            object[,] r = new object[h, w];
            for (int i = 0; i < h; i++)
                for (int j = 0; j < w; j++)
                {
                    bool ok1 = (h1 == 1 || i < h1) && (w1 == 1 || j < w1), ok2 = (h2 == 1 || i < h2) && (w2 == 1 || j < w2);
                    r[i, j] = !ok1 || !ok2 ? XlError.NA : f(x == null ? a : x[h1 == 1 ? 0 : i, w1 == 1 ? 0 : j], y == null ? b : y[h2 == 1 ? 0 : i, w2 == 1 ? 0 : j]);
                }
            return r;
        }

        object Work(object a, object b, string op)
        {
            if (a is XlError) return a;
            if (b is XlError) return b;
            if (op == "&") return Text(a) + Text(b);
            if (op == "=" || op == "<>" || op == "<" || op == ">" || op == "<=" || op == ">=")
            {
                int k = Order(a, b);
                return op == "=" ? k == 0 : op == "<>" ? k != 0 : op == "<" ? k < 0 : op == ">" ? k > 0 : op == "<=" ? k <= 0 : k >= 0;
            }
            double x, y;
            XlError e = ToNumber(a, out x) ?? ToNumber(b, out y);
            if (e != null) return e;
            ToNumber(b, out y);
            switch (op)
            {
                case "+": { double r = x + y; return Math.Abs(r) < Math.Abs(x) * 1e-15 ? 0.0 : r; }
                case "-": { double r = x - y; return Math.Abs(r) < Math.Abs(x) * 1e-15 ? 0.0 : r; }
                case "*": return x * y;
                case "/": return y == 0 ? (object)XlError.Div : x / y;
                default: { if (x == 0 && y == 0) return XlError.Num; if (x == 0 && y < 0) return XlError.Div; double r = Math.Pow(x, y); return double.IsNaN(r) || double.IsInfinity(r) ? (object)XlError.Num : r; }
            }
        }

        static int Rank(object v) { return v is double ? 0 : v is string ? 1 : v is bool ? 2 : 0; }

        internal static int Order(object a, object b)
        {
            if (a == null && b == null) return 0;
            if (a == null) a = b is string ? "" : b is bool ? (object)false : 0.0;
            if (b == null) b = a is string ? "" : a is bool ? (object)false : 0.0;
            int p = Rank(a), q = Rank(b);
            if (p != q) return p < q ? -1 : 1;
            if (a is double) { double x = (double)a, y = (double)b; return Math.Abs(x - y) <= Math.Abs(x) * 1e-15 ? 0 : x < y ? -1 : 1; }
            if (a is bool) return ((bool)a).CompareTo((bool)b);
            return Math.Sign(string.Compare((string)a, (string)b, StringComparison.OrdinalIgnoreCase));
        }

        internal string Text(object v)
        {
            if (v == null) return "";
            if (v is double) return CellFormat.General((double)v, CultureInfo.InvariantCulture);
            if (v is bool) return (bool)v ? "TRUE" : "FALSE";
            return v.ToString();
        }

        internal XlError ToNumber(object v, out double d)
        {
            d = 0;
            if (v is double) { d = (double)v; return null; }
            if (v == null) return null;
            if (v is bool) { d = (bool)v ? 1 : 0; return null; }
            XlError e = v as XlError;
            if (e != null) return e;
            string s = v as string;
            if (s != null && Read(s, out d)) return null;
            return XlError.Value;
        }

        static bool Read(string s, out double d)
        {
            s = s.Trim();
            d = 0;
            if (s.Length == 0) return false;
            bool percent = s.EndsWith("%", StringComparison.Ordinal);
            string t = percent ? s.Substring(0, s.Length - 1).Trim() : s;
            t = Regex.Replace(t, @"^([-+]?)[$\u20ac\u00a3]\s?", "$1");
            if (Regex.IsMatch(t, @"^[-+]?\d{1,3}(,\d{3})+(\.\d*)?$")) t = t.Replace(",", "");
            if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && !double.IsNaN(d) && !double.IsInfinity(d)) { if (percent) d /= 100; return true; }
            return When(s, out d);
        }

        static readonly string[] Dates = { "yyyy-M-d", "yyyy/M/d", "M/d/yyyy", "M/d/yy", "d.M.yyyy", "d-MMM-yyyy", "d MMM yyyy", "d-MMM-yy", "MMM d, yyyy", "MMMM d, yyyy", "d MMMM yyyy", "MMM yyyy", "MMMM yyyy", "MMM-yy" };
        static readonly string[] Times = { "H:mm", "H:mm:ss", "H:mm:ss.fff", "h:mm tt", "h:mm:ss tt", "htt", "h tt" };

        internal static bool When(string s, out double d)
        {
            d = 0;
            DateTime t;
            if (DateTime.TryParseExact(s, Dates, CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) { d = Serial(t); return true; }
            if (DateTime.TryParseExact(s, Times, CultureInfo.InvariantCulture, DateTimeStyles.NoCurrentDateDefault, out t)) { d = t.TimeOfDay.TotalDays; return true; }
            int cut = s.IndexOf(' ');
            if (cut < 0) cut = s.IndexOf('T');
            DateTime day;
            if (cut > 5 && DateTime.TryParseExact(s.Substring(0, cut), Dates, CultureInfo.InvariantCulture, DateTimeStyles.None, out day) && DateTime.TryParseExact(s.Substring(cut + 1).Trim(), Times, CultureInfo.InvariantCulture, DateTimeStyles.NoCurrentDateDefault, out t)) { d = Serial(day) + t.TimeOfDay.TotalDays; return true; }
            return false;
        }

        internal static double Serial(DateTime t)
        {
            double d = (t - new DateTime(1899, 12, 30)).TotalDays;
            return d < 61 ? d - 1 : d;
        }
    }
}
