using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class SpokenWords
    {
        public static string Tidy(string text)
        {
            return string.IsNullOrEmpty(text) ? text : Fillers(text);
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
            if (text.Length < 6 && Regex.IsMatch(text, @"^\W*um\W*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return "";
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
    }
}
