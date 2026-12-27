using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class SpokenWords
    {
        const int Most = 200;
        static volatile string[] mine = new string[0];

        public static string[] Mine { get { return mine; } }

        public static void Apply(Settings s) { mine = Parse(s.DictationWords); }

        public static string[] Parse(string text)
        {
            List<string> l = new List<string>();
            foreach (string raw in (text ?? "").Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string w = Regex.Replace(raw, @"\s+", " ").Trim();
                if (w.Length < 2 || w.Length > 60 || l.Count >= Most) continue;
                if (!l.Exists(delegate(string x) { return x.Equals(w, StringComparison.OrdinalIgnoreCase); })) l.Add(w);
            }
            return l.ToArray();
        }

        public static string[] Some(int count, int chars)
        {
            List<string> l = new List<string>();
            string[] all = mine;
            for (int i = all.Length - 1; i >= 0 && l.Count < count && chars > 0; i--) { l.Insert(0, all[i]); chars -= all[i].Length + 2; }
            return l.ToArray();
        }

        public static string Key(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (s ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD))
                if (char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }

        public static string Tidy(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return Known(Fillers(text), mine);
        }

        const string Always = @"uhm+|umm+|uh+|uhh+|erm+|hmm+|\u00f6h+|\u00f6\u00f6+h*|\u00e4\u00e4+h*|\u00e4h+m*|\u00f6hm+|euh+|ehm+";
        static readonly Regex Filler = new Regex(@"(?<![\p{L}\p{N}'\u2019-])(?:" + Always + @")(?![\p{L}\p{N}'\u2019-])[,\u2026]?\.{0,3}[ ]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex InEnglish = new Regex(@"(?<![\p{L}\p{N}'\u2019-])(?:" + Always + @"|um)(?![\p{L}\p{N}'\u2019-])[,\u2026]?\.{0,3}[ ]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Um = new Regex(@"(?<![\p{L}\p{N}'\u2019-])um(?:,|\u2026|\.{2,3})[ ]*|(?<=[,\u2026] )um\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Aside = new Regex(@", (?:" + Always + @"|um), ?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex AsideToo = new Regex(@", (?:" + Always + @"), ?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly HashSet<string> OnlyEnglish = new HashSet<string>("the and you that this what with have has can want please would should could like it's i'm i'd i'll don't doesn't isn't my your of for when how there they we are but not be make think just it to".Split(' '), StringComparer.Ordinal);
        static readonly HashSet<string> Others = new HashSet<string>("der die das und ich nicht ist ein eine zu es mit wir auf uhr sich im am den dem o que n\u00E3o uma para \u00E9 os com do da voc\u00EA isso mais em eu dois duas tr\u00EAs meu minha na no".Split(' '), StringComparer.Ordinal);

        static bool English(string text) { bool sure; return English(text, out sure); }

        static bool English(string text, out bool strange)
        {
            int en = 0, other = 0;
            foreach (string w in text.ToLowerInvariant().Replace('\u2019', '\'').Split(new[] { ' ', '\n', ',', '.', '!', '?', ';', ':', '"' }, StringSplitOptions.RemoveEmptyEntries))
                if (OnlyEnglish.Contains(w)) en++;
                else if (Others.Contains(w)) other++;
            strange = other > 0;
            return en > other;
        }
        static readonly Regex AtEnd = new Regex(@"(?<![\p{L}\p{N}'\u2019-])(?:" + Always + @"|(um))[.,\u2026 ]*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Twice = new Regex(@"(?<![\p{L}\p{N}'\u2019-])(the|a|an|to|of|and|we|is|for|my|our|I)(?:,? \1)+(?![\p{L}\p{N}'\u2019-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool Hesitates(string text)
        {
            Match m = AtEnd.Match(text ?? "");
            if (!m.Success) return false;
            return !m.Groups[1].Success || English(text) || Regex.IsMatch(text, @"[,\u2026] um[.,\u2026 ]*$|^\W*um\W*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        public static string Fillers(string text)
        {
            if (text.Length < 6 && Key(text) == "um") return "";
            bool strange, english = English(text, out strange);
            string t = (english ? InEnglish : Filler).Replace((english || !strange ? Aside : AsideToo).Replace(text, " "), "");
            if (!english) t = strange ? t : Um.Replace(t, "");
            else t = Twice.Replace(t, "$1");
            if (t == text) return text;
            t = Regex.Replace(t, @" {2,}", " ");
            t = Regex.Replace(t, @"\s+([,.;:!?])", delegate(Match m) { return text.IndexOf(m.Value, StringComparison.Ordinal) >= 0 ? m.Value : m.Groups[1].Value; });
            t = Regex.Replace(t, @",(?:\s*,)+", ",");
            t = Regex.Replace(t, @",\s*([.!?])", "$1").Trim().TrimStart(',', '.', ';', ' ');
            if (t.Length == 0 || t.Trim('.', ',', '!', '?', ' ', '\u2026').Length == 0) return "";
            int first = 0;
            while (first < text.Length && !char.IsLetter(text[first])) first++;
            if (first < text.Length && char.IsUpper(text[first]) && char.IsLower(t[0])) t = char.ToUpper(t[0]) + t.Substring(1);
            return Regex.Replace(t, @"(?<=[.!?]\s)(\p{Ll})", delegate(Match m) { return text.IndexOf(". " + m.Value, StringComparison.Ordinal) >= 0 ? m.Value : m.Value.ToUpperInvariant(); });
        }

        static readonly Regex Token = new Regex(@"\S+", RegexOptions.CultureInvariant);
        static readonly Regex Core = new Regex(@"^([^\p{L}\p{N}]*)(.*?)((?:['\u2019]s)?[^\p{L}\p{N}]*)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);

        public static string Known(string text, string[] words)
        {
            if (words.Length == 0 || text.Length == 0) return text;
            Dictionary<string, string> by = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string w in words) { string k = Key(w); if (k.Length > 1) by[k] = w; }
            MatchCollection t = Token.Matches(text);
            StringBuilder sb = new StringBuilder();
            int copied = 0;
            for (int i = 0; i < t.Count; i++)
                for (int n = Math.Min(4, t.Count - i); n > 0; n--)
                {
                    int from = t[i].Index, to = t[i + n - 1].Index + t[i + n - 1].Length;
                    Match m = Core.Match(text.Substring(from, to - from));
                    string core = m.Groups[2].Value, key = Key(core), right;
                    if (n > 1 && (key.Length < 5 || Regex.IsMatch(core, @"[.,;:!?]\s"))) continue;
                    if (!by.TryGetValue(key, out right))
                    {
                        if (n > 1 || key.Length < 6 || !char.IsUpper(core[0]) || i == 0 || ".!?:\u2026".IndexOf(t[i - 1].Value[t[i - 1].Length - 1]) >= 0) continue;
                        string code = Sound(key);
                        foreach (KeyValuePair<string, string> kv in by)
                            if (kv.Key.Length > 5 && kv.Value.IndexOf(' ') < 0 && Math.Abs(kv.Key.Length - key.Length) < 2 && Apart(kv.Key, key) == 1 && Sound(kv.Key) == code) { right = kv.Value; break; }
                    }
                    if (right == null || right == core) continue;
                    if (n == 1 && right.IndexOf(' ') >= 0 && key.Length < 5) continue;
                    sb.Append(text, copied, from - copied).Append(m.Groups[1].Value).Append(right).Append(m.Groups[3].Value);
                    copied = to;
                    i += n - 1;
                    break;
                }
            return copied == 0 ? text : sb.Append(text, copied, text.Length - copied).ToString();
        }

        static readonly Dictionary<string, string> Orders = new Dictionary<string, string>(StringComparer.Ordinal);

        static SpokenWords()
        {
            foreach (string s in new[] { "new line", "next line", "uusi rivi", "neue zeile", "nouvelle ligne", "a la ligne", "nueva linea", "ny rad", "nuova riga", "a capo", "nova linha", "nieuwe regel", "nowa linia" }) Orders[s] = "\n";
            foreach (string s in new[] { "new paragraph", "uusi kappale", "neuer absatz", "nouveau paragraphe", "nuevo parrafo", "nytt stycke", "nuovo paragrafo", "novo paragrafo", "nieuwe alinea", "nowy akapit" }) Orders[s] = "\n\n";
            foreach (string s in new[] { "scratch that", "delete that", "undo that", "pyyhi se", "poista se", "kumoa se", "streich das", "losch das", "efface ca", "borra eso", "stryk det", "ta bort det", "cancella", "cancella questo", "apaga isso", "wis dat", "skasuj to" }) Orders[s] = "-";
        }

        public static string Order(string piece)
        {
            string p = (piece ?? "").Trim();
            if (p.Length == 0 || p.Length > 30) return null;
            StringBuilder sb = new StringBuilder();
            foreach (char c in p.ToLowerInvariant().Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
            }
            string order;
            return Orders.TryGetValue(Regex.Replace(sb.ToString(), " +", " ").Trim(), out order) ? order : null;
        }

        static string Sound(string key)
        {
            StringBuilder sb = new StringBuilder();
            char last = '\0';
            foreach (char c in key)
            {
                char s = "bfpvw".IndexOf(c) >= 0 ? '1' : "cgjkqsxz".IndexOf(c) >= 0 ? '2' : c == 'd' || c == 't' ? '3' : c == 'l' ? '4' : c == 'm' || c == 'n' ? '5' : c == 'r' ? '6' : char.IsDigit(c) ? c : '\0';
                if (s != '\0' && s != last) sb.Append(s);
                last = s;
            }
            return sb.ToString();
        }

        static int Apart(string a, string b)
        {
            int[] was = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) was[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                int[] now = new int[b.Length + 1];
                now[0] = i;
                for (int j = 1; j <= b.Length; j++) now[j] = Math.Min(Math.Min(now[j - 1], was[j]) + 1, was[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                was = now;
            }
            return was[b.Length];
        }

        static double Alike(string a, string b)
        {
            a = Key(a);
            b = Key(b);
            if (a.Length == 0 || b.Length == 0) return 0;
            double letters = 1 - (double)Apart(a, b) / Math.Max(a.Length, b.Length);
            string x = Sound(a), y = Sound(b);
            double sound = x.Length < 2 || y.Length < 2 ? 0 : 0.9 * (1 - (double)Apart(x, y) / Math.Max(x.Length, y.Length));
            return Math.Max(letters, sound);
        }

        static string Bare(string token) { return Core.Match(token).Groups[2].Value; }

        static bool Special(string word, bool begins)
        {
            string[] parts = word.Split(' ');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i];
                if (p.Length < 2) continue;
                bool letter = false, digit = false;
                foreach (char c in p) { if (char.IsLetter(c)) letter = true; if (char.IsDigit(c)) digit = true; }
                if (letter && digit) return true;
                for (int k = 1; k < p.Length; k++) if (char.IsUpper(p[k]) || k < p.Length - 1 && ".-_".IndexOf(p[k]) >= 0) return true;
                if (char.IsUpper(p[0]) && !(begins && i == 0)) return true;
            }
            return false;
        }

        public static List<string> Learn(string heard, string sent)
        {
            List<string> learned = new List<string>();
            string[] a = (heard ?? "").Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries), b = (sent ?? "").Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (a.Length == 0 || b.Length == 0 || a.Length > 600 || b.Length > 600) return learned;
            string[] x = Array.ConvertAll(a, delegate(string s) { return Bare(s); }), y = Array.ConvertAll(b, delegate(string s) { return Bare(s); });
            int[,] same = new int[a.Length + 1, b.Length + 1];
            for (int i = a.Length - 1; i >= 0; i--)
                for (int j = b.Length - 1; j >= 0; j--)
                    same[i, j] = x[i] == y[j] ? same[i + 1, j + 1] + 1 : Math.Max(same[i + 1, j], same[i, j + 1]);
            if (same[0, 0] * 2 < Math.Min(a.Length, b.Length)) return learned;
            int p = 0, q = 0;
            while (p < a.Length || q < b.Length)
            {
                if (p < a.Length && q < b.Length && x[p] == y[q]) { p++; q++; continue; }
                int p0 = p, q0 = q;
                while (p < a.Length || q < b.Length)
                {
                    if (p < a.Length && q < b.Length && x[p] == y[q]) break;
                    if (q < b.Length && (p >= a.Length || same[p, q + 1] >= same[p + 1, q])) q++; else p++;
                }
                int gone = p - p0, come = q - q0;
                if (gone < 1 || gone > 3 || come < 1 || come > 3) continue;
                string old = string.Join(" ", x, p0, gone).Trim(), now = string.Join(" ", y, q0, come).Trim();
                if (now.Length < 2 || now.Length > 50 || old.Length == 0) continue;
                bool begins = q0 == 0 || ".!?:".IndexOf(b[q0 - 1][b[q0 - 1].Length - 1]) >= 0;
                if (!Special(now, begins) || !Regex.IsMatch(now, @"^[\p{L}\p{N}][\p{L}\p{N} .+\-_'\u2019]*$")) continue;
                if (Alike(old, now) < 0.45) continue;
                string key = Key(now);
                if (Array.Exists(mine, delegate(string w) { return Key(w) == key; }) || learned.Exists(delegate(string w) { return Key(w) == key; })) continue;
                learned.Add(now);
                if (learned.Count == 3) break;
            }
            return learned;
        }
    }
}
