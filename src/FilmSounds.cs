using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class IndexedSound
    {
        public int Id, Bpm, Kinds = 1;
        public double Seconds, Pulse;
        public string[] Heads = new string[0], Title = new string[0], Tags = new string[0];
        public string Name = "", By = "", File = "", Item = "";
        public bool Music, Owed;
    }

    static class FilmSounds
    {
        static readonly string[][] Known =
        {
            new[] { "click", "mouse click", "mouse", "clicking" }, new[] { "tap", "button", "press", "touch", "ui click" }, new[] { "key", "keys", "key press", "keypress", "typing", "keyboard", "type" },
            new[] { "switch", "toggle", "light switch" }, new[] { "latch", "lock", "clasp" }, new[] { "page", "page turn", "page turning", "page flip", "paper", "paper flip", "paper turning", "turning page", "turning a page", "turning pages" }, new[] { "book", "book close", "closing book" },
            new[] { "thud", "thump", "drop" }, new[] { "card", "card place", "place card" }, new[] { "slide", "paper slide", "sliding card" }, new[] { "shuffle", "shuffling cards", "card shuffle" },
            new[] { "coins", "coin", "money" }, new[] { "chips", "poker chips" }, new[] { "dice", "die" }, new[] { "door", "door close", "closing door" }, new[] { "door open", "opening door" },
            new[] { "pot", "pan", "metal pot" }, new[] { "chop", "chopping", "knife" }, new[] { "cloth", "fabric" }, new[] { "footstep", "step", "footsteps" }, new[] { "creak", "wood creak" }
        };
        static readonly Dictionary<string, double> Levels = new Dictionary<string, double> { { "key", -30 }, { "click", -26 }, { "tap", -27 }, { "switch", -25 }, { "latch", -25 }, { "page", -24 }, { "slide", -25 }, { "card", -25 }, { "cloth", -26 }, { "footstep", -25 }, { "thud", -21 }, { "book", -22 }, { "door", -20 }, { "door open", -22 }, { "pot", -23 }, { "coins", -24 }, { "creak", -25 } };
        static readonly Dictionary<string, List<string>> files = new Dictionary<string, List<string>>();
        static readonly Dictionary<string, float[]> read = new Dictionary<string, float[]>();
        static readonly object one = new object();
        static List<IndexedSound> index;

        public static string Names { get { return string.Join(", ", Array.ConvertAll(Known, delegate(string[] k) { return k[0]; })); } }

        static string Of(string name)
        {
            string n = Regex.Replace((name ?? "").ToLowerInvariant(), @"[^a-z]+", " ").Trim();
            foreach (string[] k in Known) if (Array.IndexOf(k, n) >= 0) return k[0];
            return null;
        }

        public static bool Has(string name) { return Of(name) != null; }

        static void Unpack()
        {
            if (files.Count > 0) return;
            string dir = Path.Combine(Path.GetTempPath(), "MinGent", "foley");
            Directory.CreateDirectory(dir);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("film.sounds"))
            using (ZipArchive z = new ZipArchive(s, ZipArchiveMode.Read))
                foreach (ZipArchiveEntry e in z.Entries)
                {
                    int dash = e.Name.LastIndexOf('-');
                    if (dash < 0) continue;
                    string kind = e.Name.Substring(0, dash).Replace('_', ' '), file = Path.Combine(dir, e.Name);
                    if (!File.Exists(file) || new FileInfo(file).Length != e.Length) using (Stream from = e.Open()) using (FileStream to = File.Create(file)) from.CopyTo(to);
                    if (!files.ContainsKey(kind)) files[kind] = new List<string>();
                    files[kind].Add(file);
                }
        }

        public static float[] Take(string name, int turn, out double level)
        {
            string kind = Of(name);
            if (!Levels.TryGetValue(kind ?? "", out level)) level = -23;
            lock (one)
            {
                Unpack();
                List<string> l;
                if (kind == null || !files.TryGetValue(kind, out l)) return null;
                string file = l[(turn * 5 + turn / l.Count) % l.Count];
                float[] x;
                if (!read.TryGetValue(file, out x)) read[file] = x = AudioSource.All(file, 0, -1, 10);
                return x;
            }
        }

        public static List<IndexedSound> Index
        {
            get
            {
                lock (one)
                {
                    if (index != null) return index;
                    List<IndexedSound> l = new List<IndexedSound>();
                    using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("film.sounds"))
                    using (ZipArchive z = new ZipArchive(s, ZipArchiveMode.Read))
                    {
                        string[] labels = null;
                        using (StreamReader r = new StreamReader(z.GetEntry("index.txt").Open(), Encoding.UTF8))
                            for (string line = r.ReadLine(); line != null; line = r.ReadLine())
                            {
                                if (labels == null) { labels = line.Split(' '); continue; }
                                string[] p = line.Split('\t');
                                if (p.Length < 5) continue;
                                List<string> heads = new List<string>();
                                foreach (string n in p[2].Split(' ')) heads.AddRange(Words(labels[int.Parse(n, CultureInfo.InvariantCulture)].Replace("_and_", " ")));
                                l.Add(new IndexedSound { Id = int.Parse(p[0], CultureInfo.InvariantCulture), Seconds = double.Parse(p[1], CultureInfo.InvariantCulture), Heads = heads.ToArray(), Kinds = p[2].Split(' ').Length, Title = Words(p[3]), Tags = Words(p[4]), Name = p[3].Length > 0 ? p[3] : labels[int.Parse(p[2].Split(' ')[0], CultureInfo.InvariantCulture)].Replace('_', ' ').ToLowerInvariant() });
                            }
                        ZipArchiveEntry music = z.GetEntry("music.txt");
                        if (music != null)
                            using (StreamReader r = new StreamReader(music.Open(), Encoding.UTF8))
                                for (string line = r.ReadLine(); line != null; line = r.ReadLine())
                                {
                                    string[] p = line.Split('\t');
                                    if (p.Length < 9) continue;
                                    l.Add(new IndexedSound { Music = true, Item = p[0], File = p[1], Name = p[2], By = p[3], Owed = p[4] == "by", Seconds = double.Parse(p[5], CultureInfo.InvariantCulture), Bpm = int.Parse(p[6], CultureInfo.InvariantCulture), Pulse = double.Parse(p[7], CultureInfo.InvariantCulture), Title = Words(p[2]), Tags = Words(p[8]) });
                                }
                    }
                    return index = l;
                }
            }
        }

        public static string[] Words(string s)
        {
            List<string> l = new List<string>();
            foreach (string w in Regex.Split((s ?? "").ToLowerInvariant(), @"[^\p{L}\p{Nd}]+")) if (w.Length > 1) { string k = Stem(w); if (!l.Contains(k)) l.Add(k); }
            return l.ToArray();
        }

        public static string Stem(string w)
        {
            if (w.Length > 3 && w.EndsWith("s", StringComparison.Ordinal) && !w.EndsWith("ss", StringComparison.Ordinal)) w = w.Substring(0, w.Length - 1);
            if (w.Length > 5 && w.EndsWith("ing", StringComparison.Ordinal)) w = w.Substring(0, w.Length - 3);
            else if (w.Length > 4 && w.EndsWith("ed", StringComparison.Ordinal)) w = w.Substring(0, w.Length - 2);
            if (w.Length > 3 && w[w.Length - 1] == w[w.Length - 2] && w[w.Length - 1] != 's' && w[w.Length - 1] != 'l') w = w.Substring(0, w.Length - 1);
            if (w.Length > 4 && w.EndsWith("e", StringComparison.Ordinal)) w = w.Substring(0, w.Length - 1);
            if (w.Length > 3 && w.EndsWith("y", StringComparison.Ordinal)) w = w.Substring(0, w.Length - 1) + "i";
            return w;
        }
    }
}
