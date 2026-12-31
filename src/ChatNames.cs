using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class ChatNames
    {
        const string Rule = "2 to 4 words and at most 30 characters, in the language of the message. Name the thing it is about, the way someone labels a folder, for example \"Bike shop website\", " +
            "\"Headphone stand\", \"Which pet to get\", \"Tax return questions\". Leave out words like make, write, small, simple and please. No quotes, no full stop, no emoji.";

        public static string Of(LlmBackend be, ModelEntry m, string said, CancelToken ct)
        {
            string t = Ask(be, m, "You name chats for a list. Answer with the name only: " + Rule, "The first message of the chat:\n" + Cut(said, 1500), ct);
            return Clean(t);
        }

        public static string[] Many(LlmBackend be, ModelEntry m, List<string> said, CancelToken ct)
        {
            StringBuilder sb = new StringBuilder("The first messages of ").Append(said.Count.ToString(CultureInfo.InvariantCulture)).Append(" chats:\n");
            for (int i = 0; i < said.Count; i++) sb.Append(i + 1).Append(". ").Append(Cut(Regex.Replace(said[i], @"\s+", " "), 260)).Append('\n');
            string t = Ask(be, m, "You name chats for a list. Answer with one line for each chat, its number, a full stop, a space and the name: " + Rule + " Different chats get different names.", sb.ToString(), ct);
            string[] names = new string[said.Count];
            if (t == null) return names;
            foreach (string raw in t.Split('\n'))
            {
                Match l = Regex.Match(raw, @"^\W*(\d{1,3})\W+(.+)$");
                int n;
                if (l.Success && int.TryParse(l.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 1 && n <= names.Length) names[n - 1] = Clean(l.Groups[2].Value);
            }
            return names;
        }

        static string Cut(string s, int most) { s = (s ?? "").Trim(); return s.Length <= most ? s : s.Substring(0, char.IsHighSurrogate(s[most - 1]) ? most - 1 : most) + " ..."; }

        static string Ask(LlmBackend be, ModelEntry m, string rule, string about, CancelToken ct)
        {
            LlmRequest q = new LlmRequest { Spare = true };
            q.System = rule;
            q.Messages.Add(new Msg("user", about));
            q.Effort = EffortLevels.Nearest("none", m.ReasoningOptions);
            q.MaxTokens = q.Effort == null || q.Effort == "none" || q.Effort == "off" ? 700 : 4000;
            q.ShowThinking = false;
            q.NoCalls = true;
            try
            {
                LlmResult r = be.Stream(q, null, ct);
                return r == null || r.Error != null || r.Cancelled ? null : r.Text;
            }
            catch (Exception) { return null; }
        }

        static string Clean(string s)
        {
            s = (s ?? "").Trim();
            int nl = s.LastIndexOf('\n');
            if (nl >= 0) s = s.Substring(nl + 1).Trim();
            s = Regex.Replace(s, @"[*_`#""\u201C\u201D\u201E\u00AB\u00BB]", "").Trim();
            s = Regex.Replace(s, @"^(name|title|chat)\s*:\s*", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Trim().TrimEnd('.', ',', ';', ':');
            StringBuilder sb = new StringBuilder();
            foreach (char c in s) if (!char.IsSurrogate(c) && !char.IsControl(c)) sb.Append(c);
            s = Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
            if (s.Length < 2 || s.Length > 70 || s.Split(' ').Length > 10) return null;
            return Fit(char.ToUpper(s[0], CultureInfo.CurrentCulture) + s.Substring(1));
        }

        const int Most = 30;
        static readonly HashSet<string> Weak = new HashSet<string>("a an the of for with and or in on to from by at as is my our your its about into e ja tai sekä und oder für mit von der die das ein eine et ou de du des la le les un une pour avec y o el los las para con".Split(' '), StringComparer.OrdinalIgnoreCase);

        public static string Fit(string name)
        {
            string s = (name ?? "").Trim();
            if (s.Length <= Most) return s;
            int cut = s.LastIndexOf(' ', Most);
            if (cut < 8) return s;
            s = s.Substring(0, cut).TrimEnd(' ', ',', ';', ':', '-', '\u2013', '\u2014', '&', '/');
            for (int sp = s.LastIndexOf(' '); sp > 6 && Weak.Contains(s.Substring(sp + 1)); sp = s.LastIndexOf(' ')) s = s.Substring(0, sp).TrimEnd(' ', ',', ';', ':', '-', '\u2013', '\u2014', '&', '/');
            return s;
        }

        static readonly Regex Lead = new Regex(@"^(?:(?:please|now|ok|okay|hi|hello|hey),? )*(?:(?:can|could|would) you (?:please )?|i (?:want|need|would like) (?:you )?to |help me (?:to )?|let'?s )?" +
            @"(?:make|create|build|design|write|draw|generate|develop|prepare|code) (?:me |us )?(?:(?:a|an|the|some) )?(?=\S)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Stop = new Regex(@"[.,;:!?(\u2026]|\s(?:with|that|which|so that|where|and it|for me)\s", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        public static string Short(string title)
        {
            string t = title ?? "";
            Match lead = Lead.Match(t);
            if (!lead.Success || t.Length - lead.Length < 6) return Fit(t);
            t = t.Substring(lead.Length);
            Match stop = Stop.Match(t, Math.Min(8, t.Length));
            if (stop.Success) t = t.Substring(0, stop.Index).TrimEnd();
            return Fit(char.ToUpper(t[0], CultureInfo.CurrentCulture) + t.Substring(1));
        }
    }
}
