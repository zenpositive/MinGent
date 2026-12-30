using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    sealed class FoundPicture
    {
        public string Title = "", By = "", Rights = "", RightsUrl = "", Page = "", Thumb = "", Full = "", From = "", Lasts = "", When = "", File;
        public bool Marked, Made;
        public int Width, Height, Praise;
        public double Fit;
        public FoundPicture Copy() { return (FoundPicture)MemberwiseClone(); }
        public bool Owed { get { return Rights.Length > 0 && !Rights.StartsWith("CC0", StringComparison.OrdinalIgnoreCase) && Rights.IndexOf("public domain", StringComparison.OrdinalIgnoreCase) < 0; } }

        public string Credit
        {
            get
            {
                StringBuilder sb = new StringBuilder("Photo: ");
                if (!Owed && By.Length == 0) return sb.Append(From).ToString();
                sb.Append(By.Length > 0 ? By : "unknown");
                if (Owed) sb.Append(", ").Append(Rights);
                return sb.Append(", ").Append(From).ToString();
            }
        }
    }

    static class PictureSearch
    {
        internal static string Commons = "https://commons.wikimedia.org/w/api.php", Openverse = "https://api.openverse.org/v1/images/",
            Cleveland = "https://openaccess-api.clevelandart.org/api/artworks/", Nasa = "https://images-api.nasa.gov/search", Press = "https://wordpress.org/photos/wp-json/wp/v2/photos";

        static readonly Dictionary<string, string> Me = new Dictionary<string, string> { { "User-Agent", "Mingent/" + Updater.Current + " (https://mingent.org)" }, { "Accept", "application/json, image/*" } };
        static readonly Regex Space = new Regex(@"\b(space|moon|mars|nebula|galax\w+|rocket|planet\w*|stars?|earth|orbit|astronaut|satellite|aurora|comet|saturn|jupiter|cosmos)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Old = new Regex(@"\b(etching|engraving|print|painting|statue|sculpture|bust|botanical|woodcut|drawing|illustration|map|manuscript|vase|marble|antique|medieval|ink|lithograph|tapestry|armou?r)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly Dictionary<string, List<FoundPicture>> known = new Dictionary<string, List<FoundPicture>>(StringComparer.OrdinalIgnoreCase);
        static readonly object one = new object();
        static DateTime rest = DateTime.MinValue;
        static readonly Regex Bared = new Regex(@"\b(nipples?|nudes?|naked|nudity|nudist\w*|vulva\w*|vagina\w*|penis\w*|breasts?|topless|erotic\w*|porn\w*|genital\w*|labia\w*|scrotum|testic\w*|anus|sexy|fetish\w*|bdsm|masturbat\w*|corpses?|cadaver\w*|autopsy)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        const string Pro = " hastemplate:Unsplash|Pixabay|Pexels", Chosen = " filetype:bitmap haswbstatement:P6731=Q63348049|P6731=Q63348069";

        public static List<FoundPicture> Find(string what, bool named, CancelToken ct, out bool part, bool free = true, BrowserPane pane = null, string size = "custom_1600_900")
        {
            int before = refused;
            if (!free)
            {
                string q = Regex.Replace(what, @"\s+", " ").Trim();
                List<FoundPicture> w = WebShow.Pictures(q, "", !named && !Old.IsMatch(q), 16, ct, pane, size);
                part = false;
                if (w.Count > 5 || ct.IsCancelled) return w;
                w.AddRange(Find(what, named, ct));
                return w;
            }
            List<FoundPicture> l = Find(what, named, ct);
            part = refused > before;
            return l;
        }

        static List<FoundPicture> Find(string what, bool named, CancelToken ct)
        {
            string q = Regex.Replace(what, @"[^\p{L}\p{N}' -]+", " ").Trim();
            string core, other;
            List<string> main = MainWords(q), subject = Subject(q, out core, out other);
            string head = named ? main[0] : subject[0], full = named ? q : string.Join(" ", main.ToArray());
            if (named) core = main.Count > 1 ? main[0] + " " + main[1] : head;
            lock (known) { List<FoundPicture> l; if (known.TryGetValue(q, out l)) return l.ConvertAll(delegate(FoundPicture p) { return p.Copy(); }); }
            bool old = Old.IsMatch(q);
            List<FoundPicture> pro = new List<FoundPicture>(), best = new List<FoundPicture>(), near = new List<FoundPicture>(), shelf = new List<FoundPicture>(), press = null, art = null, sky = null, spare = null;
            All(ct,
                delegate
                {
                    lock (one)
                    {
                        List<Step> steps = new List<Step>();
                        if (named)
                        {
                            Func<bool> few = delegate { return near.Count < 6; };
                            steps.Add(new Step(q + " filetype:bitmap filew:>1200", 14, near, null));
                            if (core != q.ToLowerInvariant()) steps.Add(new Step(core + " filetype:bitmap filew:>1200", 10, near, few));
                            if (head != core) steps.Add(new Step(head + " filetype:bitmap filew:>1200", 10, near, few));
                            Run(steps, delegate { return near.Count + shelf.Count; }, 6, delegate { shelf.AddRange(FromPlace(q, 8, ct)); }, ct);
                            return;
                        }
                        const string large = " filetype:bitmap filew:>1600";
                        if (!old)
                        {
                            steps.Add(new Step(full + Pro, 10, pro, null, 4));
                            if (core != full) steps.Add(new Step(core + Pro, 8, pro, delegate { return pro.Count < 6; }, 3));
                            if (other != null) steps.Add(new Step(other + Pro, 6, pro, delegate { return pro.Count < 6; }, 2.4));
                            if (head != full && head != core) steps.Add(new Step(head + Pro, 6, pro, delegate { return pro.Count < 4; }, 1));
                        }
                        steps.Add(new Step(full + Chosen, 7, best, null, 4));
                        if (core != full) steps.Add(new Step(core + Chosen, 5, best, delegate { return best.Count < 3; }, 3));
                        steps.Add(new Step(full + large, 7, near, delegate { return pro.Count + best.Count < 8; }, 4));
                        if (core != full) steps.Add(new Step(core + large, 7, near, delegate { return near.Count < 4 && pro.Count + best.Count < 10; }, 3));
                        Run(steps, delegate { return pro.Count + best.Count + near.Count + shelf.Count; }, 12, delegate { shelf.AddRange(FromShelves(subject, 8, ct)); }, ct);
                    }
                },
                delegate
                {
                    if (old) return;
                    double fit = 4;
                    press = FromPress(full, 5, ct);
                    if (press.Count == 0 && core != full) { press = FromPress(core, 5, ct); fit = 3; }
                    if (press.Count == 0 && other != null && !named) { press = FromPress(other, 5, ct); fit = 2.4; }
                    if (press.Count == 0 && head != core) { press = FromPress(head, 5, ct); fit = 1; }
                    foreach (FoundPicture p in press) p.Fit = p.Fit > 0.99 ? fit : 1;
                },
                delegate { if (old) art = FromCleveland(q, 7, ct); },
                delegate { if (Space.IsMatch(q)) sky = FromNasa(q, 6, ct); });
            List<FoundPicture> all = new List<FoundPicture>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<List<FoundPicture>, int> add = delegate(List<FoundPicture> l, int most)
            {
                int n = 0;
                foreach (FoundPicture p in l == null ? new FoundPicture[0] : l.ToArray())
                {
                    if (n == most || all.Count == 16) return;
                    if (Bared.IsMatch(p.Title) && !Bared.IsMatch(q)) continue;
                    if (p.Thumb.Length == 0 || p.Full.Length == 0 || !seen.Add(p.Page) || !seen.Add(p.From + "|" + p.Title + "|" + p.By)) continue;
                    all.Add(p);
                    n++;
                }
            };
            if (old) add(art, 6);
            add(sky, 5);
            add(pro, 8);
            add(best, 5);
            add(near, named ? 12 : 4);
            add(shelf, named ? 8 : 4);
            add(press, 3);
            if (all.Count < 7 && DateTime.UtcNow > rest && !(ct != null && ct.IsCancelled))
            {
                spare = FromOpenverse(q, named ? "&source=wikimedia,flickr,wordpress&license=cc0,pdm,by,by-sa" : "&source=stocksnap,wordpress,nappy,rawpixel,flickr&license=cc0,pdm,by&category=photograph", 9, ct);
                add(spare, 8);
            }
            add(pro, 6); add(best, 3); add(near, 5); add(shelf, 4); add(press, 3); add(art, 3);
            if (!named && !old) all = Ranked(all, subject);
            if (all.Count > 5) lock (known) { if (known.Count > 60) known.Clear(); known[q] = all.ConvertAll(delegate(FoundPicture p) { return p.Copy(); }); }
            return all;
        }

        public static List<FoundPicture> More(string what, List<FoundPicture> had, CancelToken ct, bool free = true, BrowserPane pane = null)
        {
            if (!free)
            {
                HashSet<string> old = new HashSet<string>(had.ConvertAll<string>(delegate(FoundPicture p) { return p.Full; }), StringComparer.OrdinalIgnoreCase);
                return WebShow.Pictures(what + " photo", "", true, 30, ct, pane).FindAll(delegate(FoundPicture p) { return old.Add(p.Full); });
            }
            string q = Regex.Replace(what, @"[^\p{L}\p{N}' -]+", " ").Trim(), core, other;
            List<string> main = MainWords(q);
            List<FoundPicture> l = new List<FoundPicture>();
            if (DateTime.UtcNow > rest) l.AddRange(FromOpenverse(string.Join(" ", main.ToArray()), "&source=stocksnap,wordpress,nappy,rawpixel,flickr&license=cc0,pdm,by&category=photograph", 12, ct));
            string head = Subject(q, out core, out other)[0];
            foreach (string s in core == head ? new[] { head } : new[] { core, head }) if (l.Count < 4 && DateTime.UtcNow > rest && s != string.Join(" ", main.ToArray())) l.AddRange(FromOpenverse(s, "&source=stocksnap,wordpress,nappy,rawpixel,flickr&license=cc0,pdm,by&category=photograph", 12, ct));
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FoundPicture p in had) seen.Add(p.Page);
            return l.FindAll(delegate(FoundPicture p) { return p.Thumb.Length > 0 && p.Full.Length > 0 && (!Bared.IsMatch(p.Title) || Bared.IsMatch(q)) && seen.Add(p.Page); });
        }

        public static List<FoundPicture> Lone(string what, List<FoundPicture> had, CancelToken ct, bool free = true, BrowserPane pane = null)
        {
            string q = Regex.Replace(what, @"[^\p{L}\p{N}' -]+", " ").Trim(), core, other;
            string full = string.Join(" ", MainWords(q).ToArray()), head = Subject(q, out core, out other)[0];
            List<FoundPicture> found = new List<FoundPicture>(), l = new List<FoundPicture>();
            if (!free) found.AddRange(WebShow.Pictures(what + " white background", "", true, 14, ct, pane));
            else lock (one)
                foreach (string s in new[] { full + " \"white background\"", full + " isolated", head + " \"white background\"", head + " \"black background\"" })
                {
                    if (found.Count >= 14 || ct != null && ct.IsCancelled) break;
                    bool busy;
                    found.AddRange(CommonsList(Once(SearchUrl(s + " filetype:bitmap filew:>900", 8), ct, out busy), 8));
                }
            found.AddRange(had);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FoundPicture p in found) if (l.Count < 26 && p.Thumb.Length > 0 && p.Full.Length > 0 && (!Bared.IsMatch(p.Title) || Bared.IsMatch(q)) && seen.Add(p.Page) && seen.Add(p.Title)) l.Add(p);
            double[] plain = new double[l.Count];
            int next = -1;
            ThreadStart look = delegate
            {
                for (int i = Interlocked.Increment(ref next); i < l.Count; i = Interlocked.Increment(ref next)) { byte[] raw; using (Bitmap b = Load(l[i].Thumb, 4000000, ct, out raw)) if (b != null) { int c; plain[i] = Even(b, out c); } }
            };
            All(ct, look, look, look, look, look, look);
            List<int> order = new List<int>();
            for (int i = 0; i < l.Count; i++) order.Add(i);
            Func<int, int> rank = delegate(int i) { return plain[i] >= 0.93 ? 0 : plain[i] >= 0.8 ? 1 : 2; };
            order.Sort(delegate(int a, int b) { int c = rank(a).CompareTo(rank(b)); return c != 0 ? c : a.CompareTo(b); });
            return order.ConvertAll<FoundPicture>(delegate(int i) { return l[i]; });
        }

        internal static double Even(Bitmap b, out int ground)
        {
            int[] p = EditMediaTool.Pixels(b);
            int W = b.Width, H = b.Height, rim = Math.Max(2, Math.Min(W, H) / 40);
            List<int> edge = new List<int>();
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (x < rim || y < rim || x >= W - rim || y >= H - rim) edge.Add(p[y * W + x]);
            int[] mid = new int[3];
            for (int k = 0; k < 3; k++) { List<int> v = edge.ConvertAll<int>(delegate(int c) { return c >> k * 8 & 255; }); v.Sort(); mid[k] = v[v.Count / 2]; }
            ground = mid[2] << 16 | mid[1] << 8 | mid[0];
            int near = 0;
            foreach (int c in edge) if (Math.Abs((c & 255) - mid[0]) < 30 && Math.Abs((c >> 8 & 255) - mid[1]) < 30 && Math.Abs((c >> 16 & 255) - mid[2]) < 30) near++;
            return near / (double)Math.Max(1, edge.Count);
        }

        internal static double[] Inside(Bitmap pic)
        {
            double k = Math.Min(1, 300 / (double)Math.Max(pic.Width, pic.Height));
            int w = Math.Max(8, (int)(pic.Width * k)), h = Math.Max(8, (int)(pic.Height * k)), ground;
            using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(pic, new Rectangle(0, 0, w, h)); }
                if (Even(b, out ground) < 0.93) return null;
                int[] p = EditMediaTool.Pixels(b);
                bool[] on = new bool[w * h];
                for (int i = 0; i < p.Length; i++) on[i] = Math.Abs((p[i] & 255) - (ground & 255)) > 34 || Math.Abs((p[i] >> 8 & 255) - (ground >> 8 & 255)) > 34 || Math.Abs((p[i] >> 16 & 255) - (ground >> 16 & 255)) > 34;
                int[] mark = new int[w * h];
                int most = 0, second = 0, n = 0;
                double[] box = null;
                Stack<int> todo = new Stack<int>();
                for (int s = 0; s < on.Length; s++)
                {
                    if (!on[s] || mark[s] != 0) continue;
                    int size = 0, x0 = w, x1 = 0, y0 = h, y1 = 0;
                    mark[s] = ++n;
                    todo.Push(s);
                    while (todo.Count > 0)
                    {
                        int at = todo.Pop(), x = at % w, y = at / w;
                        size++;
                        x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                        for (int dy = -2; dy <= 2; dy++)
                            for (int dx = -2; dx <= 2; dx++)
                            {
                                int u = x + dx, v = y + dy;
                                if (u < 0 || v < 0 || u >= w || v >= h || !on[v * w + u] || mark[v * w + u] != 0) continue;
                                mark[v * w + u] = n;
                                todo.Push(v * w + u);
                            }
                    }
                    if (size > most) { second = most; most = size; box = new[] { (x0 - 3) / (double)w, (y0 - 3) / (double)h, (x1 - x0 + 7) / (double)w, (y1 - y0 + 7) / (double)h }; }
                    else second = Math.Max(second, size);
                }
                if (box == null || most < w * h * 0.02 || second > most * 0.25) return null;
                double r = Math.Min(1, box[0] + box[2]), d = Math.Min(1, box[1] + box[3]);
                box[0] = Math.Max(0, box[0]); box[1] = Math.Max(0, box[1]); box[2] = r - box[0]; box[3] = d - box[1];
                return box;
            }
        }

        sealed class Step
        {
            public string Query;
            public int Most;
            public List<FoundPicture> Into;
            public Func<bool> Wanted;
            public double Fit;
            public Step(string query, int most, List<FoundPicture> into, Func<bool> wanted) { Query = query; Most = most; Into = into; Wanted = wanted; }
            public Step(string query, int most, List<FoundPicture> into, Func<bool> wanted, double fit) : this(query, most, into, wanted) { Fit = fit; }
        }

        static void Run(List<Step> left, Func<int> count, int enough, ThreadStart shelf, CancelToken ct)
        {
            for (int round = 0; round < 4; round++)
            {
                List<Step> again = new List<Step>();
                foreach (Step s in left)
                {
                    if (ct != null && ct.IsCancelled) return;
                    if (s.Wanted != null && !s.Wanted()) continue;
                    bool busy;
                    object got = Once(SearchUrl(s.Query, s.Most), ct, out busy);
                    if (busy) { again.Add(s); continue; }
                    List<FoundPicture> found = CommonsList(got, s.Most);
                    foreach (FoundPicture p in found) p.Fit = s.Fit;
                    s.Into.AddRange(found);
                }
                if (round == 0 && count() < enough) shelf();
                left = again;
                if (left.Count == 0 || count() >= enough + 2) return;
                if (round > 0 && round < 3 && !(ct == null ? Wait(900 * round) : ct.Sleep(900 * round))) return;
            }
            if (count() < 8) Interlocked.Increment(ref refused);
        }

        static readonly HashSet<string> Small = new HashSet<string>(("a an the of on in at with and or for from by to its his her their old new close up closeup closeups close-up close-ups beautiful pretty nice photo photograph photos picture image view shot scene detail details " +
            "big large small little single whole real modern vintage rustic fresh warm cold bright dark light soft moody cozy cosy finnish natural simple empty background texture top side front clear calm quiet busy very some one two three next while product products item object stock studio isolated concept editorial generic upright vertical horizontal").Split(' '), StringComparer.OrdinalIgnoreCase);

        static List<string> MainWords(string q)
        {
            List<string> all = new List<string>(q.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            List<string> l = all.FindAll(delegate(string w) { return !Small.Contains(w) && !Joint.IsMatch(w); });
            if (l.Count == 0) l = all;
            if (l.Count == 0) l.Add(q);
            return l;
        }

        static readonly Regex Joint = new Regex("^(of|on|in|at|with|over|under|by|from|near|beside|behind|through|for|to|into|and|or|between|against|above|below|during|across|along|around|inside|outside|without|while|next)$", RegexOptions.CultureInvariant),
            Doing = new Regex("^(?!(even|morn|build|ceil|wedd|spr|str|k|r|cloth|lightn|noth|someth|anyth|paint|draw|earr|s|w|sw|th|br)ing$)\\p{L}{3,}ing$", RegexOptions.CultureInvariant);

        internal static List<string> Subject(string q, out string core, out string other)
        {
            List<List<string>> parts = new List<List<string>> { new List<string>() };
            List<string> joints = new List<string>();
            foreach (string w in q.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                List<string> now = parts[parts.Count - 1];
                if (Joint.IsMatch(w)) { if (now.Count > 0) { parts.Add(new List<string>()); joints.Add(w); } }
                else if (!Small.Contains(w)) now.Add(w);
            }
            List<string> first = parts[0], next = parts.Count > 1 && parts[1].Count > 0 ? parts[1] : null, l = new List<string>();
            other = null;
            if (first.Count == 0) { l = MainWords(q); core = l.Count > 1 ? l[0] + " " + l[1] : l[0]; return l; }
            if (Old.IsMatch(q)) { List<string> thing = first.FindAll(delegate(string w) { return !Old.IsMatch(w); }); if (thing.Count > 0) first = thing; }
            int does = first.FindIndex(delegate(string w) { return Doing.IsMatch(w); });
            string head, partner = null;
            if (does > 0 && does == first.Count - 1) { head = first[does - 1]; partner = first[does]; if (next != null) other = head + " " + next[next.Count - 1]; }
            else
            {
                if (does > 0) other = first[does] + " " + first[first.Count - 1];
                head = first[first.Count - 1];
                if (next != null && joints[0] == "of") partner = next[next.Count - 1];
                else if (first.Count - 1 > (does > 0 ? does + 1 : 0)) partner = first[first.Count - 2];
                else if (next != null) partner = next[next.Count - 1];
                else if (first.Count > 1) partner = first[first.Count - 2];
                if (other == null && first.Count > 2) other = first[0] + " " + head;
                if (other == null && next != null) other = joints[0] == "of" && next.Count > 1 ? next[next.Count - 2] + " " + next[next.Count - 1] : head + " " + next[next.Count - 1];
            }
            core = partner == null ? head : first.IndexOf(partner) >= 0 && first.IndexOf(partner) < first.IndexOf(head) ? partner + " " + head : head + " " + partner;
            if (other == core || other == head) other = null;
            l.Add(head);
            if (partner != null) l.Add(partner);
            foreach (string w in MainWords(q)) if (!l.Contains(w)) l.Add(w);
            return l;
        }

        static List<FoundPicture> Ranked(List<FoundPicture> all, List<string> subject)
        {
            List<KeyValuePair<double, FoundPicture>> l = new List<KeyValuePair<double, FoundPicture>>();
            HashSet<FoundPicture> astray = new HashSet<FoundPicture>();
            foreach (FoundPicture p in all)
            {
                HashSet<string> title = new HashSet<string>(Regex.Split(p.Title.ToLowerInvariant(), @"[^\p{L}\p{N}]+"));
                double s = p.Fit, named = 0;
                for (int i = 0; i < subject.Count; i++) foreach (string w in Forms(subject[i])) if (title.Contains(w)) { named += i == 0 ? 1.6 : i == 1 ? 1.2 : 0.8; break; }
                s += named > 0 ? named : -1.2;
                if (named == 0 && p.Fit < 2 && subject.Count > 1) astray.Add(p);
                l.Add(new KeyValuePair<double, FoundPicture>(s - l.Count * 0.02, p));
            }
            l.Sort(delegate(KeyValuePair<double, FoundPicture> a, KeyValuePair<double, FoundPicture> b) { return b.Key.CompareTo(a.Key); });
            if (l.Count - astray.Count >= 6) l.RemoveAll(delegate(KeyValuePair<double, FoundPicture> x) { return astray.Contains(x.Value); });
            return l.ConvertAll(delegate(KeyValuePair<double, FoundPicture> x) { return x.Value; });
        }

        static List<string> Forms(string w)
        {
            List<string> l = new List<string> { w };
            if (Regex.IsMatch(w, "[^aeiou]y$")) l.Add(w.Substring(0, w.Length - 1) + "ies");
            else if (Regex.IsMatch(w, "(x|ch|sh|to)$")) l.Add(w + "es");
            else if (!w.EndsWith("s", StringComparison.Ordinal)) l.Add(w + "s");
            if (w.EndsWith("ies", StringComparison.Ordinal)) l.Add(w.Substring(0, w.Length - 3) + "y");
            else if (Regex.IsMatch(w, "(toes|shes|ches|xes)$")) l.Add(w.Substring(0, w.Length - 2));
            else if (w.Length > 3 && w.EndsWith("s", StringComparison.Ordinal) && !w.EndsWith("ss", StringComparison.Ordinal)) l.Add(w.Substring(0, w.Length - 1));
            return l;
        }

        static List<FoundPicture> FromShelves(List<string> main, int most, CancelToken ct)
        {
            List<string> first = Forms(main[0]), second = main.Count > 1 ? Forms(main[1]) : new List<string>(), ask = new List<string>(first);
            foreach (string a in first) foreach (string b in second) ask.Add(a + " " + b);
            foreach (string b in second) ask.Add(b + " " + main[0]);
            Dictionary<string, double> score = new Dictionary<string, double>();
            foreach (string p in ask)
            {
                if (ct != null && ct.IsCancelled) return new List<FoundPicture>();
                object got = Read(Commons + "?action=query&format=json&list=allcategories&acprop=size&aclimit=" + (p.IndexOf(' ') > 0 ? 20 : 100) + "&acprefix=" + Uri.EscapeDataString(char.ToUpperInvariant(p[0]) + p.Substring(1)), ct);
                foreach (object o in Json.List(Json.Get(got, "query"), "allcategories") ?? new List<object>())
                {
                    string name = Json.Str(o, "*") ?? "";
                    int files = Json.Int(o, "files");
                    if (files >= 6 && !score.ContainsKey(name)) { double s = ShelfScore(name, files, first, second, main); if (s > 0) score[name] = s; }
                }
            }
            List<string> names = new List<string>(score.Keys);
            names.Sort(delegate(string a, string b) { return score[b].CompareTo(score[a]); });
            List<FoundPicture> l = new List<FoundPicture>();
            for (int i = 0; i < names.Count && i < 3 && l.Count < most; i++) Members(names[i], 2000, most, l, ct);
            return l;
        }

        static void Members(string category, int least, int most, List<FoundPicture> l, CancelToken ct)
        {
            object got = Read(Commons + "?action=query&format=json&generator=categorymembers&gcmtype=file&gcmlimit=50&gcmtitle=" + Uri.EscapeDataString("Category:" + category) +
                "&prop=imageinfo&iiprop=url%7Csize%7Cextmetadata&iiurlwidth=500&iiextmetadatafilter=LicenseShortName%7CLicenseUrl%7CArtist%7CAssessments", ct);
            List<FoundPicture> here = CommonsList(got, 50);
            here.RemoveAll(delegate(FoundPicture p) { return Math.Max(p.Width, p.Height) < least || !Regex.IsMatch(p.Full, @"\.jpe?g$", RegexOptions.IgnoreCase); });
            here.Sort(delegate(FoundPicture a, FoundPicture b) { int c = b.Praise.CompareTo(a.Praise); return c != 0 ? c : Math.Min(24, b.Width * b.Height / 1000000).CompareTo(Math.Min(24, a.Width * a.Height / 1000000)); });
            Dictionary<string, int> by = new Dictionary<string, int>();
            foreach (FoundPicture p in here)
            {
                int n;
                by.TryGetValue(p.By, out n);
                if (n >= 3 || l.Count >= most) continue;
                by[p.By] = n + 1;
                l.Add(p);
            }
        }

        static List<FoundPicture> FromPlace(string q, int most, CancelToken ct)
        {
            List<FoundPicture> l = new List<FoundPicture>();
            string[] w = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int n = Math.Min(3, w.Length); n > 0 && l.Count < 4; n--)
            {
                if (ct != null && ct.IsCancelled) break;
                string start = string.Join(" ", w, 0, n);
                if (!char.IsUpper(start[0])) break;
                object got = Read(Commons + "?action=query&format=json&list=allcategories&acprop=size&aclimit=50&acprefix=" + Uri.EscapeDataString(start), ct);
                List<KeyValuePair<double, string>> names = new List<KeyValuePair<double, string>>();
                foreach (object o in Json.List(Json.Get(got, "query"), "allcategories") ?? new List<object>())
                {
                    string name = Json.Str(o, "*") ?? "", rest = name.Substring(Math.Min(start.Length, name.Length));
                    int files = Json.Int(o, "files");
                    if (files < 3 || rest.Length > 0 && char.IsLetter(rest[0]) || Regex.IsMatch(rest, @"\b(maps?|logos?|coats? of arms|people|history|documents?|19\d\d|18\d\d)\b", RegexOptions.IgnoreCase)) continue;
                    names.Add(new KeyValuePair<double, string>(Math.Min(2.5, Math.Log10(files)) - rest.Split(' ').Length * .6, name));
                }
                names.Sort(delegate(KeyValuePair<double, string> a, KeyValuePair<double, string> b) { return b.Key.CompareTo(a.Key); });
                for (int i = 0; i < names.Count && i < 3 && l.Count < most; i++) Members(names[i].Value, 1600, most, l, ct);
            }
            return l;
        }

        static double ShelfScore(string name, int files, List<string> first, List<string> second, List<string> main)
        {
            Match m = Regex.Match(name, @"^(.*?)( in \p{Lu}.*)?$");
            bool place = m.Groups[2].Success;
            if (!place && Regex.IsMatch(name, @"\s\W?\p{Lu}")) return 0;
            string[] w = m.Groups[1].Value.ToLowerInvariant().Split(' ');
            bool turned = w.Length > 1 && second.Contains(w[0]) && first.Contains(w[1]);
            if (!turned && !first.Contains(w[0]) && !first.Contains(w[0].Split('-')[0])) return 0;
            double s = w.Length == 1 ? 2 : 0;
            bool both = turned;
            for (int i = turned ? 2 : 1; i < w.Length; i++)
                if (second.Contains(w[i])) both = true;
                else if (!main.Contains(w[i])) s -= 1.5;
            return s + (both ? 5 : 0) - (place ? 2 : 0) + Math.Min(1.5, Math.Log10(files) / 2);
        }

        static int refused;
        internal static string Why = "";

        static object Ask(string url, CancelToken ct)
        {
            for (int i = 0; i < 5; i++)
            {
                bool busy;
                object j = Once(url, ct, out busy);
                if (!busy || ct != null && ct.IsCancelled) return j;
                if (i < 4 && !(ct == null ? Wait(400 << i) : ct.Sleep(400 << i))) return null;
            }
            return null;
        }

        static object Once(string url, CancelToken ct, out bool busy)
        {
            HttpResult r = Http.Get(url, Me, 12000, ct);
            object j = r.Ok ? r.Json : null;
            busy = false;
            if (j != null && Json.Get(j, "error") == null) return j;
            string code = Json.Str(j, "error", "code") ?? "";
            busy = r.Ok ? code.IndexOf("busy", StringComparison.Ordinal) >= 0 || code.IndexOf("limit", StringComparison.Ordinal) >= 0 : r.Status == 429 || r.Status >= 500;
            if (busy) Why += r.Status + " " + code + " " + (r.Error ?? "") + "; ";
            return null;
        }

        static bool Wait(int ms) { Thread.Sleep(ms); return true; }

        static void All(CancelToken ct, params ThreadStart[] jobs)
        {
            List<Thread> l = new List<Thread>();
            foreach (ThreadStart job in jobs)
            {
                ThreadStart run = job;
                Thread t = new Thread(delegate() { try { run(); } catch (Exception) { } });
                t.IsBackground = true;
                t.Start();
                l.Add(t);
            }
            DateTime end = DateTime.UtcNow.AddSeconds(30);
            foreach (Thread t in l) while (!t.Join(100)) if (DateTime.UtcNow > end || ct != null && ct.IsCancelled) return;
        }

        static object Read(string url, CancelToken ct)
        {
            HttpResult r = Http.Get(url, Me, 15000, ct);
            return r.Ok ? r.Json : null;
        }

        static string Plain(string html)
        {
            string s = Regex.Replace(html ?? "", "<[^>]+>", " ");
            s = System.Net.WebUtility.HtmlDecode(s);
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s.Length > 70 ? s.Substring(0, 70).TrimEnd() + "\u2026" : s;
        }

        static readonly Regex Free = new Regex(@"^(CC0|CC BY(-SA)? \d|Public domain|PDM|PD\b|No restrictions|Copyrighted free use|Attribution)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string SearchUrl(string search, int most)
        {
            return Commons + "?action=query&format=json&generator=search&gsrnamespace=6&gsrlimit=" + most * 2 + "&gsrsearch=" + Uri.EscapeDataString(search) + "&prop=imageinfo&iiprop=url%7Csize%7Cextmetadata&iiurlwidth=500&iiextmetadatafilter=LicenseShortName%7CLicenseUrl%7CArtist";
        }

        static string Bare(string url)
        {
            int q = (url ?? "").IndexOf('?');
            return q > 0 ? url.Substring(0, q) : url ?? "";
        }

        static List<FoundPicture> CommonsList(object got, int most)
        {
            List<KeyValuePair<int, FoundPicture>> l = new List<KeyValuePair<int, FoundPicture>>();
            Dictionary<string, object> pages = Json.Get(got, "query", "pages") as Dictionary<string, object>;
            if (pages != null)
                foreach (object page in pages.Values)
                {
                    List<object> info = Json.List(page, "imageinfo");
                    if (info == null || info.Count == 0) continue;
                    object i = info[0], m = Json.Get(i, "extmetadata");
                    FoundPicture p = new FoundPicture { From = "Wikimedia Commons" };
                    p.File = Json.Str(page, "title") ?? "";
                    p.Title = Plain(Regex.Replace(p.File, @"^File:|\.\w{3,4}$", "").Replace('_', ' '));
                    p.Rights = Json.Str(m, "LicenseShortName", "value") ?? "";
                    p.RightsUrl = Json.Str(m, "LicenseUrl", "value") ?? "";
                    p.By = Plain(Json.Str(m, "Artist", "value"));
                    string praise = Json.Str(m, "Assessments", "value") ?? "";
                    p.Praise = praise.IndexOf("featured", StringComparison.OrdinalIgnoreCase) >= 0 ? 3 : praise.IndexOf("quality", StringComparison.OrdinalIgnoreCase) >= 0 ? 2 : praise.Length > 0 ? 1 : 0;
                    p.Width = Json.Int(i, "width");
                    p.Height = Json.Int(i, "height");
                    p.Page = Json.Str(i, "descriptionurl") ?? "";
                    p.Thumb = Bare(Json.Str(i, "thumburl"));
                    p.Full = Bare(Json.Str(i, "url"));
                    if (!Free.IsMatch(p.Rights) || Math.Max(p.Width, p.Height) < 1200) continue;
                    l.Add(new KeyValuePair<int, FoundPicture>(Json.Int(page, "index"), p));
                }
            l.Sort(delegate(KeyValuePair<int, FoundPicture> a, KeyValuePair<int, FoundPicture> b) { return a.Key.CompareTo(b.Key); });
            if (l.Count > most) l.RemoveRange(most, l.Count - most);
            return l.ConvertAll(delegate(KeyValuePair<int, FoundPicture> x) { return x.Value; });
        }

        static List<FoundPicture> FromPress(string q, int most, CancelToken ct)
        {
            List<FoundPicture> l = new List<FoundPicture>();
            HttpResult r = Http.Get(Press + "?per_page=" + most + "&_embed=wp:featuredmedia&_fields=link,title,photo-thumbnail-url,_links,_embedded&search=" + Uri.EscapeDataString(q), Me, 15000, ct);
            foreach (object o in (r.Ok ? r.Json as List<object> : null) ?? new List<object>())
            {
                List<object> media = Json.List(o, "_embedded", "wp:featuredmedia");
                if (media == null || media.Count == 0) continue;
                object m = media[0];
                FoundPicture p = new FoundPicture { From = "WordPress Photo Directory", Rights = "CC0" };
                p.Title = Plain(Json.Str(o, "title", "rendered"));
                p.Page = Json.Str(o, "link") ?? "";
                p.Full = Json.Str(m, "source_url") ?? "";
                p.Width = Json.Int(Json.Get(m, "media_details"), "width");
                p.Height = Json.Int(Json.Get(m, "media_details"), "height");
                p.Thumb = Json.Str(m, "media_details", "sizes", "medium_large", "source_url") ?? Json.Str(o, "photo-thumbnail-url") ?? "";
                if (p.Width < 1200) continue;
                string about = Plain(Json.Str(m, "alt_text"));
                HashSet<string> said = new HashSet<string>(Regex.Split((p.Title + " " + about).ToLowerInvariant(), @"[^\p{L}\p{N}]+"));
                string[] asked = q.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                int there = Array.FindAll(asked, delegate(string w) { return Forms(w).Exists(said.Contains); }).Length;
                if (there == 0 && about.Length > 0) continue;
                p.Fit = there / (double)Math.Max(1, asked.Length);
                l.Add(p);
            }
            return l;
        }

        static List<FoundPicture> FromOpenverse(string q, string filter, int most, CancelToken ct)
        {
            List<FoundPicture> l = new List<FoundPicture>();
            HttpResult got = Http.Get(Openverse + "?format=json&mature=false&page_size=" + most * 2 + "&q=" + Uri.EscapeDataString(q) + filter, Me, 15000, ct);
            if (got.Status == 429) rest = DateTime.UtcNow.AddHours(6);
            foreach (object o in Json.List(got.Ok ? got.Json : null, "results") ?? new List<object>())
            {
                string lic = (Json.Str(o, "license") ?? "").ToLowerInvariant(), v = Json.Str(o, "license_version") ?? "", from = Json.Str(o, "source") ?? "";
                if (lic != "cc0" && lic != "pdm" && lic != "by" && lic != "by-sa") continue;
                FoundPicture p = new FoundPicture();
                p.Title = Plain(Json.Str(o, "title"));
                p.By = Plain(Json.Str(o, "creator"));
                p.Rights = lic == "cc0" ? "CC0" : lic == "pdm" ? "Public domain" : "CC " + lic.ToUpperInvariant() + " " + v;
                p.RightsUrl = Json.Str(o, "license_url") ?? "";
                p.Page = Json.Str(o, "foreign_landing_url") ?? "";
                p.Full = Json.Str(o, "url") ?? "";
                p.Thumb = Json.Str(o, "thumbnail") ?? p.Full;
                p.Width = Json.Int(o, "width");
                p.Height = Json.Int(o, "height");
                p.From = from == "stocksnap" ? "StockSnap" : from == "wordpress" ? "WordPress Photos" : from == "nappy" ? "Nappy" : from == "rawpixel" ? "Rawpixel" : from == "flickr" ? "Flickr" : from;
                if (p.Width > 0 && Math.Max(p.Width, p.Height) < 1200 || Regex.IsMatch(p.Title, @"\b(clip\s?art|png|psd|vector|sticker|logo|mockup)\b", RegexOptions.IgnoreCase)) continue;
                l.Add(p);
                if (l.Count == most) break;
            }
            return l;
        }

        static List<FoundPicture> FromCleveland(string q, int most, CancelToken ct)
        {
            List<FoundPicture> l = new List<FoundPicture>();
            foreach (object o in Json.List(Read(Cleveland + "?cc0=1&has_image=1&fields=title,creators,creation_date,images,url,type&limit=" + most + "&q=" + Uri.EscapeDataString(q), ct), "data") ?? new List<object>())
            {
                object print = Json.Get(o, "images", "print") ?? Json.Get(o, "images", "web");
                List<object> by = Json.List(o, "creators");
                FoundPicture p = new FoundPicture { From = "Cleveland Museum of Art", Rights = "CC0" };
                p.Title = Plain(Json.Str(o, "title") + (string.IsNullOrEmpty(Json.Str(o, "type")) ? "" : " (" + Json.Str(o, "type").ToLowerInvariant() + ", " + Json.Str(o, "creation_date") + ")"));
                p.By = by != null && by.Count > 0 ? Plain(Regex.Replace(Json.Str(by[0], "description") ?? "", @"\s*\(.*$", "")) : "";
                p.Page = Json.Str(o, "url") ?? "";
                p.Thumb = Json.Str(o, "images", "web", "url") ?? "";
                p.Full = Json.Str(print, "url") ?? "";
                int.TryParse(Json.Str(print, "width"), out p.Width);
                int.TryParse(Json.Str(print, "height"), out p.Height);
                l.Add(p);
            }
            return l;
        }

        static List<FoundPicture> FromNasa(string q, int most, CancelToken ct)
        {
            List<FoundPicture> l = new List<FoundPicture>();
            foreach (object o in Json.List(Json.Get(Read(Nasa + "?media_type=image&page_size=" + most + "&q=" + Uri.EscapeDataString(q), ct), "collection"), "items") ?? new List<object>())
            {
                List<object> data = Json.List(o, "data"), links = Json.List(o, "links");
                if (data == null || data.Count == 0 || links == null) continue;
                FoundPicture p = new FoundPicture { From = "NASA", Rights = "Public domain" };
                p.Title = Plain(Json.Str(data[0], "title"));
                p.By = Plain(Json.Str(data[0], "secondary_creator") ?? Json.Str(data[0], "photographer") ?? "");
                p.Page = "https://images.nasa.gov/details/" + Json.Str(data[0], "nasa_id");
                foreach (object k in links)
                {
                    string href = Json.Str(k, "href") ?? "";
                    int w = Json.Int(k, "width");
                    if (!Regex.IsMatch(href, @"\.jpe?g$", RegexOptions.IgnoreCase)) continue;
                    if (href.Contains("~thumb") || p.Thumb.Length == 0) p.Thumb = href;
                    if (w > p.Width && w <= 6000) { p.Width = w; p.Height = Json.Int(k, "height"); p.Full = href; }
                }
                if (p.Full.Length > 0) l.Add(p);
            }
            return l;
        }

        static Bitmap Load(string url, int maxBytes, CancelToken ct, out byte[] raw, int most = 60000)
        {
            HttpResult r = Http.SendBytes(url.Replace(" ", "%20"), "GET", Me, null, most, ct, maxBytes, true);
            raw = r.Ok ? r.Bytes : null;
            if (raw == null) return null;
            try { using (Workspace.Picture p = Workspace.Picture.FromBytes(raw, Path.GetExtension(new Uri(url).AbsolutePath))) return new Bitmap(p.Bitmap); }
            catch (Exception) { return null; }
        }

        public static Bitmap Sheet(List<FoundPicture> l, int first, CancelToken ct)
        {
            List<string> names = new List<string>();
            for (int i = 0; i < l.Count; i++) names.Add((first + i).ToString(CultureInfo.InvariantCulture));
            return Sheet(l, names, ct);
        }

        public static Bitmap Sheet(List<FoundPicture> l, List<string> names, CancelToken ct)
        {
            const int W = 372, H = 268, Gap = 8;
            Bitmap[] small = new Bitmap[l.Count];
            int next = -1, done = 0;
            for (int k = 0; k < Math.Min(8, l.Count); k++)
            {
                Thread t = new Thread(delegate()
                {
                    for (int i = Interlocked.Increment(ref next); i < l.Count; i = Interlocked.Increment(ref next))
                    {
                        byte[] raw;
                        try { small[i] = Load(l[i].Thumb, 4000000, ct, out raw, 9000); }
                        catch (Exception) { }
                        Interlocked.Increment(ref done);
                    }
                });
                t.IsBackground = true;
                t.Start();
            }
            DateTime from = DateTime.UtcNow, most = DateTime.MaxValue;
            while (Volatile.Read(ref done) < l.Count && (ct == null || !ct.IsCancelled))
            {
                DateTime now = DateTime.UtcNow;
                if (most == DateTime.MaxValue && Volatile.Read(ref done) * 10 >= l.Count * 7) most = now;
                if (most != DateTime.MaxValue && (now - most).TotalSeconds > 1.2 || (now - from).TotalSeconds > 9) break;
                Thread.Sleep(20);
            }
            small = (Bitmap[])small.Clone();
            int columns = l.Count < 5 ? Math.Max(1, l.Count) : 4, rows = (l.Count + columns - 1) / columns;
            Bitmap sheet = new Bitmap(columns * (W + Gap) + Gap, rows * (H + Gap) + Gap, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(sheet))
            using (Font f = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.Clear(Color.FromArgb(92, 94, 98));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                for (int i = 0; i < l.Count; i++)
                {
                    int x = Gap + i % columns * (W + Gap), y = Gap + i / columns * (H + Gap);
                    using (Bitmap b = small[i])
                        if (b != null)
                        {
                            double s = Math.Min(W / (double)b.Width, H / (double)b.Height);
                            int w = (int)(b.Width * s), h = (int)(b.Height * s);
                            g.DrawImage(b, new Rectangle(x + (W - w) / 2, y + (H - h) / 2, w, h));
                        }
                    string n = names[i];
                    SizeF size = g.MeasureString(n, f);
                    g.FillRectangle(Brushes.Black, x, y, size.Width + 8, size.Height + 2);
                    g.DrawString(n, f, Brushes.White, x + 4, y + 1);
                }
            }
            return sheet;
        }

        public static string FileName(FoundPicture p)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in p.Title.Normalize(NormalizationForm.FormD).ToLowerInvariant())
            {
                if (c >= 'a' && c <= 'z' || c >= '0' && c <= '9') sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-' && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c != '\'' && c != '\u2019') sb.Append('-');
                if (sb.Length >= 40) break;
            }
            string s = sb.ToString().Trim('-');
            return (s.Length < 3 ? "picture" : s) + ".jpg";
        }

        public static byte[] Fetch(FoundPicture p, int wide, CancelToken ct, out string told, out string trouble)
        {
            told = "";
            trouble = null;
            string url = p.Full;
            if (p.File != null && p.Width > wide * 1.15)
            {
                object got = Ask(Commons + "?action=query&format=json&titles=" + Uri.EscapeDataString(p.File) + "&prop=imageinfo&iiprop=url&iiurlwidth=" + wide, ct);
                Dictionary<string, object> pages = Json.Get(got, "query", "pages") as Dictionary<string, object>;
                if (pages != null) foreach (object page in pages.Values) { List<object> i = Json.List(page, "imageinfo"); if (i != null && i.Count > 0) url = Json.Str(i[0], "thumburl") ?? url; }
            }
            byte[] raw;
            using (Bitmap b = Load(url, 60000000, ct, out raw))
            {
                if (b == null) { trouble = raw == null ? "it could not be downloaded" : "it is not a picture Windows can read"; return null; }
                bool jpeg = raw.Length > 3 && raw[0] == 0xFF && raw[1] == 0xD8;
                told = About(b);
                if (jpeg && b.Width <= wide * 1.15 && raw.Length < 420000) { p.Width = b.Width; p.Height = b.Height; return raw; }
                double s = Math.Min(1, wide / (double)b.Width);
                using (Bitmap small = new Bitmap(Math.Max(1, (int)Math.Round(b.Width * s)), Math.Max(1, (int)Math.Round(b.Height * s)), PixelFormat.Format24bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(small))
                    {
                        g.Clear(Color.White);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(b, new Rectangle(0, 0, small.Width, small.Height));
                    }
                    p.Width = small.Width;
                    p.Height = small.Height;
                    using (MemoryStream ms = new MemoryStream())
                    using (EncoderParameters ep = new EncoderParameters(1))
                    {
                        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 82L);
                        small.Save(ms, Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo c) { return c.MimeType == "image/jpeg"; }), ep);
                        return ms.ToArray();
                    }
                }
            }
        }

        static string Hex(double[] c) { return "#" + ((int)Math.Round(c[0])).ToString("x2") + ((int)Math.Round(c[1])).ToString("x2") + ((int)Math.Round(c[2])).ToString("x2"); }

        public static string About(Bitmap source)
        {
            const int N = 96;
            double[][] px = new double[N * N][];
            using (Bitmap b = new Bitmap(N, N, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(source, new Rectangle(0, 0, N, N)); }
                for (int i = 0; i < px.Length; i++) { Color c = b.GetPixel(i % N, i / N); px[i] = new double[] { c.R, c.G, c.B }; }
            }
            const int K = 6;
            double[][] mid = new double[K][];
            Random pick = new Random(3);
            mid[0] = px[N * N / 2 + N / 2];
            Func<double[], double[], double> far = delegate(double[] a, double[] b) { double r = a[0] - b[0], g = a[1] - b[1], u = a[2] - b[2]; return r * r * 0.6 + g * g + u * u * 0.4; };
            for (int k = 1; k < K; k++)
            {
                double most = -1;
                foreach (double[] p in px)
                {
                    double least = double.MaxValue;
                    for (int j = 0; j < k; j++) least = Math.Min(least, far(p, mid[j]));
                    least *= 0.6 + 0.4 * pick.NextDouble();
                    if (least > most) { most = least; mid[k] = p; }
                }
            }
            int[] count = new int[K];
            for (int round = 0; round < 12; round++)
            {
                double[][] sum = new double[K][];
                for (int k = 0; k < K; k++) sum[k] = new double[3];
                count = new int[K];
                foreach (double[] p in px)
                {
                    int best = 0;
                    for (int k = 1; k < K; k++) if (far(p, mid[k]) < far(p, mid[best])) best = k;
                    count[best]++;
                    for (int d = 0; d < 3; d++) sum[best][d] += p[d];
                }
                for (int k = 0; k < K; k++) if (count[k] > 0) mid[k] = new[] { sum[k][0] / count[k], sum[k][1] / count[k], sum[k][2] / count[k] };
            }
            List<int> order = new List<int>();
            for (int k = 0; k < K; k++) if (count[k] * 60 > px.Length) order.Add(k);
            order.Sort(delegate(int a, int b) { return count[b].CompareTo(count[a]); });
            int loud = -1;
            double top = 0;
            for (int k = 0; k < K; k++)
            {
                double strong = (Math.Max(mid[k][0], Math.Max(mid[k][1], mid[k][2])) - Math.Min(mid[k][0], Math.Min(mid[k][1], mid[k][2])));
                if (count[k] > 20 && strong > top) { top = strong; loud = k; }
            }
            StringBuilder sb = new StringBuilder("its colours, most of it first: ");
            sb.Append(string.Join(" ", order.ConvertAll(delegate(int k) { return Hex(mid[k]); }).ToArray()));
            if (loud >= 0 && top > 70) sb.Append("; the strongest is ").Append(Hex(mid[loud]));
            double[] tone = new double[N * N], pull = new double[N * N];
            for (int i = 0; i < px.Length; i++) tone[i] = Light(px[i]);
            Weigh(px, tone, pull);
            sb.Append(Fill(source, tone, pull, "a tall sheet or a phone", 0.7)).Append(Fill(source, tone, pull, "a wide screen", 1.7));
            return sb.ToString();
        }

        const int Grid = 96;

        static void Weigh(double[][] px, double[] tone, double[] pull)
        {
            double[] rim = new double[3], edge = new double[px.Length], odd = new double[px.Length];
            int n = 0;
            for (int i = 0; i < px.Length; i++)
            {
                int x = i % Grid, y = i / Grid;
                if (x > 5 && x < Grid - 6 && y > 5 && y < Grid - 6) continue;
                for (int d = 0; d < 3; d++) rim[d] += px[i][d];
                n++;
            }
            for (int d = 0; d < 3; d++) rim[d] /= n;
            double most = 1, far = 1;
            for (int i = 0; i < px.Length; i++)
            {
                int x = i % Grid, y = i / Grid;
                if (x < Grid - 1 && y < Grid - 1) edge[i] = Math.Abs(tone[i] - tone[i + 1]) + Math.Abs(tone[i] - tone[i + Grid]);
                odd[i] = Math.Sqrt((px[i][0] - rim[0]) * (px[i][0] - rim[0]) + (px[i][1] - rim[1]) * (px[i][1] - rim[1]) + (px[i][2] - rim[2]) * (px[i][2] - rim[2]));
            }
            edge = Soft(edge);
            odd = Soft(odd);
            foreach (double v in edge) most = Math.Max(most, v);
            foreach (double v in odd) far = Math.Max(far, v);
            for (int i = 0; i < px.Length; i++)
            {
                double u = (i % Grid + 0.5) / Grid * 2 - 1, v = (i / Grid + 0.5) / Grid * 2 - 1, s = 0.5 * edge[i] / most + 0.5 * odd[i] / far;
                pull[i] = s * s * (1 - 0.3 * (u * u + v * v) / 2);
            }
        }

        static double[] Soft(double[] a)
        {
            double[] r = new double[a.Length];
            for (int y = 0; y < Grid; y++)
                for (int x = 0; x < Grid; x++)
                {
                    double s = 0;
                    int n = 0;
                    for (int v = Math.Max(0, y - 3); v <= Math.Min(Grid - 1, y + 3); v++)
                        for (int u = Math.Max(0, x - 3); u <= Math.Min(Grid - 1, x + 3); u++) { s += a[v * Grid + u]; n++; }
                    r[y * Grid + x] = s / n;
                }
            return r;
        }

        static string Fill(Bitmap source, double[] tone, double[] pull, string what, double shape)
        {
            double have = source.Width / (double)source.Height, fx = have > shape ? shape / have : 1, fy = have > shape ? 1 : have / shape;
            if (Math.Min(fx, fy) < 0.3) return "\n  Filling " + what + ": too little of it would be left";
            double best = double.MinValue, bx = 0, by = 0, all = 0;
            foreach (double v in pull) all += v;
            for (int step = 0; step <= 20; step++)
            {
                double x0 = fx < 1 ? (1 - fx) * step / 20 : 0, y0 = fy < 1 ? (1 - fy) * step / 20 : 0, sum = 0, mx = 0, my = 0;
                for (int y = (int)(y0 * Grid); y < Math.Min(Grid, (y0 + fy) * Grid); y++)
                    for (int x = (int)(x0 * Grid); x < Math.Min(Grid, (x0 + fx) * Grid); x++) { double p = pull[y * Grid + x]; sum += p; mx += p * x; my += p * y; }
                double off = fx < 1 ? Math.Abs(mx / Math.Max(1e-9, sum) / Grid - x0 - fx / 2) / fx : Math.Abs(my / Math.Max(1e-9, sum) / Grid - y0 - fy / 2) / fy, score = sum / all - 0.25 * off;
                if (score > best) { best = score; bx = x0; by = y0; }
            }
            StringBuilder sb = new StringBuilder("\n  Filling ").Append(what).Append(": ");
            if (fx < 0.99 || fy < 0.99) sb.Append("object-position ").Append(fx < 0.99 ? Math.Round(bx / (1 - fx) * 100) : 50).Append("% ").Append(fy < 0.99 ? Math.Round(by / (1 - fy) * 100) : 50).Append("%, ");
            List<KeyValuePair<double, string>> calm = new List<KeyValuePair<double, string>>();
            double[] parts = { 0.42, 0.34, 0.26, 0.2 };
            string[] names = { "two fifths", "third", "quarter", "fifth" };
            foreach (string side in shape < 1 ? new[] { "top", "bottom" } : new[] { "left", "right", "top", "bottom" })
                for (int k = 0; k < parts.Length; k++)
                {
                    double wide = parts[k] + 0.06, u0 = side == "right" ? 1 - wide : 0, u1 = side == "left" ? wide : 1, v0 = side == "bottom" ? 1 - parts[k] : 0, v1 = side == "top" ? parts[k] : 1, busy = 0, light = 0;
                    List<double> tones = new List<double>(), edges = new List<double>();
                    for (int y = (int)((by + v0 * fy) * Grid); y < Math.Min(Grid - 1, (int)((by + v1 * fy) * Grid)); y++)
                        for (int x = (int)((bx + u0 * fx) * Grid); x < Math.Min(Grid - 1, (int)((bx + u1 * fx) * Grid)); x++)
                        {
                            double a = tone[y * Grid + x], e = Math.Abs(a - tone[y * Grid + x + 1]) + Math.Abs(a - tone[(y + 1) * Grid + x]);
                            busy += e;
                            light += a;
                            tones.Add(a);
                            edges.Add(e);
                        }
                    if (tones.Count < 40) continue;
                    tones.Sort();
                    edges.Sort();
                    busy /= tones.Count;
                    light /= tones.Count;
                    if (busy > 12.5 || edges[edges.Count * 9 / 10] > 30 || tones[tones.Count * 19 / 20] - tones[tones.Count / 20] > 95) continue;
                    calm.Add(new KeyValuePair<double, string>(busy / 100 - parts[k], "the " + side + " " + names[k] + (light < 105 ? " (dark: light text)" : light > 165 ? " (light: dark text)" : " (in between: needs a soft fade)")));
                    break;
                }
            calm.Sort(delegate(KeyValuePair<double, string> a, KeyValuePair<double, string> b) { return a.Key.CompareTo(b.Key); });
            if (calm.Count == 0) return sb.Append("no calm place, so put the text beside the picture or over a dark fade").ToString();
            sb.Append("calm in ").Append(calm[0].Value);
            if (calm.Count > 1) sb.Append(" and ").Append(calm[1].Value);
            return sb.ToString();
        }

        static double Light(double[] c) { return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]; }
    }
}
