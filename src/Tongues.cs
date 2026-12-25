using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class Tongues
    {
        const string Rule = "You translate the words on the buttons and in the short messages of a program. Use the words that programs in that language use for them, in sentence case and as short as the original. % stands for a name or a number and stays in the sentence. " +
            "Answer with one line for each, its number, a full stop, a space and the translation. Nothing else.";

        static readonly Dictionary<string, Dictionary<string, object>> known = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
        static readonly string[] Columns = ComposeScript.Words[0].Split('|');
        static Dictionary<string, HashSet<string>> marks;

        static string Short(string lang)
        {
            string two = lang.Split('-')[0].ToLowerInvariant();
            return two == "nb" || two == "nn" ? "no" : two;
        }

        public static string Of(string said, string text)
        {
            string code = Code(said);
            return code.Length > 0 ? code : Guess(text);
        }

        static string Code(string said)
        {
            said = (said ?? "").Trim();
            if (said.Length == 0) return "";
            if (Regex.IsMatch(said, @"^[a-zA-Z]{2,3}([-_][a-zA-Z]{2,4})?$"))
            {
                said = said.Replace('_', '-');
                try { return CultureInfo.GetCultureInfo(said).EnglishName.StartsWith("Unknown", StringComparison.Ordinal) ? "" : said; }
                catch (ArgumentException) { return ""; }
            }
            foreach (CultureInfo c in CultureInfo.GetCultures(CultureTypes.NeutralCultures))
                if (c.EnglishName.Equals(said, StringComparison.OrdinalIgnoreCase) || c.NativeName.Equals(said, StringComparison.OrdinalIgnoreCase)) return c.TwoLetterISOLanguageName;
            return "";
        }

        static HashSet<string> Split(string s)
        {
            HashSet<string> l = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(s ?? "", @"\p{L}{2,}")) l.Add(m.Value);
            return l;
        }

        static string Guess(string text)
        {
            lock (known)
            {
                if (marks == null)
                {
                    marks = new Dictionary<string, HashSet<string>>();
                    for (int k = 0; k < Columns.Length; k++)
                    {
                        StringBuilder sb = new StringBuilder();
                        for (int i = 1; i < ComposeScript.Words.Length; i++) sb.Append(ComposeScript.Words[i].Split('|')[k]).Append(' ');
                        marks[k == 0 ? "en" : Columns[k]] = Split(sb.ToString().Replace("Windows", "").Replace("example", ""));
                    }
                    marks["en"].UnionWith(Split("the and of for with new name price open closed late paid due sent orders customers members today week your our all this from are"));
                }
            }
            HashSet<string> had = Split(text);
            string best = "en";
            int most = 0, second = 0;
            foreach (KeyValuePair<string, HashSet<string>> m in marks)
            {
                int n = 0;
                foreach (string w in had) if (m.Value.Contains(w)) n++;
                if (n > most || n == most && m.Key == "en") { second = most; most = n; best = m.Key; }
                else if (n > second) second = n;
            }
            return most < 2 || most == second && best != "en" ? "en" : best;
        }

        static bool Fits(string key, string said)
        {
            return said.Length > 0 && said.Length <= key.Length * 3 + 24 && said.IndexOfAny(new[] { '\'', '"', '<', '>', '&', '{', '}', '\\', '|', '`' }) < 0 && said.Split('%').Length == key.Split('%').Length;
        }

        public static Dictionary<string, object> For(ToolContext ctx, string lang)
        {
            string two = Short(lang ?? "");
            if (two.Length == 0 || two == "en") return null;
            lock (known) { Dictionary<string, object> had; if (known.TryGetValue(two, out had)) return had; }
            Dictionary<string, object> d = new Dictionary<string, object>();
            int col = Array.IndexOf(Columns, two);
            if (col > 0) for (int i = 1; i < ComposeScript.Words.Length; i++) { string[] c = ComposeScript.Words[i].Split('|'); d[c[0]] = c[col]; }
            else
            {
                string file = Path.Combine(Program.DataDir ?? Path.GetTempPath(), "words", two + ".txt");
                try { if (File.Exists(file)) foreach (string l in File.ReadAllLines(file)) { string[] c = l.Split('|'); if (c.Length == 2 && Fits(c[0], c[1])) d[c[0]] = c[1]; } }
                catch (Exception) { d.Clear(); }
                if (d.Count < ComposeScript.Words.Length * 8 / 10)
                {
                    d = Learn(ctx, two);
                    if (d == null) return null;
                    try
                    {
                        StringBuilder sb = new StringBuilder();
                        foreach (KeyValuePair<string, object> w in d) sb.Append(w.Key).Append('|').Append(w.Value).Append("\r\n");
                        Directory.CreateDirectory(Path.GetDirectoryName(file));
                        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
                    }
                    catch (Exception) { }
                }
            }
            lock (known) known[two] = d;
            return d;
        }

        static Dictionary<string, object> Learn(ToolContext ctx, string two)
        {
            if (ctx == null || ctx.Cfg == null || ctx.Cfg.Backend == null || ctx.Cfg.Model == null) return null;
            string name;
            try { name = CultureInfo.GetCultureInfo(two).EnglishName; } catch (ArgumentException) { return null; }
            StringBuilder sb = new StringBuilder("Into ").Append(name).Append(":\n");
            for (int i = 1; i < ComposeScript.Words.Length; i++) sb.Append(i).Append(". ").Append(ComposeScript.Words[i].Split('|')[0]).Append('\n');
            LlmRequest q = new LlmRequest();
            q.System = Rule;
            q.Messages.Add(new Msg("user", sb.ToString()));
            q.Effort = EffortLevels.Nearest("low", ctx.Cfg.Model.ReasoningOptions);
            q.MaxTokens = 9000;
            q.ShowThinking = false;
            q.NoCalls = true;
            CancelToken stop = new CancelToken();
            if (ctx.Ct != null) ctx.Ct.Register(stop.Cancel);
            string t = null;
            using (new System.Threading.Timer(delegate { stop.Cancel(); }, null, 120000, System.Threading.Timeout.Infinite))
            {
                if (ctx.Ui != null) ctx.Ui.Phase("Translating the buttons into " + name);
                try { LlmResult r = ctx.Cfg.Backend.Stream(q, null, stop); t = r == null || r.Error != null || r.Cancelled ? null : r.Text; }
                catch (Exception) { }
                finally { if (ctx.Ui != null) ctx.Ui.Phase(""); }
            }
            if (t == null) return null;
            Dictionary<string, object> d = new Dictionary<string, object>();
            foreach (string raw in t.Split('\n'))
            {
                Match m = Regex.Match(raw, @"^\W*(\d{1,3})[.):]\s*(.+?)\s*$");
                int n;
                if (!m.Success || !int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 1 || n >= ComposeScript.Words.Length) continue;
                string key = ComposeScript.Words[n].Split('|')[0], said = m.Groups[2].Value.Replace('\'', '\u2019');
                if (Fits(key, said)) d[key] = said;
            }
            return d.Count < ComposeScript.Words.Length * 8 / 10 ? null : d;
        }
    }
}
