using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    static class ScadAngles
    {
        const string Rad = @"(?:\*\s*\(?\s*(?:PI|3\.14\d*)\s*/\s*180(?:\.0*)?\b|/\s*180(?:\.0*)?\s*\*\s*(?:PI\b|3\.14\d*)|(?:\bPI|\b3\.14\d*)\s*/\s*180(?:\.0*)?\s*\*)";

        static string Bare(string code)
        {
            char[] c = (code ?? "").ToCharArray();
            for (int i = 0; i < c.Length; i++)
            {
                char q = c[i], n = i + 1 < c.Length ? c[i + 1] : '\0';
                if (q == '"') { for (i++; i < c.Length && c[i] != '"'; i++) { if (c[i] == '\\' && i + 1 < c.Length) c[i++] = ' '; if (c[i] != '\n') c[i] = ' '; } }
                else if (q == '/' && n == '/') for (; i < c.Length && c[i] != '\n'; i++) c[i] = ' ';
                else if (q == '/' && n == '*') { for (; i < c.Length && !(c[i] == '*' && i + 1 < c.Length && c[i + 1] == '/'); i++) if (c[i] != '\n') c[i] = ' '; if (i + 1 < c.Length) { c[i] = ' '; c[++i] = ' '; } }
            }
            return new string(c);
        }

        static int Close(string s, int open)
        {
            int deep = 0;
            for (int i = open; i < s.Length; i++) if (s[i] == '(') deep++; else if (s[i] == ')' && --deep == 0) return i;
            return -1;
        }

        public static List<string> Of(string code)
        {
            List<string> said = new List<string>();
            string s = Bare(code);
            Func<int, int> line = delegate(int at) { int n = 1; for (int i = 0; i < at; i++) if (s[i] == '\n') n++; return n; };
            HashSet<string> turned = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(s, @"(?<![\w$])(\w+)\s*(?:\([^()]*\)\s*)?=\s*([^;,=]*?)" + Rad, RegexOptions.CultureInvariant)) turned.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(s, @"(?<![\w$])(sin|cos|tan)\s*\(", RegexOptions.CultureInvariant))
            {
                int open = m.Index + m.Length - 1, close = Close(s, open);
                if (close < 0) continue;
                string inner = s.Substring(open + 1, close - open - 1);
                Match name = Regex.Match(inner, @"^\s*[-+]?\s*(\w+)\s*(?:$|[-+)(])");
                bool known = name.Success && turned.Contains(name.Groups[1].Value);
                if (!known && !Regex.IsMatch(inner, Rad)) continue;
                said.Add("line " + line(m.Index) + ": sin, cos and tan take degrees in this language, but " + (known ? name.Groups[1].Value : inner.Trim()) + " is in radians (times PI / 180), so every angle comes out 57 times too small and the shape shrinks to a sliver: give them the degrees themselves");
                break;
            }
            foreach (Match m in Regex.Matches(s, @"(?<![\w$])(asin|acos|atan2?)\s*\(", RegexOptions.CultureInvariant))
            {
                int close = Close(s, m.Index + m.Length - 1);
                if (close < 0 || !Regex.IsMatch(s.Substring(close + 1, Math.Min(40, s.Length - close - 1)), @"^\s*\*\s*\(?\s*180(?:\.0*)?\s*/\s*(?:PI\b|3\.14)")) continue;
                said.Add("line " + line(m.Index) + ": " + m.Groups[1].Value + " already gives degrees in this language, so times 180 / PI makes it 57 times too large");
                break;
            }
            return said;
        }
    }

    public sealed class ScadResult
    {
        public Solid Solid;
        public Shape2D Shape;
        public List<string> Echo = new List<string>();
        public List<string> Warnings = new List<string>();
        public List<string> Parts = new List<string>();
        public readonly List<string> Ghosts = new List<string>();
        public readonly HashSet<string> Soft = new HashSet<string>();
        public readonly Dictionary<string, Dictionary<string, object>> Prints = new Dictionary<string, Dictionary<string, object>>();
        public readonly Dictionary<string, string> Of = new Dictionary<string, string>(), Bought = new Dictionary<string, string>(), Filaments = new Dictionary<string, string>();
        public List<int> Dyes;
        public Dictionary<int, int> Matched;
        public HashSet<int> Asked;
        public readonly Dictionary<string, int> Beds = new Dictionary<string, int>();
    }

    public sealed class ScadException : Exception
    {
        public readonly int Line;
        public ScadException(string message, int line) : base(message) { Line = line; }
    }

    public static class Scad
    {
        public static volatile string Doing;

        public static ScadResult Run(string code, string folder = null)
        {
            return Run(code, folder, null);
        }

        public static ScadResult Run(string code, string folder, Func<string, string> resolve, bool inked = false, string plastic = null, bool exact = false)
        {
            ScadInterp it = new ScadInterp(folder ?? Environment.CurrentDirectory, resolve);
            return Geo.Deep(delegate()
            {
                List<int> before = Solid.Dyes;
                Solid.Dyes = inked ? new List<int> { -1 } : null;
                Solid.Shades = inked && !exact ? Plastic.Of(plastic) : null;
                Solid.Asked = new HashSet<int>();
                Solid.Matched = inked ? new Dictionary<int, int>() : null;
                try
                {
                    ScadResult r = it.Run(code);
                    r.Dyes = Solid.Dyes;
                    r.Matched = Solid.Matched;
                    r.Asked = Solid.Asked;
                    return r;
                }
                finally { Solid.Dyes = before; Solid.Shades = null; Solid.Matched = null; Solid.Asked = null; }
            });
        }

        public static Solid Model(string code, string folder = null)
        {
            ScadResult r = Run(code, folder);
            if (r.Solid != null && !r.Solid.IsEmpty) return r.Solid;
            if (r.Shape != null && !r.Shape.IsEmpty) throw new InvalidOperationException("the code made a 2D shape only; wrap it in linear_extrude(height) to make a solid");
            throw new InvalidOperationException("the code made no shape");
        }
    }

    enum Tk { Num, Str, Id, Op, End }

    sealed class Token
    {
        public Tk Kind;
        public string Text;
        public double Num;
        public int Line;
        public override string ToString() { return Kind == Tk.End ? "end of code" : Kind == Tk.Str ? "\"" + Text + "\"" : Text; }
    }

    static class ScadLexer
    {
        static readonly string[] Ops = { "&&", "||", "==", "!=", "<=", ">=", "+", "-", "*", "/", "%", "^", "!", "<", ">", "=", "?", ":", ";", ",", ".", "(", ")", "[", "]", "{", "}", "#" };

        public static List<Token> Lex(string s)
        {
            List<Token> r = new List<Token>();
            int i = 0, line = 1;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\n') { line++; i++; continue; }
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
                {
                    int startLine = line;
                    i += 2;
                    while (i + 1 < s.Length && !(s[i] == '*' && s[i + 1] == '/')) { if (s[i] == '\n') line++; i++; }
                    if (i + 1 >= s.Length) throw new ScadException("a /* comment is never closed", startLine);
                    i += 2;
                    continue;
                }
                if (char.IsDigit(c) || (c == '.' && i + 1 < s.Length && char.IsDigit(s[i + 1])))
                {
                    int st = i;
                    while (i < s.Length && char.IsDigit(s[i])) i++;
                    if (i < s.Length && s[i] == '.' && !(i + 1 < s.Length && s[i + 1] == '.')) { i++; while (i < s.Length && char.IsDigit(s[i])) i++; }
                    if (i < s.Length && (s[i] == 'e' || s[i] == 'E') && i + 1 < s.Length && (char.IsDigit(s[i + 1]) || ((s[i + 1] == '-' || s[i + 1] == '+') && i + 2 < s.Length && char.IsDigit(s[i + 2]))))
                    {
                        i += 2;
                        while (i < s.Length && char.IsDigit(s[i])) i++;
                    }
                    string t = s.Substring(st, i - st);
                    r.Add(new Token { Kind = Tk.Num, Text = t, Num = double.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture), Line = line });
                    continue;
                }
                if (char.IsLetter(c) || c == '_' || c == '$')
                {
                    int st = i;
                    i++;
                    while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_')) i++;
                    r.Add(new Token { Kind = Tk.Id, Text = s.Substring(st, i - st), Line = line });
                    continue;
                }
                if (c == '"')
                {
                    StringBuilder sb = new StringBuilder();
                    int startLine = line;
                    i++;
                    while (i < s.Length && s[i] != '"')
                    {
                        if (s[i] == '\\' && i + 1 < s.Length)
                        {
                            char e = s[i + 1];
                            i += 2;
                            if (e == 'n') sb.Append('\n');
                            else if (e == 't') sb.Append('\t');
                            else if (e == 'r') sb.Append('\r');
                            else if (e == 'x' && i + 1 < s.Length) { sb.Append((char)Convert.ToInt32(s.Substring(i, 2), 16)); i += 2; }
                            else if (e == 'u' && i + 3 < s.Length) { sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; }
                            else if (e == 'U' && i + 5 < s.Length) { sb.Append(char.ConvertFromUtf32(Convert.ToInt32(s.Substring(i, 6), 16))); i += 6; }
                            else sb.Append(e);
                            continue;
                        }
                        if (s[i] == '\n') line++;
                        sb.Append(s[i]);
                        i++;
                    }
                    if (i >= s.Length) throw new ScadException("a string is never closed with \"", startLine);
                    i++;
                    r.Add(new Token { Kind = Tk.Str, Text = sb.ToString(), Line = startLine });
                    continue;
                }
                if (c == '<' && r.Count > 0 && r[r.Count - 1].Kind == Tk.Id && (r[r.Count - 1].Text == "include" || r[r.Count - 1].Text == "use"))
                {
                    int end = s.IndexOf('>', i);
                    if (end < 0) throw new ScadException("include <...> is never closed", line);
                    r.Add(new Token { Kind = Tk.Str, Text = s.Substring(i + 1, end - i - 1), Line = line });
                    i = end + 1;
                    continue;
                }
                bool found = false;
                foreach (string op in Ops)
                {
                    if (string.CompareOrdinal(s, i, op, 0, op.Length) == 0)
                    {
                        r.Add(new Token { Kind = Tk.Op, Text = op, Line = line });
                        i += op.Length;
                        found = true;
                        break;
                    }
                }
                if (!found) throw new ScadException("unexpected character '" + c + "'", line);
            }
            r.Add(new Token { Kind = Tk.End, Text = "", Line = line });
            return r;
        }
    }

    abstract class SExpr { public int Line; }
    sealed class ENum : SExpr { public double V; }
    sealed class EStr : SExpr { public string V; }
    sealed class EConst : SExpr { public object V; }
    sealed class EVar : SExpr { public string Name; }
    sealed class EVec : SExpr { public List<SExpr> Items = new List<SExpr>(); }
    sealed class ERange : SExpr { public SExpr Start, Step, End; }
    sealed class EUn : SExpr { public string Op; public SExpr A; }
    sealed class EBin : SExpr { public string Op; public SExpr A, B; }
    sealed class ETern : SExpr { public SExpr C, A, B; }
    sealed class ECall : SExpr { public SExpr Fn; public List<SArg> Args; }
    sealed class EIndex : SExpr { public SExpr A, I; }
    sealed class EMember : SExpr { public SExpr A; public string Name; }
    sealed class ELet : SExpr { public List<SArg> Assigns; public SExpr Body; }
    sealed class EFunc : SExpr { public List<SParam> Params; public SExpr Body; }
    sealed class EAssert : SExpr { public List<SArg> Args; public SExpr Body; public bool Echo; }
    sealed class LFor : SExpr { public List<SArg> Iters; public SExpr Body; }
    sealed class LForC : SExpr { public List<SArg> Init; public SExpr Cond; public List<SArg> Update; public SExpr Body; }
    sealed class LIf : SExpr { public SExpr C, A, B; }
    sealed class LLet : SExpr { public List<SArg> Assigns; public SExpr Body; }
    sealed class LEach : SExpr { public SExpr A; }

    sealed class SArg { public string Name; public SExpr Value; public int Line; }
    sealed class SParam { public string Name; public SExpr Default; }

    abstract class SStmt { public int Line; }
    sealed class SAssign : SStmt { public string Name; public SExpr Value; }
    sealed class SModuleDef : SStmt { public string Name; public List<SParam> Params; public List<SStmt> Body; }
    sealed class SFuncDef : SStmt { public string Name; public List<SParam> Params; public SExpr Body; }
    sealed class SCall : SStmt { public string Name; public List<SArg> Args; public List<SStmt> Children; public char Modifier; }
    sealed class SIf : SStmt { public SExpr Cond; public List<SStmt> Then, Else; public char Modifier; }
    sealed class SFor : SStmt { public List<SArg> Iters; public List<SStmt> Body; public bool Intersect; public char Modifier; }
    sealed class SLet : SStmt { public List<SArg> Assigns; public List<SStmt> Body; }
    sealed class SInclude : SStmt { public string File; public bool Use; }

    sealed class ScadParser
    {
        readonly List<Token> t;
        int p;

        public ScadParser(List<Token> tokens) { t = tokens; }

        Token Peek { get { return t[p]; } }
        Token Next() { return t[p++]; }
        bool IsOp(string op) { return t[p].Kind == Tk.Op && t[p].Text == op; }
        bool IsId(string id) { return t[p].Kind == Tk.Id && t[p].Text == id; }

        Token Expect(string op)
        {
            if (op == "]" && IsId("for")) throw new ScadException("OpenSCAD puts the loop first: [for (t = [0:5:90]) [x, y]], not [[x, y] for (t = ...)]; inside a longer list write each [for (...) ...] or join lists with concat()", Peek.Line);
            if (!IsOp(op)) throw new ScadException("expected '" + op + "' but found " + Peek, Peek.Line);
            return Next();
        }

        string ExpectId()
        {
            if (Peek.Kind != Tk.Id) throw new ScadException("expected a name but found " + Peek, Peek.Line);
            return Next().Text;
        }

        public List<SStmt> Program()
        {
            List<SStmt> r = new List<SStmt>();
            while (Peek.Kind != Tk.End) { SStmt s = Statement(); if (s != null) r.Add(s); }
            return r;
        }

        List<SStmt> Body()
        {
            if (IsOp("{"))
            {
                Next();
                List<SStmt> r = new List<SStmt>();
                while (!IsOp("}"))
                {
                    if (Peek.Kind == Tk.End) throw new ScadException("a { block is never closed with }", Peek.Line);
                    SStmt s = Statement();
                    if (s != null) r.Add(s);
                }
                Next();
                return r;
            }
            SStmt one = Statement();
            List<SStmt> l = new List<SStmt>();
            if (one != null) l.Add(one);
            return l;
        }

        SStmt Statement()
        {
            int line = Peek.Line;
            if (IsOp(";")) { Next(); return null; }
            if (IsOp("{")) { List<SStmt> b = Body(); return new SCall { Name = "union", Args = new List<SArg>(), Children = b, Line = line }; }
            char mod = '\0';
            if (IsOp("#") || IsOp("!") || IsOp("%") || IsOp("*"))
            {
                mod = Next().Text[0];
                SStmt inner = Statement();
                if (inner == null) return null;
                SCall sc = inner as SCall;
                if (sc != null) { sc.Modifier = mod; return sc; }
                SIf si = inner as SIf;
                if (si != null) { si.Modifier = mod; return si; }
                SFor sf = inner as SFor;
                if (sf != null) { sf.Modifier = mod; return sf; }
                return inner;
            }
            if (Peek.Kind != Tk.Id) throw new ScadException("unexpected " + Peek, line);
            string name = Peek.Text;
            if (name == "module")
            {
                Next();
                string mname = ExpectId();
                Expect("(");
                List<SParam> ps = Params();
                return new SModuleDef { Name = mname, Params = ps, Body = Body(), Line = line };
            }
            if (name == "function")
            {
                Next();
                string fname = ExpectId();
                Expect("(");
                List<SParam> ps = Params();
                Expect("=");
                SExpr body = Expr();
                Expect(";");
                return new SFuncDef { Name = fname, Params = ps, Body = body, Line = line };
            }
            if (name == "include" || name == "use")
            {
                Next();
                if (Peek.Kind != Tk.Str) throw new ScadException(name + " needs <file>", line);
                string file = Next().Text;
                if (IsOp(";")) Next();
                return new SInclude { File = file, Use = name == "use", Line = line };
            }
            if (name == "if")
            {
                Next();
                Expect("(");
                SExpr c = Expr();
                Expect(")");
                List<SStmt> th = Body();
                List<SStmt> el = null;
                if (IsId("else")) { Next(); el = Body(); }
                return new SIf { Cond = c, Then = th, Else = el, Line = line };
            }
            if (name == "for" || name == "intersection_for")
            {
                Next();
                Expect("(");
                List<SArg> it = Args();
                return new SFor { Iters = it, Body = Body(), Intersect = name == "intersection_for", Line = line };
            }
            if (name == "let" && p + 1 < t.Count && t[p + 1].Kind == Tk.Op && t[p + 1].Text == "(")
            {
                Next();
                Expect("(");
                List<SArg> a = Args();
                return new SLet { Assigns = a, Body = Body(), Line = line };
            }
            if (p + 1 < t.Count && t[p + 1].Kind == Tk.Op && t[p + 1].Text == "=")
            {
                Next();
                Next();
                int q = p;
                while (q + 1 < t.Count && t[q].Kind == Tk.Op && t[q].Text == "(") q++;
                bool shape = t[q].Kind == Tk.Id && Array.IndexOf(ScadInterp.BuiltinModules, t[q].Text) >= 0;
                SExpr v = null;
                try { v = Expr(); }
                catch (ScadException) { if (!shape) throw; }
                if (shape && (v == null || !IsOp(";")))
                    throw new ScadException("a shape can't be stored in a variable. Write module " + name + "() { ... } and use it with " + name + "();", line);
                Expect(";");
                return new SAssign { Name = name, Value = v, Line = line };
            }
            Next();
            if (!IsOp("(")) throw new ScadException("expected '(' after " + name + " (to call a module write " + name + "(...);, to set a variable write " + name + " = ...;)", line);
            Next();
            List<SArg> args = Args();
            List<SStmt> children;
            if (IsOp(";")) { Next(); children = new List<SStmt>(); }
            else children = Body();
            return new SCall { Name = name, Args = args, Children = children, Line = line };
        }

        List<SParam> Params()
        {
            List<SParam> r = new List<SParam>();
            while (!IsOp(")"))
            {
                SParam pa = new SParam { Name = ExpectId() };
                if (IsOp("=")) { Next(); pa.Default = Expr(); }
                r.Add(pa);
                if (IsOp(",")) Next(); else if (!IsOp(")")) throw new ScadException("expected ',' or ')' in the parameter list but found " + Peek, Peek.Line);
            }
            Next();
            return r;
        }

        List<SArg> Args()
        {
            List<SArg> r = new List<SArg>();
            while (!IsOp(")"))
            {
                if (Peek.Kind == Tk.End) throw new ScadException("a ( is never closed with )", Peek.Line);
                SArg a = new SArg { Line = Peek.Line };
                if (Peek.Kind == Tk.Id && t[p + 1].Kind == Tk.Op && t[p + 1].Text == "=")
                {
                    a.Name = Next().Text;
                    Next();
                }
                a.Value = Expr();
                r.Add(a);
                if (IsOp(",")) Next(); else if (!IsOp(")")) throw new ScadException("expected ',' or ')' but found " + Peek, Peek.Line);
            }
            Next();
            return r;
        }

        public SExpr Expr()
        {
            int line = Peek.Line;
            if (IsId("let") && t[p + 1].Kind == Tk.Op && t[p + 1].Text == "(")
            {
                Next(); Next();
                List<SArg> a = Args();
                return new ELet { Assigns = a, Body = Expr(), Line = line };
            }
            if (IsId("function") && t[p + 1].Kind == Tk.Op && t[p + 1].Text == "(")
            {
                Next(); Next();
                List<SParam> ps = Params();
                return new EFunc { Params = ps, Body = Expr(), Line = line };
            }
            if ((IsId("assert") || IsId("echo")) && t[p + 1].Kind == Tk.Op && t[p + 1].Text == "(")
            {
                bool echo = Peek.Text == "echo";
                Next(); Next();
                List<SArg> a = Args();
                SExpr body = (IsOp(")") || IsOp(";") || IsOp(",") || IsOp("]") || IsOp(":")) ? null : Expr();
                return new EAssert { Args = a, Body = body, Echo = echo, Line = line };
            }
            SExpr c = Or();
            if (IsOp("?"))
            {
                Next();
                SExpr a = Expr();
                Expect(":");
                SExpr b = Expr();
                return new ETern { C = c, A = a, B = b, Line = line };
            }
            return c;
        }

        SExpr Or()
        {
            SExpr a = And();
            while (IsOp("||")) { int l = Next().Line; a = new EBin { Op = "||", A = a, B = And(), Line = l }; }
            return a;
        }

        SExpr And()
        {
            SExpr a = Eq();
            while (IsOp("&&")) { int l = Next().Line; a = new EBin { Op = "&&", A = a, B = Eq(), Line = l }; }
            return a;
        }

        SExpr Eq()
        {
            SExpr a = Rel();
            while (IsOp("==") || IsOp("!=")) { Token o = Next(); a = new EBin { Op = o.Text, A = a, B = Rel(), Line = o.Line }; }
            return a;
        }

        SExpr Rel()
        {
            SExpr a = Add();
            while (IsOp("<") || IsOp("<=") || IsOp(">") || IsOp(">=")) { Token o = Next(); a = new EBin { Op = o.Text, A = a, B = Add(), Line = o.Line }; }
            return a;
        }

        SExpr Add()
        {
            SExpr a = Mul();
            while (IsOp("+") || IsOp("-")) { Token o = Next(); a = new EBin { Op = o.Text, A = a, B = Mul(), Line = o.Line }; }
            return a;
        }

        SExpr Mul()
        {
            SExpr a = Unary();
            while (IsOp("*") || IsOp("/") || IsOp("%")) { Token o = Next(); a = new EBin { Op = o.Text, A = a, B = Unary(), Line = o.Line }; }
            return a;
        }

        SExpr Unary()
        {
            if (IsOp("-") || IsOp("!") || IsOp("+"))
            {
                Token o = Next();
                SExpr e = Unary();
                return o.Text == "+" ? e : new EUn { Op = o.Text, A = e, Line = o.Line };
            }
            return Pow();
        }

        SExpr Pow()
        {
            SExpr a = Postfix();
            if (IsOp("^")) { Token o = Next(); return new EBin { Op = "^", A = a, B = Unary(), Line = o.Line }; }
            return a;
        }

        SExpr Postfix()
        {
            SExpr a = Primary();
            while (true)
            {
                if (IsOp("(")) { int l = Next().Line; a = new ECall { Fn = a, Args = Args(), Line = l }; }
                else if (IsOp("[")) { int l = Next().Line; SExpr i = Expr(); Expect("]"); a = new EIndex { A = a, I = i, Line = l }; }
                else if (IsOp(".")) { int l = Next().Line; a = new EMember { A = a, Name = ExpectId(), Line = l }; }
                else return a;
            }
        }

        SExpr Primary()
        {
            Token k = Peek;
            int line = k.Line;
            if (k.Kind == Tk.Num) { Next(); return new ENum { V = k.Num, Line = line }; }
            if (k.Kind == Tk.Str) { Next(); return new EStr { V = k.Text, Line = line }; }
            if (k.Kind == Tk.Id)
            {
                Next();
                if (k.Text == "true") return new EConst { V = true, Line = line };
                if (k.Text == "false") return new EConst { V = false, Line = line };
                if (k.Text == "undef") return new EConst { V = null, Line = line };
                if (k.Text == "PI") return new EVar { Name = "PI", Line = line };
                return new EVar { Name = k.Text, Line = line };
            }
            if (IsOp("("))
            {
                Next();
                SExpr e = Expr();
                Expect(")");
                return e;
            }
            if (IsOp("["))
            {
                Next();
                EVec v = new EVec { Line = line };
                if (IsOp("]")) { Next(); return v; }
                SExpr first = ListElement();
                if (IsOp(":"))
                {
                    Next();
                    SExpr second = Expr();
                    if (IsOp(":")) { Next(); SExpr third = Expr(); Expect("]"); return new ERange { Start = first, Step = second, End = third, Line = line }; }
                    Expect("]");
                    return new ERange { Start = first, End = second, Line = line };
                }
                v.Items.Add(first);
                while (IsOp(","))
                {
                    Next();
                    if (IsOp("]")) break;
                    v.Items.Add(ListElement());
                }
                Expect("]");
                return v;
            }
            throw new ScadException("unexpected " + k, line);
        }

        SExpr ListElement()
        {
            int line = Peek.Line;
            if (IsId("for") && t[p + 1].Kind == Tk.Op && t[p + 1].Text == "(")
            {
                Next(); Next();
                int save = p;
                int depth = 0;
                bool cstyle = false;
                for (int q = p; q < t.Count; q++)
                {
                    if (t[q].Kind == Tk.Op && (t[q].Text == "(" || t[q].Text == "[")) depth++;
                    else if (t[q].Kind == Tk.Op && (t[q].Text == ")" || t[q].Text == "]")) { if (depth == 0) break; depth--; }
                    else if (depth == 0 && t[q].Kind == Tk.Op && t[q].Text == ";") { cstyle = true; break; }
                }
                p = save;
                if (cstyle)
                {
                    List<SArg> init = new List<SArg>();
                    while (!IsOp(";"))
                    {
                        SArg a = new SArg { Line = Peek.Line, Name = ExpectId() };
                        Expect("=");
                        a.Value = Expr();
                        init.Add(a);
                        if (IsOp(",")) Next();
                    }
                    Next();
                    SExpr cond = Expr();
                    Expect(";");
                    List<SArg> upd = new List<SArg>();
                    while (!IsOp(")"))
                    {
                        SArg a = new SArg { Line = Peek.Line, Name = ExpectId() };
                        Expect("=");
                        a.Value = Expr();
                        upd.Add(a);
                        if (IsOp(",")) Next();
                    }
                    Next();
                    return new LForC { Init = init, Cond = cond, Update = upd, Body = ListElement(), Line = line };
                }
                List<SArg> it = Args();
                return new LFor { Iters = it, Body = ListElement(), Line = line };
            }
            if (IsId("if") && t[p + 1].Kind == Tk.Op && t[p + 1].Text == "(")
            {
                Next(); Next();
                SExpr c = Expr();
                Expect(")");
                SExpr a = ListElement();
                SExpr b = null;
                if (IsId("else")) { Next(); b = ListElement(); }
                return new LIf { C = c, A = a, B = b, Line = line };
            }
            if (IsId("let") && t[p + 1].Kind == Tk.Op && t[p + 1].Text == "(")
            {
                Next(); Next();
                List<SArg> a = Args();
                return new LLet { Assigns = a, Body = ListElement(), Line = line };
            }
            if (IsId("each"))
            {
                Next();
                return new LEach { A = ListElement(), Line = line };
            }
            if (IsOp("("))
            {
                int save = p;
                Next();
                if ((IsId("for") || IsId("if") || IsId("each")) || (IsId("let") && t[p + 1].Text == "("))
                {
                    SExpr inner = ListElement();
                    Expect(")");
                    return inner;
                }
                p = save;
            }
            return Expr();
        }
    }

    sealed class ScadRange
    {
        public double Start, Step, End;
        public IEnumerable<double> Values()
        {
            double s = Start, e = End, st = Step;
            if (st == 0) yield break;
            if (st > 0 && s > e) { double x = s; s = e; e = x; }
            long n = (long)Math.Floor((e - s) / st + 1e-9);
            if (n < 0 || n > 10000000) yield break;
            for (long i = 0; i <= n; i++) yield return s + i * st;
        }
    }

    sealed class ScadFunc
    {
        public List<SParam> Params;
        public SExpr Body;
        public ScadEnv Closure;
    }

    sealed class ScadEnv
    {
        public ScadEnv Parent, Dyn;
        public Dictionary<string, object> Vars = new Dictionary<string, object>();
        public Dictionary<string, SFuncDef> Funcs;
        public Dictionary<string, SModuleDef> Modules;
        public Dictionary<string, ScadEnv> FuncHome, ModuleHome;
        public List<SStmt> Children;
        public ScadEnv ChildEnv;
        public int Called;

        public ScadEnv(ScadEnv parent, ScadEnv dyn) { Parent = parent; Dyn = dyn; }

        public bool TryGet(string name, out object v)
        {
            if (name.StartsWith("$"))
            {
                for (ScadEnv e = this; e != null; e = e.Dyn ?? e.Parent)
                    if (e.Vars.TryGetValue(name, out v)) return true;
                v = null;
                return false;
            }
            for (ScadEnv e = this; e != null; e = e.Parent)
                if (e.Vars.TryGetValue(name, out v)) return true;
            v = null;
            return false;
        }

        public SFuncDef Func(string name, out ScadEnv home)
        {
            for (ScadEnv e = this; e != null; e = e.Parent)
            {
                SFuncDef f;
                if (e.Funcs != null && e.Funcs.TryGetValue(name, out f)) { home = e.FuncHome[name]; return f; }
            }
            home = null;
            return null;
        }

        public SModuleDef Module(string name, out ScadEnv home)
        {
            for (ScadEnv e = this; e != null; e = e.Parent)
            {
                SModuleDef m;
                if (e.Modules != null && e.Modules.TryGetValue(name, out m)) { home = e.ModuleHome[name]; return m; }
            }
            home = null;
            return null;
        }

        public ScadEnv ChildrenOwner()
        {
            for (ScadEnv e = this; e != null; e = e.Parent) if (e.Children != null) return e;
            return null;
        }
    }

    sealed class Geom
    {
        public Solid S;
        public Shape2D P;
        public string Tag;
    }

    sealed partial class ScadInterp
    {
        readonly string folder;
        readonly ScadResult result = new ScadResult();
        int depth;
        int steps;
        bool rootFound;
        List<Geom> rootGeom;
        readonly HashSet<string> warned = new HashSet<string>();
        SCall finishing;

        readonly Func<string, string> resolve;

        public ScadInterp(string folder, Func<string, string> resolve) { this.folder = folder; this.resolve = resolve; }

        string Locate(string path, int line)
        {
            if (resolve == null) return Path.IsPathRooted(path) ? path : Path.Combine(folder, path);
            try { return resolve(path); }
            catch (ScadException) { throw; }
            catch (Exception e) { throw new ScadException(path + ": " + e.Message, line); }
        }

        void Warn(string msg, int line)
        {
            string m = "line " + line + ": " + msg;
            if (warned.Add(m) && result.Warnings.Count < 50) result.Warnings.Add(m);
        }

        void Unwarn(string msg, int line)
        {
            string m = "line " + line + ": " + msg;
            if (warned.Remove(m)) result.Warnings.Remove(m);
        }

        public ScadResult Run(string code)
        {
            List<SStmt> prog = new ScadParser(ScadLexer.Lex(code)).Program();
            ScadEnv lib = new ScadEnv(null, null);
            Block(Library, lib);
            ScadEnv top = new ScadEnv(lib, null);
            libEnv = lib;
            topEnv = top;
            top.Vars["$fn"] = 0.0;
            top.Vars["$fa"] = Geo.DefaultFa;
            top.Vars["$fs"] = Geo.DefaultFs;
            top.Vars["$t"] = 0.0;
            top.Vars["$preview"] = false;
            top.Vars["PI"] = Math.PI;
            List<Geom> g = Block(prog, top);
            foreach (KeyValuePair<int, string> k in missed) if (!cutting.Contains(k.Key)) Warn(k.Value, k.Key);
            if (rootFound) g = rootGeom;
            Combine(g, out result.Solid, out result.Shape);
            if (result.Solid != null && !result.Solid.IsEmpty && result.Shape != null && !result.Shape.IsEmpty)
                Warn("the top level mixes 2D and 3D shapes; only the 3D shapes are kept", 0);
            return result;
        }

        ScadEnv libEnv, topEnv;
        readonly SortedDictionary<int, string> missed = new SortedDictionary<int, string>();
        readonly HashSet<int> cutting = new HashSet<int>();

        int LineOf(int line, ScadEnv env)
        {
            while (env != null)
            {
                ScadEnv e = env, call = null;
                while (e != null && e != libEnv && e != topEnv) { if (e.Called > 0 && call == null) call = e; e = e.Parent; }
                if (e != libEnv || call == null) return line;
                line = call.Called;
                env = call.Dyn;
            }
            return line;
        }

        static double Beside(double lo, double hi, double from, double to) { return Math.Max(from - hi, lo - to); }

        static string Missed(string axis, double lo, double hi, double from, double to)
        {
            bool after = from - hi >= lo - to;
            double by = after ? from - hi : lo - to;
            string where = axis + " " + NumStr(Math.Round(after ? hi : lo, 3));
            return "this cut takes nothing away: it " + (by < 0.001 ? "only touches the shape it should cut, at " + where : "lies " + NumStr(Math.Round(by, 2)) + " mm beside the shape it should cut, which " + (after ? "ends" : "starts") + " at " + where + " while the cut " + (after ? "starts" : "ends") + " at " + axis + " " + NumStr(Math.Round(after ? from : to, 3)));
        }

        void Reaches(Geom of, Geom cut, int line)
        {
            if (line <= 0 || cutting.Contains(line)) return;
            string said = null;
            if (of.S != null && cut.S != null && !of.S.IsEmpty && !cut.S.IsEmpty)
            {
                Box3 a = of.S.Bounds, b = cut.S.Bounds;
                double x = Beside(a.Min.X, a.Max.X, b.Min.X, b.Max.X), y = Beside(a.Min.Y, a.Max.Y, b.Min.Y, b.Max.Y), z = Beside(a.Min.Z, a.Max.Z, b.Min.Z, b.Max.Z), most = Math.Max(x, Math.Max(y, z));
                if (most > -1e-6) said = most == x ? Missed("x", a.Min.X, a.Max.X, b.Min.X, b.Max.X) : most == y ? Missed("y", a.Min.Y, a.Max.Y, b.Min.Y, b.Max.Y) : Missed("z", a.Min.Z, a.Max.Z, b.Min.Z, b.Max.Z);
            }
            else if (of.P != null && cut.P != null && !of.P.IsEmpty && !cut.P.IsEmpty)
            {
                Vec2 lo = of.P.Min, hi = of.P.Max, from = cut.P.Min, to = cut.P.Max;
                double x = Beside(lo.X, hi.X, from.X, to.X), y = Beside(lo.Y, hi.Y, from.Y, to.Y);
                if (Math.Max(x, y) > -1e-6) said = x >= y ? Missed("x", lo.X, hi.X, from.X, to.X) : Missed("y", lo.Y, hi.Y, from.Y, to.Y);
            }
            else return;
            if (said == null) cutting.Add(line);
            else if (!missed.ContainsKey(line)) missed[line] = said;
        }

        void Combine(List<Geom> g, out Solid solid, out Shape2D shape)
        {
            if (g.Exists(delegate(Geom x) { return x.Tag != null; }))
            {
                string cut = removing ?? "remove";
                if (carving == 0 && g.Exists(delegate(Geom x) { return HasTag(cut, x.Tag); })) Warn("what has tag(\"" + cut + "\") was cut away, but without diff() in front of the shape other programs would add it", 0);
                Geom one = Carve(g, cut, keeping ?? "keep");
                solid = one.S;
                shape = one.P;
                return;
            }
            List<Solid> ss = new List<Solid>();
            List<Shape2D> ps = new List<Shape2D>();
            foreach (Geom x in g)
            {
                if (x.S != null && !x.S.IsEmpty) ss.Add(x.S);
                if (x.P != null && !x.P.IsEmpty) ps.Add(x.P);
            }
            solid = ss.Count == 0 ? null : Solid.UnionAll(ss);
            shape = ps.Count == 0 ? null : Shape2D.UnionAll(ps);
        }

        void Tick(int line)
        {
            if (++steps > 20000000) throw new ScadException("the code runs too long (an endless loop or recursion?)", line);
        }

        List<Geom> Block(List<SStmt> stmts, ScadEnv env, bool grouped = false, List<int> at = null)
        {
            Dictionary<string, SExpr> assigns = new Dictionary<string, SExpr>();
            Dictionary<string, int> lines = new Dictionary<string, int>();
            List<string> order = new List<string>();
            foreach (SStmt s in stmts)
            {
                SModuleDef md = s as SModuleDef;
                if (md != null)
                {
                    if (env.Modules == null) { env.Modules = new Dictionary<string, SModuleDef>(); env.ModuleHome = new Dictionary<string, ScadEnv>(); }
                    env.Modules[md.Name] = md;
                    env.ModuleHome[md.Name] = env;
                    continue;
                }
                SFuncDef fd = s as SFuncDef;
                if (fd != null)
                {
                    if (env.Funcs == null) { env.Funcs = new Dictionary<string, SFuncDef>(); env.FuncHome = new Dictionary<string, ScadEnv>(); }
                    env.Funcs[fd.Name] = fd;
                    env.FuncHome[fd.Name] = env;
                    continue;
                }
                SInclude inc = s as SInclude;
                if (inc != null) { Include(inc, env); continue; }
                SAssign a = s as SAssign;
                if (a != null)
                {
                    if (assigns.ContainsKey(a.Name)) Warn(a.Name + " is assigned more than once in the same scope; OpenSCAD uses the last value everywhere in the scope", a.Line);
                    else order.Add(a.Name);
                    assigns[a.Name] = a.Value;
                    lines[a.Name] = a.Line;
                }
            }
            foreach (string n in order) env.Vars[n] = Eval(assigns[n], env);
            List<Geom> r = new List<Geom>();
            Frame only = null;
            int shapes = 0;
            foreach (SStmt s in stmts)
            {
                if (s is SAssign || s is SModuleDef || s is SFuncDef || s is SInclude) continue;
                placed = null;
                List<Geom> made = Instance(s, env);
                if (made.Count > 0 && ++shapes == 1) only = placed;
                else if (made.Count > 0 && !grouped) only = null;
                if (!grouped) { r.AddRange(made); continue; }
                if (made.Count == 0 && Silent(s)) continue;
                Solid solid;
                Shape2D shape;
                Combine(made, out solid, out shape);
                r.Add(new Geom { S = solid, P = shape });
                if (at != null) at.Add(s.Line);
            }
            return r;
        }

        static bool Silent(SStmt s)
        {
            SCall call = s as SCall;
            SIf sif = s as SIf;
            SFor sfor = s as SFor;
            char mod = call != null ? call.Modifier : sif != null ? sif.Modifier : sfor != null ? sfor.Modifier : '\0';
            return mod == '*' || mod == '%' || (call != null && (call.Name == "echo" || call.Name == "assert"));
        }

        static List<SStmt> library;

        static List<SStmt> Library
        {
            get
            {
                if (library == null) library = new ScadParser(ScadLexer.Lex(Prelude)).Program();
                return library;
            }
        }

        const string Prelude = @"
CENTER = [0,0,0]; CTR = CENTER; TOP = [0,0,1]; UP = TOP; BOTTOM = [0,0,-1]; BOT = BOTTOM; DOWN = BOTTOM;
LEFT = [-1,0,0]; RIGHT = [1,0,0]; FRONT = [0,-1,0]; FWD = FRONT; FORWARD = FRONT; BACK = [0,1,0];
module up(z=0) translate([0,0,z]) children();
module down(z=0) translate([0,0,-z]) children();
module left(x=0) translate([-x,0,0]) children();
module right(x=0) translate([x,0,0]) children();
module fwd(y=0) translate([0,-y,0]) children();
module back(y=0) translate([0,y,0]) children();
module move(v=[0,0,0], x=0, y=0, z=0) translate([v[0]+x, v[1]+y, (len(v) > 2 ? v[2] : 0)+z]) children();
module xmove(x=0) translate([x,0,0]) children();
module ymove(y=0) translate([0,y,0]) children();
module zmove(z=0) translate([0,0,z]) children();
module xrot(a=0) rotate([a,0,0]) children();
module yrot(a=0) rotate([0,a,0]) children();
module zrot(a=0) rotate([0,0,a]) children();
module xflip() mirror([1,0,0]) children();
module yflip() mirror([0,1,0]) children();
module zflip() mirror([0,0,1]) children();
module xscale(s=1) scale([s,1,1]) children();
module yscale(s=1) scale([1,s,1]) children();
module zscale(s=1) scale([1,1,s]) children();
module xcopies(spacing=1, n=2, l) { st = is_undef(l) ? spacing : (n > 1 ? l/(n-1) : 0); for (i=[0:1:n-1]) translate([(i-(n-1)/2)*st,0,0]) children(); }
module ycopies(spacing=1, n=2, l) { st = is_undef(l) ? spacing : (n > 1 ? l/(n-1) : 0); for (i=[0:1:n-1]) translate([0,(i-(n-1)/2)*st,0]) children(); }
module zcopies(spacing=1, n=2, l) { st = is_undef(l) ? spacing : (n > 1 ? l/(n-1) : 0); for (i=[0:1:n-1]) translate([0,0,(i-(n-1)/2)*st]) children(); }
module grid_copies(spacing=1, n=2, size) { sp = is_list(spacing) ? spacing : [spacing,spacing]; nn = is_list(n) ? n : [n,n]; for (i=[0:1:nn[0]-1], j=[0:1:nn[1]-1]) translate([(i-(nn[0]-1)/2)*sp[0], (j-(nn[1]-1)/2)*sp[1], 0]) children(); }
module mirror_copy(v=[1,0,0]) { children(); mirror(v) children(); }
module xflip_copy() { children(); mirror([1,0,0]) children(); }
module yflip_copy() { children(); mirror([0,1,0]) children(); }
module zflip_copy() { children(); mirror([0,0,1]) children(); }
module rot_copies(n=2, v=[0,0,1]) for (i=[0:1:n-1]) rotate(a=i*360/n, v=v) children();
module zrot_copies(n=2, r=0) for (i=[0:1:n-1]) rotate([0,0,i*360/n]) translate([r,0,0]) children();
module gear_copies(mod=1, teeth=20, around=20, n=1, angle=0, helical=0) for (i=[0:1:n-1]) let(p = angle + i*360/n) rotate([0,0,p]) translate([mod*(teeth+around)/2/cos(helical),0,0]) rotate([0,0,180-180/teeth+p*around/teeth]) children();
module arc_copies(n=2, r=1, sa=0, ea=360) for (i=[0:1:n-1]) let(a = sa + (ea - sa) * i / ((ea - sa) % 360 == 0 ? n : max(n-1,1))) translate([r*cos(a), r*sin(a), 0]) rotate([0,0,a]) children();
module line_copies(spacing, n, l, p1, p2) {
  k = is_undef(n) ? (is_undef(l) || is_undef(spacing) ? 2 : floor(l/norm(spacing))+1) : n;
  d = !is_undef(p1) && !is_undef(p2) ? (p2-p1)/max(k-1,1) : is_undef(spacing) ? [l/max(k-1,1),0,0] : is_list(spacing) ? spacing : [spacing,0,0];
  for (i=[0:1:k-1]) translate(is_undef(p1) ? (i-(k-1)/2)*d : p1+i*d) children();
}
module xrot_copies(n=2, r=0) for (i=[0:1:n-1]) rotate([i*360/n,0,0]) translate([0,r,0]) children();
module yrot_copies(n=2, r=0) for (i=[0:1:n-1]) rotate([0,i*360/n,0]) translate([-r,0,0]) children();
module half_of(v=[0,0,1], cp=[0,0,0], s=2000) { u = v/norm(v); c = is_list(cp) ? cp : cp*u; intersection() { union() children(); translate(c) rotate(a=acos(u[2]), v=abs(u[2]) > 0.999999 ? [1,0,0] : [-u[1],u[0],0]) translate([-s/2,-s/2,0]) cube(s); } }
module left_half(s=2000, x=0) half_of([-1,0,0], [x,0,0], s) children();
module right_half(s=2000, x=0) half_of([1,0,0], [x,0,0], s) children();
module front_half(s=2000, y=0) half_of([0,-1,0], [0,y,0], s) children();
module back_half(s=2000, y=0) half_of([0,1,0], [0,y,0], s) children();
module bottom_half(s=2000, z=0) half_of([0,0,-1], [0,0,z], s) children();
module top_half(s=2000, z=0) half_of([0,0,1], [0,0,z], s) children();
module chain_hull() { if ($children == 1) children(); else for (i=[1:1:$children-1]) hull() { children(i-1); children(i); } }
module rect_tube(h, size, isize, center, shift, wall, size1, size2, isize1, isize2, rounding=0, irounding, chamfer=0, ichamfer, anchor, spin=0, orient=[0,0,1], l, height, length) {
  hh = !is_undef(h) ? h : !is_undef(l) ? l : !is_undef(height) ? height : !is_undef(length) ? length : 1;
  o = is_list(size) ? size : !is_undef(size) ? [size,size] : !is_undef(size1) ? (is_list(size1) ? size1 : [size1,size1]) : (is_list(isize) ? isize : [isize,isize]) + 2*[wall,wall];
  i = is_list(isize) ? isize : !is_undef(isize) ? [isize,isize] : o - 2*[wall,wall];
  t = (o[0]-i[0])/2;
  an = !is_undef(anchor) ? anchor : center == true ? [0,0,0] : [0,0,-1];
  assert(i[0] > 0 && i[1] > 0 && t > 0, ""rect_tube needs an outer size larger than its inner size: give size and wall, or size and isize"");
  attachable(an, spin, orient, size=[o[0],o[1],hh]) {
    linear_extrude(height=hh, center=true) difference() { rect(o, rounding=rounding, chamfer=chamfer); rect(i, rounding=!is_undef(irounding) ? irounding : max(0, rounding-t), chamfer=!is_undef(ichamfer) ? ichamfer : max(0, chamfer-t)); }
    children();
  }
}
module regular_prism(n=6, h, r, d, or, od, ir, id, side, rounding=0, realign=false, center, anchor, spin=0, orient=[0,0,1], l, height) {
  hh = !is_undef(h) ? h : !is_undef(l) ? l : !is_undef(height) ? height : 1;
  R = !is_undef(r) ? r : !is_undef(or) ? or : !is_undef(d) ? d/2 : !is_undef(od) ? od/2 : !is_undef(ir) ? ir/cos(180/n) : !is_undef(id) ? id/2/cos(180/n) : !is_undef(side) ? side/2/sin(180/n) : 1;
  attachable(!is_undef(anchor) ? anchor : center == false ? [0,0,-1] : [0,0,0], spin, orient, r=R, h=hh) { linear_extrude(height=hh, center=true) regular_ngon(n=n, r=R, rounding=rounding, realign=realign); children(); }
}
module torus(r_maj, r_min, d_maj, d_min, or, ir, od, id, anchor=[0,0,0], spin=0, orient=[0,0,1]) {
  a = !is_undef(r_maj) ? r_maj : !is_undef(d_maj) ? d_maj/2 : undef;
  b = !is_undef(r_min) ? r_min : !is_undef(d_min) ? d_min/2 : undef;
  o = !is_undef(or) ? or : !is_undef(od) ? od/2 : undef;
  i = !is_undef(ir) ? ir : !is_undef(id) ? id/2 : undef;
  rmaj = !is_undef(a) ? a : (!is_undef(o) && !is_undef(i)) ? (o+i)/2 : (!is_undef(o) && !is_undef(b)) ? o-b : (!is_undef(i) && !is_undef(b)) ? i+b : 1;
  rmin = !is_undef(b) ? b : (!is_undef(o) && !is_undef(i)) ? (o-i)/2 : !is_undef(o) ? o-rmaj : !is_undef(i) ? rmaj-i : 0.5;
  assert(rmin > 0 && rmaj > rmin, ""torus needs a major radius larger than its minor radius"");
  attachable(anchor, spin, orient, r=rmaj+rmin, h=2*rmin) { rotate_extrude() translate([rmaj,0]) circle(r=rmin); children(); }
}
module wedge(size=[1,1,1], center, anchor, spin=0, orient=[0,0,1]) {
  s = is_list(size) ? size : [size,size,size];
  attachable(!is_undef(anchor) ? anchor : center == true ? [0,0,0] : [-1,-1,-1], spin, orient, size=s) {
    translate(-s/2) polyhedron(points=[[0,0,0],[s[0],0,0],[s[0],s[1],0],[0,s[1],0],[0,0,s[2]],[s[0],0,s[2]]], faces=[[0,1,2,3],[0,4,5,1],[1,5,2],[0,3,4],[3,2,5,4]]);
    children();
  }
}
module teardrop2d(r, d, ang=45, cap_h) {
  rr = !is_undef(r) ? r : !is_undef(d) ? d/2 : 1;
  tip = rr / sin(ang);
  intersection() {
    union() {
      circle(r=rr);
      polygon([[0,tip],[rr*cos(ang),rr*sin(ang)],[-rr*cos(ang),rr*sin(ang)]]);
    }
    translate([-rr-1,-rr-1]) square([2*rr+2, (is_undef(cap_h) ? tip : min(cap_h, tip)) + rr + 1]);
  }
}
module teardrop(h, r, ang=45, cap_h, d, l, length, height, anchor=[0,0,0], spin=0, orient=[0,0,1]) {
  hh = !is_undef(h) ? h : !is_undef(l) ? l : !is_undef(length) ? length : !is_undef(height) ? height : 1;
  rr = !is_undef(r) ? r : !is_undef(d) ? d/2 : 1;
  attachable(anchor, spin, orient, size=[2*rr,hh,2*rr]) { rotate([90,0,0]) linear_extrude(height=hh, center=true) teardrop2d(r=rr, ang=ang, cap_h=cap_h); children(); }
}
module regular_ngon(n=6, r, d, or, od, ir, id, side, rounding=0, realign=false) {
  R = !is_undef(r) ? r : !is_undef(or) ? or : !is_undef(d) ? d/2 : !is_undef(od) ? od/2 : !is_undef(ir) ? ir/cos(180/n) : !is_undef(id) ? id/2/cos(180/n) : !is_undef(side) ? side/2/sin(180/n) : 1;
  off = realign ? 180/n : 0;
  if (rounding > 0) offset(r=rounding) offset(delta=-rounding) polygon([for (i=[0:1:n-1]) R*[cos(360*i/n+off), sin(360*i/n+off)]]);
  else polygon([for (i=[0:1:n-1]) R*[cos(360*i/n+off), sin(360*i/n+off)]]);
}
module pentagon(r, d, or, od, ir, id, side, rounding=0, realign=false) regular_ngon(n=5, r=r, d=d, or=or, od=od, ir=ir, id=id, side=side, rounding=rounding, realign=realign);
module hexagon(r, d, or, od, ir, id, side, rounding=0, realign=false) regular_ngon(n=6, r=r, d=d, or=or, od=od, ir=ir, id=id, side=side, rounding=rounding, realign=realign);
module octagon(r, d, or, od, ir, id, side, rounding=0, realign=false) regular_ngon(n=8, r=r, d=d, or=or, od=od, ir=ir, id=id, side=side, rounding=rounding, realign=realign);
module ellipse(r, d) polygon(ellipse(r=is_undef(r) ? 1 : r, d=d));
module star(n=5, r, ir, d, or, od, id, step=0) polygon(star(n=n, r=!is_undef(od) ? od/2 : !is_undef(or) ? or : !is_undef(d) ? d/2 : is_undef(r) ? 1 : r, ir=!is_undef(id) ? id/2 : !is_undef(ir) ? ir : (!is_undef(od) ? od/2 : !is_undef(or) ? or : !is_undef(d) ? d/2 : is_undef(r) ? 1 : r)/2, step=step));
module trapezoid(h=1, w1=1, w2=1, shift=0, rounding=0) { p = trapezoid(h, w1, w2, shift); if (rounding > 0) polygon(round_corners(p, r=rounding)); else polygon(p); }
module pie_slice(h=1, r, ang=90, d, center=false) { rr = !is_undef(r) ? r : !is_undef(d) ? d/2 : 1; translate([0,0,center ? -h/2 : 0]) linear_extrude(h) polygon(concat([[0,0]], arc(r=rr, angle=[0,ang]))); }
module onion(r, d, ang=45, cap_h) { rr = !is_undef(r) ? r : !is_undef(d) ? d/2 : 1; rotate_extrude() intersection() { teardrop2d(r=rr, ang=ang, cap_h=cap_h); translate([0,-2*rr]) square([2*rr, 6*rr]); } }
module limb(points, d, smooth=true) {
  n = len(points);
  ds = is_list(d) ? d : [for (i=[0:1:n-1]) d];
  assert(n > 1 && len(ds) == n, ""limb needs at least two points and one size, or a size for each point"");
  k = smooth && n > 2 ? 6 : 1;
  p = k > 1 ? smooth_path(points, splinesteps=k) : points;
  s = [for (i=[0:1:n-2], j=[0:1:k-1]) let(u=j/k, w=u*u*(3-2*u)) ds[i]*(1-w) + ds[i+1]*w];
  q = concat(s, [ds[n-1]]);
  for (i=[0:1:len(p)-2]) hull() { translate(p[i]) sphere(d=q[i]); translate(p[i+1]) sphere(d=q[i+1]); }
}
function trapezoid(h=1, w1=1, w2=1, shift=0) = [[w2/2+shift, h/2], [-w2/2+shift, h/2], [-w1/2, -h/2], [w1/2, -h/2]];
function regular_ngon(n=6, r, d, or, od, ir, id, side, realign=false) = let(R = !is_undef(r) ? r : !is_undef(or) ? or : !is_undef(d) ? d/2 : !is_undef(od) ? od/2 : !is_undef(ir) ? ir/cos(180/n) : !is_undef(id) ? id/2/cos(180/n) : !is_undef(side) ? side/2/sin(180/n) : 1, off = realign ? 180/n : 0) [for (i=[0:1:n-1]) R*[cos(360*i/n+off), sin(360*i/n+off)]];
function pentagon(r, d, or, od, ir, id, side, realign=false) = regular_ngon(5, r, d, or, od, ir, id, side, realign);
function hexagon(r, d, or, od, ir, id, side, realign=false) = regular_ngon(6, r, d, or, od, ir, id, side, realign);
function octagon(r, d, or, od, ir, id, side, realign=false) = regular_ngon(8, r, d, or, od, ir, id, side, realign);
function pitch_radius(circ_pitch, teeth=11, helical=0, mod, pitch, diam_pitch) = (!is_undef(mod) ? mod : !is_undef(circ_pitch) ? circ_pitch/PI : !is_undef(pitch) ? pitch/PI : !is_undef(diam_pitch) ? 25.4/diam_pitch : 1) * teeth / 2 / cos(helical);
function outer_radius(circ_pitch, teeth=11, helical=0, profile_shift=0, mod, pitch, diam_pitch) = pitch_radius(circ_pitch, teeth, helical, mod, pitch, diam_pitch) + (!is_undef(mod) ? mod : !is_undef(circ_pitch) ? circ_pitch/PI : !is_undef(pitch) ? pitch/PI : !is_undef(diam_pitch) ? 25.4/diam_pitch : 1) * (1 + profile_shift);
function gear_dist(circ_pitch, teeth1=11, teeth2=11, helical=0, profile_shift1=0, profile_shift2=0, internal1=false, internal2=false, mod, pitch, diam_pitch) = let(m = !is_undef(mod) ? mod : !is_undef(circ_pitch) ? circ_pitch/PI : !is_undef(pitch) ? pitch/PI : !is_undef(diam_pitch) ? 25.4/diam_pitch : 1) (internal1 || internal2 ? abs(teeth1 - teeth2) : teeth1 + teeth2) * m / 2 / cos(helical) + (profile_shift1 + profile_shift2) * m;
function lerp(a, b, u) = is_num(u) ? a + (b - a) * u : [for (v=u) a + (b - a) * v];
function lerpn(a, b, n, endpoint=true) = [for (i=[0:1:n-1]) a + (b - a) * i / (endpoint ? max(1, n-1) : n)];
function select(list, start, end) = let(l = len(list), s = ((start % l) + l) % l) is_undef(end) ? (is_list(start) ? [for (i=start) list[((i % l) + l) % l]] : list[s]) : let(e = ((end % l) + l) % l) s <= e ? [for (i=[s:1:e]) list[i]] : concat([for (i=[s:1:l-1]) list[i]], [for (i=[0:1:e]) list[i]]);
function last(list) = list[len(list)-1];
function sum(v, dflt=0) = len(v) == 0 ? dflt : [for (i=0, s=v[0]; i < len(v); i=i+1, s = i < len(v) ? s + v[i] : s) if (i == len(v)-1) s][0];
function mean(v) = sum(v) / len(v);
function unit(v) = norm(v) == 0 ? v : v / norm(v);
function constrain(v, lo, hi) = min(hi, max(lo, v));
function posmod(x, m) = (x % m + m) % m;
function quantup(x, y) = ceil(x / y) * y;
function quantdn(x, y) = floor(x / y) * y;
function quant(x, y) = floor(x / y + 0.5) * y;
function default(v, dflt) = is_undef(v) ? dflt : v;
function is_def(v) = !is_undef(v);
function idx(list, s=0, e=-1) = [s : 1 : len(list) + e];
function count(n, s=0, step=1) = [for (i=[0:1:n-1]) s + i*step];
function repeat(val, n) = [for (i=[0:1:n-1]) val];
function polar_to_xy(r, theta) = is_undef(theta) ? [r[0]*cos(r[1]), r[0]*sin(r[1])] : [r*cos(theta), r*sin(theta)];
function cylindrical_to_xyz(r, theta, z) = [r*cos(theta), r*sin(theta), z];
function spherical_to_xyz(r, theta, phi) = [r*sin(phi)*cos(theta), r*sin(phi)*sin(theta), r*cos(phi)];
";

        void Include(SInclude inc, ScadEnv env)
        {
            string path = inc.File;
            string lower = (path ?? "").Replace('\\', '/').ToLowerInvariant();
            if (lower.StartsWith("bosl2/") || lower.StartsWith("bosl/")) return;
            string full = Locate(path, inc.Line);
            if (!File.Exists(full))
                throw new ScadException((inc.Use ? "use" : "include") + " <" + path + ">: the file isn't there. BOSL2's common shapes, threads, gears, sweeps and textures are built in and need no include; write anything else in plain OpenSCAD", inc.Line);
            List<SStmt> prog = new ScadParser(ScadLexer.Lex(File.ReadAllText(full))).Program();
            if (inc.Use)
            {
                List<SStmt> defs = new List<SStmt>();
                foreach (SStmt s in prog) if (s is SModuleDef || s is SFuncDef) defs.Add(s);
                Block(defs, env);
            }
            else
            {
                List<SStmt> defs = new List<SStmt>();
                foreach (SStmt s in prog) if (s is SModuleDef || s is SFuncDef || s is SAssign) defs.Add(s);
                Block(defs, env);
            }
        }

        List<Geom> Instance(SStmt s, ScadEnv env)
        {
            Tick(s.Line);
            char mod = '\0';
            SCall call = s as SCall;
            SIf sif = s as SIf;
            SFor sfor = s as SFor;
            if (call != null) mod = call.Modifier;
            else if (sif != null) mod = sif.Modifier;
            else if (sfor != null) mod = sfor.Modifier;
            if (mod == '*' || mod == '%') return new List<Geom>();
            List<Geom> r;
            if (sif != null)
            {
                bool c = Truthy(Eval(sif.Cond, env));
                List<SStmt> body = c ? sif.Then : sif.Else;
                r = body == null ? new List<Geom>() : Block(body, new ScadEnv(env, null));
            }
            else if (sfor != null) r = For(sfor, env);
            else if (s is SLet)
            {
                SLet sl = (SLet)s;
                ScadEnv e = new ScadEnv(env, null);
                foreach (SArg a in sl.Assigns) e.Vars[a.Name] = Eval(a.Value, e);
                r = Block(sl.Body, e);
            }
            else r = Call(call, env);
            if (mod == '!' && !rootFound) { rootFound = true; rootGeom = r; }
            return r;
        }

        List<Geom> For(SFor f, ScadEnv env)
        {
            List<List<Geom>> parts = new List<List<Geom>>();
            ForLoop(f.Iters, 0, new ScadEnv(env, null), f, parts);
            if (!f.Intersect)
            {
                List<Geom> all = new List<Geom>();
                foreach (List<Geom> p in parts) all.AddRange(p);
                return all;
            }
            Solid s = null;
            Shape2D sh = null;
            foreach (List<Geom> p in parts)
            {
                Solid ps;
                Shape2D pp;
                Combine(p, out ps, out pp);
                if (ps != null) s = s == null ? ps : s.Intersection(ps);
                if (pp != null) sh = sh == null ? pp : sh.Intersection(pp);
            }
            return new List<Geom> { new Geom { S = s, P = sh } };
        }

        void ForLoop(List<SArg> iters, int k, ScadEnv env, SFor f, List<List<Geom>> parts)
        {
            if (k == iters.Count)
            {
                parts.Add(Block(f.Body, new ScadEnv(env, null)));
                return;
            }
            SArg it = iters[k];
            object v = Eval(it.Value, env);
            foreach (object x in Iterate(v, it.Line))
            {
                ScadEnv e = new ScadEnv(env, null);
                e.Vars[it.Name ?? "_"] = x;
                ForLoop(iters, k + 1, e, f, parts);
            }
        }

        IEnumerable<object> Iterate(object v, int line)
        {
            ScadRange rg = v as ScadRange;
            if (rg != null)
            {
                foreach (double d in rg.Values()) yield return d;
                yield break;
            }
            List<object> l = v as List<object>;
            if (l != null) { foreach (object x in l) yield return x; yield break; }
            string s = v as string;
            if (s != null) { foreach (char c in s) yield return c.ToString(); yield break; }
            if (v == null) yield break;
            yield return v;
        }

        sealed class Noted : IEqualityComparer<string>
        {
            public readonly List<string> Seen = new List<string>();
            public Dictionary<string, object> Of;
            public bool Equals(string a, string b) { return string.Equals(a, b, StringComparison.Ordinal); }
            public int GetHashCode(string s) { if (Of != null && !Seen.Contains(s)) Seen.Add(s); return s.GetHashCode(); }
        }

        readonly Dictionary<List<SArg>, Noted> noted = new Dictionary<List<SArg>, Noted>();
        static readonly string[] Quiet = { "convexity", "slices", "style", "atype", "cp", "center", "language", "script", "direction", "layer", "name" };

        void Unused(SCall c)
        {
            Noted n;
            if (!noted.TryGetValue(c.Args, out n)) return;
            noted.Remove(c.Args);
            List<string> left = new List<string>(), took = new List<string>();
            foreach (string k in n.Of.Keys) if (!n.Seen.Contains(k) && Array.IndexOf(Quiet, k) < 0) left.Add(k);
            if (left.Count == 0) return;
            foreach (string k in n.Seen) if (!n.Of.ContainsKey(k) && k.Length > 0 && k[0] != '$' && took.Count < 24) took.Add(k);
            Warn(c.Name + " made no use of " + string.Join(", ", left.ToArray()) + (took.Count == 0 ? "" : ". What it looked for: " + string.Join(", ", took.ToArray())), c.Line);
        }

        Dictionary<string, object> Bind(List<SArg> args, string[] names, ScadEnv env, ScadEnv target)
        {
            Noted keep = args.Exists(delegate(SArg x) { return x.Name != null && !x.Name.StartsWith("$", StringComparison.Ordinal); }) ? new Noted() : null;
            Dictionary<string, object> r = keep == null ? new Dictionary<string, object>() : new Dictionary<string, object>(keep);
            int pos = 0;
            foreach (SArg a in args)
            {
                object v = Eval(a.Value, env);
                if (a.Name == null)
                {
                    if (pos < names.Length) r[names[pos]] = v;
                    pos++;
                }
                else if (a.Name.StartsWith("$")) target.Vars[a.Name] = v;
                else r[a.Name] = v;
            }
            if (keep != null) { keep.Of = r; noted[args] = keep; }
            return r;
        }

        Dictionary<string, object> Only(Dictionary<string, object> a, SCall c, string names, params string[] same)
        {
            for (int i = 0; i + 1 < same.Length; i += 2)
            {
                object v;
                if (!a.TryGetValue(same[i], out v)) continue;
                a.Remove(same[i]);
                if (!a.ContainsKey(same[i + 1])) a[same[i + 1]] = v;
            }
            string[] known = names.Split(' ');
            Noted n = a.Comparer as Noted;
            if (n != null) n.Seen.AddRange(a.Keys);
            foreach (string k in a.Keys)
                if (Array.IndexOf(known, k) < 0)
                    Warn(c.Name + " takes " + names.Replace(" ", ", ") + ", so " + k + " was left out" + ((c.Name == "cube" || c.Name == "cylinder") && Array.IndexOf(Placing, k) >= 0 ? " (" + (c.Name == "cube" ? "cuboid" : "cyl") + " knows it)" : ""), c.Line);
            return a;
        }

        void Gone(Shape2D p, string what, int line)
        {
            Vec2 s = p.Max - p.Min;
            double lo = 0, hi = Math.Min(s.X, s.Y) / 2 + 0.01;
            for (int i = 0; i < 14; i++) { double r = (lo + hi) / 2; if (p.Offset(-r, 16).IsEmpty) hi = r; else lo = r; }
            Warn(what + " leaves nothing of this shape: it is only " + ModelCheck.Mm(Math.Round(2 * lo, 1)) + " mm wide, so stay below " + ModelCheck.Mm(Math.Floor(lo * 10) / 10), line);
        }

        static readonly string[] PartWords = { "name", "print", "of", "material", "bought", "buy", "bed", "filament", "soft", "walls", "infill", "layer", "supports", "brim", "print_settings" };

        static readonly System.Text.RegularExpressions.Regex Yielding = new System.Text.RegularExpressions.Regex(@"\b(?:tpu|tpe|silicone|rubber|foam|felt|sponge|neoprene|latex|o-?rings?|gaskets?|elastic|cushions?)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        static readonly string[] Placing = { "anchor", "spin", "orient", "rounding", "rounding1", "rounding2", "chamfer", "chamfer1", "chamfer2", "edges", "except" };

        static double Num(Dictionary<string, object> a, string k, double def)
        {
            object v;
            if (a.TryGetValue(k, out v) && v is double) return (double)v;
            return def;
        }

        int Frags(ScadEnv e, double r)
        {
            object fn, fa, fs;
            e.TryGet("$fn", out fn);
            e.TryGet("$fa", out fa);
            e.TryGet("$fs", out fs);
            return Geo.Fragments(r, fn is double ? (double)fn : 0, fa is double ? (double)fa : Geo.DefaultFa, fs is double ? (double)fs : Geo.DefaultFs);
        }

        Vec3 V3(object v, double fill, int line, string what)
        {
            if (v is double) { double d = (double)v; return new Vec3(d, d, d); }
            List<object> l = v as List<object>;
            if (l == null) { if (v != null) Warn(what + " should be a number or [x, y, z]", line); return new Vec3(fill, fill, fill); }
            double[] c = { fill, fill, fill };
            for (int i = 0; i < 3 && i < l.Count; i++) if (l[i] is double) c[i] = (double)l[i];
            return new Vec3(c[0], c[1], c[2]);
        }

        List<Geom> Children(SCall call, ScadEnv env, ScadEnv dyn)
        {
            ScadEnv e = new ScadEnv(env, dyn);
            return Block(call.Children, e);
        }

        static Geom Wrap(Solid s) { return new Geom { S = s }; }
        static Geom Wrap(Shape2D p) { return new Geom { P = p }; }

        List<Geom> Map(List<Geom> g, Func<Solid, Solid> fs, Func<Shape2D, Shape2D> fp)
        {
            List<Geom> r = new List<Geom>(g.Count);
            foreach (Geom x in g)
                r.Add(new Geom { S = x.S == null ? null : fs(x.S), P = x.P == null ? null : fp(x.P), Tag = x.Tag });
            return r;
        }

        internal static readonly string[] BuiltinModules = { "assert", "chamfer_corner_mask", "chamfer_edge_mask", "children", "circle", "color", "cube", "cuboid", "cyl", "cylinder", "difference", "echo", "fillet", "group", "hull", "import", "intersection", "linear_extrude", "minkowski", "mirror", "multmatrix", "offset", "offset_sweep", "part", "polygon", "polyhedron", "prismoid", "projection", "rect", "render", "resize", "rotate", "rotate_extrude", "round2d", "rounded_extrude", "rounding_corner_mask", "rounding_cylinder_mask", "rounding_edge_mask", "rounding_hole_mask", "scale", "smooth", "sphere", "square", "stretch", "surface", "text", "translate", "tube", "union", "xcyl", "ycyl", "zcyl" };

        static string Suggest(string n, ScadEnv env)
        {
            List<string> known = new List<string>(BuiltinModules);
            known.AddRange(MoreModules);
            known.AddRange(AttachModules);
            for (ScadEnv e = env; e != null; e = e.Parent)
                if (e.Modules != null) known.AddRange(e.Modules.Keys);
            foreach (SStmt st in Library)
            {
                SModuleDef md = st as SModuleDef;
                if (md != null) known.Add(md.Name);
            }
            string best = null;
            int bestD = int.MaxValue;
            foreach (string k in known)
            {
                if (k == n) continue;
                int d = EditDistance(n.ToLowerInvariant(), k.ToLowerInvariant());
                if (d < bestD) { bestD = d; best = k; }
            }
            if (best != null && bestD <= Math.Max(1, Math.Min(3, n.Length / 3))) return "; did you mean " + best + "()?";
            return "";
        }

        static int EditDistance(string a, string b)
        {
            int[] prev = new int[b.Length + 1], cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                int[] t = prev; prev = cur; cur = t;
            }
            return prev[b.Length];
        }

        List<Geom> Call(SCall c, ScadEnv env)
        {
            string n = c.Name, before = Scad.Doing;
            if (++depth > 2000) throw new ScadException("modules call each other too deeply (endless recursion?)", c.Line);
            SCall outer = now;
            try
            {
                Scad.Doing = n + " on line " + c.Line;
                now = c;
                placed = null;
                ScadEnv home, local = new ScadEnv(env, null);
                SModuleDef ud = env.Module(n, out home);
                Joint j = joint;
                bool whole = j != null && (ud != null ? !Shifts.Contains(n) : Wholes.Contains(n));
                List<Geom> r;
                if (whole) joint = null;
                try { r = ud != null ? UserModule(ud, home, c, env) : Made(n, c, env, local); if (ud == null) Unused(c); else noted.Remove(c.Args); }
                finally { joint = j; }
                Frame f = placed;
                if (ud == null && f != null && f.Of == c) r = Attached(r, f, c.Children, env, local);
                else if (ud == null ? n != "attachable" && !Carriers.Contains(n) : Shifts.Contains(n)) f = null;
                Box3 box;
                if (whole && f == null && Around(r, out box)) f = new Frame { BX = box.Size.X, BY = box.Size.Y, TX = box.Size.X, TY = box.Size.Y, H = box.Size.Z, At = Mat4.Translate(box.Center.X, box.Center.Y, box.Center.Z) };
                if (whole && f != null)
                {
                    Mat4 to = j.Of(f);
                    r = Transform(r, to * Frame.Undo(f.At));
                    f = f.With(to);
                }
                placed = f;
                return r;
            }
            finally { depth--; now = outer; Scad.Doing = before; }
        }

        List<Geom> Made(string n, SCall c, ScadEnv env, ScadEnv local)
        {
                switch (n)
                {
                    case "union":
                    case "group":
                    case "render":
                        {
                            Bind(c.Args, new string[0], env, local);
                            List<Geom> ch = Children(c, env, local);
                            if (ch.Exists(delegate(Geom x) { return x.Tag != null; })) return ch;
                            Solid s;
                            Shape2D p;
                            Combine(ch, out s, out p);
                            return new List<Geom> { new Geom { S = s, P = p } };
                        }
                    case "difference":
                    case "intersection":
                        {
                            Bind(c.Args, new string[0], env, local);
                            List<int> at = new List<int>();
                            List<Geom> ch = Block(c.Children, new ScadEnv(env, local), true, at);
                            if (n == "difference" && LineOf(c.Line, env) == c.Line) for (int i = 1; i < ch.Count; i++) Reaches(ch[0], ch[i], at[i]);
                            return new List<Geom> { Boolean(ch, n == "difference", c.Line) };
                        }
                    case "cube":
                        {
                            Dictionary<string, object> a = Only(Bind(c.Args, new[] { "size", "center" }, env, local), c, "size center anchor spin orient");
                            object size;
                            if (!a.TryGetValue("size", out size)) size = 1.0;
                            Vec3 v = V3(size, 1, c.Line, "cube size");
                            if (v.X <= 0 || v.Y <= 0 || v.Z <= 0) { Warn("cube size must be above 0 in every direction", c.Line); return new List<Geom>(); }
                            return new List<Geom> { Wrap(Place(Solid.Cube(v.X, v.Y, v.Z, true), v, a, Truthy(Get(a, "center")) ? new Vec3(0, 0, 0) : new Vec3(-1, -1, -1), c.Line)) };
                        }
                    case "sphere":
                        {
                            Dictionary<string, object> a = Only(Bind(c.Args, new[] { "r" }, env, local), c, "r d anchor spin orient", "radius", "r", "diameter", "d");
                            double r = a.ContainsKey("d") ? Num(a, "d", 2) / 2 : Num(a, "r", 1);
                            if (r <= 0) return new List<Geom>();
                            return new List<Geom> { Wrap(Place(Solid.SphereFn(r, Frags(local, r)), new Vec3(2 * r, 2 * r, 2 * r), a, new Vec3(0, 0, 0), c.Line, Frame.Ball(r))) };
                        }
                    case "cylinder":
                        {
                            Dictionary<string, object> a = Only(Bind(c.Args, new[] { "h", "r1", "r2", "center" }, env, local), c, "h r r1 r2 d d1 d2 center anchor spin orient", "height", "h", "l", "h", "length", "h", "radius", "r", "diameter", "d");
                            double h = Num(a, "h", 1);
                            double r = a.ContainsKey("d") ? Num(a, "d", 2) / 2 : Num(a, "r", 1);
                            double r1 = a.ContainsKey("d1") ? Num(a, "d1", 2) / 2 : a.ContainsKey("r1") ? Num(a, "r1", r) : r;
                            double r2 = a.ContainsKey("d2") ? Num(a, "d2", 2) / 2 : a.ContainsKey("r2") ? Num(a, "r2", r) : r;
                            if (h <= 0 || (r1 <= 0 && r2 <= 0)) { Warn("cylinder needs a height and a radius above 0", c.Line); return new List<Geom>(); }
                            return new List<Geom> { Wrap(Place(Solid.CylinderFn(h, Math.Max(r1, 0), Math.Max(r2, 0), true, Frags(local, Math.Max(r1, r2))), new Vec3(0, 0, h), a, Truthy(Get(a, "center")) ? new Vec3(0, 0, 0) : new Vec3(0, 0, -1), c.Line, Frame.Round(Math.Max(r1, 0), Math.Max(r2, 0), h))) };
                        }
                    case "polyhedron":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "points", "faces", "convexity" }, env, local);
                            List<object> pts = Get(a, "points") as List<object>;
                            List<object> faces = (Get(a, "faces") ?? Get(a, "triangles")) as List<object>;
                            if (pts == null || faces == null) throw new ScadException("polyhedron needs points and faces", c.Line);
                            List<Vec3> pv = new List<Vec3>();
                            foreach (object p in pts) pv.Add(V3(p, 0, c.Line, "polyhedron point"));
                            List<int[]> fv = new List<int[]>();
                            foreach (object f in faces)
                            {
                                List<object> fl = f as List<object>;
                                if (fl == null) continue;
                                int[] idx = new int[fl.Count];
                                for (int i = 0; i < fl.Count; i++) idx[i] = fl[i] is double ? (int)(double)fl[i] : -1;
                                fv.Add(idx);
                            }
                            try { return new List<Geom> { Wrap(Solid.Polyhedron(pv, fv)) }; }
                            catch (ArgumentException e) { throw new ScadException(e.Message, c.Line); }
                        }
                    case "square":
                        {
                            Dictionary<string, object> a = Only(Bind(c.Args, new[] { "size", "center" }, env, local), c, "size center");
                            object size;
                            if (!a.TryGetValue("size", out size)) size = 1.0;
                            Vec3 v = V3(size, 1, c.Line, "square size");
                            return new List<Geom> { Wrap(Shape2D.Square(v.X, v.Y, Truthy(Get(a, "center")))) };
                        }
                    case "circle":
                        {
                            Dictionary<string, object> a = Only(Bind(c.Args, new[] { "r" }, env, local), c, "r d", "radius", "r", "diameter", "d");
                            double r = a.ContainsKey("d") ? Num(a, "d", 2) / 2 : Num(a, "r", 1);
                            if (r <= 0) return new List<Geom>();
                            return new List<Geom> { Wrap(new Shape2D(new List<List<Vec2>> { Shape2D.CirclePoints(r, Frags(local, r)) })) };
                        }
                    case "polygon":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "points", "paths", "convexity" }, env, local);
                            List<object> pts = Get(a, "points") as List<object>;
                            if (pts == null) throw new ScadException("polygon needs points", c.Line);
                            List<Vec2> pv = new List<Vec2>();
                            foreach (object p in pts) { Vec3 q = V3(p, 0, c.Line, "polygon point"); pv.Add(new Vec2(q.X, q.Y)); }
                            List<int[]> paths = null;
                            List<object> pl = Get(a, "paths") as List<object>;
                            if (pl != null)
                            {
                                paths = new List<int[]>();
                                foreach (object path in pl)
                                {
                                    List<object> l = path as List<object>;
                                    if (l == null) continue;
                                    int[] idx = new int[l.Count];
                                    for (int i = 0; i < l.Count; i++) idx[i] = l[i] is double ? (int)(double)l[i] : -1;
                                    paths.Add(idx);
                                }
                            }
                            try { return new List<Geom> { Wrap(Shape2D.Polygon(pv, paths)) }; }
                            catch (ArgumentException e) { throw new ScadException(e.Message, c.Line); }
                        }
                    case "text":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "text", "size", "font", "halign", "valign", "spacing", "direction", "language", "script" }, env, local);
                            string text = Get(a, "text") == null ? "" : Str(Get(a, "text"));
                            return new List<Geom> { Wrap(Shape2D.Text(text, Num(a, "size", 10), Get(a, "font") as string, Get(a, "halign") as string ?? "left", Get(a, "valign") as string ?? "baseline", Num(a, "spacing", 1))) };
                        }
                    case "translate":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "v" }, env, local);
                            Vec3 v = V3(Get(a, "v"), 0, c.Line, "translate");
                            Mat4 m = Mat4.Translate(v.X, v.Y, v.Z);
                            List<Geom> kids = Children(c, env, local);
                            if (Math.Abs(v.Z) > 0.005 && kids.Exists(delegate(Geom g) { return g.P != null && !g.P.IsEmpty; })) Warn("a flat shape has no height, so moving it by z " + NumStr(v.Z) + " does nothing; move what linear_extrude makes of it instead", LineOf(c.Line, env));
                            return Transform(kids, m);
                        }
                    case "rotate":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "a", "v" }, env, local);
                            object av = Get(a, "a");
                            Mat4 m;
                            if (av is List<object>) { Vec3 r = V3(av, 0, c.Line, "rotate"); m = Mat4.Rotate(r.X, r.Y, r.Z); }
                            else
                            {
                                double ang = av is double ? (double)av : 0;
                                object axis = Get(a, "v");
                                m = axis == null ? Mat4.RotateZ(ang) : Mat4.Rotate(ang, V3(axis, 0, c.Line, "rotate axis"));
                            }
                            return Transform(Children(c, env, local), m);
                        }
                    case "scale":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "v" }, env, local);
                            Vec3 v = V3(Get(a, "v"), 1, c.Line, "scale");
                            return Transform(Children(c, env, local), Mat4.Scale(v.X, v.Y, v.Z));
                        }
                    case "mirror":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "v" }, env, local);
                            Vec3 v = V3(Get(a, "v") ?? new List<object> { 1.0, 0.0, 0.0 }, 0, c.Line, "mirror");
                            return Transform(Children(c, env, local), Mat4.Mirror(v));
                        }
                    case "multmatrix":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "m" }, env, local);
                            List<object> rows = Get(a, "m") as List<object>;
                            double[] mv = { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0 };
                            if (rows != null)
                                for (int i = 0; i < 3 && i < rows.Count; i++)
                                {
                                    List<object> row = rows[i] as List<object>;
                                    if (row == null) continue;
                                    for (int j = 0; j < 4 && j < row.Count; j++) if (row[j] is double) mv[i * 4 + j] = (double)row[j];
                                }
                            return Transform(Children(c, env, local), new Mat4(mv));
                        }
                    case "resize":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "newsize", "auto" }, env, local);
                            Vec3 ns = V3(Get(a, "newsize"), 0, c.Line, "resize");
                            object autoV = Get(a, "auto");
                            List<Geom> ch = Children(c, env, local);
                            Solid s; Shape2D p;
                            Combine(ch, out s, out p);
                            Vec3 size = s != null ? s.Bounds.Size : p != null ? new Vec3(p.Max.X - p.Min.X, p.Max.Y - p.Min.Y, 0) : new Vec3(0, 0, 0);
                            double[] k = { 1, 1, 1 };
                            double[] want = { ns.X, ns.Y, ns.Z }, have = { size.X, size.Y, size.Z };
                            double known = 0;
                            for (int i = 0; i < 3; i++) if (want[i] > 0 && have[i] > 0) { k[i] = want[i] / have[i]; if (known == 0) known = k[i]; }
                            for (int i = 0; i < 3; i++)
                            {
                                bool au = autoV is List<object> ? i < ((List<object>)autoV).Count && Truthy(((List<object>)autoV)[i]) : Truthy(autoV);
                                if (want[i] <= 0 && au && known != 0) k[i] = known;
                            }
                            return Transform(new List<Geom> { new Geom { S = s, P = p } }, Mat4.Scale(k[0], k[1], k[2]));
                        }
                    case "color":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "c", "alpha" }, env, local);
                            int argb = ColorOf(Get(a, "c"), Num(a, "alpha", 1));
                            return Map(Children(c, env, local), delegate(Solid s) { return s.Color(argb); }, delegate(Shape2D p) { return p; });
                        }
                    case "offset":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "r" }, env, local);
                            List<Geom> ch = Children(c, env, local);
                            Solid s; Shape2D p;
                            Combine(ch, out s, out p);
                            if (p == null) { if (s != null) Warn("offset works on 2D shapes only", c.Line); return new List<Geom>(); }
                            if (a.ContainsKey("delta")) return new List<Geom> { Wrap(p.OffsetDelta(Num(a, "delta", 0), Truthy(Get(a, "chamfer")))) };
                            double r = Num(a, "r", 0);
                            return new List<Geom> { Wrap(p.Offset(r, Frags(local, Math.Abs(r)))) };
                        }
                    case "hull":
                        {
                            Bind(c.Args, new string[0], env, local);
                            List<Geom> ch = Children(c, env, local);
                            List<Solid> ss = new List<Solid>();
                            List<Shape2D> ps = new List<Shape2D>();
                            foreach (Geom g in ch) { if (g.S != null) ss.Add(g.S); if (g.P != null) ps.Add(g.P); }
                            List<Geom> r = new List<Geom>();
                            if (ss.Count > 0) r.Add(Wrap(Hull3D.Of(ss.ToArray())));
                            if (ps.Count > 0) r.Add(Wrap(Shape2D.Hull(ps.ToArray())));
                            return r;
                        }
                    case "minkowski":
                        {
                            Bind(c.Args, new string[0], env, local);
                            List<Geom> ch = Block(c.Children, new ScadEnv(env, local), true);
                            Solid s = null;
                            Shape2D p = null;
                            foreach (Geom g in ch)
                            {
                                try
                                {
                                    if (g.S != null) s = s == null ? g.S : Hull3D.Minkowski(s, g.S);
                                    if (g.P != null) p = p == null ? g.P : p.Minkowski(g.P);
                                }
                                catch (ArgumentException e) { throw new ScadException(e.Message, c.Line); }
                            }
                            return new List<Geom> { new Geom { S = s, P = p } };
                        }
                    case "linear_extrude":
                        {
                            Dictionary<string, object> a = Only(Bind(c.Args, new[] { "height", "center", "convexity", "twist", "slices", "scale" }, env, local), c, "height center convexity twist slices scale", "h", "height", "l", "height", "length", "height");
                            List<Geom> ch = Children(c, env, local);
                            Solid s; Shape2D p;
                            Combine(ch, out s, out p);
                            if (p == null) { Warn("linear_extrude needs a 2D shape inside it", c.Line); return new List<Geom>(); }
                            double h = Num(a, "height", 100);
                            object sc = Get(a, "scale");
                            double sx = 1, sy = 1;
                            if (sc is double) sx = sy = (double)sc;
                            else if (sc is List<object>) { Vec3 v = V3(sc, 1, c.Line, "scale"); sx = v.X; sy = v.Y; }
                            double twist = Num(a, "twist", 0);
                            int slices = (int)Num(a, "slices", 0);
                            if (slices <= 0 && twist != 0)
                            {
                                double maxR = 0;
                                foreach (List<Vec2> ring in p.Rings) foreach (Vec2 q in ring) maxR = Math.Max(maxR, q.Length);
                                slices = Math.Max(1, (int)Math.Ceiling(Frags(local, maxR) * Math.Abs(twist) / 360));
                            }
                            return new List<Geom> { Wrap(p.Extrude(h, Truthy(Get(a, "center")), twist, slices, sx, sy)) };
                        }
                    case "rotate_extrude":
                        {
                            Dictionary<string, object> a = Only(Bind(c.Args, new[] { "angle", "convexity" }, env, local), c, "angle convexity", "a", "angle");
                            List<Geom> ch = Children(c, env, local);
                            Solid s; Shape2D p;
                            Combine(ch, out s, out p);
                            if (p == null) { Warn("rotate_extrude needs a 2D shape inside it", c.Line); return new List<Geom>(); }
                            double maxX = 0;
                            foreach (List<Vec2> ring in p.Rings) foreach (Vec2 q in ring) maxX = Math.Max(maxX, q.X);
                            try { return new List<Geom> { Wrap(p.Revolve(Num(a, "angle", 360), Frags(local, maxX))) }; }
                            catch (ArgumentException e) { throw new ScadException(e.Message, c.Line); }
                        }
                    case "projection":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "cut" }, env, local);
                            List<Geom> ch = Children(c, env, local);
                            Solid s; Shape2D p;
                            Combine(ch, out s, out p);
                            if (s == null) return new List<Geom>();
                            return new List<Geom> { Wrap(Shape2D.Project(s, Truthy(Get(a, "cut")))) };
                        }
                    case "import":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "file", "convexity" }, env, local);
                            string file = Get(a, "file") as string;
                            if (string.IsNullOrEmpty(file)) throw new ScadException("import needs a file", c.Line);
                            string full = Locate(file, c.Line);
                            if (!File.Exists(full)) throw new ScadException("import: " + file + " isn't there", c.Line);
                            try { return new List<Geom> { Wrap(Solid.Load(full)) }; }
                            catch (Exception e) { throw new ScadException("import: " + e.Message, c.Line); }
                        }
                    case "children":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "index" }, env, local);
                            ScadEnv owner = env.ChildrenOwner();
                            if (owner == null) return new List<Geom>();
                            List<SStmt> kids = owner.Children;
                            List<int> pick = new List<int>();
                            object idx = Get(a, "index");
                            if (idx == null) for (int i = 0; i < kids.Count; i++) pick.Add(i);
                            else foreach (object x in Iterate(idx, c.Line)) if (x is double) pick.Add((int)(double)x);
                            List<Geom> r = new List<Geom>();
                            foreach (int i in pick)
                            {
                                if (i < 0 || i >= kids.Count) continue;
                                if (kids[i] is SAssign || kids[i] is SModuleDef || kids[i] is SFuncDef) continue;
                                r.AddRange(Instance(kids[i], new ScadEnv(owner.ChildEnv, env)));
                            }
                            return r;
                        }
                    case "echo":
                        {
                            result.Echo.Add("ECHO: " + EchoText(c.Args, env));
                            return Children(c, env, local);
                        }
                    case "assert":
                        {
                            DoAssert(c.Args, env, c.Line);
                            return Children(c, env, local);
                        }
                    case "surface":
                        throw new ScadException("surface() isn't supported; build the shape from polyhedron or extrusions instead", c.Line);
                    case "cuboid":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "size", "p1", "p2" }, env, local);
                            Vec3 size;
                            Vec3 anchor = new Vec3(0, 0, 0);
                            object p1 = Get(a, "p1"), p2 = Get(a, "p2");
                            if (p1 != null && p2 != null)
                            {
                                Vec3 u = V3(p1, 0, c.Line, "p1"), w = V3(p2, 0, c.Line, "p2");
                                size = new Vec3(Math.Abs(w.X - u.X), Math.Abs(w.Y - u.Y), Math.Abs(w.Z - u.Z));
                                placed = Frame.Box(size);
                                placed.Of = c;
                                placed.At = Mat4.Translate((u.X + w.X) / 2, (u.Y + w.Y) / 2, (u.Z + w.Z) / 2);
                                return new List<Geom> { Wrap(Shaped(a, size, c.Line, local).Transform(placed.At)) };
                            }
                            object sz;
                            if (!a.TryGetValue("size", out sz)) sz = 1.0;
                            size = V3(sz, 1, c.Line, "cuboid size");
                            if (size.X <= 0 || size.Y <= 0 || size.Z <= 0) { Warn("cuboid size must be above 0 in every direction", c.Line); return new List<Geom>(); }
                            object center = Get(a, "center");
                            if (center != null && !Truthy(center)) anchor = new Vec3(-1, -1, -1);
                            return new List<Geom> { Wrap(Place(Shaped(a, size, c.Line, local), size, a, anchor, c.Line)) };
                        }
                    case "cyl":
                    case "xcyl":
                    case "ycyl":
                    case "zcyl":
                        {
                            Dictionary<string, object> a = Bind(c.Args, n == "cyl" ? new[] { "h", "r", "center" } : new[] { "h", "r" }, env, local);
                            double h = a.ContainsKey("h") ? Num(a, "h", 1) : a.ContainsKey("l") ? Num(a, "l", 1) : a.ContainsKey("length") ? Num(a, "length", 1) : Num(a, "height", 1);
                            double r = a.ContainsKey("d") ? Num(a, "d", 2) / 2 : Num(a, "r", 1);
                            double r1 = a.ContainsKey("d1") ? Num(a, "d1", 2) / 2 : a.ContainsKey("r1") ? Num(a, "r1", r) : r;
                            double r2 = a.ContainsKey("d2") ? Num(a, "d2", 2) / 2 : a.ContainsKey("r2") ? Num(a, "r2", r) : r;
                            if (h <= 0 || (r1 <= 0 && r2 <= 0)) { Warn(n + " needs a height and a radius above 0", c.Line); return new List<Geom>(); }
                            double rd = Num(a, "rounding", 0), ch = Num(a, "chamfer", 0);
                            double rd1 = a.ContainsKey("rounding1") ? Num(a, "rounding1", 0) : rd, rd2 = a.ContainsKey("rounding2") ? Num(a, "rounding2", 0) : rd;
                            double ch1 = a.ContainsKey("chamfer1") ? Num(a, "chamfer1", 0) : ch, ch2 = a.ContainsKey("chamfer2") ? Num(a, "chamfer2", 0) : ch;
                            int fr = Frags(local, Math.Max(r1, r2));
                            Solid body;
                            if (Get(a, "texture") != null)
                            {
                                double low = Math.Max(r1, 0.01), high = Math.Max(r2, 0.01), up = Num(a, "tex_depth", 1);
                                List<double> stops = new List<double>();
                                foreach (double e in new[] { rd1, ch1 }) for (int i = 1; e > 0 && i <= 8; i++) stops.Add(e * (1 - Math.Cos(i * Math.PI / 16)));
                                foreach (double e in new[] { rd2, ch2 }) for (int i = 1; e > 0 && i <= 8; i++) stops.Add(h - e * (1 - Math.Cos(i * Math.PI / 16)));
                                Func<double, double> most = delegate(double z)
                                {
                                    double top = h - z, m = up;
                                    if (rd1 > 0 && z < rd1) m = Math.Min(m, up - rd1 + Math.Sqrt(Math.Max(0, rd1 * rd1 - (rd1 - z) * (rd1 - z))));
                                    if (rd2 > 0 && top < rd2) m = Math.Min(m, up - rd2 + Math.Sqrt(Math.Max(0, rd2 * rd2 - (rd2 - top) * (rd2 - top))));
                                    if (ch1 > 0 && z < ch1) m = Math.Min(m, up - ch1 + z);
                                    if (ch2 > 0 && top < ch2) m = Math.Min(m, up - ch2 + top);
                                    return m;
                                };
                                body = TexturedShape(Shape2D.Circle(low, Math.Max(48, fr)), h, a, 0, delegate(double f) { return 1 + (high / low - 1) * f; }, c.Line, most, stops).Translate(0, 0, -h / 2);
                            }
                            else
                                try { body = RoundShapes.Cyl(h, Math.Max(r1, 0), Math.Max(r2, 0), rd1, rd2, ch1, ch2, fr); }
                                catch (ArgumentException e) { throw new ScadException(e.Message, c.Line); }
                            object center = Get(a, "center");
                            Vec3 anchor = center != null && !Truthy(center) ? new Vec3(0, 0, -1) : new Vec3(0, 0, 0);
                            double rr = Math.Max(r1, r2);
                            Vec3 size = new Vec3(rr * 2, rr * 2, h);
                            if (n == "xcyl") { body = body.Rotate(0, 90, 0); size = new Vec3(h, rr * 2, rr * 2); }
                            else if (n == "ycyl") { body = body.Rotate(-90, 0, 0); size = new Vec3(rr * 2, h, rr * 2); }
                            return new List<Geom> { Wrap(Place(body, size, a, anchor, c.Line, Frame.Round(Math.Max(r1, 0), Math.Max(r2, 0), h, n == "xcyl" ? 0 : n == "ycyl" ? 1 : 2))) };
                        }
                    case "tube":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "h", "or", "ir", "center", "od", "id", "wall" }, env, local);
                            double h = a.ContainsKey("h") ? Num(a, "h", 1) : a.ContainsKey("l") ? Num(a, "l", 1) : a.ContainsKey("length") ? Num(a, "length", 1) : Num(a, "height", 1);
                            double wall = Num(a, "wall", 0);
                            double or1 = TubeR(a, "or", "od", "1"), or2 = TubeR(a, "or", "od", "2"), ir1 = TubeR(a, "ir", "id", "1"), ir2 = TubeR(a, "ir", "id", "2");
                            if (or1 <= 0 && ir1 > 0 && wall > 0) or1 = ir1 + wall;
                            if (or2 <= 0 && ir2 > 0 && wall > 0) or2 = ir2 + wall;
                            if (ir1 <= 0 && or1 > 0 && wall > 0) ir1 = or1 - wall;
                            if (ir2 <= 0 && or2 > 0 && wall > 0) ir2 = or2 - wall;
                            if (or2 <= 0) or2 = or1;
                            if (ir2 <= 0) ir2 = ir1;
                            if (h <= 0 || or1 <= 0 || or2 <= 0) { Warn("tube needs a height and an outer size above 0", c.Line); return new List<Geom>(); }
                            if (ir1 >= or1 || ir2 >= or2) throw new ScadException("tube's inner size must be smaller than its outer size", c.Line);
                            int fr = Frags(local, Math.Max(or1, or2));
                            Solid body = Solid.Cylinder(h, or1, or2, true, fr);
                            if (ir1 > 0 || ir2 > 0) body = Solid.Difference(body, Solid.Cylinder(h + 0.02, Math.Max(ir1, 0) + (Math.Max(ir1, 0) - Math.Max(ir2, 0)) * 0.01 / h, Math.Max(ir2, 0) - (Math.Max(ir1, 0) - Math.Max(ir2, 0)) * 0.01 / h, true, fr));
                            object center = Get(a, "center");
                            Vec3 anchor = center != null && !Truthy(center) ? new Vec3(0, 0, -1) : new Vec3(0, 0, 0);
                            double rr = Math.Max(or1, or2);
                            return new List<Geom> { Wrap(Place(body, new Vec3(rr * 2, rr * 2, h), a, anchor, c.Line, Frame.Round(or1, or2, h))) };
                        }
                    case "prismoid":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "size1", "size2", "h" }, env, local);
                            Vec3 s1 = V3(Get(a, "size1") ?? (object)1.0, 0, c.Line, "size1");
                            Vec3 s2 = V3(Get(a, "size2") ?? Get(a, "size1") ?? (object)1.0, 0, c.Line, "size2");
                            double h = a.ContainsKey("h") ? Num(a, "h", 1) : a.ContainsKey("l") ? Num(a, "l", 1) : Num(a, "height", 1);
                            Vec3 shift = Get(a, "shift") != null ? V3(Get(a, "shift"), 0, c.Line, "shift") : new Vec3(0, 0, 0);
                            double rd = Num(a, "rounding", 0), ch = Num(a, "chamfer", 0);
                            if (h <= 0 || s1.X <= 0 || s1.Y <= 0) { Warn("prismoid needs size1 and a height above 0", c.Line); return new List<Geom>(); }
                            Solid body = RoundShapes.Prismoid(s1.X, s1.Y, Math.Max(0, s2.X), Math.Max(0, s2.Y), h, shift.X, shift.Y, rd > 0 ? rd : ch, rd <= 0 && ch > 0, Frags(local, Math.Max(rd, ch)));
                            Vec3 anchor = new Vec3(0, 0, -1);
                            return new List<Geom> { Wrap(Place(body.Translate(0, 0, 0), new Vec3(Math.Max(s1.X, s2.X), Math.Max(s1.Y, s2.Y), h), a, anchor, c.Line, Frame.Taper(s1.X, s1.Y, Math.Max(0, s2.X), Math.Max(0, s2.Y), h, shift.X, shift.Y))) };
                        }
                    case "rect":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "size", "rounding", "chamfer" }, env, local);
                            return new List<Geom> { Wrap(Shape2D.Polygon(RectPath(a, local, c.Line))) };
                        }
                    case "round2d":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "r" }, env, local);
                            List<Geom> ch = Children(c, env, local);
                            Solid s; Shape2D p;
                            Combine(ch, out s, out p);
                            if (p == null) { Warn("round2d works on 2D shapes only", c.Line); return new List<Geom>(); }
                            double r = Num(a, "r", 0);
                            double outer = a.ContainsKey("or") ? Num(a, "or", 0) : r, inner = a.ContainsKey("ir") ? Num(a, "ir", 0) : r;
                            Shape2D soft = RoundShapes.Round2D(p, outer, inner, Frags(local, Math.Max(outer, inner)));
                            if (soft.IsEmpty && !p.IsEmpty) Gone(p, "round2d(" + (outer == inner ? "r" : "or") + "=" + NumStr(outer) + ")", c.Line);
                            return new List<Geom> { Wrap(soft) };
                        }
                    case "part":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "name", "print" }, env, local);
                            object nv = Get(a, "name"), pv = Get(a, "print"), of = Get(a, "of") ?? Get(a, "material"), buy = Get(a, "bought") ?? Get(a, "buy");
                            List<string> odd = new List<string>();
                            foreach (string k in a.Keys) if (Array.IndexOf(PartWords, k) < 0) { odd.Add(k); Get(a, k); }
                            if (odd.Count > 0) Warn("part() takes name, print, bed, filament, of, bought, soft, walls, infill, layer, supports and brim, so " + string.Join(" and ", odd.ToArray()) + (odd.Count > 1 ? " were" : " was") + " left out" + (odd.Contains("printer") ? ": the printer is named in the call, beside path" : ""), c.Line);
                            string name = nv == null ? "part " + (result.Parts.Count + 1) : nv as string ?? Str(nv);
                            int id = result.Parts.IndexOf(name);
                            if (id < 0) { result.Parts.Add(name); id = result.Parts.Count - 1; }
                            bool ghost = pv != null && !Truthy(pv);
                            if (ghost && !result.Ghosts.Contains(name)) result.Ghosts.Add(name);
                            if (of != null) result.Of[name] = of as string ?? Str(of);
                            object fil = Get(a, "filament");
                            if (fil != null) result.Filaments[name] = fil as string ?? Str(fil);
                            Dictionary<string, object> how = new Dictionary<string, object>();
                            foreach (string k in new[] { "walls", "infill", "layer", "supports", "brim" }) { object v = Get(a, k); if (v != null) how[k] = v; }
                            List<object> pairs = Get(a, "print_settings") as List<object>;
                            if (pairs != null) foreach (object o in pairs) { List<object> pair = o as List<object>; if (pair != null && pair.Count == 2 && pair[0] is string) how[(string)pair[0]] = pair[1]; }
                            if (how.Count > 0) result.Prints[name] = how;
                            object down = Get(a, "bed");
                            if (down != null) result.Beds[name] = SideOf(down, c.Line);
                            if (buy is string || buy != null && Truthy(buy)) result.Bought[name] = buy as string ?? "";
                            object gives = Get(a, "soft");
                            if (gives != null ? Truthy(gives) : Yielding.IsMatch(name.Replace('_', ' ')) || of is string && Yielding.IsMatch((string)of) || fil is string && Yielding.IsMatch((string)fil) || buy is string && Yielding.IsMatch((string)buy)) result.Soft.Add(name);
                            Plastic usual = Solid.Shades;
                            if (fil != null && Solid.Dyes != null) Solid.Shades = Plastic.Of(result.Filaments[name]);
                            List<Geom> ch;
                            try { ch = Children(c, env, local); }
                            finally { Solid.Shades = usual; }
                            List<Geom> res = new List<Geom>();
                            foreach (Geom g in ch) res.Add(g.S != null ? new Geom { S = g.S.Tagged(id + 1, ghost), Tag = g.Tag } : g);
                            return res;
                        }
                    case "rounding_edge_mask":
                    case "fillet":
                    case "chamfer_edge_mask":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "l", c.Name == "chamfer_edge_mask" ? "chamfer" : "r" }, env, local);
                            double l = a.ContainsKey("l") ? Num(a, "l", 1) : a.ContainsKey("h") ? Num(a, "h", 1) : a.ContainsKey("length") ? Num(a, "length", 1) : Num(a, "height", 1);
                            Solid m;
                            double w;
                            if (c.Name == "chamfer_edge_mask")
                            {
                                w = Num(a, "chamfer", 1);
                                m = Masks.ChamferEdge(l, w);
                            }
                            else
                            {
                                double r = a.ContainsKey("d") ? Num(a, "d", 2) / 2 : Num(a, "r", 1);
                                double r1 = a.ContainsKey("d1") ? Num(a, "d1", 0) / 2 : Num(a, "r1", r), r2 = a.ContainsKey("d2") ? Num(a, "d2", 0) / 2 : Num(a, "r2", r1);
                                if (Math.Abs(Num(a, "ang", 90) - 90) > 1e-6) Warn(c.Name + " rounds 90 degree edges only; ang is ignored", c.Line);
                                w = Math.Max(r1, r2);
                                m = Masks.Edge(l, r1, r2, Num(a, "excess", c.Name == "fillet" ? 0.01 : 0.1), Frags(local, w));
                            }
                            return new List<Geom> { Wrap(Place(m, new Vec3(2 * w, 2 * w, l), a, new Vec3(0, 0, 0), c.Line)) };
                        }
                    case "rounding_corner_mask":
                    case "chamfer_corner_mask":
                        {
                            bool ch = c.Name == "chamfer_corner_mask";
                            Dictionary<string, object> a = Bind(c.Args, new[] { ch ? "chamfer" : "r" }, env, local);
                            double r = ch ? Num(a, "chamfer", 1) : a.ContainsKey("d") ? Num(a, "d", 2) / 2 : Num(a, "r", 1);
                            Solid m = ch ? Masks.ChamferCorner(r) : Masks.Corner(r, Num(a, "excess", 0.1), Frags(local, r));
                            return new List<Geom> { Wrap(Place(m, new Vec3(2 * r, 2 * r, 2 * r), a, new Vec3(0, 0, 0), c.Line)) };
                        }
                    case "rounding_cylinder_mask":
                    case "rounding_hole_mask":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "r", "rounding" }, env, local);
                            double r = a.ContainsKey("d") ? Num(a, "d", 2) / 2 : Num(a, "r", 1), rounding = Num(a, "rounding", 1);
                            Solid m = Masks.CylinderEnd(r, rounding, Num(a, "excess", 0.1), c.Name == "rounding_hole_mask", Frags(local, r + rounding));
                            return new List<Geom> { Wrap(Place(m, new Vec3(2 * (r + rounding), 2 * (r + rounding), 0), a, new Vec3(0, 0, 0), c.Line)) };
                        }
                    case "stretch":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "by", "at", "center" }, env, local);
                            List<Geom> ch = Children(c, env, local);
                            List<object> by = Get(a, "by") as List<object>, at = Get(a, "at") as List<object>;
                            if (by == null || by.Count != 3 || !by.TrueForAll(delegate(object o) { return o is double; })) throw new ScadException("stretch needs how much longer in x, y and z, like stretch([20, 0, 0], at=0)", c.Line);
                            if (at != null && (at.Count != 3 || !at.TrueForAll(delegate(object o) { return o is double; }))) throw new ScadException("stretch: at is the place of the cut, a number or [x, y, z]", c.Line);
                            Solid s; Shape2D p;
                            Combine(ch, out s, out p);
                            if (s == null) { if (p != null) Warn("stretch works on 3D shapes; for a 2D shape use scale or draw it longer", c.Line); return ch; }
                            for (int d = 0; d < 3; d++)
                            {
                                double longer = (double)by[d];
                                if (longer == 0) continue;
                                Box3 b = s.Bounds;
                                double lo = d == 0 ? b.Min.X : d == 1 ? b.Min.Y : b.Min.Z, hi = d == 0 ? b.Max.X : d == 1 ? b.Max.Y : b.Max.Z, cut = at != null ? (double)at[d] : Get(a, "at") is double ? (double)Get(a, "at") : (lo + hi) / 2;
                                if (cut <= lo || cut >= hi) { Warn("stretch: the cut at " + "xyz"[d] + "=" + ModelCheck.Mm(cut) + " misses the shape, which goes from " + ModelCheck.Mm(lo) + " to " + ModelCheck.Mm(hi) + "; nothing was stretched that way", c.Line); continue; }
                                if (-longer >= hi - lo) { Warn("stretch: " + ModelCheck.Mm(-longer) + " mm is more than the shape is long", c.Line); continue; }
                                s = s.Stretch(d, cut, longer, Truthy(Get(a, "center")));
                            }
                            return new List<Geom> { Wrap(s) };
                        }
                    case "smooth":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "r", "bottom" }, env, local);
                            double r = a.ContainsKey("d") ? Num(a, "d", 0) / 2 : Num(a, "r", 0);
                            List<Geom> ch = Children(c, env, local);
                            if (r <= 0) { Warn("smooth needs a radius above 0, like smooth(2)", c.Line); return ch; }
                            Solid s; Shape2D p;
                            Combine(ch, out s, out p);
                            List<Geom> res = new List<Geom>();
                            if (p != null) res.Add(Wrap(RoundShapes.Round2D(p, r, r, Frags(local, r))));
                            if (s != null)
                            {
                                string warning;
                                Solid done = Smooth3D.Run(s, r, Get(a, "bottom") == null || Truthy(Get(a, "bottom")), out warning);
                                if (warning != null) Warn(warning, c.Line);
                                res.Add(Wrap(done));
                            }
                            return res;
                        }
                    case "offset_sweep":
                    case "rounded_extrude":
                        {
                            Dictionary<string, object> a = Bind(c.Args, new[] { "path", "height" }, env, local);
                            Shape2D shape = Region(Get(a, "path"), c.Line);
                            if (shape == null)
                            {
                                Solid s; Shape2D p;
                                Combine(Children(c, env, local), out s, out p);
                                shape = p;
                            }
                            if (shape == null || shape.IsEmpty) { Warn(n + " needs a 2D path or a 2D shape inside it", c.Line); return new List<Geom>(); }
                            double h = a.ContainsKey("height") ? Num(a, "height", 1) : a.ContainsKey("h") ? Num(a, "h", 1) : Num(a, "l", 1);
                            RoundShapes.Edge bottom = EdgeOf(Get(a, "bottom")), top = EdgeOf(Get(a, "top"));
                            if (a.ContainsKey("r") || a.ContainsKey("rounding")) { double rr = a.ContainsKey("r") ? Num(a, "r", 0) : Num(a, "rounding", 0); if (top.Kind == "") { top.Kind = "circle"; top.Size = rr; } }
                            if (a.ContainsKey("r_bottom")) { bottom.Kind = "circle"; bottom.Size = Num(a, "r_bottom", 0); }
                            Solid body;
                            bool stepped = false;
                            try { body = RoundShapes.OffsetSweep(shape, h, bottom, top, Frags(local, Math.Max(Math.Abs(top.Size), Math.Abs(bottom.Size))), out stepped); }
                            catch (ArgumentException e) { throw new ScadException(e.Message, c.Line); }
                            if (stepped) Warn(n + ": the edge rounding is wider than the narrowest part of the outline, so it is only stepped there; use a smaller r", c.Line);
                            if (Truthy(Get(a, "center"))) body = body.Translate(0, 0, -h / 2);
                            return new List<Geom> { Wrap(body) };
                        }
                    default:
                        List<Geom> more = Attach(n, c, env, local) ?? More(n, c, env, local);
                        if (more != null) return more;
                        throw new ScadException("unknown module " + n + "()" + Suggest(n, env), c.Line);
                }
        }

        List<Geom> UserModule(SModuleDef ud, ScadEnv home, SCall c, ScadEnv env)
        {
            ScadEnv e = new ScadEnv(home, env);
            string[] names = new string[ud.Params.Count];
            for (int i = 0; i < names.Length; i++) names[i] = ud.Params[i].Name;
            Dictionary<string, object> a = Bind(c.Args, names, env, e);
            foreach (SParam p in ud.Params)
            {
                object v;
                if (a.TryGetValue(p.Name, out v)) e.Vars[p.Name] = v;
                else e.Vars[p.Name] = p.Default == null ? null : Eval(p.Default, e);
            }
            foreach (KeyValuePair<string, object> kv in a)
                if (!e.Vars.ContainsKey(kv.Key)) Warn("module " + ud.Name + " has no parameter " + kv.Key, c.Line);
            e.Children = c.Children;
            e.ChildEnv = env;
            e.Called = Math.Max(1, c.Line);
            int count = 0;
            foreach (SStmt s in c.Children) if (!(s is SAssign || s is SModuleDef || s is SFuncDef)) count++;
            e.Vars["$children"] = (double)count;
            return Block(ud.Body, e);
        }

        Geom Boolean(List<Geom> ch, bool diff, int line)
        {
            if (ch.Count == 0) return new Geom();
            Geom first = ch[0];
            for (int i = 0; i < (diff ? 1 : ch.Count); i++)
                if (ch[i].S == null && ch[i].P == null)
                {
                    if (ch.Count > 1) Warn(diff ? "the first shape inside difference() is empty, so nothing is left to cut from" : "shape " + (i + 1) + " inside intersection() is empty, so nothing is left", line);
                    return new Geom();
                }
            Solid s = first.S;
            Shape2D p = first.P;
            List<Solid> cuts = new List<Solid>();
            List<Shape2D> pcuts = new List<Shape2D>();
            for (int i = 1; i < ch.Count; i++)
            {
                if (diff)
                {
                    if (ch[i].S != null) cuts.Add(ch[i].S);
                    if (ch[i].P != null) pcuts.Add(ch[i].P);
                }
                else
                {
                    if (s != null) s = ch[i].S == null ? null : s.Intersection(ch[i].S);
                    if (p != null) p = ch[i].P == null ? null : p.Intersection(ch[i].P);
                }
            }
            if (diff)
            {
                if (s != null && cuts.Count > 0) s = s.Difference(Solid.UnionAll(cuts));
                if (p != null && pcuts.Count > 0) p = p.Difference(Shape2D.UnionAll(pcuts));
                if (s != null && pcuts.Count > 0 && cuts.Count == 0) Warn("difference() subtracts a 2D shape from a 3D one, which does nothing; extrude the 2D shape first", line);
            }
            return new Geom { S = s, P = p };
        }

        List<Geom> Transform(List<Geom> g, Mat4 m)
        {
            return Map(g, delegate(Solid s) { return s.Transform(m); }, delegate(Shape2D p) { return p.Transform(m); });
        }

        int ColorOf(object c, double alpha)
        {
            int a = (int)Math.Round(Math.Max(0, Math.Min(1, alpha)) * 255);
            List<object> l = c as List<object>;
            if (l != null)
            {
                double[] v = { 0, 0, 0, alpha };
                for (int i = 0; i < 4 && i < l.Count; i++) if (l[i] is double) v[i] = (double)l[i];
                Func<double, int> b = delegate(double x) { return (int)Math.Round(Math.Max(0, Math.Min(1, x)) * 255); };
                return (b(v[3]) << 24) | (b(v[0]) << 16) | (b(v[1]) << 8) | b(v[2]);
            }
            string s = c as string;
            if (s != null)
            {
                int argb = Geo3Color.Parse(s);
                if (argb == 0) return 0;
                return (a << 24) | (argb & 0xffffff);
            }
            return 0;
        }

        void DoAssert(List<SArg> args, ScadEnv env, int line)
        {
            if (args.Count == 0) return;
            object v = Eval(args[0].Value, env);
            if (Truthy(v)) return;
            string msg = args.Count > 1 ? Str(Eval(args[1].Value, env)) : "assert failed";
            throw new ScadException("assertion failed: " + msg, line);
        }

        string EchoText(List<SArg> args, ScadEnv env)
        {
            StringBuilder sb = new StringBuilder();
            foreach (SArg a in args)
            {
                if (sb.Length > 0) sb.Append(", ");
                if (a.Name != null) sb.Append(a.Name).Append(" = ");
                sb.Append(Repr(Eval(a.Value, env)));
            }
            return sb.ToString();
        }

        static object Get(Dictionary<string, object> a, string k)
        {
            object v;
            return a.TryGetValue(k, out v) ? v : null;
        }

        internal static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool) return (bool)v;
            if (v is double) return (double)v != 0;
            if (v is string) return ((string)v).Length > 0;
            if (v is List<object>) return ((List<object>)v).Count > 0;
            return true;
        }

        internal static string NumStr(double d)
        {
            if (double.IsNaN(d)) return "nan";
            if (double.IsPositiveInfinity(d)) return "inf";
            if (double.IsNegativeInfinity(d)) return "-inf";
            if (d == Math.Floor(d) && Math.Abs(d) < 1e15) return ((long)d).ToString(CultureInfo.InvariantCulture);
            string s = d.ToString("G6", CultureInfo.InvariantCulture);
            if (s.Contains("E"))
            {
                int e = s.IndexOf('E');
                string mant = s.Substring(0, e), exp = s.Substring(e + 1);
                int ex = int.Parse(exp, CultureInfo.InvariantCulture);
                s = mant + "e" + (ex < 0 ? "-" : "+") + Math.Abs(ex).ToString("00", CultureInfo.InvariantCulture);
            }
            return s;
        }

        internal static string Str(object v)
        {
            if (v == null) return "undef";
            string s = v as string;
            if (s != null) return s;
            return Repr(v);
        }

        internal static string Repr(object v)
        {
            if (v == null) return "undef";
            if (v is bool) return (bool)v ? "true" : "false";
            if (v is double) return NumStr((double)v);
            string s = v as string;
            if (s != null) return "\"" + s + "\"";
            List<object> l = v as List<object>;
            if (l != null)
            {
                StringBuilder sb = new StringBuilder("[");
                for (int i = 0; i < l.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(Repr(l[i])); }
                return sb.Append("]").ToString();
            }
            ScadRange r = v as ScadRange;
            if (r != null) return "[" + NumStr(r.Start) + " : " + NumStr(r.Step) + " : " + NumStr(r.End) + "]";
            if (v is ScadFunc) return "function";
            return v.ToString();
        }

        object Eval(SExpr e, ScadEnv env)
        {
            Tick(e.Line);
            ENum n = e as ENum;
            if (n != null) return n.V;
            EVar va = e as EVar;
            if (va != null)
            {
                object v;
                if (env.TryGet(va.Name, out v)) return v;
                if (!va.Name.StartsWith("$")) Warn("unknown variable " + va.Name + " (treated as undef)", e.Line);
                return null;
            }
            EStr st = e as EStr;
            if (st != null) return st.V;
            EConst k = e as EConst;
            if (k != null) return k.V;
            EBin b = e as EBin;
            if (b != null) return Binary(b, env);
            EUn u = e as EUn;
            if (u != null)
            {
                object a = Eval(u.A, env);
                if (u.Op == "!") return !Truthy(a);
                return Neg(a);
            }
            ETern t = e as ETern;
            if (t != null) return Truthy(Eval(t.C, env)) ? Eval(t.A, env) : Eval(t.B, env);
            EVec vec = e as EVec;
            if (vec != null)
            {
                List<object> l = new List<object>(vec.Items.Count);
                foreach (SExpr it in vec.Items) Element(it, env, l);
                return l;
            }
            ERange rg = e as ERange;
            if (rg != null)
            {
                object s = Eval(rg.Start, env), en = Eval(rg.End, env), sp = rg.Step == null ? (object)1.0 : Eval(rg.Step, env);
                if (!(s is double) || !(en is double) || !(sp is double)) { Warn("a range needs numbers", e.Line); return null; }
                return new ScadRange { Start = (double)s, Step = (double)sp, End = (double)en };
            }
            ECall c = e as ECall;
            if (c != null) return CallFn(c, env);
            EIndex ix = e as EIndex;
            if (ix != null)
            {
                object a = Eval(ix.A, env), i = Eval(ix.I, env);
                if (!(i is double)) return null;
                int idx = (int)Math.Floor((double)i);
                List<object> l = a as List<object>;
                if (l != null) return idx >= 0 && idx < l.Count ? l[idx] : null;
                string s = a as string;
                if (s != null) return idx >= 0 && idx < s.Length ? s[idx].ToString() : null;
                ScadRange r = a as ScadRange;
                if (r != null) return idx == 0 ? r.Start : idx == 1 ? r.Step : idx == 2 ? (object)r.End : null;
                return null;
            }
            EMember mb = e as EMember;
            if (mb != null)
            {
                object a = Eval(mb.A, env);
                List<object> l = a as List<object>;
                int idx = mb.Name == "x" ? 0 : mb.Name == "y" ? 1 : mb.Name == "z" ? 2 : -1;
                if (l != null && idx >= 0 && idx < l.Count) return l[idx];
                return null;
            }
            ELet lt = e as ELet;
            if (lt != null)
            {
                ScadEnv le = new ScadEnv(env, null);
                foreach (SArg a in lt.Assigns) le.Vars[a.Name] = Eval(a.Value, le);
                return Eval(lt.Body, le);
            }
            EFunc fl = e as EFunc;
            if (fl != null) return new ScadFunc { Params = fl.Params, Body = fl.Body, Closure = env };
            EAssert ea = e as EAssert;
            if (ea != null)
            {
                if (ea.Echo) result.Echo.Add("ECHO: " + EchoText(ea.Args, env));
                else DoAssert(ea.Args, env, e.Line);
                return ea.Body == null ? null : Eval(ea.Body, env);
            }
            throw new ScadException("this kind of expression can only be used inside [ ]", e.Line);
        }

        void Element(SExpr it, ScadEnv env, List<object> output)
        {
            LFor lf = it as LFor;
            if (lf != null) { ListFor(lf.Iters, 0, new ScadEnv(env, null), lf.Body, output); return; }
            LForC lc = it as LForC;
            if (lc != null)
            {
                ScadEnv le = new ScadEnv(env, null);
                foreach (SArg a in lc.Init) le.Vars[a.Name] = Eval(a.Value, le);
                int guard = 0;
                while (Truthy(Eval(lc.Cond, le)))
                {
                    if (++guard > 1000000) throw new ScadException("a for loop in a list never ends", lc.Line);
                    Element(lc.Body, le, output);
                    ScadEnv next = new ScadEnv(env, null);
                    foreach (SArg a in lc.Update) next.Vars[a.Name] = Eval(a.Value, le);
                    foreach (KeyValuePair<string, object> kv in le.Vars) if (!next.Vars.ContainsKey(kv.Key)) next.Vars[kv.Key] = kv.Value;
                    le = next;
                }
                return;
            }
            LIf li = it as LIf;
            if (li != null)
            {
                if (Truthy(Eval(li.C, env))) Element(li.A, env, output);
                else if (li.B != null) Element(li.B, env, output);
                return;
            }
            LLet ll = it as LLet;
            if (ll != null)
            {
                ScadEnv le = new ScadEnv(env, null);
                foreach (SArg a in ll.Assigns) le.Vars[a.Name] = Eval(a.Value, le);
                Element(ll.Body, le, output);
                return;
            }
            LEach each = it as LEach;
            if (each != null)
            {
                object v = Eval(each.A, env);
                if (v is List<object> || v is ScadRange || v is string) foreach (object x in Iterate(v, it.Line)) output.Add(x);
                else output.Add(v);
                return;
            }
            output.Add(Eval(it, env));
        }

        void ListFor(List<SArg> iters, int k, ScadEnv env, SExpr body, List<object> output)
        {
            if (k == iters.Count) { Element(body, env, output); return; }
            SArg it = iters[k];
            object v = Eval(it.Value, env);
            foreach (object x in Iterate(v, it.Line))
            {
                ScadEnv e = new ScadEnv(env, null);
                e.Vars[it.Name ?? "_"] = x;
                ListFor(iters, k + 1, e, body, output);
            }
        }

        static object Neg(object a)
        {
            if (a is double) return -(double)a;
            List<object> l = a as List<object>;
            if (l != null)
            {
                List<object> r = new List<object>(l.Count);
                foreach (object x in l) r.Add(Neg(x));
                return r;
            }
            return null;
        }

        object Binary(EBin b, ScadEnv env)
        {
            if (b.Op == "&&") return Truthy(Eval(b.A, env)) && Truthy(Eval(b.B, env));
            if (b.Op == "||") return Truthy(Eval(b.A, env)) || Truthy(Eval(b.B, env));
            object x = Eval(b.A, env), y = Eval(b.B, env);
            switch (b.Op)
            {
                case "==": return Same(x, y);
                case "!=": return !Same(x, y);
                case "<": case "<=": case ">": case ">=":
                    {
                        int c;
                        if (x is double && y is double) c = ((double)x).CompareTo((double)y);
                        else if (x is string && y is string) c = string.CompareOrdinal((string)x, (string)y);
                        else if (x is bool && y is bool) c = ((bool)x).CompareTo((bool)y);
                        else return false;
                        return b.Op == "<" ? c < 0 : b.Op == "<=" ? c <= 0 : b.Op == ">" ? c > 0 : c >= 0;
                    }
            }
            return Arith(b.Op, x, y, b.Line);
        }

        internal static bool Same(object x, object y)
        {
            if (x == null || y == null) return x == null && y == null;
            if (x is double && y is double) return (double)x == (double)y;
            if (x is bool && y is bool) return (bool)x == (bool)y;
            if (x is string && y is string) return (string)x == (string)y;
            List<object> a = x as List<object>, b = y as List<object>;
            if (a != null && b != null)
            {
                if (a.Count != b.Count) return false;
                for (int i = 0; i < a.Count; i++) if (!Same(a[i], b[i])) return false;
                return true;
            }
            return false;
        }

        object Arith(string op, object x, object y, int line)
        {
            if (x is double && y is double)
            {
                double a = (double)x, c = (double)y;
                switch (op)
                {
                    case "+": return a + c;
                    case "-": return a - c;
                    case "*": return a * c;
                    case "/": return a / c;
                    case "%": return a - c * Math.Truncate(a / c);
                    case "^": return Math.Pow(a, c);
                }
            }
            List<object> lx = x as List<object>, ly = y as List<object>;
            if (lx != null && ly != null)
            {
                if (op == "+" || op == "-")
                {
                    int n = Math.Min(lx.Count, ly.Count);
                    List<object> r = new List<object>(n);
                    for (int i = 0; i < n; i++) r.Add(Arith(op, lx[i], ly[i], line));
                    return r;
                }
                if (op == "*")
                {
                    bool mx = lx.Count > 0 && lx[0] is List<object>, my = ly.Count > 0 && ly[0] is List<object>;
                    if (!mx && !my)
                    {
                        if (lx.Count != ly.Count) { Warn("multiplying vectors of different lengths", line); return null; }
                        double s = 0;
                        for (int i = 0; i < lx.Count; i++) { if (!(lx[i] is double) || !(ly[i] is double)) return null; s += (double)lx[i] * (double)ly[i]; }
                        return s;
                    }
                    if (mx && !my)
                    {
                        List<object> r = new List<object>();
                        foreach (object row in lx) r.Add(Arith("*", row, ly, line));
                        return r;
                    }
                    if (!mx && my)
                    {
                        int cols = ((List<object>)ly[0]).Count;
                        List<object> r = new List<object>();
                        for (int j = 0; j < cols; j++)
                        {
                            double s = 0;
                            for (int i = 0; i < lx.Count && i < ly.Count; i++)
                            {
                                List<object> row = ly[i] as List<object>;
                                if (row == null || j >= row.Count || !(row[j] is double) || !(lx[i] is double)) return null;
                                s += (double)lx[i] * (double)row[j];
                            }
                            r.Add(s);
                        }
                        return r;
                    }
                    List<object> res = new List<object>();
                    foreach (object row in lx) res.Add(Arith("*", row, ly, line));
                    return res;
                }
            }
            if (lx != null && y is double && (op == "*" || op == "/"))
            {
                List<object> r = new List<object>(lx.Count);
                foreach (object a in lx) r.Add(Arith(op, a, y, line));
                return r;
            }
            if (ly != null && x is double && op == "*")
            {
                List<object> r = new List<object>(ly.Count);
                foreach (object a in ly) r.Add(Arith(op, x, a, line));
                return r;
            }
            if (x != null && y != null) Warn("can't use " + op + " on " + Kind(x) + " and " + Kind(y), line);
            return null;
        }

        static string Kind(object v)
        {
            if (v is double) return "a number";
            if (v is bool) return "a boolean";
            if (v is string) return "a string";
            if (v is List<object>) return "a vector";
            if (v is ScadRange) return "a range";
            if (v is ScadFunc) return "a function";
            return "undef";
        }

        object CallFn(ECall c, ScadEnv env)
        {
            EVar name = c.Fn as EVar;
            if (++depth > 3000) throw new ScadException("functions call each other too deeply (endless recursion?)", c.Line);
            try
            {
                if (name != null)
                {
                    object fv;
                    if (env.TryGet(name.Name, out fv) && fv is ScadFunc) return Apply((ScadFunc)fv, c.Args, env, c.Line);
                    ScadEnv home;
                    SFuncDef fd = env.Func(name.Name, out home);
                    if (fd != null) return Apply(new ScadFunc { Params = fd.Params, Body = fd.Body, Closure = home }, c.Args, env, c.Line);
                    return Builtin(name.Name, c, env);
                }
                object f = Eval(c.Fn, env);
                ScadFunc sf = f as ScadFunc;
                if (sf == null) { Warn("calling something that isn't a function", c.Line); return null; }
                return Apply(sf, c.Args, env, c.Line);
            }
            finally { depth--; }
        }

        object Apply(ScadFunc f, List<SArg> args, ScadEnv env, int line)
        {
            ScadEnv e = new ScadEnv(f.Closure, env);
            string[] names = new string[f.Params.Count];
            for (int i = 0; i < names.Length; i++) names[i] = f.Params[i].Name;
            Dictionary<string, object> a = Bind(args, names, env, e);
            foreach (SParam p in f.Params)
            {
                object v;
                if (a.TryGetValue(p.Name, out v)) e.Vars[p.Name] = v;
                else e.Vars[p.Name] = p.Default == null ? null : Eval(p.Default, e);
            }
            return Eval(f.Body, e);
        }

        Solid Shaped(Dictionary<string, object> a, Vec3 size, int line, ScadEnv local)
        {
            double rounding = Num(a, "rounding", 0), chamfer = Num(a, "chamfer", 0);
            if (rounding == 0 && chamfer == 0) return Solid.Cube(size.X, size.Y, size.Z, true);
            bool[] on = EdgeSet(Get(a, "edges"), true, line), off = EdgeSet(Get(a, "except") ?? Get(a, "except_edges"), false, line);
            for (int i = 0; i < 12; i++) on[i] = on[i] && !off[i];
            double e = rounding != 0 ? rounding : chamfer;
            int frags = Frags(local, Math.Abs(e));
            if (e > 0) return RoundShapes.Cuboid(size.X, size.Y, size.Z, e, rounding > 0, on, frags);
            RoundShapes.Edge bottom = new RoundShapes.Edge(), top = new RoundShapes.Edge();
            if (on[0] && on[1] && on[4] && on[5]) { bottom.Kind = rounding < 0 ? "circle" : "chamfer"; bottom.Size = e; }
            if (on[2] && on[3] && on[6] && on[7]) { top.Kind = rounding < 0 ? "circle" : "chamfer"; top.Size = e; }
            bool stepped;
            Shape2D foot = Shape2D.Polygon(new List<Vec2> { new Vec2(-size.X / 2, -size.Y / 2), new Vec2(size.X / 2, -size.Y / 2), new Vec2(size.X / 2, size.Y / 2), new Vec2(-size.X / 2, size.Y / 2) });
            return RoundShapes.OffsetSweep(foot, size.Z, bottom, top, frags, out stepped).Translate(0, 0, -size.Z / 2);
        }

        bool[] EdgeSet(object v, bool all, int line)
        {
            bool[] f = new bool[12];
            if (v == null) { if (all) for (int i = 0; i < 12; i++) f[i] = true; return f; }
            List<object> l = v as List<object>;
            if (l != null && l.Count == 3 && l[0] is List<object> && ((List<object>)l[0]).Count == 4)
            {
                for (int a = 0; a < 3; a++)
                {
                    List<object> row = l[a] as List<object>;
                    for (int c = 0; row != null && c < 4 && c < row.Count; c++) f[a * 4 + c] = row[c] is bool ? (bool)row[c] : row[c] is double && (double)row[c] != 0;
                }
                return f;
            }
            List<object> items = l != null && l.Count > 0 && !(l[0] is double) ? l : new List<object> { v };
            foreach (object it in items)
            {
                string s = it as string;
                if (s != null)
                {
                    s = s.ToUpperInvariant();
                    if (s == "ALL") for (int i = 0; i < 12; i++) f[i] = true;
                    else if (s == "X" || s == "Y" || s == "Z") for (int c = 0; c < 4; c++) f["XYZ".IndexOf(s[0]) * 4 + c] = true;
                    else if (s != "NONE") Warn("edges: \"" + s + "\" isn't an edge name; use \"X\", \"Y\", \"Z\", \"ALL\", \"NONE\" or a direction such as TOP or FRONT+LEFT", line);
                    continue;
                }
                List<object> vec = it as List<object>;
                double[] d = new double[3];
                bool ok = vec != null && vec.Count >= 2;
                for (int i = 0; ok && i < 3 && i < vec.Count; i++) if (vec[i] is double) d[i] = Math.Sign((double)vec[i]); else ok = false;
                int used = (d[0] != 0 ? 1 : 0) + (d[1] != 0 ? 1 : 0) + (d[2] != 0 ? 1 : 0);
                if (!ok || used == 0) { Warn("edges: each entry is a direction such as TOP, FRONT+LEFT or TOP+FRONT+LEFT", line); continue; }
                for (int a = 0; a < 3; a++)
                    for (int c = 0; c < 4; c++)
                    {
                        double[] at = new double[3];
                        int b1 = a == 0 ? 1 : 0, b2 = a == 2 ? 1 : 2;
                        at[b1] = (c & 1) * 2 - 1;
                        at[b2] = (c >> 1) * 2 - 1;
                        int same = 0;
                        for (int i = 0; i < 3; i++) if (d[i] != 0 && at[i] == d[i]) same++;
                        if (used == 1 ? same == 1 : same == 2) f[a * 4 + c] = true;
                    }
            }
            return f;
        }

        double TubeR(Dictionary<string, object> a, string r, string d, string end)
        {
            if (a.ContainsKey(d + end)) return Num(a, d + end, 0) / 2;
            if (a.ContainsKey(r + end)) return Num(a, r + end, 0);
            if (a.ContainsKey(d)) return Num(a, d, 0) / 2;
            if (a.ContainsKey(r)) return Num(a, r, 0);
            return 0;
        }

        List<Vec2> RectPath(Dictionary<string, object> a, ScadEnv env, int line)
        {
            object sz = Get(a, "size") ?? (object)1.0;
            Vec3 size = V3(sz, 1, line, "rect size");
            double[] corner = new double[4];
            bool chamfer = false;
            object rv = Get(a, "rounding"), cv = Get(a, "chamfer");
            object pick = rv;
            if ((rv == null || (rv is double && (double)rv <= 0)) && cv != null) { pick = cv; chamfer = true; }
            if (pick is double) for (int i = 0; i < 4; i++) corner[i] = (double)pick;
            else if (pick is List<object>) { List<object> l = (List<object>)pick; for (int i = 0; i < 4 && i < l.Count; i++) corner[i] = l[i] is double ? (double)l[i] : 0; }
            double maxR = Math.Max(Math.Max(corner[0], corner[1]), Math.Max(corner[2], corner[3]));
            List<Vec2> pts = RoundShapes.Rect(size.X / 2, size.Y / 2, corner, chamfer, RoundShapes.Quarter(Frags(env, maxR)));
            Vec3 anchor = new Vec3(0, 0, 0);
            object av = Get(a, "anchor");
            if (av is List<object>) anchor = V3(av, 0, line, "anchor");
            double spin = Num(a, "spin", 0);
            double cs = Math.Cos(spin * Math.PI / 180), sn = Math.Sin(spin * Math.PI / 180);
            List<Vec2> res = new List<Vec2>(pts.Count);
            foreach (Vec2 p in pts)
            {
                double x = p.X - anchor.X * size.X / 2, y = p.Y - anchor.Y * size.Y / 2;
                res.Add(new Vec2(x * cs - y * sn, x * sn + y * cs));
            }
            return res;
        }

        static List<object> PathValue(List<Vec2> pts)
        {
            List<object> r = new List<object>(pts.Count);
            foreach (Vec2 p in pts) r.Add(new List<object> { p.X, p.Y });
            return r;
        }

        Shape2D Region(object v, int line)
        {
            List<object> l = v as List<object>;
            if (l == null || l.Count == 0) return null;
            List<List<object>> paths = new List<List<object>>();
            List<object> first = l[0] as List<object>;
            if (first != null && first.Count > 0 && first[0] is double) paths.Add(l);
            else foreach (object o in l) { List<object> p = o as List<object>; if (p != null) paths.Add(p); }
            List<Vec2> pts = new List<Vec2>();
            List<int[]> idx = new List<int[]>();
            foreach (List<object> p in paths)
            {
                List<int> ring = new List<int>();
                foreach (object q in p)
                {
                    Vec3 v3 = V3(q, 0, line, "path point");
                    ring.Add(pts.Count);
                    pts.Add(new Vec2(v3.X, v3.Y));
                }
                if (ring.Count >= 3) idx.Add(ring.ToArray());
            }
            if (idx.Count == 0) return null;
            return Shape2D.Polygon(pts, idx.Count == 1 ? null : idx);
        }

        static RoundShapes.Edge EdgeOf(object v)
        {
            RoundShapes.Edge e = new RoundShapes.Edge();
            List<object> l = v as List<object>;
            if (l == null || l.Count < 2 || !(l[0] is string)) return e;
            e.Kind = (string)l[0];
            e.Size = l[1] is double ? (double)l[1] : 0;
            e.Width = l.Count > 2 && l[2] is double ? (double)l[2] : 0;
            return e;
        }

        object Builtin(string n, ECall c, ScadEnv env)
        {
            List<object> a = new List<object>();
            Dictionary<string, object> named = new Dictionary<string, object>();
            foreach (SArg x in c.Args)
            {
                object v = Eval(x.Value, env);
                if (x.Name == null) a.Add(v); else named[x.Name] = v;
            }
            Func<int, double> d = delegate(int i) { return i < a.Count && a[i] is double ? (double)a[i] : double.NaN; };
            switch (n)
            {
                case "rect":
                    {
                        Dictionary<string, object> ra = new Dictionary<string, object>(named);
                        string[] order = { "size", "rounding", "chamfer" };
                        for (int i = 0; i < a.Count && i < order.Length; i++) if (!ra.ContainsKey(order[i])) ra[order[i]] = a[i];
                        return PathValue(RectPath(ra, env, c.Line));
                    }
                case "circle":
                    {
                        double r = named.ContainsKey("d") && named["d"] is double ? (double)named["d"] / 2 : named.ContainsKey("r") && named["r"] is double ? (double)named["r"] : a.Count > 0 && a[0] is double ? (double)a[0] : 1;
                        return PathValue(Shape2D.CirclePoints(r, Frags(env, r)));
                    }
                case "square":
                    {
                        object sz = named.ContainsKey("size") ? named["size"] : a.Count > 0 ? a[0] : (object)1.0;
                        Vec3 v = V3(sz, 1, c.Line, "square size");
                        bool center = named.ContainsKey("center") ? Truthy(named["center"]) : a.Count > 1 && Truthy(a[1]);
                        double x0 = center ? -v.X / 2 : 0, y0 = center ? -v.Y / 2 : 0;
                        return PathValue(new List<Vec2> { new Vec2(x0, y0), new Vec2(x0 + v.X, y0), new Vec2(x0 + v.X, y0 + v.Y), new Vec2(x0, y0 + v.Y) });
                    }
                case "os_circle":
                case "os_teardrop":
                case "os_smooth":
                    {
                        double r = named.ContainsKey("r") && named["r"] is double ? (double)named["r"] : a.Count > 0 && a[0] is double ? (double)a[0] : 0;
                        if (named.ContainsKey("cut") && named["cut"] is double) r = (double)named["cut"] / (Math.Sqrt(2) - 1);
                        if (named.ContainsKey("joint") && named["joint"] is double) r = (double)named["joint"];
                        return new List<object> { "circle", r };
                    }
                case "os_chamfer":
                    {
                        double h = named.ContainsKey("height") && named["height"] is double ? (double)named["height"] : a.Count > 0 && a[0] is double ? (double)a[0] : 0;
                        double w = named.ContainsKey("width") && named["width"] is double ? (double)named["width"] : h;
                        if (h == 0) h = w;
                        if (named.ContainsKey("cut") && named["cut"] is double) h = w = (double)named["cut"] * Math.Sqrt(2);
                        return new List<object> { "chamfer", h, w };
                    }
                case "abs": return Num1(a, Math.Abs);
                case "sign": return Num1(a, delegate(double x) { return (double)Math.Sign(x); });
                case "sin": return Num1(a, delegate(double x) { return Trig(x, 0); });
                case "cos": return Num1(a, delegate(double x) { return Trig(x, 1); });
                case "tan": return Num1(a, delegate(double x) { return Trig(x, 0) / Trig(x, 1); });
                case "asin": return Num1(a, delegate(double x) { return Math.Asin(x) * 180 / Math.PI; });
                case "acos": return Num1(a, delegate(double x) { return Math.Acos(x) * 180 / Math.PI; });
                case "atan": return Num1(a, delegate(double x) { return Math.Atan(x) * 180 / Math.PI; });
                case "atan2": return a.Count >= 2 && a[0] is double && a[1] is double ? (object)(Math.Atan2(d(0), d(1)) * 180 / Math.PI) : null;
                case "floor": return Num1(a, Math.Floor);
                case "ceil": return Num1(a, Math.Ceiling);
                case "round": return Num1(a, delegate(double x) { return Math.Round(x, MidpointRounding.AwayFromZero); });
                case "ln": return Num1(a, Math.Log);
                case "log": return a.Count >= 2 ? (object)(Math.Log(d(1)) / Math.Log(d(0))) : Num1(a, Math.Log10);
                case "exp": return Num1(a, Math.Exp);
                case "sqrt": return Num1(a, Math.Sqrt);
                case "pow": return a.Count >= 2 && a[0] is double && a[1] is double ? (object)Math.Pow(d(0), d(1)) : null;
                case "min":
                case "max":
                    {
                        List<object> vals = a.Count == 1 && a[0] is List<object> ? (List<object>)a[0] : a;
                        double best = double.NaN;
                        foreach (object v in vals)
                        {
                            if (!(v is double)) continue;
                            double x = (double)v;
                            if (double.IsNaN(best) || (n == "min" ? x < best : x > best)) best = x;
                        }
                        return double.IsNaN(best) ? null : (object)best;
                    }
                case "norm":
                    {
                        List<object> l = a.Count > 0 ? a[0] as List<object> : null;
                        if (l == null) return null;
                        double s = 0;
                        foreach (object v in l) { if (!(v is double)) return null; s += (double)v * (double)v; }
                        return Math.Sqrt(s);
                    }
                case "cross":
                    {
                        List<object> x = a.Count > 0 ? a[0] as List<object> : null, y = a.Count > 1 ? a[1] as List<object> : null;
                        if (x == null || y == null) return null;
                        if (x.Count == 2 && y.Count == 2) return (double)x[0] * (double)y[1] - (double)x[1] * (double)y[0];
                        Vec3 p = V3(x, 0, c.Line, "cross"), q = V3(y, 0, c.Line, "cross");
                        Vec3 r = p.Cross(q);
                        return new List<object> { r.X, r.Y, r.Z };
                    }
                case "len":
                    {
                        object v = a.Count > 0 ? a[0] : null;
                        if (v is List<object>) return (double)((List<object>)v).Count;
                        if (v is string) return (double)((string)v).Length;
                        return null;
                    }
                case "concat":
                    {
                        List<object> r = new List<object>();
                        foreach (object v in a) { if (v is List<object>) r.AddRange((List<object>)v); else r.Add(v); }
                        return r;
                    }
                case "lookup":
                    {
                        double key = d(0);
                        List<object> table = a.Count > 1 ? a[1] as List<object> : null;
                        if (table == null || table.Count == 0 || double.IsNaN(key)) return null;
                        List<double[]> pts = new List<double[]>();
                        foreach (object row in table)
                        {
                            List<object> rl = row as List<object>;
                            if (rl != null && rl.Count >= 2 && rl[0] is double && rl[1] is double) pts.Add(new[] { (double)rl[0], (double)rl[1] });
                        }
                        if (pts.Count == 0) return null;
                        pts.Sort(delegate(double[] p, double[] q) { return p[0].CompareTo(q[0]); });
                        if (key <= pts[0][0]) return pts[0][1];
                        if (key >= pts[pts.Count - 1][0]) return pts[pts.Count - 1][1];
                        for (int i = 0; i + 1 < pts.Count; i++)
                            if (key <= pts[i + 1][0])
                            {
                                double t = (key - pts[i][0]) / (pts[i + 1][0] - pts[i][0]);
                                return pts[i][1] + t * (pts[i + 1][1] - pts[i][1]);
                            }
                        return null;
                    }
                case "str":
                    {
                        StringBuilder sb = new StringBuilder();
                        foreach (object v in a) sb.Append(Str(v));
                        return sb.ToString();
                    }
                case "chr":
                    {
                        StringBuilder sb = new StringBuilder();
                        foreach (object v in a)
                        {
                            if (v is double) sb.Append(char.ConvertFromUtf32((int)(double)v));
                            else if (v is List<object>) foreach (object x in (List<object>)v) if (x is double) sb.Append(char.ConvertFromUtf32((int)(double)x));
                        }
                        return sb.ToString();
                    }
                case "ord":
                    {
                        string s = a.Count > 0 ? a[0] as string : null;
                        return string.IsNullOrEmpty(s) ? null : (object)(double)char.ConvertToUtf32(s, 0);
                    }
                case "search":
                    {
                        object needle = a.Count > 0 ? a[0] : null;
                        List<object> hay = a.Count > 1 ? a[1] as List<object> : null;
                        string hs = a.Count > 1 ? a[1] as string : null;
                        if (needle is string && hs != null)
                        {
                            List<object> r = new List<object>();
                            foreach (char ch in (string)needle) { int i = hs.IndexOf(ch); r.Add(i < 0 ? (object)new List<object>() : (double)i); }
                            return r;
                        }
                        if (hay == null) return new List<object>();
                        int col = a.Count > 3 && a[3] is double ? (int)(double)a[3] : 0;
                        List<object> res = new List<object>();
                        for (int i = 0; i < hay.Count; i++)
                        {
                            object item = hay[i] is List<object> && col < ((List<object>)hay[i]).Count ? ((List<object>)hay[i])[col] : hay[i];
                            if (Same(item, needle)) res.Add((double)i);
                        }
                        if (needle is double || needle is string) return res.Count > 0 ? new List<object> { res[0] } : new List<object>();
                        return res;
                    }
                case "version": return new List<object> { 2021.0, 1.0, 0.0 };
                case "version_num": return 20210100.0;
                case "is_undef": return a.Count > 0 && a[0] == null;
                case "is_num": return a.Count > 0 && a[0] is double && !double.IsNaN((double)a[0]);
                case "is_bool": return a.Count > 0 && a[0] is bool;
                case "is_string": return a.Count > 0 && a[0] is string;
                case "is_list": return a.Count > 0 && a[0] is List<object>;
                case "is_function": return a.Count > 0 && a[0] is ScadFunc;
                case "rands":
                    {
                        double lo = d(0), hi = d(1);
                        int count = (int)d(2);
                        Random rnd = a.Count > 3 && a[3] is double ? new Random((int)(double)a[3]) : new Random();
                        List<object> r = new List<object>();
                        for (int i = 0; i < count && i < 100000; i++) r.Add(lo + rnd.NextDouble() * (hi - lo));
                        return r;
                    }
                default:
                    object extra;
                    if (MoreFunc(n, a, named, c, env, out extra)) return extra;
                    if (Outlined(n, c, env, out extra)) return extra;
                    throw new ScadException("unknown function " + n + "()", c.Line);
            }
        }

        bool Outlined(string n, ECall c, ScadEnv env, out object value)
        {
            value = null;
            ScadEnv home;
            if (env.Module(n, out home) == null) return false;
            Joint j = joint;
            Frame f = placed;
            List<Geom> drawn;
            joint = null;
            try { drawn = Call(new SCall { Name = n, Args = c.Args, Children = new List<SStmt>(), Line = c.Line }, env); }
            finally { joint = j; placed = f; }
            Solid solid;
            Shape2D flat;
            Combine(drawn, out solid, out flat);
            if (flat == null || flat.IsEmpty) throw new ScadException(n + "() is a module: it draws " + (solid == null ? "nothing" : "a solid") + " and gives no value back. Where a value is needed, write a function: function " + n + "(...) = ...;", c.Line);
            List<object> rings = new List<object>();
            foreach (List<Vec2> r in flat.Rings)
            {
                List<object> one = new List<object>();
                foreach (Vec2 p in r) one.Add(new List<object> { p.X, p.Y });
                rings.Add(one);
            }
            value = rings.Count == 1 ? rings[0] : rings;
            return true;
        }

        static double Trig(double deg, int which)
        {
            double m = deg % 360;
            if (m < 0) m += 360;
            if (which == 0)
            {
                if (m == 0 || m == 180) return 0;
                if (m == 90) return 1;
                if (m == 270) return -1;
                return Math.Sin(deg * Math.PI / 180);
            }
            if (m == 90 || m == 270) return 0;
            if (m == 0) return 1;
            if (m == 180) return -1;
            return Math.Cos(deg * Math.PI / 180);
        }

        static object Num1(List<object> a, Func<double, double> f)
        {
            if (a.Count == 0 || !(a[0] is double)) return null;
            return f((double)a[0]);
        }
    }
}
