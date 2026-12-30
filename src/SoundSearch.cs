using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    sealed class FreeSound
    {
        public string Title = "", By = "", Rights = "", Page = "", Url = "", Kind = "", Words = "", From = "";
        public double Seconds, Score;
        public long Bytes;
        public bool Owed { get { return !Rights.StartsWith("CC0", StringComparison.OrdinalIgnoreCase) && Rights.IndexOf("public domain", StringComparison.OrdinalIgnoreCase) < 0; } }
        public string Credit { get { return "\"" + Title + "\" by " + (By.Length > 0 ? By : "unknown") + " (" + Rights + (From.Length > 0 ? ", " + From : "") + ")"; } }
    }

    sealed class KeptSound
    {
        public string Path, Title = "", By = "", Rights = "", Page = "", Credit = "";
        public double Seconds;
        public bool Owed;
        public string Called { get { return Title + (By.Length > 0 ? " by " + By : ""); } }
        public string Told(bool free) { return free ? Called + ", " + Rights : Called; }
    }

    static class SoundSearch
    {
        internal static string Openverse = "https://api.openverse.org/v1/audio/", Commons = "https://commons.wikimedia.org/w/api.php";
        static readonly Dictionary<string, string> Me = new Dictionary<string, string> { { "User-Agent", "Mingent/" + Updater.Current + " (https://mingent.org)" }, { "Accept", "application/json, audio/*" } };
        static readonly Regex Lasting = new Regex(@"\b(ambien\w*|atmosphere|rain|storm|wind|sea|ocean|waves?|forest|birds?|city|street|traffic|crowd|cafe|caf\u00e9|restaurant|market|station|fire|river|stream|room tone|night|crickets|applause|office|kitchen|background|harbou?r|playground|school|train ride)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Wrong = new Regex(@"\b(voice|vocals?|spoken|speech|singing|acapella|interview|podcast|remix|meme|scream|zombie|game over|8-?bit|glitch|horror|pronunciation|audiobook|lecture|LL-Q\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly HashSet<string> Small = new HashSet<string>("a an the of in at to and or for with on from by sound sounds effect effects sfx recorded recording short soft music track background instrumental free real quiet gentle single".Split(' '));
        static readonly Regex Going = new Regex(@"\b(boil\w*|kettle|fry\w*|sizzl\w*|bubbl\w*|steam\w*|froth\w*|machine|motor|engine(?! start)|purr\w*|typing|sewing|drill\w*|saw\w*|pour\w*|crackl\w*|humming|buzz\w*|running water|shower|vacuum|fan|train passing)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Room = new Regex("^(ambien\\w*|atmosphere|room|inside|outside|day|busy)$", RegexOptions.CultureInvariant);
        static readonly object one = new object();
        static DateTime rest = DateTime.MinValue;

        static string Folder { get { return Path.Combine(Program.DataDir ?? Path.GetTempPath(), "Sounds"); } }

        static string Hash(string s) { using (MD5 m = MD5.Create()) return BitConverter.ToString(m.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant().Substring(0, 20); }

        static KeptSound Known(string key)
        {
            try
            {
                string note = Path.Combine(Folder, Hash(key) + ".json");
                object o = File.Exists(note) ? Json.TryParse(File.ReadAllText(note, Encoding.UTF8)) : null;
                string file = Json.Str(o, "file");
                if (file == null || !File.Exists(Path.Combine(Folder, file))) return null;
                return new KeptSound { Path = Path.Combine(Folder, file), Title = Json.Str(o, "title") ?? "", By = Json.Str(o, "by") ?? "", Rights = Json.Str(o, "rights") ?? "", Page = Json.Str(o, "page") ?? "", Credit = Json.Str(o, "credit") ?? "", Owed = Json.Bool(o, "owed"), Seconds = Json.Num(o, "seconds") };
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        static string Asked(string what, bool music) { return (music ? "music|" : "sound|") + Regex.Replace(what.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", " ").Trim(); }

        public static KeptSound Get(string what, bool music, double seconds, int turn, bool free, CancelToken ct, Func<string> allowed, out string trouble)
        {
            trouble = null;
            if (string.IsNullOrEmpty(what) || what.Trim().Length == 0) { trouble = "say in a few words what it should sound like (find)"; return null; }
            lock (one)
            {
                List<FreeSound> l = Mine(what, music, seconds, free);
                bool sure = l.Count > 0 && l[0].Score > 0.6;
                if (sure)
                {
                    int even = l.FindAll(delegate(FreeSound s) { return s.Score > l[0].Score - 0.09; }).Count, step = (turn & 0x7fffffff) % even;
                    List<FreeSound> front = l.GetRange(0, even), first = front.GetRange(step, even - step);
                    first.AddRange(front.GetRange(0, step));
                    foreach (FreeSound s in first) s.Score = l[0].Score;
                    first.AddRange(l.GetRange(even, l.Count - even));
                    l = first;
                    KeptSound mine = Known(l[0].Page + "#" + l[0].Title);
                    if (mine != null) return mine;
                }
                else { KeptSound had = Known(Asked(what, music)); if (had != null) return had; }
                if (Net.Offline) { trouble = Net.OfflineMessage; return null; }
                trouble = allowed();
                if (trouble != null) return null;
                if (!sure) { List<FreeSound> far = Find(what, music, seconds, free, ct); far.AddRange(l); l = far; }
                if (ct.IsCancelled) { trouble = "stopped"; return null; }
                string kind = music ? "music" : "recording", why = null;
                if (l.Count == 0) { trouble = "no " + kind + " was found for \"" + what + "\". Use plainer English words for " + (music ? "its style and instruments, like \"calm piano\"" : "what makes the sound, like \"paper tearing\"") + ", or give a file with path"; return null; }
                Directory.CreateDirectory(Folder);
                FreeSound pick = null;
                string took = null;
                double best = 0, size = 0;
                for (int i = 0; i < l.Count && i < 5; i++)
                {
                    FreeSound s = l[i];
                    if (pick != null && s.Score <= best) break;
                    KeptSound kept = pick == null ? Known(s.Page + "#" + s.Title) : null;
                    if (kept != null) return kept;
                    if (s.Url.Length == 0 && !Preview(s, ct)) { why = "it is no longer there"; continue; }
                    HttpResult r = Http.SendBytes(s.Url, "GET", Me, null, music ? 90000 : 40000, ct, music ? 26000000 : 9000000, true);
                    if (ct.IsCancelled) { trouble = "stopped"; return null; }
                    if (!r.Ok || r.Bytes == null || r.Bytes.Length < 800) { why = "it could not be downloaded"; continue; }
                    string full = Path.Combine(Folder, Hash(s.Url) + "." + s.Kind);
                    File.WriteAllBytes(full, r.Bytes);
                    double len = 0, faint = 0;
                    bool lasting = Lasting.IsMatch(what);
                    string bad = MediaThread.Run<string>(delegate { return Poor(full, music, lasting, out len, out faint); }, delegate { return ct.IsCancelled; });
                    double worth = s.Score - Math.Max(0, faint - 14) * (sure ? 0.02 : 0.12);
                    if (bad != null || pick != null && worth <= best) { why = bad ?? why; Gone(full); continue; }
                    if (took != null) Gone(took);
                    pick = s; took = full; best = worth; size = len;
                }
                if (pick != null)
                {
                    string note = Json.Write(Json.O("what", what, "file", Path.GetFileName(took), "title", pick.Title, "by", pick.By, "rights", pick.Rights, "page", pick.Page, "credit", pick.Credit, "owed", pick.Owed, "seconds", size));
                    foreach (string key in new[] { pick.Page + "#" + pick.Title, l[0].Page + "#" + l[0].Title, sure ? null : Asked(what, music) })
                        if (key != null) File.WriteAllText(Path.Combine(Folder, Hash(key) + ".json"), note, new UTF8Encoding(false));
                    return Known(pick.Page + "#" + pick.Title);
                }
                trouble = "the " + (music ? "music" : "recordings") + " found for \"" + what + "\" can't be used (" + why + "). Try other words, or give a file with path";
                return null;
            }
        }

        static bool Preview(FreeSound s, CancelToken ct)
        {
            HttpResult r = Http.Get(s.Page, new Dictionary<string, string> { { "User-Agent", Me["User-Agent"] }, { "Accept", "text/html" } }, 20000, ct);
            if (!r.Ok || r.Text == null) return false;
            Match m = Regex.Match(r.Text, @"https://cdn\.freesound\.org/previews/\d+/\d+_\d+-[hl]q\.mp3");
            if (!m.Success) return false;
            s.Url = m.Value.Replace("-lq.", "-hq.");
            Match by = Regex.Match(r.Text, @"/people/([^/""]+)/sounds/");
            if (by.Success) s.By = Uri.UnescapeDataString(by.Groups[1].Value);
            return true;
        }

        static readonly string[][] Same = Array.ConvertAll(("notification: bell chime ding; ding: bell ding; ping: bell ding glockenspiel; success: chime bell ding; alert: alarm bell; sizzle: frying sizzle; fry: frying sizzle; shutter: camera shutter; photo: camera; keyboard: typing keyboard computer; type: typing keyboard; cash: cash coin register; money: coin cash; zip: zipper zip; kettle: boiling kettle; boil: boiling kettle; sea: sea ocean waves surf; ocean: ocean sea waves surf; beach: beach ocean waves; traffic: traffic roadway car; street: street traffic; city: city traffic; cafe: cafe murmur chatter restaurant; restaurant: restaurant murmur chatter cutlery; office: office typing printer; market: market crowd chatter; party: party murmur crowd chatter; playground: playground children; footstep: footsteps walk step; step: footsteps walk step; walk: footsteps walk; whoosh: whoosh swoosh swish; swoosh: whoosh swoosh swish; swish: whoosh swish swoosh; rip: tearing rip; pop: pop burst cork; cork: cork pop burst; clap: clapping applause; applause: applause clapping cheering; crowd: crowd people audience; storm: thunder thunderstorm storm; river: stream river brook; brook: stream brook; bird: bird chirp; plate: dishes plate; hit: thump thud slam hit; impact: thump thud slam impact; engine: engine motor; phone: telephone phone cellphone; vibrate: vibrating buzz; scribble: writing pencil; pencil: writing pencil; pen: writing pen; espresso: espresso coffee; steam: steam hiss frothing; froth: frothing steam; saucer: saucer dishes plate; tree: tree trees leaves; leaf: leaves rustling; cut: cut chop scissors; button: click button tap; laugh: laughter laugh giggle; scissors: scissors; paper: paper crumpling; unbox: packing cardboard box; fabric: cloth fabric; sew: sewing; calm: calm gentle soft peaceful; relax: calm gentle relax; peaceful: peaceful calm gentle; soft: gentle soft calm; quiet: quiet calm gentle; happy: happy upbeat bright; cheerful: cheerful happy upbeat; positive: positive upbeat bright; energetic: upbeat driving energetic; energy: energetic upbeat driving; upbeat: upbeat happy driving; sad: sad melancholic emotional; melancholy: melancholic sad nostalgic; emotional: emotional sad gentle; corporate: corporate upbeat podcast; business: corporate business; technology: electronic technology; tech: technology electronic; modern: electronic minimal technology; tense: tense suspense underscore; dramatic: epic dramatic tense; cinematic: cinematic epic orchestral; inspire: inspiring hope uplifting; motivational: motivational inspiring uplifting; uplifting: uplifting inspiring upbeat; hopeful: hopeful hope inspiring; warm: warm gentle; cozy: warm gentle calm; chill: chill lofi relaxed; lounge: lounge jazz chill; hop: hop beat; acoustic: acoustic guitar ukulele folk; folk: folk acoustic guitar; string: strings orchestral classical; orchestra: orchestral classical epic; synth: synth electronic; minimal: minimal ambient sparse; funky: funk groove; funk: funk groove; groovy: groove funk; fun: fun happy playful; funny: funny comedy playful; quirky: quirky playful comedy; curious: curious quirky; playful: playful fun quirky; autumn: autumn nostalgic folk warm; summer: summer sunny beach; winter: winter christmas snow; travel: travel journey adventure; nature: nature calm river; documentary: documentary thoughtful curious; explainer: explainer curious podcast; rock: rock guitar; retro: retro disco synthwave; dance: dance disco house; mysterious: mystery suspense; elegant: elegant classical piano; romantic: romantic gentle; children: children playful").Split(';'), delegate(string s) { return Array.ConvertAll(s.Trim().Split(new[] { ' ', ':' }, StringSplitOptions.RemoveEmptyEntries), delegate(string w) { return FilmSounds.Stem(w); }); });

        static List<FreeSound> Mine(string what, bool music, double seconds, bool free)
        {
            List<IndexedSound> all = FilmSounds.Index.FindAll(delegate(IndexedSound s) { return s.Music == music; });
            List<FreeSound> l = new List<FreeSound>();
            List<string> words = new List<string>();
            foreach (string w in Regex.Split(what.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+")) if (w.Length > 1 && !Small.Contains(w) && (music || !Room.IsMatch(w))) { string k = FilmSounds.Stem(w); if (!words.Contains(k)) words.Add(k); }
            if (words.Count == 0 || all.Count == 0) return l;
            string[][] like = words.ConvertAll(delegate(string w) { return Array.Find(Same, delegate(string[] k) { return k[0] == w; }) ?? new[] { w, w }; }).ToArray();
            double[] worth = new double[like.Length];
            double sum = 0;
            for (int i = 0; i < like.Length; i++)
            {
                int n = 0;
                foreach (IndexedSound s in all) if (Hit(s, like[i]) > 0) n++;
                worth[i] = Math.Log(1 + all.Count / (1.0 + n));
                if (n == 0) worth[i] *= music ? 0 : 0.45;
                sum += worth[i];
            }
            if (sum <= 0) return l;
            bool lasting = Lasting.IsMatch(what), going = !lasting && Going.IsMatch(what);
            HashSet<string> known = new HashSet<string>();
            if (!music) foreach (string[] k in like) foreach (string w in k) known.Add(w);
            foreach (IndexedSound s in all)
            {
                double got = 0;
                for (int i = 0; i < like.Length; i++) got += worth[i] * Hit(s, like[i]);
                got /= sum;
                if (got < (music ? 0.3 : 0.42)) continue;
                bool named = Array.Exists(like, delegate(string[] k) { return Array.Exists(k, delegate(string w) { return Array.IndexOf(s.Title, w) >= 0; }); });
                double d = s.Seconds, extra = Math.Max(0, s.Title.Length - like.Length) * (music ? 0.015 : lasting ? 0.03 : 0.05) + (!music && s.Title.Length > like.Length + 4 ? 0.12 : 0) + (named || music || s.Title.Length == 0 ? 0 : lasting ? 0.2 : 0.12);
                if (!music) foreach (string w in s.Title) if (!known.Contains(w) && Sources.Contains(w) && Array.IndexOf(s.Heads, w) < 0) { extra += 0.14; break; }
                double fit = music ? (d < Math.Min(45, seconds * 0.6) ? -0.12 : 0) + (free && s.Owed ? -0.03 : 0) : lasting ? (d >= 12 ? 0.12 : d >= 8 ? 0 : -0.3) : going ? (d >= 3.5 ? 0.13 : d >= 2 ? 0 : -0.2) : d <= 3.2 ? 0.14 : d <= 7 ? 0.05 : d > 14 ? -0.16 : -0.04;
                FreeSound f = new FreeSound { Title = s.Name, Seconds = d, Score = got + fit - extra, Kind = "mp3" };
                if (music) { f.By = s.By; f.Rights = s.Owed ? "CC BY 4.0" : "CC0"; f.From = "archive.org"; f.Page = "https://archive.org/details/" + s.Item; f.Url = "https://archive.org/download/" + s.Item + "/" + string.Join("/", Array.ConvertAll(s.File.Split('/'), delegate(string p) { return Uri.EscapeDataString(p); })); }
                else { f.Rights = "CC0"; f.From = "Freesound"; f.Page = "https://freesound.org/s/" + s.Id.ToString(CultureInfo.InvariantCulture) + "/"; }
                l.Add(f);
            }
            l.Sort(delegate(FreeSound a, FreeSound b) { return b.Score.CompareTo(a.Score); });
            return l.Count > 8 ? l.GetRange(0, 8) : l;
        }

        static HashSet<string> sources;

        static HashSet<string> Sources
        {
            get
            {
                if (sources != null) return sources;
                HashSet<string> l = new HashSet<string>();
                foreach (IndexedSound s in FilmSounds.Index) if (!s.Music) foreach (string w in s.Heads) l.Add(w);
                foreach (string w in FilmSounds.Words("money return vending chainsaw toy cartoon siren construction")) l.Add(w);
                foreach (string w in FilmSounds.Words("water wind outside inside small room tap")) l.Remove(w);
                return sources = l;
            }
        }

        static double Hit(IndexedSound s, string[] like)
        {
            double best = 0;
            for (int i = 1; i < like.Length; i++)
            {
                double k = i == 1 || like[i] == like[0] ? 1 : 0.85, h = 0;
                if (Array.IndexOf(s.Title, like[i]) >= 0) h = 1;
                bool head = Array.IndexOf(s.Heads, like[i]) >= 0;
                if (head) h = (h > 0 ? 1.2 : 0.95) * (s.Kinds == 1 ? 1 : s.Kinds == 2 ? 0.92 : 0.8);
                else if (h == 0 && Array.IndexOf(s.Tags, like[i]) >= 0) h = s.Music ? 1 : 0.7;
                if (i > 1 && !s.Music && !head) h *= 0.6;
                best = Math.Max(best, i > 1 && like[i] != like[0] ? Math.Min(0.92, h * k) : h * k);
            }
            return best;
        }

        static void Gone(string file) { try { File.Delete(file); } catch (IOException) { } }

        static string Poor(string file, bool music, bool lasting, out double seconds, out double faint)
        {
            seconds = faint = 0;
            try
            {
                float[] x = AudioSource.All(file, 0, -1, music ? 90 : 60);
                seconds = x.Length / 2.0 / AudioSource.Rate;
                if (seconds < (music ? 12 : 0.03)) return "it is too short";
                LoudMeter m = LoudMeter.Of(x);
                if (m.Peak < 0.01) return "it is silent";
                faint = music ? -14 - m.Lufs : seconds > 7 ? -32 - m.Lufs : -22 - m.Top;
                if (!music && !lasting && seconds > 1)
                {
                    List<double> b = new List<double>(m.Blocks);
                    b.Sort();
                    if (m.Top - LoudMeter.Level(b[b.Count / 8]) < 9) return "it is noisy";
                }
                if (music && SoundShape.Talk(SoundShape.Mono16(x), null).Count > 14) return "somebody sings or speaks in it";
                return null;
            }
            catch (MediaException e) { return e.Message; }
        }

        static object Ask(string url, CancelToken ct, out HttpResult r)
        {
            r = Http.Get(url, Me, 15000, ct);
            return r.Ok ? r.Json : null;
        }

        internal static List<FreeSound> Find(string what, bool music, double seconds, bool free, CancelToken ct)
        {
            List<FreeSound> l = new List<FreeSound>(), wiki = new List<FreeSound>();
            List<string> words = new List<string>();
            foreach (string w in Regex.Split(what.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+")) if (w.Length > 1 && !Small.Contains(w) && !words.Contains(w)) words.Add(w);
            if (words.Count == 0) foreach (string w in Regex.Split(what.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+")) if (w.Length > 1) words.Add(w);
            string q = string.Join(" ", words.GetRange(0, Math.Min(4, words.Count)).ToArray());
            HttpResult r;
            if (DateTime.UtcNow > rest)
            {
                object j = Ask(Openverse + "?format=json&page_size=20" + (free ? "&license=cc0,by" : "") + "&q=" + Uri.EscapeDataString(q) + (music ? "&source=jamendo,wikimedia_audio" : "&source=freesound,wikimedia_audio") + "&mature=false", ct, out r);
                if (r.Status == 429)
                {
                    double wait = 900;
                    string said;
                    if (r.Headers != null && r.Headers.TryGetValue("Retry-After", out said)) double.TryParse(said, NumberStyles.Float, CultureInfo.InvariantCulture, out wait);
                    rest = DateTime.UtcNow.AddSeconds(Math.Max(60, Math.Min(86400, wait)));
                }
                foreach (object o in Json.List(j, "results") ?? new List<object>())
                {
                    string kind = (Json.Str(o, "filetype") ?? "mp3").ToLowerInvariant(), lic = Json.Str(o, "license") ?? "", from = Json.Str(o, "provider") ?? "";
                    List<string> tags = new List<string>();
                    foreach (object t in Json.List(o, "tags") ?? new List<object>()) tags.Add(Json.Str(t, "name") ?? "");
                    foreach (object t in Json.List(o, "genres") ?? new List<object>()) tags.Add(t as string ?? "");
                    if (kind == "mp32" || kind == "mp31") kind = "mp3";
                    l.Add(new FreeSound { Title = (Json.Str(o, "title") ?? "").Trim(), By = Json.Str(o, "creator") ?? "", Rights = lic == "cc0" ? "CC0" : lic == "pdm" ? "public domain" : "CC " + lic.ToUpperInvariant() + " " + Json.Str(o, "license_version"), Page = Json.Str(o, "foreign_landing_url") ?? "", Url = Json.Str(o, "url") ?? "", Kind = kind, Words = string.Join(" ", tags.ToArray()), Seconds = Json.Num(o, "duration") / 1000, From = from == "freesound" ? "Freesound" : from == "jamendo" ? "Jamendo" : from == "wikimedia_audio" ? "Wikimedia Commons" : from });
                }
            }
            if (l.Count < 8)
                foreach (string search in new[] { q, words.Count > 1 ? words[0] + " " + words[words.Count - 1] : null, music ? (words.Count > 0 ? words[0] : "piano") + " incategory:CC-Zero" : null })
                {
                    if (search == null || wiki.Count > 6 || ct.IsCancelled) continue;
                    object j = Ask(Commons + "?action=query&format=json&generator=search&gsrnamespace=6&gsrlimit=20&gsrsearch=" + Uri.EscapeDataString("filetype:audio -intitle:LL " + search) + "&prop=videoinfo&viprop=url%7Csize%7Cmime%7Cextmetadata%7Cderivatives&viextmetadatafilter=LicenseShortName%7CArtist%7CImageDescription%7CCategories", ct, out r);
                    Dictionary<string, object> pages = Json.Get(j, "query", "pages") as Dictionary<string, object>;
                    if (pages == null) continue;
                    foreach (object p in pages.Values)
                    {
                        List<object> i = Json.List(p, "videoinfo");
                        if (i == null || i.Count == 0) continue;
                        string rights = Json.Str(i[0], "extmetadata", "LicenseShortName", "value") ?? "", url = Json.Str(i[0], "url") ?? "", mime = Json.Str(i[0], "mime") ?? "", kind = Path.GetExtension(url.Split('?')[0]).TrimStart('.').ToLowerInvariant();
                        if (free && !Regex.IsMatch(rights, @"^(CC0|CC BY(-SA)? \d|Public domain|PDM|No restrictions)", RegexOptions.IgnoreCase) || mime.Contains("midi")) continue;
                        foreach (object d in Json.List(i[0], "derivatives") ?? new List<object>()) { string src = Json.Str(d, "src") ?? ""; if (src.Split('?')[0].EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) { url = src; kind = "mp3"; break; } }
                        if (kind == "oga") kind = "ogg";
                        wiki.Add(new FreeSound { Title = Regex.Replace((Json.Str(p, "title") ?? "").Replace("File:", ""), @"\.\w{3,4}$", "").Replace('_', ' '), By = Plain(Json.Str(i[0], "extmetadata", "Artist", "value")), Rights = rights, Page = Json.Str(i[0], "descriptionurl") ?? "", Url = url, Kind = kind, Words = Plain(Json.Str(i[0], "extmetadata", "ImageDescription", "value")) + " " + (Json.Str(i[0], "extmetadata", "Categories", "value") ?? "").Replace('|', ' '), Seconds = Json.Num(i[0], "duration"), Bytes = (long)Json.Num(i[0], "size"), From = "Wikimedia Commons" });
                    }
                }
            l.AddRange(wiki);
            bool lasting = Lasting.IsMatch(what);
            l.RemoveAll(delegate(FreeSound s) { return s.Url.Length == 0 || Array.IndexOf(new[] { "mp3", "wav", "flac", "ogg", "m4a", "aac", "opus" }, s.Kind) < 0 || s.Bytes > 40000000 && s.Kind != "mp3"; });
            foreach (FreeSound s in l)
            {
                string title = " " + Regex.Replace(s.Title.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", " ") + " ", more = " " + Regex.Replace(s.Words.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", " ") + " ";
                int hit = 0;
                foreach (string w in words)
                {
                    string stem = w.Length > 4 ? w.Substring(0, w.Length - (w.EndsWith("ing", StringComparison.Ordinal) ? 3 : 1)) : w;
                    if (title.Contains(" " + stem)) { s.Score += 3; hit++; } else if (more.Contains(" " + stem)) { s.Score += 1.6; hit++; }
                }
                s.Score *= 0.4 + 0.6 * hit / Math.Max(1, words.Count);
                if (Wrong.IsMatch(s.Title) && !Wrong.IsMatch(what)) s.Score -= 4;
                else if (Wrong.IsMatch(s.Words) && !Wrong.IsMatch(what)) s.Score -= 1.2;
                if (!free || !s.Owed) s.Score += music ? 0.8 : 1.4;
                if (s.From == "Freesound" || s.From == "Jamendo") s.Score += 0.6;
                double d = s.Seconds;
                if (music) s.Score += d < 20 ? -6 : d < Math.Min(60, seconds) ? -1.5 : d > 480 ? -1.2 : 0.8;
                else if (lasting) s.Score += d >= Math.Max(6, Math.Min(seconds, 20)) && d < 600 ? 1.2 : d < 3 ? -2 : 0;
                else s.Score += d > 0 && d <= 5 ? 1.4 : d <= 12 ? 0.2 : -1.6;
            }
            l.RemoveAll(delegate(FreeSound s) { return s.Score < 1.2; });
            l.Sort(delegate(FreeSound a, FreeSound b) { return b.Score.CompareTo(a.Score); });
            return l;
        }

        static string Plain(string html)
        {
            string s = Regex.Replace(System.Net.WebUtility.HtmlDecode(Regex.Replace(html ?? "", "<[^>]+>", " ")), @"\s+", " ").Trim();
            return s.Length > 90 ? s.Substring(0, 90).TrimEnd() + "\u2026" : s;
        }
    }
}
