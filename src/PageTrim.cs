using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class PageTrim
    {
        static readonly Regex Item = new Regex(@"\[e\d+ (option|clickable|button|link|menuitem|menuitemradio|menuitemcheckbox|radio|checkbox|treeitem|gridcell|cell|tab|row)(?: ""([^""]*)"")?([^\[\]]*)\]", RegexOptions.CultureInvariant);
        static readonly Regex State = new Regex(@"\b(selected|checked|expanded|focused|current|pressed)\b", RegexOptions.CultureInvariant);
        static readonly Regex Between = new Regex(@"^[\s,;|\u00b7\u2022*+~-]*$", RegexOptions.CultureInvariant);

        static string Only(string line)
        {
            MatchCollection all = Item.Matches(line);
            if (all.Count == 0 || !Between.IsMatch(Item.Replace(line, ""))) return null;
            string role = all[0].Groups[1].Value;
            foreach (Match m in all) if (m.Groups[1].Value != role) return null;
            return role;
        }

        static bool Small(string line)
        {
            string t = line.Trim();
            return t.Length == 0 || t == "---" || t.IndexOf('[') < 0 && (t.StartsWith("#", StringComparison.Ordinal) ? t.Length <= 40 : t.Length <= 26);
        }

        public static string Lists(string text)
        {
            if (text == null || text.Length < 4000) return text;
            string[] lines = text.Split('\n');
            StringBuilder sb = new StringBuilder();
            int i = 0;
            while (i < lines.Length)
            {
                string role = Only(lines[i]);
                if (role == null) { sb.Append(lines[i++]).Append('\n'); continue; }
                int last = i, count = 0;
                for (int j = i; j < lines.Length; j++)
                {
                    string r = Only(lines[j]);
                    if (r == role) { count += Item.Matches(lines[j]).Count; last = j; }
                    else if (r != null || !Small(lines[j])) break;
                }
                bool links = role == "link";
                int first = links ? 40 : 12;
                double wide = 0;
                for (int j = i; j <= last; j++) foreach (Match m in Item.Matches(lines[j])) wide += m.Groups[2].Value.Length;
                if (count <= (links ? 90 : 45) || wide / count > (links ? 70 : 42)) { for (; i <= last; i++) sb.Append(lines[i]).Append('\n'); continue; }
                int had = 0;
                List<Match> rest = new List<Match>();
                for (; i <= last; i++)
                {
                    MatchCollection here = Item.Matches(lines[i]);
                    if (had < first) { sb.Append(lines[i]).Append('\n'); had += here.Count; }
                    else foreach (Match m in here) rest.Add(m);
                }
                List<string> kept = new List<string>(), names = new List<string>();
                int room = links ? 4000 : 1400, used = 0;
                bool cut = false;
                foreach (Match m in rest)
                {
                    string n = m.Groups[2].Value.Trim();
                    if (State.IsMatch(m.Groups[3].Value) && kept.Count < 6) { kept.Add(m.Value); continue; }
                    if (n.Length == 0) continue;
                    if (used + n.Length > room) { cut = true; continue; }
                    names.Add(n);
                    used += n.Length + 3;
                }
                if (kept.Count > 0) sb.Append(string.Join(" ", kept.ToArray())).Append('\n');
                string end = rest.Count == 0 ? "" : rest[rest.Count - 1].Groups[2].Value.Trim();
                sb.Append('(').Append(rest.Count - kept.Count).Append(" more like these; click one by its words: ").Append(string.Join(" | ", names.ToArray())).Append(cut ? " ... " + end : "").Append(")\n");
            }
            return sb.ToString().TrimEnd('\n');
        }

        public static string Brief(string url)
        {
            if (url == null || url.Length <= 150) return url ?? "";
            int q = url.IndexOf('?');
            if (q < 0 || q > 240) return url.Length <= 300 ? url : url.Substring(0, 240) + "...";
            StringBuilder sb = new StringBuilder(url.Substring(0, q));
            int room = 80;
            char sign = '?';
            bool cut = false;
            foreach (string p in url.Substring(q + 1).Split('&'))
            {
                if (p.Length > 40 || p.Length > room) { cut = true; continue; }
                sb.Append(sign).Append(p);
                sign = '&';
                room -= p.Length + 1;
            }
            return cut ? sb.Append(sign).Append("...").ToString() : sb.ToString();
        }

        public static string Place(string url)
        {
            string s = url ?? "";
            int q = s.IndexOfAny(new[] { '?', '#' });
            if (q > 0) s = s.Substring(0, q);
            return s.Length > 120 ? s.Substring(0, 117) + "..." : s;
        }
    }
}
