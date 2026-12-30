using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class AdHide
    {
        const char Style = '\u0001';
        enum Sort : byte { Css, Steps, Helper, NoCss, NoHelper }

        struct Item { public Sort Sort; public string Text; public ulong[] Not; public bool Own; }

        readonly List<Item> items = new List<Item>();
        readonly List<ulong> keys = new List<ulong>();
        readonly List<int> values = new List<int>();
        readonly HashSet<string> never = new HashSet<string>(), names = new HashSet<string>(), bare = new HashSet<string>();
        readonly List<KeyValuePair<string, string>> longer = new List<KeyValuePair<string, string>>();
        readonly Dictionary<string, string> shared = new Dictionary<string, string>();
        ulong[] key;
        int[] value;
        string everywhere;

        static readonly Regex Split = new Regex(@"^([^\s""^|@!$]*?|/.*?/)(#@?\$?\??#)(.+)$", RegexOptions.CultureInvariant);
        static readonly Regex Steps = new Regex(@":(has-text|contains|-abp-contains|-abp-has|upward|nth-ancestor|matches-css|matches-css-before|matches-css-after|matches-path|matches-attr|matches-media|matches-prop|min-text-length|others|xpath|watch-attr|remove|remove-attr|remove-class|if|if-not|shadow|-abp-properties)\(", RegexOptions.CultureInvariant);

        static readonly HashSet<string> Refused = new HashSet<string> { "rpnt", "replace-node-text", "trusted-rpnt", "trusted-replace-node-text", "trusted-create-html", "trusted-override-element-method" };

        static readonly Dictionary<string, string> Alias = Names(
            "set=set-constant,trusted-set=set-constant,trusted-set-constant=set-constant,aopr=abort-on-property-read,aopw=abort-on-property-write,acs=abort-current-script,acis=abort-current-script,abort-current-inline-script=abort-current-script,aost=abort-on-stack-trace,"
            + "rmnt=remove-node-text,nowoif=prevent-window-open,window.open-defuser=prevent-window-open,no-window-open-if=prevent-window-open,nostif=prevent-setTimeout,setTimeout-defuser=prevent-setTimeout,no-setTimeout-if=prevent-setTimeout,"
            + "nosiif=prevent-setInterval,setInterval-defuser=prevent-setInterval,no-setInterval-if=prevent-setInterval,norafif=prevent-requestAnimationFrame,no-requestAnimationFrame-if=prevent-requestAnimationFrame,aeld=prevent-addEventListener,addEventListener-defuser=prevent-addEventListener,"
            + "no-fetch-if=prevent-fetch,trusted-prevent-fetch=prevent-fetch,no-xhr-if=prevent-xhr,trusted-prevent-xhr=prevent-xhr,nano-sib=adjust-setInterval,nano-setInterval-booster=adjust-setInterval,nano-stb=adjust-setTimeout,nano-setTimeout-booster=adjust-setTimeout,"
            + "prevent-eval-if=noeval-if,silent-noeval=noeval,ra=remove-attr,rc=remove-class,trusted-set-attr=set-attr,cookie-remover=remove-cookie,trusted-set-cookie=set-cookie,set-cookie-reload=set-cookie,trusted-set-cookie-reload=set-cookie,"
            + "trusted-set-local-storage-item=set-local-storage-item,trusted-set-session-storage-item=set-session-storage-item,trusted-rpfr=replace-fetch-response,trusted-replace-fetch-response=replace-fetch-response,trusted-replace-xhr-response=replace-xhr-response,"
            + "trusted-json-edit=json-edit,trusted-json-edit-fetch-response=json-edit-fetch-response,trusted-json-edit-xhr-response=json-edit-xhr-response,trusted-jsonl-edit-xhr-response=jsonl-edit-xhr-response,trusted-json-edit-fetch-request=json-edit-fetch-request,"
            + "trusted-edit-inbound-object=edit-inbound-object,edit-inbound-object=edit-inbound-object,trusted-replace-argument=replace-argument,trusted-replace-outbound-text=replace-outbound-text,trusted-suppress-native-method=suppress-native-method,trusted-prevent-dom-bypass=prevent-dom-bypass,"
            + "refresh-defuser=prevent-refresh,nobab=prevent-bab,bab-defuser=prevent-bab,nofab=prevent-fab,fuckadblock.js-3.2.0=prevent-fab,nowebrtc=nowebrtc,trusted-click-element=click-element");

        static Dictionary<string, string> Names(string s)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            foreach (string p in s.Split(',')) { int i = p.IndexOf('='); d[p.Substring(0, i)] = p.Substring(i + 1); }
            return d;
        }

        public static bool Is(string l)
        {
            int at = l.IndexOf('#');
            return at >= 0 && at + 1 < l.Length && (l[at + 1] == '#' || l[at + 1] == '@' || l[at + 1] == '?' || l[at + 1] == '$') && Split.IsMatch(l) || l.IndexOf("##", StringComparison.Ordinal) > 0 && l[0] == '/' && l.IndexOf("/##", StringComparison.Ordinal) > 0;
        }

        public bool Take(string l, bool own)
        {
            if (!Is(l)) return false;
            Match m = Split.Match(l);
            if (!m.Success) return true;
            string places = m.Groups[1].Value, sign = m.Groups[2].Value, body = m.Groups[3].Value.Trim();
            bool not = sign.IndexOf('@') >= 0;
            if (places.StartsWith("/", StringComparison.Ordinal) || sign.IndexOf('$') >= 0 || body.StartsWith("^", StringComparison.Ordinal)) return true;
            Item x = new Item { Own = own };
            if (body.StartsWith("+js(", StringComparison.Ordinal))
            {
                if (!body.EndsWith(")", StringComparison.Ordinal)) return true;
                x.Text = body.Substring(4, body.Length - 5).Trim();
                x.Sort = not ? Sort.NoHelper : Sort.Helper;
                if (!not && (places.Length == 0 || !own && x.Text.StartsWith("trusted-", StringComparison.Ordinal))) return true;
            }
            else
            {
                string s = body.Replace(":-abp-has(", ":has(");
                if (s.IndexOf(":-abp-properties(", StringComparison.Ordinal) >= 0 || s.IndexOf(":if(", StringComparison.Ordinal) >= 0 || s.IndexOf(":if-not(", StringComparison.Ordinal) >= 0 || s.IndexOf(":shadow(", StringComparison.Ordinal) >= 0) return true;
                bool steps = Steps.IsMatch(s);
                int style = s.LastIndexOf(":style(", StringComparison.Ordinal);
                if (style > 0 && s.EndsWith(")", StringComparison.Ordinal))
                {
                    string look = s.Substring(style + 7, s.Length - style - 8);
                    if (look.IndexOf("url(", StringComparison.OrdinalIgnoreCase) >= 0 || look.IndexOf('{') >= 0 || look.IndexOf('}') >= 0 || look.IndexOf('\\') >= 0) return true;
                    if (!steps && !not) s = s.Substring(0, style) + Style + look;
                }
                else if (s.IndexOf('{') >= 0 || s.IndexOf('}') >= 0) return true;
                x.Text = s;
                x.Sort = not ? Sort.NoCss : steps ? Sort.Steps : Sort.Css;
            }
            string had;
            if (shared.TryGetValue(x.Text, out had)) x.Text = had; else shared[x.Text] = x.Text;
            List<ulong> yes = new List<ulong>(), no = new List<ulong>();
            foreach (string p in places.Split(','))
            {
                string d = p.Trim().ToLowerInvariant();
                if (d.Length == 0) continue;
                bool minus = d[0] == '~';
                if (minus) d = d.Substring(1);
                if (d.IndexOf('/') >= 0) continue;
                (minus ? no : yes).Add(AdRules.Hash(d, 0, d.Length));
            }
            if (yes.Count == 0)
            {
                if (places.Length > 0 && no.Count == 0) return true;
                if (x.Sort == Sort.NoCss) never.Add(x.Text);
                else if (x.Sort == Sort.Css && x.Text.IndexOf(Style) < 0) Everywhere(x.Text, no, x);
                else if (x.Sort == Sort.NoHelper) { yes.Add(0); items.Add(x); keys.Add(0); values.Add(items.Count - 1); }
                return true;
            }
            if (no.Count > 0) x.Not = no.ToArray();
            items.Add(x);
            foreach (ulong k in yes) { keys.Add(k); values.Add(items.Count - 1); }
            return true;
        }

        void Everywhere(string s, List<ulong> no, Item x)
        {
            foreach (ulong k in no) { Item e = new Item { Sort = Sort.NoCss, Text = s, Own = x.Own }; items.Add(e); keys.Add(k); values.Add(items.Count - 1); }
            if (Regex.IsMatch(s, @"\A[.#][\w-]+\z")) { names.Add(s); return; }
            Match m = Regex.Match(s, @"(?<![\[\w""'=(,:-])[.#][\w-]+(?![^\[]*\])");
            if (m.Success && s.IndexOf(":not(", StringComparison.Ordinal) < 0 && s.IndexOf(',') < 0) longer.Add(new KeyValuePair<string, string>(m.Value, s));
            else bare.Add(s);
        }

        void Settle()
        {
            if (key != null) return;
            lock (items)
            {
                if (key != null) return;
                int[] v = values.ToArray();
                ulong[] k = keys.ToArray();
                Array.Sort(k, v);
                value = v;
                key = k;
                keys.Clear(); values.Clear(); keys.TrimExcess(); values.TrimExcess(); shared.Clear();
            }
        }

        List<Item> For(AdRules.Host h)
        {
            Settle();
            List<int> found = new List<int>();
            for (int n = -1; n < h.Wide.Length; n++)
            {
                ulong k = n < 0 ? 0 : h.Wide[n];
                int at = Array.BinarySearch(key, k);
                if (at < 0) continue;
                while (at > 0 && key[at - 1] == k) at--;
                for (; at < key.Length && key[at] == k; at++) found.Add(value[at]);
            }
            found.Sort();
            List<Item> l = new List<Item>();
            int last = -1;
            foreach (int i in found)
            {
                Item x = items[i];
                if (i == last || x.Not != null && Array.Exists(x.Not, delegate(ulong q) { return Array.IndexOf(h.Wide, q) >= 0; })) continue;
                last = i;
                l.Add(x);
            }
            return l;
        }

        public string Page(AdRules.Host h, string mark, AdRules.Kind spared)
        {
            if (h.Name.Length == 0 || (spared & AdRules.Kind.Page) != 0) return null;
            HashSet<string> no = new HashSet<string>(), noHelp = new HashSet<string>();
            List<string> css = new List<string>(), steps = new List<string>(), help = new List<string>();
            foreach (Item x in For(h))
                if (x.Sort == Sort.NoCss) no.Add(x.Text); else if (x.Sort == Sort.NoHelper) noHelp.Add(x.Text);
            bool hideNone = (spared & (AdRules.Kind.NoHiding | AdRules.Kind.NoOwn)) != 0;
            foreach (Item x in For(h))
                if (x.Sort == Sort.Helper) { if (!noHelp.Contains(x.Text) && !noHelp.Contains("") && !help.Contains(x.Text)) help.Add(x.Text); }
                else if ((x.Sort == Sort.Css || x.Sort == Sort.Steps) && !hideNone && !no.Contains(x.Text) && !never.Contains(x.Text)) { List<string> to = x.Sort == Sort.Css ? css : steps; if (!to.Contains(x.Text)) to.Add(x.Text); }
            if (css.Count + steps.Count + help.Count == 0) return null;
            List<object> js = new List<object>();
            HashSet<string> marks = new HashSet<string>();
            List<object> order = new List<object>();
            foreach (string s in help)
            {
                List<string> a = Arguments(s);
                if (a.Count == 0) continue;
                string name = a[0].EndsWith(".js", StringComparison.Ordinal) && a[0] != "popads.net.js" ? a[0].Substring(0, a[0].Length - 3) : a[0], real;
                if (Refused.Contains(name)) continue;
                if (Alias.TryGetValue(name, out real)) name = real;
                List<object> one = new List<object> { name };
                for (int i = 1; i < a.Count; i++) one.Add(a[i]);
                js.Add(one);
                if (name == "edit-inbound-object" && a.Count > 3)
                    foreach (Match m in Regex.Matches(a[3], @"userAgent\*=""([a-z0-9]{3,12})""")) if (marks.Add(m.Groups[1].Value)) order.Add(m.Groups[1].Value);
            }
            Dictionary<string, object> o = Json.O("h", h.Name, "k", mark);
            if (css.Count > 0) o["css"] = css.ConvertAll<object>(delegate(string s) { return s; });
            if (steps.Count > 0) o["proc"] = steps.ConvertAll<object>(delegate(string s) { return s; });
            if (js.Count > 0) o["js"] = js;
            if (order.Count > 0) o["marks"] = order;
            return css.Count + steps.Count + js.Count == 0 ? null : Json.Write(o);
        }

        public string Everywhere(AdRules.Host h, string mark, AdRules.Kind spared)
        {
            if ((spared & (AdRules.Kind.Page | AdRules.Kind.NoGeneric | AdRules.Kind.NoHiding)) != 0) return null;
            if (everywhere == null)
            {
                names.ExceptWith(never);
                bare.ExceptWith(never);
                StringBuilder a = new StringBuilder(), b = new StringBuilder(), c = new StringBuilder();
                foreach (string s in names) a.Append(s).Append('\n');
                foreach (KeyValuePair<string, string> s in longer) if (!never.Contains(s.Value)) b.Append(s.Key).Append('\t').Append(s.Value).Append('\n');
                foreach (string s in bare) c.Append(s).Append('\n');
                everywhere = Json.Write(a.ToString()) + "," + Json.Write(b.ToString()) + "," + Json.Write(c.ToString());
            }
            List<object> skip = new List<object>();
            foreach (Item x in For(h)) if (x.Sort == Sort.NoCss) skip.Add(x.Text);
            return "(" + AdScripts.Rest + ")(" + Json.Write(mark) + "," + everywhere + "," + Json.Write(skip) + ")";
        }

        static List<string> Arguments(string s)
        {
            List<string> l = new List<string>();
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < s.Length; )
            {
                while (i < s.Length && s[i] == ' ') i++;
                b.Length = 0;
                char q = i < s.Length ? s[i] : '\0';
                if (q == '\'' || q == '"' || q == '`')
                {
                    int e = i + 1;
                    while (e < s.Length && !(s[e] == q && s[e - 1] != '\\' && (e + 1 >= s.Length || Regex.IsMatch(s.Substring(e + 1), @"\A\s*(,|\z)")))) e++;
                    if (e < s.Length) { l.Add(s.Substring(i + 1, e - i - 1).Replace("\\" + q, q.ToString())); i = s.IndexOf(',', e); i = i < 0 ? s.Length : i + 1; if (i == s.Length && s[s.Length - 1] == ',') l.Add(""); continue; }
                }
                for (; i < s.Length && s[i] != ','; i++) { if (s[i] == '\\' && i + 1 < s.Length && s[i + 1] == ',') i++; b.Append(s[i]); }
                l.Add(b.ToString().Trim());
                if (i < s.Length && ++i == s.Length) l.Add("");
            }
            return l;
        }
    }
}
