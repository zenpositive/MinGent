using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class Sign
    {
        public string Name, Path;
        public string[] Tags;
        public double X, Y, W, H;

        public string Svg(double at, double size, string fill)
        {
            double s = size / Math.Max(W, H);
            return "<path transform='translate(" + N(at - (X + W / 2) * s) + " " + N(at - (Y + H / 2) * s) + ") scale(" + s.ToString("0.####", CultureInfo.InvariantCulture) + ")' d='" + Path + "' fill='" + fill + "'/>";
        }

        static string N(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        public Dictionary<string, object> Json { get { return MinGent.Json.O("d", Path, "x", X, "y", Y, "w", W, "h", H); } }
    }

    static class Signs
    {
        static List<Sign> all;
        static readonly object gate = new object();

        static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>
        {
            { "table", "clipboard-text" }, { "people", "users-three" }, { "list", "tray" }, { "record", "receipt" }, { "form", "note-pencil" }, { "settings", "gear-six" }, { "signin", "key" }, { "plan", "credit-card" },
            { "dashboard", "chart-line-up" }, { "board", "kanban" }, { "calendar", "calendar" }, { "steps", "path" }, { "chat", "chat" }, { "focus", "hourglass-medium" }, { "tool", "calculator" }, { "editor", "pencil-ruler" }, { "control", "hard-drives" }
        };

        const string Trades = "lock-key:locksmith lock password vault security;gift:gift present;bicycle:bike cycling cyclist;mountains:climbing climb climber boulder bouldering hike hiking alpine ski skiing slope lift;camera:photographer photography photo photograph wedding;heartbeat:physio physiotherapy massage therapy therapist rehabilitation cardio;music-notes:choir singing sing concert band orchestra song music festival;tooth:dentist dental;stethoscope:doctor clinic medical nurse patient health;scales:lawyer legal law attorney court;receipt:accountant accounting tax invoice expense bookkeeping billing;wrench:plumber plumbing mechanic repair workshop maintenance;lightning:electrician electric energy power electricity;broom:cleaner cleaning housekeeping;flower-tulip:florist bouquet flower;shovel:gardener gardening garden landscaping;scissors:barber hairdresser hair haircut salon;fork-knife:restaurant dinner lunch food bistro kitchen meal;coffee:cafe espresso kahvila;beer-stein:bar pub brewery;bed:hotel hostel guesthouse cabin room sleep;graduation-cap:school course teacher teaching lesson student education tutor;barbell:gym fitness workout training strength;person-simple-tai-chi:yoga pilates meditation;bank:museum gallery government;books:library reading bookshop;mask-happy:theatre theater drama play;film-slate:cinema movie film;hammer:carpenter carpentry builder construction joiner;paint-roller:painter painting decorator;car:garage vehicle driving;tractor:farm farming agriculture;wine:winery vineyard;bread:bakery baker dough loaf pastry;cake:birthday confectionery;needle:tailor sewing alteration;yarn:knitting knit wool;suitcase-rolling:travel trip holiday vacation tour;truck:moving removal delivery logistics transport freight;house-line:realestate estate rental apartment property;umbrella:insurance;hand-heart:charity donation volunteer;baby-carriage:kindergarten daycare childcare nursery;paw-print:vet veterinary pet animal;horse:riding stable equestrian;swimming-pool:swimming pool swim;thermometer-hot:sauna;sailboat:sailing sail yacht regatta;anchor:harbour harbor marina port berth;sun-horizon:weather forecast;chef-hat:recipe cooking cook chef;piggy-bank:budget saving savings;package:inventory stock parcel shipping product;warehouse:storage;ticket:ticket event booking admission;clipboard-text:task todo checklist;timer:timer stopwatch pomodoro;hourglass-medium:countdown deadline;microphone:podcast recording voice;broadcast:radio station broadcast;newspaper:news magazine journal;chart-line-up:analytics statistics sales metric figure;coins:loan interest finance currency money;fish:fishing aquarium;tree-evergreen:forest nature christmas;plant:plant houseplant seedling;church:church parish;shopping-bag:boutique fashion clothing;storefront:store market marketplace;users-three:member staff team club;calendar:schedule appointment timetable;airplane:flight airport pilot;train:railway rail;bus:coach;rocket-launch:startup launch space;puzzle-piece:puzzle toy;game-controller:game gaming;soccer-ball:football soccer;tennis-ball:tennis padel;first-aid-kit:pharmacy;eyeglasses:optician glasses;shirt-folded:laundry;translate:translation language;robot:ai agent assistant;envelope:email newsletter mail;key:login signin access";

        static List<Sign> All()
        {
            lock (gate)
            {
                if (all != null) return all;
                List<Sign> l = new List<Sign>();
                try
                {
                    using (Stream s = typeof(Signs).Assembly.GetManifestResourceStream("design.signs"))
                    using (StreamReader r = new StreamReader(new DeflateStream(s, CompressionMode.Decompress), Encoding.UTF8))
                    {
                        string line;
                        while ((line = r.ReadLine()) != null)
                        {
                            string[] p = line.Split('|'), b = p[2].Split(' ');
                            l.Add(new Sign { Name = p[0], Tags = p[1].Split(','), X = V(b[0]), Y = V(b[1]), W = V(b[2]), H = V(b[3]), Path = p[3] });
                        }
                    }
                }
                catch (Exception) { }
                return all = l;
            }
        }

        static double V(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        static string One(string w) { return w.Length > 4 && w.EndsWith("ies", StringComparison.Ordinal) ? w.Substring(0, w.Length - 3) + "y" : w.Length > 3 && w.EndsWith("s", StringComparison.Ordinal) && !w.EndsWith("ss", StringComparison.Ordinal) ? w.Substring(0, w.Length - 1) : w; }

        static int Fits(Sign s, string phrase, List<string> words, bool strict)
        {
            string[] parts = s.Name.Split('-');
            if (s.Name == phrase.Replace(' ', '-') || One(s.Name) == One(phrase.Replace(' ', '-'))) return 200;
            int best = 0;
            for (int i = 0; i < words.Count; i++)
            {
                string w = words[i];
                int here = parts.Length == 1 && One(parts[0]) == w ? 120 : One(parts[0]) == w ? 90 : Array.Exists(parts, delegate(string p) { return One(p) == w; }) ? 70 : 0;
                if (here == 0 && !strict && Array.Exists(s.Tags, delegate(string t) { return One(t) == w; })) here = 50;
                if (here > 0) best = Math.Max(best, here - i * 2);
            }
            return best;
        }

        static Sign Find(string text, bool strict)
        {
            string phrase = Regex.Replace((text ?? "").ToLowerInvariant(), "[^a-z ]+", " ").Trim();
            if (phrase.Length == 0) return null;
            List<string> words = new List<string>();
            foreach (string w in phrase.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (w.Length > 2 && !Regex.IsMatch(w, "^(the|and|for|with|from|our|your|new|all|now|add|day|days|left|site|web|page|home|app|panel|admin|menu|shop|company|service|services|studio|house|one|two|top|open|free|good|best|list|table|people|user|users|code|person|hand|play|power|key|star|note|record|book|sign)$")) words.Add(One(w));
            if (words.Count == 0 && !strict) words.Add(One(phrase));
            Sign exact = All().Find(delegate(Sign s) { return One(s.Name) == One(phrase.Replace(' ', '-')); });
            if (exact != null) return exact;
            foreach (string w in words)
                foreach (string t in Trades.Split(';'))
                    if (Array.IndexOf(t.Substring(t.IndexOf(':') + 1).Split(' '), w) >= 0) return All().Find(delegate(Sign s) { return s.Name == t.Substring(0, t.IndexOf(':')); });
            Sign found = null;
            int best = 0;
            foreach (Sign s in All())
            {
                int n = Fits(s, phrase, words, strict);
                if (n > best || n == best && n > 0 && s.Name.Length < found.Name.Length) { best = n; found = s; }
            }
            return found;
        }

        public static Sign For(string wanted, string kind, params string[] texts)
        {
            Sign s = Find(wanted, false);
            foreach (string t in texts) if (s == null) s = Find(t, true);
            string plain;
            if (s == null) s = All().Find(delegate(Sign x) { return x.Name == (kind != null && Kinds.TryGetValue(kind, out plain) ? plain : "storefront"); });
            return s;
        }
    }
}
