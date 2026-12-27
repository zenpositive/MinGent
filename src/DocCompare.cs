using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class DocCompare
    {
        sealed class Word
        {
            public string Text, Key;
            public int Page, Line;
        }

        static List<Word> Read(string text)
        {
            List<Word> l = new List<Word>();
            int page = 0, line = 0;
            string[] lines = (text ?? "").Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                Match m = Regex.Match(lines[i], @"^--- Page (\d+) ---$");
                if (m.Success) { page = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); continue; }
                line++;
                string s = lines[i];
                if (Regex.IsMatch(s, @"^\(Page (?:header|footer): .*\)$")) continue;
                if (page > 0 && i + 1 < lines.Length && Regex.IsMatch(s, @"\p{Ll}[-\u2010]$") && Regex.IsMatch(lines[i + 1], @"^\p{Ll}")) { lines[i + 1] = s.Substring(0, s.Length - 1) + lines[i + 1]; continue; }
                foreach (Match w in Regex.Matches(s, @"[^\s|]+"))
                {
                    if (Regex.IsMatch(w.Value, @"^(?:[-*_#=]+|:?-+:?)$")) continue;
                    string key = Workspace.PdfWords.Fold(w.Value).Trim('*', '_', '`', '#');
                    if (key.Length > 0) l.Add(new Word { Text = w.Value.Trim('*', '`'), Key = key, Page = page, Line = line });
                }
            }
            return l;
        }

        static string Join(List<Word> l, int from, int to)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = Math.Max(0, from); i < Math.Min(l.Count, to); i++) sb.Append(sb.Length > 0 ? " " : "").Append(l[i].Text);
            return sb.ToString();
        }

        public static string Changes(string before, string after, out int count)
        {
            List<Word> a = Read(before), b = Read(after);
            List<int> ops = LineDiff.Script(a.ConvertAll(delegate(Word w) { return w.Key; }).ToArray(), b.ConvertAll(delegate(Word w) { return w.Key; }).ToArray());
            List<int[]> hunks = new List<int[]>();
            int i = 0, j = 0, same = 0;
            int[] h = null;
            foreach (int op in ops)
            {
                if (op == 0) { i++; j++; same++; if (h != null && same > 2) { hunks.Add(h); h = null; } continue; }
                if (h == null) h = new[] { i, i, j, j };
                same = 0;
                if (op < 0) i++; else j++;
                h[1] = i;
                h[3] = j;
            }
            if (h != null) hunks.Add(h);
            count = hunks.Count;
            StringBuilder sb = new StringBuilder();
            int n = 0, words = 0;
            foreach (int[] x in hunks)
            {
                words += x[1] - x[0] + x[3] - x[2];
                if (++n > 120) continue;
                string gone = Join(a, x[0], x[1]), made = Join(b, x[2], x[3]);
                int page = x[2] < b.Count ? b[Math.Min(x[2], b.Count - 1)].Page : b.Count > 0 ? b[b.Count - 1].Page : 0;
                sb.Append(n).Append(". ").Append(page > 0 ? "page " + page + ": " : "").Append("... ").Append(Join(b, x[2] - 7, x[2])).Append(' ');
                if (gone.Length > 0) sb.Append("[was: ").Append(Short(gone)).Append(']');
                if (gone.Length > 0 && made.Length > 0) sb.Append(' ');
                sb.Append(made.Length > 0 ? "[now: " + Short(made) + "]" : " [taken out]").Append(' ').Append(Join(b, x[3], x[3] + 6)).Append(" ...\n");
            }
            if (hunks.Count > 120) sb.Append("and ").Append(hunks.Count - 120).Append(" more\n");
            double share = words / (double)Math.Max(1, a.Count + b.Count);
            return (hunks.Count == 0 ? "The words are the same in both files." : hunks.Count + (hunks.Count == 1 ? " place differs" : " places differ") + (share > .6 ? ". Most of the text is different, so these are hardly two versions of one document" : "") + ". Only the words were compared, not pictures, colours or layout:\n" + sb).TrimEnd();
        }

        static string Short(string s) { return s.Length > 900 ? s.Substring(0, 900) + "... (" + (s.Length - 900) + " more characters)" : s; }
    }
}
