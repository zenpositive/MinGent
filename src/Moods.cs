using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace MinGent
{
    static class Moods
    {
        const RegexOptions Any = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        static readonly Regex Laughs = new Regex(@"\b(?:a?ha(?:ha)+h?|he(?:he)+|hi(?:hi)+|ja(?:ja)+|lo+l|lmf?ao|rofl|xd|kek+w?|mdr|hahah?)\b|[\uD83D][\uDE02\uDE05\uDE06]|\uD83E\uDD23", Any);
        static readonly Regex Loves = new Regex(@"\b(?:thank you|thanks|thx|tysm|i love|love (?:it|this|that|you)|perfect|amazing|awesome|beautiful|gorgeous|brilliant|kiitos|kiitti|mahtava\w*|ihana\w*|t\u00e4ydellinen|upea\w*|tack|underbar\w*|perfekt\w*|danke\w*|wundersch\u00f6n\w*|merci|parfait\w*|magnifique|gracias|perfecto|me encanta|genial|grazie|perfetto|obrigad[oa]|perfeito|dank je|bedankt|geweldig|dzi\u0119k\w+|takk?)\b|[\u2764\u2665]|\uD83D\uDE0D", Any);
        static readonly Regex Sorrows = new Regex(@"\b(?:sorry|unfortunately|i apologi[sz]e|my mistake|my fault|(?:could|did|can|does|do)(?:n[\u2019']t| not) (?:find|open|work|finish|reach|read|load|do that|get)|failed to|valitettavasti|anteeksi|pahoittelu\w*|en (?:saanut|pystynyt|l\u00f6yt\u00e4nyt)|tyv\u00e4rr|f\u00f6rl\u00e5t|leider|entschuldig\w*|d\u00e9sol\u00e9\w*|malheureusement|lo siento|lamentablemente|desafortunadamente|purtroppo|mi dispiace|infelizmente|desculp\w+|helaas|niestety|przepraszam|desv\u00e6rre|dessverre|beklager)\b", Any);
        static readonly Regex Swears = new Regex(@"\b(?:(?:mother)?fuck\w*|(?:bull)?shit\w*|damn(?:ed|it)?|crap(?:py)?|garbage|trash|sucks?|stupid|useless|idiot\w*|wtf|perkele\w*|vittu\w*|vitun|saatana\w*|paska\w*|helvet\w+|j\u00e4vl\w*|fan också|schei(?:\u00df|ss)\w*|merde|putain|mierda|joder|cazzo|merda|caralho|kurwa|godverdomme)\b", Any);
        static readonly Regex Wows = new Regex(@"\b(?:wo+w|whoa+|woah|omg|oh my (?:god|gosh)|no way|what the|holy|vau|ohho|oho|herregud|krass|ostia|mamma mia)\b|[!?]*(?:!\?|\?!)|!!+", Any);
        static readonly Regex Nights = new Regex(@"\b(?:good night|gn|going to (?:bed|sleep)|so tired|hyv\u00e4\u00e4 y\u00f6t\u00e4|\u00f6it\u00e4|god natt|gute nacht|bonne nuit|buenas noches|buona notte|boa noite|welterusten|dobranoc)\b", Any);
        static readonly Regex Wins = new Regex(@"\b(?:done|finished|it works|works now|all set|ready|fixed|there you go|valmis|toimii|korjattu|fertig|klar|terminé|listo|pronto|gotowe|klaar)\b", Any);

        static readonly Regex Blames = new Regex(@"\b(?:ugly|hideous|broken|horrible|terrible|awful|disappoint\w*|(?:does|did|do)(?:n[\u2019']?t| not) work|not working|looks? bad|so bad|ruma\w*|kamala\w*|surkea\w*|ei toimi|rikki|ful[at]?|trasig\w*|funkar inte|stygg\w*|grim\w*|virker ikke|h\u00e4sslich\w*|furchtbar\w*|kaputt|funktioniert nicht|lelijk\w*|kapot|werkt niet|moche|affreu\w*|cass\u00e9e?|marche pas|fe[oa]|rot[oa]|no funciona|brutt[oa]|orribile|non funziona|fei[oa]|quebrad[oa]|n\u00e3o funciona|brzydk\w*|zepsut\w*|nie dzia\u0142a)\b", Any);

        public static Mood Heard(string text)
        {
            string t = Last(text);
            if (t.Length == 0) return Mood.Open;
            if (Swears.IsMatch(t)) return Mood.Scolded;
            if (Laughs.IsMatch(t)) return Mood.Laugh;
            if (Loves.IsMatch(t)) return Mood.Love;
            if (Nights.IsMatch(t)) return Mood.Yawn;
            if (Blames.IsMatch(t)) return Mood.Sorry;
            if (Wows.IsMatch(t)) return Mood.Surprised;
            if (Asks(t)) return Mood.Curious;
            return Mood.Open;
        }

        public static Mood Said(string text)
        {
            string t = (text ?? "").Trim();
            if (t.Length == 0) return Mood.Smug;
            string first = t.Length > 260 ? t.Substring(0, 260) : t, last = Last(t);
            if (Sorrows.IsMatch(first)) return Mood.Sorry;
            if (Laughs.IsMatch(first)) return Mood.Laugh;
            if (Asks(last)) return Mood.Waiting;
            if (Wins.IsMatch(first)) return Mood.Happy;
            if (Wows.IsMatch(first)) return Mood.Surprised;
            return Mood.Smug;
        }

        static bool Asks(string t) { string s = t.TrimEnd(' ', '\n', '\r', ')', '"', '\u201D', '*', '_'); return s.Length > 0 && (s[s.Length - 1] == '?' || s[s.Length - 1] == '\uFF1F'); }

        static string Last(string text)
        {
            string t = (text ?? "").Trim();
            if (t.Length > 240) t = t.Substring(t.Length - 240);
            int at = t.TrimEnd('.', '!', '?', ' ', '\u2026').LastIndexOfAny(new[] { '.', '!', '?', '\n' });
            return at > 0 && t.Length - at > 3 ? t.Substring(at + 1).Trim() : t;
        }

        static readonly KeyValuePair<string, Mood>[] Words =
        {
            new KeyValuePair<string, Mood>("smug", Mood.Smug), new KeyValuePair<string, Mood>("curious", Mood.Curious), new KeyValuePair<string, Mood>("happy", Mood.Happy), new KeyValuePair<string, Mood>("laugh", Mood.Laugh),
            new KeyValuePair<string, Mood>("sorry", Mood.Sorry), new KeyValuePair<string, Mood>("surprised", Mood.Surprised), new KeyValuePair<string, Mood>("bored", Mood.Bored), new KeyValuePair<string, Mood>("love", Mood.Love),
            new KeyValuePair<string, Mood>("wink", Mood.Wink), new KeyValuePair<string, Mood>("focused", Mood.Focused), new KeyValuePair<string, Mood>("tongue", Mood.Tongue), new KeyValuePair<string, Mood>("cool", Mood.Cool), new KeyValuePair<string, Mood>("mad", Mood.Mad), new KeyValuePair<string, Mood>("sleepy", Mood.Yawn)
        };

        public static readonly string Listed = "[" + string.Join("] [", Array.ConvertAll(Words, delegate(KeyValuePair<string, Mood> w) { return w.Key; })) + "]";

        static readonly KeyValuePair<Mood, string>[] Kin =
        {
            new KeyValuePair<Mood, string>(Mood.Focused, "thoughtful|thinking|pensive|pondering|reflective|considering|contemplative|serious|determined|concentrat\\w+|attentive|careful|professional|analytical"),
            new KeyValuePair<Mood, string>(Mood.Curious, "interested|intrigued|inquisitive|puzzled|confused|sk?eptical|doubtful|wondering|uncertain|unsure"),
            new KeyValuePair<Mood, string>(Mood.Happy, "excited|enthusiastic|cheerful|glad|pleased|relieved|delighted|satisfied|joyful|joy|smil\\w+|grin\\w*|friendly|warm|hopeful|grateful|proud|optimistic|encouraging|helpful|eager|positive"),
            new KeyValuePair<Mood, string>(Mood.Laugh, "laugh\\w+|chuckl\\w+|amused|giggl\\w+|humou?rous"),
            new KeyValuePair<Mood, string>(Mood.Sorry, "sad|worried|concerned|apologetic|regretful|embarrassed|sympathetic|empathetic|disappointed|ashamed|nervous|anxious|guilty"),
            new KeyValuePair<Mood, string>(Mood.Mad, "angry|annoyed|frustrated|furious|irritated|grumpy|outraged"),
            new KeyValuePair<Mood, string>(Mood.Surprised, "shocked|amazed|astonished|impressed|gasp\\w*"),
            new KeyValuePair<Mood, string>(Mood.Yawn, "tired|exhausted|yawn\\w*|sigh\\w*"),
            new KeyValuePair<Mood, string>(Mood.Wink, "playful|mischievous|teasing|sly|cheeky"),
            new KeyValuePair<Mood, string>(Mood.Smug, "confident|calm|neutral|relaxed|reassuring|gentle|content|satisfied"),
            new KeyValuePair<Mood, string>(Mood.Love, "loving|affectionate|caring")
        };

        const string Never = "optional|required|empty|none|note|todo|sic|edit|update|updated|new|draft|link|image|picture|video|audio|music|silence|inaudible|redacted|removed|deleted|deprecated|unknown|unnamed|untitled|error|warning|info|debug|done|open|closed|left|right|top|bottom|yes|not \\w+|citation needed|your \\w+|the \\w+|\\w+ name";
        static readonly Regex Mark = new Regex(@"\[(" + string.Join("|", Array.ConvertAll(Words, delegate(KeyValuePair<string, Mood> w) { return w.Key; })) + "|" + string.Join("|", Array.ConvertAll(Kin, delegate(KeyValuePair<Mood, string> k) { return k.Value; })) + @")\](?![(\[:])[ \t]*", Any);
        static readonly Regex Loose = new Regex(@"\A\s*\[(?!(?:" + Never + @")\])(\p{Ll}{3,14}(?:[ -]\p{Ll}{3,14})?)\](?![(\[:])[ \t]*(?=\S|$)", RegexOptions.CultureInvariant);
        static readonly Regex Begun = new Regex(@"\[[a-z]{0,14}(?:[ -][a-z]{0,14})?$", Any);

        public static bool Marked(string text) { return text != null && text.IndexOf('[') >= 0 && (Mark.IsMatch(text) || Loose.IsMatch(text)); }

        public static string Clean(string text, bool streaming)
        {
            if (text == null || text.IndexOf('[') < 0) return text;
            string t = Mark.Replace(Loose.Replace(text, ""), "");
            return streaming ? Begun.Replace(t, "") : t;
        }

        static Mood Of(string word)
        {
            foreach (KeyValuePair<string, Mood> w in Words) if (string.Equals(w.Key, word, StringComparison.OrdinalIgnoreCase)) return w.Value;
            foreach (KeyValuePair<Mood, string> k in Kin) if (Regex.IsMatch(word, @"\A(?:" + k.Value + @")\z", Any)) return k.Key;
            return Mood.Smug;
        }

        public static List<KeyValuePair<Mood?, string>> Runs(string text)
        {
            List<KeyValuePair<Mood?, string>> l = new List<KeyValuePair<Mood?, string>>();
            Mood? now = null;
            int at = 0;
            Match odd = Loose.Match(text ?? "");
            if (odd.Success && !Mark.IsMatch(odd.Value)) { now = Mood.Smug; text = text.Substring(odd.Length); }
            foreach (Match m in Mark.Matches(text ?? ""))
            {
                if (m.Index > at && text.Substring(at, m.Index - at).Trim().Length > 0) l.Add(new KeyValuePair<Mood?, string>(now, text.Substring(at, m.Index - at)));
                now = Of(m.Groups[1].Value);
                at = m.Index + m.Length;
            }
            if (text != null && at < text.Length) l.Add(new KeyValuePair<Mood?, string>(now, text.Substring(at)));
            return l;
        }

        public static Mood Greeting(DateTime now, DateTime seen, double lastRun, bool failed, Random dice, Mood before)
        {
            TimeSpan away = now - seen;
            if (seen > DateTime.MinValue && away.TotalDays >= 3) return Mood.Surprised;
            if (failed && away.TotalHours < 6) return Mood.Sorry;
            if (lastRun >= Long && away.TotalHours < 12 && before != Mood.Cool) return Mood.Cool;
            if (now.Hour >= 5 && now.Hour < 10 && away.TotalHours > 4) return Mood.Yawn;
            Mood[] all = now.Hour >= 23 || now.Hour < 5 ? new[] { Mood.Bored, Mood.Yawn, Mood.Smug, Mood.Wink } : new[] { Mood.Smug, Mood.Wink, Mood.Curious, Mood.Tongue, Mood.Happy, Mood.Bored, Mood.Cool };
            Mood m = all[dice.Next(all.Length)];
            return m == before ? all[(Array.IndexOf(all, m) + 1) % all.Length] : m;
        }

        public const double Long = 480;
    }

    sealed class CatLife
    {
        struct Beat
        {
            public int Ms;
            public Pose Pose;
        }

        readonly Queue<Beat> script = new Queue<Beat>();
        readonly Random dice = new Random();
        public Mood Rest = Mood.Smug;
        int until, blink, sign, poked, pokes, dx;
        bool asleep, holding, started;
        Pose now;

        public Pose Pose { get { return now; } }

        static int Clock { get { return Environment.TickCount & int.MaxValue; } }

        void Add(int ms, Pose p) { script.Enqueue(new Beat { Ms = ms, Pose = p }); }

        void Add(int ms, Mood m) { Add(ms, new Pose(m, dx)); }

        void Shut(Mood m) { Pose p = new Pose(m, dx) { Shut = true }; Add(110, p); }

        void Begin()
        {
            script.Clear();
            until = 0;
            asleep = false;
            sign = Clock;
        }

        public void Greet(Mood m)
        {
            Begin();
            Rest = Mood.Smug;
            started = true;
            if (m == Mood.Yawn) { for (int i = 0; i < 3; i++) Add(520, new Pose(Mood.Asleep) { Beat = i + 1 }); Add(260, Mood.Bored); Add(900, Mood.Yawn); Shut(Mood.Bored); Add(1600, Mood.Bored); }
            else if (m == Mood.Cool) { for (int d = 18; d > 0; d -= 2) Add(70, new Pose(Mood.Cool) { Drop = d }); Add(6000, Mood.Cool); }
            else if (m == Mood.Wink) { Add(900, Mood.Smug); Add(700, Mood.Wink); }
            else if (m != Mood.Smug) { Add(420, Mood.Smug); Shut(Mood.Smug); Add(m == Mood.Surprised ? 1500 : 5200, m); }
            if (m != Mood.Cool && m != Mood.Wink) Shut(Mood.Smug);
        }

        public bool Started { get { return started; } }

        public void Forget() { started = false; script.Clear(); asleep = holding = false; dx = 0; }

        public void Show(Mood m, int ms)
        {
            if (holding || m == Mood.Open) return;
            if (asleep) { Wake(); return; }
            if (script.Count > 0 && now.Mood == m) { sign = Clock; return; }
            Begin();
            Add(ms, m);
            Shut(Rest);
        }

        void Wake()
        {
            Begin();
            Add(420, Mood.Surprised);
            Shut(Mood.Surprised);
            Add(260, Mood.Open);
            Shut(Rest);
        }

        public void Sign()
        {
            sign = Clock;
            if (asleep) Wake();
        }

        public void Look(int to)
        {
            Sign();
            dx = to;
        }

        public void Hold(bool on)
        {
            if (holding == on) return;
            Begin();
            holding = on;
            if (!on) { Add(1500, Mood.Happy); Shut(Mood.Smug); }
        }

        public void Poke()
        {
            int t = Clock;
            pokes = t - poked < 4000 ? pokes + 1 : 0;
            poked = t;
            Mood[] turns = { Mood.Surprised, Mood.Bored, Mood.Laugh, Mood.Tongue, Mood.Scolded, Mood.Love };
            Begin();
            Shut(Rest);
            Add(1300, turns[pokes % turns.Length]);
            Shut(Rest);
        }

        public bool Step(bool typing)
        {
            int t = Clock;
            Pose was = now;
            if (holding) { now = new Pose(Mood.Surprised); return !now.Same(was); }
            if (script.Count > 0)
            {
                Beat b = script.Peek();
                if (until == 0) until = t + b.Ms;
                while (t >= until)
                {
                    script.Dequeue();
                    if (script.Count == 0) { until = 0; blink = t + 1800 + dice.Next(2600); break; }
                    b = script.Peek();
                    until += b.Ms;
                    if (until < t - 400) until = t + b.Ms;
                }
                if (script.Count > 0)
                {
                    now = b.Pose;
                    if (now.Mood != Mood.Asleep) now.Dx = dx;
                    return !now.Same(was);
                }
            }
            if (!asleep && t - sign > 90000) asleep = true;
            if (asleep)
            {
                int beat = (t - sign) / 700 % 4;
                now = new Pose(Mood.Asleep) { Beat = beat };
                return !now.Same(was);
            }
            if (t > blink + 130) blink = t + 2200 + dice.Next(3600);
            now = new Pose(typing && t - sign < 1600 ? Mood.Bored : Rest, dx) { Shut = t >= blink, Twitch = (t + 900) / 160 % 57 == 0 };
            return !now.Same(was);
        }
    }

    sealed class CatView : Control
    {
        readonly CatLife life = new CatLife();
        readonly Timer clock = new Timer { Interval = 60 };
        readonly Theme th;
        Point pointer;

        public CatView(Theme t, Color ground, Mood rest)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.Graphic;
            th = t;
            BackColor = ground;
            Size = new Size(UI.S(96), UI.S(96));
            life.Rest = rest;
            clock.Tick += delegate { Beat(); };
        }

        public Mood Rest { set { if (life.Rest == value) return; life.Rest = value; Invalidate(); } }

        protected override void Dispose(bool disposing) { if (disposing) clock.Dispose(); base.Dispose(disposing); }

        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); clock.Enabled = Visible && Native.Animations; }

        void Beat()
        {
            Point p = Cursor.Position;
            Form f = FindForm();
            if (p != pointer && f != null && f.Bounds.Contains(p))
            {
                pointer = p;
                int x = PointToClient(p).X - Width / 2;
                life.Look(Math.Abs(x) < UI.S(50) ? 0 : Math.Abs(x) < UI.S(260) ? Math.Sign(x) : 2 * Math.Sign(x));
            }
            if (life.Step(false)) Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); life.Poke(); }

        protected override void OnPaint(PaintEventArgs e) { Cat.Draw(e.Graphics, ClientRectangle, th, clock.Enabled ? life.Pose : new Pose(life.Rest)); }
    }
}
