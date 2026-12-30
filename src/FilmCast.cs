using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class Speaker
    {
        public string Model, Voice = "", Tone = "", Told, Lang = "";
        public bool Whole;
        public string Key { get { return Model + "|" + Voice + "|" + Tone; } }
    }

    static class FilmCast
    {
        const RegexOptions Plain = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        static readonly string[][] Women =
        {
            new[] { "Sulafat", "warm" }, new[] { "Vindemiatrix", "gentle" }, new[] { "Achernar", "soft" }, new[] { "Kore", "firm" }, new[] { "Erinome", "clear" }, new[] { "Aoede", "breezy" }, new[] { "Callirrhoe", "easy-going" },
            new[] { "Autonoe", "bright" }, new[] { "Zephyr", "bright" }, new[] { "Laomedeia", "upbeat" }, new[] { "Leda", "youthful" }, new[] { "Gacrux", "mature" }, new[] { "Despina", "smooth" }, new[] { "Pulcherrima", "forward" }
        };

        static readonly string[][] Men =
        {
            new[] { "Charon", "informative" }, new[] { "Achird", "friendly" }, new[] { "Iapetus", "clear" }, new[] { "Algieba", "smooth" }, new[] { "Schedar", "even" }, new[] { "Zubenelgenubi", "casual" }, new[] { "Umbriel", "easy-going" },
            new[] { "Sadaltager", "knowledgeable" }, new[] { "Rasalgethi", "informative" }, new[] { "Puck", "upbeat" }, new[] { "Sadachbia", "lively" }, new[] { "Fenrir", "excitable" }, new[] { "Orus", "firm" }, new[] { "Alnilam", "firm" }, new[] { "Algenib", "gravelly" }, new[] { "Enceladus", "breathy" }
        };

        static readonly string[][] Kin =
        {
            new[] { @"\b(warm|kind|friendly|cosy|cozy|loving|tender)", "warm friendly gentle" },
            new[] { @"\b(calm|quiet|gentle|soft|soothing|relaxed|unhurried|slow|close|bedtime|intimate|whisper)", "gentle soft easy-going smooth breathy warm" },
            new[] { @"\b(deep|gravel|rough|hoarse|old|older|elder|elderly|aged|mature|grand|sixt|sevent|fift)", "mature gravelly" },
            new[] { @"\b(young|youth|teen|child|kid|girl|boy|student|twent)", "youthful upbeat lively" },
            new[] { @"\b(energetic|excited|lively|upbeat|cheerful|happy|playful|fun|fast|quick|joyful|enthusiastic)", "upbeat lively excitable bright" },
            new[] { @"\b(news|serious|factual|informative|expert|teacher|explain|narrator|documentary|knowledgeable|professor|scientist)", "informative knowledgeable clear even" },
            new[] { @"\b(casual|natural|everyday|conversational|neighbou?r|laid[- ]back|easy)", "casual easy-going breezy friendly" },
            new[] { @"\b(dry|deadpan|even|neutral|matter)", "even clear casual" },
            new[] { @"\b(strong|confident|firm|bold|powerful|commercial|advert|announcer)", "firm forward bright" }
        };

        static readonly string[] Narrators = { "Sulafat", "Charon", "Achird", "Erinome", "Iapetus", "Vindemiatrix" };

        static readonly Regex She = new Regex(@"\b(wom[ae]n|females?|girls?|lady|ladies|(?:grand)?mother|(?:grand)?ma|mum|mom|she|her|nai(?:nen|s\p{L}*)|tyt(?:tö|ö)\p{L}*|äi(?:ti|di)\p{L}*|rouva\p{L}*|naine|tüdruk\p{L}*|kvinn?(?:a|e|lig|d)\p{L}*|flick\p{L}*|pige\p{L}*|jente\p{L}*|frau(?:en\p{L}*)?|weiblich\p{L}*|mädchen\p{L}*|dam[ae]\p{L}{0,8}|vrouw\p{L}*|meisje|femmes?|féminin\p{L}*|femenin\p{L}*|feminin\p{L}*|femminil\p{L}*|filles?|mujer\p{L}*|chicas?|señoras?|mulher\p{L}*|menina|moça|donn[ae]|ragazz[ae]|signora|femeie|kobie[tc]\p{L}*|żeńsk\p{L}*|dziewcz\p{L}*|žen(?:a|y|sk\p{L}*)|dívk\p{L}*|женщин\p{L}*|женск\p{L}*|девуш\p{L}*|жін(?:к|оч)\p{L}*|nő(?:i)?|kadın\p{L}*|γυναίκ\p{L}*|γυναικ\p{L}*|nữ|wanita|perempuan)\b|女|여성|여자|महिला|औरत|امرأة|نسائي|אישה|אשה|נשי|หญิง", Plain);
        static readonly Regex Him = new Regex(@"\b(m[ae]n|males?|boys?|guy|gentlem[ae]n|(?:grand)?father|(?:grand)?pa|dad|he|his|mie(?:s\p{L}*|he\p{L}*)|poi(?:ka|ja)\p{L}*|herra\p{L}*|mees(?:h\p{L}*)?|manlig\p{L}*|mans\p{L}{3,}|mann(?:s\p{L}*|lig\p{L}*)?|mand(?:s\p{L}*|lig\p{L}*)?|pojk\p{L}*|kille\p{L}*|dreng\p{L}*|gutt\p{L}*|männlich\p{L}*|männer\p{L}*|herr|mannelijk\p{L}*|jongen|hommes?|masculin\p{L}*|garçon|hombre\p{L}*|chicos?|señor|varón|homem|homens|menino|rapaz|uomo|uomini|maschi\p{L}*|ragazzo|signore|bărbat\p{L}*|mężcz\p{L}*|męsk\p{L}*|muž\p{L}*|мужчин\p{L}*|мужск\p{L}*|парень|чолов\p{L}*|мъж\p{L}*|férfi\p{L}*|erkek\p{L}*|άν[τδ]ρ\p{L}*|αν[τδ]ρ\p{L}*|muš(?:k|ar)\p{L}*|pria|laki)\b|男|남성|남자|पुरुष|आदमी|رجل|ذكر|גבר|ผู้ชาย", Plain);

        static int Sex(string w) { return She.IsMatch(w) ? 1 : Him.IsMatch(w) ? 2 : 0; }

        public static string Pick(string wanted, string tone, int seed, out string how)
        {
            string w = (wanted ?? "").Trim(), mood = w + " " + tone;
            how = "";
            foreach (string[][] l in new[] { Women, Men }) foreach (string[] s in l) if (Regex.IsMatch(w, @"\b" + s[0] + @"\b", Plain)) { how = Regex.Replace(w, @"\b" + s[0] + @"\b", "", Plain); how = Said(how); return s[0]; }
            seed = Math.Abs(seed);
            if (w.Length == 0) return Narrators[seed % Narrators.Length];
            how = Regex.IsMatch(w, @"^\p{Lu}\p{L}+$") ? "" : Said(w);
            int sex = Sex(w), most = 0;
            StringBuilder kin = new StringBuilder(" ");
            foreach (string[] k in Kin) if (Regex.IsMatch(mood, k[0], Plain)) kin.Append(k[1]).Append(' ');
            string words = kin.ToString();
            List<string> best = new List<string>();
            foreach (string[][] l in new[] { Women, Men })
            {
                if (sex == 1 && l == Men || sex == 2 && l == Women) continue;
                foreach (string[] s in l)
                {
                    int n = Regex.Matches(words, " " + Regex.Escape(s[1]) + "(?= )").Count * 2 + (Array.IndexOf(Narrators, s[0]) >= 0 ? 1 : 0);
                    if (n < most) continue;
                    if (n > most) best.Clear();
                    most = n;
                    best.Add(s[0]);
                }
            }
            return best[seed % best.Count];
        }

        static string Said(string w)
        {
            w = Regex.Replace(w, @"\([^)]*\)", " ");
            w = Regex.Replace(w, @"\b(an?|the|in (?:her|his|their)(?: (?:early|mid|late))? \w+|with|voice|speaker|narrator|woman|man|female|male|girl|boy|lady|guy|person|old|older|elderly|young|younger|middle[- ]aged|finnish|english|german|swedish|native|british|american|accent)\b", " ", Plain);
            w = Regex.Replace(Regex.Replace(w, @"\s+", " "), @"(?:\s*,)+", ",").Trim(' ', ',', '.', ';', ':', '-');
            return w.Length < 3 || w.Length > 120 ? "" : w;
        }

        public static string Label(string voice)
        {
            foreach (string[] s in Women) if (s[0] == voice) return voice + ", a woman, " + s[1];
            foreach (string[] s in Men) if (s[0] == voice) return voice + ", a man, " + s[1];
            return voice;
        }

        internal static char Letter(string lang)
        {
            try { foreach (char c in new System.Globalization.CultureInfo(lang).NativeName) if (char.IsLetter(c)) return c; } catch (ArgumentException) { }
            return 'a';
        }

        internal static string Language(string lang)
        {
            try { return lang.Length == 0 ? "this language" : new System.Globalization.CultureInfo(lang).EnglishName; } catch (ArgumentException) { return "this language"; }
        }

        static bool Said(ToolContext ctx, string word)
        {
            foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "user" && !m.Hidden && m.Text != null && Regex.IsMatch(m.Text, word, Plain)) return true;
            return false;
        }

        static string Plainly(string w)
        {
            int sex = Sex(w);
            w = Regex.Replace(Regex.Replace(w, @"\b(woman|girl|lady|she)\b", "female", Plain), @"\b(man|boy|guy|he)\b", "male", Plain);
            string word = sex == 1 ? "female" : sex == 2 ? "male" : null;
            return word == null || Regex.IsMatch(w, @"\b" + word + @"\b", Plain) ? w : w + " " + word;
        }

        static bool Gemini(string id) { return id != null && id.StartsWith("google/", StringComparison.Ordinal); }

        static Speaker Directed(string model, string kept, string lang, string w, string tone, int seed)
        {
            string how, name = w.Length == 0 && model != VoiceModels.Wide ? VoiceModels.Voice(model, kept) : null;
            if (name == null) name = Pick(w, tone, seed, out how); else how = "";
            return new Speaker { Model = model, Voice = name, Lang = lang, Whole = true, Tone = tone.Length > 0 ? tone : how, Told = Label(name) + " (" + VoiceModels.Name(model) + ")" };
        }

        public static Speaker Of(ToolContext ctx, string text, string wanted, string tone, int seed, out string trouble)
        {
            trouble = null;
            string lang = Phrases.Of(text), w = (wanted ?? "").Trim(), set, kept;
            bool key;
            ReadAloud.Now(out set, out kept, out key);
            tone = Regex.Replace(tone ?? "", @"\s+", " ").Trim().TrimEnd('.');
            if (tone.Length > 160) tone = tone.Substring(0, 160);
            if (Regex.IsMatch(w, @"^(the )?windows\b", Plain)) set = VoiceModels.Windows;
            if (set == VoiceModels.Windows) return new Speaker { Model = set, Voice = kept, Lang = lang, Told = "the voice of Windows, as picked in Settings > Voice (it sounds like a robot; tell the user in half a sentence that the others there sound natural)" };
            bool can = key && !Net.Offline;
            if (can && Regex.IsMatch(w, @"\beleven ?labs\b", Plain) && Said(ctx, @"\beleven ?labs\b")) { if (set != VoiceModels.Eleven) kept = ""; set = VoiceModels.Eleven; }
            w = Regex.Replace(w, @"\b(an? )?eleven ?labs\b( voice)?[\s:,/-]*", "", Plain).Trim();
            if (LocalVoice.Is(set))
            {
                if (LocalVoice.Speaks(set, lang) && SpeechEngine.Installed(SpeechModels.Voice(set)))
                {
                    string v = ReadAloud.Fit(set, kept, Plainly(w));
                    return new Speaker { Model = set, Voice = v, Lang = lang, Told = VoiceModels.Name(set) + ", " + VoiceModels.Label(set, v) + ", on this PC" };
                }
            }
            else if (can && VoiceModels.Speaks(set, lang))
            {
                if (Gemini(set)) return Directed(set, kept, lang, w, tone, seed);
                string v = ReadAloud.Fit(set, kept, Plainly(w));
                return new Speaker { Model = set, Voice = v, Lang = lang, Whole = set == VoiceModels.Eleven, Told = VoiceModels.Name(set) + ", " + VoiceModels.Label(set, v) };
            }
            if (can && LocalVoice.Is(set) && (ctx.Cfg.Model == null || !ctx.Cfg.Model.Cloud))
            {
                PermissionAsk a = new PermissionAsk { Kind = "web", Title = "Use the internet", Detail = "A voice at OpenRouter speaks the text of the film: " + OfficeXml.Short(text, 200), Key = "web", Reason = VoiceModels.Name(set) + " doesn't speak " + Language(lang) + " or isn't on this PC yet. Only the words that are spoken leave your PC." };
                can = ctx.Cfg.WebAllowed && (ctx.Session.Perms.Auto || ctx.Approve(a));
            }
            if (can)
            {
                Speaker s = Directed(VoiceModels.Wide, "", lang, w, tone, seed);
                s.Told = Label(s.Voice) + " (" + VoiceModels.Name(s.Model) + ", because " + VoiceModels.Name(set) + (VoiceModels.Speaks(set, lang) ? " isn't on this PC yet" : " doesn't speak " + Language(lang)) + ")";
                return s;
            }
            foreach (string id in new[] { VoiceModels.LocalIds[0], VoiceModels.LocalIds[2], VoiceModels.LocalIds[1] })
            {
                if (!LocalVoice.Speaks(id, lang) || !SpeechEngine.Installed(SpeechModels.Voice(id))) continue;
                string v = ReadAloud.Fit(id, "", Plainly(w));
                return new Speaker { Model = id, Voice = v, Lang = lang, Told = VoiceModels.Name(id) + ", " + VoiceModels.Label(id, v) + ", on this PC" };
            }
            trouble = "There is no natural voice for " + Language(lang) + " here. What is left is the one of Windows, which sounds like a robot, and nobody should get that by surprise. Make the film without a voice (leave say out: short words in the picture, music and real sounds carry it) and tell the user in one sentence what would give it a voice: an OpenRouter key under Settings > Models (one or two cents a minute), or LFM3-Audio under Settings > Voice, which runs on this PC and speaks 19 languages. Only if they want the voice of Windows anyway: voice: \"windows\".";
            return null;
        }
    }
}
