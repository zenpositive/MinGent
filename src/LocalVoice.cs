using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    static class LocalVoice
    {
        static readonly object gate = new object(), setup = new object();
        static readonly Regex RateIn = new Regex(@"rate=(\d+)", RegexOptions.CultureInvariant);
        static string wanted = "";
        static int generation;
        static double progress = -1;
        static string problem;
        static bool busy;
        static CancelToken running;
        static readonly HashSet<string> Spoken = new HashSet<string>("ar da de el en es fi fr he it ja ko nl pl pt sv tr zh".Split(' '));

        static double OwnWork()
        {
            try { using (System.Diagnostics.Process p = System.Diagnostics.Process.GetCurrentProcess()) return p.TotalProcessorTime.TotalSeconds; }
            catch { return 0; }
        }

        static double speed = 1.2;
        static int made;
        static bool warned;

        public static event Action Changed;

        public static double Speed { get { lock (gate) return Math.Max(0.1, speed); } }

        public static string SlowNote(string id)
        {
            lock (gate)
            {
                if (warned || made < 3 || speed >= 0.95) return null;
                warned = true;
            }
            return SpeechModels.Voice(id).Title + " is slower than speech on this processor, so there are pauses between sentences. " + (Phonon(id) ? "" : "Phonon is the fastest, for English. ") + "The OpenRouter voices in Settings > Voice read without them.";
        }

        public static bool Is(string id) { return id != null && id.StartsWith("local/", StringComparison.Ordinal); }
        static bool Kokoro(string id) { return id == SpeechModels.Voices[0].Id; }
        static bool Phonon(string id) { return id == SpeechModels.Voices[2].Id; }
        public static bool Speaks(string id, string lang) { return lang.Length == 0 || (Kokoro(id) || Phonon(id) ? lang == "en" : Spoken.Contains(lang)); }

        static void Fire()
        {
            Action a = Changed;
            if (a != null) try { a(); } catch { }
        }

        static bool Current(int gen) { lock (gate) return gen == generation; }

        public static void Choose(string id)
        {
            int gen;
            CancelToken before;
            lock (gate)
            {
                if (!Is(id)) id = "";
                if (id == wanted && (busy || problem == null)) return;
                wanted = id;
                before = running;
                running = null;
                busy = false;
                problem = null;
                speed = Phonon(id) ? 3 : Kokoro(id) ? 1.2 : 0.8;
                made = 0;
                warned = false;
                gen = ++generation;
            }
            if (before != null) before.Cancel();
            if (id.Length == 0)
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    SpeechEngine.Voice.Stop();
                    lock (setup) if (Current(gen)) SpeechEngine.DropParts(SpeechModels.Voices);
                });
                Fire();
                return;
            }
            Download(gen, id);
        }

        static void Download(int gen, string id)
        {
            SpeechModel m = SpeechModels.Voice(id);
            if (SpeechEngine.Installed(m)) { Fire(); return; }
            CancelToken ct = new CancelToken();
            lock (gate) { if (gen != generation) return; busy = true; progress = 0; running = ct; }
            Fire();
            Thread t = new Thread(delegate()
            {
                string err;
                lock (setup)
                    err = !Current(gen) ? null : SpeechEngine.Voice.Setup(m, delegate(long d, long total)
                    {
                        if (!Current(gen)) return;
                        progress = total > 0 ? Math.Min(1.0, d / (double)total) : 0;
                        Fire();
                    }, ct);
                if (!Current(gen)) return;
                lock (gate) { busy = false; progress = -1; problem = err; }
                Fire();
            });
            t.IsBackground = true;
            t.Name = "Voice setup";
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        public static string Waiting(string id)
        {
            SpeechModel m = SpeechModels.Voice(id);
            if (SpeechEngine.Installed(m)) return null;
            bool retry;
            int gen;
            lock (gate)
            {
                if (busy) return m.Title + " is still downloading (" + Percent() + "), so the Windows voice reads for now.";
                retry = problem == null || !Net.Offline;
                gen = generation;
            }
            string why = problem;
            if (retry) Download(gen, id);
            return (why ?? m.Title + " is downloading now.") + " The Windows voice reads for now.";
        }

        static string Percent() { return ((int)Math.Round(Math.Max(0, progress) * 100)).ToString(CultureInfo.InvariantCulture) + "%"; }

        public static string Status(string id)
        {
            if (!Is(id)) return "";
            SpeechModel m = SpeechModels.Voice(id);
            lock (gate)
                if (id == wanted)
                {
                    if (busy) return "Downloading: " + Percent();
                    if (problem != null) return problem;
                }
            return SpeechEngine.Installed(m) ? "Downloaded. It runs on the processor and works offline." : "Downloads when you save (" + ModelCatalog.Size(SpeechEngine.MissingBytes(m)) + ").";
        }

        public static string Warm(string id, CancelToken ct)
        {
            lock (setup) return SpeechEngine.Voice.Start(SpeechModels.Voice(id), ct);
        }

        static readonly RegexOptions Plain = RegexOptions.CultureInvariant;

        static string Point(string lang)
        {
            switch (lang)
            {
                case "fi": return "pilkku";
                case "sv": case "de": case "nl": case "da": case "nb": case "no": return "komma";
                case "fr": return "virgule";
                case "es": return "coma";
                case "it": return "virgola";
                case "pt": return "v\u00EDrgula";
                case "pl": return "przecinek";
                case "ja": return "\u70B9";
                case "ko": return "\uC810";
                case "zh": return "\u70B9";
                default: return null;
            }
        }

        static readonly Dictionary<string, string[]> Signs = new Dictionary<string, string[]> {
            { "ar", new[] { "\u0628\u0627\u0644\u0645\u0626\u0629", "\u064A\u0648\u0631\u0648", "\u062F\u0648\u0644\u0627\u0631", "\u062C\u0646\u064A\u0647", "\u062F\u0631\u062C\u0629", "\u0632\u0627\u0626\u062F", "\u0646\u0627\u0642\u0635", "\u064A\u0633\u0627\u0648\u064A", "\u0648", "\u0625\u0644\u0649" } },
            { "da", new[] { "procent", "euro", "dollar", "pund", "grader", "plus", "minus", "er lig med", "og", "til" } },
            { "de", new[] { "Prozent", "Euro", "Dollar", "Pfund", "Grad", "plus", "minus", "gleich", "und", "bis" } },
            { "el", new[] { "\u03C4\u03BF\u03B9\u03C2 \u03B5\u03BA\u03B1\u03C4\u03CC", "\u03B5\u03C5\u03C1\u03CE", "\u03B4\u03BF\u03BB\u03AC\u03C1\u03B9\u03B1", "\u03BB\u03AF\u03C1\u03B5\u03C2", "\u03B2\u03B1\u03B8\u03BC\u03BF\u03CD\u03C2", "\u03C3\u03C5\u03BD", "\u03BC\u03B5\u03AF\u03BF\u03BD", "\u03AF\u03C3\u03BF\u03BD", "\u03BA\u03B1\u03B9", "\u03AD\u03C9\u03C2" } },
            { "es", new[] { "por ciento", "euros", "d\u00F3lares", "libras", "grados", "m\u00E1s", "menos", "igual a", "y", "a" } },
            { "fi", new[] { "prosenttia", "euroa", "dollaria", "puntaa", "astetta", "plus", "miinus", "on yht\u00E4 kuin", "ja", "viiva" } },
            { "fr", new[] { "pour cent", "euros", "dollars", "livres", "degr\u00E9s", "plus", "moins", "\u00E9gale", "et", "\u00E0" } },
            { "he", new[] { "\u05D0\u05D7\u05D5\u05D6", "\u05D0\u05D9\u05E8\u05D5", "\u05D3\u05D5\u05DC\u05E8", "\u05E4\u05D0\u05D5\u05E0\u05D3", "\u05DE\u05E2\u05DC\u05D5\u05EA", "\u05E4\u05DC\u05D5\u05E1", "\u05DE\u05D9\u05E0\u05D5\u05E1", "\u05E9\u05D5\u05D5\u05D4", "\u05D5", "\u05E2\u05D3" } },
            { "it", new[] { "per cento", "euro", "dollari", "sterline", "gradi", "pi\u00F9", "meno", "uguale a", "e", "a" } },
            { "ja", new[] { "\u30D1\u30FC\u30BB\u30F3\u30C8", "\u30E6\u30FC\u30ED", "\u30C9\u30EB", "\u30DD\u30F3\u30C9", "\u5EA6", "\u30D7\u30E9\u30B9", "\u30DE\u30A4\u30CA\u30B9", "\u30A4\u30B3\u30FC\u30EB", "\u3068", "\u304B\u3089" } },
            { "ko", new[] { "\uD37C\uC13C\uD2B8", "\uC720\uB85C", "\uB2EC\uB7EC", "\uD30C\uC6B4\uB4DC", "\uB3C4", "\uB354\uD558\uAE30", "\uB9C8\uC774\uB108\uC2A4", "\uC740", "\uC640", "\uC5D0\uC11C" } },
            { "nl", new[] { "procent", "euro", "dollar", "pond", "graden", "plus", "min", "is gelijk aan", "en", "tot" } },
            { "pl", new[] { "procent", "euro", "dolar\u00F3w", "funt\u00F3w", "stopni", "plus", "minus", "r\u00F3wna si\u0119", "i", "do" } },
            { "pt", new[] { "por cento", "euros", "d\u00F3lares", "libras", "graus", "mais", "menos", "igual a", "e", "a" } },
            { "sv", new[] { "procent", "euro", "dollar", "pund", "grader", "plus", "minus", "\u00E4r lika med", "och", "till" } },
            { "nb", new[] { "prosent", "euro", "dollar", "pund", "grader", "pluss", "minus", "er lik", "og", "til" } },
            { "tr", new[] { "y\u00FCzde", "euro", "dolar", "sterlin", "derece", "art\u0131", "eksi", "e\u015Fittir", "ve", "ila" } },
            { "zh", new[] { "\u767E\u5206\u4E4B", "\u6B27\u5143", "\u7F8E\u5143", "\u82F1\u9551", "\u5EA6", "\u52A0", "\u8D1F", "\u7B49\u4E8E", "\u548C", "\u5230" } },
            { "en", new[] { "percent", "euros", "dollars", "pounds", "degrees", "plus", "minus", "equals", "and", "to" } }
        };
        static readonly Dictionary<string, Dictionary<string, string>> Rates = new Dictionary<string, Dictionary<string, string>> {
            { "fi", new Dictionary<string, string> { { "km/h", "kilometri\u00E4 tunnissa" }, { "m/s", "metri\u00E4 sekunnissa" }, { "kk", "kuukaudessa" }, { "v", "vuodessa" }, { "vko", "viikossa" }, { "pv", "p\u00E4iv\u00E4ss\u00E4" }, { "h", "tunnissa" }, { "min", "minuutissa" }, { "s", "sekunnissa" }, { "kpl", "kappaleelta" }, { "kg", "kilolta" }, { "l", "litralta" }, { "hl\u00F6", "henkil\u00F6lt\u00E4" }, { "kWh", "kilowattitunnilta" } } },
            { "sv", new Dictionary<string, string> { { "km/h", "kilometer i timmen" }, { "m/s", "meter per sekund" }, { "m\u00E5n", "i m\u00E5naden" }, { "\u00E5r", "om \u00E5ret" }, { "vecka", "i veckan" }, { "dag", "om dagen" }, { "h", "i timmen" }, { "tim", "i timmen" }, { "kg", "per kilo" }, { "st", "styck" } } },
            { "de", new Dictionary<string, string> { { "km/h", "Kilometer pro Stunde" }, { "m/s", "Meter pro Sekunde" }, { "Monat", "pro Monat" }, { "Jahr", "pro Jahr" }, { "Woche", "pro Woche" }, { "Tag", "pro Tag" }, { "h", "pro Stunde" }, { "Std.", "pro Stunde" }, { "kg", "pro Kilo" } } },
            { "fr", new Dictionary<string, string> { { "km/h", "kilom\u00E8tres par heure" }, { "m/s", "m\u00E8tres par seconde" }, { "mois", "par mois" }, { "an", "par an" }, { "jour", "par jour" }, { "h", "par heure" }, { "kg", "le kilo" } } },
            { "es", new Dictionary<string, string> { { "km/h", "kil\u00F3metros por hora" }, { "m/s", "metros por segundo" }, { "mes", "al mes" }, { "a\u00F1o", "al a\u00F1o" }, { "d\u00EDa", "al d\u00EDa" }, { "h", "por hora" }, { "kg", "por kilo" } } },
            { "it", new Dictionary<string, string> { { "km/h", "chilometri all'ora" }, { "m/s", "metri al secondo" }, { "mese", "al mese" }, { "anno", "all'anno" }, { "giorno", "al giorno" }, { "h", "all'ora" }, { "kg", "al chilo" } } },
            { "nl", new Dictionary<string, string> { { "km/h", "kilometer per uur" }, { "m/s", "meter per seconde" }, { "maand", "per maand" }, { "jaar", "per jaar" }, { "week", "per week" }, { "dag", "per dag" }, { "uur", "per uur" }, { "kg", "per kilo" } } },
            { "da", new Dictionary<string, string> { { "km/t", "kilometer i timen" }, { "m/s", "meter i sekundet" }, { "md.", "om m\u00E5neden" }, { "m\u00E5ned", "om m\u00E5neden" }, { "\u00E5r", "om \u00E5ret" }, { "dag", "om dagen" }, { "kg", "per kilo" } } },
            { "pt", new Dictionary<string, string> { { "km/h", "quil\u00F3metros por hora" }, { "m/s", "metros por segundo" }, { "m\u00EAs", "por m\u00EAs" }, { "ano", "por ano" }, { "dia", "por dia" }, { "h", "por hora" }, { "kg", "por quilo" } } },
            { "pl", new Dictionary<string, string> { { "km/h", "kilometr\u00F3w na godzin\u0119" }, { "m/s", "metr\u00F3w na sekund\u0119" }, { "mies.", "miesi\u0119cznie" }, { "rok", "rocznie" }, { "dzie\u0144", "dziennie" }, { "h", "na godzin\u0119" }, { "kg", "za kilogram" } } }
        };

        static string Day(int day, int month, string year, string lang)
        {
            if (lang == "ja" || lang == "zh") return year + "\u5E74" + month + "\u6708" + day + "\u65E5";
            if (lang == "ko") return year + "\uB144 " + month + "\uC6D4 " + day + "\uC77C";
            try
            {
                string name = new CultureInfo(lang == "no" ? "nb" : lang).DateTimeFormat.MonthGenitiveNames[month - 1], of = lang == "es" || lang == "pt" ? " de " : " ";
                bool dot = lang == "de" || lang == "fi" || lang == "da" || lang == "nb" || lang == "no";
                return name.Length < 3 || char.IsDigit(name[0]) ? null : day + (dot ? ". " : of) + name + of + year;
            }
            catch (ArgumentException) { return null; }
        }

        static string Worded(string s, string lang)
        {
            string[] w;
            if (!Signs.TryGetValue(lang == "no" ? "nb" : lang, out w)) return s;
            const string Number = @"\d+(?:[.,\u00A0 ]\d+)*";
            bool first = lang == "tr" || lang == "zh";
            s = Regex.Replace(s, @"(?<![\w./-])(?:(\d{1,2})([./])(\d{1,2})\2(\d{4})|(\d{4})-(\d{2})-(\d{2}))(?![\w/-]|\.\d)", delegate(Match m)
            {
                bool iso = m.Groups[5].Success;
                int day = int.Parse(m.Groups[iso ? 7 : 1].Value), month = int.Parse(m.Groups[iso ? 6 : 3].Value);
                return day < 1 || day > 31 || month < 1 || month > 12 ? m.Value : Day(day, month, m.Groups[iso ? 5 : 4].Value, lang) ?? m.Value;
            }, Plain);
            Dictionary<string, string> rate;
            if (Rates.TryGetValue(lang, out rate))
            {
                foreach (KeyValuePair<string, string> kv in rate)
                    if (kv.Key.IndexOf('/') > 0) s = Regex.Replace(s, @"(?<=\d)\s?" + Regex.Escape(kv.Key) + @"(?![\w/])", " " + kv.Value, Plain);
                s = Regex.Replace(s, @"(?<=[\d%\u20AC$\u00A3]\s?|\p{L}{2,})\s?/\s?(\p{L}+\.?)(?!\w)", delegate(Match m) { string v; return rate.TryGetValue(m.Groups[1].Value, out v) || rate.TryGetValue(m.Groups[1].Value.TrimEnd('.'), out v) ? " " + v : m.Value; }, Plain);
            }
            s = Regex.Replace(s, @"(?<=\d)\s?(?:\.{2,3}|\u2026)\s?(?=[\u2212-]?\d)", " " + w[9] + " ", Plain);
            s = Regex.Replace(s, @"(?<![\w.,)\]%])[\u2212-](?=\d)|(?<!\d\s?)\u2212(?=\d)", " " + w[6] + " ", Plain);
            s = Regex.Replace(s, @"(?<![\w)])\+(?=\d)|(?<=\S)\s+\+\s+(?=\S)", " " + w[5] + " ", Plain);
            s = Regex.Replace(s, @"(?<=\S)\s*=\s*(?=\S)", " " + w[7] + " ", Plain);
            s = Regex.Replace(s, @"(?<=\S)\s*&\s*(?=\S)", " " + w[8] + " ", Plain);
            s = Regex.Replace(s, @"([\u20AC$\u00A3])\s?(" + Number + ")", "$2 $1", Plain);
            s = first ? Regex.Replace(s, "(" + Number + @")\s?%|%\s?(" + Number + ")", delegate(Match m) { return " " + w[0] + " " + (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value) + " "; }, Plain) : Regex.Replace(s, @"\s?%(?::\p{L}+)?", " " + w[0] + " ", Plain);
            s = Regex.Replace(s, @"\s?\u20AC(?::\p{L}+)?", " " + w[1] + " ", Plain);
            s = Regex.Replace(s, @"\s?\$", " " + w[2] + " ", Plain);
            s = Regex.Replace(s, @"\s?\u00A3", " " + w[3] + " ", Plain);
            s = Regex.Replace(s, @"\s?(?:\u00B0\s?[CF]\b|\u2103|\u2109|\u00B0)(?::\p{L}+)?", " " + w[4] + " ", Plain);
            if (lang == "fi") s = Regex.Replace(s, @"(?<![\p{L}\p{Nd}.,:/-])(0|[1-9]\d{0,2})\s?[\u2010-\u2015-]\s?([1-9]\d{0,2})(?![\p{Nd}/:-]|[.,]\d|\s\d{3})", delegate(Match m) { return NumberWords.FromTo(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) ?? m.Value; }, Plain);
            return Regex.Replace(s, @"(?<=(?<![\p{L}\p{Nd}.-])\d[\d.,:]*)\s?[\u2010-\u2015-]\s?(?=\d)", " " + w[9] + " ", Plain);
        }

        internal static string Simple(string text, string lang)
        {
            bool en = lang == "en" || string.IsNullOrEmpty(lang);
            string s = Worded(" " + (text ?? "").Normalize(NormalizationForm.FormC) + " ", en ? "en" : lang);
            s = Regex.Replace(s, @"(?<=\p{L})[\u2019\u02BC](?=\p{L})", "'", Plain);
            s = Regex.Replace(s, @"[""\u201C-\u201F\u2039\u203A\u00AB\u00BB\u2018\u2019\u201A\u300C-\u300F]|(?<!\p{L})'|'(?!\p{L})", " ", Plain);
            s = Regex.Replace(s, @"(?<![\d:])(\d{1,2}):00(?![\d:])", "$1", Plain);
            s = Regex.Replace(s, @"(?<![\d:])(\d{1,2}):([0-5]\d)(?![\d:])", "$1 $2", Plain);
            s = Regex.Replace(s, @"(?<=\d):(?=\d)", en ? " to " : " ", Plain);
            s = Regex.Replace(s, @"\s*(?:\u2026|\.\s?\.)[.\u2026\s]*(?=(\S)?)", delegate(Match m) { string n = m.Groups[1].Value; return n == "," ? "" : n.Length > 0 && (char.IsLower(n[0]) || char.IsDigit(n[0])) ? ", " : ". "; }, Plain);
            s = Regex.Replace(s, @"(?<=\d)\s?[\u2010-\u2015]\s?(?=\d)", en ? " to " : "-", Plain);
            s = Regex.Replace(s, @"\s*[!?\uFF01\uFF1F\u061F]{2,}", delegate(Match m) { return m.Value.IndexOf('\u061F') >= 0 ? "\u061F " : m.Value.IndexOfAny(new char[] { '?', '\uFF1F' }) >= 0 ? "? " : "! "; }, Plain);
            s = Regex.Replace(s, @"\s*[:;](?=\s)|\s+[-\u2010-\u2015]+(?=\s)|\s*[\u2013-\u2015]\s*|\s*[()\[\]{}|]\s*", ", ", Plain);
            s = s.Replace('\uFF1A', '\uFF0C').Replace('\uFF1B', '\uFF0C').Replace('\u061B', '\u060C');
            if (en) s = Regex.Replace(s, @"\s*&\s*", " and ", Plain);
            string dot = en ? "point" : Point(lang);
            if (dot != null) s = Regex.Replace(s, en || lang == "ja" || lang == "ko" || lang == "zh" ? @"(?<![\d.,])(\d+)\.(\d{1,4})(?![\d.,]*\d)" : @"(?<![\d.,])(\d+),(\d{1,4})(?![\d.,]*\d)", "$1 " + dot + " $2", Plain);
            s = Regex.Replace(s, @"[^\p{L}\p{M}\p{Nd}\s.,!?'\u3001\u3002\uFF0C\uFF01\uFF1F\u060C\u061F-]", " ", Plain);
            s = Regex.Replace(s, @"\s+(?=[,.!?])", "", Plain);
            s = Regex.Replace(s, @",(?:\s*,)+", ",", Plain);
            s = Regex.Replace(s, @",+(?=[.!?])|(?<=[.!?]),+", "", Plain);
            s = Regex.Replace(s, @"(?<=[\u3002\uFF01\uFF1F])\.+", "", Plain);
            s = Regex.Replace(s, @"\s+", " ", Plain).Trim(' ', ',', '-');
            if (!Regex.IsMatch(s, @"[\p{L}\p{Nd}]", Plain)) return "";
            string[] signs;
            string tongue = en ? "en" : lang == "no" ? "nb" : lang;
            s = LetterWords.Say(s, tongue);
            s = NumberWords.Spell(s, tongue, dot, Signs.TryGetValue(tongue, out signs) ? signs[5] : "plus");
            s = Regex.Replace(s, @"(?<![\p{L}\p{Nd}])\p{Lu}{6,}(?![\p{L}\p{Nd}])", delegate(Match m) { return m.Value[0] + m.Value.Substring(1).ToLowerInvariant(); }, Plain);
            return ".!?\u3002\uFF01\uFF1F\u061F".IndexOf(s[s.Length - 1]) >= 0 ? s : s + ".";
        }

        static bool Again(string text) { return Regex.IsMatch(text, @"\b([\p{L}\d]+)(?:[\s,.!\-]+\1\b){2,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }

        public static string Say(string id, string voice, string lang, string text, CancelToken ct, out short[] pcm, out int rate) { return Say(id, voice, lang, text, ct, out pcm, out rate, 0); }

        static string Say(string id, string voice, string lang, string text, CancelToken ct, out short[] pcm, out int rate, int depth)
        {
            pcm = null;
            rate = 24000;
            if (!Kokoro(id) && depth == 0) text = Simple(text, lang);
            if (text.Length == 0) { pcm = new short[0]; return null; }
            string err = Warm(id, ct);
            if (err != null) return err;
            bool free = !Kokoro(id);
            double usual = 0.4;
            foreach (char c in text) if (char.IsLetterOrDigit(c)) usual += (c >= 0x3040 && c < 0xFB00 ? 3 : 1) / 13.0;
            int most = free ? (int)Math.Min(1000, (usual * 2.2 + 2.5) / 0.08) : 1000;
            Dictionary<string, object> body = Json.O("input", text, "voice", voice, "response_format", "pcm16", "n_predict", most);
            DateTime from = DateTime.UtcNow;
            double own = OwnWork();
            if (free) body["lang"] = lang.Length > 0 ? lang : "en";
            bool again = Again(text), bad = false;
            double[] stuck = null;
            for (int turn = 0; turn < 3; turn++)
            {
                if (free && !Phonon(id)) body["temperature"] = turn == 0 ? 0.6 : turn == 1 ? 0.95 : 0.75;
                from = DateTime.UtcNow;
                own = OwnWork();
                HttpResult r = SpeechEngine.Voice.Post("/tts", body, ct);
                if (r.Status != 200 || r.Bytes == null || r.Bytes.Length < 2) return r.Error ?? "HTTP " + r.Status;
                Match m = RateIn.Match(r.ContentType ?? "");
                if (m.Success) rate = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                pcm = new short[r.Bytes.Length / 2];
                Buffer.BlockCopy(r.Bytes, 0, pcm, 0, pcm.Length * 2);
                double length = pcm.Length / (double)rate;
                stuck = !free || again ? null : StuckSound.In(pcm, rate);
                bad = free && (length >= most * 0.08 - 0.3 || length <= usual * 0.35 || stuck != null);
                if (!bad || ct != null && ct.IsCancelled) break;
            }
            if (bad)
            {
                int cut = depth > 1 || text.Length < 24 ? -1 : text.LastIndexOf(' ', text.Length / 2);
                short[] a, b;
                if (cut > 6 && Say(id, voice, lang, text.Substring(0, cut), ct, out a, out rate, depth + 1) == null && Say(id, voice, lang, text.Substring(cut + 1), ct, out b, out rate, depth + 1) == null)
                {
                    pcm = new short[a.Length + b.Length];
                    a.CopyTo(pcm, 0);
                    b.CopyTo(pcm, a.Length);
                    return null;
                }
                if (stuck != null)
                {
                    int from2 = Math.Min(pcm.Length, (int)((stuck[0] + stuck[2]) * rate)), to = Math.Min(pcm.Length, (int)((stuck[0] + stuck[1]) * rate));
                    short[] left = new short[from2 + pcm.Length - to];
                    Array.Copy(pcm, 0, left, 0, from2);
                    Array.Copy(pcm, to, left, from2, pcm.Length - to);
                    pcm = left;
                }
            }
            double took = (DateTime.UtcNow - from).TotalSeconds, secs = pcm.Length / (double)rate;
            bool calm = OwnWork() - own < took * 0.5;
            if (took > 0.01 && secs > 1 && (calm || made == 0)) lock (gate) { speed = made == 0 ? secs / took : speed * 0.6 + secs / took * 0.4; if (calm) made++; }
            return null;
        }
    }

    static class StuckSound
    {
        const int Bands = 14;

        static double[][] Shape(short[] pcm, int rate)
        {
            int hop = rate / 50, n = rate / 25, size = 1024, count = Math.Max(0, (pcm.Length - n) / hop);
            int[] edge = new int[Bands + 1];
            double top = Math.Min(7000, rate / 2 - 200);
            for (int i = 0; i <= Bands; i++) edge[i] = (int)Math.Ceiling(150 * Math.Pow(top / 150, i / (double)Bands) * size / rate);
            double[][] f = new double[count][];
            double[] re = new double[size], im = new double[size];
            for (int t = 0; t < count; t++)
            {
                Array.Clear(re, 0, size);
                Array.Clear(im, 0, size);
                for (int i = 0; i < n && i < size; i++) re[i] = pcm[t * hop + i] / 32768.0 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (n - 1)));
                Turn(re, im);
                f[t] = new double[Bands];
                for (int b = 0; b < Bands; b++)
                {
                    double sum = 0;
                    int k = 0;
                    for (int i = edge[b]; i < Math.Max(edge[b] + 1, edge[b + 1]) && i < size / 2; i++, k++) sum += re[i] * re[i] + im[i] * im[i];
                    f[t][b] = Math.Log(sum / Math.Max(1, k) + 1e-7);
                }
            }
            return f;
        }

        static void Turn(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { double x = re[i]; re[i] = re[j]; re[j] = x; x = im[i]; im[i] = im[j]; im[j] = x; }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double a = -2 * Math.PI / len, wr = Math.Cos(a), wi = Math.Sin(a);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int p = i + k, q = p + len / 2;
                        double tr = re[q] * cr - im[q] * ci, ti = re[q] * ci + im[q] * cr;
                        re[q] = re[p] - tr; im[q] = im[p] - ti; re[p] += tr; im[p] += ti;
                        double nr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = nr;
                    }
                }
            }
        }

        static double[] Spread(double[] v, int w)
        {
            double[] sum = new double[v.Length + 1], r = new double[v.Length];
            for (int i = 0; i < v.Length; i++) sum[i + 1] = sum[i] + v[i];
            for (int i = 0; i < v.Length; i++) r[i] = sum[Math.Min(v.Length, i + w + 1)] - sum[Math.Max(0, i - w)];
            return r;
        }

        static double At(List<double> sorted, double share) { return sorted[Math.Max(0, Math.Min(sorted.Count - 1, (int)Math.Round(share * (sorted.Count - 1))))]; }

        public static double[] In(short[] pcm, int rate)
        {
            if (pcm == null || rate < 8000 || pcm.Length < rate * 1.3) return null;
            double[][] f = Shape(pcm, rate);
            int count = f.Length;
            if (count < 60) return null;
            double[] level = new double[count];
            for (int b = 0; b < Bands; b++)
            {
                List<double> all = new List<double>();
                for (int t = 0; t < count; t++) all.Add(f[t][b]);
                all.Sort();
                double low = At(all, .98) - 9, mean = 0;
                for (int t = 0; t < count; t++) { f[t][b] = Math.Max(low, f[t][b]); level[t] += f[t][b] / Bands; mean += f[t][b] / count; }
                for (int t = 0; t < count; t++) f[t][b] -= mean;
            }
            List<double> loud = new List<double>(level);
            loud.Sort();
            double floor = At(loud, .95) - 4.5, most = 0;
            double[] best = null;
            double[] power = new double[count];
            for (int t = 0; t < count; t++) foreach (double v in f[t]) power[t] += v * v;
            for (int lag = 6; lag < 48; lag++)
            {
                double[] same = new double[count];
                for (int d = -2; d <= 2; d++)
                {
                    int k = lag + d, n = count - k;
                    if (n < 20) continue;
                    double[] c = new double[n], a = new double[n], z = new double[n];
                    for (int t = 0; t < n; t++) { double s = 0; for (int b = 0; b < Bands; b++) s += f[t][b] * f[t + k][b]; c[t] = s; a[t] = power[t]; z[t] = power[t + k]; }
                    c = Spread(c, 10); a = Spread(a, 10); z = Spread(z, 10);
                    for (int t = 0; t < n; t++) same[t] = Math.Max(same[t], c[t] / Math.Sqrt(a[t] * z[t] + 1e-6));
                }
                for (int i = 0; i < count; i++)
                {
                    if (same[i] <= .72) continue;
                    int j = i, high = 0;
                    while (j < count && same[j] > .72) j++;
                    int end = Math.Min(count, j + lag);
                    for (int t = i; t < end; t++) if (level[t] > floor) high++;
                    double length = (j - i + lag) * .02;
                    if (length > 1.05 && length > most && length >= lag * .052 && high > (end - i) * .4) { most = length; best = new[] { i * .02, length, lag * .02 }; }
                    i = j;
                }
            }
            return best;
        }
    }
}
