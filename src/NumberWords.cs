using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class NumberWords
    {
        const RegexOptions O = RegexOptions.CultureInvariant;

        static readonly Dictionary<string, string[]> Small = new Dictionary<string, string[]> {
            { "en", W("zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen") },
            { "de", W("null eins zwei drei vier fünf sechs sieben acht neun zehn elf zwölf dreizehn vierzehn fünfzehn sechzehn siebzehn achtzehn neunzehn") },
            { "nl", W("nul een twee drie vier vijf zes zeven acht negen tien elf twaalf dertien veertien vijftien zestien zeventien achttien negentien") },
            { "sv", W("noll ett två tre fyra fem sex sju åtta nio tio elva tolv tretton fjorton femton sexton sjutton arton nitton") },
            { "da", W("nul en to tre fire fem seks syv otte ni ti elleve tolv tretten fjorten femten seksten sytten atten nitten") },
            { "nb", W("null en to tre fire fem seks sju åtte ni ti elleve tolv tretten fjorten femten seksten sytten atten nitten") },
            { "fi", W("nolla yksi kaksi kolme neljä viisi kuusi seitsemän kahdeksan yhdeksän kymmenen yksitoista kaksitoista kolmetoista neljätoista viisitoista kuusitoista seitsemäntoista kahdeksantoista yhdeksäntoista") },
            { "fr", W("zéro un deux trois quatre cinq six sept huit neuf dix onze douze treize quatorze quinze seize dix-sept dix-huit dix-neuf") },
            { "es", W("cero uno dos tres cuatro cinco seis siete ocho nueve diez once doce trece catorce quince dieciséis diecisiete dieciocho diecinueve") },
            { "it", W("zero uno due tre quattro cinque sei sette otto nove dieci undici dodici tredici quattordici quindici sedici diciassette diciotto diciannove") },
            { "pt", W("zero um dois três quatro cinco seis sete oito nove dez onze doze treze catorze quinze dezesseis dezessete dezoito dezenove") },
            { "pl", W("zero jeden dwa trzy cztery pięć sześć siedem osiem dziewięć dziesięć jedenaście dwanaście trzynaście czternaście piętnaście szesnaście siedemnaście osiemnaście dziewiętnaście") },
            { "tr", W("sıfır bir iki üç dört beş altı yedi sekiz dokuz on on_bir on_iki on_üç on_dört on_beş on_altı on_yedi on_sekiz on_dokuz") },
            { "el", W("μηδέν ένα δύο τρία τέσσερα πέντε έξι επτά οκτώ εννέα δέκα έντεκα δώδεκα δεκατρία δεκατέσσερα δεκαπέντε δεκαέξι δεκαεπτά δεκαοκτώ δεκαεννέα") },
            { "he", W("אפס אחת שתיים שלוש ארבע חמש שש שבע שמונה תשע עשר אחת_עשרה שתים_עשרה שלוש_עשרה ארבע_עשרה חמש_עשרה שש_עשרה שבע_עשרה שמונה_עשרה תשע_עשרה") },
            { "ar", W("صفر واحد اثنان ثلاثة أربعة خمسة ستة سبعة ثمانية تسعة عشرة أحد_عشر اثنا_عشر ثلاثة_عشر أربعة_عشر خمسة_عشر ستة_عشر سبعة_عشر ثمانية_عشر تسعة_عشر") }
        };

        static readonly Dictionary<string, string[]> Tens = new Dictionary<string, string[]> {
            { "en", W("twenty thirty forty fifty sixty seventy eighty ninety") },
            { "de", W("zwanzig dreißig vierzig fünfzig sechzig siebzig achtzig neunzig") },
            { "nl", W("twintig dertig veertig vijftig zestig zeventig tachtig negentig") },
            { "sv", W("tjugo trettio fyrtio femtio sextio sjuttio åttio nittio") },
            { "da", W("tyve tredive fyrre halvtreds tres halvfjerds firs halvfems") },
            { "nb", W("tjue tretti førti femti seksti sytti åtti nitti") },
            { "fi", W("kaksikymmentä kolmekymmentä neljäkymmentä viisikymmentä kuusikymmentä seitsemänkymmentä kahdeksankymmentä yhdeksänkymmentä") },
            { "fr", W("vingt trente quarante cinquante soixante soixante quatre-vingt quatre-vingt") },
            { "es", W("veinte treinta cuarenta cincuenta sesenta setenta ochenta noventa") },
            { "it", W("venti trenta quaranta cinquanta sessanta settanta ottanta novanta") },
            { "pt", W("vinte trinta quarenta cinquenta sessenta setenta oitenta noventa") },
            { "pl", W("dwadzieścia trzydzieści czterdzieści pięćdziesiąt sześćdziesiąt siedemdziesiąt osiemdziesiąt dziewięćdziesiąt") },
            { "tr", W("yirmi otuz kırk elli altmış yetmiş seksen doksan") },
            { "el", W("είκοσι τριάντα σαράντα πενήντα εξήντα εβδομήντα ογδόντα ενενήντα") },
            { "he", W("עשרים שלושים ארבעים חמישים שישים שבעים שמונים תשעים") },
            { "ar", W("عشرون ثلاثون أربعون خمسون ستون سبعون ثمانون تسعون") }
        };

        static readonly Dictionary<string, string[]> Hundreds = new Dictionary<string, string[]> {
            { "es", W("ciento doscientos trescientos cuatrocientos quinientos seiscientos setecientos ochocientos novecientos") },
            { "pt", W("cento duzentos trezentos quatrocentos quinhentos seiscentos setecentos oitocentos novecentos") },
            { "pl", W("sto dwieście trzysta czterysta pięćset sześćset siedemset osiemset dziewięćset") },
            { "el", W("εκατόν διακόσια τριακόσια τετρακόσια πεντακόσια εξακόσια επτακόσια οκτακόσια εννιακόσια") },
            { "he", W("מאה מאתיים שלוש_מאות ארבע_מאות חמש_מאות שש_מאות שבע_מאות שמונה_מאות תשע_מאות") },
            { "ar", W("مئة مئتان ثلاثمئة أربعمئة خمسمئة ستمئة سبعمئة ثمانمئة تسعمئة") }
        };

        static readonly Dictionary<string, string[]> Days = new Dictionary<string, string[]> {
            { "fi", W("ensimmäinen toinen kolmas neljäs viides kuudes seitsemäs kahdeksas yhdeksäs kymmenes yhdestoista kahdestoista kolmastoista neljästoista viidestoista kuudestoista seitsemästoista kahdeksastoista yhdeksästoista kahdeskymmenes kahdeskymmenesensimmäinen kahdeskymmenestoinen kahdeskymmeneskolmas kahdeskymmenesneljäs kahdeskymmenesviides kahdeskymmeneskuudes kahdeskymmenesseitsemäs kahdeskymmeneskahdeksas kahdeskymmenesyhdeksäs kolmaskymmenes kolmaskymmenesensimmäinen") },
            { "sv", W("första andra tredje fjärde femte sjätte sjunde åttonde nionde tionde elfte tolfte trettonde fjortonde femtonde sextonde sjuttonde artonde nittonde tjugonde tjugoförsta tjugoandra tjugotredje tjugofjärde tjugofemte tjugosjätte tjugosjunde tjugoåttonde tjugonionde trettionde trettioförsta") },
            { "da", W("første anden tredje fjerde femte sjette syvende ottende niende tiende ellevte tolvte trettende fjortende femtende sekstende syttende attende nittende tyvende enogtyvende toogtyvende treogtyvende fireogtyvende femogtyvende seksogtyvende syvogtyvende otteogtyvende niogtyvende tredivte enogtredivte") },
            { "nb", W("første andre tredje fjerde femte sjette sjuende åttende niende tiende ellevte tolvte trettende fjortende femtende sekstende syttende attende nittende tjuende tjueførste tjueandre tjuetredje tjuefjerde tjuefemte tjuesjette tjuesjuende tjueåttende tjueniende trettiende trettiførste") },
            { "pl", W("pierwszego drugiego trzeciego czwartego piątego szóstego siódmego ósmego dziewiątego dziesiątego jedenastego dwunastego trzynastego czternastego piętnastego szesnastego siedemnastego osiemnastego dziewiętnastego dwudziestego dwudziestego_pierwszego dwudziestego_drugiego dwudziestego_trzeciego dwudziestego_czwartego dwudziestego_piątego dwudziestego_szóstego dwudziestego_siódmego dwudziestego_ósmego dwudziestego_dziewiątego trzydziestego trzydziestego_pierwszego") }
        };

        static string[] W(string s)
        {
            string[] w = s.Split(' ');
            for (int i = 0; i < w.Length; i++) w[i] = w[i].Replace('_', ' ');
            return w;
        }

        static readonly string[] Out = W("nollasta yhdestä kahdesta kolmesta neljästä viidestä kuudesta seitsemästä kahdeksasta yhdeksästä kymmenestä sadasta"), Into = W("nollaan yhteen kahteen kolmeen neljään viiteen kuuteen seitsemään kahdeksaan yhdeksään kymmeneen sataan");

        static string Bent(int n, string[] w)
        {
            if (n <= 10) return w[n];
            if (n < 20) return w[n - 10] + "toista";
            if (n < 100) return w[n / 10] + w[10] + (n % 10 == 0 ? "" : w[n % 10]);
            return (n < 200 ? "" : w[n / 100]) + w[11] + (n % 100 == 0 ? "" : Bent(n % 100, w));
        }

        public static string FromTo(int a, int b) { return a < 0 || b > 999 || a >= b ? null : Bent(a, Out) + " " + Bent(b, Into); }

        public static bool Knows(string lang) { return Small.ContainsKey(lang) || lang == "ja" || lang == "zh" || lang == "ko"; }

        static string Two(int n, string lang)
        {
            string[] u = Small[lang], t = Tens[lang];
            if (n < 20) return lang == "nl" && n == 1 ? "\u00E9\u00E9n" : u[n];
            string ten = t[n / 10 - 2];
            int r = n % 10;
            if (lang == "fr" && (n / 10 == 7 || n / 10 == 9)) return n == 71 ? "soixante et onze" : ten + "-" + u[10 + r];
            if (r == 0) return n == 80 && lang == "fr" ? "quatre-vingts" : ten;
            string one = u[r];
            switch (lang)
            {
                case "en": return ten + "-" + one;
                case "de": return (r == 1 ? "ein" : one) + "und" + ten;
                case "nl": return one + (one[one.Length - 1] == 'e' ? "\u00EBn" : "en") + ten;
                case "da": return one + "og" + ten;
                case "sv": case "nb": case "fi": return ten + one;
                case "fr": return r == 1 && n < 80 ? ten + " et un" : ten + "-" + one;
                case "es": return n > 30 ? ten + " y " + one : "veinti" + (r == 2 ? "d\u00F3s" : r == 3 ? "tr\u00E9s" : r == 6 ? "s\u00E9is" : one);
                case "it": return (r == 1 || r == 8 ? ten.Substring(0, ten.Length - 1) : ten) + (r == 3 ? "tr\u00E9" : one);
                case "pt": return ten + " e " + one;
                case "he": return ten + " \u05D5" + one;
                case "ar": return one + " \u0648" + ten;
                default: return ten + " " + one;
            }
        }

        static string Three(int n, string lang)
        {
            int h = n / 100, r = n % 100;
            if (h == 0) return Two(r, lang);
            string[] u = Small[lang], hs;
            string rest = r == 0 ? "" : Two(r, lang), left;
            if (Hundreds.TryGetValue(lang, out hs))
            {
                left = hs[h - 1];
                if (r == 0) return n == 100 ? lang == "es" ? "cien" : lang == "pt" ? "cem" : lang == "el" ? "\u03B5\u03BA\u03B1\u03C4\u03CC" : left : left;
                return left + (lang == "pt" ? " e " : lang == "ar" ? " \u0648" : lang == "he" && (r <= 20 || r % 10 == 0) ? " \u05D5" : " ") + rest;
            }
            switch (lang)
            {
                case "en": return u[h] + " hundred" + (r == 0 ? "" : " " + rest);
                case "de": return (h == 1 ? "ein" : u[h]) + "hundert" + rest;
                case "nl": return (h == 1 ? "" : u[h]) + "honderd" + rest;
                case "sv": return u[h] + "hundra" + rest;
                case "da": return (h == 1 ? "et" : u[h]) + " hundrede" + (r == 0 ? "" : " og " + rest);
                case "nb": return (h == 1 ? "" : u[h] + " ") + "hundre" + (r == 0 ? "" : " og " + rest);
                case "fi": return (h == 1 ? "sata" : u[h] + "sataa") + (r == 0 ? "" : " " + rest);
                case "fr": return (h == 1 ? "" : u[h] + " ") + "cent" + (r == 0 ? h > 1 ? "s" : "" : " " + rest);
                case "it": return (h == 1 ? "" : u[h]) + (rest.StartsWith("ott") ? "cent" : "cento") + rest;
                default: return (h == 1 ? "" : u[h] + " ") + "y\u00FCz" + (r == 0 ? "" : " " + rest);
            }
        }

        static string Han(long n, string lang)
        {
            bool zh = lang == "zh", ko = lang == "ko";
            string digits = ko ? "\uC601\uC77C\uC774\uC0BC\uC0AC\uC624\uC721\uCE60\uD314\uAD6C" : "\u96F6\u4E00\u4E8C\u4E09\u56DB\u4E94\u516D\u4E03\u516B\u4E5D", places = ko ? " \uC2ED\uBC31\uCC9C" : " \u5341\u767E\u5343";
            string[] big = ko ? new[] { "", "\uB9CC", "\uC5B5", "\uC870" } : new[] { "", "\u4E07", "\u5104", "\u5146" };
            if (zh) { big[2] = "\u4EBF"; }
            if (n == 0) return digits.Substring(0, 1);
            StringBuilder sb = new StringBuilder();
            bool gap = false;
            for (int g = 3; g >= 0; g--)
            {
                long unit = 1;
                for (int i = 0; i < g; i++) unit *= 10000;
                int part = (int)(n / unit % 10000);
                if (part == 0) { gap = sb.Length > 0; continue; }
                if (zh && sb.Length > 0 && (gap || part < 1000)) sb.Append(digits[0]);
                gap = false;
                bool begun = false, hole = false;
                for (int p = 3; p >= 0; p--)
                {
                    int d = part / (p == 3 ? 1000 : p == 2 ? 100 : p == 1 ? 10 : 1) % 10;
                    if (d == 0) { hole = begun; continue; }
                    if (zh && hole) sb.Append(digits[0]);
                    hole = false;
                    bool bare = p > 0 && d == 1 && (!zh || p == 1 && !begun && sb.Length == 0) || ko && g == 1 && part == 1 && p == 0;
                    if (!bare) sb.Append(digits[d]);
                    if (p > 0) sb.Append(places[p]);
                    begun = true;
                }
                sb.Append(big[g]);
            }
            return sb.ToString();
        }

        static string Thousands(int k, string lang)
        {
            string many = Three(k, lang);
            int two = k % 100, one = k % 10;
            switch (lang)
            {
                case "en": return many + " thousand";
                case "de": return (two == 1 ? many.Substring(0, many.Length - 1) : many) + "tausend";
                case "nl": return (k == 1 ? "" : many) + "duizend";
                case "sv": return k == 1 ? "ettusen" : many + "tusen";
                case "da": return (k == 1 ? "et" : many) + " tusind";
                case "nb": return k == 1 ? "tusen" : many + " tusen";
                case "fi": return k == 1 ? "tuhat" : many + "tuhatta";
                case "fr": return k == 1 ? "mille" : (many.EndsWith("cents") || many.EndsWith("vingts") ? many.Substring(0, many.Length - 1) : many) + " mille";
                case "es": return k == 1 ? "mil" : (one == 1 && two != 11 ? two == 21 ? many.Substring(0, many.Length - 3) + "\u00FAn" : many.Substring(0, many.Length - 1) : many) + " mil";
                case "it": return k == 1 ? "mille" : many.Replace('\u00E9', 'e') + "mila";
                case "pt": return k == 1 ? "mil" : many + " mil";
                case "pl": return k == 1 ? "tysi\u0105c" : many + (one >= 2 && one <= 4 && (two < 12 || two > 14) ? " tysi\u0105ce" : " tysi\u0119cy");
                case "tr": return k == 1 ? "bin" : many + " bin";
                case "el": return k == 1 ? "\u03C7\u03AF\u03BB\u03B9\u03B1" : many.Replace("\u03CC\u03C3\u03B9\u03B1", "\u03CC\u03C3\u03B9\u03B5\u03C2").Replace("\u03C4\u03C1\u03AF\u03B1", "\u03C4\u03C1\u03B5\u03B9\u03C2").Replace("\u03C4\u03AD\u03C3\u03C3\u03B5\u03C1\u03B1", "\u03C4\u03AD\u03C3\u03C3\u03B5\u03C1\u03B9\u03C2").Replace("\u03AD\u03BD\u03B1", "\u03BC\u03AF\u03B1") + " \u03C7\u03B9\u03BB\u03B9\u03AC\u03B4\u03B5\u03C2";
                case "he":
                    if (k == 1) return "\u05D0\u05DC\u05E3";
                    if (k == 2) return "\u05D0\u05DC\u05E4\u05D9\u05D9\u05DD";
                    return k <= 10 ? W("\u05E9\u05DC\u05D5\u05E9\u05EA \u05D0\u05E8\u05D1\u05E2\u05EA \u05D7\u05DE\u05E9\u05EA \u05E9\u05E9\u05EA \u05E9\u05D1\u05E2\u05EA \u05E9\u05DE\u05D5\u05E0\u05EA \u05EA\u05E9\u05E2\u05EA \u05E2\u05E9\u05E8\u05EA")[k - 3] + " \u05D0\u05DC\u05E4\u05D9\u05DD" : many + " \u05D0\u05DC\u05E3";
                default:
                    if (k == 1) return "\u0623\u0644\u0641";
                    if (k == 2) return "\u0623\u0644\u0641\u0627\u0646";
                    return many + (two >= 3 && two <= 10 ? " \u0622\u0644\u0627\u0641" : " \u0623\u0644\u0641");
            }
        }

        static string Millions(int m, string lang)
        {
            int two = m % 100, one = m % 10;
            string many = Three(m, lang);
            bool single = m == 1;
            switch (lang)
            {
                case "en": return many + " million";
                case "de": return single ? "eine Million" : many + " Millionen";
                case "nl": return many + " miljoen";
                case "sv": return single ? "en miljon" : many + " miljoner";
                case "da": case "nb": return single ? "en million" : many + " millioner";
                case "fi": return single ? "miljoona" : many + " miljoonaa";
                case "fr": return single ? "un million" : many + " millions";
                case "es": return single ? "un mill\u00F3n" : (one == 1 && two != 11 ? two == 21 ? many.Substring(0, many.Length - 3) + "\u00FAn" : many.Substring(0, many.Length - 1) : many) + " millones";
                case "it": return single ? "un milione" : many + " milioni";
                case "pt": return single ? "um milh\u00E3o" : many + " milh\u00F5es";
                case "pl": return single ? "milion" : many + (one >= 2 && one <= 4 && (two < 12 || two > 14) ? " miliony" : " milion\u00F3w");
                case "tr": return many + " milyon";
                case "el": return many + (single ? " \u03B5\u03BA\u03B1\u03C4\u03BF\u03BC\u03BC\u03CD\u03C1\u03B9\u03BF" : " \u03B5\u03BA\u03B1\u03C4\u03BF\u03BC\u03BC\u03CD\u03C1\u03B9\u03B1");
                case "he": return single ? "\u05DE\u05D9\u05DC\u05D9\u05D5\u05DF" : (m == 2 ? "\u05E9\u05E0\u05D9" : many) + " \u05DE\u05D9\u05DC\u05D9\u05D5\u05DF";
                default: return single ? "\u0645\u0644\u064A\u0648\u0646" : m == 2 ? "\u0645\u0644\u064A\u0648\u0646\u0627\u0646" : many + (two >= 3 && two <= 10 ? " \u0645\u0644\u0627\u064A\u064A\u0646" : " \u0645\u0644\u064A\u0648\u0646");
            }
        }

        public static string Count(long n, string lang)
        {
            if (lang == "ja" || lang == "zh" || lang == "ko") return Han(n, lang);
            if (n >= 1000000000) return null;
            int m = (int)(n / 1000000), k = (int)(n / 1000 % 1000), r = (int)(n % 1000);
            if (n < 1000) return Three(r, lang);
            string s = m > 0 ? Millions(m, lang) : "";
            if (k > 0) s += (s.Length > 0 ? lang == "ar" ? " \u0648" : " " : "") + Thousands(k, lang);
            if (r > 0)
            {
                string rest = Three(r, lang), join = " ";
                if (k > 0 && (lang == "de" || lang == "sv" || lang == "it")) join = "";
                else if (lang == "ar") join = " \u0648";
                else if ((lang == "da" || lang == "nb") && r < 100) join = " og ";
                else if (lang == "pt" && (r < 100 || r % 100 == 0)) join = " e ";
                else if (lang == "he" && (r <= 20 || r < 100 && r % 10 == 0 || r % 100 == 0)) join = " \u05D5";
                s += join + rest;
            }
            return s;
        }

        static string Nth(string count)
        {
            int cut = Math.Max(count.LastIndexOf(' '), count.LastIndexOf('-')) + 1;
            string head = count.Substring(0, cut), w = count.Substring(cut);
            switch (w)
            {
                case "one": return head + "first";
                case "two": return head + "second";
                case "three": return head + "third";
                case "five": return head + "fifth";
                case "eight": return head + "eighth";
                case "nine": return head + "ninth";
                case "twelve": return head + "twelfth";
            }
            return head + (w[w.Length - 1] == 'y' ? w.Substring(0, w.Length - 1) + "ieth" : w + "th");
        }

        static string Singly(string digits, string lang)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0) sb.Append(digits.Length > 4 && i % 3 == 0 && digits.Length - i > 1 ? ", " : " ");
                sb.Append(Count(digits[i] - '0', lang));
            }
            return sb.ToString();
        }

        static string Pairs(int n)
        {
            int a = n / 100, b = n % 100;
            if (n % 1000 == 0 || n >= 2001 && n <= 2009) return Count(n, "en");
            return Two(a, "en") + (b == 0 ? " hundred" : b < 10 ? " oh " + Two(b, "en") : " " + Two(b, "en"));
        }

        const string Months = "January|February|March|April|May|June|July|August|September|October|November|December";
        const string Counted = "euros?|dollars?|pounds?|cents?|yen|percent|degrees|people|users|times|kilo\\w+|giga\\w+|mega\\w+|tera\\w+|milli\\w+|centi\\w+|meters?|grams?|liters?|watts?|volts?|hours?|minutes?|seconds?|days?|steps|calories|words|lines|files|pages";

        static string Part(string d, string lang) { return lang == "en" || d.Length > 2 || d[0] == '0' ? Singly(d, lang).Replace(",", "") : Count(int.Parse(d), lang); }

        static string Whole(string d, string lang)
        {
            long n;
            return (d[0] != '0' || d.Length == 1) && long.TryParse(d, NumberStyles.None, CultureInfo.InvariantCulture, out n) ? Count(n, lang) ?? Singly(d, lang) : Singly(d, lang);
        }

        static string Of(string d, string lang, string after)
        {
            if (d.Length > 1 && d[0] == '0') return d.Length == 2 && lang == "en" ? "oh " + Count(d[1] - '0', lang) : Singly(d, lang);
            long n;
            if (d.Length > 9 || !long.TryParse(d, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return Singly(d, lang);
            if (lang == "en" && d.Length == 4 && !Regex.IsMatch(after, @"^\s?(?:" + Counted + @")\b", O)) return Pairs((int)n);
            if (d.Length > 6 && n % 1000 != 0) return Singly(d, lang);
            return Count(n, lang) ?? Singly(d, lang);
        }

        public static string Spell(string s, string lang, string point, string plus)
        {
            if (lang.Length == 0) lang = "en";
            if (lang == "no") lang = "nb";
            if (!Knows(lang) || !Regex.IsMatch(s, @"\d", O)) return s;
            bool en = lang == "en", east = lang == "ja" || lang == "zh" || lang == "ko";
            StringBuilder plain = new StringBuilder(s);
            for (int i = 0; i < plain.Length; i++) if (char.IsDigit(plain[i]) && plain[i] > '9') plain[i] = (char)('0' + (int)char.GetNumericValue(plain[i]));
            s = plain.ToString();
            string dot = point ?? "";
            if (en || east) s = Regex.Replace(s, @"(?<![\d.,])(\d{1,3}(?:,\d{3})+)(?:\.(\d+))?(?!,?\d)", delegate(Match m) { return Whole(m.Groups[1].Value.Replace(",", ""), lang) + (m.Groups[2].Success ? (east ? dot : " " + dot + " ") + Singly(m.Groups[2].Value, lang).Replace(",", "") : ""); }, O);
            else s = Regex.Replace(s, @"(?<![\d.,]|\d )(\d{1,3}(?:\.\d{3})+|\d{1,3}(?: \d{3})+(?=,\d))(?:,(\d+))?(?![.,]?\d)", delegate(Match m) { return Whole(m.Groups[1].Value.Replace(".", "").Replace(" ", ""), lang) + (m.Groups[2].Success ? " " + dot + " " + Part(m.Groups[2].Value, lang) : ""); }, O);
            s = Regex.Replace(s, @"(?<![\d.,]|\d )(?:\+|" + Regex.Escape(plus) + @" ?)?\d{1,4}(?: \d{2,4}){2,}(?![\d.,]*\d)", delegate(Match m)
            {
                if (Regex.IsMatch(m.Value, @"^\d{1,3}(?: \d{3})+$", O)) return Whole(m.Value.Replace(" ", ""), lang);
                string[] p = m.Value.Split(' ');
                for (int i = 0; i < p.Length; i++) if (p[i].Length > 0 && char.IsDigit(p[i][0])) p[i] = Singly(p[i], lang).Replace(",", "") + (i < p.Length - 1 ? "," : "");
                return string.Join(" ", p);
            }, O);
            if (!en) s = Regex.Replace(s, @"(?<![\d.,]|\d )\d{1,3} \d{3}(?! ?\d|[.,]\d)", delegate(Match m) { return m.Value.Replace(" ", ""); }, O);
            if (en)
            {
                s = Regex.Replace(s, @"(?<!\d)(\d{1,9})(?:st|nd|rd|th)\b", delegate(Match m) { return Nth(Count(long.Parse(m.Groups[1].Value), "en")); }, O);
                s = Regex.Replace(s, @"(the )?(?<![\d.,])\b([12]?\d|3[01]) (?=(?:" + Months + @")\b)", delegate(Match m) { return "the " + Nth(Count(int.Parse(m.Groups[2].Value), "en")) + " of "; }, O);
                s = Regex.Replace(s, @"\b(" + Months + @") ([12]?\d|3[01])(?!\d|[.:]\d)", delegate(Match m) { return m.Groups[1].Value + " " + Nth(Count(int.Parse(m.Groups[2].Value), "en")); }, O);
                s = Regex.Replace(s, @"(?<=\d) ?([ap])\.?m\b\.?", delegate(Match m) { return " " + char.ToUpperInvariant(m.Groups[1].Value[0]) + " M"; }, O | RegexOptions.IgnoreCase);
            }
            else
            {
                string[] day;
                if (Days.TryGetValue(lang, out day)) s = Regex.Replace(s, @"(?<![\d.,])([12]?\d|3[01])\.? (?=(" + MonthsOf(lang) + @")\b)", delegate(Match m) { return day[Math.Max(1, int.Parse(m.Groups[1].Value)) - 1] + " "; }, O | RegexOptions.IgnoreCase);
                else if (lang == "de") s = Regex.Replace(s, @"(\b(?i:am|vom|zum|dem|den|bis) )?(?<![\d.,])([12]?\d|3[01])\. (?=(" + MonthsOf(lang) + @")\b)", delegate(Match m) { return m.Groups[1].Value + German(int.Parse(m.Groups[2].Value)) + (m.Groups[1].Success ? "n " : "r "); }, O);
                else if (lang == "fr" || lang == "it" || lang == "pt") s = Regex.Replace(s, @"(?<![\d.,])1(?:er|\u00BA|\u00B0)? (?=(?:de )?(" + MonthsOf(lang) + @")\b)", lang == "fr" ? "premier " : lang == "it" ? "primo " : "primeiro ", O | RegexOptions.IgnoreCase);
            }
            if (en) s = Regex.Replace(s, @"(?:(?<=[Vv]ersion )\d+ point \d+\b|(?<![\d ] )\b\d+(?: point \d+){2,})(?! point)", delegate(Match m) { return Regex.Replace(m.Value, @"\d+", delegate(Match d) { return Whole(d.Value, lang); }, O); }, O);
            if (point != null) s = Regex.Replace(s, @"(?<=\d " + Regex.Escape(point) + @" )\d+", delegate(Match m) { return Part(m.Value, lang); }, O);
            if (!east)
            {
                s = Regex.Replace(s, @"(?<=\d)(?=\p{L})|(?<=\p{L})-?(?=\d)", " ", O);
                s = Regex.Replace(s, @"(?<=\d)-(?=[\p{L}\d])", " ", O);
            }
            s = Regex.Replace(s, @"(?<=\d)[.](?=\d)", en ? " point " : " ", O);
            s = Regex.Replace(s, @"(?<=\d),(?=\d)", ", ", O);
            string all = s;
            s = Regex.Replace(s, @"\d+", delegate(Match m) { return Of(m.Value, lang, all.Substring(m.Index + m.Length)); }, O);
            if (lang == "es") s = Regex.Replace(s, @"(?<=\b(?:treinta|cuarenta|cincuenta|sesenta|setenta|ochenta|noventa) y )uno(?= \p{L}{3,})", "un", O);
            return Regex.Replace(s, @" {2,}", " ", O).Trim();
        }

        static string German(int n)
        {
            switch (n) { case 1: return "erste"; case 3: return "dritte"; case 7: return "siebte"; case 8: return "achte"; }
            return Two(n, "de") + (n < 20 ? "te" : "ste");
        }

        static string MonthsOf(string lang)
        {
            try
            {
                List<string> l = new List<string>();
                DateTimeFormatInfo f = new CultureInfo(lang).DateTimeFormat;
                foreach (string m in f.MonthGenitiveNames) if (m.Length > 2) l.Add(Regex.Escape(m));
                foreach (string m in f.MonthNames) if (m.Length > 2) l.Add(Regex.Escape(m));
                return l.Count > 0 ? string.Join("|", l.ToArray()) : "\uFFFF";
            }
            catch (ArgumentException) { return "\uFFFF"; }
        }
    }

    static class LetterWords
    {
        const RegexOptions O = RegexOptions.CultureInvariant;
        static readonly Regex Token = new Regex(@"(?<![\p{L}\p{Nd}])(?=[\p{L}\p{Nd}]*[A-Za-z])[A-Za-z\u00C0-\u024F\d]{2,}(?![\p{L}\p{Nd}])", O);
        static readonly Regex Groups = new Regex(@"\d+|[^\d]+", O);
        static readonly HashSet<string> Common = Set("a all am an and any are as at be big but by can did do down end every few first for free from get go has have he her here him his how if in into is it its just last let like long low made make many max may me min more most my must need never new next no none not now of off old on once one only open or our out over own please read real same save see set she show so some stop such sum sure than that the their them then there these they this those time to too top total true try two under until up use very via want was way we well were what when where which who why will with work yes yet you your false warning error note todo done fail failed pass passed start ready day week year hot cold");
        static readonly HashSet<string> Short = Set("mr mrs ms dr st vs nth ltd hmm shh psst pfft nd rd th jr sr mt ft km kg cm mm ml kb mb gb tb hz db pm");

        static HashSet<string> Set(string s) { return new HashSet<string>(s.Split(' ')); }

        static bool Vowel(char c) { return "aeiouy".IndexOf(c) >= 0 || c > 0x7F; }

        static bool Easy(string w)
        {
            int run = 0, first = 0, most = 0;
            bool any = false;
            foreach (char c in w)
            {
                if (Vowel(c)) { if (!any) first = run; any = true; run = 0; }
                else run++;
                most = Math.Max(most, run);
            }
            if (!any || first > 2 || most > 3) return false;
            if (first == 2 && "bl br ch cl cr dr dw fl fr gl gr kh kn kr ph pl pr qu rh sc sh sk sl sm sn sp sq st sw th tr tw wh wr".IndexOf(w.Substring(0, 2), StringComparison.Ordinal) < 0) return false;
            if (run < 2) return true;
            string end = w.Substring(w.Length - 2);
            return "ck ct cs ds ff fs ft gs ks ld lf lk lm ln lp ls lt mb mp ms nc nd ng nk ns nt nx ph ps pt rb rc rd rf rg rk rl rm rn rp rs rt sh sk sm sp ss st th ts tt ws zz ch gh ll".IndexOf(end, StringComparison.Ordinal) >= 0 && (run < 3 || "sthkd".IndexOf(w[w.Length - 1]) >= 0);
        }

        static string Letters(string w)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in w) sb.Append(sb.Length > 0 ? " " : "").Append(char.ToUpperInvariant(c));
            return sb.ToString();
        }

        static string Group(string g, bool en, bool alone)
        {
            string low = g.ToLowerInvariant();
            bool caps = g == g.ToUpperInvariant() && g != low;
            if (g.Length == 1) return caps || !alone ? g.ToUpperInvariant() : g;
            if (caps)
            {
                bool vowels = false;
                foreach (char c in low) if (Vowel(c)) vowels = true;
                if (en && Common.Contains(low)) return low;
                if (g.Length == 2) return vowels ? g : Letters(g);
                if (g.Length == 4 && Easy(low) || g.Length > 4 && vowels) return g[0] + low.Substring(1);
                return g;
            }
            if (g.Length > 2 && g[g.Length - 1] == 's' && g.Substring(0, g.Length - 1) == g.Substring(0, g.Length - 1).ToUpperInvariant()) return g;
            List<string> parts = new List<string>();
            int from = 0;
            for (int i = 1; i < g.Length; i++)
                if (char.IsUpper(g[i]) && (char.IsLower(g[i - 1]) || i + 1 < g.Length && char.IsLower(g[i + 1]))) { parts.Add(g.Substring(from, i - from)); from = i; }
            parts.Add(g.Substring(from));
            if (parts.Count > 1)
            {
                bool tiny = parts.TrueForAll(delegate(string p) { return p.Length <= 2; }), keep = parts.Count == 2 && parts[0].Length <= 2 && (parts[0].Length == 2 || char.IsLower(parts[0][0]));
                if (tiny && Easy(low)) return g[0] + low.Substring(1);
                if (tiny) return Letters(g);
                if (keep) return g;
                for (int i = 0; i < parts.Count; i++) parts[i] = Group(parts[i], en, false);
                return string.Join(" ", parts.ToArray());
            }
            if (Short.Contains(low)) return g;
            bool sound = false;
            foreach (char c in low) if (Vowel(c)) sound = true;
            if (g.Length <= 5 && !sound) return Letters(g);
            if (g.Length >= 4 && g.Length <= 5 && !Vowel(low[g.Length - 1]) && !Vowel(low[g.Length - 2]) && !Vowel(low[g.Length - 3]) && !Easy(low) && "sthkd".IndexOf(low[g.Length - 1]) < 0) return Letters(g);
            return g;
        }

        public static string Say(string s, string lang)
        {
            bool en = lang == "en" || lang.Length == 0;
            s = Regex.Replace(s, @"(?<![\p{L}\p{Nd}.])([A-Z])\.(?=\d{2,4}(?![\d.]))", "$1", O);
            s = Regex.Replace(s, @"(?<=(?<![\p{L}\p{Nd}])[A-Z]{2,4})-(?=[A-Z]{2,4}(?![\p{L}\p{Nd}]))", " ", O);
            string all = s;
            return Regex.Replace(Token.Replace(s, delegate(Match m)
            {
                int from = m.Index, to = m.Index + m.Length;
                bool tied = from > 1 && "'\u2019".IndexOf(all[from - 1]) >= 0 && char.IsLetter(all[from - 2]) || to + 1 < all.Length && "'\u2019".IndexOf(all[to]) >= 0 && char.IsLetter(all[to + 1]);
                if (tied && m.Value.Substring(1) != m.Value.Substring(1).ToUpperInvariant()) return m.Value;
                if (Regex.IsMatch(m.Value, @"^\d+(?:st|nd|rd|th|er|e|s)$", O)) return m.Value;
                MatchCollection g = Groups.Matches(m.Value);
                if (g.Count == 1) return Group(m.Value, en, true);
                if (m.Length >= 12 && g.Count >= 5) return en ? "a long code" : "";
                List<string> parts = new List<string>();
                for (int i = 0; i < g.Count; i++)
                {
                    string v = g[i].Value;
                    if (!char.IsDigit(v[0])) { string w = v.ToLowerInvariant(); parts.Add(v.Length <= 2 && !(i == 0 && v.Length == 2 && Easy(w) && v != v.ToUpperInvariant()) ? Letters(v) : Group(v, en, false)); }
                    else if (en && v.Length == 3 && v[0] != '0' && v[1] != '0' && i > 0) parts.Add(v[0] + " " + v.Substring(1));
                    else parts.Add(v);
                }
                return string.Join(" ", parts.ToArray());
            }), @" {2,}", " ", O);
        }
    }
}
