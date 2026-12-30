using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    static class VoiceModels
    {
        public const string Windows = "windows";
        public const string Default = "hexgrad/kokoro-82m";
        public const string Wide = "google/gemini-3.8-flash-tts";
        public const string Eleven = "elevenlabs/eleven-flash-v2.5";
        public static readonly string[] LocalIds = { "local/kokoro-82m", "local/phonon-31m", "local/lfm3-audio-2b", Windows };
        public static readonly string[] LocalNames = { "Kokoro", "Phonon", "LFM3-Audio", "Windows voice" };
        public static readonly string[] LocalNotes = { "natural English voices", "one English voice, the lightest", "19 languages, for a fast processor", "sounds robotic" };
        public static readonly string[] CloudIds = { Default, "google/gemini-3.8-flash-lite-tts", "mistralai/voxtral-mini-tts-3-0", Eleven };
        public static readonly string[] CloudNames = { "Kokoro", "Gemini 3.8 Flash Lite TTS", "Voxtral TTS 3", "ElevenLabs Flash v2.5" };
        public static readonly string[] CloudNotes = { "the cheapest, natural English voices", "many languages, steerable tone", "expressive", "the most natural, costs the most" };
        static readonly string[] KokoroVoices = { "af_heart", "af_bella", "af_nicole", "af_sarah", "af_sky", "af_nova", "af_alloy", "af_aoede", "af_jessica", "af_kore", "af_river", "am_adam", "am_echo", "am_eric", "am_fenrir", "am_liam", "am_michael", "am_onyx", "am_puck", "bf_alice", "bf_emma", "bf_isabella", "bf_lily", "bm_daniel", "bm_fable", "bm_george", "bm_lewis" };
        static readonly string[] LfmVoices = { "female", "male" }, PhononVoices = { "default" };
        static readonly string[][] cloudVoices = {
            KokoroVoices,
            new[] { "Kore", "Zephyr", "Puck", "Charon", "Fenrir", "Leda", "Orus", "Aoede", "Callirrhoe", "Autonoe", "Enceladus", "Iapetus" },
            new[] { "en_paul_neutral", "en_paul_cheerful", "en_paul_confident", "en_paul_happy", "en_paul_excited" },
            new[] { "george", "sarah", "adam", "alice", "bella", "bill", "brian", "callum", "charlie", "chris", "daniel", "eric" }
        };

        public static string Known(string id) { return OnPc(id) || Array.IndexOf(CloudIds, id ?? "") >= 0 ? id : Default; }

        static readonly HashSet<string> Spoken = new HashSet<string>("ar bg cs da de el en es fi fr hi hr hu id it ja ko ms nb nl no pl pt ro ru sk sv ta tr uk vi zh".Split(' ')), Unspoken = new HashSet<string>("fi sv th lt sl sw my so".Split(' '));

        public static bool Speaks(string id, string lang)
        {
            if (string.IsNullOrEmpty(lang) || lang == "en" || id == Wide || id == Windows) return true;
            if (LocalVoice.Is(id)) return LocalVoice.Speaks(id, lang);
            return id == Eleven ? Spoken.Contains(lang) : id.StartsWith("google/", StringComparison.Ordinal) && !Unspoken.Contains(lang);
        }

        public static bool OnPc(string id) { return Array.IndexOf(LocalIds, id ?? "") >= 0; }

        public static string Name(string id)
        {
            if (id == Wide) return "Gemini 3.8 Flash TTS";
            id = Known(id);
            return OnPc(id) ? LocalNames[Array.IndexOf(LocalIds, id)] : CloudNames[Array.IndexOf(CloudIds, id)];
        }

        public static string[] VoicesOf(string id)
        {
            if (id == Wide) id = CloudIds[1];
            id = Known(id);
            if (id == Windows) return WindowsVoice.Names();
            return OnPc(id) ? id == LocalIds[0] ? KokoroVoices : id == LocalIds[1] ? PhononVoices : LfmVoices : cloudVoices[Array.IndexOf(CloudIds, id)];
        }

        static readonly HashSet<string> Women = new HashSet<string>("female Kore Zephyr Leda Aoede Callirrhoe Autonoe sarah alice bella".Split(' '));

        public static string Label(string id, string voice)
        {
            if (string.IsNullOrEmpty(voice)) return voice;
            if (id == Windows) return WindowsVoice.Label(voice);
            if (voice == "female" || voice == "male" || voice == "default") return Big(voice);
            string[] p = voice.Split('_');
            if (Array.IndexOf(KokoroVoices, voice) >= 0) return Big(p[1]) + " (" + (p[0][1] == 'm' ? "male" : "female") + ", " + (p[0][0] == 'b' ? "British" : "American") + ")";
            if (p.Length == 3) return Big(p[1]) + " (male, " + p[2] + ")";
            return Big(voice) + (Women.Contains(voice) ? " (female)" : " (male)");
        }

        static string Big(string s) { return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        public static string Voice(string id, string voice)
        {
            string[] v = VoicesOf(id);
            if (!string.IsNullOrEmpty(voice) && Array.IndexOf(v, voice) >= 0) return voice;
            return v.Length > 0 ? v[0] : "";
        }

        public static string Format(string id) { return id != null && id.StartsWith("google/", StringComparison.Ordinal) ? "wav" : "mp3"; }
    }

    static class SpeechText
    {
        const RegexOptions O = RegexOptions.CultureInvariant;
        const RegexOptions OI = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

        static readonly Regex Fence = new Regex(@"^\s*(`{3,}|~{3,})\s*([\w+#.-]*)", O);
        static readonly Regex Bullet = new Regex(@"^\s*(?:[-*+\u2022\u25E6\u25AA\u2023]|(\d{1,3})[.)])\s+(?:\[([ xX])\]\s+)?", O);
        static readonly Regex Heading = new Regex(@"^\s*#{1,6}\s+", O);
        static readonly Regex HeadNumber = new Regex(@"^(\d{1,3})[.)]\s+", O);
        static readonly Regex BoldLine = new Regex(@"^\s*(\*\*|__)(?:(?!\1).)+\1\s*:?\s*$", O);
        static readonly Regex Quote = new Regex(@"^\s*(?:>\s?)+", O);
        static readonly Regex Rule = new Regex(@"^\s*([-*_=]\s*){3,}$", O);
        static readonly Regex TableSep = new Regex(@"^\s*\|?\s*:?-{2,}:?\s*(?:\|\s*:?-{2,}:?\s*)*\|?\s*$", O);
        static readonly Regex Sources = new Regex(@"^\s*(?:\*\*|__|#+\s*)?(?:" + Phrases.SourceWords + @")\s*(?:\*\*|__)?\s*[:\uFF1A]?\s*(?:\*\*|__)?\s*(?:[:\uFF1A]\s*)?(?:$|\[|<?https?:)", OI);
        static readonly Regex Definition = new Regex(@"^\s*\[\^?[\w .-]+\]:\s", O);
        static readonly Regex ImageLine = new Regex(@"^\s*(?:\[?!\[[^\]]*\]\([^)]*\)(?:\]\([^)]*\))?\s*|<img\b[^>]*>\s*)+$", OI);

        static readonly Regex Code = new Regex(@"(`+)(.+?)\1", O);
        static readonly Regex InlineMath = new Regex(@"\$\$(.+?)\$\$|(?<![\\$\w])\$(?=[^\s$])((?:\\.|[^$\\\n])+?)(?<=[^\s\\])\$(?![\w$])|\\\((.+?)\\\)|\\\[(.+?)\\\]", O);
        static readonly Regex Image = new Regex(@"!\[([^\]]*)\]\(\s*<?((?:[^()<>\n]|\([^()\n]*\))*?)>?(?:\s+""[^""\n]*"")?\s*\)|<img\b[^>]*>", OI);
        static readonly Regex PictureFile = new Regex(@"\.(?:png|jpe?g|jfif|gif|bmp|webp|heic|heif|avif|tiff?|jxl|ico)$", OI);
        static readonly Regex Scheme = new Regex(@"^[a-z][a-z0-9+-]+:(?!\d)", OI);
        static readonly Regex Link = new Regex(@"\[([^\]]+)\]\(\s*(?:<[^>\n]*>|(?:[^()\n]|\([^()\n]*\))*?)(?:\s+""[^""\n]*"")?\s*\)", O);
        static readonly Regex Guid = new Regex(@"(?<![\w-])[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}(?![\w-])", O);
        static readonly Regex Token = new Regex(@"(?<![\w/+=.-])[\w/+=-]{7,}(?![\w/+=-]|\.\w)", O);
        static readonly Regex HexPart = new Regex(@"^(?=[0-9a-fA-F]*[a-fA-F])(?=[0-9a-fA-F]*\d)[0-9a-fA-F]{7,}$", O);
        static readonly Regex MixedPart = new Regex(@"^(?=(?:[A-Za-z0-9+/]*\d){3})(?=(?:[A-Za-z0-9+/]*[A-Za-z]){3})[A-Za-z0-9+/]{12,}=*$", O);
        static readonly Regex CodeNamed = new Regex(@"\b(?:commit|hash|sha-?(?:1|256|512)?|checksum|id|uuid|guid|token|key|digest|build|run)\s*[:#]?\s*$", OI);
        static readonly Regex NameCode = new Regex(@"(?:^|[-_ .])(?:[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}|(?=[0-9a-fA-F]*[a-fA-F])(?=[0-9a-fA-F]*\d)[0-9a-fA-F]{8,}|(?=(?:[A-Za-z0-9]*\d){3})(?=(?:[A-Za-z0-9]*[A-Za-z]){3})[A-Za-z0-9]{16,})(?=$|[-_ .])", O);
        static readonly Regex RefLink = new Regex(@"\[([^\]]+)\]\[[^\]]*\]", O);
        static readonly Regex AutoLink = new Regex(@"<((?:https?|ftp|mailto):[^>\s]+)>", OI);
        static readonly Regex Url = new Regex(@"\b(?:https?|ftp|file)://[^\s<>""'`]+", OI);
        static readonly Regex Www = new Regex(@"(?<![\w./@])www\.[\w-]+(?:\.[\w-]+)+[^\s<>""'`]*", OI);
        static readonly Regex Host = new Regex(@"^(?:[a-z][\w+.-]*:)?//(?:[^@/\s]*@)?([^/:?#\s]+)", OI);
        static readonly Regex Email = new Regex(@"(?<![\w.+-])([\w.+-]+)@([\w-]+(?:\.[\w-]+)+)", O);
        static readonly Regex WinPath = new Regex(@"(?:(?<!\w)[A-Za-z]:[\\/]|\\\\)[^\s`*<>""|,;]*", O);
        static readonly Regex RootPath = new Regex(@"(?<![\w./:\\])~?/(?:[\w.-]+/)+[\w.-]*", O);
        static readonly Regex RelPath = new Regex(@"(?<![\w./:\\-])(?:\.{1,2}[\\/])?[\w.-]+(?:[\\/][\w.-]+)+[\\/]?", O);
        static readonly Regex Cite = new Regex(@"\[\d+(?:\s*[,\u2013-]\s*\d+)*\]|\[\^[\w-]+\]|\u3010[^\u3011]*\u3011", O);
        static readonly Regex Strong = new Regex(@"(\*\*|__)(?=\S)(.+?)(?<=\S)\1", O);
        static readonly Regex Em = new Regex(@"(?<![\w*\\])\*(?=\S)(.+?)(?<=\S)\*(?![\w*])|(?<![\w_\\])_(?=\S)(.+?)(?<=\S)_(?![\w_])", O);
        static readonly Regex Strike = new Regex(@"~~(?=\S)(.+?)(?<=\S)~~", O);
        static readonly Regex Br = new Regex(@"<br\s*/?>", OI);
        static readonly Regex Html = new Regex(@"</?[a-zA-Z][\w-]*(?:\s[^<>]*)?/?>", O);
        static readonly Regex Entity = new Regex(@"&(?:#(\d+)|#x([0-9a-fA-F]+)|([a-zA-Z]+));", O);

        static readonly Regex YesMark = new Regex(@"\u2705|\u2714\uFE0F?|\u2713|\u2611\uFE0F?", O);
        static readonly Regex NoMark = new Regex(@"\u274C|\u274E|\u2716\uFE0F?|\u2717|\u2718|\uD83D\uDEAB", O);
        static readonly Regex WarnMark = new Regex(@"\u26A0\uFE0F?", O);
        static readonly Regex Stars = new Regex(@"(?:[\u2605\u2606]|\u2B50\uFE0F?){2,}", O);
        static readonly Regex StarScore = new Regex(@"(\d(?:[.,]\d)?)\s?(?:\u2605|\u2B50\uFE0F?)", O);
        static readonly Regex Shortcut = new Regex(@"\b(?:(?:Ctrl|Control|Shift|Alt|AltGr|Win|Windows|Cmd|Command|Option|Opt|Fn|Super|Meta)\s*\+\s*)+(?:F\d{1,2}\b|[A-Za-z][a-z]*\b|\d\b|[,./;'\[\]=`\\-]|\+)", O);
        static readonly Regex MacKeys = new Regex(@"[\u2318\u21E7\u2325\u2303]+(?:\s*\+\s*)?(?:F\d{1,2}\b|[A-Za-z][a-z]*\b|\d|[\u23CE\u232B\u238B\u21B5]|[,./;'\[\]=`\\-])?", O);
        static readonly Regex Emoji = new Regex(@"(?:[\uD83C-\uD83E][\uDC00-\uDFFF]|[\u2600-\u27BF\u2B00-\u2BFF\u2300-\u23FF\uFE0F\uFE0E\u200D\u20E3]|\u00A9(?=\uFE0F)|\u00AE(?=\uFE0F))+", O);
        static readonly Regex Emoticon = new Regex(@"(?<![\w/])(?:[:;][-'^]?[)(DPpOo3\]\[|\\/*]+|=[-^]?[)(DP]|<3|\^_*\^|[xX]D+|:'\()(?![\w])", O);
        static readonly Regex Arrow = new Regex(@"\s*(?:\u2192|\u27F6|\u21D2|\u2794|\u279C|\u27A1\uFE0F?|-->|->|=>)\s*", O);
        static readonly Regex BackArrow = new Regex(@"\s*(?:\u2190|<-)\s*", O);
        static readonly Regex Menu = new Regex(@"(?<=[\p{L}\d)])\s+>\s+(?=\p{Lu})", O);

        static readonly Regex Tech = new Regex(@"(?<![\w#+])(?:([CF])#|C\+\+)(?![\w#+])|\.NET\b|\b([A-Z]\w*)\.js\b", O);
        static readonly Regex Eg = new Regex(@"\be\.\s?g\.(?=[\s,:;)]|$)", OI);
        static readonly Regex Ie = new Regex(@"\bi\.\s?e\.(?=[\s,:;)]|$)", OI);
        static readonly Regex EtcEnd = new Regex(@"\betc\.(?=\s+\p{Lu}|\s*$)", O);
        static readonly Regex Etc = new Regex(@"\betc\b\.?", O);
        static readonly Regex Abbrev = new Regex(@"\bvs\.?(?=\s)|\bmax\.?\s?(?=\d)|\bmin\.\s?(?=\d)|\bw/o\b|\bw/(?=\s)|\ba\.?k\.?a\.?(?=\s)|\bapprox\b\.?|\bincl\.(?=\s)|\bN/A\b|\bNo\.\s?(?=\d)|\b(?:YoY|MoM|QoQ)\b", O);
        static readonly Regex IsoDate = new Regex(@"(?<![\w.-])(\d{4})-(\d{2})-(\d{2})(?:[T ](\d{2}):(\d{2})(?::\d{2}(?:\.\d+)?)?\s?(Z|UTC|[+-]\d{2}:?\d{2})?)?(?![\w-])", O);
        static readonly Regex MenuWords = new Regex(@"\b(?:open|go|click|select|choose|press|under|tap|pick|menu|settings|options|tools|preferences|panel)\b", OI);
        static readonly Regex DayDate = new Regex(@"(?<![\w./])(\d{1,2})([./])(\d{1,2})\2(\d{4})(?![\w/]|\.\d)", O);
        static readonly Regex AtSign = new Regex(@"(?<![^\s(])@\s?(?=\d)|(?<=\s)@(?=\s)", O);
        static readonly Regex TimesSign = new Regex(@"(?<=[\w)\]])\s+\*\s+(?=[\w(])", O);
        static readonly Regex Version = new Regex(@"(?<![\w.])(v)?(\d+)\.(\d+)\.(\d+)(?:\.(\d+))?(?![\w]|\.\d)", O);
        static readonly Regex VShort = new Regex(@"(?<![\w.-])v(\d+)(?:\.(\d+))?(?![\w]|\.\d)", O);
        static readonly Regex MoneyBefore = new Regex(@"(?<![\w.$])([\u20AC$\u00A3\u00A5])\s?(\d{1,3}(?:,\d{3})+|\d+)(\.\d+)?(?:\s?(k|K|M|B|bn|thousand|million|billion)\b)?", O);
        static readonly Regex MoneyAfter = new Regex(@"(?<![\w.,])(\d{1,3}(?:[ \u00A0,.]\d{3})+|\d+)([.,]\d{1,2})?\s?([\u20AC\u00A3$])(?!\w)", O);
        static readonly Regex MoneyCode = new Regex(@"(?<![\w.])(\d{1,3}(?:,\d{3})+|\d+)(\.\d+)?\s?(EUR|USD|GBP)\b", O);
        static readonly Regex MoneyRange = new Regex(@"\b(euros?|dollars?|pounds?|cents?|pence|yen)\s?[\u2013-]\s?(?=[\d\u20AC$\u00A3])", O);
        static readonly Regex NumRange = new Regex(@"(?<![\w.,-])(\d+(?:[.,]\d+)?)(\s?%)?(\s?)(?:\u2013|-(?!-))(\s?)(\d+(?:[.,]\d+)?)(?![\w]|[.,]\d|-\d)", O);
        static readonly Regex Days = new Regex(@"\b(?:Mon|Tue|Tues|Wed|Thu|Thur|Thurs|Fri|Sat|Sun)\b\.?(?=\s*(?:\d|,|to\b))|(?<=\bto\s)(?:Mon|Tue|Tues|Wed|Thu|Thur|Thurs|Fri|Sat|Sun)\b\.?", O);
        static readonly Regex MonthAbbr = new Regex(@"\b(?:Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sep|Sept|Oct|Nov|Dec)\b\.?(?=\s+\d)|(?<=\d\s)(?:Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sep|Sept|Oct|Nov|Dec)\b\.?", O);
        static readonly Regex WordRange = new Regex(@"(?<=\w)\u2013(?=\w)", O);
        static readonly Regex Dim = new Regex(@"(?<![\w.])(\d+(?:\.\d+)?)\s?[\u00D7x]\s?(?=\d+(?:\.\d+)?(?![A-Za-z\d]))", O);
        static readonly Regex Factor = new Regex(@"(?<![\w.])(\d+(?:\.\d+)?)\s?[x\u00D7](?=[\s,.;:!?)]|$)", O);
        static readonly Regex Percent = new Regex(@"(\d)\s?%|%", O);
        static readonly Regex Degrees = new Regex(@"(\d+(?:[.,]\d+)?)\s?(?:\u00B0\s?([CF])\b|\u2103|\u2109|\u00B0)|\u00B0\s?([CF])\b", O);
        static readonly Regex PerAfterNumber = new Regex(@"(?<=\d|\b(?:euros?|dollars?|pounds?|cents?|pence|yen|percent))\s?/\s?(1\s?M|1\s?K|M|K|k|month|mo|year|yr|day|hour|hr|h|week|wk|minute|min|second|sec|s|user|seat|person|night|GB|TB|MB|token|tokens|request|call|image|page|run|item|kg|km|mile|m)\b", O);
        static readonly Regex PerAfterWord = new Regex(@"(?<=\w)\s?/\s?(month|mo|year|yr|day|hour|hr|week|wk|user|seat|person|night|second|sec|minute)\b", O);
        static readonly Regex Unit = new Regex(@"(?<![\w.,])(\d+(?:[.,]\d+)?)(\s?)(km/h|kph|mph|m/s|km\u00B2|m\u00B2|cm\u00B2|mm\u00B2|m\u00B3|cm\u00B3|kWh|Wh|mAh|kW|MW|GHz|MHz|kHz|Hz|Gbps|Mbps|kbps|TiB|GiB|MiB|KiB|TB|GB|MB|KB|kB|km|cm|mm|nm|\u00B5m|kg|mg|g|lbs|lb|oz|ml|mL|L|ms|\u00B5s|ns|secs|sec|mins|min|hrs|hr|h|s|px|pt|mA|W|V|A|m)(?![\w\u00B2\u00B3/])", O);
        static readonly Regex Big = new Regex(@"(?<![\w.,]|\w-)(\d+(?:\.\d+)?)(k|M|B|bn)(?![\w-])", O);
        static readonly Regex UniFrac = new Regex(@"(\d)?\s?([\u00BD\u00BC\u00BE\u2153\u2154])", O);
        static readonly Regex Slash = new Regex(@"(?<![\w./])(\d+(?:\.\d+)?)/(\d+)(?![\w/]|\.\d)", O);
        static readonly Regex PerSecond = new Regex(@"(?<=\d\s?(?:[KkMGT]i?[Bb]|[kMG]bit|k?g|m?[lL]))\s?/\s?s\b", O);
        static readonly Regex About = new Regex(@"(?<![\w~])~\s?(?=\d)|\u2248", O);
        static readonly Regex Compare = new Regex(@"(?<![<>=!\w-])(<=|>=|<|>)\s?(?=[\d$\u20AC\u00A3])|!=|\u2260|\u2264|\u2265|\u00B1|\u00F7|\u221A|\u221E", O);
        static readonly Regex Sign = new Regex(@"(?<![\w.)\]%])([+\u2212]|-)(?=\d)", O);
        static readonly Regex EqualsSign = new Regex(@"(?<=\S)\s+==?\s+(?=\S)", O);
        static readonly Regex PlusSign = new Regex(@"(?<=\d)\s+\+\s+(?=\d)", O);
        static readonly Regex Super = new Regex(@"([\w)])([\u00B2\u00B3\u00B9\u2070\u2074-\u2079]+)", O);
        static readonly Regex Caret = new Regex(@"(?<=[\w)])\^(\(-?\w+\)|-?\w+)", O);
        static readonly Regex NumberSign = new Regex(@"(?<![\w&#])#(\d+)\b", O);
        static readonly Regex Amp = new Regex(@"(?<=\S)\s*&+\s*(?=\S)", O);
        static readonly Regex SlashWords = new Regex(@"(?<![\w/.])[A-Za-z]+(?:/[A-Za-z]+)+(?![\w/])", O);
        static readonly Regex Domain = new Regex(@"(?<![\w@./-])((?:[a-z0-9][a-z0-9-]*\.)+)(com|org|net|io|ai|dev|app|gg|fi|co|uk|de|eu|edu|gov|info|tv|xyz|ly|ca|nl|se|fr|jp)(?![\w-]|\.\w)", OI);
        static readonly Regex FileName;

        static readonly Regex Dash = new Regex(@"\s*[\u2014\u2015]\s*|\s+\u2013\s+|\s+-{1,2}\s+", O);
        static readonly Regex Plural = new Regex(@"(?<=\w)\((e?s)\)", O);
        static readonly Regex Paren = new Regex(@"(?<=^|\s)\(([^()\n]{1,300})\)(?=\W|$)", O);
        static readonly Regex Separator = new Regex(@"\s+[\u2022\u00B7\u2219|]\s+", O);
        static readonly Regex Leftover = new Regex(@"[*_#~^|\\{}`<>\[\]()\u2122\u00AE\u2500-\u25FF\u2022\u2023\u2043\u00B7]", O);
        static readonly Regex Space = new Regex(@"[ \t\u00A0]+", O);
        static readonly Regex SpaceBefore = new Regex(@" +([,.;:!?])", O);
        static readonly Regex Repeat = new Regex(@"([,;:])(?:\s*[,;:])+", O);
        static readonly Regex CommaEnd = new Regex(@"[,;:]\s*([.!?])", O);
        static readonly Regex EndComma = new Regex(@"([.!?])\s*[,;]+", O);
        static readonly Regex LeadPunct = new Regex(@"^[\s,;:.]+", O);
        static readonly Regex Sentence = new Regex(@"(?<=[.!?\u2026])[""'\u201D\u2019)]*\s+(?=[\p{Lu}""'\u201C(]|(?<!(?<!\p{L})\p{L}{1,3}\.\s+)\p{N})(?<!\b(?:Dr|Mrs?|Ms|St|Prof|No|Nr|vs|z\.\s?B)\.\s+)", O);
        static readonly Regex Words = new Regex(@"\p{L}+", O);

        static readonly string[] Months = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
        static readonly HashSet<string> Common = new HashSet<string>(("the a an and or but is are was were be been to of in on at for with from by as it its this that these those you your i we our my me he she they them his her not no yes can will would should could do does did have has had if then so just now also all any some more most than there here what which who how when where why up out about into over after before new one two first last only very well get got make made use used need see run file files done added fixed changed updated it's i'll i've let's don't doesn't isn't").Split(' '));
        static readonly Dictionary<string, string> ExtSay = new Dictionary<string, string> {
            { "docx", "doc x" }, { "exe", "E X E" }, { "obj", "O B J" }, { "ico", "I C O" }, { "msi", "M S I" }, { "iso", "I S O" }, { "odt", "O D T" }, { "ods", "O D S" }, { "odp", "O D P" },
            { "otf", "O T F" }, { "epub", "e pub" }, { "jpeg", "J peg" }, { "webp", "web P" }, { "webm", "web M" }, { "woff2", "woff 2" }, { "aac", "A A C" }, { "heic", "H E I C" }, { "apk", "A P K" },
            { "ipynb", "I P Y N B" }, { "csproj", "C S proj" }, { "resx", "res x" }, { "avi", "A V I" }, { "ini", "I N I" }, { "yaml", "yaml" }, { "json", "json" }, { "xaml", "xaml" }
        };
        static readonly Dictionary<string, string[]> Units = new Dictionary<string, string[]> {
            { "km/h", new[] { "kilometer per hour", "kilometers per hour" } }, { "kph", new[] { "kilometer per hour", "kilometers per hour" } }, { "mph", new[] { "mile per hour", "miles per hour" } },
            { "m/s", new[] { "meter per second", "meters per second" } }, { "km\u00B2", new[] { "square kilometer", "square kilometers" } }, { "m\u00B2", new[] { "square meter", "square meters" } },
            { "cm\u00B2", new[] { "square centimeter", "square centimeters" } }, { "mm\u00B2", new[] { "square millimeter", "square millimeters" } }, { "m\u00B3", new[] { "cubic meter", "cubic meters" } },
            { "cm\u00B3", new[] { "cubic centimeter", "cubic centimeters" } }, { "kWh", new[] { "kilowatt hour", "kilowatt hours" } }, { "Wh", new[] { "watt hour", "watt hours" } },
            { "mAh", new[] { "milliamp hour", "milliamp hours" } }, { "kW", new[] { "kilowatt", "kilowatts" } }, { "MW", new[] { "megawatt", "megawatts" } }, { "GHz", new[] { "gigahertz", "gigahertz" } },
            { "MHz", new[] { "megahertz", "megahertz" } }, { "kHz", new[] { "kilohertz", "kilohertz" } }, { "Hz", new[] { "hertz", "hertz" } }, { "Gbps", new[] { "gigabit per second", "gigabits per second" } },
            { "Mbps", new[] { "megabit per second", "megabits per second" } }, { "kbps", new[] { "kilobit per second", "kilobits per second" } }, { "TiB", new[] { "terabyte", "terabytes" } },
            { "GiB", new[] { "gigabyte", "gigabytes" } }, { "MiB", new[] { "megabyte", "megabytes" } }, { "KiB", new[] { "kilobyte", "kilobytes" } }, { "TB", new[] { "terabyte", "terabytes" } },
            { "GB", new[] { "gigabyte", "gigabytes" } }, { "MB", new[] { "megabyte", "megabytes" } }, { "KB", new[] { "kilobyte", "kilobytes" } }, { "kB", new[] { "kilobyte", "kilobytes" } },
            { "km", new[] { "kilometer", "kilometers" } }, { "cm", new[] { "centimeter", "centimeters" } }, { "mm", new[] { "millimeter", "millimeters" } }, { "nm", new[] { "nanometer", "nanometers" } },
            { "\u00B5m", new[] { "micrometer", "micrometers" } }, { "kg", new[] { "kilogram", "kilograms" } }, { "mg", new[] { "milligram", "milligrams" } }, { "g", new[] { "gram", "grams" } },
            { "lb", new[] { "pound", "pounds" } }, { "lbs", new[] { "pound", "pounds" } }, { "oz", new[] { "ounce", "ounces" } }, { "ml", new[] { "milliliter", "milliliters" } },
            { "mL", new[] { "milliliter", "milliliters" } }, { "L", new[] { "liter", "liters" } }, { "ms", new[] { "millisecond", "milliseconds" } }, { "\u00B5s", new[] { "microsecond", "microseconds" } },
            { "ns", new[] { "nanosecond", "nanoseconds" } }, { "sec", new[] { "second", "seconds" } }, { "secs", new[] { "second", "seconds" } }, { "s", new[] { "second", "seconds" } },
            { "min", new[] { "minute", "minutes" } }, { "mins", new[] { "minute", "minutes" } }, { "h", new[] { "hour", "hours" } }, { "hr", new[] { "hour", "hours" } }, { "hrs", new[] { "hour", "hours" } },
            { "px", new[] { "pixel", "pixels" } }, { "pt", new[] { "point", "points" } }, { "mA", new[] { "milliamp", "milliamps" } }, { "W", new[] { "watt", "watts" } }, { "V", new[] { "volt", "volts" } },
            { "A", new[] { "amp", "amps" } }, { "m", new[] { "meter", "meters" } }
        };

        static SpeechText()
        {
            string exts = "cs|py|js|mjs|ts|tsx|jsx|json|xml|html|htm|css|scss|md|txt|csv|tsv|xlsx|xlsm|xls|docx|doc|pptx|ppt|pdf|png|jpg|jpeg|gif|svg|webp|bmp|ico|tiff|heic|mp4|mp3|wav|m4a|aac|flac|ogg|mov|avi|mkv|webm|srt|vtt|zip|7z|rar|tar|gz|exe|dll|msi|bat|cmd|ps1|sh|ini|cfg|conf|yml|yaml|toml|env|log|sql|db|sqlite|stl|3mf|obj|step|stp|glb|gltf|fbx|blend|c|cpp|h|hpp|java|kt|go|rs|rb|php|swift|lua|r|ipynb|csproj|sln|resx|xaml|iso|apk|dmg|epub|rtf|odt|ods|odp|ttf|otf|woff2|woff|lock";
            FileName = new Regex(@"(?<![\w./\\-])([\w-]+(?:\.[\w-]+)*)\.(" + exts + @")(?![\w-]|\.\w)", OI);
        }

        sealed class Reading
        {
            public bool English, Marks;
            public string Lang = "en";
            public readonly List<string> Held = new List<string>();
            readonly StringBuilder sb = new StringBuilder();
            readonly StringBuilder para = new StringBuilder();
            readonly Dictionary<string, int> said = new Dictionary<string, int>();
            string lastText = "";
            string lastKind;
            int runStart = -1, runCount, runBase;

            public string Hold(string spoken)
            {
                Held.Add(spoken ?? "");
                return " " + (char)(0xE000 + Held.Count - 1) + " ";
            }

            public string Restore(string s)
            {
                if (Held.Count == 0) return s;
                StringBuilder r = new StringBuilder(s.Length + 32);
                foreach (char c in s)
                {
                    int k = c - 0xE000;
                    if (k >= 0 && k < Held.Count) r.Append(Held[k]); else r.Append(c);
                }
                return r.ToString();
            }

            public void Add(string text)
            {
                if (text.Length == 0) return;
                if (para.Length > 0)
                {
                    char last = para[para.Length - 1];
                    if (".!?:;,\u2026".IndexOf(last) < 0 && char.IsUpper(text[0])) Flush();
                    else para.Append(' ');
                }
                para.Append(text);
            }

            public void Flush()
            {
                string t = Tidy(para.ToString());
                para.Length = 0;
                if (t.Length == 0) return;
                t = EndSentence(t);
                sb.Append(t).Append(' ');
                lastText = t;
                lastKind = null;
            }

            public void Mention(string kind)
            {
                Flush();
                int n;
                said.TryGetValue(kind, out n);
                said[kind] = n + 1;
                if (lastKind == kind)
                {
                    if (runStart < 0) return;
                    runCount++;
                    sb.Length = runStart;
                    sb.Append(MentionText(Lang, kind, runBase > 0, runCount)).Append(' ');
                    return;
                }
                lastKind = kind;
                runCount = 1;
                runBase = n;
                runStart = -1;
                if (English && Refers(kind, LastSentence(lastText))) return;
                runStart = sb.Length;
                sb.Append(MentionText(Lang, kind, n > 0, 1)).Append(' ');
            }

            public void Formula(string tex)
            {
                string words = English ? MathSpeech.Say(tex) : null;
                if (words == null || words.Length > 140) { Mention("formula"); return; }
                Flush();
                Add(char.ToUpperInvariant(words[0]) + words.Substring(1));
                Flush();
            }

            public string Result() { Flush(); return Tidy(sb.ToString()); }
        }

        static string LastSentence(string t)
        {
            string[] s = Sentence.Split(t);
            return s.Length == 0 ? t : s[s.Length - 1];
        }

        static bool Refers(string kind, string sentence)
        {
            string words;
            switch (kind)
            {
                case "code": words = "code|snippet|script|scripts|command|commands|function|method|class|config|query"; break;
                case "output": words = "output|log|logs|result|results"; break;
                case "table": words = "table|tables"; break;
                case "chart": words = "chart|charts|graph|graphs|plot"; break;
                case "diagram": words = "diagram|diagrams|flowchart|chart"; break;
                case "picture": words = "picture|pictures|image|images|screenshot|screenshots|photo|photos|figure|preview"; break;
                default: words = "formula|formulas|equation|equations"; break;
            }
            return Regex.IsMatch(sentence, @"\b(?:" + words + @"|below|following)\b", OI);
        }

        static string MentionText(string lang, string kind, bool again, int count)
        {
            if (lang != "en")
            {
                if (again || !Phrases.Knows(lang)) return "";
                switch (kind)
                {
                    case "code": return Phrases.Get(lang, Phrases.Code);
                    case "output": return Phrases.Get(lang, Phrases.Output);
                    case "table": return Phrases.Get(lang, count > 1 ? Phrases.Tables : Phrases.Table);
                    case "picture": return Phrases.Get(lang, count > 1 ? Phrases.Pictures : Phrases.Picture);
                    case "chart": case "diagram": return Phrases.Get(lang, Phrases.Chart);
                    default: return Phrases.Get(lang, Phrases.Formula);
                }
            }
            switch (kind)
            {
                case "code": return again ? "There's more code in the chat." : "There's code in the chat.";
                case "output": return again ? "There's more output in the chat." : "The output is in the chat.";
            }
            if (count > 1) return "There are " + count + (again ? " more " : " ") + kind + "s in the chat.";
            return (again ? "There's another " : "There's a ") + kind + " in the chat.";
        }

        static string FenceKind(string lang)
        {
            switch (lang.ToLowerInvariant())
            {
                case "chart": return "chart";
                case "mermaid": case "dot": case "graphviz": case "plantuml": return "diagram";
                case "math": case "latex": case "tex": case "katex": return "formula";
                case "output": case "console": case "log": case "text": case "plaintext": return "output";
                default: return "code";
            }
        }

        static string EndSentence(string s)
        {
            s = s.TrimEnd(' ', ',', ';', ':', '-', '\u2013', '\u2014');
            if (s.Length == 0) return s;
            int i = s.Length - 1;
            while (i > 0 && "\"'\u201D\u2019)".IndexOf(s[i]) >= 0) i--;
            return ".!?\u2026".IndexOf(s[i]) >= 0 ? s : s + ".";
        }

        static string Tidy(string s)
        {
            s = Space.Replace(s, " ");
            s = SpaceBefore.Replace(s, "$1");
            s = Repeat.Replace(s, "$1");
            s = CommaEnd.Replace(s, "$1");
            s = EndComma.Replace(s, "$1");
            s = LeadPunct.Replace(s, "");
            return Space.Replace(s, " ").Trim();
        }

        static bool IsEnglish(string text)
        {
            string body = Regex.Replace(text, @"```[\s\S]*?(?:```|$)", " ");
            body = Regex.Replace(body, @"`[^`\n]*`|\bhttps?://\S+", " ");
            int n = 0, hits = 0, foreign = 0;
            foreach (Match w in Words.Matches(body))
            {
                n++;
                string x = w.Value.ToLowerInvariant();
                if (Common.Contains(x)) hits++;
                foreach (char ch in x) if (ch > 0x7F) { foreign++; break; }
            }
            if (n == 0) return true;
            if (foreign * 5 > n) return false;
            if (n < 8) return foreign == 0;
            return hits * 100 >= n * 8;
        }

        static string LastPart(string path)
        {
            string p = path.TrimEnd('\\', '/', '.', ',', ';', ':', ')');
            int i = Math.Max(p.LastIndexOf('\\'), p.LastIndexOf('/'));
            return i >= 0 && i < p.Length - 1 ? p.Substring(i + 1) : p;
        }

        static string Spell(string s)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in s)
            {
                if (b.Length > 0 && !(char.IsDigit(c) && char.IsDigit(b[b.Length - 1]))) b.Append(' ');
                b.Append(char.ToUpperInvariant(c));
            }
            return b.ToString();
        }

        static string ExtWords(string ext)
        {
            string e = ext.ToLowerInvariant();
            string v;
            if (ExtSay.TryGetValue(e, out v)) return v;
            bool vowel = false, digit = false;
            foreach (char c in e) { if ("aeiou".IndexOf(c) >= 0) vowel = true; if (char.IsDigit(c)) digit = true; }
            return !vowel || digit || e.Length == 1 ? Spell(e) : e;
        }

        static string FileWords(Match m)
        {
            string raw = NameCode.Replace(m.Groups[1].Value, "").Trim('-', '_', ' ', '.');
            if (raw.Length == 0) return "a " + ExtWords(m.Groups[2].Value) + " file";
            string name = Version.Replace(raw.Replace('_', ' ').Replace('-', ' '), VersionWords);
            return name + " dot " + ExtWords(m.Groups[2].Value);
        }

        static string FileSay(string name, bool english)
        {
            if (!english) return name;
            Match m = FileName.Match(name);
            if (m.Success && m.Index == 0 && m.Length == name.Length) return FileWords(m);
            return name.Replace('_', ' ');
        }

        static string DomainSay(string host, bool english)
        {
            if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) host = host.Substring(4);
            if (!english) return host;
            if (Regex.IsMatch(host, @"^\d+(?:\.\d+){3}$")) return host.Replace(".", " dot ");
            string[] parts = host.Split('.');
            for (int i = 0; i < parts.Length; i++)
                if (i == parts.Length - 1 && i > 0 && parts[i].Length == 2 && parts[i].ToLowerInvariant() != "co") parts[i] = Spell(parts[i]);
            return string.Join(" dot ", parts);
        }

        static string UrlSay(string url, bool english)
        {
            if (url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return FileSay(LastPart(Uri.UnescapeDataString(url)), english);
            if (url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) url = url.Substring(7);
            Match h = Host.Match(url.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "//" + url : url);
            if (!h.Success) return english ? "the link" : "";
            return DomainSay(h.Groups[1].Value, english);
        }

        static string TrailingUrl(Match m, bool english)
        {
            string u = m.Value, tail = "";
            while (u.Length > 0 && ".,;:!?)]'\"".IndexOf(u[u.Length - 1]) >= 0)
            {
                if (u[u.Length - 1] == ')' && u.IndexOf('(') >= 0 && u.Split('(').Length == u.Split(')').Length) break;
                tail = u[u.Length - 1] + tail;
                u = u.Substring(0, u.Length - 1);
            }
            return UrlSay(u, english) + tail;
        }

        static bool LooksLikePath(string p)
        {
            if (Regex.IsMatch(p, @"^[\d/]+$")) return false;
            if (p.IndexOf('\\') >= 0 || p.StartsWith("./") || p.StartsWith("../") || p.EndsWith("/")) return true;
            Match f = FileName.Match(LastPart(p));
            if (f.Success && f.Length == LastPart(p).Length) return true;
            int seps = p.Split('/').Length - 1;
            return seps >= 2 && Regex.IsMatch(p, @"[._\d]|[a-z][A-Z]");
        }

        static string KeyName(string k, bool english)
        {
            string t = k.Trim();
            switch (t.ToLowerInvariant())
            {
                case "ctrl": case "control": return "Control";
                case "cmd": case "command": case "\u2318": return "Command";
                case "opt": case "option": case "\u2325": return "Option";
                case "win": case "windows": return "Windows";
                case "shift": case "\u21E7": return "Shift";
                case "\u2303": return "Control";
                case "alt": return "Alt";
                case "esc": case "\u238B": return "Escape";
                case "del": return "Delete";
                case "\u232B": return "Backspace";
                case "\u23CE": case "\u21B5": return "Enter";
                case "pgup": return "Page Up";
                case "pgdn": return "Page Down";
                case "ins": return "Insert";
                case ",": return "comma";
                case ".": return "period";
                case "/": return "slash";
                case ";": return "semicolon";
                case "'": return "quote";
                case "[": return "left bracket";
                case "]": return "right bracket";
                case "=": return "equals";
                case "-": return "minus";
                case "+": return "plus";
                case "`": return "backtick";
                case "\\": return "backslash";
            }
            return t.Length == 1 ? t.ToUpperInvariant() : t;
        }

        static string KeysSay(string s, bool english)
        {
            List<string> keys = new List<string>();
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if ("\u2318\u21E7\u2325\u2303\u23CE\u232B\u238B\u21B5".IndexOf(c) >= 0) { keys.Add(KeyName(c.ToString(), english)); i++; continue; }
                if (c == '+' && keys.Count > 0 && i < s.Length - 1) { i++; continue; }
                if (char.IsWhiteSpace(c)) { i++; continue; }
                int j = i;
                if (char.IsLetterOrDigit(c)) while (j < s.Length && char.IsLetterOrDigit(s[j])) j++;
                else j = i + 1;
                keys.Add(KeyName(s.Substring(i, j - i), english));
                i = j;
            }
            return string.Join(" ", keys.ToArray());
        }

        static string VersionWords(Match m)
        {
            List<string> parts = new List<string>();
            for (int g = 2; g <= 5; g++) if (m.Groups[g].Success) parts.Add(m.Groups[g].Value);
            bool v = m.Groups[1].Success;
            if (!v && parts.Count == 3 && parts[2].Length == 4 && int.Parse(parts[2]) >= 1900) return m.Value;
            if (!v && parts.Count == 4)
            {
                bool ip = int.Parse(parts[0]) >= 10;
                foreach (string p in parts) if (p.Length > 3 || int.Parse(p) > 255) ip = false;
                if (ip) return string.Join(" dot ", parts.ToArray());
            }
            return (v ? "version " : "") + string.Join(" point ", parts.ToArray());
        }

        static string DayName(string d)
        {
            switch (d.TrimEnd('.').Substring(0, 3))
            {
                case "Mon": return "Monday";
                case "Tue": return "Tuesday";
                case "Wed": return "Wednesday";
                case "Thu": return "Thursday";
                case "Fri": return "Friday";
                case "Sat": return "Saturday";
                default: return "Sunday";
            }
        }

        static string MonthName(string m)
        {
            string k = m.TrimEnd('.').Substring(0, 3);
            for (int i = 0; i < Months.Length; i++) if (Months[i].StartsWith(k, StringComparison.Ordinal)) return Months[i];
            return m;
        }

        static string DateWords(Match m)
        {
            int mo = int.Parse(m.Groups[2].Value), d = int.Parse(m.Groups[3].Value);
            if (mo < 1 || mo > 12 || d < 1 || d > 31) return m.Value;
            string s = d + " " + Months[mo - 1] + " " + m.Groups[1].Value;
            if (m.Groups[4].Success) s += " at " + m.Groups[4].Value + ":" + m.Groups[5].Value;
            if (m.Groups[6].Success && (m.Groups[6].Value == "Z" || m.Groups[6].Value == "UTC")) s += " UTC";
            return s;
        }

        static string[] MoneyNames(string sym)
        {
            switch (sym)
            {
                case "\u20AC": case "EUR": return new[] { "euro", "euros", "cent", "cents" };
                case "\u00A3": case "GBP": return new[] { "pound", "pounds", "penny", "pence" };
                case "\u00A5": return new[] { "yen", "yen", null, null };
                case "USD": return new[] { "US dollar", "US dollars", "cent", "cents" };
                default: return new[] { "dollar", "dollars", "cent", "cents" };
            }
        }

        static string MoneyWords(string sym, string whole, string frac, string mult)
        {
            string[] n = MoneyNames(sym);
            string digits = Regex.Replace(whole, @"[ \u00A0,.]", "");
            decimal w;
            if (!decimal.TryParse(digits, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out w)) return null;
            frac = (frac ?? "").TrimStart('.', ',');
            string ws = w.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
            if (!string.IsNullOrEmpty(mult))
            {
                string m = mult.ToLowerInvariant();
                if (m == "k" || m == "thousand")
                {
                    decimal v = decimal.Parse(digits + (frac.Length > 0 ? "." + frac : ""), System.Globalization.CultureInfo.InvariantCulture) * 1000;
                    if (v == decimal.Truncate(v)) return v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " " + n[1];
                    return ws + (frac.Length > 0 ? "." + frac : "") + " thousand " + n[1];
                }
                return ws + (frac.Length > 0 ? "." + frac : "") + (m == "m" || m == "million" ? " million " : " billion ") + n[1];
            }
            if (frac.Length == 0) return ws + " " + (w == 1 ? n[0] : n[1]);
            if (frac.Length > 2 || n[2] == null) return ws + "." + frac + " " + n[1];
            int cents = int.Parse(frac.Length == 1 ? frac + "0" : frac);
            if (w == 0) return cents + " " + (cents == 1 ? n[2] : n[3]);
            if (cents == 0) return ws + " " + (w == 1 ? n[0] : n[1]);
            return ws + " " + (w == 1 ? n[0] : n[1]) + " " + cents;
        }

        static string FractionWords(int a, int b)
        {
            if (b == 2 && a == 1) return "a half";
            if (b == 3 && a == 1) return "a third";
            if (b == 3 && a == 2) return "two thirds";
            if (b == 4 && a == 1) return "a quarter";
            if (b == 4 && a == 3) return "three quarters";
            return null;
        }

        internal static string Fraction(string a, string b)
        {
            int x, y;
            if (int.TryParse(a, out x) && int.TryParse(b, out y)) return FractionWords(x, y);
            return null;
        }

        static string UnitWords(Match m, string text)
        {
            string num = m.Groups[1].Value, gap = m.Groups[2].Value, unit = m.Groups[3].Value;
            if (unit == "m" && gap.Length == 0) return m.Value;
            if ((unit == "A" || unit == "V" || unit == "W") && gap.Length > 0) return m.Value;
            if (unit == "s" && gap.Length == 0 && num.IndexOf('.') < 0 && num.IndexOf(',') < 0 && num.EndsWith("0"))
            {
                string before = text.Substring(0, m.Index);
                if (num.Length == 4 || Regex.IsMatch(before, @"(?:\bthe\s+|['\u2019])$", OI)) return m.Value;
            }
            string[] w;
            if (!Units.TryGetValue(unit, out w)) return m.Value;
            return num + " " + (num == "1" ? w[0] : w[1]);
        }

        static string Marks(string s, bool start, Reading r)
        {
            bool say = r.English && r.Marks;
            if (r.English && start) s = Regex.Replace(s, @"^\s*" + WarnMark, "Warning: ");
            s = WarnMark.Replace(s, " ");
            if (!say) return NoMark.Replace(YesMark.Replace(s, " "), " ");
            if (start)
            {
                s = Regex.Replace(s, @"^\s*(?:" + YesMark + ")", "Yes: ");
                s = Regex.Replace(s, @"^\s*(?:" + NoMark + ")", "No: ");
            }
            s = YesMark.Replace(s, ", yes, ");
            return NoMark.Replace(s, ", no, ");
        }

        static bool IsPicture(Match m)
        {
            if (!m.Groups[2].Success) return true;
            string u = m.Groups[2].Value;
            int q = u.IndexOfAny(new[] { '?', '#' });
            if (q > 0) u = u.Substring(0, q);
            if (Scheme.IsMatch(u) && !u.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return false;
            return PictureFile.IsMatch(u);
        }

        static string ImageLabel(Match m)
        {
            string label = m.Groups[1].Value.Trim();
            if (label.Length > 0) return label;
            string u = m.Groups[2].Value.Replace('\\', '/').TrimEnd('/');
            int q = u.IndexOfAny(new[] { '?', '#' });
            if (q > 0) u = u.Substring(0, q);
            int slash = u.LastIndexOf('/');
            return slash >= 0 ? u.Substring(slash + 1) : u;
        }

        static bool IsCode(string t)
        {
            if (Guid.IsMatch(t) && Guid.Match(t).Length == t.Length) return true;
            foreach (string part in t.Split('-', '_'))
                if (HexPart.IsMatch(part) || MixedPart.IsMatch(part)) return true;
            return false;
        }

        static string Codes(string s, bool en)
        {
            string text = s;
            MatchEvaluator say = delegate(Match m)
            {
                return CodeNamed.IsMatch(text.Substring(0, m.Index)) || !en ? " " : " a long code ";
            };
            s = Guid.Replace(s, say);
            text = s;
            return Token.Replace(s, delegate(Match m) { return IsCode(m.Value) ? say(m) : m.Value; });
        }

        static string Pause(string s, Match m)
        {
            string before = s.Substring(0, m.Index).TrimEnd();
            bool next = Regex.IsMatch(s.Substring(m.Index + m.Length), @"^\s+\p{Lu}");
            return next && before.Length > 0 && ".!?:;,".IndexOf(before[before.Length - 1]) < 0 ? ". " : " ";
        }

        static string CodeSay(string code, Reading r)
        {
            string t = code.Trim();
            bool en = r.English;
            if (t.Length == 0) return "";
            Match u = Url.Match(t);
            if (u.Success && u.Length == t.Length) return UrlSay(t, en);
            if ((WinPath.IsMatch(t) && WinPath.Match(t).Index == 0) || (RootPath.IsMatch(t) && RootPath.Match(t).Index == 0)) return FileSay(LastPart(t), en);
            if (t.IndexOf(' ') < 0 && (t.IndexOf('/') > 0 || t.IndexOf('\\') > 0) && LooksLikePath(t)) return FileSay(LastPart(t), en);
            Match k = Shortcut.Match(t);
            if (k.Success && k.Length == t.Length) return KeysSay(t, en);
            k = MacKeys.Match(t);
            if (k.Success && k.Index == 0 && k.Length == t.Length) return KeysSay(t, en);
            Match f = FileName.Match(t);
            if (f.Success && f.Length == t.Length) return FileSay(t, en);
            if (en && Regex.IsMatch(t, @"^v?\d+(?:\.\d+){2,3}$")) return Version.Replace(t, VersionWords);
            if (IsCode(t)) return en ? "a long code" : "";
            int sym = 0, letters = 0;
            foreach (char c in t)
            {
                if (char.IsLetter(c) || char.IsWhiteSpace(c)) letters++;
                else if (!char.IsDigit(c) && "._-/:',".IndexOf(c) < 0) sym++;
            }
            if (en && t.Length <= 140 && t.Split(' ').Length >= 4 && letters * 100 >= t.Length * 80 && Regex.IsMatch(t, @"^[\w\s.,:;'""()!?-]+$"))
                return Regex.Replace(t, @"\s*\(\s*", ", ").Replace(")", "");
            if (t.Length <= 32 && sym <= 2)
            {
                string w = Regex.Replace(t, @"\(\s*\)", "");
                if (en) w = FileName.Replace(w, FileWords);
                w = Regex.Replace(w, @"(?<=\w)\.(?=\w)", en ? " dot " : " ");
                w = Regex.Replace(w, @"(?<=\w)(?:::|->|_)(?=\w)", " ");
                if (en)
                {
                    w = Regex.Replace(w, @"(?<![\w-])--(?=\w)", "dash dash ");
                    w = Regex.Replace(w, @"(?<![\w-])-(?=[A-Za-z])", "dash ");
                }
                return Regex.Replace(w, @"[()\[\]{}<>`]", " ").Trim();
            }
            if (!en) return "";
            return Regex.IsMatch(t, @"^[A-Za-z][\w.-]*\s+\S") && !Regex.IsMatch(t, @"[(){};=]") ? "the command in the chat" : "the code in the chat";
        }

        static string MathInline(string tex, Reading r)
        {
            if (r.English)
            {
                string w = MathSpeech.Say(tex);
                if (w != null && w.Length <= 120) return w;
                return "the formula in the chat";
            }
            return Regex.Replace(tex, @"\\([a-zA-Z]+)", " $1 ").Replace("{", " ").Replace("}", " ");
        }

        static string Per(Match m)
        {
            string u = m.Groups[1].Value;
            return " per " + (u == "mo" ? "month" : u == "yr" ? "year" : u == "hr" ? "hour" : u == "wk" ? "week" : u == "sec" ? "second" : u);
        }

        static string EnglishWords(string s)
        {
            s = Tech.Replace(s, delegate(Match m)
            {
                if (m.Groups[1].Success) return m.Groups[1].Value + " sharp";
                if (m.Value == "C++") return "C plus plus";
                if (m.Value == ".NET") return " dot net";
                return m.Groups[2].Value + " J S";
            });
            s = Eg.Replace(s, "for example");
            s = Ie.Replace(s, "that is");
            s = EtcEnd.Replace(s, "and so on.");
            s = Etc.Replace(s, "and so on");
            s = Abbrev.Replace(s, delegate(Match m)
            {
                string v = m.Value.ToLowerInvariant().Replace(".", "").Trim();
                if (v == "vs") return "versus";
                if (v == "max") return "at most ";
                if (v == "min") return "at least ";
                if (v == "w/o") return "without";
                if (v == "w/") return "with";
                if (v == "aka") return "also known as";
                if (v == "approx") return "approximately";
                if (v == "incl") return "including";
                if (v == "n/a") return "not available";
                if (v == "yoy") return "year over year";
                if (v == "mom") return "month over month";
                if (v == "qoq") return "quarter over quarter";
                return "number ";
            });
            s = IsoDate.Replace(s, DateWords);
            s = DayDate.Replace(s, delegate(Match m)
            {
                int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[3].Value);
                bool flip = m.Groups[2].Value == "/" && a <= 12;
                if (flip && b <= 12) return m.Value;
                int day = flip ? b : a, month = flip ? a : b;
                return day < 1 || day > 31 || month < 1 || month > 12 ? m.Value : day + " " + System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month) + " " + m.Groups[4].Value;
            });
            s = FileName.Replace(s, FileWords);
            s = Version.Replace(s, VersionWords);
            s = VShort.Replace(s, delegate(Match m) { return "version " + m.Groups[1].Value + (m.Groups[2].Success ? " point " + m.Groups[2].Value : ""); });
            s = Domain.Replace(s, delegate(Match m) { return DomainSay(m.Value, true); });
            s = MoneyBefore.Replace(s, delegate(Match m) { return MoneyWords(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, m.Groups[4].Value) ?? m.Value; });
            s = MoneyAfter.Replace(s, delegate(Match m) { return MoneyWords(m.Groups[3].Value, m.Groups[1].Value, m.Groups[2].Value, null) ?? m.Value; });
            s = MoneyCode.Replace(s, delegate(Match m) { return MoneyWords(m.Groups[3].Value, m.Groups[1].Value, m.Groups[2].Value, null) ?? m.Value; });
            s = MoneyRange.Replace(s, "$1 to ");
            string sum = s;
            s = Dim.Replace(s, delegate(Match m) { return m.Groups[1].Value == "0" && m.Value.IndexOf(' ') < 0 ? m.Value : m.Groups[1].Value + (Regex.IsMatch(sum.Substring(m.Index + m.Length), @"^[\d.,\s\u00D7x]+=") ? " times " : " by "); });
            s = Factor.Replace(s, "$1 times");
            string text = s;
            s = NumRange.Replace(s, delegate(Match m)
            {
                bool math = m.Groups[3].Value.Length > 0 && Regex.IsMatch(text.Substring(m.Index + m.Length), @"^\s*=");
                return m.Groups[1].Value + m.Groups[2].Value + (math ? " minus " : " to ") + m.Groups[5].Value;
            });
            s = WordRange.Replace(s, " to ");
            s = Days.Replace(s, delegate(Match m) { return DayName(m.Value); });
            s = MonthAbbr.Replace(s, delegate(Match m) { return MonthName(m.Value); });
            s = Percent.Replace(s, delegate(Match m) { return m.Groups[1].Success ? m.Groups[1].Value + " percent" : " percent"; });
            s = Degrees.Replace(s, delegate(Match m)
            {
                string num = m.Groups[1].Value;
                string scale = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Value.IndexOf('\u2103') >= 0 ? "C" : m.Value.IndexOf('\u2109') >= 0 ? "F" : "";
                string deg = num == "1" ? " degree" : " degrees";
                return num + deg + (scale == "C" ? " Celsius" : scale == "F" ? " Fahrenheit" : "");
            });
            s = PerAfterNumber.Replace(s, delegate(Match m)
            {
                string u = m.Groups[1].Value.Replace(" ", "");
                switch (u)
                {
                    case "1M": case "M": return " per million";
                    case "1K": case "K": case "k": return " per thousand";
                    case "mo": return " per month";
                    case "yr": return " per year";
                    case "hr": case "h": return " per hour";
                    case "wk": return " per week";
                    case "min": return " per minute";
                    case "sec": case "s": return " per second";
                    case "m": return " per meter";
                }
                return " per " + u;
            });
            s = PerSecond.Replace(s, " per second");
            s = PerAfterWord.Replace(s, Per);
            string before = s;
            s = Unit.Replace(s, delegate(Match m) { return UnitWords(m, before); });
            s = PerAfterWord.Replace(s, Per);
            s = Regex.Replace(s, @"(?<=\bhours?\s)(\d+)m\b|\b(\d+)m(?=\s?\d+\s?seconds?\b)", delegate(Match m)
            {
                string n = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                return n + (n == "1" ? " minute" : " minutes");
            });
            s = Big.Replace(s, delegate(Match m)
            {
                string num = m.Groups[1].Value, k = m.Groups[2].Value;
                double v = double.Parse(num, System.Globalization.CultureInfo.InvariantCulture);
                if (k == "k") return v >= 10 || num.IndexOf('.') >= 0 ? num + " thousand" : m.Value;
                if (k == "M") return num + " million";
                return v < 1000 ? num + " billion" : m.Value;
            });
            s = UniFrac.Replace(s, delegate(Match m)
            {
                string f;
                switch (m.Groups[2].Value[0])
                {
                    case '\u00BD': f = "a half"; break;
                    case '\u00BC': f = "a quarter"; break;
                    case '\u00BE': f = "three quarters"; break;
                    case '\u2153': f = "a third"; break;
                    default: f = "two thirds"; break;
                }
                return m.Groups[1].Success ? m.Groups[1].Value + " and " + f : " " + f;
            });
            s = Regex.Replace(s, @"\b(Windows|Android|iOS|macOS|Python|Java) (\d+(?:\.\d+)?)/(\d+(?:\.\d+)?)\b", "$1 $2 and $3", O);
            s = Slash.Replace(s, delegate(Match m)
            {
                string a = m.Groups[1].Value, b = m.Groups[2].Value;
                if (a == "24" && b == "7") return "24 7";
                return Fraction(a, b) ?? a + " out of " + b;
            });
            s = About.Replace(s, delegate(Match m) { return m.Value == "\u2248" ? " about " : "about "; });
            s = Regex.Replace(s, @"\s*(?<![<>=!-])([<>])=\s*(?=[\w$\u20AC\u00A3(-])", delegate(Match m) { return m.Groups[1].Value == ">" ? " at least " : " at most "; }, O);
            string all = s;
            s = Compare.Replace(s, delegate(Match m)
            {
                string v = m.Groups[1].Success ? m.Groups[1].Value : m.Value;
                if (m.Groups[1].Success && v.Length == 1 && Regex.IsMatch(all.Substring(0, m.Index), @"[\w)\]] $")) return v == "<" ? "is under " : "is over ";
                switch (v)
                {
                    case "<=": case "\u2264": return " at most ";
                    case ">=": case "\u2265": return " at least ";
                    case "<": return "under ";
                    case ">": return "over ";
                    case "!=": case "\u2260": return " is not ";
                    case "\u00B1": return " plus or minus ";
                    case "\u00F7": return " divided by ";
                    case "\u221A": return " the square root of ";
                    default: return " infinity ";
                }
            });
            s = Sign.Replace(s, delegate(Match m) { return m.Value == "+" ? "plus " : "minus "; });
            s = EqualsSign.Replace(s, " equals ");
            s = PlusSign.Replace(s, " plus ");
            s = Super.Replace(s, delegate(Match m)
            {
                string d = "";
                foreach (char c in m.Groups[2].Value)
                {
                    switch (c)
                    {
                        case '\u00B2': d += "2"; break;
                        case '\u00B3': d += "3"; break;
                        case '\u00B9': d += "1"; break;
                        case '\u2070': d += "0"; break;
                        default: d += (char)('4' + (c - '\u2074')); break;
                    }
                }
                return m.Groups[1].Value + (d == "2" ? " squared" : d == "3" ? " cubed" : " to the power of " + d);
            });
            s = Caret.Replace(s, delegate(Match m)
            {
                string e = m.Groups[1].Value.Trim('(', ')');
                return e == "2" ? " squared" : e == "3" ? " cubed" : " to the power of " + (e.StartsWith("-") ? "minus " + e.Substring(1) : e);
            });
            s = NumberSign.Replace(s, "number $1");
            s = Amp.Replace(s, " and ");
            s = AtSign.Replace(s, "at ");
            s = TimesSign.Replace(s, " times ");
            s = s.Replace(" || ", " or ");
            s = SlashWords.Replace(s, delegate(Match m)
            {
                string[] p = m.Value.Split('/');
                if (p.Length == 2 && p[0].ToLowerInvariant() == "and" && p[1].ToLowerInvariant() == "or") return "and or";
                bool caps = true;
                foreach (string x in p) if (x.Length > 5 || x.ToUpperInvariant() != x) caps = false;
                return string.Join(caps ? " " : " or ", p);
            });
            return s;
        }

        static string Inline(string s, bool start, Reading r)
        {
            bool en = r.English;
            s = Code.Replace(s, delegate(Match m) { return r.Hold(CodeSay(m.Groups[2].Value, r)); });
            s = InlineMath.Replace(s, delegate(Match m)
            {
                for (int g = 1; g <= 4; g++) if (m.Groups[g].Success) return r.Hold(MathInline(m.Groups[g].Value, r));
                return m.Value;
            });
            s = AutoLink.Replace(s, "$1");
            s = Image.Replace(s, delegate(Match m) { return IsPicture(m) ? " " : " " + ImageLabel(m) + " "; });
            s = Link.Replace(s, delegate(Match m)
            {
                string t = m.Groups[1].Value.Trim();
                Match u = Url.Match(t);
                if (u.Success && u.Length == t.Length) return r.Hold(UrlSay(t, en));
                if (Www.IsMatch(t) && Www.Match(t).Length == t.Length) return r.Hold(UrlSay(t, en));
                return t;
            });
            s = RefLink.Replace(s, "$1");
            s = Url.Replace(s, delegate(Match m) { return r.Hold(TrailingUrl(m, en)); });
            s = Www.Replace(s, delegate(Match m) { return r.Hold(TrailingUrl(m, en)); });
            if (en) s = Email.Replace(s, delegate(Match m) { return r.Hold(m.Groups[1].Value + " at " + DomainSay(m.Groups[2].Value, true)); });
            s = WinPath.Replace(s, delegate(Match m) { return r.Hold(FileSay(LastPart(m.Value), en)); });
            s = RootPath.Replace(s, delegate(Match m) { return r.Hold(FileSay(LastPart(m.Value), en)); });
            s = RelPath.Replace(s, delegate(Match m) { return LooksLikePath(m.Value) ? r.Hold(FileSay(LastPart(m.Value), en)) : m.Value; });
            s = Cite.Replace(s, "");
            s = Codes(s, en);
            s = Strike.Replace(s, " ");
            s = Strong.Replace(s, "$2");
            s = Em.Replace(s, delegate(Match m) { return m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value; });
            s = Br.Replace(s, ", ");
            s = Html.Replace(s, " ");
            s = Entity.Replace(s, delegate(Match m)
            {
                try
                {
                    if (m.Groups[1].Success) return char.ConvertFromUtf32(int.Parse(m.Groups[1].Value));
                    if (m.Groups[2].Success) return char.ConvertFromUtf32(Convert.ToInt32(m.Groups[2].Value, 16));
                }
                catch (ArgumentException) { return " "; }
                catch (FormatException) { return " "; }
                catch (OverflowException) { return " "; }
                switch (m.Groups[3].Value.ToLowerInvariant())
                {
                    case "nbsp": return " ";
                    case "amp": return "&";
                    case "lt": return "<";
                    case "gt": return ">";
                    case "quot": return "\"";
                    case "apos": return "'";
                    case "mdash": return "\u2014";
                    case "ndash": return "\u2013";
                    case "hellip": return "\u2026";
                    case "rarr": return "\u2192";
                    case "larr": return "\u2190";
                    case "times": return "\u00D7";
                    case "deg": return "\u00B0";
                    case "euro": return "\u20AC";
                    case "pound": return "\u00A3";
                }
                return " ";
            });
            s = Marks(s, start, r);
            s = Stars.Replace(s, delegate(Match m)
            {
                int full = 0, all = 0;
                foreach (char c in m.Value) { if (c == '\u2605' || c == '\u2B50') { full++; all++; } else if (c == '\u2606') all++; }
                if (!en) return " ";
                return full == all ? full + " stars" : full + " out of " + all + " stars";
            });
            if (en) s = StarScore.Replace(s, "$1 stars");
            s = Shortcut.Replace(s, delegate(Match m) { return KeysSay(m.Value, en); });
            s = MacKeys.Replace(s, delegate(Match m) { return KeysSay(m.Value, en); });
            string e = s;
            s = Emoji.Replace(s, delegate(Match m) { return Pause(e, m); });
            e = s;
            s = Emoticon.Replace(s, delegate(Match m) { return Pause(e, m); });
            int arrows = Arrow.Matches(s).Count + Menu.Matches(s).Count;
            s = Regex.Replace(s, @"^\s*(?:" + Arrow + ")", "");
            string line = s;
            s = Arrow.Replace(s, delegate(Match m)
            {
                if (!en) return ", ";
                int next = m.Index + m.Length;
                if (next < line.Length && char.IsDigit(line[next])) return " to ";
                int from = Math.Max(line.LastIndexOf(". ", m.Index, StringComparison.Ordinal), 0), end = line.IndexOf(". ", next, StringComparison.Ordinal);
                string part = line.Substring(from, m.Index - from);
                return arrows >= 2 && Arrow.Matches(line.Substring(from, (end < 0 ? line.Length : end) - from)).Count >= 2 || MenuWords.IsMatch(part) ? ", then " : " to ";
            });
            s = Menu.Replace(s, en ? ", then " : ", ");
            s = BackArrow.Replace(s, ", ");
            s = Regex.Replace(s, @"(?<=\S)\s+/\s+(?=\S)", en ? " or " : ", ");
            if (en) s = EnglishWords(s);
            s = Dash.Replace(s, ", ");
            s = Plural.Replace(s, "$1");
            s = Paren.Replace(s, ", $1, ");
            s = Separator.Replace(s, ", ");
            s = Leftover.Replace(s, " ");
            s = r.Restore(s);
            return Tidy(s);
        }

        public static string Tongue(string text, string before)
        {
            string found = Phrases.Of(text);
            if (found.Length > 0) return found;
            int words = 0, known = 0;
            foreach (Match w in Words.Matches(text)) if (w.Length > 2) { words++; if (Common.Contains(w.Value.ToLowerInvariant())) known++; }
            if (before != "en" && known > 0 && known * 2 >= words && Phrases.Suits(text, "en")) return "en";
            if (before.Length > 0 && Phrases.Suits(text, before)) return before;
            bool own = Regex.IsMatch(text, @"[^\x00-\x7F\W\d_]");
            if (own) foreach (string home in SpeechModels.Homes) if (home != before && home != "en" && Phrases.Suits(text, home)) return home;
            if (before.Length > 0) return before;
            foreach (char c in text) if (c > 0x7F && char.IsLetter(c)) return IsEnglish(text) ? "en" : "";
            return "en";
        }

        public static string Plain(string markdown) { return Plain(markdown, ""); }

        public static string Plain(string markdown, string lang)
        {
            string all = (markdown ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = all.Split('\n');
            Reading r = new Reading();
            string found = lang.Length > 0 ? lang : Tongue(all, "");
            r.English = found.Length > 0 ? found == "en" : IsEnglish(all);
            r.Lang = r.English ? "en" : found;
            r.Marks = YesMark.IsMatch(all) && NoMark.IsMatch(all);
            bool inFence = false, inMath = false;
            string fence = null, mathEnd = null;
            StringBuilder math = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string tt = line.Trim();
                if (inFence)
                {
                    if (tt.Length >= fence.Length && tt.TrimEnd(fence[0]).Length == 0) inFence = false;
                    continue;
                }
                if (inMath)
                {
                    if (tt.EndsWith(mathEnd, StringComparison.Ordinal))
                    {
                        math.Append(' ').Append(tt.Substring(0, tt.Length - mathEnd.Length));
                        inMath = false;
                        r.Formula(math.ToString());
                    }
                    else math.Append(' ').Append(tt);
                    continue;
                }
                Match f = Fence.Match(line);
                if (f.Success)
                {
                    r.Mention(FenceKind(f.Groups[2].Value));
                    fence = f.Groups[1].Value;
                    inFence = true;
                    continue;
                }
                if (tt.StartsWith("$$", StringComparison.Ordinal) || tt.StartsWith("\\[", StringComparison.Ordinal))
                {
                    string end = tt.StartsWith("$$", StringComparison.Ordinal) ? "$$" : "\\]";
                    string rest = tt.Substring(2);
                    if (rest.EndsWith(end, StringComparison.Ordinal) && rest.Length >= 2) { r.Formula(rest.Substring(0, rest.Length - 2)); continue; }
                    if (rest.IndexOf(end, StringComparison.Ordinal) < 0)
                    {
                        r.Flush();
                        inMath = true;
                        mathEnd = end;
                        math.Length = 0;
                        math.Append(rest);
                        continue;
                    }
                }
                if (Sources.IsMatch(line)) break;
                if (tt.Length == 0 || Rule.IsMatch(tt)) { r.Flush(); continue; }
                if (Definition.IsMatch(line)) continue;
                if (ImageLine.IsMatch(line))
                {
                    foreach (Match m in Image.Matches(line))
                    {
                        if (IsPicture(m)) { r.Mention("picture"); continue; }
                        r.Flush();
                        r.Add(Inline(ImageLabel(m), true, r));
                        r.Flush();
                    }
                    continue;
                }
                if (tt.IndexOf('|') >= 0 && (tt.StartsWith("|") || (i + 1 < lines.Length && lines[i + 1].IndexOf('|') >= 0 && TableSep.IsMatch(lines[i + 1]))))
                {
                    r.Mention("table");
                    while (i + 1 < lines.Length && lines[i + 1].Trim().Length > 0 && lines[i + 1].IndexOf('|') >= 0) i++;
                    continue;
                }
                string q = Quote.Replace(line, "");
                if (Heading.IsMatch(q) || BoldLine.IsMatch(q))
                {
                    r.Flush();
                    string h = HeadNumber.Replace(Heading.Replace(q, "").Trim(), "$1, ");
                    r.Add(Inline(h, true, r));
                    r.Flush();
                    continue;
                }
                Match b = Bullet.Match(q);
                if (b.Success)
                {
                    r.Flush();
                    string prefix = "";
                    if (b.Groups[1].Success) prefix = b.Groups[1].Value + ", ";
                    if (b.Groups[2].Success && Phrases.Knows(r.Lang)) prefix += Phrases.Get(r.Lang, b.Groups[2].Value == " " ? Phrases.ToDo : Phrases.Done);
                    string body = Inline(q.Substring(b.Length), true, r);
                    if (body.Length > 0) r.Add(prefix + body);
                    r.Flush();
                    continue;
                }
                r.Add(Inline(q, true, r));
            }
            return r.Result();
        }

        static bool Paired(string t)
        {
            int stars = 0, ticks = 0, round = 0, square = 0;
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (c == '`') ticks++;
                else if (c == '*' && i + 1 < t.Length && t[i + 1] == '*') { stars++; i++; }
                else if (c == '(') round++;
                else if (c == ')') round--;
                else if (c == '[') square++;
                else if (c == ']') square--;
            }
            return stars % 2 == 0 && ticks % 2 == 0 && square == 0 && round <= 0;
        }

        public static int Ready(string t, int from, out bool over)
        {
            int best = from, pos = from;
            string fence = null, math = null;
            bool held = false, inside = false;
            over = false;
            while (pos < t.Length)
            {
                int nl = t.IndexOf('\n', pos), next = nl < 0 ? t.Length : nl + 1;
                string line = t.Substring(pos, (nl < 0 ? t.Length : nl) - pos), tt = line.Trim();
                if (fence != null)
                {
                    if (nl >= 0 && tt.Length >= fence.Length && tt.TrimEnd(fence[0]).Length == 0) fence = null;
                    pos = next;
                    continue;
                }
                if (math != null)
                {
                    if (nl >= 0 && tt.EndsWith(math, StringComparison.Ordinal)) math = null;
                    pos = next;
                    continue;
                }
                if (tt.Length == 0) { inside = false; pos = next; continue; }
                if (nl < 0 && (tt.Length < 12 && !inside || "!<`~|$\\[>".IndexOf(tt[0]) >= 0)) break;
                Match f = Fence.Match(line);
                if (f.Success) { fence = f.Groups[1].Value; held = true; inside = false; pos = next; continue; }
                if (tt.StartsWith("$$", StringComparison.Ordinal) || tt.StartsWith("\\[", StringComparison.Ordinal))
                {
                    string end = tt[0] == '$' ? "$$" : "\\]";
                    if (tt.IndexOf(end, 2, StringComparison.Ordinal) < 0) math = end;
                    held = true;
                    inside = false;
                    pos = next;
                    continue;
                }
                if (tt.IndexOf('|') >= 0 || ImageLine.IsMatch(line)) { held = true; inside = false; pos = next; continue; }
                if (nl >= 0 && !inside && Sources.IsMatch(line)) { over = true; return pos; }
                string q = Quote.Replace(line, "");
                bool alone = Heading.IsMatch(q) || BoldLine.IsMatch(q) || Bullet.IsMatch(q);
                if (alone || !inside)
                {
                    if (!held && Paired(t.Substring(best, pos - best))) best = pos;
                    held = false;
                }
                if (!alone)
                    foreach (Match m in Sentence.Matches(line))
                    {
                        int at = pos + m.Index + m.Length;
                        if (Paired(t.Substring(best, at - best))) best = at;
                    }
                inside = !alone;
                pos = next;
            }
            return best;
        }

        public static List<string> Chunks(string markdown) { return Chunks(markdown, false); }

        public static List<string> Chunks(string markdown, bool small) { return Chunks(markdown, small, ""); }

        static int Break(string s, int from, int to)
        {
            for (int i = Math.Min(to, s.Length - 2); i >= from; i--)
                if (s[i + 1] == ' ' && ".!?".IndexOf(s[i]) >= 0 && i > 2 && s[i - 2] != ' ') return i;
            for (int i = Math.Min(to, s.Length - 2); i >= from; i--)
                if (s[i + 1] == ' ' && ",;:\u2013\u2014\u3001\uFF0C".IndexOf(s[i]) >= 0) return i;
            for (int turn = 0; turn < 2; turn++)
                for (int i = Math.Min(to, s.Length - 2); i > from; i--)
                    if (s[i] == ' ' && char.IsLetter(s[i + 1]) && !char.IsDigit(s[i - 1]) && string.CompareOrdinal(s, i + 1, "point ", 0, 6) != 0 && string.CompareOrdinal(s, i + 1, "dot ", 0, 4) != 0 && (turn > 0 || s.LastIndexOf(' ', i - 1) < i - 4)) return i;
            int sp = s.LastIndexOf(' ', Math.Min(to, s.Length - 1));
            return sp >= from ? sp : Math.Min(to, s.Length - 1);
        }

        public static List<string> Chunks(string markdown, bool small, string lang)
        {
            string plain = Plain(markdown, lang);
            List<string> parts = new List<string>();
            if (plain.Length == 0) return parts;
            string[] sentences = Sentence.Split(plain);
            StringBuilder cur = new StringBuilder();
            foreach (string s0 in sentences)
            {
                string s = s0.Trim();
                if (s.Length == 0) continue;
                int limit = small ? (parts.Count == 0 ? 60 : parts.Count == 1 ? 85 : 120) : parts.Count == 0 ? 160 : parts.Count == 1 ? 240 : 420, least = small ? 25 : parts.Count == 0 ? 60 : 90;
                if (cur.Length >= least && cur.Length + s.Length + 1 > limit)
                {
                    parts.Add(cur.ToString());
                    cur.Length = 0;
                }
                while (small && cur.Length + s.Length > limit + 35)
                {
                    if (cur.Length >= least) { parts.Add(cur.ToString()); cur.Length = 0; limit = parts.Count == 1 ? 85 : 120; continue; }
                    if (cur.Length > 0) { s = cur + " " + s; cur.Length = 0; }
                    int at = Break(s, 25, limit + 5);
                    parts.Add(s.Substring(0, at + 1).Trim());
                    s = s.Substring(at + 1).Trim();
                    limit = parts.Count == 1 ? 85 : 120;
                }
                while (s.Length > 600)
                {
                    int cut = s.LastIndexOf(", ", 500, StringComparison.Ordinal);
                    if (cut < 100) cut = s.LastIndexOf(' ', 500);
                    if (cut < 100) cut = 500;
                    if (cur.Length > 0) { parts.Add(cur.ToString()); cur.Length = 0; }
                    parts.Add(s.Substring(0, cut + 1).Trim());
                    s = s.Substring(cut + 1).Trim();
                }
                if (cur.Length > 0) cur.Append(' ');
                cur.Append(s);
            }
            if (cur.Length > 0) parts.Add(cur.ToString());
            return parts;
        }
    }

    static class MathSpeech
    {
        static readonly Dictionary<string, string> Named = new Dictionary<string, string> {
            { "times", " times " }, { "cdot", " times " }, { "ast", " times " }, { "div", " divided by " }, { "pm", " plus or minus " }, { "mp", " minus or plus " },
            { "le", " is less than or equal to " }, { "leq", " is less than or equal to " }, { "leqslant", " is less than or equal to " },
            { "ge", " is greater than or equal to " }, { "geq", " is greater than or equal to " }, { "geqslant", " is greater than or equal to " },
            { "lt", " is less than " }, { "gt", " is greater than " }, { "ll", " is much less than " }, { "gg", " is much greater than " },
            { "ne", " is not equal to " }, { "neq", " is not equal to " }, { "approx", " is about " }, { "simeq", " is about " }, { "sim", " is about " }, { "cong", " is congruent to " },
            { "equiv", " is equivalent to " }, { "propto", " is proportional to " }, { "infty", " infinity " }, { "partial", " partial " }, { "nabla", " del " },
            { "to", " to " }, { "rightarrow", " to " }, { "longrightarrow", " to " }, { "mapsto", " maps to " }, { "Rightarrow", " implies " }, { "implies", " implies " },
            { "iff", " if and only if " }, { "Leftrightarrow", " if and only if " }, { "in", " in " }, { "notin", " not in " }, { "subset", " is a subset of " }, { "subseteq", " is a subset of " },
            { "cup", " union " }, { "cap", " intersect " }, { "forall", " for all " }, { "exists", " there exists " }, { "neg", " not " }, { "lnot", " not " }, { "land", " and " },
            { "wedge", " and " }, { "lor", " or " }, { "vee", " or " }, { "cdots", " and so on " }, { "ldots", " and so on " }, { "dots", " and so on " }, { "degree", " degrees " },
            { "circ", " composed with " }, { "prime", " prime " }, { "emptyset", " the empty set " }, { "angle", " angle " }, { "perp", " is perpendicular to " }, { "parallel", " is parallel to " },
            { "sin", " sine " }, { "cos", " cosine " }, { "tan", " tangent " }, { "sec", " secant " }, { "csc", " cosecant " }, { "cot", " cotangent " }, { "arcsin", " arc sine " },
            { "arccos", " arc cosine " }, { "arctan", " arc tangent " }, { "sinh", " hyperbolic sine " }, { "cosh", " hyperbolic cosine " }, { "tanh", " hyperbolic tangent " },
            { "log", " log " }, { "ln", " natural log " }, { "exp", " exp " }, { "det", " determinant " }, { "gcd", " gcd " }, { "lcm", " lcm " }, { "arg", " arg " }, { "dim", " dim " },
            { "mod", " mod " }, { "bmod", " mod " }, { "deg", " degree " }
        };
        static readonly string[] Greek = { "alpha", "beta", "gamma", "delta", "epsilon", "zeta", "eta", "theta", "iota", "kappa", "lambda", "mu", "nu", "xi", "omicron", "pi", "rho", "sigma", "tau", "upsilon", "phi", "chi", "psi", "omega" };
        static readonly string[] Quiet = { "left", "right", "big", "Big", "bigg", "Bigg", "bigl", "bigr", "Bigl", "Bigr", "displaystyle", "textstyle", "limits", "nolimits", "quad", "qquad", "middle" };

        public static string Say(string tex)
        {
            if (tex == null) return null;
            tex = tex.Trim();
            if (tex.Length == 0 || tex.Length > 200) return null;
            if (tex.IndexOf("\\begin", StringComparison.Ordinal) >= 0 || tex.IndexOf('&') >= 0 || tex.IndexOf("\\\\", StringComparison.Ordinal) >= 0) return null;
            int i = 0;
            bool ok = true;
            string s = Seq(tex, ref i, '\0', ref ok);
            if (!ok) return null;
            s = Regex.Replace(s, @"\s+", " ");
            s = Regex.Replace(s, @" ([,])", "$1");
            s = s.Trim(' ', ',');
            return s.Length == 0 ? null : s;
        }

        static void Skip(string t, ref int i) { while (i < t.Length && char.IsWhiteSpace(t[i])) i++; }

        static string Seq(string t, ref int i, char end, ref bool ok)
        {
            StringBuilder sb = new StringBuilder();
            while (i < t.Length && ok)
            {
                char c = t[i];
                if (end != '\0' && c == end) { i++; return sb.ToString(); }
                if (c == '}') { ok = false; break; }
                string a = Atom(t, ref i, ref ok);
                while (ok && i < t.Length)
                {
                    int j = i;
                    Skip(t, ref j);
                    if (j >= t.Length || (t[j] != '^' && t[j] != '_')) break;
                    char op = t[j];
                    i = j + 1;
                    string raw = Raw(t, ref i, ref ok);
                    a += op == '^' ? Power(raw, ref ok) : " " + Inner(raw, ref ok);
                }
                sb.Append(' ').Append(a).Append(' ');
            }
            if (end != '\0') ok = false;
            return sb.ToString();
        }

        static string Inner(string raw, ref bool ok)
        {
            int k = 0;
            return Seq(raw, ref k, '\0', ref ok);
        }

        static string Raw(string t, ref int i, ref bool ok)
        {
            Skip(t, ref i);
            if (i >= t.Length) { ok = false; return ""; }
            if (t[i] == '{')
            {
                int depth = 0, s = i;
                for (; i < t.Length; i++)
                {
                    if (t[i] == '{') depth++;
                    else if (t[i] == '}' && --depth == 0) { i++; return t.Substring(s + 1, i - s - 2); }
                }
                ok = false;
                return "";
            }
            if (t[i] == '\\')
            {
                int s = i++;
                while (i < t.Length && char.IsLetter(t[i])) i++;
                if (i == s + 1 && i < t.Length) i++;
                return t.Substring(s, i - s);
            }
            return t[i++].ToString();
        }

        static string Power(string raw, ref bool ok)
        {
            string r = raw.Trim();
            if (r == "2") return " squared";
            if (r == "3") return " cubed";
            if (r == "\\circ") return " degrees";
            if (r == "'" || r == "\\prime") return " prime";
            return " to the power of " + Inner(r, ref ok);
        }

        static string Arg(string t, ref int i, ref bool ok)
        {
            Skip(t, ref i);
            if (i >= t.Length) { ok = false; return ""; }
            if (t[i] == '{') { i++; return Seq(t, ref i, '}', ref ok).Trim(); }
            return Atom(t, ref i, ref ok).Trim();
        }

        static string Atom(string t, ref int i, ref bool ok)
        {
            char c = t[i];
            if (char.IsWhiteSpace(c)) { i++; return ""; }
            if (c == '{') { i++; return Seq(t, ref i, '}', ref ok); }
            if (c == '\\') return Command(t, ref i, ref ok);
            if (char.IsDigit(c) || (c == '.' && i + 1 < t.Length && char.IsDigit(t[i + 1])))
            {
                int s = i;
                while (i < t.Length && (char.IsDigit(t[i]) || (t[i] == '.' && i + 1 < t.Length && char.IsDigit(t[i + 1])))) i++;
                return t.Substring(s, i - s);
            }
            if (char.IsLetter(c))
            {
                int s = i;
                while (i < t.Length && char.IsLetter(t[i])) i++;
                string w = t.Substring(s, i - s);
                return w.Length <= 3 ? string.Join(" ", Array.ConvertAll(w.ToCharArray(), ch => ch.ToString())) : w;
            }
            string two = i + 1 < t.Length ? t.Substring(i, 2) : "";
            if (two == "<=") { i += 2; return " is less than or equal to "; }
            if (two == ">=") { i += 2; return " is greater than or equal to "; }
            if (two == "!=") { i += 2; return " is not equal to "; }
            i++;
            switch (c)
            {
                case '+': return " plus ";
                case '-': case '\u2212': return " minus ";
                case '=': return " equals ";
                case '<': return " is less than ";
                case '>': return " is greater than ";
                case '*': case '\u00D7': case '\u22C5': return " times ";
                case '/': return " over ";
                case ',': case ';': return ", ";
                case '!': return " factorial ";
                case '\'': return " prime ";
                case '(': case ')': case '[': case ']': case '.': case '~': return " ";
                case '\u2264': return " is less than or equal to ";
                case '\u2265': return " is greater than or equal to ";
                case '\u2260': return " is not equal to ";
                case '\u2248': return " is about ";
                case '\u00B1': return " plus or minus ";
                case '\u221E': return " infinity ";
                case '\u03C0': return " pi ";
            }
            ok = false;
            return "";
        }

        static string Command(string t, ref int i, ref bool ok)
        {
            i++;
            if (i >= t.Length) { ok = false; return ""; }
            char c = t[i];
            if (!char.IsLetter(c))
            {
                i++;
                switch (c)
                {
                    case ',': case ';': case ':': case '!': case ' ': case '{': case '}': case '_': return " ";
                    case '%': return " percent ";
                    case '#': return " number ";
                    case '$': return " dollars ";
                }
                ok = false;
                return "";
            }
            int s = i;
            while (i < t.Length && char.IsLetter(t[i])) i++;
            string name = t.Substring(s, i - s);
            string lower = name.ToLowerInvariant();
            string g = lower.StartsWith("var") ? lower.Substring(3) : lower;
            if (Array.IndexOf(Greek, g) >= 0) return " " + g + " ";
            if (Array.IndexOf(Quiet, name) >= 0)
            {
                if (name == "left" || name == "right" || name == "middle" || name.StartsWith("big") || name.StartsWith("Big"))
                {
                    Skip(t, ref i);
                    if (i < t.Length && t[i] == '\\') { i++; if (i < t.Length && char.IsLetter(t[i])) while (i < t.Length && char.IsLetter(t[i])) i++; else i++; }
                    else if (i < t.Length && "()[]|./<>".IndexOf(t[i]) >= 0) i++;
                }
                return " ";
            }
            string v;
            if (Named.TryGetValue(name, out v)) return v;
            switch (name)
            {
                case "frac": case "dfrac": case "tfrac":
                    {
                        string a = Arg(t, ref i, ref ok), b = Arg(t, ref i, ref ok);
                        string w = SpeechText.Fraction(a, b);
                        if (w != null) return " " + w + " ";
                        if (a.IndexOf(' ') < 0 && b.IndexOf(' ') < 0) return " " + a + " over " + b + " ";
                        return " the fraction " + a + ", over " + b + ", ";
                    }
                case "sqrt":
                    {
                        Skip(t, ref i);
                        string n = null;
                        if (i < t.Length && t[i] == '[')
                        {
                            int e = t.IndexOf(']', i);
                            if (e < 0) { ok = false; return ""; }
                            n = t.Substring(i + 1, e - i - 1).Trim();
                            i = e + 1;
                        }
                        string x = Arg(t, ref i, ref ok);
                        if (n == null || n == "2") return " the square root of " + x + " ";
                        if (n == "3") return " the cube root of " + x + " ";
                        return " the " + n + "th root of " + x + " ";
                    }
                case "binom":
                    {
                        string a = Arg(t, ref i, ref ok), b = Arg(t, ref i, ref ok);
                        return " " + a + " choose " + b + " ";
                    }
                case "text": case "textrm": case "textbf": case "textit": case "textsf": case "texttt": case "mathrm": case "mathbf": case "mathit": case "mathsf": case "mathtt":
                case "operatorname": case "mbox": case "mathcal": case "mathbb": case "mathfrak": case "boldsymbol": case "bm":
                    {
                        string raw = Raw(t, ref i, ref ok);
                        return " " + Regex.Replace(raw, @"\\[ ,;:!]|[{}]", " ").Replace("\\", "") + " ";
                    }
                case "hat": case "widehat": return " " + Arg(t, ref i, ref ok) + " hat ";
                case "bar": case "overline": return " " + Arg(t, ref i, ref ok) + " bar ";
                case "vec": case "overrightarrow": return " vector " + Arg(t, ref i, ref ok) + " ";
                case "dot": return " " + Arg(t, ref i, ref ok) + " dot ";
                case "ddot": return " " + Arg(t, ref i, ref ok) + " double dot ";
                case "tilde": case "widetilde": return " " + Arg(t, ref i, ref ok) + " tilde ";
                case "underline": return " " + Arg(t, ref i, ref ok) + " ";
                case "sum": case "prod": case "int": case "oint": case "lim": case "max": case "min": case "sup": case "inf": case "bigcup": case "bigcap":
                    return BigOp(name, t, ref i, ref ok);
            }
            ok = false;
            return "";
        }

        static string BigOp(string name, string t, ref int i, ref bool ok)
        {
            string sub = null, sup = null;
            for (int k = 0; k < 3; k++)
            {
                int j = i;
                Skip(t, ref j);
                if (j < t.Length && t[j] == '\\' && string.CompareOrdinal(t, j, "\\limits", 0, 7) == 0) { i = j + 7; continue; }
                if (j < t.Length && t[j] == '_' && sub == null) { i = j + 1; sub = Arg(t, ref i, ref ok).Trim(); continue; }
                if (j < t.Length && t[j] == '^' && sup == null) { i = j + 1; sup = Arg(t, ref i, ref ok).Trim(); continue; }
                break;
            }
            string what;
            switch (name)
            {
                case "sum": what = "the sum"; break;
                case "prod": what = "the product"; break;
                case "int": what = "the integral"; break;
                case "oint": what = "the contour integral"; break;
                case "lim": return sub == null ? " the limit of " : " the limit as " + Regex.Replace(sub, @"\s+to\s+", " goes to ") + " of ";
                case "max": what = "the maximum"; break;
                case "min": what = "the minimum"; break;
                case "sup": what = "the supremum"; break;
                case "inf": what = "the infimum"; break;
                case "bigcup": what = "the union"; break;
                default: what = "the intersection"; break;
            }
            if (sub != null && sup != null) return " " + what + " from " + sub + " to " + sup + " of ";
            if (sub != null) return " " + what + " over " + sub + " of ";
            return " " + what + " of ";
        }
    }

    sealed class PcmStream : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct WAVEFORMATEX { public short wFormatTag, nChannels; public int nSamplesPerSec, nAvgBytesPerSec; public short nBlockAlign, wBitsPerSample, cbSize; }

        [StructLayout(LayoutKind.Sequential)]
        struct WAVEHDR { public IntPtr lpData; public int dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public int dwFlags, dwLoops; public IntPtr lpNext, reserved; }

        [StructLayout(LayoutKind.Sequential)]
        struct MMTIME { public int Type, Value, Pad; }

        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int device, ref WAVEFORMATEX fmt, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutGetPosition(IntPtr h, ref MMTIME t, int size);

        static readonly int HdrSize = Marshal.SizeOf(typeof(WAVEHDR));
        static readonly int FlagsAt = (int)Marshal.OffsetOf(typeof(WAVEHDR), "dwFlags");
        const int Step = 40;

        const double Low = 0.22, Turn = 0.09;

        sealed class Block
        {
            public IntPtr Header, Data;
            public short[] Pcm;
            public long From;
            public object About;
            public Mood Mood;
        }

        readonly Queue<Block> playing = new Queue<Block>();
        readonly List<float> loud = new List<float>();
        readonly object gate = new object();
        IntPtr h;
        int rate, channels;
        long written, turnAt;
        double turnFrom = 1, turnTo = 1;

        public bool Holds(object about)
        {
            lock (gate)
            {
                if (h == IntPtr.Zero) return false;
                long at = Position();
                foreach (Block b in playing) if (b.About == about && b.From + b.Pcm.Length / Math.Max(1, channels) > at) return true;
                return false;
            }
        }

        public string Write(short[] pcm, int hz, int ch, Func<bool> live, object about = null, Mood mood = Mood.Smug)
        {
            if (pcm == null || pcm.Length == 0) return null;
            if (h != IntPtr.Zero && (hz != rate || ch != channels)) { Drain(live); Close(); }
            if (h == IntPtr.Zero)
            {
                WAVEFORMATEX f = new WAVEFORMATEX();
                f.wFormatTag = 1;
                f.nChannels = (short)ch;
                f.nSamplesPerSec = hz;
                f.wBitsPerSample = 16;
                f.nBlockAlign = (short)(ch * 2);
                f.nAvgBytesPerSec = hz * ch * 2;
                IntPtr made;
                int mm = waveOutOpen(out made, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0);
                if (mm != 0) return "Windows could not open the speakers (error " + mm + ").";
                lock (gate) { h = made; rate = hz; channels = ch; loud.Clear(); written = 0; turnAt = 0; turnFrom = turnTo; }
            }
            Wait(1, live);
            if (!live()) return null;
            Block b = new Block { Data = Marshal.AllocHGlobal(pcm.Length * 2), Header = Marshal.AllocHGlobal(HdrSize), Pcm = pcm, About = about, Mood = mood };
            WAVEHDR w = new WAVEHDR();
            w.lpData = b.Data;
            w.dwBufferLength = pcm.Length * 2;
            Marshal.StructureToPtr(w, b.Header, false);
            waveOutPrepareHeader(h, b.Header, HdrSize);
            lock (gate)
            {
                b.From = written;
                written += pcm.Length / channels;
                Fill(b, 0);
                int n = Math.Max(1, rate * Step / 1000 * channels);
                for (int i = 0; i < pcm.Length; i += n)
                {
                    int top = 0;
                    for (int k = i; k < i + n && k < pcm.Length; k++) { int a = Math.Abs((int)pcm[k]); if (a > top) top = a; }
                    loud.Add(top / 32768f);
                }
            }
            lock (gate) playing.Enqueue(b);
            waveOutWrite(h, b.Header, HdrSize);
            return null;
        }

        double Volume(long frame)
        {
            double t = (frame - turnAt) / (Turn * rate);
            return t <= 0 ? turnFrom : t >= 1 ? turnTo : turnFrom + (turnTo - turnFrom) * t;
        }

        void Fill(Block b, long from)
        {
            int first = (int)Math.Max(0, Math.Min(b.Pcm.Length / channels, from - b.From)), n = b.Pcm.Length - first * channels;
            if (n <= 0) return;
            short[] s = new short[n];
            bool flat = turnFrom == 1 && turnTo == 1;
            for (int i = 0; i < n; i++) s[i] = flat ? b.Pcm[first * channels + i] : (short)(b.Pcm[first * channels + i] * Volume(b.From + first + i / channels));
            Marshal.Copy(s, 0, new IntPtr(b.Data.ToInt64() + first * channels * 2L), n);
        }

        public void Soften(bool on)
        {
            lock (gate)
            {
                double to = on ? Low : 1;
                if (turnTo == to) return;
                if (h == IntPtr.Zero) { turnFrom = turnTo = to; return; }
                long at = Position() + rate / 50;
                turnFrom = Volume(at);
                turnTo = to;
                turnAt = at;
                foreach (Block b in playing) Fill(b, at);
            }
        }

        long Position()
        {
            MMTIME t = new MMTIME { Type = 2 };
            if (waveOutGetPosition(h, ref t, Marshal.SizeOf(typeof(MMTIME))) != 0) return 0;
            return t.Type == 4 ? (uint)t.Value / Math.Max(1, channels * 2) : (uint)t.Value;
        }

        public double Level
        {
            get
            {
                lock (gate)
                {
                    if (h == IntPtr.Zero || rate == 0) return 0;
                    long at = Position();
                    int i = (int)(at * 1000 / rate / Step);
                    return i >= 0 && i < loud.Count ? Math.Min(1, loud[i] * 1.6 * Volume(at)) : 0;
                }
            }
        }

        public bool Playing { get { lock (gate) return h != IntPtr.Zero && Position() > 0; } }

        public Mood Mood
        {
            get
            {
                lock (gate)
                {
                    if (h == IntPtr.Zero) return Mood.Smug;
                    long at = Position();
                    foreach (Block b in playing) if (b.From + b.Pcm.Length / Math.Max(1, channels) > at) return b.Mood;
                    return Mood.Smug;
                }
            }
        }

        void Wait(int most, Func<bool> live)
        {
            while (true)
            {
                lock (gate) while (playing.Count > 0 && (Marshal.ReadInt32(playing.Peek().Header, FlagsAt) & 1) != 0) Free(playing.Dequeue());
                if (playing.Count <= most || !live()) return;
                Thread.Sleep(15);
            }
        }

        void Free(Block b)
        {
            waveOutUnprepareHeader(h, b.Header, HdrSize);
            Marshal.FreeHGlobal(b.Header);
            Marshal.FreeHGlobal(b.Data);
        }

        public void Drain(Func<bool> live)
        {
            if (h != IntPtr.Zero) Wait(0, live);
        }

        void Close()
        {
            if (h == IntPtr.Zero) return;
            waveOutReset(h);
            lock (gate)
            {
                while (playing.Count > 0) Free(playing.Dequeue());
                waveOutClose(h);
                h = IntPtr.Zero;
                loud.Clear();
            }
        }

        public void Dispose() { Close(); }
    }

    static class WindowsVoice
    {
        static string[] names;
        static readonly Dictionary<string, string> kinds = new Dictionary<string, string>();

        public static string Label(string d)
        {
            string kind, name = d, more = "";
            int cut = d.IndexOf(" - ", StringComparison.Ordinal);
            if (cut > 0) { name = d.Substring(0, cut); more = ", " + d.Substring(cut + 3); }
            if (name.StartsWith("Microsoft ", StringComparison.Ordinal)) name = name.Substring(10);
            if (name.EndsWith(" Desktop", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 8);
            return name + (kinds.TryGetValue(d, out kind) ? " (" + kind + ")" : "") + more;
        }

        static object Create()
        {
            Type t = Type.GetTypeFromProgID("SAPI.SpVoice");
            return t == null ? null : Activator.CreateInstance(t);
        }

        static object Call(object o, string name, params object[] args) { return o.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, o, args); }
        static object Get(object o, string name) { return o.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, null); }
        static void Set(object o, string name, object v) { o.GetType().InvokeMember(name, BindingFlags.SetProperty, null, o, new object[] { v }); }

        static readonly object listing = new object();

        public static void Warm()
        {
            if (names != null) return;
            Thread t = new Thread(delegate () { Names(); });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Name = "Windows voices";
            t.Start();
        }

        public static string[] Names() { if (names == null) lock (listing) if (names == null) names = List(); return names; }

        static string[] List()
        {
            List<string> l = new List<string>();
            object v = null;
            try
            {
                v = Create();
                if (v != null)
                {
                    object list = Call(v, "GetVoices", "", "");
                    int n = (int)Get(list, "Count");
                    for (int i = 0; i < n; i++)
                    {
                        object token = Call(list, "Item", i);
                        string d = Call(token, "GetDescription", 0) as string;
                        if (string.IsNullOrEmpty(d)) continue;
                        l.Add(d);
                        string kind = "";
                        try { kind = (Call(token, "GetAttribute", "Gender") as string ?? "").Trim().ToLowerInvariant(); } catch { }
                        if (kind == "female" || kind == "male") kinds[d] = kind;
                    }
                }
            }
            catch { }
            finally { if (v != null) try { Marshal.ReleaseComObject(v); } catch { } }
            return l.ToArray();
        }

        static bool Matches(object token, string lang)
        {
            try
            {
                foreach (string id in (Call(token, "GetAttribute", "Language") as string ?? "").Split(';'))
                {
                    int lcid;
                    if (int.TryParse(id, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out lcid) && new CultureInfo(lcid).TwoLetterISOLanguageName == lang) return true;
                }
            }
            catch { }
            return false;
        }

        static void Pick(object v, string voice, string lang)
        {
            object list = Call(v, "GetVoices", "", ""), own = null, native = null;
            int n = (int)Get(list, "Count");
            for (int i = 0; i < n; i++)
            {
                object token = Call(list, "Item", i);
                if (own == null && string.Equals(Call(token, "GetDescription", 0) as string, voice, StringComparison.Ordinal)) own = token;
                if (native == null && !string.IsNullOrEmpty(lang) && Matches(token, lang)) native = token;
            }
            object pick = own != null && (native == null || Matches(own, lang)) ? own : native != null && !Matches(Get(v, "Voice"), lang) ? native : own;
            if (pick != null) Set(v, "Voice", pick);
        }

        public static string Record(string text, string voice, string lang, out short[] pcm, out int rate)
        {
            pcm = new short[0];
            rate = 22050;
            object v = null, stream = null;
            try
            {
                v = Create();
                Type t = Type.GetTypeFromProgID("SAPI.SpMemoryStream");
                if (v == null || t == null) return "Windows has no speech voices on this PC.";
                Pick(v, voice, lang);
                stream = Activator.CreateInstance(t);
                Set(Get(stream, "Format"), "Type", 22);
                Set(v, "AudioOutputStream", stream);
                Call(v, "Speak", text, 0);
                byte[] b = Call(stream, "GetData") as byte[];
                if (b == null || b.Length < 2) return "The Windows voice made no sound.";
                pcm = new short[b.Length / 2];
                Buffer.BlockCopy(b, 0, pcm, 0, pcm.Length * 2);
                return null;
            }
            catch (Exception e) { return "The Windows voice failed: " + (e.InnerException ?? e).Message; }
            finally
            {
                if (stream != null) try { Marshal.ReleaseComObject(stream); } catch { }
                if (v != null) try { Marshal.ReleaseComObject(v); } catch { }
            }
        }

        public static string Speak(List<string> parts, string voice, string lang, double pace, Func<bool> live, Func<bool> soft)
        {
            object v = null;
            try
            {
                v = Create();
                if (v == null) return "Windows has no speech voices on this PC.";
                Pick(v, voice, lang);
                if (pace != 1) Set(v, "Rate", (int)Math.Round(10 * Math.Log(pace) / Math.Log(3)));
                bool low = false;
                foreach (string p in parts)
                {
                    if (!live()) break;
                    Call(v, "Speak", p, 1);
                    while (!(bool)Call(v, "WaitUntilDone", 60))
                    {
                        if (!live()) { Call(v, "Speak", "", 3); return null; }
                        if (soft() != low) { low = !low; Set(v, "Volume", low ? 30 : 100); }
                    }
                }
                return null;
            }
            catch (Exception e) { return "The Windows voice failed: " + e.Message; }
            finally { if (v != null) try { Marshal.ReleaseComObject(v); } catch { } }
        }
    }

    static class ReadAloud
    {
        sealed class Clip
        {
            public short[] Pcm;
            public int Rate, Channels;
            public string Error;
        }

        sealed class Part
        {
            public string Text, Model, Voice, Key, Lang;
            public bool Cloud, Last;
            public int State;
            public Clip Clip;
            public object About;
            public Mood Mood;

            public Part Again() { return new Part { Mood = Mood, Text = Text, Model = Model, Voice = Voice, Key = Key, Lang = Lang, Cloud = Cloud, Last = Last, About = About, State = State == 2 ? 2 : 0, Clip = Clip }; }
        }

        const int Ahead = 3;
        static readonly object gate = new object();
        static readonly List<Part> parts = new List<Part>();
        static int generation;
        static bool speaking, told, soft;
        static volatile bool windows;
        static Mood feeling;
        static object owner;
        static PcmStream stream;
        static string model = VoiceModels.Default, voice = "", key = "";
        static double pace = 1;

        public static event Action Changed;
        public static event Action<string> Problem;

        public static bool Speaking { get { lock (gate) return speaking; } }

        public static double Level
        {
            get
            {
                PcmStream s;
                lock (gate) { if (!speaking) return 0; s = stream; }
                if (s != null) return s.Level;
                if (!windows) return 0;
                return 0.35 + 0.25 * Math.Sin(Environment.TickCount / 90.0) * Math.Sin(Environment.TickCount / 210.0);
            }
        }

        public static Mood Feeling
        {
            get
            {
                PcmStream s;
                lock (gate) { if (!speaking) return Mood.Smug; s = stream; if (s == null) return feeling; }
                return s.Mood;
            }
        }

        public static bool Audible
        {
            get
            {
                PcmStream s;
                lock (gate) { if (!speaking) return false; s = stream; }
                return s != null ? s.Playing : windows;
            }
        }

        public static void Configure(Settings s)
        {
            lock (gate)
            {
                model = string.IsNullOrEmpty(s.Speech) ? VoiceModels.Default : s.Speech;
                voice = s.SpeechVoice ?? "";
                key = s.KeyOpenRouter ?? "";
                pace = Pace.Of(s.SpeechPace);
                told = false;
            }
            LocalVoice.Choose(s.Speech);
        }

        public static void Prepare()
        {
            string m;
            lock (gate) m = model;
            if (!LocalVoice.Is(m) || !SpeechEngine.Installed(SpeechModels.Voice(m))) return;
            ThreadPool.QueueUserWorkItem(delegate { try { LocalVoice.Warm(m, null); } catch { } });
        }

        public static void Stop()
        {
            bool was;
            CancelToken old;
            lock (gate) { stops++; old = making; making = new CancelToken(); generation++; was = speaking; speaking = false; parts.Clear(); owner = null; Monitor.PulseAll(gate); }
            old.Cancel();
            if (was) Raise();
        }

        static int stops;

        public static int Stops { get { lock (gate) return stops; } }

        public static void Stop(object who)
        {
            lock (gate) if (owner != who) return;
            Stop();
        }

        public static void Drop(object about)
        {
            bool over = false;
            int gen = 0;
            CancelToken old = null;
            lock (gate)
            {
                if (!speaking || about == null) return;
                bool sounding = stream != null && stream.Holds(about);
                if (!sounding && !parts.Exists(delegate(Part p) { return p.About == about; })) return;
                bool now = sounding || parts[0].About == about;
                parts.RemoveAll(delegate(Part p) { return p.About == about; });
                if (now)
                {
                    old = making;
                    making = new CancelToken();
                    gen = ++generation;
                    for (int i = 0; i < parts.Count; i++) parts[i] = parts[i].Again();
                    if (over = parts.Count == 0) { speaking = false; owner = null; }
                    Monitor.PulseAll(gate);
                }
            }
            if (old == null) return;
            old.Cancel();
            if (over) Raise(); else Play(gen);
        }

        public static void Soften(bool on)
        {
            PcmStream s;
            lock (gate) { if (soft == on || !speaking) return; soft = on; s = stream; }
            if (s != null) s.Soften(on);
        }

        static bool Softened() { lock (gate) return soft; }

        static void Raise()
        {
            Action h = Changed;
            if (h != null) try { h(); } catch { }
        }

        static void Fail(string msg)
        {
            Action<string> h = Problem;
            if (h != null && msg != null) try { h(msg); } catch { }
        }

        static bool Live(int gen) { lock (gate) return gen == generation; }

        static object talker;
        static string tongue = "";

        public static void Speak(string markdown, object who, bool after, object about = null)
        {
            bool own;
            string lang;
            lock (gate)
            {
                own = LocalVoice.Is(model);
                if (talker != who || !after) tongue = who is AiPanel ? ((AiPanel)who).Lang ?? "" : "";
                talker = who;
                tongue = lang = SpeechText.Tongue(Moods.Clean(markdown, false), tongue);
            }
            List<string> text = new List<string>();
            List<Mood> moods = new List<Mood>();
            foreach (KeyValuePair<Mood?, string> run in Moods.Runs(markdown))
                foreach (string s in SpeechText.Chunks(run.Value, own, lang)) { text.Add(s); moods.Add(run.Key ?? Moods.Said(s)); }
            if (text.Count == 0) return;
            markdown = Moods.Clean(markdown, false);
            if (!after || !Mine(who)) Stop();
            string note = null;
            bool start = false;
            int gen;
            lock (gate)
            {
                string plain = string.IsNullOrEmpty(key) ? "" : Secret.Unprotect(key);
                bool local = LocalVoice.Is(model), cloud = !local && model != VoiceModels.Windows && !Net.Offline && !string.IsNullOrEmpty(plain);
                if (local)
                {
                    string why = !LocalVoice.Speaks(model, lang) ? VoiceModels.Name(model) + " doesn't speak this language, so the Windows voice reads it. LFM3-Audio in Settings > Voice speaks 19 languages." : LocalVoice.Waiting(model);
                    cloud = why == null;
                    if (why != null && !told) { told = true; note = why; }
                }
                else if (!cloud && model != VoiceModels.Windows && !told)
                {
                    told = true;
                    note = Net.Offline ? "Offline mode is on, so replies are read with the Windows voice." : "Reading aloud with " + VoiceModels.Name(model) + " needs your OpenRouter key (Settings > Models), so the Windows voice reads for now.";
                }
                string v = cloud ? VoiceModels.Voice(model, voice) : model == VoiceModels.Windows ? voice : "", by = model;
                if (cloud && !local && !VoiceModels.Speaks(model, lang))
                {
                    by = VoiceModels.Wide;
                    v = "Sulafat";
                    if (!told) { told = true; note = VoiceModels.Name(model) + " doesn't speak this language, so a voice of Gemini reads it."; }
                }
                for (int i = 0; i < text.Count; i++) parts.Add(new Part { Text = text[i], Model = by, Voice = v, Key = plain, Lang = lang, Cloud = cloud, Last = i == text.Count - 1, About = about, Mood = moods[i] });
                owner = who;
                start = !speaking;
                if (start) soft = false;
                speaking = true;
                gen = generation;
                Monitor.PulseAll(gate);
            }
            if (note != null) Fail(note);
            if (!start) return;
            Raise();
            Play(gen);
        }

        static void Play(int gen)
        {
            Thread t = new Thread(delegate() { Run(gen); });
            t.IsBackground = true;
            t.Name = "Read aloud";
            t.Start();
        }

        static bool Mine(object who) { lock (gate) return owner == who; }

        static void Run(int gen)
        {
            string err = null;
            Func<bool> live = delegate { return Live(gen); };
            PcmStream s = null;
            bool done = false;
            try
            {
                while (err == null)
                {
                    Part p;
                    lock (gate)
                    {
                        if (gen != generation) break;
                        p = parts.Count > 0 ? parts[0] : null;
                        if (p == null && s == null) { done = Finish(); break; }
                    }
                    if (p == null)
                    {
                        s.Drain(delegate { lock (gate) return gen == generation && parts.Count == 0; });
                        lock (gate)
                        {
                            if (gen != generation) break;
                            if (parts.Count == 0) { done = Finish(); break; }
                        }
                        continue;
                    }
                    if (!p.Cloud)
                    {
                        if (s != null) { s.Drain(live); lock (gate) stream = null; s.Dispose(); s = null; }
                        lock (gate) feeling = p.Mood;
                        windows = true;
                        try { err = WindowsVoice.Speak(new List<string> { p.Text }, p.Voice, p.Lang, pace, live, Softened); }
                        finally { windows = false; }
                        Next(gen, p);
                        continue;
                    }
                    bool local = LocalVoice.Is(p.Model);
                    lock (gate)
                    {
                        if (local) StartMaking(gen);
                        else for (int i = 0; i < Ahead && i < parts.Count; i++) if (parts[i].Cloud && parts[i].State == 0) Begin(parts[i], gen);
                        while (p.State != 2 && gen == generation) Monitor.Wait(gate, 200);
                        if (local && s == null && p.Clip != null && p.Clip.Error == null)
                            for (DateTime from = DateTime.UtcNow; gen == generation && Lead() > 0.05 && (DateTime.UtcNow - from).TotalSeconds < 6; ) Monitor.Wait(gate, 100);
                        if (gen != generation) break;
                    }
                    if (p.Clip.Error != null) { err = p.Clip.Error; break; }
                    if (s == null) { s = new PcmStream(); lock (gate) { stream = s; s.Soften(soft); } }
                    err = s.Write(Pace.Change(Neat(p.Clip, p.Last, p.Text.Length > 0 && ",;:\u2013\u2014".IndexOf(p.Text[p.Text.Length - 1]) >= 0 ? 90 : 200), p.Clip.Rate, p.Clip.Channels, pace), p.Clip.Rate, p.Clip.Channels, live, p.About, p.Mood);
                    Next(gen, p);
                }
            }
            catch (Exception e) { err = e.Message; }
            lock (gate)
            {
                if (!done && gen == generation) done = Finish();
                if (stream == s) stream = null;
            }
            if (s != null) try { s.Dispose(); } catch { }
            if (!done) return;
            Raise();
            Fail(err);
        }

        static bool Finish()
        {
            speaking = false;
            parts.Clear();
            generation++;
            owner = null;
            return true;
        }

        static void Next(int gen, Part p) { lock (gate) if (gen == generation) parts.Remove(p); }

        static void Begin(Part p, int gen)
        {
            p.State = 1;
            Thread t = new Thread(delegate()
            {
                Clip c;
                try { c = Fetch(p.Text, p.Model, p.Voice, p.Key, gen); }
                catch (Exception e) { c = new Clip { Error = "Reading aloud failed: " + e.Message }; }
                lock (gate) { p.Clip = c; p.State = 2; Monitor.PulseAll(gate); }
            });
            t.IsBackground = true;
            t.Start();
        }

        static CancelToken making = new CancelToken();
        static int maker;
        static DateTime madeAt;

        static double Lead()
        {
            double speed = LocalVoice.Speed, ready = 0, busy = -(DateTime.UtcNow - madeAt).TotalSeconds, lead = 0;
            foreach (Part p in parts)
            {
                if (p.State == 2) { if (p.Clip.Pcm != null && p.Clip.Rate > 0) ready += p.Clip.Pcm.Length / (double)p.Clip.Rate / pace; continue; }
                double secs = p.Text.Length / 14.0;
                busy += secs / speed;
                lead = Math.Max(lead, busy - ready);
                ready += secs / pace;
            }
            return lead;
        }

        static void StartMaking(int gen)
        {
            if (maker == gen) return;
            maker = gen;
            madeAt = DateTime.UtcNow;
            Thread t = new Thread(delegate()
            {
                while (true)
                {
                    Part p = null;
                    lock (gate)
                    {
                        if (gen != generation) return;
                        for (int i = 0; i < parts.Count && i < 8 && p == null; i++) if (parts[i].Cloud && parts[i].State == 0) p = parts[i];
                        if (p == null) { Monitor.Wait(gate, 200); madeAt = DateTime.UtcNow; continue; }
                        p.State = 1;
                    }
                    Clip c;
                    try { c = Make(p, gen); }
                    catch (Exception e) { c = new Clip { Error = "Reading aloud failed: " + e.Message }; }
                    lock (gate) { p.Clip = c; p.State = 2; madeAt = DateTime.UtcNow; Monitor.PulseAll(gate); }
                    string slow = LocalVoice.SlowNote(p.Model);
                    if (slow != null) Fail(slow);
                }
            });
            t.IsBackground = true;
            t.Name = "Voice";
            t.Start();
        }

        static Clip Make(Part p, int gen)
        {
            Clip c = new Clip { Pcm = new short[0], Rate = 24000, Channels = 1 };
            CancelToken ct;
            lock (gate) { if (gen != generation) return c; ct = making; }
            short[] pcm;
            int rate;
            string err = LocalVoice.Say(p.Model, p.Voice, p.Lang, p.Text, ct, out pcm, out rate);
            if (ct.IsCancelled) return c;
            if (err != null) c.Error = "Reading aloud failed: " + err;
            else { c.Pcm = pcm; c.Rate = rate; }
            return c;
        }

        internal static short[] Trim(short[] pcm, int rate, int channels, int lead, int tail)
        {
            const int quiet = 260;
            int first = 0, last = pcm.Length - 1;
            while (first < pcm.Length && Math.Abs((int)pcm[first]) < quiet) first++;
            if (first == pcm.Length) return new short[0];
            while (last > first && Math.Abs((int)pcm[last]) < quiet) last--;
            int a = Math.Max(0, first / channels * channels - rate * lead / 1000 * channels), b = Math.Min(pcm.Length, (last / channels + 1) * channels);
            short[] r = new short[b - a + rate * tail / 1000 * channels];
            Array.Copy(pcm, a, r, 0, b - a);
            return r;
        }

        static short[] Neat(Clip c, bool last, int tail) { return c.Pcm == null || c.Rate <= 0 || c.Channels <= 0 ? c.Pcm : Trim(c.Pcm, c.Rate, c.Channels, 20, last ? 420 : tail); }

        internal static void Now(out string set, out string kept, out bool paid) { lock (gate) { set = model; kept = voice; paid = !string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(Secret.Unprotect(key)); } }

        internal static string Fit(string m, string kept, string wanted) { return kept == null ? Match(m, wanted) : Chosen(m, kept, wanted); }

        static string Chosen(string m, string kept, string wanted) { return Match(m, wanted) ?? VoiceModels.Voice(m, kept); }

        static string Match(string m, string wanted)
        {
            string[] all = VoiceModels.VoicesOf(m);
            string w = (wanted ?? "").Trim().ToLowerInvariant();
            if (w.Length > 0)
            {
                foreach (string v in all) if (string.Equals(v, wanted.Trim(), StringComparison.OrdinalIgnoreCase)) return v;
                string best = null;
                int most = 0;
                foreach (string v in all)
                {
                    string label = " " + System.Text.RegularExpressions.Regex.Replace(VoiceModels.Label(m, v).ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ") + " ";
                    int n = 0;
                    foreach (string part in w.Split(new[] { ' ', ',', '_', '-' }, StringSplitOptions.RemoveEmptyEntries)) if (label.Contains(" " + part + " ")) n++;
                    if (n > most) { most = n; best = v; }
                }
                if (best != null) return best;
            }
            return null;
        }

        internal static string Record(string text, Speaker who, CancelToken ct, out short[] pcm, out int rate, out int channels)
        {
            pcm = new short[0];
            rate = 24000;
            channels = 1;
            if (LocalVoice.Is(who.Model)) return LocalVoice.Say(who.Model, who.Voice, who.Lang, text, ct, out pcm, out rate);
            if (who.Model == VoiceModels.Windows) return WindowsVoice.Record(text, Chosen(VoiceModels.Windows, who.Voice, ""), who.Lang, out pcm, out rate);
            string k;
            lock (gate) k = key;
            Clip c = Fetch(text, who.Model, who.Voice, string.IsNullOrEmpty(k) ? "" : Secret.Unprotect(k), who.Tone, delegate { return !ct.IsCancelled; });
            if (c.Error != null) return c.Error;
            pcm = c.Pcm; rate = c.Rate; channels = c.Channels;
            return null;
        }

        static Clip Fetch(string text, string m, string v, string k, int gen) { return Fetch(text, m, v, k, null, delegate { return Live(gen); }); }

        static Clip Fetch(string text, string m, string v, string k, string tone, Func<bool> live)
        {
            Clip c = new Clip();
            Dictionary<string, object> body = Json.O("model", m, "input", text, "response_format", VoiceModels.Format(m));
            if (!string.IsNullOrEmpty(v)) body["voice"] = v;
            if (!string.IsNullOrEmpty(tone)) body["instructions"] = tone;
            Dictionary<string, string> headers = new Dictionary<string, string>();
            headers["Authorization"] = "Bearer " + k;
            headers["Content-Type"] = "application/json";
            byte[] payload = new UTF8Encoding(false).GetBytes(Json.Write(body));
            HttpResult r = null;
            for (int attempt = 0; attempt < (tone == null ? 6 : 16); attempt++)
            {
                if (!live()) { c.Error = null; c.Pcm = new short[0]; return c; }
                r = Http.SendBytes(ModelCatalog.OpenRouterBase + "/audio/speech", "POST", headers, payload, tone == null ? 60000 : 180000, null, 64L * 1024 * 1024, true);
                if (tone != null && attempt < 3 && (r.Status == 429 || r.Status >= 500 || r.Status == 0)) { for (int i = 0; i < 10 + attempt * 20 && live(); i++) Thread.Sleep(200); continue; }
                if (tone != null && body.ContainsKey("instructions") && r.Status == 400) { body.Remove("instructions"); payload = new UTF8Encoding(false).GetBytes(Json.Write(body)); continue; }
                if (!LlmBackend.CreditHeldError(r.Status, (r.Error ?? "") + " " + (r.Text ?? ""))) break;
                LlmBackend.MarkCreditTight();
                for (int i = 0; i < Math.Min(30, 8 + attempt * 5) && live(); i++) Thread.Sleep(200);
            }
            if (r.Status != 200 || r.Bytes == null || r.Bytes.Length == 0)
            {
                c.Error = r.Status == 401 ? "Reading aloud failed: the OpenRouter key was rejected. Check it in Settings > Models." : "Reading aloud failed: " + (r.Error ?? ("HTTP " + r.Status));
                return c;
            }
            string dir = Program.TempDir ?? Path.GetTempPath();
            string file = Path.Combine(dir, "speech-" + Guid.NewGuid().ToString("N") + "." + VoiceModels.Format(m));
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(file, r.Bytes);
                string err;
                c.Pcm = MediaFoundationReader.DecodePcm16(file, out c.Rate, out c.Channels, out err);
                if (c.Pcm == null) c.Error = "Reading aloud failed: " + err;
            }
            catch (Exception e) { c.Error = "Reading aloud failed: " + e.Message; }
            finally { try { File.Delete(file); } catch { } }
            return c;
        }
    }
}
