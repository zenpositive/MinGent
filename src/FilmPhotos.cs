using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    partial class EditMediaTool
    {
        static readonly Regex Wanted = new Regex(@"<img\b[^>]*?\bdata-photo\s*=\s*(?:""([^""]+)""|'([^']+)')[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static bool Described(ToolContext ctx, string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOfAny(new[] { '\\', '/', ':' }) >= 0 || !Regex.IsMatch(s, @"\p{L}{3}")) return false;
            if (Array.IndexOf(PictureExts, Path.GetExtension(s).ToLowerInvariant()) >= 0) return false;
            string err, full = AgentPaths.Resolve(s, ctx.Workspace, out err);
            return full == null || !File.Exists(full);
        }

        const string Alone = "\u0001";
        static readonly Regex CutTag = new Regex(@"\sdata-cut(?=[\s=>/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Wish(Match m) { return (CutTag.IsMatch(m.Value) ? Alone : "") + (m.Groups[1].Value + m.Groups[2].Value).Trim(); }

        static string Plainly(string what) { return what.StartsWith(Alone, StringComparison.Ordinal) ? what.Substring(Alone.Length) : what; }

        static string Key(string what) { return Regex.Replace(what.Trim().ToLowerInvariant(), @"\s+", " "); }

        static void Wishes(ToolContext ctx, Dictionary<string, object> e, List<string> l)
        {
            string video, image;
            Recorded(new Dictionary<string, object>(e), out video, out image);
            foreach (string s in new[] { image, Str(e, "second", "after", "image2") }) if (Described(ctx, s) && !l.Exists(delegate(string x) { return Key(x) == Key(s); })) l.Add(s.Trim());
            string page = Str(e, "page", "html"), err, full = page == null ? null : AgentPaths.Resolve(page, ctx.Workspace, out err);
            if (full != null && File.Exists(full) && Str(e, "script", "js", "code") == null)
                foreach (Match m in Wanted.Matches(File.ReadAllText(full))) { string s = Wish(m); if (!l.Exists(delegate(string x) { return Key(x) == Key(s); })) l.Add(s); }
            foreach (string k in new[] { "over", "beside" }) if (First(e, k) != null) foreach (Dictionary<string, object> o in Objects(e, k)) Wishes(ctx, o, l);
            Dictionary<string, object> behind = First(e, "behind") as Dictionary<string, object>;
            if (behind != null) Wishes(ctx, behind, l);
        }

        static void Photographs(ToolContext ctx, List<Dictionary<string, object>> clips, string size, List<string> trouble)
        {
            List<string> want = new List<string>();
            foreach (Dictionary<string, object> e in clips) Wishes(ctx, e, want);
            want.RemoveAll(delegate(string s) { SavedPicture p; return ctx.Session.FilmPhotos.TryGetValue(Key(s), out p) && File.Exists(p.File); });
            if (want.Count == 0) return;
            if (want.Count > 12) { trouble.Add("at most 12 photographs can be looked for in one film"); return; }
            if (Net.Offline) { trouble.Add(Net.OfflineMessage); return; }
            string words = string.Join("; ", want.ConvertAll<string>(Plainly).ToArray()), no = WebAccess.Allow(ctx, "Look for pictures of: " + words) ?? WebAccess.ExfilText(ctx, words, "Look for pictures with a very long query", "Sent to the picture search");
            if (no != null) { trouble.Add(no); return; }
            int w, h;
            bool upright = Sized(size, out w, out h) && h > w * 1.05;
            ctx.Ui.Phase(want.Count == 1 ? "Looking for a photograph of " + Plainly(want[0]) : "Looking for " + want.Count + " photographs");
            string[] bad = new string[want.Count];
            int next = -1;
            ThreadStart work = delegate
            {
                for (int i = Interlocked.Increment(ref next); i < want.Count && !ctx.Ct.IsCancelled; i = Interlocked.Increment(ref next))
                    try { bad[i] = Photograph(ctx, want[i], upright); }
                    catch (Exception x) { bad[i] = x.Message; }
            };
            List<Thread> hands = new List<Thread>();
            for (int i = 1; i < Math.Min(3, want.Count); i++) { Thread t = new Thread(work); t.IsBackground = true; t.Start(); hands.Add(t); }
            work();
            foreach (Thread t in hands) t.Join();
            if (ctx.Ct.IsCancelled) throw new MediaException("stopped");
            for (int i = 0; i < bad.Length; i++) if (bad[i] != null) trouble.Add("photo \"" + Plainly(want[i]) + "\": " + bad[i]);
        }

        static List<FoundPicture> Filling(List<FoundPicture> l, bool upright)
        {
            List<FoundPicture> fit = l.FindAll(delegate(FoundPicture p) { return p.Width == 0 || Math.Max(p.Width, p.Height) >= 1500 && (upright ? p.Height > p.Width * 0.9 && p.Height < p.Width * 2.2 || p.Height >= 1800 && p.Width < p.Height * 1.9 : p.Width > p.Height * 1.1 && p.Width < p.Height * 2.4); });
            foreach (FoundPicture p in l) if (!fit.Contains(p)) fit.Add(p);
            if (fit.Count > 12) fit.RemoveRange(12, fit.Count - 12);
            return fit;
        }

        static int Pick(ToolContext ctx, string what, List<FoundPicture> l, bool upright, bool loose, out string shows)
        {
            shows = null;
            if (l.Count == 0) return -1;
            if (!ctx.Cfg.Vision || !SecondLook.Able(ctx)) return 0;
            using (Bitmap sheet = PictureSearch.Sheet(l, 1, ctx.Ct))
            {
                string said = SecondLook.Ask(ctx, "You are the picture editor of a film.", (loose ? "The film needs a photograph of this, and there is none of exactly that: " + what + ". Which of these numbered photographs can stand there instead and says the same to people at first sight? The opposite doesn't count (outside for inside, summer for winter, empty for full). It fills" : "Which of these numbered photographs shows this best: " + what + "? It fills") + " the whole " + (upright ? "upright" : "wide") + " picture of a film, and people have to see at once what it is. A real photograph with one clear subject, good light and clean, natural colours (no yellow, green or grey cast, nothing murky or old; food looks fresh), that still shows it when it is cut to that shape. No words laid over it (a maker's name on the thing itself is fine), no frame, no drawing, no collage. A picture that only shares a word with it doesn't count. Of several good ones take one on which no child's face can be recognised. Answer with its number and, after a comma, what is seen in it in at most eight words. Answer only 0 if none of them " + (loose ? "would do" : "really shows it") + ".", "", new List<ImageData> { ImageTools.Encode(sheet, 1560) }, "Choosing the photographs", false, 1);
                Match m = Regex.Match(said ?? "", @"\d{1,2}");
                int n;
                if (!m.Success || !int.TryParse(m.Value, out n)) return 0;
                if (n < 1 || n > l.Count) return -1;
                shows = Regex.Replace(said.Substring(m.Index + m.Length), @"^[\s.:,)*\u2013\u2014-]+", "").Trim();
                return n - 1;
            }
        }

        static int Choose(ToolContext ctx, string what, List<FoundPicture> l, bool upright, bool loose, out string shows)
        {
            Dictionary<string, string> used = ctx.Session.FilmUsed;
            string me = Key(what);
            for (int turn = 0; ; turn++)
            {
                lock (used)
                {
                    List<FoundPicture> free = l.FindAll(delegate(FoundPicture p) { string by; return !used.TryGetValue(p.Page, out by) || by == me; });
                    if (free.Count > 0 && free.Count < l.Count) { l.Clear(); l.AddRange(free); }
                }
                int n = Pick(ctx, what, l, upright, loose, out shows);
                if (n < 0) return n;
                lock (used)
                {
                    string by;
                    if (!used.TryGetValue(l[n].Page, out by)) { used[l[n].Page] = me; return n; }
                    if (by == me || turn > 0) return n;
                }
            }
        }

        static List<FoundPicture> Others(ToolContext ctx, string what, bool upright, bool cut)
        {
            List<FoundPicture> l = new List<FoundPicture>();
            string said = SecondLook.Ask(ctx, "You find photographs with a picture search, which goes by the words in titles and descriptions.", "There is no good photograph under: " + what + ". Under which other plain words could photographs be filed that show the same thing, or something that says the same at first sight? For a jar of coins that is: piggy bank, savings jar, tip jar, coins. " + (cut ? "The thing will be cut out, so it has to lie or stand alone on a plain ground. " : "") + "Answer only with three searches of one to three English words, the best first, separated by commas.", "", null, "Choosing the photographs", false, 1);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int n = 0;
            foreach (string s in Regex.Split(said ?? "", @"[,;\n]+"))
            {
                string q = Regex.Replace(s, @"^[\s\d.)*""'-]+|[\s.""']+$", "");
                if (q.Length < 3 || q.Length > 40 || q.Split(' ').Length > 5 || Key(q) == Key(what)) continue;
                if (n++ == 3 || ctx.Ct.IsCancelled) break;
                bool part;
                List<FoundPicture> some = PictureSearch.Find(q, false, ctx.Ct, out part, ctx.Session.FreeOnly, ctx.Quiet as BrowserPane);
                some = cut ? PictureSearch.Lone(q, some, ctx.Ct, ctx.Session.FreeOnly, ctx.Quiet as BrowserPane) : Filling(some, upright);
                for (int i = 0; i < some.Count && i < 5; i++) if (seen.Add(some[i].Page)) l.Add(some[i]);
            }
            return l;
        }

        static byte[] CutOut(ToolContext ctx, byte[] data, string what, out int grade)
        {
            grade = 0;
            using (MemoryStream ms = new MemoryStream(data))
            using (Bitmap all = new Bitmap(ms))
            {
                double k = Math.Min(1, 1500 / (double)Math.Max(all.Width, all.Height));
                using (Bitmap pic = new Bitmap(Math.Max(1, (int)(all.Width * k)), Math.Max(1, (int)(all.Height * k)), System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(pic)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(all, new Rectangle(0, 0, pic.Width, pic.Height)); }
                    double[] box = PictureSearch.Inside(pic) ?? SecondLook.Box(ctx, ImageTools.Encode(pic, 1024)) ?? new[] { 0.03, 0.03, 0.94, 0.94 };
                    double share;
                    if (Workspace.Cutout.Best(pic, box[0], box[1], box[2], box[3], delegate(string phase) { if (ctx.Ui != null) ctx.Ui.Phase(phase); }, ctx.Ct, out share) != null || share < 0.015 || share > 0.92) return null;
                    int W = pic.Width, H = pic.Height, x0 = W, y0 = H, x1 = -1, y1 = -1, side = 0, top = 0;
                    System.Drawing.Imaging.BitmapData d = pic.LockBits(new Rectangle(0, 0, W, H), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    int[] p = new int[W * H];
                    try { System.Runtime.InteropServices.Marshal.Copy(d.Scan0, p, 0, p.Length); } finally { pic.UnlockBits(d); }
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                        {
                            if ((p[y * W + x] >> 24 & 255) < 40) continue;
                            x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                            if (x == 0 || x == W - 1) side++;
                            if (y == 0 || y == H - 1) top++;
                        }
                    if (x1 - x0 < 60 || y1 - y0 < 60 || side > (y1 - y0) * 0.15 || top > (x1 - x0) * 0.15) return null;
                    Rectangle r = new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
                    using (Bitmap one = pic.Clone(r, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        grade = 4;
                        using (Bitmap shown = new Bitmap(r.Width + 80, r.Height + 80, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                        {
                            using (Graphics g = Graphics.FromImage(shown)) { g.Clear(Color.FromArgb(214, 84, 190)); g.DrawImage(one, new Rectangle(40, 40, r.Width, r.Height)); }
                            string said = SecondLook.Ask(ctx, "You check cut-out photographs before they are printed small on another ground.", "This should be " + what + ", cut out of its photograph along its outline; the pink is the new ground. Give a mark. 5: the whole thing, clean. 4: small flaws at the edge or a little shadow that nobody notices at small size. 3: visible flaws, but at once seen as what it is. 2: a part is missing, a piece of the old ground is still there, or at the size of a thumbnail people would take it for something else, like a dark square loaf for a brick. 1: something else, or several things. Answer only with the mark.", "", new List<ImageData> { ImageTools.Encode(shown, 900) }, "Cutting " + what + " out of its photograph", true, 1);
                            Match m = Regex.Match(said ?? "", "[1-5]");
                            if (m.Success) grade = m.Value[0] - '0';
                        }
                        using (MemoryStream made = new MemoryStream()) { one.Save(made, System.Drawing.Imaging.ImageFormat.Png); return made.ToArray(); }
                    }
                }
            }
        }

        static List<int> Order(ToolContext ctx, string what, List<FoundPicture> l)
        {
            List<int> order = new List<int>();
            if (ctx.Cfg.Vision && SecondLook.Able(ctx))
                using (Bitmap sheet = PictureSearch.Sheet(l, 1, ctx.Ct))
                {
                    string said = SecondLook.Ask(ctx, "You are the picture editor of a film.", "Out of one of these numbered photographs this will be cut out along its outline, to lie alone on another ground: " + what + ". Which are best for that? The thing is seen whole, nothing lies over it and none of it is outside the picture, there is one of it, it is sharp, and what lies behind it is plain and of another colour, best white or black. It has the shape and the colour people have in their head when they hear the word, so that everybody knows it at once, small and many times over: a loaf of bread is golden and round at its ends, a dark square one looks like a brick. It may be another kind of the same thing. Answer with up to five numbers, the best first, separated by commas. Answer only 0 if the thing isn't in any of them.", "", new List<ImageData> { ImageTools.Encode(sheet, 1560) }, "Choosing the photographs", false, 1);
                    foreach (Match m in Regex.Matches(said ?? "", @"\b\d{1,2}\b"))
                    {
                        int n = int.Parse(m.Value, CultureInfo.InvariantCulture);
                        if (n == 0 && order.Count == 0) return order;
                        if (n >= 1 && n <= l.Count && !order.Contains(n - 1) && order.Count < 5) order.Add(n - 1);
                    }
                }
            for (int i = 0; order.Count == 0 && i < Math.Min(4, l.Count); i++) order.Add(i);
            return order;
        }

        static string OneThing(ToolContext ctx, string what, out FoundPicture best, out byte[] data)
        {
            bool part;
            best = null;
            data = null;
            int held = 0;
            List<FoundPicture> l = PictureSearch.Lone(what, PictureSearch.Find(what, Regex.IsMatch(what, @"\b\p{Lu}"), ctx.Ct, out part, ctx.Session.FreeOnly, ctx.Quiet as BrowserPane), ctx.Ct, ctx.Session.FreeOnly, ctx.Quiet as BrowserPane);
            for (int round = 0; round < 2 && held < 4 && !ctx.Ct.IsCancelled; round++)
            {
                if (round == 1) { if (held > 0 || !ctx.Cfg.Vision || !SecondLook.Able(ctx)) break; l = Others(ctx, what, false, true); }
                if (l.Count > 12) l.RemoveRange(12, l.Count - 12);
                if (l.Count == 0) continue;
                foreach (int n in Order(ctx, what, l))
                {
                    if (ctx.Ct.IsCancelled) return "stopped";
                    string told, trouble;
                    int grade = 0;
                    byte[] raw = PictureSearch.Fetch(l[n], 1800, ctx.Ct, out told, out trouble), one = null;
                    if (raw != null) one = CutOut(ctx, raw, what, out grade);
                    if (one == null || grade <= held || grade < 3) continue;
                    held = grade;
                    best = l[n].Copy();
                    data = one;
                    if (held >= 4) break;
                }
            }
            if (ctx.Ct.IsCancelled) return "stopped";
            return data != null ? null : l.Count == 0 && part ? "the picture libraries are busy, try once more in a minute" : "it could not be cut out cleanly of any photograph. Name another single thing that says the same (seen whole, with a plain outline), or take the whole photograph without data-cut; film.pile lays whole photographs too, best with tidy: true";
        }

        static string Best(ToolContext ctx, string what, bool upright, out FoundPicture best, out byte[] data, out string shows)
        {
            bool part;
            best = null;
            data = null;
            List<FoundPicture> l = Filling(PictureSearch.Find(what, Regex.IsMatch(what, @"\b\p{Lu}"), ctx.Ct, out part, ctx.Session.FreeOnly, ctx.Quiet as BrowserPane), upright);
            int pick = Choose(ctx, what, l, upright, false, out shows);
            if (pick < 0)
            {
                List<FoundPicture> more = Filling(PictureSearch.More(what, l, ctx.Ct, ctx.Session.FreeOnly, ctx.Quiet as BrowserPane), upright);
                if (more.Count > 0) { l = more; pick = Choose(ctx, what, l, upright, false, out shows); }
            }
            if (pick < 0 && ctx.Cfg.Vision && SecondLook.Able(ctx) && !ctx.Ct.IsCancelled)
            {
                List<FoundPicture> others = Others(ctx, what, upright, false);
                if (others.Count > 0) { l = others; pick = Choose(ctx, what, l, upright, true, out shows); }
            }
            if (pick < 0) return l.Count == 0 ? part ? "the picture libraries are busy, try once more in a minute" : "there is no photograph of it. Name the thing itself in one to three plain words, or do without a photograph here" : "none of the photographs shows it. Name what can be seen in one to three other plain words, or do without a photograph here";
            best = l[pick].Copy();
            string told, trouble;
            data = PictureSearch.Fetch(best, upright ? 1700 : 2400, ctx.Ct, out told, out trouble);
            return data == null ? trouble ?? "it could not be downloaded" : null;
        }

        static byte[] Evened(byte[] data)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream(data))
                using (Bitmap b = new Bitmap(ms, true))
                using (Bitmap even = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(even)) g.DrawImage(b, new Rectangle(0, 0, b.Width, b.Height));
                    Grade light = new Grade();
                    light.Measure(even);
                    if (Math.Abs(light.Light) + Math.Abs(light.Contrast) + Math.Abs(light.Warmth) + Math.Abs(light.Tint) < 0.08) return data;
                    light.Apply(even);
                    using (MemoryStream to = new MemoryStream())
                    using (EncoderParameters ep = new EncoderParameters(1))
                    {
                        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                        even.Save(to, Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo c) { return c.MimeType == "image/jpeg"; }), ep);
                        return to.ToArray();
                    }
                }
            }
            catch (ArgumentException) { return data; }
            catch (ExternalException) { return data; }
        }

        static string Photograph(ToolContext ctx, string wish, bool upright)
        {
            bool cut = wish.StartsWith(Alone, StringComparison.Ordinal);
            string what = Plainly(wish), shows = null, no;
            FoundPicture best;
            byte[] data;
            no = cut ? OneThing(ctx, what, out best, out data) : Best(ctx, wish, upright, out best, out data, out shows);
            if (no != null) return no;
            if (!cut) data = Evened(data);
            lock (ctx.Session.FilmPhotos)
            {
                ToolOutcome fail;
                string name = PictureSearch.FileName(best), full = null, ext = cut ? ".png" : ".jpg";
                if (cut) name = Path.GetFileNameWithoutExtension(name) + "-cut.png";
                for (int i = 1; i < 50; i++)
                {
                    full = Output(ctx, Path.Combine("img", i == 1 ? name : Path.GetFileNameWithoutExtension(name) + "-" + i + ext), null, out fail);
                    if (full == null) return fail.Text;
                    if (!File.Exists(full) || new FileInfo(full).Length == data.Length) break;
                }
                File.WriteAllBytes(full, data);
                ctx.Changes.Part(full, true);
                ctx.Session.FilmPhotos[Key(wish)] = new SavedPicture { File = full, From = best, Shows = shows };
            }
            return null;
        }

        static string Shown(ToolContext ctx, string image, List<string> trouble, string where)
        {
            SavedPicture p;
            if (!Described(ctx, image)) return FileFor(ctx, image, trouble, where);
            lock (ctx.Session.FilmPhotos) return ctx.Session.FilmPhotos.TryGetValue(Key(image), out p) ? p.File : null;
        }

        static string Illustrated(ToolContext ctx, string html)
        {
            return Wanted.Replace(html, delegate(Match m)
            {
                SavedPicture p;
                lock (ctx.Session.FilmPhotos) if (!ctx.Session.FilmPhotos.TryGetValue(Key(Wish(m)), out p)) return m.Value;
                string tag = Regex.Replace(m.Value, @"\s+src\s*=\s*(""[^""]*""|'[^']*'|[^\s>]+)", "", RegexOptions.IgnoreCase);
                return tag.Insert(4, " src=\"" + new Uri(p.File).AbsoluteUri + "\"");
            });
        }

        static void Owe(ToolContext ctx, FilmJob job)
        {
            List<string> free = new List<string>(), seen = new List<string>();
            foreach (KeyValuePair<string, SavedPicture> found in ctx.Session.FilmPhotos)
            {
                SavedPicture p = found.Value;
                bool used = job.Scenes.Exists(delegate(Scene s) { return s.Image == p.File || s.Second == p.File || s.Overs.Exists(delegate(Over o) { return o.Scene != null && o.Scene.Image == p.File; }); });
                if (!used)
                {
                    List<string> pages = new List<string>();
                    foreach (Scene s in job.Scenes) { if (s.Page != null) pages.Add(s.Page); if (s.Top != null) pages.Add(s.Top); foreach (Over o in s.Overs) if (o.Page != null) pages.Add(o.Page); }
                    foreach (string f in pages) if (!used) foreach (Match m in Wanted.Matches(File.ReadAllText(f))) { SavedPicture q; if (ctx.Session.FilmPhotos.TryGetValue(Key(Wish(m)), out q) && q.File == p.File) used = true; }
                }
                if (!used) continue;
                if (!p.Told && !string.IsNullOrEmpty(p.Shows)) { p.Told = true; seen.Add("\"" + OfficeXml.Short(Plainly(found.Key), 50) + "\" shows " + OfficeXml.Short(p.Shows.TrimEnd('.'), 90)); }
                if (p.From.Rights.Length == 0 || !ctx.Session.FreeOnly) continue;
                string told = p.From.Credit + ", " + p.From.Page;
                if (p.From.Owed) { if (!job.Credits.Contains(told)) job.Credits.Add(told); }
                else free.Add("\"" + OfficeXml.Short(p.From.Title, 50) + "\"" + (p.From.By.Length > 0 ? " by " + p.From.By : ""));
            }
            if (seen.Count > 0) job.Notes.Add("Photographs found: " + string.Join("; ", seen.ToArray()) + ".");
            if (free.Count > 0) job.Notes.Add("Free photographs in the public domain: " + string.Join("; ", free.ToArray()) + ".");
        }
    }

    static class FilmKept
    {
        public static object Of(AgentSession s)
        {
            Dictionary<string, object> calls = new Dictionary<string, object>();
            lock (s.FilmWritten) foreach (KeyValuePair<string, string> kv in s.FilmWritten) calls[kv.Key] = kv.Value;
            List<object> photos = new List<object>();
            lock (s.FilmPhotos)
                foreach (KeyValuePair<string, SavedPicture> kv in s.FilmPhotos)
                {
                    FoundPicture p = kv.Value.From;
                    photos.Add(Json.O("k", kv.Key, "f", Program.ToStored(kv.Value.File) ?? "", "s", kv.Value.Shows ?? "", "t", p.Title, "b", p.By, "r", p.Rights, "u", p.RightsUrl, "p", p.Page, "o", p.From));
                }
            return calls.Count + photos.Count == 0 ? null : Json.O("calls", calls, "last", s.LastFilm ?? "", "photos", photos);
        }

        public static void Into(AgentSession s, object o)
        {
            Dictionary<string, object> calls = Json.Get(o, "calls") as Dictionary<string, object>;
            if (calls != null)
                foreach (KeyValuePair<string, object> kv in calls)
                {
                    Dictionary<string, object> c = kv.Value is string ? Json.TryParse((string)kv.Value) as Dictionary<string, object> : null;
                    if (c == null) continue;
                    s.FilmCalls[kv.Key] = c;
                    lock (s.FilmWritten) s.FilmWritten[kv.Key] = (string)kv.Value;
                }
            string last = Json.Str(o, "last");
            if (!string.IsNullOrEmpty(last) && s.FilmCalls.ContainsKey(last)) s.LastFilm = last;
            foreach (object p in Json.List(o, "photos") ?? new List<object>())
            {
                string key = Json.Str(p, "k"), file = Program.FromStored(Json.Str(p, "f"));
                if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(file)) continue;
                lock (s.FilmPhotos) s.FilmPhotos[key] = new SavedPicture { File = file, Shows = Json.Str(p, "s"), Told = true, From = new FoundPicture { Title = Json.Str(p, "t") ?? "", By = Json.Str(p, "b") ?? "", Rights = Json.Str(p, "r") ?? "", RightsUrl = Json.Str(p, "u") ?? "", Page = Json.Str(p, "p") ?? "", From = Json.Str(p, "o") ?? "" } };
            }
        }
    }
}
