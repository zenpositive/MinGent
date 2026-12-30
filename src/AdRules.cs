using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class AdRules
    {
        [Flags]
        public enum Kind
        {
            Script = 1, Image = 2, Style = 4, Fetch = 8, Frame = 16, Media = 32, Font = 64, Ping = 128, Socket = 256, Object = 512, Other = 1024, Popup = 2048,
            Page = 4096, NoGeneric = 8192, NoHiding = 16384, NoOwn = 32768,
            Plain = Script | Image | Style | Fetch | Frame | Media | Font | Ping | Socket | Object | Other
        }

        public sealed class Verdict
        {
            public bool Block;
            public string Stand, By;
        }

        sealed class Rule
        {
            public string Text;
            public string[] Bits;
            public Regex Re;
            public bool Host, Left, Right, Allow, Important, Case, Own, Extra;
            public Kind Types;
            public int Party, Way;
            public Names On, Off, To, NotTo, Deny;
            public string Stand;
        }

        public sealed class Names
        {
            readonly HashSet<ulong> all = new HashSet<ulong>();
            public int Count { get { return all.Count; } }
            public void Add(string name) { all.Add(Hash(name, 0, name.Length)); }
            public bool Has(ulong[] of) { for (int i = 0; i < of.Length; i++) if (all.Contains(of[i])) return true; return false; }
            public bool Has(ulong one) { return all.Contains(one); }
            public IEnumerable<ulong> Each { get { return all; } }
        }

        public sealed class Host
        {
            public string Name, Site;
            public ulong[] Up, Wide;
        }

        readonly Names plain = new Names(), plainThird = new Names();
        readonly Dictionary<ulong, List<Rule>> byWord = new Dictionary<ulong, List<Rule>>(), byPlace = new Dictionary<ulong, List<Rule>>();
        readonly List<Rule> loose = new List<Rule>();
        readonly HashSet<string> gone = new HashSet<string>();
        readonly Suffixes suffixes;
        readonly Dictionary<string, Host> hosts = new Dictionary<string, Host>();
        readonly AdHide hide = new AdHide();
        public int Count { get; private set; }
        public AdHide Hide { get { return hide; } }

        public AdRules(Suffixes suffixes) { this.suffixes = suffixes ?? new Suffixes(null); }

        public static ulong Hash(string s, int from, int to)
        {
            ulong h = 14695981039346656037UL;
            for (int i = from; i < to; i++) { char c = s[i]; if (c >= 'A' && c <= 'Z') c = (char)(c + 32); h = (h ^ c) * 1099511628211UL; }
            return h;
        }

        public Host Of(string name)
        {
            Host h;
            name = (name ?? "").ToLowerInvariant();
            lock (hosts) if (hosts.TryGetValue(name, out h)) return h;
            h = new Host { Name = name, Site = suffixes.Site(name) };
            List<ulong> up = new List<ulong>(), wide = new List<ulong>();
            int stem = h.Site.IndexOf('.'), end = h.Site.Length > 0 && stem > 0 ? name.Length - (h.Site.Length - stem) : -1;
            for (int at = 0; at >= 0 && at < name.Length; at = name.IndexOf('.', at) + 1)
            {
                up.Add(Hash(name, at, name.Length));
                if (end > at) wide.Add(Hash(name.Substring(at, end - at) + ".*", 0, end - at + 2));
                if (name.IndexOf('.', at) < 0) break;
            }
            h.Up = up.ToArray();
            wide.AddRange(up);
            h.Wide = wide.ToArray();
            lock (hosts) { if (hosts.Count > 3000) hosts.Clear(); hosts[name] = h; }
            return h;
        }

        public static string HostName(string url)
        {
            int at = (url ?? "").IndexOf("://", StringComparison.Ordinal);
            if (at < 0) return "";
            at += 3;
            int to = at;
            while (to < url.Length && url[to] != '/' && url[to] != '?' && url[to] != '#') to++;
            int user = url.LastIndexOf('@', to - 1, to - at);
            if (user >= at) at = user + 1;
            int port = url.IndexOf(':', at, to - at);
            if (port > 0 && url[at] != '[') to = port;
            return url.Substring(at, to - at).TrimEnd('.').ToLowerInvariant();
        }


        static readonly HashSet<string> Yes = new HashSet<string> { "ext_ublock", "env_chromium", "cap_user_stylesheet", "env_edge", "env_legacy_none" };

        static bool Holds(string test)
        {
            foreach (string any in Regex.Split(test, @"\|\|"))
            {
                bool all = true;
                foreach (string one in Regex.Split(any, "&&"))
                {
                    string w = one.Trim('(', ')', ' ');
                    bool not = w.StartsWith("!", StringComparison.Ordinal);
                    if (Yes.Contains(w.TrimStart('!').Trim('(', ')', ' ')) == not) all = false;
                }
                if (all) return true;
            }
            return false;
        }

        static IEnumerable<string> Lines(string text)
        {
            Stack<bool> open = new Stack<bool>();
            bool on = true;
            using (StringReader r = new StringReader(text ?? ""))
            {
                string l;
                while ((l = r.ReadLine()) != null)
                {
                    if (l.Length == 0) continue;
                    if (l[0] == '!')
                    {
                        if (l.StartsWith("!#if ", StringComparison.Ordinal)) { open.Push(on); on = on && Holds(l.Substring(5).Trim()); }
                        else if (l.StartsWith("!#else", StringComparison.Ordinal) && open.Count > 0) on = open.Peek() && !on;
                        else if (l.StartsWith("!#endif", StringComparison.Ordinal) && open.Count > 0) on = open.Pop();
                        continue;
                    }
                    if (on) yield return l.Trim();
                }
            }
        }

        public void Read(IList<KeyValuePair<string, bool>> lists)
        {
            List<Rule> all = new List<Rule>();
            foreach (KeyValuePair<string, bool> list in lists)
                foreach (string l in Lines(list.Key))
                {
                    if (l.Length < 3 || l[0] == '[' || l[0] == '#' && l.Length > 1 && l[1] == ' ') continue;
                    if (hide.Take(l, list.Value)) { Count++; continue; }
                    int bad = l.IndexOf("badfilter", StringComparison.Ordinal);
                    if (bad > 0 && (l[bad - 1] == ',' || l[bad - 1] == '$')) { gone.Add(Same(l.Remove(bad, 9))); continue; }
                }
            foreach (KeyValuePair<string, bool> list in lists)
                foreach (string l in Lines(list.Key))
                {
                    if (l.Length < 3 || l[0] == '[' || l[0] == '#' && l.Length > 1 && l[1] == ' ' || AdHide.Is(l) || l.IndexOf("badfilter", StringComparison.Ordinal) > 0) continue;
                    if (gone.Count > 0 && gone.Contains(Same(l))) continue;
                    Rule r;
                    if (Parse(l, list.Value, out r)) { Count++; if (r != null) all.Add(r); }
                }
            Index(all);
        }

        static readonly Dictionary<string, string> Short = new Dictionary<string, string>
        {
            { "third-party", "3p" }, { "~first-party", "3p" }, { "~1p", "3p" }, { "first-party", "1p" }, { "~third-party", "1p" }, { "~3p", "1p" }, { "xmlhttprequest", "xhr" }, { "~xmlhttprequest", "~xhr" }, { "stylesheet", "css" }, { "~stylesheet", "~css" },
            { "subdocument", "frame" }, { "~subdocument", "~frame" }, { "document", "doc" }, { "generichide", "ghide" }, { "elemhide", "ehide" }, { "specifichide", "shide" }, { "domain", "from" }, { "beacon", "ping" }, { "popunder", "popup" }
        };

        static string Same(string l)
        {
            int at = l.LastIndexOf('$');
            if (at < 0 || l[0] == '/' && l[l.Length - 1] == '/') return l;
            List<string> o = new List<string>();
            foreach (string part in l.Substring(at + 1).Split(','))
            {
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                string n = eq < 0 ? part : part.Substring(0, eq), s;
                if (Short.TryGetValue(n, out s)) n = s;
                if (eq < 0) { o.Add(n); continue; }
                string[] v = part.Substring(eq + 1).Split('|');
                Array.Sort(v, StringComparer.Ordinal);
                o.Add(n + "=" + string.Join("|", v));
            }
            o.Sort(StringComparer.Ordinal);
            return l.Substring(0, at) + (o.Count > 0 ? "$" + string.Join(",", o.ToArray()) : "");
        }

        static readonly Dictionary<string, Kind> TypeNames = Types();

        static Dictionary<string, Kind> Types()
        {
            Dictionary<string, Kind> d = new Dictionary<string, Kind>();
            Action<Kind, string> add = delegate(Kind k, string names) { foreach (string n in names.Split(' ')) d[n] = k; };
            add(Kind.Script, "script"); add(Kind.Image, "image background"); add(Kind.Style, "stylesheet css"); add(Kind.Fetch, "xmlhttprequest xhr"); add(Kind.Frame, "subdocument frame"); add(Kind.Media, "media");
            add(Kind.Font, "font"); add(Kind.Ping, "ping beacon"); add(Kind.Socket, "websocket"); add(Kind.Object, "object object-subrequest"); add(Kind.Other, "other"); add(Kind.Popup, "popup popunder");
            add(Kind.Page, "document doc"); add(Kind.NoGeneric, "generichide ghide"); add(Kind.NoHiding, "elemhide ehide"); add(Kind.NoOwn, "specifichide shide");
            return d;
        }

        static readonly Regex Options = new Regex(@"^~?[a-z0-9_-]+(=|,|$)", RegexOptions.CultureInvariant);

        bool Parse(string l, bool own, out Rule r)
        {
            r = null;
            bool allow = l.StartsWith("@@", StringComparison.Ordinal);
            string body = allow ? l.Substring(2) : l, options = null;
            int dollar = -1;
            for (int i = body.LastIndexOf('$'); i >= 0; i = i > 0 ? body.LastIndexOf('$', i - 1) : -1)
                if ((i == 0 || body[i - 1] != '\\') && i + 1 < body.Length && Options.IsMatch(body.Substring(i + 1, Math.Min(40, body.Length - i - 1)))) { dollar = i; break; }
            if (dollar >= 0 && body[0] == '/' && body[body.Length - 1] == '/' && body.IndexOf("/$", StringComparison.Ordinal) != dollar - 1) dollar = -1;
            if (dollar >= 0) { options = body.Substring(dollar + 1); body = body.Substring(0, dollar); }
            if (options == null && !allow && body.StartsWith("||", StringComparison.Ordinal) && body.EndsWith("^", StringComparison.Ordinal) && Name(body, 2, body.Length - 1)) { plain.Add(body.Substring(2, body.Length - 3)); return true; }
            Rule x = new Rule { Allow = allow, Text = l, Extra = own };
            Kind yes = 0, no = 0;
            if (options != null)
                foreach (string part in Regex.Split(options, @"(?<!\\),"))
                {
                    string o = part.Trim(), v = null;
                    int eq = o.IndexOf('=');
                    if (eq > 0) { v = o.Substring(eq + 1); o = o.Substring(0, eq); }
                    bool not = o.StartsWith("~", StringComparison.Ordinal);
                    string n = not ? o.Substring(1) : o;
                    Kind k;
                    if (n.Length == 0 || n.Trim('_').Length == 0) continue;
                    if (v == null && TypeNames.TryGetValue(n, out k)) { if (not) no |= k; else yes |= k; continue; }
                    switch (n)
                    {
                        case "third-party": case "3p": x.Party = not ? 1 : 3; break;
                        case "first-party": case "1p": x.Party = not ? 3 : 1; break;
                        case "strict1p": x.Party = 2; break;
                        case "strict3p": x.Party = 4; break;
                        case "important": x.Important = true; break;
                        case "match-case": x.Case = true; break;
                        case "all": yes |= Kind.Plain | Kind.Popup | Kind.Page; break;
                        case "domain": case "from": if (!Places(v, ref x.On, ref x.Off)) return false; break;
                        case "to": if (!Places(v, ref x.To, ref x.NotTo)) return false; break;
                        case "denyallow": { Names none = null; if (!Places(v, ref x.Deny, ref none)) return false; break; }
                        case "method": { x.Way = Ways(v); if (x.Way == 0) return false; break; }
                        case "redirect": case "redirect-rule": case "rewrite":
                            if (v == null) { if (allow) return false; break; }
                            x.Stand = (n == "redirect-rule" ? "?" : "") + Regex.Replace(v, @":\d+$|^abp-resource:", "");
                            if (allow) return false;
                            break;
                        case "empty": x.Stand = "nooptext"; break;
                        case "mp4": x.Stand = "noopmp4-1s"; yes |= Kind.Media; break;
                        case "reason": break;
                        default: return false;
                    }
                }
            x.Types = yes != 0 ? yes : Kind.Plain & ~no;
            if (yes != 0 && no != 0) x.Types &= ~no;
            if (x.Types == 0) return false;
            if (!allow && (x.Types & (Kind.Plain | Kind.Popup)) == 0) return false;
            if (body == "*" || body.Length == 0) { x.Bits = new string[0]; }
            else if (body.Length > 2 && body[0] == '/' && body[body.Length - 1] == '/')
            {
                try { x.Re = new Regex(body.Substring(1, body.Length - 2), RegexOptions.CultureInvariant | (x.Case ? 0 : RegexOptions.IgnoreCase)); }
                catch (ArgumentException) { return false; }
            }
            else
            {
                if (body.StartsWith("||", StringComparison.Ordinal)) { x.Host = true; body = body.Substring(2); }
                else if (body[0] == '|') { x.Left = true; body = body.Substring(1); }
                if (body.EndsWith("|", StringComparison.Ordinal)) { x.Right = true; body = body.Substring(0, body.Length - 1); }
                if (body.Length == 0) return false;
                if (body[0] == '*' ) { x.Left = false; x.Host = false; }
                if (body[body.Length - 1] == '*') x.Right = false;
                x.Bits = (x.Case ? body : body.ToLowerInvariant()).Split(new[] { '*' }, StringSplitOptions.RemoveEmptyEntries);
            }
            x.Own = x.On != null;
            if (!allow && x.Host && x.Party == 3 && x.Types == Kind.Plain && x.Bits.Length == 1 && x.On == null && x.Off == null && x.To == null && x.NotTo == null && x.Deny == null && x.Way == 0 && x.Stand == null && !x.Important && !x.Right
                && x.Bits[0].EndsWith("^", StringComparison.Ordinal) && Name(x.Bits[0], 0, x.Bits[0].Length - 1)) { plainThird.Add(x.Bits[0].Substring(0, x.Bits[0].Length - 1)); return true; }
            r = x;
            return true;
        }

        static bool Name(string s, int from, int to)
        {
            if (to <= from) return false;
            for (int i = from; i < to; i++) { char c = s[i]; if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '.' || c == '-' || c == '_')) return false; }
            return true;
        }

        static int Ways(string v)
        {
            int w = 0;
            foreach (string m in (v ?? "").ToLowerInvariant().Split('|')) w |= m == "get" ? 1 : m == "post" ? 2 : m == "head" ? 4 : m == "put" ? 8 : 0;
            return w;
        }

        static bool Places(string v, ref Names yes, ref Names no)
        {
            bool odd = false;
            foreach (string part in (v ?? "").Split('|'))
            {
                string d = part.Trim().ToLowerInvariant();
                if (d.Length == 0) continue;
                bool not = d[0] == '~';
                if (not) d = d.Substring(1);
                if (d.Length == 0 || d[0] == '/' || d.IndexOf('*') >= 0 && !d.EndsWith(".*", StringComparison.Ordinal)) { if (!not) odd = true; continue; }
                if (not) { if (no == null) no = new Names(); no.Add(d); }
                else { if (yes == null) yes = new Names(); yes.Add(d); }
            }
            return yes != null || no != null || !odd && false;
        }


        static bool Part(char c) { return c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '%' || c >= 'A' && c <= 'Z'; }

        static List<ulong> Words(Rule r)
        {
            List<ulong> l = new List<ulong>();
            if (r.Re != null)
            {
                foreach (Match m in Regex.Matches(r.Text.Substring(r.Allow ? 2 : 0), @"(?<=^\/|\\\/|\\\.|\^https?:\\\/\\\/|[-_=&](?!\*|\+|\?|\{))([a-z0-9]{4,})(?=\\\/|\\\.|\\\?|[-_=&])")) if (r.Text.IndexOf('|') < 0 && r.Text.IndexOf("(?!", StringComparison.Ordinal) < 0 && r.Text.IndexOf('[') < 0) l.Add(Hash(m.Value, 0, m.Length));
                return l;
            }
            for (int b = 0; b < r.Bits.Length; b++)
            {
                string s = r.Bits[b];
                for (int i = 0; i < s.Length; )
                {
                    if (!Part(s[i])) { i++; continue; }
                    int from = i;
                    while (i < s.Length && Part(s[i])) i++;
                    bool open = from == 0 && !(b == 0 && (r.Host || r.Left)), loose = i == s.Length && !(b == r.Bits.Length - 1 && r.Right);
                    if (!open && !loose && i - from > 1) l.Add(Hash(s, from, i));
                }
            }
            return l;
        }

        void Index(List<Rule> all)
        {
            Dictionary<ulong, int> often = new Dictionary<ulong, int>();
            List<List<ulong>> words = all.ConvertAll<List<ulong>>(Words);
            foreach (string common in new[] { "http", "https", "www", "com", "net", "org", "js", "css", "html", "php", "png", "jpg", "gif", "json", "ads", "ad", "id", "min", "static", "assets", "images", "img", "script", "scripts", "api", "v1", "v2", "cdn", "index", "get" }) often[Hash(common, 0, common.Length)] = 400;
            foreach (List<ulong> l in words) foreach (ulong w in l) { int n; often.TryGetValue(w, out n); often[w] = n + 1; }
            for (int i = 0; i < all.Count; i++)
            {
                Rule r = all[i];
                ulong best = 0;
                int least = int.MaxValue;
                foreach (ulong w in words[i]) if (often[w] < least) { least = often[w]; best = w; }
                if (r.On != null && r.On.Count <= 60 && (least > 60 || least == int.MaxValue)) { foreach (ulong p in r.On.Each) Add(byPlace, p, r); continue; }
                if (least == int.MaxValue) loose.Add(r); else Add(byWord, best, r);
            }
            loose.TrimExcess();
        }

        static void Add(Dictionary<ulong, List<Rule>> to, ulong key, Rule r)
        {
            List<Rule> l;
            if (!to.TryGetValue(key, out l)) to[key] = l = new List<Rule>(1);
            l.Add(r);
        }


        static bool Mark(char c) { return !(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c >= 'A' && c <= 'Z' || c == '_' || c == '-' || c == '.' || c == '%' || c > 127); }

        static int Fits(string u, string bit, int at)
        {
            for (int i = 0; i < bit.Length; i++, at++)
            {
                char c = bit[i];
                if (c == '^')
                {
                    if (at >= u.Length) return i == bit.Length - 1 ? at : -1;
                    if (!Mark(u[at])) return -1;
                }
                else if (at >= u.Length || u[at] != c) return -1;
            }
            return at;
        }

        static int Next(string u, string bit, int from)
        {
            int mark = bit.IndexOf('^');
            if (mark < 0) { int p = u.IndexOf(bit, from, StringComparison.Ordinal); return p < 0 ? -1 : p + bit.Length; }
            string head = mark > 0 ? bit.Substring(0, mark) : null;
            for (int i = from; i <= u.Length; i++)
            {
                if (head != null) { i = u.IndexOf(head, i, StringComparison.Ordinal); if (i < 0) return -1; }
                int e = Fits(u, bit, i);
                if (e >= 0) return e;
            }
            return -1;
        }

        static bool Follows(string u, Rule r, int first, int at)
        {
            for (int b = first; b < r.Bits.Length; b++)
            {
                if (r.Right && b == r.Bits.Length - 1)
                {
                    string s = r.Bits[b];
                    int start = u.Length - s.Length;
                    return start >= at && Fits(u, s, start) == u.Length || s[s.Length - 1] == '^' && start + 1 >= at && start + 1 >= 0 && Fits(u, s, start + 1) == u.Length;
                }
                at = Next(u, r.Bits[b], at);
                if (at < 0) return false;
            }
            return !r.Right || r.Bits.Length <= first && at == u.Length || r.Bits.Length > first;
        }

        static bool Address(Ask q, Rule r)
        {
            string u = r.Case ? q.Url : q.Low;
            if (r.Re != null) return r.Re.IsMatch(q.Url);
            if (r.Bits.Length == 0) return true;
            if (r.Left) { int e = Fits(u, r.Bits[0], 0); return e >= 0 && (r.Bits.Length > 1 ? Follows(u, r, 1, e) : !r.Right || e == u.Length); }
            if (r.Host)
            {
                for (int at = q.From; at >= 0 && at < q.To; )
                {
                    int e = Fits(u, r.Bits[0], at);
                    if (e >= 0 && (r.Bits.Length > 1 ? Follows(u, r, 1, e) : !r.Right || e == u.Length)) return true;
                    at = u.IndexOf('.', at, q.To - at) + 1;
                    if (at == 0) break;
                }
                return false;
            }
            return Follows(u, r, 0, 0);
        }

        sealed class Ask
        {
            public string Url, Low;
            public int From, To, Way;
            public Kind Type;
            public Host Asked, Place, Top;
            public bool Third;
        }

        bool Counts(Ask q, Rule r)
        {
            if ((r.Types & q.Type) == 0) return false;
            if (r.Party != 0)
            {
                if (r.Party == 1 && q.Third || r.Party == 3 && !q.Third) return false;
                if (r.Party == 2 && q.Asked.Name != q.Place.Name || r.Party == 4 && q.Asked.Name == q.Place.Name) return false;
            }
            if (r.Way != 0 && (r.Way & q.Way) == 0) return false;
            if (r.On != null && !r.On.Has(q.Place.Wide)) return false;
            if (r.Off != null && r.Off.Has(q.Place.Wide)) return false;
            if (r.To != null && !r.To.Has(q.Asked.Wide) || r.NotTo != null && r.NotTo.Has(q.Asked.Wide)) return false;
            if (r.Deny != null && r.Deny.Has(q.Asked.Up)) return false;
            return Address(q, r);
        }

        void Under(Ask q, Predicate<Rule> each)
        {
            List<Rule> l;
            foreach (ulong p in q.Place.Wide) if (byPlace.TryGetValue(p, out l)) foreach (Rule r in l) if (!each(r)) return;
            string u = q.Low;
            for (int i = 0; i < u.Length; )
            {
                if (!Part(u[i])) { i++; continue; }
                ulong h = 14695981039346656037UL;
                int from = i;
                for (; i < u.Length && Part(u[i]); i++) h = (h ^ u[i]) * 1099511628211UL;
                if (i - from > 1 && byWord.TryGetValue(h, out l)) foreach (Rule r in l) if (!each(r)) return;
            }
            foreach (Rule r in loose) if (!each(r)) return;
        }

        Ask Make(string url, string place, Kind type, string method)
        {
            Ask q = new Ask { Url = url, Low = url.ToLowerInvariant(), Type = type, Way = Ways(method ?? "get") };
            string name = HostName(url);
            q.From = q.Low.IndexOf("://", StringComparison.Ordinal) + 3;
            int at = name.Length > 0 ? q.Low.IndexOf(name, q.From, StringComparison.Ordinal) : -1;
            if (at > 0) q.From = at;
            q.To = q.From + name.Length;
            q.Asked = Of(name);
            q.Place = Of(place);
            q.Third = q.Place.Name.Length == 0 || q.Asked.Site != q.Place.Site;
            return q;
        }

        public Verdict Judge(string url, string place, Kind type, string method, bool careful)
        {
            Verdict v = new Verdict();
            if (url == null || url.Length > 60000 || url.IndexOf("://", StringComparison.Ordinal) < 2) return v;
            Ask q = Make(url, place, type, method);
            if (q.Asked.Name.Length == 0) return v;
            bool mild = careful && !q.Third;
            Rule block = null, allow = null, stand = null;
            string known = null;
            if (!mild && (type & Kind.Plain) != 0)
                foreach (ulong h in q.Asked.Up) { if (plain.Has(h) || q.Third && plainThird.Has(h)) { known = "||" + q.Asked.Name + "^"; break; } }
            Under(q, delegate(Rule r)
            {
                if (r.Allow ? allow != null || r.Types == Kind.Page : (block != null && (block.Important || !r.Important) || mild && !(r.Own && r.Extra)) && r.Stand == null) return true;
                if (!r.Allow && mild && !(r.Own && r.Extra)) return true;
                if (!Counts(q, r)) return true;
                if (r.Allow) allow = r;
                else
                {
                    if (r.Stand != null && (stand == null || stand.Stand[0] == '?' && r.Stand[0] != '?')) stand = r;
                    if ((r.Stand == null || r.Stand[0] != '?') && (block == null || r.Important && !block.Important)) block = r;
                }
                return true;
            });
            if (block == null && known == null) return v;
            if (allow != null && (block == null || !block.Important)) { v.By = allow.Text; return v; }
            v.Block = true;
            v.By = block != null ? block.Text : known;
            if (stand != null && stand.Stand.TrimStart('?') != "none") v.Stand = stand.Stand.TrimStart('?');
            return v;
        }

        public Kind Spared(string url)
        {
            Kind k = 0;
            foreach (Kind one in new[] { Kind.Page, Kind.NoGeneric, Kind.NoHiding, Kind.NoOwn })
            {
                Ask q = Make(url, HostName(url), one, "get");
                Under(q, delegate(Rule r) { if (r.Allow && Counts(q, r)) { k |= one; return false; } return true; });
            }
            return k;
        }
    }

    sealed class Suffixes
    {
        readonly HashSet<string> plain = new HashSet<string>(), wild = new HashSet<string>(), not = new HashSet<string>();
        static readonly Regex Common = new Regex(@"^(co|com|net|org|gov|edu|ac|or|ne|go|gen|mil|nom|gob|gouv|govt|school|sch|ltd|plc|me|web|biz|info|asn|id)\.[a-z]{2}$", RegexOptions.CultureInvariant);

        public Suffixes(string text)
        {
            foreach (string line in (text ?? "").Split('\n'))
            {
                string l = line.Trim();
                if (l.Length == 0 || l.StartsWith("//", StringComparison.Ordinal)) continue;
                int space = l.IndexOfAny(new[] { ' ', '\t' });
                if (space > 0) l = l.Substring(0, space);
                if (l[0] == '!') { Put(not, l.Substring(1)); continue; }
                if (l.StartsWith("*.", StringComparison.Ordinal)) { Put(wild, l.Substring(2)); continue; }
                Put(plain, l);
            }
        }

        static void Put(HashSet<string> to, string name)
        {
            foreach (char c in name) if (c > 127) { try { name = new IdnMapping().GetAscii(name); } catch (ArgumentException) { return; } break; }
            to.Add(name);
        }

        public string Site(string host)
        {
            if (string.IsNullOrEmpty(host) || host[0] == '[' || Regex.IsMatch(host, @"^\d+(\.\d+){3}$")) return host ?? "";
            string prior = "";
            for (int at = 0; ; )
            {
                string rest = host.Substring(at);
                int dot = rest.IndexOf('.');
                if (dot < 0) return prior.Length > 0 ? prior : host;
                if (not.Contains(rest)) return rest;
                if (plain.Contains(rest) || wild.Contains(rest.Substring(dot + 1)) || plain.Count == 0 && Common.IsMatch(rest)) return prior.Length > 0 ? prior : host;
                prior = rest;
                at += dot + 1;
            }
        }
    }
}
