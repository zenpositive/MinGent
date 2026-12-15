using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace MinGent.Workspace
{
    public sealed class Expr
    {
        readonly string kind;
        readonly double num;
        readonly string name;
        readonly Expr a, b;

        Expr(string kind, double num, string name, Expr a, Expr b) { this.kind = kind; this.num = num; this.name = name; this.a = a; this.b = b; }

        static Expr N(double v) { return new Expr("n", v, null, null, null); }
        static Expr V(string n) { return new Expr("v", 0, n, null, null); }
        static Expr F(string f, Expr x) { return new Expr("f", 0, f, x, null); }
        static Expr Op(string op, Expr x, Expr y) { return new Expr(op, 0, null, x, y); }

        static readonly string[] Funcs = { "sin", "cos", "tan", "asin", "acos", "atan", "sinh", "cosh", "tanh", "exp", "ln", "log", "log10", "log2", "sqrt", "abs", "floor", "ceil", "round", "sign" };

        public static Expr Parse(string text)
        {
            P p = new P(text ?? "");
            Expr e = p.Sum();
            p.Ws();
            if (p.I < p.S.Length) throw new FormatException("can't read \"" + p.S.Substring(p.I) + "\" in the expression");
            return e;
        }

        sealed class P
        {
            public readonly string S;
            public int I;
            public P(string s) { S = s.Replace("×", "*").Replace("·", "*").Replace("−", "-").Replace("÷", "/").Replace("**", "^").Replace("²", "^2").Replace("³", "^3").Replace("√", "sqrt").Replace("π", "pi"); }
            public void Ws() { while (I < S.Length && char.IsWhiteSpace(S[I])) I++; }
            bool Eat(char c) { Ws(); if (I < S.Length && S[I] == c) { I++; return true; } return false; }

            public Expr Sum()
            {
                Expr e = Term();
                while (true)
                {
                    if (Eat('+')) e = Op("+", e, Term());
                    else if (Eat('-')) e = Op("-", e, Term());
                    else return e;
                }
            }

            Expr Term()
            {
                Expr e = Unary();
                while (true)
                {
                    Ws();
                    if (Eat('*')) e = Op("*", e, Unary());
                    else if (Eat('/')) e = Op("/", e, Unary());
                    else if (I < S.Length && (char.IsLetter(S[I]) || S[I] == '(' || char.IsDigit(S[I]))) e = Op("*", e, Unary());
                    else return e;
                }
            }

            Expr Unary()
            {
                if (Eat('-')) return Op("*", N(-1), Unary());
                if (Eat('+')) return Unary();
                return Power();
            }

            Expr Power()
            {
                Expr e = Atom();
                if (Eat('^')) return Op("^", e, Unary());
                return e;
            }

            Expr Atom()
            {
                Ws();
                if (I >= S.Length) throw new FormatException("the expression ends too early");
                char c = S[I];
                if (c == '(')
                {
                    I++;
                    Expr e = Sum();
                    if (!Eat(')')) throw new FormatException("a ( is never closed");
                    return e;
                }
                if (char.IsDigit(c) || c == '.')
                {
                    int st = I;
                    while (I < S.Length && (char.IsDigit(S[I]) || S[I] == '.')) I++;
                    if (I < S.Length && (S[I] == 'e' || S[I] == 'E') && I + 1 < S.Length && (char.IsDigit(S[I + 1]) || ((S[I + 1] == '-' || S[I + 1] == '+') && I + 2 < S.Length && char.IsDigit(S[I + 2]))))
                    {
                        I += 2;
                        while (I < S.Length && char.IsDigit(S[I])) I++;
                    }
                    return N(double.Parse(S.Substring(st, I - st), CultureInfo.InvariantCulture));
                }
                if (char.IsLetter(c) || c == '_')
                {
                    int st = I;
                    while (I < S.Length && (char.IsLetterOrDigit(S[I]) || S[I] == '_')) I++;
                    string id = S.Substring(st, I - st);
                    Ws();
                    if (I < S.Length && S[I] == '(' && Array.IndexOf(Funcs, id.ToLowerInvariant()) >= 0)
                    {
                        I++;
                        Expr arg = Sum();
                        if (!Eat(')')) throw new FormatException("a ( is never closed after " + id);
                        return F(id.ToLowerInvariant(), arg);
                    }
                    if (id == "pi") return N(Math.PI);
                    if (id == "e") return N(Math.E);
                    return V(id);
                }
                throw new FormatException("unexpected '" + c + "' in the expression");
            }
        }

        public double Eval(Dictionary<string, double> vars)
        {
            switch (kind)
            {
                case "n": return num;
                case "v":
                    double v;
                    if (vars != null && vars.TryGetValue(name, out v)) return v;
                    throw new ArgumentException("no value for " + name);
                case "+": return a.Eval(vars) + b.Eval(vars);
                case "-": return a.Eval(vars) - b.Eval(vars);
                case "*": return a.Eval(vars) * b.Eval(vars);
                case "/": return a.Eval(vars) / b.Eval(vars);
                case "^": return Math.Pow(a.Eval(vars), b.Eval(vars));
            }
            double x = a.Eval(vars);
            switch (name)
            {
                case "sin": return Math.Sin(x);
                case "cos": return Math.Cos(x);
                case "tan": return Math.Tan(x);
                case "asin": return Math.Asin(x);
                case "acos": return Math.Acos(x);
                case "atan": return Math.Atan(x);
                case "sinh": return Math.Sinh(x);
                case "cosh": return Math.Cosh(x);
                case "tanh": return Math.Tanh(x);
                case "exp": return Math.Exp(x);
                case "ln": case "log": return Math.Log(x);
                case "log10": return Math.Log10(x);
                case "log2": return Math.Log(x, 2);
                case "sqrt": return Math.Sqrt(x);
                case "abs": return Math.Abs(x);
                case "floor": return Math.Floor(x);
                case "ceil": return Math.Ceiling(x);
                case "round": return Math.Round(x, MidpointRounding.AwayFromZero);
                case "sign": return Math.Sign(x);
            }
            throw new InvalidOperationException("unknown function " + name);
        }

        public double Eval(string variable, double value) { Dictionary<string, double> d = new Dictionary<string, double>(); d[variable] = value; return Eval(d); }

        public double Eval() { return Eval(null); }

        public Func<double, double> Function(string variable)
        {
            Expr self = this;
            Dictionary<string, double> d = new Dictionary<string, double>();
            return delegate(double x) { d[variable] = x; return self.Eval(d); };
        }

        public bool Has(string variable)
        {
            if (kind == "v") return name == variable;
            return (a != null && a.Has(variable)) || (b != null && b.Has(variable));
        }

        public List<string> Variables()
        {
            List<string> l = new List<string>();
            Collect(l);
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        void Collect(List<string> l)
        {
            if (kind == "v" && !l.Contains(name)) l.Add(name);
            if (a != null) a.Collect(l);
            if (b != null) b.Collect(l);
        }

        bool IsN(double v) { return kind == "n" && num == v; }

        static Expr Mk(string op, Expr x, Expr y)
        {
            if (x.kind == "n" && y.kind == "n")
            {
                double r = op == "+" ? x.num + y.num : op == "-" ? x.num - y.num : op == "*" ? x.num * y.num : op == "/" ? x.num / y.num : Math.Pow(x.num, y.num);
                if (op != "/" || Math.Abs(r - Math.Round(r)) < 1e-12 || Math.Abs(x.num) > 1e15) return N(r);
            }
            switch (op)
            {
                case "+":
                    if (x.IsN(0)) return y;
                    if (y.IsN(0)) return x;
                    if (y.kind == "*" && y.a.kind == "n" && y.a.num < 0) return Mk("-", x, Mk("*", N(-y.a.num), y.b));
                    if (Same(x, y)) return Mk("*", N(2), x);
                    break;
                case "-":
                    if (y.IsN(0)) return x;
                    if (x.IsN(0)) return Mk("*", N(-1), y);
                    if (Same(x, y)) return N(0);
                    break;
                case "*":
                    if (x.IsN(0) || y.IsN(0)) return N(0);
                    if (x.IsN(1)) return y;
                    if (y.IsN(1)) return x;
                    if (y.kind == "n" && x.kind != "n") return Mk("*", y, x);
                    if (x.kind == "/") return Mk("/", Mk("*", x.a, y), x.b);
                    if (y.kind == "/") return Mk("/", Mk("*", x, y.a), y.b);
                    if (x.kind == "n" && y.kind == "*" && y.a.kind == "n") return Mk("*", N(x.num * y.a.num), y.b);
                    if (Same(x, y)) return Mk("^", x, N(2));
                    if (x.kind == "^" && Same(x.a, y)) return Mk("^", y, Mk("+", x.b, N(1)));
                    if (y.kind == "^" && Same(y.a, x)) return Mk("^", x, Mk("+", y.b, N(1)));
                    if (x.kind == "^" && y.kind == "^" && Same(x.a, y.a)) return Mk("^", x.a, Mk("+", x.b, y.b));
                    break;
                case "/":
                    if (x.IsN(0)) return N(0);
                    if (y.IsN(1)) return x;
                    if (Same(x, y)) return N(1);
                    break;
                case "^":
                    if (y.IsN(0)) return N(1);
                    if (y.IsN(1)) return x;
                    if (x.IsN(1)) return N(1);
                    if (x.kind == "^" && x.b.kind == "n" && y.kind == "n") return Mk("^", x.a, N(x.b.num * y.num));
                    break;
            }
            return Op(op, x, y);
        }

        static bool Same(Expr x, Expr y)
        {
            if (x.kind != y.kind) return false;
            if (x.kind == "n") return x.num == y.num;
            if (x.kind == "v") return x.name == y.name;
            if (x.kind == "f") return x.name == y.name && Same(x.a, y.a);
            return Same(x.a, y.a) && Same(x.b, y.b);
        }

        public Expr Simplify()
        {
            if (kind == "n" || kind == "v") return this;
            if (kind == "f")
            {
                Expr s = a.Simplify();
                if (s.kind == "n") { double v = F(name, s).Eval(); if (Math.Abs(v - Math.Round(v)) < 1e-12) return N(Math.Round(v)); }
                return F(name, s);
            }
            return Mk(kind, a.Simplify(), b.Simplify());
        }

        public Expr Derivative(string x)
        {
            return D(x).Simplify().Simplify();
        }

        Expr D(string x)
        {
            switch (kind)
            {
                case "n": return N(0);
                case "v": return N(name == x ? 1 : 0);
                case "+": return Op("+", a.D(x), b.D(x));
                case "-": return Op("-", a.D(x), b.D(x));
                case "*": return Op("+", Op("*", a.D(x), b), Op("*", a, b.D(x)));
                case "/": return Op("/", Op("-", Op("*", a.D(x), b), Op("*", a, b.D(x))), Op("^", b, N(2)));
                case "^":
                    if (!b.Has(x)) return Op("*", Op("*", b, Op("^", a, Op("-", b, N(1)))), a.D(x));
                    if (!a.Has(x)) return Op("*", Op("*", this, F("ln", a)), b.D(x));
                    return Op("*", this, Op("+", Op("*", b.D(x), F("ln", a)), Op("/", Op("*", b, a.D(x)), a)));
            }
            Expr da = a.D(x), u = a;
            Expr outer;
            switch (name)
            {
                case "sin": outer = F("cos", u); break;
                case "cos": outer = Op("*", N(-1), F("sin", u)); break;
                case "tan": outer = Op("/", N(1), Op("^", F("cos", u), N(2))); break;
                case "asin": outer = Op("/", N(1), F("sqrt", Op("-", N(1), Op("^", u, N(2))))); break;
                case "acos": outer = Op("/", N(-1), F("sqrt", Op("-", N(1), Op("^", u, N(2))))); break;
                case "atan": outer = Op("/", N(1), Op("+", N(1), Op("^", u, N(2)))); break;
                case "sinh": outer = F("cosh", u); break;
                case "cosh": outer = F("sinh", u); break;
                case "tanh": outer = Op("-", N(1), Op("^", F("tanh", u), N(2))); break;
                case "exp": outer = F("exp", u); break;
                case "ln": case "log": outer = Op("/", N(1), u); break;
                case "log10": outer = Op("/", N(1), Op("*", u, N(Math.Log(10)))); break;
                case "log2": outer = Op("/", N(1), Op("*", u, N(Math.Log(2)))); break;
                case "sqrt": outer = Op("/", N(1), Op("*", N(2), F("sqrt", u))); break;
                case "abs": outer = F("sign", u); break;
                default: outer = N(0); break;
            }
            return Op("*", outer, da);
        }

        bool Poly(string x, out double[] coeffs)
        {
            coeffs = null;
            switch (kind)
            {
                case "n": coeffs = new[] { num }; return true;
                case "v":
                    if (name != x) return false;
                    coeffs = new double[] { 0, 1 };
                    return true;
                case "+":
                case "-":
                    {
                        double[] p, q;
                        if (!a.Poly(x, out p) || !b.Poly(x, out q)) return false;
                        coeffs = new double[Math.Max(p.Length, q.Length)];
                        for (int i = 0; i < p.Length; i++) coeffs[i] += p[i];
                        for (int i = 0; i < q.Length; i++) coeffs[i] += kind == "+" ? q[i] : -q[i];
                        return true;
                    }
                case "*":
                    {
                        double[] p, q;
                        if (!a.Poly(x, out p) || !b.Poly(x, out q)) return false;
                        coeffs = new double[p.Length + q.Length - 1];
                        for (int i = 0; i < p.Length; i++) for (int j = 0; j < q.Length; j++) coeffs[i + j] += p[i] * q[j];
                        return true;
                    }
                case "/":
                    {
                        double[] p, q;
                        if (!a.Poly(x, out p) || !b.Poly(x, out q) || q.Length != 1 || q[0] == 0) return false;
                        coeffs = new double[p.Length];
                        for (int i = 0; i < p.Length; i++) coeffs[i] = p[i] / q[0];
                        return true;
                    }
                case "^":
                    {
                        double[] p;
                        if (b.Has(x) || !a.Poly(x, out p)) return false;
                        double e;
                        try { e = b.Eval(); } catch (ArgumentException) { return false; }
                        if (e < 0 || e != Math.Floor(e) || e > 60) return false;
                        coeffs = new double[] { 1 };
                        for (int k = 0; k < (int)e; k++)
                        {
                            double[] r = new double[coeffs.Length + p.Length - 1];
                            for (int i = 0; i < coeffs.Length; i++) for (int j = 0; j < p.Length; j++) r[i + j] += coeffs[i] * p[j];
                            coeffs = r;
                        }
                        return true;
                    }
            }
            if (kind == "f" && !a.Has(x)) { try { coeffs = new[] { Eval() }; return true; } catch (ArgumentException) { return false; } }
            return false;
        }

        public static List<double> Solve(string equation, string variable = null, double from = double.NaN, double to = double.NaN)
        {
            string text = equation ?? "";
            int eq = text.IndexOf('=');
            Expr e = eq >= 0 ? Op("-", Parse(text.Substring(0, eq)), Parse(text.Substring(eq + 1).TrimStart('='))) : Parse(text);
            if (variable == null)
            {
                List<string> vs = e.Variables();
                if (vs.Count != 1) throw new ArgumentException(vs.Count == 0 ? "the equation has no unknown" : "say which unknown to solve for (" + string.Join(", ", vs.ToArray()) + ")");
                variable = vs[0];
            }
            List<double> r = new List<double>();
            double[] c;
            if (e.Poly(variable, out c))
            {
                int deg = c.Length - 1;
                while (deg > 0 && Math.Abs(c[deg]) < 1e-14) deg--;
                if (deg == 0) return r;
                double[] hf = new double[deg + 1];
                for (int i = 0; i <= deg; i++) hf[i] = c[deg - i];
                Func<double, double> pf = delegate(double xv) { double acc = 0; for (int i = 0; i <= deg; i++) acc = acc * xv + hf[i]; return acc; };
                double scale = 0;
                foreach (double v in hf) scale = Math.Max(scale, Math.Abs(v));
                foreach (Complex z in MinGent.Workspace.Solve.Polynomial(hf))
                {
                    if (Math.Abs(z.Imaginary) > 1e-6 * Math.Max(1, Complex.Abs(z))) continue;
                    double v = z.Real, best = v;
                    foreach (int digits in new[] { 0, 1, 2, 3, 4, 6, 8 })
                    {
                        double cand = Math.Round(v, digits);
                        if (Math.Abs(cand - v) < 1e-5 * Math.Max(1, Math.Abs(v)) && Math.Abs(pf(cand)) <= 1e-12 * scale * Math.Max(1, Math.Pow(Math.Abs(cand), deg))) { best = cand; break; }
                    }
                    bool dup = false;
                    foreach (double w in r) if (Math.Abs(w - best) < 1e-6 * Math.Max(1, Math.Abs(best))) dup = true;
                    if (!dup) r.Add(Clean(best));
                }
                r.Sort();
                return r;
            }
            Func<double, double> f = e.Function(variable);
            if (!double.IsNaN(from) && !double.IsNaN(to)) return Clean(MinGent.Workspace.Solve.Roots(f, from, to, 20000));
            List<double> found = new List<double>();
            foreach (double span in new double[] { 10, 100, 1000, 1e5 })
            {
                found = MinGent.Workspace.Solve.Roots(f, -span, span, 20000);
                if (found.Count > 0) break;
            }
            return Clean(found);
        }

        static List<double> Clean(List<double> l) { List<double> r = new List<double>(); foreach (double v in l) r.Add(Clean(v)); return r; }

        static double Clean(double v)
        {
            double r = Math.Round(v);
            if (Math.Abs(v - r) < 1e-10 * Math.Max(1, Math.Abs(v))) return r;
            double r6 = Math.Round(v, 12);
            return r6;
        }

        public Complex[] PolynomialRoots(string variable)
        {
            double[] c;
            if (!Poly(variable, out c)) throw new InvalidOperationException("this is not a polynomial in " + variable);
            int deg = c.Length - 1;
            while (deg > 0 && Math.Abs(c[deg]) < 1e-14) deg--;
            double[] hf = new double[deg + 1];
            for (int i = 0; i <= deg; i++) hf[i] = c[deg - i];
            return MinGent.Workspace.Solve.Polynomial(hf);
        }

        public override string ToString() { return Text(0); }

        static int Prec(string k) { return k == "+" || k == "-" ? 1 : k == "*" || k == "/" ? 2 : k == "^" ? 3 : 4; }

        string Text(int outer)
        {
            string s;
            switch (kind)
            {
                case "n":
                    s = num == Math.PI ? "pi" : num == Math.E ? "e" : Num.Format(num);
                    return num < 0 && outer > 1 ? "(" + s + ")" : s;
                case "v": return name;
                case "f": return name + "(" + a.Text(0) + ")";
            }
            int p = Prec(kind);
            if (kind == "*" && a.IsN(-1)) s = "-" + b.Text(3);
            else if (kind == "*" && a.kind == "n" && (b.kind == "v" || b.kind == "^" || b.kind == "f")) s = a.Text(2) + b.Text(2);
            else s = a.Text(kind == "^" ? p + 1 : p) + (kind == "*" ? "*" : " " + kind + " ").Replace(" ^ ", "^") + b.Text(kind == "-" || kind == "/" || kind == "^" ? p + 1 : p);
            return p < outer ? "(" + s + ")" : s;
        }
    }
}
