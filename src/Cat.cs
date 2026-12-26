using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    enum Mood { Smug, Open, Curious, Focused, Waiting, Happy, Laugh, Sorry, Scolded, Surprised, Bored, Asleep, Love, Tongue, Cool, Wink, Yawn, Reading, Mad }

    struct Pose
    {
        public Mood Mood;
        public int Dx, Mouth, Drop, Beat;
        public bool Shut, Twitch;

        public Pose(Mood m) : this() { Mood = m; }
        public Pose(Mood m, int dx) : this() { Mood = m; Dx = dx; }

        public bool Same(Pose o) { return Mood == o.Mood && Dx == o.Dx && Mouth == o.Mouth && Drop == o.Drop && Beat == o.Beat && Shut == o.Shut && Twitch == o.Twitch; }
        public int Key { get { return (int)Mood + 32 * (Dx + 2) + 160 * Mouth + 480 * Beat + 1920 * (Shut ? 1 : 0) + 3840 * (Twitch ? 1 : 0) + 7680 * Drop; } }
    }

    static class Cat
    {
        sealed class Grid
        {
            public int Side, Left, Right, EyeY, Wide, Half, End, Shine, NoseX, NoseY, MouthX, MouthY, GlassX, GlassY, SleepX, EarY, EarEnd, EarX;
            public string[] Up, Flat, Nose, Glasses, Sleep;
            public Dictionary<string, string[]> Eyes, Mouths;
        }

        struct Act
        {
            public string Left, Right, Mouth;
            public bool Flat, Blinks, Glasses, Sleeps;
        }

        static Act Plays(Mood m)
        {
            switch (m)
            {
                case Mood.Open: return new Act { Left = "open", Mouth = "cat", Blinks = true };
                case Mood.Curious: return new Act { Left = "big", Mouth = "cat", Blinks = true };
                case Mood.Focused: return new Act { Left = "smug", Mouth = "cat", Blinks = true };
                case Mood.Mad: return new Act { Left = "mean", Mouth = "flat", Blinks = true };
                case Mood.Waiting: return new Act { Left = "smug", Right = "low", Mouth = "flat", Blinks = true };
                case Mood.Happy: return new Act { Left = "joy", Mouth = "smile" };
                case Mood.Laugh: return new Act { Left = "cross", Mouth = "wide" };
                case Mood.Sorry: return new Act { Left = "sad", Mouth = "frown", Flat = true, Blinks = true };
                case Mood.Scolded: return new Act { Left = "big", Mouth = "flat", Flat = true, Blinks = true };
                case Mood.Surprised: return new Act { Left = "big", Mouth = "oh", Blinks = true };
                case Mood.Bored: return new Act { Left = "low", Mouth = "flat", Blinks = true };
                case Mood.Asleep: return new Act { Left = "nap", Mouth = "cat", Sleeps = true };
                case Mood.Love: return new Act { Left = "heart", Mouth = "smile" };
                case Mood.Tongue: return new Act { Left = "open", Mouth = "blep", Blinks = true };
                case Mood.Cool: return new Act { Left = "smug", Mouth = "smirk", Glasses = true };
                case Mood.Wink: return new Act { Left = "smug", Right = "joy", Mouth = "smirk" };
                case Mood.Reading: return new Act { Left = "low", Mouth = "cat", Blinks = true };
                case Mood.Yawn: return new Act { Left = "shut", Mouth = "wide" };
                default: return new Act { Left = "smug", Mouth = "smirk", Blinks = true };
            }
        }

        static readonly string[] BigUp =
        {
            "................................",
            "................................",
            "................................",
            "....KK....................KK....",
            "....KKK..................KKK....",
            "....KWKK................KKWK....",
            "....KWWKK..............KKWWK....",
            "....KWPWKK............KKWPWK....",
            "....KWPPWKK..........KKWPPWK....",
            "....KWPPPWKKKKKKKKKKKKWPPPWK....",
            "....KWPPPPWWWWWWWWWWWWPPPPWK....",
            "....KWPPWWWWWWWWWWWWWWWWPPWK....",
            "....KWWWWWWWWWWWWWWWWWWWWWWK....",
            "...KKWWWWWWWWWWWWWWWWWWWWWWKK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "KK.KWWWWWWWWWWWWWWWWWWWWWWWWK.KK",
            "..KKWWWWWWWWWWWWWWWWWWWWWWWWKK..",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "..KKKWWWWWWWWWWWWWWWWWWWWWWKKK..",
            "KK..KWWWWWWWWWWWWWWWWWWWWWWK..KK",
            "....KKWWWWWWWWWWWWWWWWWWWWKK....",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            "......KKKWWWWWWWWWWWWWWKKK......",
            "........KKKKKKKKKKKKKKKK........",
            "................................",
            "................................"
        };

        static readonly string[] BigFlat =
        {
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "KKKK........................KKKK",
            "KWWWKKK...KKKKKKKKKKKK...KKKWWWK",
            ".KWPPWWKKKWWWWWWWWWWWWKKKWWPPWK.",
            "..KWPPPPWWWWWWWWWWWWWWWWPPPPWK..",
            "...KWPPWWWWWWWWWWWWWWWWWWPPWK...",
            "...KKWWWWWWWWWWWWWWWWWWWWWWKK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "KK.KWWWWWWWWWWWWWWWWWWWWWWWWK.KK",
            "..KKWWWWWWWWWWWWWWWWWWWWWWWWKK..",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "...KWWWWWWWWWWWWWWWWWWWWWWWWK...",
            "..KKKWWWWWWWWWWWWWWWWWWWWWWKKK..",
            "KK..KWWWWWWWWWWWWWWWWWWWWWWK..KK",
            "....KKWWWWWWWWWWWWWWWWWWWWKK....",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            "......KKKWWWWWWWWWWWWWWKKK......",
            "........KKKKKKKKKKKKKKKK........",
            "................................",
            "................................"
        };

        static readonly string[] MidUp =
        {
            "........................",
            "..KK................KK..",
            "..KKK..............KKK..",
            "..KWKK............KKWK..",
            "..KPWKK..........KKWPK..",
            "..KPPWKK........KKWPPK..",
            "..KPPPWKKKKKKKKKKWPPPK..",
            "..KPPWWWWWWWWWWWWWWPPK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "KKKWWWWWWWWWWWWWWWWWWKKK",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "KKKWWWWWWWWWWWWWWWWWWKKK",
            "..KKWWWWWWWWWWWWWWWWKK..",
            "...KKWWWWWWWWWWWWWWKK...",
            "....KKKWWWWWWWWWWKKK....",
            "......KKKKKKKKKKKK......",
            "........................",
            "........................"
        };

        static readonly string[] MidFlat =
        {
            "........................",
            "........................",
            "........................",
            "........................",
            "........................",
            "KKK..................KKK",
            "KWWKK..KKKKKKKKKK..KKWWK",
            ".KPPWKKWWWWWWWWWWKKWPPK.",
            "..KPPWWWWWWWWWWWWWWPPK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "KKKWWWWWWWWWWWWWWWWWWKKK",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "..KWWWWWWWWWWWWWWWWWWK..",
            "KKKWWWWWWWWWWWWWWWWWWKKK",
            "..KKWWWWWWWWWWWWWWWWKK..",
            "...KKWWWWWWWWWWWWWWKK...",
            "....KKKWWWWWWWWWWKKK....",
            "......KKKKKKKKKKKK......",
            "........................",
            "........................"
        };

        static readonly Dictionary<string, string[]> BigEyes = new Dictionary<string, string[]>
        {
            { "big", new[] { ".GGGG.", "GMMMMG", "MWWMMM", "MWWMMM", "MMMMLM", "GMMMMG", ".GGGG." } },
            { "shut", new[] { "......", "......", "......", "......", "MMMMMM", "......", "......" } },
            { "nap", new[] { "......", "......", "......", "......", "M....M", "MMMMMM", ".MMMM." } },
            { "joy", new[] { "......", "......", ".MMMM.", "MMMMMM", "M....M", "......", "......" } },
            { "cross", new[] { "......", "MM....", "MMMM..", "..MMMM", "MMMM..", "MM....", "......" } },
            { "cross2", new[] { "......", "....MM", "..MMMM", "MMMM..", "..MMMM", "....MM", "......" } },
            { "mean", new[] { "......", "MM....", "MMMM..", "GLMMMM", "GGMMGG", ".GGGG.", "......" } },
            { "mean2", new[] { "......", "....MM", "..MMMM", "MMMMLG", "GGMMGG", ".GGGG.", "......" } },
            { "sad", new[] { "......", "....MM", "..MMMM", "MMMMGG", "GLMMGG", "GGMMGG", ".GGGG." } },
            { "sad2", new[] { "......", "MM....", "MMMM..", "GGMMMM", "GLMMGG", "GGMMGG", ".GGGG." } },
            { "heart", new[] { "......", "HH..HH", "HHHHHH", "HHHHHH", ".HHHH.", "..HH..", "......" } },
            { "heart2", new[] { "......", "HH..HH", "HHHHHH", "HHHHHH", ".HHHH.", "..HH..", "......" } }
        };

        static readonly Dictionary<string, string[]> MidEyes = new Dictionary<string, string[]>
        {
            { "big", new[] { ".GGG.", "GMMMG", "MWMMM", "MMMMM", ".GMG." } },
            { "shut", new[] { ".....", ".....", ".....", "MMMMM", "....." } },
            { "nap", new[] { ".....", ".....", ".....", "M...M", "MMMMM" } },
            { "joy", new[] { ".....", ".MMM.", "MMMMM", "M...M", "....." } },
            { "cross", new[] { "MM...", ".MMM.", "...MM", ".MMM.", "MM..." } },
            { "cross2", new[] { "...MM", ".MMM.", "MM...", ".MMM.", "...MM" } },
            { "mean", new[] { "MM...", "MMMM.", "LGMMM", "GGMMG", ".GGG." } },
            { "mean2", new[] { "...MM", ".MMMM", "MMMLG", "GMMGG", ".GGG." } },
            { "sad", new[] { "...MM", ".MMMM", "MMMMG", "LGMMG", ".GGG." } },
            { "sad2", new[] { "MM...", "MMMM.", "GMMMM", "LGMMG", ".GGG." } },
            { "heart", new[] { ".....", "HH.HH", "HHHHH", ".HHH.", "..H.." } },
            { "heart2", new[] { ".....", "HH.HH", "HHHHH", ".HHH.", "..H.." } }
        };

        static readonly Dictionary<string, string[]> BigMouths = new Dictionary<string, string[]>
        {
            { "smirk", new[] { ".......M", "...MM..M", "MMM..MM." } },
            { "cat", new[] { "M..MM..M", ".MM..MM." } },
            { "flat", new[] { "...MM...", ".MMMMMM." } },
            { "frown", new[] { "...MM...", ".MM..MM.", "M......M" } },
            { "smile", new[] { "M..MM..M", "MMMMMMMM", ".MPPPPM.", "..MMMM.." } },
            { "grin", new[] { "M..MM..M", "MWWWWWWM", ".MMMMMM." } },
            { "oh", new[] { "...MM...", "..MPPM..", "...MM..." } },
            { "say", new[] { "M..MM..M", ".MMMMMM.", "..MPPM..", "...MM..." } },
            { "wide", new[] { "M..MM..M", "MMMMMMMM", "MPPPPPPM", ".MPPPPM.", "..MMMM.." } },
            { "blep", new[] { "M..MM..M", ".MMPPMM.", "...PP..." } }
        };

        static readonly Dictionary<string, string[]> MidMouths = new Dictionary<string, string[]>
        {
            { "smirk", new[] { ".....M", "..MM.M", "MM..M." } },
            { "cat", new[] { "M.MM.M", ".M..M." } },
            { "flat", new[] { "..MM..", ".MMMM." } },
            { "frown", new[] { "..MM..", ".M..M.", "M....M" } },
            { "smile", new[] { "M.MM.M", "MMPPMM", ".MMMM." } },
            { "grin", new[] { "M.MM.M", "MWWWWM", ".MMMM." } },
            { "oh", new[] { "..MM..", ".MPPM.", "..MM.." } },
            { "say", new[] { "M.MM.M", ".MPPM.", "..MM.." } },
            { "wide", new[] { "M.MM.M", "MMMMMM", "MPPPPM", ".MMMM." } },
            { "blep", new[] { "M.MM.M", ".MPPM.", "..PP.." } }
        };

        static readonly Dictionary<int, string> Sprites = new Dictionary<int, string>
        {
            { 16, "2K12.2K/3K10.3K/KP2K8.2KPK/K2PW8KW2PK/KP12WPK/K14WK/K14WK/K14WK/KW4M4W4MWK/KWL2MG4WL2MGWK/K2W2G6W2G2WK/K6W2PWM4WK/K6W2MWM4WK/2K3W2M2WM4W2K/.3K8W3K./3.10K3." },
            { 20, "2K16.2K/3K14.3K/KW2K12.2KWK/KPW2K10.2KWPK/K2PW12KW2PK/K2P14W2PK/KP16WPK/K18WK/K18WK/K18WK/K2W5M4W5M2WK/K2WLG2MG4WLG2MG2WK/K3W3G6W3G3WK/K18WK/K8W2PWM6WK/K8W2MWM6WK/2K5W2M2WM6W2K/.2K14W2K./2.3K10W3K2./4.12K4." }
        };

        static readonly Grid Big = new Grid
        {
            Side = 32, Left = 7, Right = 19, EyeY = 15, Wide = 6, Half = 2, End = 5, Shine = 1, NoseX = 14, NoseY = 22, MouthX = 12, MouthY = 24, GlassX = 4, GlassY = 16, SleepX = 17, EarY = 3, EarEnd = 8, EarX = 21,
            Up = BigUp, Flat = BigFlat, Eyes = BigEyes, Mouths = BigMouths, Nose = new[] { "PPPP", ".PP." },
            Glasses = new[] { "MMMMMMMMMMMMMMMMMMMMMMMM", ".MWWMMMMMM...MWWMMMMMM..", ".MMWWMMMMM...MMWWMMMMM..", "..MMWWMMM.....MMWWMMM...", "...MMMMM.......MMMMM...." },
            Sleep = new[] { "KKKK", "..K.", ".K..", "KKKK" }
        };

        static readonly Grid Mid = new Grid
        {
            Side = 24, Left = 5, Right = 14, EyeY = 10, Wide = 5, Half = 2, End = 4, Shine = 0, NoseX = 11, NoseY = 16, MouthX = 9, MouthY = 17, GlassX = 3, GlassY = 11, SleepX = 13, EarY = 1, EarEnd = 5, EarX = 16,
            Up = MidUp, Flat = MidFlat, Eyes = MidEyes, Mouths = MidMouths, Nose = new[] { "PP" },
            Glasses = new[] { "MMMMMMMMMMMMMMMMMM", ".MWWMMM...MWWMMM..", ".MMWWMM...MMWWMM..", "..MMMM.....MMMM..." },
            Sleep = new[] { "KKK", "..K", ".K.", "KKK" }
        };

        static string[] Look(Grid z, int lid, int dx)
        {
            int w = z.Wide, high = z.End + (lid < 0 && z == Big ? 2 : 1), top = lid + 1;
            char[][] a = new char[high][];
            for (int y = 0; y < high; y++)
            {
                bool edge = y == high - 1 || lid < 0 && y == 0;
                a[y] = new string(y < lid ? '.' : y == lid ? 'M' : 'G', w).ToCharArray();
                if (edge && y > lid) a[y][0] = a[y][w - 1] = '.';
            }
            int from = lid < 0 ? 1 : top, shine = dx > -1 ? z.Shine : 4;
            bool thin = from == high - 1;
            if (thin) a[from] = new string('G', w).ToCharArray();
            for (int y = from; y < (thin ? high : high - 1); y++)
                for (int x = 2 + dx; x <= 3 + dx; x++) if (x >= 0 && x < w) a[y][x] = 'M';
            if (!thin) a[from][shine] = 'L';
            if (lid < 0 && z == Big) a[from + 1][shine] = 'L';
            return Array.ConvertAll(a, delegate(char[] r) { return new string(r); });
        }

        static string[] Eye(Grid z, string name, int dx, bool right)
        {
            if (name == "smug") return Look(z, z.Half, dx);
            if (name == "low") return Look(z, z.Half + 1, dx);
            if (name == "open") return Look(z, -1, dx);
            string[] e;
            return right && z.Eyes.TryGetValue(name + "2", out e) ? e : z.Eyes[name];
        }

        static void Put(char[][] g, int x, int y, string[] art)
        {
            for (int j = 0; j < art.Length; j++)
                for (int i = 0; i < art[j].Length; i++)
                    if (art[j][i] != '.' && y + j >= 0 && y + j < g.Length && x + i >= 0 && x + i < g.Length) g[y + j][x + i] = art[j][i];
        }

        static char[][] Draw(Grid z, Pose p)
        {
            Act act = Plays(p.Mood);
            char[][] g = Array.ConvertAll(act.Flat ? z.Flat : z.Up, delegate(string r) { return r.ToCharArray(); });
            if (p.Twitch && !act.Flat)
                for (int y = z.EarEnd; y >= z.EarY; y--)
                    for (int x = z.EarX; x < z.Side; x++) g[y][x] = y == z.EarY ? '.' : g[y - 1][x];
            int dx = z == Mid ? Math.Max(-1, Math.Min(1, p.Dx)) : p.Dx;
            bool shut = p.Shut && act.Blinks;
            Put(g, z.Left, z.EyeY, Eye(z, shut ? "shut" : act.Left, dx, false));
            Put(g, z.Right, z.EyeY, Eye(z, shut ? "shut" : act.Right ?? act.Left, dx, true));
            Put(g, z.NoseX, z.NoseY, z.Nose);
            string mouth = p.Mouth == 0 ? act.Mouth : p.Mouth == 1 ? "say" : "wide";
            Put(g, z.MouthX, z.MouthY - (mouth == "smirk" ? 1 : 0), z.Mouths[mouth]);
            if (act.Glasses) Put(g, z.GlassX, z.GlassY - p.Drop, z.Glasses);
            if (act.Sleeps && p.Beat > 0) Put(g, z.SleepX - (p.Beat == 1 ? 3 : p.Beat == 2 ? 1 : 0), p.Beat == 1 ? 4 : p.Beat == 2 ? 2 : 0, z.Sleep);
            return g;
        }

        static Color Shade(char c, Theme th)
        {
            if (th.HighContrast) return c == 'W' || c == 'P' ? th.Back : th.Fore;
            switch (c)
            {
                case 'K': return th.Dark ? Color.FromArgb(0x9A, 0xA9, 0xBA) : Color.FromArgb(0x14, 0x17, 0x1A);
                case 'W': return Color.White;
                case 'G': return Color.FromArgb(0x16, 0xA3, 0x4A);
                case 'L': return Color.FromArgb(0x4A, 0xDE, 0x80);
                case 'P': return Color.FromArgb(0xF4, 0x8F, 0xA2);
                case 'H': return Color.FromArgb(0xE5, 0x48, 0x6B);
                default: return Color.FromArgb(0x14, 0x17, 0x1A);
            }
        }

        static void Paint(Graphics g, char[][] rows, int x0, int y0, int u, Theme th)
        {
            SmoothingMode sm = g.SmoothingMode;
            PixelOffsetMode pm = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Dictionary<char, SolidBrush> brushes = new Dictionary<char, SolidBrush>();
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; )
                {
                    char c = rows[y][x];
                    int run = x;
                    while (x < rows[y].Length && rows[y][x] == c) x++;
                    if (c == '.') continue;
                    SolidBrush b;
                    if (!brushes.TryGetValue(c, out b)) brushes[c] = b = new SolidBrush(Shade(c, th));
                    g.FillRectangle(b, x0 + run * u, y0 + y * u, (x - run) * u, u);
                }
            foreach (SolidBrush b in brushes.Values) b.Dispose();
            g.SmoothingMode = sm;
            g.PixelOffsetMode = pm;
        }

        public static void Draw(Graphics g, Rectangle r, Theme th, Mood m) { Draw(g, r, th, new Pose(m)); }

        public static void Draw(Graphics g, Rectangle r, Theme th, Pose p)
        {
            int s = Math.Min(r.Width, r.Height), room = s * 108 / 100, ub = room / 32, um = room / 24;
            Grid z = 32 * ub >= 24 * um || 32 * ub * 5 >= s * 4 ? Big : Mid;
            int u = Math.Max(1, z == Big ? ub : um), side = z.Side * u;
            Paint(g, Draw(z, p), r.X + (r.Width - side) / 2, r.Y + (r.Height - side) / 2, u, th);
        }

        static char[][] Grow(char[][] g, int[] cols, int[] rows)
        {
            List<char[]> l = new List<char[]>();
            for (int y = 0; y < g.Length; y++)
            {
                StringBuilder sb = new StringBuilder();
                for (int x = 0; x < g[y].Length; x++) sb.Append(g[y][x], Array.IndexOf(cols, x) >= 0 ? 2 : 1);
                l.Add(sb.ToString().ToCharArray());
                if (Array.IndexOf(rows, y) >= 0) l.Add(sb.ToString().ToCharArray());
            }
            return l.ToArray();
        }

        static readonly int[] Cut = { 16, 20, 24, 30, 32, 36, 40 };

        static char[][] Sprite(int s, Mood m)
        {
            if (s < 24)
                return Array.ConvertAll(Sprites[s].Split('/'), delegate(string row)
                {
                    StringBuilder sb = new StringBuilder();
                    int n = 0;
                    foreach (char c in row)
                    {
                        if (c >= '0' && c <= '9') { n = n * 10 + c - '0'; continue; }
                        sb.Append(c, Math.Max(1, n));
                        n = 0;
                    }
                    return sb.ToString().ToCharArray();
                });
            char[][] g = Draw(s == 24 ? Mid : Big, new Pose(m));
            if (s == 30) return Array.ConvertAll(new List<char[]>(g).GetRange(1, 30).ToArray(), delegate(char[] r) { return new string(r, 1, 30).ToCharArray(); });
            return s == 36 ? Grow(g, new[] { 9, 13, 18, 22 }, new[] { 6, 12, 19, 27 }) : s == 40 ? Grow(g, new[] { 5, 9, 11, 15, 16, 20, 22, 26 }, new[] { 5, 7, 11, 14, 19, 22, 26, 28 }) : g;
        }

        public static string Url(Pose p, Theme th)
        {
            using (Bitmap b = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
            {
                using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.Transparent); Draw(g, new Rectangle(0, 0, 32, 32), th, p); }
                b.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
            }
        }

        static readonly Dictionary<int, Icon> icons = new Dictionary<int, Icon>();

        public static Icon Icon(int size, Mood m)
        {
            lock (icons)
            {
                Icon ic;
                int key = size * 32 + (size < 24 ? 0 : (int)m);
                if (icons.TryGetValue(key, out ic)) return ic;
                byte[] image = Image(size, m);
                using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
                {
                    System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms);
                    w.Write((short)0);
                    w.Write((short)1);
                    w.Write((short)1);
                    w.Write((byte)size);
                    w.Write((byte)size);
                    w.Write((short)0);
                    w.Write((short)1);
                    w.Write((short)32);
                    w.Write(image.Length);
                    w.Write(22);
                    w.Write(image);
                    w.Flush();
                    ms.Position = 0;
                    return icons[key] = new Icon(ms);
                }
            }
        }

        static byte[] Image(int s, Mood m)
        {
            int best = Cut[0];
            foreach (int k in Cut) if (k <= s && (k * (s / k) > best * (s / best) || k * (s / k) == best * (s / best) && Math.Abs(k - 32) < Math.Abs(best - 32))) best = k;
            using (Bitmap bm = new Bitmap(s, s, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bm))
                {
                    int u = Math.Max(1, s / best), off = (s - best * u) / 2;
                    g.Clear(Color.Transparent);
                    Paint(g, Sprite(best, m), off, off, u, Theme.DarkTheme(Theme.Brand(true)));
                }
                int maskRow = (s + 31) / 32 * 4;
                using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
                {
                    System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms);
                    w.Write(40);
                    w.Write(s);
                    w.Write(s * 2);
                    w.Write((short)1);
                    w.Write((short)32);
                    w.Write(0);
                    w.Write(s * s * 4 + maskRow * s);
                    for (int i = 0; i < 4; i++) w.Write(0);
                    for (int y = s - 1; y >= 0; y--)
                        for (int x = 0; x < s; x++)
                        {
                            Color c = bm.GetPixel(x, y);
                            w.Write(c.B);
                            w.Write(c.G);
                            w.Write(c.R);
                            w.Write(c.A);
                        }
                    for (int y = s - 1; y >= 0; y--)
                    {
                        byte[] row = new byte[maskRow];
                        for (int x = 0; x < s; x++) if (bm.GetPixel(x, y).A == 0) row[x >> 3] |= (byte)(0x80 >> (x & 7));
                        w.Write(row);
                    }
                    w.Flush();
                    return ms.ToArray();
                }
            }
        }
    }
}
