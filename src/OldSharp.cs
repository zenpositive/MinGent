using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class OldSharp
    {
        sealed class Piece { public int From, To; public char Kind; }

        static List<Piece> Read(string s)
        {
            List<Piece> l = new List<Piece>();
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i], d = i + 1 < s.Length ? s[i + 1] : '\0';
                int from = i;
                if (c == '/' && d == '/') { while (i < s.Length && s[i] != '\n') i++; l.Add(new Piece { From = from, To = i, Kind = '/' }); continue; }
                if (c == '/' && d == '*') { i = s.IndexOf("*/", i + 2, StringComparison.Ordinal); i = i < 0 ? s.Length : i + 2; l.Add(new Piece { From = from, To = i, Kind = '/' }); continue; }
                if (c == '\'') { i++; while (i < s.Length && s[i] != '\'' && s[i] != '\n') i += s[i] == '\\' ? 2 : 1; i = Math.Min(s.Length, i + 1); l.Add(new Piece { From = from, To = i, Kind = 'c' }); continue; }
                if (c == '"' && s.IndexOf("\"\"\"", i, Math.Min(3, s.Length - i), StringComparison.Ordinal) == i)
                {
                    int q = 0;
                    while (i + q < s.Length && s[i + q] == '"') q++;
                    int end = s.IndexOf(new string('"', q), i + q, StringComparison.Ordinal);
                    if (end > 0) { i = end + q; while (i < s.Length && s[i] == '"') i++; l.Add(new Piece { From = from, To = i, Kind = 'r' }); continue; }
                }
                if (c == '"') { i = Plain(s, i + 1); l.Add(new Piece { From = from, To = i, Kind = 's' }); continue; }
                if (c == '@' && d == '"') { i = Verbatim(s, i + 2); l.Add(new Piece { From = from, To = i, Kind = 's' }); continue; }
                if (c == '$' && d == '"') { i = Woven(s, i + 2, false); l.Add(new Piece { From = from, To = i, Kind = '$' }); continue; }
                if ((c == '$' && d == '@' || c == '@' && d == '$') && i + 2 < s.Length && s[i + 2] == '"') { i = Woven(s, i + 3, true); l.Add(new Piece { From = from, To = i, Kind = '@' }); continue; }
                i++;
            }
            return l;
        }

        static int Plain(string s, int i) { while (i < s.Length && s[i] != '"' && s[i] != '\n') i += s[i] == '\\' ? 2 : 1; return Math.Min(s.Length, i + 1); }

        static int Verbatim(string s, int i) { while (i < s.Length) { if (s[i] == '"') { if (i + 1 < s.Length && s[i + 1] == '"') { i += 2; continue; } return i + 1; } i++; } return s.Length; }

        static int Woven(string s, int i, bool verbatim)
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '{') { if (i + 1 < s.Length && s[i + 1] == '{') { i += 2; continue; } i = Hole(s, i + 1); continue; }
                if (c == '"') { if (verbatim && i + 1 < s.Length && s[i + 1] == '"') { i += 2; continue; } return i + 1; }
                if (c == '\\' && !verbatim) { i += 2; continue; }
                if (c == '\n' && !verbatim) return i;
                i++;
            }
            return s.Length;
        }

        static int Hole(string s, int i)
        {
            int deep = 0;
            while (i < s.Length)
            {
                char c = s[i], d = i + 1 < s.Length ? s[i + 1] : '\0';
                if (c == '"') { i = Plain(s, i + 1); continue; }
                if (c == '@' && d == '"') { i = Verbatim(s, i + 2); continue; }
                if (c == '$' && d == '"') { i = Woven(s, i + 2, false); continue; }
                if (c == '\'') { i++; while (i < s.Length && s[i] != '\'') i += s[i] == '\\' ? 2 : 1; i++; continue; }
                if (c == '(' || c == '[' || c == '{') deep++;
                else if (c == ')' || c == ']') deep--;
                else if (c == '}') { if (deep == 0) return i + 1; deep--; }
                i++;
            }
            return s.Length;
        }

        static string Formatted(string body, bool verbatim, bool math, bool console)
        {
            StringBuilder text = new StringBuilder();
            List<string> given = new List<string>();
            int i = 0;
            while (i < body.Length)
            {
                char c = body[i];
                if (c == '{' && i + 1 < body.Length && body[i + 1] == '{') { text.Append("{{"); i += 2; continue; }
                if (c == '}') { text.Append("}}"); i += i + 1 < body.Length && body[i + 1] == '}' ? 2 : 1; continue; }
                if (c != '{') { if (c == '\\' && !verbatim && i + 1 < body.Length) { text.Append(c).Append(body[i + 1]); i += 2; continue; } text.Append(c); i++; continue; }
                int end = Hole(body, i + 1);
                string inner = body.Substring(i + 1, Math.Max(0, end - i - 2));
                i = end;
                int comma = -1, colon = -1, deep = 0, asks = 0;
                for (int k = 0; k < inner.Length; k++)
                {
                    char x = inner[k];
                    if (x == '"' || x == '@' && k + 1 < inner.Length && inner[k + 1] == '"' || x == '$' && k + 1 < inner.Length && inner[k + 1] == '"')
                    {
                        k = (x == '"' ? Plain(inner, k + 1) : x == '@' ? Verbatim(inner, k + 2) : Woven(inner, k + 2, false)) - 1;
                        continue;
                    }
                    if (x == '\'') { k++; while (k < inner.Length && inner[k] != '\'') k += inner[k] == '\\' ? 2 : 1; continue; }
                    if (x == '(' || x == '[' || x == '{') deep++;
                    else if (x == ')' || x == ']' || x == '}') deep--;
                    else if (deep == 0 && x == '?' && !(k + 1 < inner.Length && (inner[k + 1] == '?' || inner[k + 1] == '.' || inner[k + 1] == '['))) { if (k > 0 && inner[k - 1] == '?') continue; asks++; }
                    else if (deep == 0 && x == ':') { if (k + 1 < inner.Length && inner[k + 1] == ':') { k++; continue; } if (asks > 0) { asks--; continue; } colon = k; break; }
                    else if (deep == 0 && x == ',' && comma < 0) comma = k;
                }
                string form = colon >= 0 ? inner.Substring(colon + 1) : null, value = inner.Substring(0, comma >= 0 ? comma : colon >= 0 ? colon : inner.Length), wide = comma >= 0 ? inner.Substring(comma + 1, (colon >= 0 ? colon : inner.Length) - comma - 1).Trim() : null;
                text.Append('{').Append(given.Count).Append(wide == null ? "" : "," + wide).Append(form == null ? "" : ":" + form).Append('}');
                given.Add(Down(value.Trim(), math, console));
            }
            if (given.Count == 0) return (verbatim ? "@\"" : "\"") + text.ToString().Replace("{{", "{").Replace("}}", "}") + "\"";
            return "string.Format(" + (verbatim ? "@\"" : "\"") + text + "\", " + string.Join(", ", given.ToArray()) + ")";
        }

        static string Raw(string s)
        {
            int q = 0;
            while (q < s.Length && s[q] == '"') q++;
            string body = s.Substring(q, s.Length - 2 * q);
            if (body.StartsWith("\r\n", StringComparison.Ordinal) || body.StartsWith("\n", StringComparison.Ordinal))
            {
                body = body.Substring(body.IndexOf('\n') + 1);
                int last = body.LastIndexOf('\n');
                string pad = last >= 0 ? body.Substring(last + 1) : body;
                body = last >= 0 ? body.Substring(0, last).TrimEnd('\r') : "";
                if (pad.Trim().Length == 0 && pad.Length > 0) body = Regex.Replace(body, "(?m)^" + Regex.Escape(pad), "");
            }
            return "@\"" + body.Replace("\"", "\"\"") + "\"";
        }

        public static string Down(string code)
        {
            if (string.IsNullOrEmpty(code)) return code;
            Regex math = new Regex(@"\busing\s+static\s+System\.Math\s*;"), console = new Regex(@"\busing\s+static\s+System\.Console\s*;");
            bool m = math.IsMatch(code), c = console.IsMatch(code);
            return Down(console.Replace(math.Replace(code, ""), ""), m, c);
        }

        static string Down(string code, bool math, bool console)
        {
            StringBuilder sb = new StringBuilder();
            int at = 0;
            List<string> kept = new List<string>();
            foreach (Piece p in Read(code))
            {
                sb.Append(code, at, p.From - at);
                string t = code.Substring(p.From, p.To - p.From);
                if (p.Kind == '$') t = Formatted(t.Substring(2, Math.Max(0, t.Length - 3)), false, math, console);
                else if (p.Kind == '@') t = Formatted(t.Substring(3, Math.Max(0, t.Length - 4)), true, math, console);
                else if (p.Kind == 'r')
                {
                    int lines = t.Split('\n').Length;
                    t = Raw(t);
                    t += new string('\u0003', Math.Max(0, lines - t.Split('\n').Length));
                }
                sb.Append('\u0001').Append(kept.Count).Append('\u0002');
                kept.Add(t);
                at = p.To;
            }
            sb.Append(code, at, code.Length - at);
            string s = Words(sb.ToString(), math, console);
            if (kept.Exists(delegate(string t) { return t.IndexOf('\u0003') >= 0; })) for (int i = 0; i < kept.Count; i++) kept[i] = kept[i].Replace('\u0003', '\n');
            return Regex.Replace(s, "\u0001(\\d+)\u0002", delegate(Match m) { return kept[int.Parse(m.Groups[1].Value)]; });
        }

        const string Type = @"(?:[A-Za-z_][\w.]*(?:<[\w\s,.<>\[\]?]+>)?\??(?:\[[,\s]*\])*)";

        static string Words(string s, bool math, bool console)
        {
            s = Regex.Replace(s, @"(?<![\w.])nameof\s*\(\s*(?:[\w]+\s*\.\s*)*(\w+)\s*\)", "\"$1\"");
            s = Regex.Replace(s, @"(?<![\w.])(\d+(?:_\d+)+)", delegate(Match m) { return m.Value.Replace("_", ""); });
            s = Regex.Replace(s, @"(?<![\w.])(" + Type + @")\s+(\w+)\s*=\s*new\s*\(", delegate(Match m) { return Regex.IsMatch(m.Groups[1].Value, @"^(?:var|return|new|in|out|ref|await)$") ? m.Value : m.Groups[1].Value + " " + m.Groups[2].Value + " = new " + m.Groups[1].Value + "("; });
            s = Regex.Replace(s, @"(?m)([ \t]|^)([\w.]+(?:\[[^\[\]]*\])?)\s*\?\?=\s*([^;]+);", "$1$2 = $2 ?? ($3);");
            s = Regex.Replace(s, @"(?<![\w.])(int|long|double|float|decimal|bool|DateTime|TimeSpan|Guid|byte|short|uint|ulong)\.(TryParse(?:Exact)?)\s*\(((?:[^()]|\((?:[^()]|\([^()]*\))*\))*?)\bout\s+var\s+(\w+)", "$1.$2($3out $1 $4");
            s = Regex.Replace(s, @"\b(string|object|\w+<[^<>;()]*>|\w+\[\])\?(?=\s+\w+\s*[=;,)])", "$1");
            s = Regex.Replace(s, @"\bis\s+not\s+null\b", "!= null");
            s = Regex.Replace(s, @"\bis\s+null\b", "== null");
            s = Regex.Replace(s, @"(?m)^([ \t]*)(\w+(?:\.\w+)*)\?\.([^;\n]+;)", "$1if ($2 != null) $2.$3");
            s = Regex.Replace(s, @"(\w+(?:\.\w+|\[[^\[\]]*\])*)\?\.((?:ToString|Trim|TrimEnd|TrimStart|ToUpper|ToLower|ToUpperInvariant|ToLowerInvariant|Substring|Replace)\([^()]*\)|(?:Value|Name|InnerText|InnerXml|Text|Message)\b(?!\())", "($1 == null ? null : $1.$2)");
            s = Regex.Replace(s, @"(\w+(?:\.\w+|\[[^\[\]]*\])*)\?\.(Length\b|Count\b(?:\(\))?|IndexOf\([^()]*\))", "($1 == null ? (int?)null : $1.$2)");
            if (math)
            {
                s = Regex.Replace(s, @"(?<![\w.])(Abs|Acos|Asin|Atan|Atan2|Ceiling|Cos|Cosh|Exp|Floor|Log|Log10|Max|Min|Pow|Round|Sign|Sin|Sinh|Sqrt|Tan|Tanh|Truncate)\s*\(", "Math.$1(");
                s = Regex.Replace(s, @"(?<![\w.])PI\b", "Math.PI");
            }
            if (console) s = Regex.Replace(s, @"(?<![\w.])(WriteLine|Write|ReadLine)\s*\(", "Console.$1(");
            s = Keyed(s);
            s = Outs(s);
            s = Bodies(s);
            s = Usings(s);
            return s;
        }

        static string Keyed(string s)
        {
            Regex r = new Regex(@"(?<=[>)\w]\s*)\{(?=\s*\[[^\]]+\]\s*=[^=>])");
            for (int guard = 0; guard < 100; guard++)
            {
                Match m = r.Match(s);
                if (!m.Success) break;
                int close = Match(s, m.Index, '{', '}');
                if (close < 0) break;
                List<string> parts = new List<string>();
                int from = m.Index + 1, deep = 0;
                for (int i = from; i <= close; i++)
                {
                    char c = s[i];
                    if (i == close || c == ',' && deep == 0) { parts.Add(s.Substring(from, i - from)); from = i + 1; }
                    else if (c == '(' || c == '[' || c == '{') deep++;
                    else if (c == ')' || c == ']' || c == '}') deep--;
                }
                for (int k = 0; k < parts.Count; k++)
                {
                    int a = parts[k].IndexOf('['), b = a < 0 ? -1 : Match(parts[k], a, '[', ']'), e = b < 0 ? -1 : parts[k].IndexOf('=', b);
                    if (e > 0) parts[k] = parts[k].Substring(0, a) + "{ " + parts[k].Substring(a + 1, b - a - 1) + ", " + parts[k].Substring(e + 1).Trim() + " }";
                }
                s = s.Substring(0, m.Index) + "{ " + string.Join(",", parts.ToArray()) + " " + s.Substring(close);
            }
            return s;
        }

        static readonly Dictionary<string, Type> Short = new Dictionary<string, Type>(StringComparer.Ordinal) { { "int", typeof(int) }, { "double", typeof(double) }, { "long", typeof(long) }, { "float", typeof(float) }, { "decimal", typeof(decimal) }, { "bool", typeof(bool) }, { "byte", typeof(byte) }, { "short", typeof(short) }, { "char", typeof(char) }, { "uint", typeof(uint) }, { "ulong", typeof(ulong) }, { "string", typeof(string) }, { "object", typeof(object) } };

        static string Written(Type t)
        {
            foreach (KeyValuePair<string, Type> k in Short) if (k.Value == t) return k.Key;
            if (t.IsArray) { string e = Written(t.GetElementType()); return e == null ? null : e + "[]"; }
            if (t.IsGenericParameter || t.ContainsGenericParameters || t.IsPointer) return null;
            if (!t.IsGenericType) return "global::" + (t.FullName ?? "").Replace('+', '.');
            List<string> args = new List<string>();
            foreach (Type x in t.GetGenericArguments()) { string e = Written(x); if (e == null) return null; args.Add(e); }
            string n = t.GetGenericTypeDefinition().FullName;
            return "global::" + n.Substring(0, n.IndexOf('`')).Replace('+', '.') + "<" + string.Join(", ", args.ToArray()) + ">";
        }

        static string Given(string s, int at)
        {
            int deep = 0, i = at - 1, before = 0;
            for (; i >= 0; i--)
            {
                char c = s[i];
                if (c == ')' || c == ']' || c == '}') deep++;
                else if (c == '(' && deep == 0) break;
                else if (c == '(' || c == '[' || c == '{') deep--;
                else if (c == ',' && deep == 0) before++;
            }
            int close = i < 0 ? -1 : Match(s, i, '(', ')');
            if (close < 0) return null;
            int count = before + 1;
            deep = 0;
            for (int k = at; k < close; k++) { char c = s[k]; if (c == '(' || c == '[' || c == '{') deep++; else if (c == ')' || c == ']' || c == '}') deep--; else if (c == ',' && deep == 0) count++; }
            Match call = Regex.Match(s.Substring(0, i), @"(?:([\w.]+)\s*\.\s*)?(\w+)\s*$");
            if (!call.Success) return null;
            string on = call.Groups[1].Value, name = call.Groups[2].Value;
            if (name == "TryGetValue" || name == "TryRemove")
            {
                string own = on.Substring(on.LastIndexOf('.') + 1);
                Match made = Regex.Match(s, @"Dictionary\s*<([^;(){}=]+)>\s+" + Regex.Escape(own) + @"\b|\b" + Regex.Escape(own) + @"\s*=\s*new\s+\w*Dictionary\s*<([^;(){}=]+)>\s*[({]");
                if (own.Length == 0 || !made.Success) return null;
                string args = made.Groups[1].Success ? made.Groups[1].Value : made.Groups[2].Value;
                int d = 0;
                for (int k = 0; k < args.Length; k++) { if (args[k] == '<') d++; else if (args[k] == '>') d--; else if (args[k] == ',' && d == 0) return args.Substring(k + 1).Trim(); }
                return null;
            }
            Type fixedOn;
            Short.TryGetValue(on, out fixedOn);
            HashSet<Type> found = new HashSet<Type>();
            foreach (System.Reflection.Assembly a in new[] { typeof(string).Assembly, typeof(Uri).Assembly, typeof(System.Linq.Enumerable).Assembly, typeof(System.Drawing.Bitmap).Assembly, typeof(OldSharp).Assembly })
            {
                Type[] types;
                try { types = fixedOn != null ? new[] { fixedOn } : a.GetTypes(); } catch (System.Reflection.ReflectionTypeLoadException) { continue; }
                foreach (Type t in types)
                {
                    if (!t.IsPublic && !t.IsNestedPublic || fixedOn == null && on.Length > 0 && char.IsUpper(on[0]) && on.IndexOf('.') < 0 && t.Name != on && a != typeof(OldSharp).Assembly) continue;
                    foreach (System.Reflection.MethodInfo m in t.GetMethods())
                    {
                        if (m.Name != name) continue;
                        System.Reflection.ParameterInfo[] p = m.GetParameters();
                        if (p.Length == count && p[before].IsOut) found.Add(p[before].ParameterType.GetElementType());
                    }
                }
                if (fixedOn != null) break;
            }
            if (found.Count != 1) return null;
            foreach (Type t in found) return Written(t);
            return null;
        }

        static string Outs(string s)
        {
            Regex plain = new Regex(@"\bout\s+(?:var\s+(\w+)|(_))(?=\s*[,)])");
            int skip = 0, nr = 0;
            for (Match m = plain.Match(s); m.Success; m = plain.Match(s, skip))
            {
                string t = Declares(s, m.Index) ? null : Given(s, m.Index), n = m.Groups[1].Value;
                skip = m.Index + 4;
                if (t == null) continue;
                if (n.Length == 0 || n == "_") n = "unused" + ++nr;
                s = s.Substring(0, m.Index) + "out " + t + " " + n + s.Substring(m.Index + m.Length);
            }
            Regex r = new Regex(@"\bout\s+((?:global::)?" + Type + @")\s+(\w+)(?=\s*[,)])");
            for (int guard = 0; guard < 200; guard++)
            {
                Match m = null;
                foreach (Match x in r.Matches(s)) if (x.Groups[1].Value != "var" && !Declares(s, x.Index)) { m = x; break; }
                if (m == null) break;
                int at = Start(s, m.Index);
                if (at < 0) break;
                string said = m.Groups[1].Value + " " + m.Groups[2].Value + " = default(" + m.Groups[1].Value + "); ";
                s = s.Substring(0, m.Index) + "out " + m.Groups[2].Value + s.Substring(m.Index + m.Length);
                s = s.Insert(at, said);
            }
            return s;
        }

        static bool Declares(string s, int at)
        {
            int deep = 0, i = at;
            for (; i >= 0; i--) { if (s[i] == ')') deep++; else if (s[i] == '(') { if (deep == 0) break; deep--; } }
            int close = Match(s, i, '(', ')');
            if (i < 0 || close < 0) return true;
            int k = close + 1;
            while (k < s.Length && char.IsWhiteSpace(s[k])) k++;
            return k < s.Length && (s[k] == '{' || s[k] == '=' && k + 1 < s.Length && s[k + 1] == '>') && Regex.IsMatch(s.Substring(0, i), Type + @"\s+\w+(?:<[\w\s,]+>)?\s*$");
        }

        static int Start(string s, int at)
        {
            int deep = 0;
            for (int i = at - 1; i >= 0; i--)
            {
                char c = s[i];
                if (c == ')') deep++;
                else if (c == '(') deep--;
                else if (deep <= 0 && (c == ';' || c == '{' || c == '}'))
                {
                    string head = s.Substring(i + 1, at - i - 1);
                    if (c == ';' && Regex.IsMatch(s.Substring(0, i), @"\bfor\s*\([^;(){}]*$")) continue;
                    if (Regex.IsMatch(head, @"^\s*(?:else\b|while\b)")) return -1;
                    int k = i + 1;
                    while (k < at && char.IsWhiteSpace(s[k])) k++;
                    return k;
                }
            }
            return 0;
        }

        static int Match(string s, int i, char open, char close)
        {
            int deep = 0;
            for (; i >= 0 && i < s.Length; i++) { if (s[i] == open) deep++; else if (s[i] == close && --deep == 0) return i; }
            return -1;
        }

        static string Bodies(string s)
        {
            Regex method = new Regex(@"(?<=(?:^|[;{}\n])\s*)((?:(?:public|private|internal|protected|static|virtual|override|async)\s+)*)(" + Type + @")\s+(\w+)(\s*<[\w\s,]+>)?\s*(\((?:[^()]|\([^()]*\))*\))\s*=>\s*", RegexOptions.Multiline);
            for (int guard = 0; guard < 200; guard++)
            {
                Match m = method.Match(s);
                while (m.Success && Regex.IsMatch(m.Groups[2].Value, @"^(?:new|return|await|throw|else|in|case|delegate)$")) m = m.NextMatch();
                if (!m.Success) break;
                int from = m.Index + m.Length, end = End(s, from);
                if (end < 0) break;
                string body = s.Substring(from, end - from);
                bool nothing = m.Groups[2].Value == "void" || body.StartsWith("throw ", StringComparison.Ordinal);
                s = s.Substring(0, m.Index) + m.Groups[1].Value + m.Groups[2].Value + " " + m.Groups[3].Value + m.Groups[4].Value + m.Groups[5].Value + " { " + (nothing ? "" : "return ") + body + "; }" + s.Substring(end + 1);
            }
            Regex property = new Regex(@"((?:public|private|internal|protected|static)\s+(?:(?:static|override|virtual)\s+)*" + Type + @"\s+\w+)\s*=>\s*");
            for (int guard = 0; guard < 200; guard++)
            {
                Match m = property.Match(s);
                if (!m.Success) break;
                int from = m.Index + m.Length, end = End(s, from);
                if (end < 0) break;
                s = s.Substring(0, m.Index) + m.Groups[1].Value + " { get { return " + s.Substring(from, end - from) + "; } }" + s.Substring(end + 1);
            }
            return s;
        }

        static int End(string s, int i)
        {
            int deep = 0;
            for (; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '(' || c == '[' || c == '{') deep++;
                else if (c == ')' || c == ']' || c == '}') { if (--deep < 0) return -1; }
                else if (c == ';' && deep == 0) return i;
            }
            return -1;
        }

        static string Usings(string s)
        {
            Regex r = new Regex(@"(?m)^([ \t]*)using\s+((?:var|" + Type + @")\s+\w+\s*=\s*)");
            for (int guard = 0; guard < 50; guard++)
            {
                Match m = r.Match(s);
                if (!m.Success) break;
                int from = m.Index + m.Length, end = End(s, from);
                if (end < 0) break;
                int deep = 0, close = end + 1;
                for (; close < s.Length; close++) { if (s[close] == '{') deep++; else if (s[close] == '}' && --deep < 0) break; }
                s = s.Substring(0, m.Index) + m.Groups[1].Value + "using (" + m.Groups[2].Value + s.Substring(from, end - from) + ") {" + s.Substring(end + 1, close - end - 1) + "}" + s.Substring(close);
            }
            return s;
        }

        static readonly Regex Local = new Regex(@"\G\s*((?:(?:public|private|internal|protected|static|async|sealed|abstract|partial)\s+)*)(?:(class|struct|enum|interface)\s+\w+|(" + Type + @")\s+(\w+)\s*(?:<[\w\s,]+>)?\s*\((?:[^()]|\([^()]*\))*\)\s*(?:where\s[^{]+)?)\s*(?=\{)");

        public sealed class Moved { public string Name; public int First, Last; }

        public static string Outside(ref string code) { return Outside(ref code, null, null); }

        static string Lambda(Match m, string one)
        {
            int open = one.IndexOf('(', m.Groups[4].Index - m.Index), close = Match(one, open, '(', ')');
            string back = m.Groups[3].Value, name = m.Groups[4].Value, given = one.Substring(open + 1, close - open - 1).Trim();
            List<string> types = new List<string>(), pars = new List<string>();
            int from = 0, deep = 0;
            for (int i = 0; i <= given.Length && given.Length > 0; i++)
            {
                if (i == given.Length || given[i] == ',' && deep == 0)
                {
                    Match p = Regex.Match(given.Substring(from, i - from).Trim(), @"^(" + Type + @")\s+(\w+)$");
                    if (!p.Success) return null;
                    types.Add(p.Groups[1].Value);
                    pars.Add(p.Value);
                    from = i + 1;
                }
                else if (given[i] == '<' || given[i] == '(') deep++;
                else if (given[i] == '>' || given[i] == ')') deep--;
            }
            string type = back == "void" ? types.Count == 0 ? "Action" : "Action<" + string.Join(", ", types.ToArray()) + ">" : "Func<" + (types.Count > 0 ? string.Join(", ", types.ToArray()) + ", " : "") + back + ">";
            return type + " " + name + " = null; " + name + " = delegate(" + string.Join(", ", pars.ToArray()) + ") " + one.Substring(one.IndexOf('{', close)) + ";";
        }

        public static string Outside(ref string code, HashSet<string> inside, List<Moved> moved)
        {
            List<string> kept = new List<string>();
            StringBuilder flat = new StringBuilder();
            int at = 0;
            foreach (Piece p in Read(code)) { flat.Append(code, at, p.From - at).Append('\u0001').Append(kept.Count).Append('\u0002'); kept.Add(code.Substring(p.From, p.To - p.From)); at = p.To; }
            string s = flat.Append(code, at, code.Length - at).ToString();
            StringBuilder stay = new StringBuilder(), gone = new StringBuilder();
            int i = 0, from = 0, deep = 0;
            bool fresh = true;
            while (i < s.Length)
            {
                if (deep == 0 && fresh)
                {
                    Match m = Local.Match(s, i);
                    if (m.Success && !(m.Groups[3].Success && Regex.IsMatch(m.Groups[3].Value, @"^(?:new|return|else|await|throw|using|lock|if|for|foreach|while|switch|case)$")) && !Regex.IsMatch(m.Groups[4].Value, @"^(?:if|for|foreach|while|switch|using|lock|catch)$"))
                    {
                        int open = m.Index + m.Length, close = Match(s, open, '{', '}');
                        if (close > 0)
                        {
                            stay.Append(s, from, i - from);
                            string one = s.Substring(i, close + 1 - i), lambda = m.Groups[4].Success && inside != null && inside.Contains(m.Groups[4].Value) ? Lambda(m, one) : null;
                            if (lambda != null)
                            {
                                stay.Append(Regex.Match(one, @"^\s*").Value).Append(lambda);
                                i = from = close + 1;
                                continue;
                            }
                            int first = 1;
                            for (int k = 0; k < i + one.Length - one.TrimStart().Length; k++) if (s[k] == '\n') first++;
                            gone.Append("#line ").Append(first).Append(" \"program.cs\"\n");
                            if (moved != null) moved.Add(new Moved { Name = m.Groups[4].Value, First = first, Last = first + one.TrimStart().Split('\n').Length - 1 });
                            stay.Append(Regex.Replace(one, @"[^\n]", ""));
                            string lead = m.Groups[1].Value, body = one.TrimStart();
                            if (m.Groups[3].Success && lead.IndexOf("static", StringComparison.Ordinal) < 0) body = "static " + body;
                            gone.Append(body).Append('\n');
                            i = from = close + 1;
                            continue;
                        }
                    }
                }
                char c = s[i];
                if (c == '\u0001')
                {
                    int end = s.IndexOf('\u0002', i);
                    string held = kept[int.Parse(s.Substring(i + 1, end - i - 1))];
                    if (!held.StartsWith("//", StringComparison.Ordinal) && !held.StartsWith("/*", StringComparison.Ordinal)) fresh = false;
                    i = end + 1;
                    continue;
                }
                if (c == '{' || c == '(') deep++;
                else if (c == '}' || c == ')') deep--;
                if (!char.IsWhiteSpace(c)) fresh = c == ';' || c == '}';
                i++;
            }
            if (gone.Length == 0) return "";
            stay.Append(s, from, s.Length - from);
            MatchEvaluator back = delegate(Match m) { return kept[int.Parse(m.Groups[1].Value)]; };
            code = Regex.Replace(stay.ToString(), "\u0001(\\d+)\u0002", back);
            return Regex.Replace(gone.ToString(), "\u0001(\\d+)\u0002", back);
        }

        public static bool Inside(string errors, List<Moved> moved, HashSet<string> inside)
        {
            bool did = false;
            foreach (Match m in Regex.Matches(errors ?? "", @"line (\d+), column \d+: (?:CS0103|CS0120) "))
            {
                int n = int.Parse(m.Groups[1].Value);
                foreach (Moved x in moved) if (x.Name.Length > 0 && n >= x.First && n <= x.Last && inside.Add(x.Name)) did = true;
            }
            return did;
        }

        public static string Mend(string code, string errors)
        {
            string[] lines = code.Replace("\r\n", "\n").Split('\n');
            bool did = false;
            foreach (Match m in Regex.Matches(errors ?? "", @"line (\d+), column \d+: CS0121 [^\n]*System\.Math\.(Round|Floor|Ceiling|Truncate)\("))
            {
                int n = int.Parse(m.Groups[1].Value) - 1;
                if (n < 0 || n >= lines.Length) continue;
                string call = m.Groups[2].Value + "(", line = lines[n];
                for (int at = line.IndexOf(call, StringComparison.Ordinal); at >= 0; at = line.IndexOf(call, at + 1, StringComparison.Ordinal))
                {
                    int from = at + call.Length, deep = 0, k = from;
                    if (string.CompareOrdinal(line, from, "(double)(", 0, 9) == 0) continue;
                    for (; k < line.Length; k++) { char c = line[k]; if (c == '(' || c == '[') deep++; else if (c == ')' || c == ']') { if (deep-- == 0) break; } else if (c == ',' && deep == 0) break; }
                    line = line.Substring(0, from) + "(double)(" + line.Substring(from, k - from) + ")" + line.Substring(k);
                    did = true;
                }
                lines[n] = line;
            }
            string all = string.Join("\n", lines);
            foreach (Match m in Regex.Matches(errors ?? "", @"line (\d+), column \d+: CS0136 [^\n]*?['""\u2018\u201C](\w+)['""\u2019\u201D]"))
            {
                string other = Renamed(all, int.Parse(m.Groups[1].Value), m.Groups[2].Value);
                if (other == null) continue;
                all = other;
                did = true;
            }
            return did ? all : null;
        }

        static string Renamed(string code, int line, string name)
        {
            char[] c = code.ToCharArray();
            foreach (Piece p in Read(code)) for (int i = p.From; i < p.To; i++) if (c[i] != '\n' && c[i] != '\r') c[i] = ' ';
            string b = new string(c);
            int from = 0;
            for (int n = 1; n < line; n++) { from = b.IndexOf('\n', from) + 1; if (from == 0) return null; }
            int to = b.IndexOf('\n', from), at = -1;
            string row = b.Substring(from, (to < 0 ? b.Length : to) - from);
            foreach (Match m in Regex.Matches(row, @"(?<![\w.])(" + Type + @")\s+(" + name + @")\s*(?=[=;,)]|in\b)"))
                if (!Regex.IsMatch(m.Groups[1].Value, @"^(?:return|new|else|in|out|ref|await|throw|case|is|as)$")) { at = from + m.Groups[2].Index; break; }
            foreach (string way in new[] { @",\s*(" + name + @")\s*=(?![=>])", @"(?<![\w.])(" + name + @")\s*(?:=>|(?:,[^()=;]*)?\)\s*=>)" })
            {
                if (at >= 0) break;
                Match m = Regex.Match(row, way);
                if (m.Success) at = from + m.Groups[1].Index;
            }
            if (at < 0) return null;
            string fresh = name + "_2";
            for (int k = 3; Regex.IsMatch(b, @"\b" + fresh + @"\b"); k++) fresh = name + "_" + k;
            return Swap(code, at, Scope(b, at, name.Length), name, fresh);
        }

        static int Scope(string b, int at, int length)
        {
            int open = -1, deep = 0;
            for (int i = at - 1; i >= 0; i--)
            {
                if (b[i] == ')') deep++;
                else if (b[i] == '(') { if (deep == 0) { open = i; break; } deep--; }
                else if (deep == 0 && (b[i] == '{' || b[i] == '}')) break;
            }
            Regex arrow = new Regex(@"\G\s*=>\s*");
            Match bare = arrow.Match(b, at + length);
            if (bare.Success) return After(b, bare.Index + bare.Length);
            if (open >= 0)
            {
                int close = Match(b, open, '(', ')');
                if (close < 0) return b.Length;
                string head = b.Substring(0, open);
                if (Regex.IsMatch(head, @"\b(?:for|foreach|using|catch|fixed)\s*$")) return Done(b, close + 1);
                Match past = arrow.Match(b, close + 1);
                if (past.Success) return After(b, past.Index + past.Length);
                if (Regex.IsMatch(head, @"\bdelegate\s*$")) return Done(b, close + 1);
            }
            deep = 0;
            for (int i = at; i < b.Length; i++) if (b[i] == '{') deep++; else if (b[i] == '}' && --deep < 0) return i;
            return b.Length;
        }

        static int After(string b, int i)
        {
            if (i < b.Length && b[i] == '{') { int close = Match(b, i, '{', '}'); return close < 0 ? b.Length : close + 1; }
            int deep = 0;
            for (; i < b.Length; i++)
            {
                char c = b[i];
                if (c == '(' || c == '[' || c == '{') deep++;
                else if (c == ')' || c == ']' || c == '}') { if (--deep < 0) return i; }
                else if (deep == 0 && (c == ';' || c == ',')) return i;
            }
            return b.Length;
        }

        static int Done(string b, int i)
        {
            Regex other = new Regex(@"\G\s*else\b");
            while (true)
            {
                int deep = 0;
                for (; i < b.Length; i++)
                {
                    char c = b[i];
                    if (c == '(' || c == '[') deep++;
                    else if (c == ')' || c == ']') deep--;
                    else if (deep == 0 && c == ';') { i++; break; }
                    else if (deep == 0 && c == '{') { int close = Match(b, i, '{', '}'); if (close < 0) return b.Length; i = close + 1; break; }
                }
                Match m = other.Match(b, Math.Min(i, b.Length));
                if (!m.Success) return Math.Min(i, b.Length);
                i = m.Index + m.Length;
            }
        }

        static string Swap(string code, int at, int end, string name, string fresh)
        {
            Regex word = new Regex(@"(?<![\w.])" + name + @"(?!\w)");
            StringBuilder sb = new StringBuilder(code.Substring(0, at));
            int i = at;
            foreach (Piece p in Read(code))
            {
                if (p.To <= at) continue;
                if (p.From >= end) break;
                sb.Append(word.Replace(code.Substring(i, p.From - i), fresh));
                string t = code.Substring(p.From, p.To - p.From);
                if (p.Kind == '$' || p.Kind == '@')
                {
                    StringBuilder text = new StringBuilder();
                    int k = 0;
                    while (k < t.Length)
                    {
                        if (t[k] == '{' && k + 1 < t.Length && t[k + 1] == '{') { text.Append("{{"); k += 2; continue; }
                        if (t[k] != '{') { text.Append(t[k++]); continue; }
                        int shut = Hole(t, k + 1);
                        string inner = t.Substring(k + 1, Math.Max(0, shut - k - 2));
                        text.Append('{').Append(Swap(inner, 0, inner.Length, name, fresh)).Append(t, k + 1 + inner.Length, shut - k - 1 - inner.Length);
                        k = shut;
                    }
                    t = text.ToString();
                }
                sb.Append(t);
                i = p.To;
            }
            return sb.Append(word.Replace(code.Substring(i, Math.Max(0, end - i)), fresh)).Append(code.Substring(Math.Max(i, end))).ToString();
        }
    }
}
