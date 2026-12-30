using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using MinGent.Workspace;

namespace MinGent
{
    partial class EditMediaTool
    {
        sealed class FilmMusic
        {
            public string Path, Find, Credit;
            public double From, Volume = 1;
            public MusicTrack Track;
        }

        sealed class FilmSound
        {
            public string Path, Find, Name;
            public double At, From, Length = -1, Volume = 1, FadeIn, FadeOut;
            public int Scene = -1;
            public bool Speaks;
        }

        sealed class FilmJob
        {
            public List<Scene> Scenes = new List<Scene>();
            public MediaPlan Plan;
            public FilmMusic Music;
            public bool Spoken, Aside, Upright, Shorter, Weak, Stills;
            public double Under = 1e9;
            public string Temp, Html, Name = "", Voice, Tone, Fonts, Size;
            public double Seconds, Fps, Most;
            public string Final;
            public bool Still, Gif;
            public int Tick, GifWidth, GifHeight;
            public List<object> Times = new List<object>();
            public readonly List<string> Trouble = new List<string>(), Notes = new List<string>(), Credits = new List<string>(), Faults = new List<string>(), Flash = new List<string>(), Left = new List<string>();
            public readonly List<Line> Read = new List<Line>();
            public readonly List<object> Captions = new List<object>(), Colours = new List<object>(), Bleep = new List<object>();
            public readonly List<string> Bleeped = new List<string>();
            public readonly List<Layer> Layers = new List<Layer>();
            public readonly List<FilmSound> Effects = new List<FilmSound>();
            public readonly Dictionary<string, int> Used = new Dictionary<string, int>();
            public readonly Dictionary<string, string> Spelling = new Dictionary<string, string>();
            public Func<bool> Stop;
            public CancelToken Ct;
            public Action<string> Phase;

            public int No(int k) { return k < Scenes.Count ? Scenes[Math.Max(0, k)].No : k - Scenes.Count < Layers.Count ? Layers[k - Scenes.Count].No : 0; }

            public string File(int k) { return Path.GetFileName(k < Scenes.Count ? Scenes[k].Page : Layers[k - Scenes.Count].Page); }

            public double At(int k) { return k < Scenes.Count ? Scenes[k].At : Json.Num(Times[k], "at"); }

            public bool Paged
            {
                get { return !Plan.AudioOnly && (Captions.Count > 0 || Layers.Count > 0 || Scenes.Exists(delegate(Scene s) { return s.Clip == null || s.J.ContainsKey("text") || s.J.ContainsKey("line") || s.J.ContainsKey("name") || s.J.ContainsKey("captions"); })); }
            }
        }

        static readonly string[] FilmFaces =
        {
            "Archivo 800, Archivo 400 600", "Big Shoulders 800, Libre Franklin 400 600", "Libre Franklin 900, Libre Franklin 400 600", "Familjen Grotesk 700, Familjen Grotesk 400 600", "Zilla Slab 700, Fira Sans 400 600",
            "Chivo 900, Chivo 400 600", "Jost 700, Jost 400 600", "Work Sans 800, Work Sans 400 600", "Overpass 900, Overpass 400 600", "Archivo Narrow 700, Source Sans 3 400 600"
        };

        static string Sec(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        ToolOutcome Film(ToolContext ctx, Dictionary<string, object> a, List<Dictionary<string, object>> list, string output)
        {
            FilmJob job = new FilmJob { Name = S(a, "name") ?? "", Voice = S(a, "voice"), Tone = S(a, "tone"), Fonts = S(a, "fonts"), Size = S(a, "size"), Fps = D(a, "fps", 0), Shorter = OfficeArgs.Bool(a, "cut_pauses") };
            object right;
            if (a.TryGetValue("spelling", out right) && right is string) right = Json.TryParse((string)right);
            if (right is Dictionary<string, object>) foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)right) if (kv.Key.Trim().Length > 0 && kv.Value != null) job.Spelling[kv.Key.Trim()] = Convert.ToString(kv.Value, CultureInfo.InvariantCulture).Trim();
            foreach (Dictionary<string, object> e in list) if (!a.ContainsKey("cut_pauses") && OfficeArgs.Bool(e, "cut_pauses")) job.Shorter = true;
            if (a.ContainsKey("free")) ctx.Session.FreeOnly = OfficeArgs.Bool(a, "free") && DesignTool.FreeAsked(ctx);
            job.Ct = ctx.Ct;
            job.Stop = delegate { return ctx.Ct != null && ctx.Ct.IsCancelled; };
            job.Phase = delegate(string p) { ctx.Ui.Phase(p); };
            if (list.Count == 0) throw new MediaException("clips is empty");
            if (list.Count > 200) throw new MediaException("at most 200 clips");
            string kind = Path.GetExtension(output).ToLowerInvariant();
            job.Final = output;
            job.Stills = WantsStills(ctx);
            job.Gif = kind == ".gif";
            job.Still = kind == ".jpg" || kind == ".jpeg" || kind == ".png";
            job.Most = Math.Max(0, Num(a, "max_mb", 0));
            MediaPlan plan = job.Plan = new MediaPlan { Output = output, AudioOnly = kind != ".mp4" && !job.Gif && !job.Still };
            BrowserPane pane = null, mine = ctx.Browser as BrowserPane;
            try
            {
                Missing(ctx, a, list, job.Trouble);
                if (job.Trouble.Count == 0) Photographs(ctx, list, job.Size, job.Trouble);
                if (job.Trouble.Count == 0) FromWeb(ctx, a, list, job.Trouble);
                if (job.Trouble.Count > 0) return Wrong(job);
                for (int i = 0; i < list.Count; i++) job.Scenes.Add(ReadScene(ctx, list[i], i, list.Count, job.Trouble, plan.AudioOnly));
                Owe(ctx, job);
                Extras(ctx, a, job);
                string tired = job.Fonts == null ? null : WebFonts.Tired(ctx, job.Fonts);
                if (tired != null) job.Trouble.Add(tired);
                if (job.Still && (job.Scenes.Count > 1 || !Unworded(job) || job.Scenes[0].Clip == null)) job.Trouble.Add("a picture is one moment of one recording: a single clip with path and from, without words. For a picture with words use design");
                if (plan.AudioOnly && job.Scenes.Exists(delegate(Scene s) { return s.Clip == null ? s.Say.Length == 0 : s.Clip.Kind != "video"; })) job.Trouble.Add("a sound file is made from recordings and from words to say");
                foreach (Scene s in job.Scenes)
                {
                    foreach (string p in new[] { s.Script == null ? s.Page : null, s.Top, s.ScriptFile }) if (p != null) ctx.Session.FilmPages.Add(p);
                    foreach (Over o in s.Overs) if (o.Page != null) ctx.Session.FilmPages.Add(o.Page);
                }
                if (job.Trouble.Count > 0) return Wrong(job);
                job.Temp = Path.Combine(Path.GetTempPath(), "mingent-film-" + Guid.NewGuid().ToString("N").Substring(0, 12));
                Directory.CreateDirectory(job.Temp);
                if (job.Gif) plan.Output = Path.Combine(job.Temp, "film.mp4");
                foreach (string old in Directory.GetDirectories(Path.GetTempPath(), "mingent-film-*")) if (old != job.Temp && Directory.GetCreationTimeUtc(old) < DateTime.UtcNow.AddHours(-6)) try { Directory.Delete(old, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                job.Phase("Reading the clips");
                MediaThread.Run<bool>(delegate { Probe(ctx, job); return true; }, job.Stop);
                if (job.Trouble.Count > 0) return Wrong(job);
                Voiced(job);
                Told(ctx, job);
                Pictures(ctx, job);
                if (job.Trouble.Count > 0) return Wrong(job);
                FindSounds(ctx, job);
                if (job.Trouble.Count > 0) return Wrong(job);
                if (job.Music != null)
                {
                    job.Phase("Listening to the music");
                    string none;
                    job.Music.Track = MusicTrack.Read(job.Music.Path, job.Music.From, ctx.Ct, out none);
                    if (job.Music.Track == null) return ToolOutcome.Fail(none);
                }
                if (job.Paged)
                {
                    if (mine == null || !mine.Available) return ToolOutcome.Fail("Titles, captions and designed scenes are filmed in Mingent's browser, and there is none on this PC (Microsoft Edge WebView2 is missing). Joining and cutting recordings works without it.");
                    pane = mine.Studio ?? mine.Backstage;
                    string bad = Compose(ctx, job, pane);
                    if (bad != null) return ToolOutcome.Fail(bad);
                    if (job.Trouble.Count > 0) return Wrong(job);
                }
                else { Flashes(job); Sequence(job); }
                if (job.Still) return Snap(ctx, job);
                object asked;
                bool first = ctx.Session.Films.Add(output.ToLowerInvariant()), draft = !plan.AudioOnly && (a.TryGetValue("draft", out asked) && asked != null ? OfficeArgs.Bool(a, "draft") : (first || ctx.Session.FilmBoards.Contains(output)) && Worth(job));
                if (!draft) return Shoot(ctx, job, pane);
                ctx.Session.FilmBoards.Add(output);
                ToolOutcome board = Board(ctx, job, pane, a);
                if (!board.Error && job.Html != null) ctx.Session.FilmSeen[job.Final.ToLowerInvariant()] = Alike(job);
                return board;
            }
            finally
            {
                if (pane != null && pane != mine) pane.Retire();
                plan.Dispose();
                try { if (job.Temp != null) Directory.Delete(job.Temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                ctx.Ui.Phase("");
            }
        }

        static void Missing(ToolContext ctx, Dictionary<string, object> a, List<Dictionary<string, object>> list, List<string> trouble)
        {
            List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < list.Count; i++)
                foreach (string k in new[] { "path", "page", "image" }) if (!list[i].ContainsKey("script")) l.Add(new KeyValuePair<string, string>("clip " + (i + 1) + ": ", list[i].ContainsKey(k) ? list[i][k] as string : null));
            object m;
            if (a.TryGetValue("music", out m) && m is Dictionary<string, object>) l.Add(new KeyValuePair<string, string>("music: ", Str((Dictionary<string, object>)m, "path", "file")));
            foreach (Dictionary<string, object> e in Objects(a, "sounds")) l.Add(new KeyValuePair<string, string>("sound: ", Str(e, "path", "file")));
            foreach (KeyValuePair<string, string> k in l)
            {
                if (string.IsNullOrEmpty(k.Value) || Material.Is(k.Value)) continue;
                string lost = Material.Lost(k.Value), err, full = lost != null || !Regex.IsMatch(k.Value, @"\.\w{2,5}\s*$") ? null : AgentPaths.Resolve(k.Value.Trim(), ctx.Workspace, out err);
                if (lost == null && full != null && !File.Exists(full) && !Directory.Exists(full)) lost = "file not found: " + full;
                if (lost != null && !trouble.Contains(k.Key + lost)) trouble.Add(k.Key + lost);
            }
        }

        static bool Piece(ToolContext ctx, FilmJob job)
        {
            string known = job.Final.ToLowerInvariant();
            int turns;
            ctx.Session.FilmDrafts.TryGetValue(known, out turns);
            ctx.Session.FilmDrafts[known] = turns + 1;
            return turns == 0 && job.Scenes.Count < 4 && job.Plan.Total < 12;
        }

        static ToolOutcome Wrong(FilmJob job) { return ToolOutcome.Fail(string.Join("\n", job.Trouble.ToArray()) + "\nPut this right and send the call again."); }

        static bool Worth(FilmJob job)
        {
            int pages = 0;
            foreach (Scene s in job.Scenes) if (s.Clip == null || s.J.ContainsKey("text")) pages++;
            return pages > 0 || job.Layers.Count > 0;
        }

        void Extras(ToolContext ctx, Dictionary<string, object> a, FilmJob job)
        {
            foreach (object c in ListOf(a, "colours", "colors")) { string s = Convert.ToString(c, CultureInfo.InvariantCulture).Trim(); if (s.Length > 0) job.Colours.Add(s); }
            List<string> worn = new List<string>();
            foreach (object c in job.Colours) try { string hex = c.ToString(), kind = Shades.Worn(ColorTranslator.FromHtml(hex)); if (kind.Length > 0) worn.Add(hex + " (" + kind + ")"); } catch (Exception) { }
            if (worn.Count > 0) job.Flash.Add("colours has " + string.Join(", ", worn.ToArray()) + ". Cream and brown make it look generated: white, a real black and one strong colour of the subject instead (unless the user asked for these)");
            foreach (Dictionary<string, object> e in Objects(a, "sounds"))
            {
                FilmSound s = new FilmSound { Path = Str(e, "path", "file"), Find = Str(e, "find", "search"), Name = Str(e, "name", "sound"), Volume = Math.Max(0, Math.Min(3, Num(e, "volume", 1))), FadeIn = Time(e, "fade_in", 0), FadeOut = Time(e, "fade_out", 0), From = Time(e, "from", 0), At = Time(e, "at", Time(e, "time", 0)) };
                double to = Time(e, "to", -1), nr = Num(e, "scene", Num(e, "clip", 0));
                s.Length = to > s.From ? to - s.From : Time(e, "seconds", -1);
                if (Material.Is(s.Path))
                {
                    WebFile w = Material.Known(s.Path, "sound", s.From, s.From + Math.Max(0.5, s.Length)) ?? Material.Longest(s.Path, "sound", s.From);
                    if (w == null) { job.Trouble.Add("sound " + s.Path + " could not be loaded"); continue; }
                    s.Path = w.File;
                    s.From = Math.Max(0, s.From - w.Shift);
                }
                else if (s.Path != null) s.Path = FileFor(ctx, s.Path, job.Trouble, "sound " + s.Path + ": ");
                else if (s.Find == null && s.Name == null) { job.Trouble.Add("each sound needs path, find (what to hear) or name"); continue; }
                if (nr < 0 || nr > job.Scenes.Count) { job.Trouble.Add("there is no clip " + nr + " for a sound; there are " + job.Scenes.Count); continue; }
                s.Scene = (int)nr - 1;
                job.Effects.Add(s);
            }
            object v;
            if (a.TryGetValue("music", out v) && v != null && !(v is bool))
            {
                Dictionary<string, object> e = v as Dictionary<string, object>;
                string words = v as string;
                if (words != null) e = Material.Is(words) || Regex.IsMatch(words.Trim(), @"\.(mp3|wav|m4a|aac|flac|ogg|opus|wma|mp4)$", RegexOptions.IgnoreCase) ? Json.O("path", words) : Json.O("find", words);
                string p = Str(e, "path", "file");
                FilmMusic m = new FilmMusic { From = Time(e, "from", 0), Volume = Math.Max(0, Math.Min(2, Num(e, "volume", 1))), Find = Str(e, "find", "search", "style", "mood") };
                if (Material.Is(p))
                {
                    WebFile w = Material.Longest(p, "sound", m.From);
                    if (w == null) job.Trouble.Add("music: " + p + " could not be loaded");
                    else { m.Path = w.File; m.From = Math.Max(0, m.From - w.Shift); }
                }
                else if (p != null) m.Path = FileFor(ctx, p, job.Trouble, "music: ");
                if (p != null || m.Find != null) job.Music = m;
                else if (e != null && e.Count > 0) job.Trouble.Add("music needs path or find");
            }
            Mark(ctx, a, job);
            if (!a.TryGetValue("captions", out v) || v == null) return;
            string cs = v as string;
            if (cs != null && Regex.IsMatch(cs.Trim(), "^(file|srt|beside|separate)$", RegexOptions.IgnoreCase)) { job.Spoken = job.Aside = true; return; }
            if (v is bool ? (bool)v : cs != null && Regex.IsMatch(cs.Trim(), "^(spoken|auto|automatic|true|yes|on|speech|voice)$", RegexOptions.IgnoreCase)) { job.Spoken = true; return; }
            if (v is bool || cs != null && Regex.IsMatch(cs.Trim(), "^(false|none|no|off)$", RegexOptions.IgnoreCase)) return;
            List<MediaPlan.Caption> l = new List<MediaPlan.Caption>();
            if (cs != null && !cs.TrimStart().StartsWith("[", StringComparison.Ordinal))
            {
                string text = cs;
                if (cs.IndexOf("-->", StringComparison.Ordinal) < 0)
                {
                    string sp = FileFor(ctx, cs.Trim(), job.Trouble, "captions: ");
                    if (sp == null) return;
                    text = File.ReadAllText(sp);
                }
                l.AddRange(MinGent.Captions.Srt(text));
                if (l.Count == 0) job.Trouble.Add("the captions file has no timed lines");
            }
            else
                foreach (Dictionary<string, object> e in Objects(a, "captions"))
                {
                    string t = Narrator.Clean((Str(e, "text") ?? "").Replace("\\n", " ").Replace('\n', ' '));
                    if (t.Length == 0) continue;
                    double from = Time(e, "from", Time(e, "at", 0)), to = Time(e, "to", from + Time(e, "seconds", 3));
                    if (to <= from) job.Trouble.Add("a caption's to must come after its from");
                    l.Add(new MediaPlan.Caption { Text = t, From = from, To = to });
                }
            foreach (MediaPlan.Caption c in l) job.Captions.Add(Json.O("from", c.From, "to", c.To, "text", Regex.Replace(c.Text, @"\s+", " ")));
        }

        static Bitmap Upright(Bitmap f, int rotation, int most)
        {
            bool turn = rotation == 90 || rotation == 270;
            double sw = turn ? f.Height : f.Width, sh = turn ? f.Width : f.Height, k = Math.Min(1, most / Math.Max(sw, sh));
            int w = Math.Max(1, (int)Math.Round(sw * k)), h = Math.Max(1, (int)Math.Round(sh * k));
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b)) Turned(g, f, rotation, w, h, InterpolationMode.HighQualityBicubic);
            return b;
        }

        internal static void Turned(Graphics g, Bitmap f, int rotation, int w, int h, InterpolationMode how)
        {
            bool turn = rotation == 90 || rotation == 270;
            g.InterpolationMode = how;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(w / 2f, h / 2f);
            if (rotation != 0) g.RotateTransform(-rotation);
            float fw = turn ? h : w, fh = turn ? w : h;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                PointF[] to = { new PointF(-fw / 2, -fh / 2), new PointF(fw / 2, -fh / 2), new PointF(-fw / 2, fh / 2) };
                g.DrawImage(f, to, new RectangleF(0, 0, f.Width, f.Height), GraphicsUnit.Pixel, ia);
            }
            g.ResetTransform();
        }

        static void SaveJpeg(Bitmap b, string file, long quality)
        {
            ImageCodecInfo jpeg = Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo c) { return c.FormatID == ImageFormat.Jpeg.Guid; });
            using (EncoderParameters p = new EncoderParameters(1)) { p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality); b.Save(file, jpeg, p); }
        }

        static Dictionary<string, object> Kept(FilmJob job, Bitmap b, string name, bool sharp)
        {
            string file = Path.Combine(job.Temp, name + (sharp ? ".png" : ".jpg"));
            if (sharp) b.Save(file, ImageFormat.Png); else SaveJpeg(b, file, 95);
            return Json.O("src", new Uri(file).AbsoluteUri, "w", b.Width, "h", b.Height, "small", PageComposer.Small(b, ImageFormat.Jpeg));
        }

        static MediaInfo Reads(ToolContext ctx, FilmJob job, Scene s, MediaInfo first)
        {
            MediaPlan.Clip c = s.Clip;
            if (c == null || c.Kind != "video") return first;
            string where = "clip " + s.No + ": " + Path.GetFileName(c.Path);
            c.Info = MediaInfo.Probe(c.Path);
            c.Info.Turn = (360 - c.Turn) % 360;
            c.Info.Mirror = c.Mirror;
            if (c.Crop != null && c.Info.HasVideo) c.Info.Crop = c.Crop.Length == 0 ? Bars(c) : c.Crop;
            if (!job.Plan.AudioOnly && !c.Info.HasVideo) throw new MediaException(where + " has no picture. If it is the good sound of a recording, give that recording as the clip and this file as its sound: the two are lined up by themselves. Other sound goes into sounds or music.");
            if (job.Plan.AudioOnly && !c.Info.HasAudio) throw new MediaException(where + " has no sound");
            double all = c.Info.Seconds;
            if (s.Said != null)
            {
                double[] at = Said(ctx, job, c, s.Said, c.From, c.Length > 0 ? c.From + c.Length : -1, where);
                if (at == null) return first;
                c.From = at[0];
                c.Length = at[1] - at[0];
            }
            if (all > 0 && c.From >= all) throw new MediaException(where + " is only " + MediaSheet.Stamp(all) + " long, so it can't start at " + MediaSheet.Stamp(c.From));
            s.Set = c.Length > 0;
            if (c.Length <= 0 || all > 0 && c.From + c.Length > all + 0.05) c.Length = all - c.From;
            if (c.Length <= 0) throw new MediaException("Windows doesn't know how long " + where + " is; give to");
            return first ?? (c.Info.HasVideo ? c.Info : null);
        }

        static bool Speech(FilmJob job, string path)
        {
            return path != null && File.Exists(path) && MediaThread.Run<bool>(delegate { return MediaInfo.Probe(path).HasAudio && Heard.Of(path, job.Stop, job.Phase).OnlySpeech; }, job.Stop);
        }

        static void Voiced(FilmJob job)
        {
            foreach (FilmSound s in job.Effects) if (s.Path != null && s.Find == null && s.Name == null) s.Speaks = Speech(job, s.Path);
            FilmMusic m = job.Music;
            if (m == null || m.Find != null || !Speech(job, m.Path)) return;
            job.Music = null;
            job.Effects.Insert(0, new FilmSound { Path = m.Path, From = m.From, Volume = m.Volume, Speaks = true });
            job.Notes.Add(Path.GetFileName(m.Path) + " is somebody speaking and no music, so it is heard once from the beginning, as a voice. Music can still go under it (music: {\"find\": \"...\"}).");
        }

        static string Opening(ToolContext ctx)
        {
            foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "user" && !m.Hidden && !string.IsNullOrEmpty(m.Text)) return m.Text.Length > 200 ? m.Text.Substring(0, 200) : m.Text;
            return "";
        }

        static double[] Said(ToolContext ctx, FilmJob job, MediaPlan.Clip c, string said, double from, double to, string where)
        {
            if (!c.Info.HasAudio) throw new MediaException(where + " has no sound, so nothing is said in it");
            Heard h = Heard.Of(c.Path, job.Stop, job.Phase);
            double high = to > 0 ? to : h.Seconds;
            string bad = h.Listen(ctx, from, high, job.Phase), none;
            if (bad != null) throw new MediaException(bad);
            double[] at = Heard.Find(h.Words(from, high), said, from, out none);
            if (at == null) job.Trouble.Add(where + ": " + none + ". Look at the file with path to see what is said.");
            return at;
        }

        static void Format(FilmJob job, MediaInfo first)
        {
            MediaPlan plan = job.Plan;
            if (plan.AudioOnly) return;
            int w, h2;
            if (Sized(job.Size, out w, out h2))
            {
                if (first != null && Unworded(job) && Regex.IsMatch(job.Size.Trim(), @"^(\d+p|4k|uhd|full ?hd|hd)$", RegexOptions.IgnoreCase))
                {
                    double ar = first.ShownWidth / (double)first.ShownHeight;
                    if (!AsItWas(job)) ar = Math.Abs(ar - 16 / 9.0) < 0.11 ? 16 / 9.0 : Math.Abs(ar - 9 / 16.0) < 0.036 ? 9 / 16.0 : ar;
                    int small = Math.Min(w, h2);
                    w = (int)Math.Round(ar >= 1 ? Math.Min(4096, small * ar) : small); h2 = (int)Math.Round(ar >= 1 ? small : Math.Min(4096, small / ar));
                }
            }
            else
            {
                w = 1920; h2 = 1080;
                if (first != null)
                {
                    bool plain = Unworded(job), side2 = job.Scenes.Exists(delegate(Scene s) { return s.Clip != null && s.Clip.Others != null && s.Clip.Others.Exists(delegate(MediaPlan.Beside o) { return o.Place == "left" || o.Place == "right"; }); });
                    double ar = side2 && first.ShownWidth < first.ShownHeight ? 16 / 9.0 : first.ShownWidth / (double)first.ShownHeight, has = Math.Max(first.ShownWidth, first.ShownHeight), side = plain ? Math.Min(4096, Math.Max(has, 128 * Math.Max(ar, 1 / ar))) : Math.Max(1280, Math.Min(1920, has));
                    if (!plain && has > 2000) job.Notes.Add("The recordings are larger than 1080p; size: 4k would keep that, but takes much longer.");
                    if (Math.Abs(ar - 16 / 9.0) < 0.03) { w = (int)side; h2 = (int)Math.Round(side * 9 / 16); }
                    else if (Math.Abs(ar - 9 / 16.0) < 0.02) { h2 = (int)side; w = (int)Math.Round(side * 9 / 16); }
                    else if (ar >= 1) { w = (int)side; h2 = (int)Math.Round(side / ar); }
                    else { h2 = (int)side; w = (int)Math.Round(side * ar); }
                }
            }
            plan.Width = w & ~1; plan.Height = h2 & ~1;
            if (plan.Width < 128 || plan.Height < 128 || w > 4096 || h2 > 4096) throw new MediaException("the size must be between 128 and 4096 pixels on each side");
            job.Upright = plan.Height >= plan.Width * 0.95;
            plan.FpsNum = 30; plan.FpsDen = 1;
            if (job.Gif)
            {
                double most = job.Size == null || job.Size.Trim().Length == 0 ? 640 : Math.Max(plan.Width, plan.Height), k = Math.Min(1, most / Math.Max(plan.Width, plan.Height));
                job.GifWidth = Math.Max(16, (int)Math.Round(plan.Width * k)); job.GifHeight = Math.Max(16, (int)Math.Round(plan.Height * k));
                double twice = Math.Min(1, 2 * k);
                plan.Width = Math.Max(128, (int)Math.Round(plan.Width * twice / 2) * 2); plan.Height = Math.Max(128, (int)Math.Round(plan.Height * twice / 2) * 2);
                job.Tick = job.Fps > 0 ? Math.Max(2, Math.Min(50, (int)Math.Round(100 / job.Fps))) : 6;
                plan.FpsNum = 100; plan.FpsDen = job.Tick;
                plan.Bits = (long)Math.Max(1500000, plan.Width * (double)plan.Height * 35 / job.Tick);
                return;
            }
            if (job.Fps > 0)
            {
                double fps = Math.Max(10, Math.Min(60, job.Fps));
                if (Math.Abs(fps - 29.97) < 0.01) { plan.FpsNum = 30000; plan.FpsDen = 1001; }
                else if (Math.Abs(fps - 59.94) < 0.01) { plan.FpsNum = 60000; plan.FpsDen = 1001; }
                else if (Math.Abs(fps - 23.976) < 0.01) { plan.FpsNum = 24000; plan.FpsDen = 1001; }
                else { plan.FpsNum = (int)Math.Round(fps * 1000); plan.FpsDen = 1000; }
            }
            else if (first != null && first.Fps > (Unworded(job) ? 4 : 14)) { if (first.Fps > 60.5) { plan.FpsNum = 60; plan.FpsDen = 1; } else { plan.FpsNum = first.FpsNum; plan.FpsDen = first.FpsDen; } }
        }

        static void Probe(ToolContext ctx, FilmJob job)
        {
            MediaPlan plan = job.Plan;
            MediaInfo first = null;
            foreach (Scene s in job.Scenes)
            {
                first = Reads(ctx, job, s, first);
                foreach (Over o in s.Overs) if (o.Scene != null) first = Reads(ctx, job, o.Scene, first);
            }
            if (job.Trouble.Count > 0) return;
            Scene lapse = first != null ? null : job.Scenes.Find(delegate(Scene s) { return s.Clip != null && s.Clip.Frames != null; });
            if (lapse != null) using (Workspace.Picture p = Workspace.Picture.Load(lapse.Clip.Path)) first = new MediaInfo { Path = lapse.Clip.Path, Width = p.Width, Height = p.Height };
            Format(job, first);
            foreach (Scene s in job.Scenes)
            {
                Together(ctx, job, s);
                foreach (Over o in s.Overs)
                    if (o.Scene != null)
                    {
                        Together(ctx, job, o.Scene);
                        if (!o.Sync || s.Clip == null || s.Clip.Kind != "video" || o.Scene.Clip == null || o.Scene.Clip.Kind != "video" || job.Trouble.Count > 0) continue;
                        string bad;
                        Over same = s.Overs.Find(delegate(Over x) { return x != o && x.Step != null && x.Scene != null && x.Scene.Clip != null && x.Scene.Clip.Path == o.Scene.Clip.Path; });
                        if (same != null) { o.Step = same.Step; continue; }
                        job.Phase("Lining up the recordings");
                        o.Step = Lined(ctx, s.Clip.Info, s.Clip.From, s.Clip.Length, o.Scene.Clip.Info, out bad);
                        if (bad != null) job.Trouble.Add("clip " + s.No + ": " + bad);
                        else job.Notes.Add("clip " + s.No + ": " + Path.GetFileName(o.Scene.Clip.Path) + " runs in step with " + Path.GetFileName(s.Clip.Path) + ", lined up by the sound.");
                    }
            }
            if (job.Trouble.Count > 0) return;
            Bare(job);
            Brand(job);
            List<string> moved = new List<string>();
            bool exact = job.Still || OneFile(job) || Whole(job);
            foreach (Scene s in job.Scenes)
            {
                if (!exact && s.Said == null && Trimmed(s.Clip)) moved.Add(s.No.ToString(CultureInfo.InvariantCulture));
                foreach (Over o in s.Overs) if (o.Scene != null) Trimmed(o.Scene.Clip);
            }
            if (moved.Count > 0) job.Notes.Add("Clip " + string.Join(", ", moved.ToArray()) + (moved.Count == 1 ? " was" : " were") + " moved by less than a second, because another shot of the recording flashed up at the edge.");
            Grouped(ctx, job);
            if (job.Trouble.Count > 0) return;
            foreach (Scene s in job.Scenes)
                if (s.Clip != null && s.Clip.Kind == "video")
                    s.Clip.Label = Path.GetFileName(s.Clip.Path) + " " + MediaSheet.Stamp(s.Clip.From) + " to " + MediaSheet.Stamp(s.Clip.From + s.Clip.Length * s.Clip.Speed) + (s.Clip.Speed < 0.001 ? ", its last picture standing still" : Math.Abs(s.Clip.Speed - 1) > 0.01 ? " at " + s.Clip.Speed.ToString("0.##", CultureInfo.InvariantCulture) + "x" : "") + (s.Clip.Back ? ", backwards" : "");
            plan.Plain = AsItWas(job);
            plan.Raw = plan.Plain || Untouched(job);
            if (!plan.AudioOnly && job.Scenes.Exists(delegate(Scene s) { return s.Clip != null && s.Clip.Info != null && s.Clip.Info.Hdr > 0; })) job.Notes.Add("HDR recordings were turned into the colours of ordinary screens.");
            if (plan.Raw && !plan.AudioOnly && !job.Gif && first.Bits > 0) plan.Bits = (long)Math.Min(Usual(plan), Math.Max(plan.Width * (double)plan.Height * plan.FpsNum / plan.FpsDen * (plan.Plain ? 0.02 : 0.05), first.Bits * (first.VideoCodec == "H.264" || first.VideoCodec == "MPEG-4" ? 1.3 : 2) * Math.Min(1, plan.Width * (double)plan.Height / Math.Max(1, first.ShownWidth * (double)first.ShownHeight))));
            if (plan.Raw && !job.Gif)
            {
                int had = job.Scenes[0].Clip.Info.SoundBytes;
                if (had > 0 && !plan.Output.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) plan.SoundBytes = had < 10500 ? 12000 : had < 14500 ? 16000 : had < 18500 ? 20000 : 24000;
            }
            if (plan.AudioOnly) { foreach (Scene s in job.Scenes) if (s.Clip != null) plan.Clips.Add(s.Clip); return; }
            bool paged = job.Paged;
            int n = 0;
            foreach (Scene s in job.Scenes)
            {
                MediaPlan.Clip c = s.Clip;
                if (c == null) continue;
                if (c.Kind == "image") { using (Workspace.Picture p = Workspace.Picture.Load(c.Path)) c.Picture = new Bitmap(p.Bitmap); s.J["seconds"] = c.Length; s.J["fixed"] = true; plan.Clips.Add(c); continue; }
                double ar = c.Info.ShownWidth / (double)c.Info.ShownHeight, want = Wants(plan, c), off = Math.Max(ar / want, want / ar);
                s.J["seconds"] = c.Length;
                s.J["most"] = c.Length;
                if (s.Set) s.J["fixed"] = true;
                plan.Clips.Add(c);
                bool words = s.J.ContainsKey("text") || s.J.ContainsKey("line");
                if (!words && c.Grade == null && c.View == null) continue;
                double look = c.From + Math.Min(c.Length * c.Speed * 0.4, 6);
                string tone = c.Grade != null && c.Grade.Auto ? Mark(c, look, 0) + c.Grade.Sign : null;
                double[] had;
                if (tone != null && Kept(tone, out had)) c.Grade.Found = had;
                if (!(words && paged) && !(c.Grade != null && c.Grade.Auto) && (c.View == null || c.Focus != null))
                {
                    if (c.View != null) Aim(c, ar, c.Focus, want);
                    continue;
                }
                using (VideoSource v = new VideoSource(c.Path, look, c.Info))
                {
                    Bitmap f = v.At(look);
                    if (f == null) continue;
                    using (Bitmap up = Upright(f, v.Rotation, 1600))
                    {
                        if (c.Grade != null && c.Grade.Auto) { c.Grade.Measure(up); Keep(tone, c.Grade.Found); }
                        if (c.View != null) Aim(c, up.Width / (double)up.Height, c.Focus ?? Faces.Middle(up) ?? new[] { 0.5, 0.5 }, want);
                        if (c.Grade != null) c.Grade.Apply(up);
                        if (!words || !paged) continue;
                        if (c.View != null)
                        {
                            using (Bitmap part = Cut(up, c.View[c.View.Length - 1], plan.Width, plan.Height)) s.J["picture"] = Kept(job, part, "set" + n++, false);
                            continue;
                        }
                        Dictionary<string, object> pic = Kept(job, up, "clip" + n++, false);
                        pic["w"] = c.Info.ShownWidth; pic["h"] = c.Info.ShownHeight;
                        if (c.Fit != "cover" && off > 1.02 && ar > want) { double tall = want / ar; s.J["band"] = new List<object> { 0.5 - tall / 2, 0.5 + tall / 2 }; }
                        if (c.Fit == "cover") s.J["picture"] = pic;
                        else if (!(job.Upright && s.J.ContainsKey("band")))
                        {
                            s.J.Remove("band");
                            using (Bitmap set = Framed(up, plan.Width, plan.Height, c.Fit)) s.J["picture"] = Kept(job, set, "set" + n, false);
                        }
                        else s.J["look"] = pic;
                    }
                }
            }
            if (paged) foreach (Scene s in job.Scenes) if (s.Clip != null && s.Clip.Kind == "video" && (s.J.ContainsKey("text") || s.J.ContainsKey("name"))) s.J["act"] = Acted(plan, s.Clip);
        }

        static readonly Dictionary<string, double[]> found = new Dictionary<string, double[]>();

        static string Mark(MediaPlan.Clip c, double at, double length) { return c.Path.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(c.Path).Ticks + "|" + Sec(at) + "|" + Sec(length) + "|" + c.Turn + (c.Mirror ? "m|" : "|"); }

        static bool Kept(string key, out double[] v) { lock (found) return found.TryGetValue(key, out v); }

        static void Keep(string key, double[] v) { lock (found) { if (found.Count > 400) found.Clear(); found[key] = v; } }

        static void Aim(MediaPlan.Clip c, double ar, double[] at, double want)
        {
            for (int i = 0; i < c.View.Length; i++)
            {
                double z = Math.Max(1, c.View[i][0]), w = (ar > want ? want / ar : 1) / z, h = (ar > want ? 1 : ar / want) / z;
                double x = Math.Max(0, Math.Min(1 - w, at[0] - w / 2)), y = Math.Max(0, Math.Min(1 - h, at[1] - h * 0.46));
                c.View[i] = new[] { x, y, w, h };
            }
            c.CropA = c.View[0];
            c.CropB = c.View[c.View.Length - 1];
        }

        static Bitmap Cut(Bitmap up, double[] r, int w, int h)
        {
            double k = Math.Min(1, 1600.0 / Math.Max(w, h));
            Bitmap b = new Bitmap((int)(w * k), (int)(h * k), PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(up, new RectangleF(0, 0, b.Width, b.Height), new RectangleF((float)(r[0] * up.Width), (float)(r[1] * up.Height), (float)(r[2] * up.Width), (float)(r[3] * up.Height)), GraphicsUnit.Pixel);
            }
            return b;
        }

        static Bitmap Framed(Bitmap up, int w, int h, string fit)
        {
            double k = 960.0 / Math.Max(w, h);
            Bitmap b = new Bitmap((int)(w * k), (int)(h * k), PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(fit == "blur" ? Average(up) : Color.Black);
                double s = Math.Min(b.Width / (double)up.Width, b.Height / (double)up.Height), dw = up.Width * s, dh = up.Height * s;
                g.DrawImage(up, new RectangleF((float)(b.Width - dw) / 2, (float)(b.Height - dh) / 2, (float)dw, (float)dh));
            }
            return b;
        }

        static Color Average(Bitmap b)
        {
            using (Bitmap one = new Bitmap(b, 1, 1)) { Color c = one.GetPixel(0, 0); return Color.FromArgb(c.R * 65 / 100, c.G * 65 / 100, c.B * 65 / 100); }
        }

        static readonly Regex Filler = new Regex(@"^(u+h*m*|u+m+|e+r*m+|e+h+|h+m+|m+h*m*|a+h+|\u00e4+h*m*|\u00f6+h*m*)[,.\u2026]*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static List<double[]> Talking(ToolContext ctx, FilmJob job, MediaPlan.Clip c)
        {
            double stop = c.From + c.Length;
            Heard h = Heard.Of(c.Path, job.Stop, job.Phase);
            List<double[]> talk = new List<double[]>();
            foreach (double[] t in SoundShape.Joined(h.Talk, 0.45)) if (t[1] > c.From + 0.05 && t[0] < stop - 0.05) talk.Add(new[] { Math.Max(c.From, t[0]), Math.Min(stop, t[1]) });
            if (talk.Count == 0 || h.Listen(ctx, c.From, stop, job.Phase) != null) return talk;
            List<SaidWord> words = h.Words(c.From, stop);
            for (int i = 0; i < words.Count; i++)
            {
                if (!Filler.IsMatch(words[i].Text)) continue;
                int k = i;
                while (k + 1 < words.Count && Filler.IsMatch(words[k + 1].Text)) k++;
                double a = i == 0 ? c.From : words[i - 1].To, b = k == words.Count - 1 ? stop : words[k + 1].From;
                if (i > 0 && words[i].From - a < 0.06 || k < words.Count - 1 && b - words[k].To < 0.06) { i = k; continue; }
                a = Math.Max(a + 0.04, words[i].From - 0.08); b = Math.Min(b - 0.04, words[k].To + 0.08);
                List<double[]> left = new List<double[]>();
                foreach (double[] t in talk)
                {
                    if (t[1] <= a || t[0] >= b) { left.Add(t); continue; }
                    if (a - t[0] > 0.2) left.Add(new[] { t[0], a });
                    if (t[1] - b > 0.2) left.Add(new[] { b, t[1] });
                }
                talk = left;
                i = k;
            }
            return talk;
        }

        static double[] Face(MediaPlan.Clip c, double length, double want)
        {
            double[] had;
            string key = Mark(c, c.From, length) + "face" + Sec(want);
            if (Kept(key, out had)) return had;
            had = Seek(c, length, want);
            Keep(key, had);
            return had;
        }

        static double[] Seek(MediaPlan.Clip c, double length, double want)
        {
            double x = 0, y = 0, ar = 1;
            int n = 0;
            List<int[]> small = new List<int[]>();
            using (VideoSource v = new VideoSource(c.Path, c.From, c.Info))
                foreach (double p in new[] { 0.15, 0.4, 0.65, 0.9 })
                {
                    Bitmap f = v.At(c.From + length * p);
                    if (f == null) continue;
                    using (Bitmap up = Upright(f, v.Rotation, 960))
                    {
                        double[] at = Faces.Middle(up);
                        if (at != null) { x += at[0]; y += at[1]; n++; }
                        if (want <= 0) continue;
                        ar = up.Width / (double)up.Height;
                        using (Bitmap s = new Bitmap(up, SideW, SideH))
                        {
                            int[] g = new int[SideW * SideH];
                            for (int i = 0; i < g.Length; i++) { Color k = s.GetPixel(i % SideW, i / SideW); g[i] = (k.R * 54 + k.G * 183 + k.B * 19) >> 8; }
                            small.Add(g);
                        }
                    }
                }
            if (n > 1) return new[] { x / n, y / n };
            return want <= 0 || small.Count == 0 ? null : Busy(small, ar, want);
        }

        const int SideW = 96, SideH = 54;

        static double[] Busy(List<int[]> l, double ar, double want)
        {
            bool wide = ar > want;
            int n = wide ? SideW : SideH, m = wide ? SideH : SideW;
            double[] sum = new double[n];
            double all = 0;
            for (int k = 0; k < l.Count; k++)
                for (int i = 1; i < n - 1; i++)
                    for (int j = 1; j < m - 1; j++)
                    {
                        int a = wide ? j * SideW + i : i * SideW + j;
                        int[] g = l[k];
                        double sharp = Math.Abs(4 * g[a] - g[a - 1] - g[a + 1] - g[a - SideW] - g[a + SideW]), moved = k == 0 ? 0 : Math.Abs(g[a] - l[k - 1][a]);
                        double e = Math.Min(60, Math.Max(0, sharp - 6)) + 0.8 * Math.Min(60, Math.Max(0, moved - 8));
                        sum[i] += e; all += e;
                    }
            int w = Math.Max(1, (int)Math.Round(n * (wide ? want / ar : ar / want)));
            double best = -1, now = 0;
            int at = (n - w) / 2;
            for (int i = 0; i < w; i++) now += sum[i];
            for (int i = 0; i + w <= n; i++)
            {
                if (i > 0) now += sum[i + w - 1] - sum[i - 1];
                double off = Math.Abs(i + w / 2.0 - n / 2.0) / n, v = now / Math.Max(1, all) - 0.35 * off;
                if (v > best) { best = v; at = i; }
            }
            double mid = (at + w / 2.0) / n;
            return wide ? new[] { mid, 0.5 } : new[] { 0.5, mid };
        }

        static void Grouped(ToolContext ctx, FilmJob job)
        {
            MediaPlan plan = job.Plan;
            List<Scene> all = new List<Scene>();
            double was = 0, now = 0;
            foreach (Scene s in job.Scenes)
            {
                MediaPlan.Clip c = s.Clip;
                if (c == null || c.Kind != "video") { all.Add(s); continue; }
                double off = 1;
                if (!plan.AudioOnly)
                {
                    double ar = c.Info.ShownWidth / (double)c.Info.ShownHeight, want = Wants(plan, c);
                    off = Math.Max(ar / want, want / ar);
                    if (c.Cell != null && c.Fit.Length == 0 && off > 1.05 && c.Focus == null) c.Focus = Face(c, c.Length, want) ?? new[] { 0.5, 0.5 };
                    if (c.Cell != null) c.Fit = "cover";
                    if (c.Focus == null && (c.View != null || off >= 1.4 && c.Fit.Length == 0 || job.Shorter)) { c.Focus = Face(c, c.Length, off >= 1.4 && c.Fit.Length == 0 ? want : 0); if (off >= 1.4 && c.Focus != null) s.Aimed = "cropped around " + Math.Round((ar > want ? c.Focus[0] : c.Focus[1]) * 100) + (ar > want ? " % from the left" : " % from the top"); }
                    if (c.Fit.Length == 0) c.Fit = off < 1.4 || c.View != null || c.Focus != null ? "cover" : "blur";
                    if (c.View == null && c.Focus != null && off >= 1.05 && c.Fit == "cover") c.View = new[] { new[] { 1.0 } };
                    if (c.View != null && c.Focus == null) c.Focus = new[] { 0.5, 0.5 };
                    Ways(job, s, c);
                }
                List<double[]> talk = job.Shorter && !c.Back && c.Info.HasAudio && !c.Mute ? Talking(ctx, job, c) : new List<double[]>();
                List<MediaPlan.Clip> pieces = new List<MediaPlan.Clip>();
                double stop = c.From + c.Length;
                if (talk.Count > 0)
                {
                    for (int i = 0; i < talk.Count; i++)
                    {
                        double a = Math.Max(i == 0 ? c.From : pieces[i - 1].From + pieces[i - 1].Length, talk[i][0] - 0.12), b = Math.Min(i + 1 < talk.Count ? (talk[i][1] + talk[i + 1][0]) / 2 : stop, talk[i][1] + (i == talk.Count - 1 ? 0.4 : 0.2));
                        MediaPlan.Clip p = c.Part(a, Math.Max(0.1, b - a));
                        if (i % 2 == 1 && (c.View == null || c.View.Length == 1) && c.Fit == "cover") p.View = new[] { new[] { (c.View == null ? 1 : c.View[0][0]) * 1.1 } };
                        pieces.Add(p);
                        now += b - a;
                    }
                    was += c.Length;
                    pieces[0].Lead = c.Lead; pieces[0].FadeIn = c.FadeIn;
                    pieces[pieces.Count - 1].Lag = c.Lag; pieces[pieces.Count - 1].FadeOut = c.FadeOut;
                    s.Set = true;
                }
                else if (c.Hold > 0)
                {
                    MediaPlan.Clip p = c.Part(c.From, c.Length);
                    p.Lead = c.Lead; p.Lag = c.Lag; p.FadeIn = c.FadeIn; p.FadeOut = c.FadeOut;
                    pieces.Add(p);
                }
                else pieces.Add(c);
                foreach (MediaPlan.Clip p in pieces) p.Length /= p.Speed;
                if (c.Hold > 0 && !plan.AudioOnly) Held(c, pieces);
                if (pieces.Count == 1 && s.Overs.Count == 0) { s.Clip = pieces[0]; all.Add(s); if (s.Top != null) job.Layers.Add(new Layer { Page = s.Top, First = s, No = s.No }); continue; }
                Covered(ctx, job, s, pieces, all);
            }
            if (was > now + 0.3) job.Notes.Add("Cut " + (was - now).ToString("0.0", CultureInfo.InvariantCulture) + " s of pauses out of " + was.ToString("0.0", CultureInfo.InvariantCulture) + " s.");
            job.Scenes = all;
        }

        static string Ranged(List<MediaPlan.Clip> pieces)
        {
            double a = 1e9, b = 0;
            foreach (MediaPlan.Clip p in pieces) if (p.Speed > 0.001) { a = Math.Min(a, p.From); b = Math.Max(b, p.From + p.Length * p.Speed); }
            return Clock(a) + " to " + Clock(b) + (pieces[0].Back ? ", backwards" : "");
        }

        static double Moved(List<MediaPlan.Clip> pieces, double source)
        {
            double t = 0;
            foreach (MediaPlan.Clip p in pieces)
            {
                if (source < p.From) return t;
                if (source < p.From + p.Length * p.Speed) return t + (source - p.From) / p.Speed;
                t += p.Length;
            }
            return t;
        }

        static void Covered(ToolContext ctx, FilmJob job, Scene s, List<MediaPlan.Clip> pieces, List<Scene> all)
        {
            MediaPlan.Clip c = pieces[0];
            string where = "clip " + s.No;
            double total = 0, start = s.Clip.From, stop = s.Clip.From + s.Clip.Length, speed = c.Speed;
            if (pieces.Count == 1) stop = start + c.Length * speed;
            foreach (MediaPlan.Clip p in pieces) { p.Start = total; total += p.Length; }
            List<Scene> made = new List<Scene>();
            List<double[]> spans = new List<double[]>();
            List<Over> covers = new List<Over>();
            Layer whole = s.Top == null ? null : new Layer { Page = s.Top, No = s.No };
            List<Layer> tops = new List<Layer>();
            foreach (Over o in s.Overs)
            {
                double a, b;
                if (o.Said != null)
                {
                    double[] at = Said(ctx, job, c, o.Said, start, stop, where);
                    if (at == null) return;
                    a = Moved(pieces, at[0]); b = Moved(pieces, at[1]);
                }
                else
                {
                    a = Moved(pieces, start + o.At * speed);
                    double len = o.Length > 0 ? o.Length : o.Scene != null && o.Scene.Clip != null && o.Scene.Set ? o.Scene.Clip.Length / o.Scene.Clip.Speed : o.Scene != null ? Math.Min(3, total - a) : total - a;
                    b = Math.Min(total, a + len);
                }
                if (b - a < 0.25) { job.Trouble.Add(where + ": the picture over it at " + MediaSheet.Stamp(a) + " has no time there; the clip is " + total.ToString("0.0", CultureInfo.InvariantCulture) + " s long"); return; }
                if (o.Page != null) { tops.Add(new Layer { Page = o.Page, At = a, Length = b - a, No = s.No }); continue; }
                MediaPlan.Clip k = o.Scene.Clip;
                if (k != null && k.Kind == "video")
                {
                    double ar = k.Info.ShownWidth / (double)k.Info.ShownHeight, want = Wants(job.Plan, k), off = Math.Max(ar / want, want / ar), have = k.Length / k.Speed;
                    Ways(job, o.Scene, k);
                    if (k.View != null && k.Focus == null) k.Focus = Face(k, k.Length, 0);
                    if (k.Fit.Length == 0) k.Fit = "cover";
                    if (off >= 1.4 && k.View == null && k.Fit == "cover") { k.Focus = k.Focus ?? Face(k, k.Length, want); k.View = new[] { new[] { 1.0 } }; }
                    if (o.Sync)
                    {
                        int turn = 0;
                        foreach (MediaPlan.Clip p in pieces)
                        {
                            double x = Math.Max(a, p.Start), y = Math.Min(b, p.Start + p.Length), on = p.From + (x - p.Start) * p.Speed, from = on - o.Step.At(on);
                            if (y - x < 0.08 || p.Speed < 0.001) continue;
                            if (from < -0.05 || k.Info.Seconds > 0 && from > k.Info.Seconds - 0.2) { job.Trouble.Add(where + ": " + Path.GetFileName(k.Path) + " wasn't recording at that moment (" + MediaSheet.Stamp(p.From + (x - p.Start) * p.Speed) + " of " + Path.GetFileName(c.Path) + ")"); return; }
                            MediaPlan.Clip q = k.Part(k.From, 1);
                            q.From = Math.Max(0, from); q.Speed = p.Speed; q.Length = y - x;
                            if (turn++ % 2 == 1 && (k.View == null || k.View.Length == 1)) q.View = new[] { new[] { (k.View == null ? 1 : k.View[0][0]) * 1.12 } };
                            Scene cut = new Scene { Kind = "clip", Name = o.Scene.Name, No = o.Scene.No, Set = true, J = new Dictionary<string, object>(o.Scene.J), Clip = q };
                            spans.Add(new[] { x, y, covers.Count });
                            covers.Add(new Over { Scene = cut });
                        }
                        continue;
                    }
                    if (have < b - a - 0.05)
                    {
                        if (o.Said != null || o.Length > 0) k.Speed = Math.Max(0.4, k.Length / (b - a));
                        b = Math.Min(b, a + k.Length / k.Speed);
                    }
                }
                spans.Add(new[] { a, b, covers.Count });
                covers.Add(o);
            }
            spans.Sort(delegate(double[] x, double[] y) { return x[0].CompareTo(y[0]); });
            double pos = 0;
            Action<double> until = delegate(double end)
            {
                foreach (MediaPlan.Clip p in pieces)
                {
                    double a = Math.Max(pos, p.Start), b = Math.Min(end, p.Start + p.Length);
                    if (b - a < 0.04) continue;
                    MediaPlan.Clip part = p.Part(p.From + (p.Back ? p.Start + p.Length - b : a - p.Start) * p.Speed, b - a);
                    if (p.View != null && p.View.Length == 2) part.View = new[] { new[] { Between(p, a) }, new[] { Between(p, b) } };
                    made.Add(new Scene { Kind = "clip", Name = s.Name, No = s.No, Set = true, J = Json.O("kind", "clip"), Clip = part });
                }
                pos = end;
            };
            foreach (double[] x in spans)
            {
                double a = Math.Max(pos, x[0]), b = Math.Min(total, x[1]);
                if (b - a < 0.25) continue;
                until(a);
                Scene k = covers[(int)x[2]].Scene;
                if (k.Clip != null) { if (k.Clip.Kind == "video") k.Clip.From += (a - x[0]) * k.Clip.Speed; k.Clip.Length = b - a; }
                k.Length = b - a;
                k.J["seconds"] = b - a;
                k.J["fixed"] = true;
                k.Set = true;
                made.Add(k);
                pos = b;
            }
            until(total);
            Scene head = made[0];
            foreach (string key in new[] { "text", "line", "name", "role", "enter", "ground" }) if (s.J.ContainsKey(key) && !head.J.ContainsKey(key)) head.J[key] = s.J[key];
            if (head.J.ContainsKey("name")) head.J["name_for"] = total;
            head.Say = s.Say;
            head.Speaker = s.Speaker;
            head.Tone = s.Tone;
            head.Aimed = s.Aimed;
            head.Under = pieces;
            for (int i = 0; i < made.Count; i++) { made[i].Quiet = made[i].Clip == null || made[i].Clip.Path == c.Path || made[i].Clip.Mute; made[i].Joined = i > 0; if (i > 0 && !made[i].J.ContainsKey("enter")) made[i].J["enter"] = "cut"; }
            all.AddRange(made);
            if (whole != null) tops.Add(new Layer { Page = whole.Page, At = 0, Length = total, No = s.No });
            foreach (Layer l in tops) { l.First = head; job.Layers.Add(l); }
        }

        static double Between(MediaPlan.Clip p, double t) { return p.View[0][0] + (p.View[1][0] - p.View[0][0]) * Math.Max(0, Math.Min(1, (t - p.Start) / Math.Max(0.01, p.Length))); }

        static void Told(ToolContext ctx, FilmJob job)
        {
            int count = 0, n = 0;
            foreach (Scene s in job.Scenes)
            {
                foreach (Dictionary<string, object> p in s.Spots) { string more = Narrator.Clean(Str(p, "say") ?? ""); if (more.Length > 0) { p["_say"] = more; s.Voice = new Spoken(); } }
                if (s.Say.Length > 0 || s.Voice != null) count++;
            }
            List<string> cast = new List<string>();
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Scene s = job.Scenes[i];
                if (s.Say.Length == 0 && s.Voice == null) continue;
                job.Phase("Recording the voice" + (count > 1 ? " (" + ++n + " of " + count + ")" : ""));
                string all = s.Say, trouble;
                List<int> starts = new List<int>();
                foreach (Dictionary<string, object> p in s.Spots)
                {
                    object more;
                    starts.Add(Regex.Matches(all, @"\S+").Count);
                    if (p.TryGetValue("_say", out more)) all = (all + (all.Length > 0 && !Regex.IsMatch(all, @"[.!?]$") ? ". " : " ") + more).Trim();
                }
                Speaker who = FilmCast.Of(ctx, Narrator.Bare(all), s.Speaker ?? job.Voice, s.Tone ?? job.Tone, PageComposer.Seed(Opening(ctx) + "|" + (s.Speaker ?? job.Voice)), out trouble);
                if (who == null) throw new MediaException(trouble);
                s.Voice = Narrator.Say(all, who, ctx.Ct, out trouble);
                if (s.Voice == null) throw new MediaException(trouble);
                string told = who.Told + (who.Tone.Length > 0 ? ", told to sound " + who.Tone : !who.Model.StartsWith("google/", StringComparison.Ordinal) && (s.Tone ?? job.Tone) != null ? " (this voice takes no tone)" : "");
                if (!cast.Contains(told)) cast.Add(told);
                s.Lead = i == 0 ? 0.4 : 0.3;
                double least = s.Lead + s.Voice.Seconds + (i == job.Scenes.Count - 1 ? 1.1 : 0.4);
                s.J["least"] = least;
                if (s.Kind == "page") s.J["seconds"] = Math.Max(s.Length, least);
                if (s.Clip != null) { s.J.Remove("most"); s.J["seconds"] = Math.Max(s.Clip.Length, least); }
                string text = Json.Str(s.J, "text") ?? "";
                List<double> marks = s.Kind == "words" || s.Kind == "quote" || s.Kind == "end" ? s.Voice.Marks(text) : null;
                if (marks != null) s.J["marks"] = marks.ConvertAll(delegate(double t) { return (object)(t + s.Lead); });
                List<object> cues = new List<object>();
                double last = -0.01;
                if (s.Spots.Count > 0 && starts.Exists(delegate(int k) { return k > 0; }))
                    foreach (int k in starts) cues.Add(s.Lead + (k < s.Voice.Words.Count ? s.Voice.Words[k].From - (k == 0 ? 0 : 0.35) : s.Voice.Seconds));
                else if (s.Kind == "list")
                    foreach (object o in Json.List(s.J, "items") ?? new List<object>())
                    {
                        double t = s.Voice.Cue(Json.Str(o, "text") ?? o as string, last);
                        if (t < 0) { cues.Clear(); break; }
                        cues.Add(Math.Max(0.1, t + s.Lead - 0.15));
                        last = t;
                    }
                if (cues.Count > 0) s.J["cues"] = cues;
                if (!job.Spoken || job.Captions.Count > 0) continue;
                if (marks != null || Same(text, all)) continue;
                List<object> caps = new List<object>();
                foreach (MediaPlan.Caption c in Narrator.Lines(s.Voice.Words, job.Upright, s.Script != null)) caps.Add(Json.O("from", c.From + s.Lead, "to", c.To + s.Lead, "text", Spelled(job, c.Text)));
                s.J["captions"] = caps;
            }
            if (cast.Count > 0) job.Notes.Add("Spoken by " + string.Join("; ", cast.ToArray()) + ".");
            bool heard = false;
            string before = null;
            double until = 0;
            bool open = false;
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Scene s = job.Scenes[i];
                List<Layer> tops = job.Layers.FindAll(delegate(Layer l) { return l.First == s; });
                List<MediaPlan.Clip> parts = s.Under ?? (s.Clip != null && s.Clip.Kind == "video" ? new List<MediaPlan.Clip> { s.Clip } : null);
                if (parts == null || s.Voice != null || s.Under == null && s.Joined || parts[0].Mute || !parts[0].Info.HasAudio && parts[0].Mic == null || !job.Spoken && tops.Count == 0) continue;
                List<SaidWord> words = new List<SaidWord>();
                foreach (MediaPlan.Clip part in parts)
                {
                    MediaPlan.Clip c = part;
                    Heard h = MediaThread.Run<Heard>(delegate { return Heard.Of(c.Mic ?? c.Path, job.Stop, job.Phase); }, job.Stop);
                    double stop = c.From + c.Length * c.Speed, later = c.MicStep == null ? 0 : c.MicStep.At(c.From);
                    if (!h.Speaks(Math.Max(0, c.From - later), stop - later)) continue;
                    string bad = h.Listen(ctx, Math.Max(0, c.From - later), stop - later, job.Phase);
                    if (bad != null) { if (!job.Spoken) break; throw new MediaException(bad); }
                    foreach (SaidWord q in h.Words(Math.Max(0, c.From - later), stop - later))
                    {
                        SaidWord w = later == 0 ? q : new SaidWord { Text = q.Text, From = q.From + later, To = q.To + later, Ends = q.Ends };
                        words.Add(new SaidWord { Text = Starred(c, w), From = c.Start + Math.Max(0, w.From - c.From) / c.Speed, To = c.Start + Math.Min(c.Length * c.Speed, w.To - c.From) / c.Speed, Ends = w.Ends });
                    }
                }
                if (words.Count == 0) continue;
                heard = true;
                Theirs(ctx, job, words);
                foreach (Layer l in tops) foreach (SaidWord w in words) if (w.To > l.At && (l.Length < 0 || w.From < l.At + l.Length)) l.Words.Add(new List<object> { w.Text, Math.Round(w.From - l.At, 3), Math.Round(w.To - l.At, 3) });
                if (!job.Spoken) continue;
                List<object> caps = new List<object>();
                foreach (MediaPlan.Caption l in Narrator.Lines(Tidy(words, open || parts[0].Path == before && Math.Abs(parts[0].From - until) < 0.35), job.Upright)) caps.Add(Json.O("from", Math.Max(0, l.From), "to", l.To, "text", Spelled(job, l.Text)));
                SaidWord end = words[words.Count - 1];
                open = !end.Ends && !Regex.IsMatch(end.Text, @"[.!?\u2026]\W*$");
                before = parts[0].Path;
                until = parts[parts.Count - 1].From + parts[parts.Count - 1].Length * parts[parts.Count - 1].Speed;
                s.J["captions"] = caps;
                if (s.Under != null) s.J["flow"] = true;
            }
            foreach (FilmSound e in job.Effects)
            {
                if (!e.Speaks || !job.Spoken || e.Scene > 0) continue;
                FilmSound a = e;
                Heard h = MediaThread.Run<Heard>(delegate { return Heard.Of(a.Path, job.Stop, job.Phase); }, job.Stop);
                double stop = a.Length > 0 ? a.From + a.Length : h.Seconds;
                string bad = h.Listen(ctx, a.From, stop, job.Phase);
                if (bad != null) throw new MediaException(bad);
                List<SaidWord> words = h.Words(a.From, stop);
                if (words.Count == 0) continue;
                heard = true;
                Theirs(ctx, job, words);
                foreach (MediaPlan.Caption l in Narrator.Lines(Tidy(words, false), job.Upright)) job.Captions.Add(Json.O("from", Math.Max(0, a.At + l.From - a.From), "to", a.At + l.To - a.From, "text", Spelled(job, l.Text)));
            }
            if (job.Spoken && !heard && !job.Scenes.Exists(delegate(Scene s) { return s.Voice != null; })) job.Notes.Add("No speech was found, so there are no captions.");
        }

        static readonly Regex Meant = new Regex(@"^(no|yes|yeah|nah|ha|hah|heh|ho|go|bye|now|so|very|hey|wow|ok|okay|aha|oh|far|way|big|long|much|more|many|well|wait|knock|tap|hop|chop|joo|ei|hei|ja|nein|nej|non|oui|si|\u00e4l\u00e4)$", RegexOptions.CultureInvariant);

        internal static List<SaidWord> Tidy(List<SaidWord> all, bool goesOn)
        {
            List<SaidWord> l = new List<SaidWord>();
            foreach (SaidWord w in all)
            {
                if (Filler.IsMatch(w.Text)) continue;
                string k = Regex.Replace(w.Text.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", "");
                if (l.Count > 0)
                {
                    string was = l[l.Count - 1].Text, p = Regex.Replace(was.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", "");
                    bool again = k == p && k.Length > 0 && k.Length < 6 && !l[l.Count - 1].Ends && !Meant.IsMatch(k), broken = Regex.IsMatch(was, @"[-\u2013\u2014]$") && p.Length > 0 && p.Length < k.Length && k.StartsWith(p, StringComparison.Ordinal);
                    if (again || broken) l.RemoveAt(l.Count - 1);
                }
                l.Add(w);
            }
            if (!goesOn && l.Count > 0 && char.IsLower(l[0].Text[0])) l[0] = new SaidWord { Text = char.ToUpper(l[0].Text[0], CultureInfo.CurrentCulture) + l[0].Text.Substring(1), From = l[0].From, To = l[0].To, Ends = l[0].Ends };
            return l;
        }

        static string Folded(string w)
        {
            w = w.ToLowerInvariant();
            w = Regex.Replace(w, "(?<=[tb])re(?=s?$)", "er");
            w = Regex.Replace(w, "our(?=s?$|ed$|ing$|ite|able|ful|hood)", "or");
            w = Regex.Replace(w, "is(?=(e|es|ed|ing|er|ers|ation|ations)$)", "iz");
            w = Regex.Replace(w, "ys(?=(e|ed|ing)$)", "yz");
            w = Regex.Replace(w, "ogue(?=s?$)", "og");
            w = Regex.Replace(w, "ence(?=s?$)", "ense");
            if (w.Length > 7) w = w.Replace("ll", "l");
            return w.Replace("amme", "am");
        }

        static int Steps(string a, string b)
        {
            int[] d = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) d[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                int was = d[0];
                d[0] = i;
                for (int j = 1; j <= b.Length; j++) { int now = Math.Min(Math.Min(d[j] + 1, d[j - 1] + 1), was + (a[i - 1] == b[j - 1] ? 0 : 1)); was = d[j]; d[j] = now; }
            }
            return d[b.Length];
        }

        static void Theirs(ToolContext ctx, FilmJob job, List<SaidWord> words)
        {
            Dictionary<string, string> theirs = new Dictionary<string, string>(), names = new Dictionary<string, string>();
            foreach (Msg m in ctx.Session.History.ToArray())
            {
                if (m.Role != "user" || m.Hidden || string.IsNullOrEmpty(m.Text)) continue;
                string text = Regex.Replace(Regex.Replace(m.Text, @"^\s*\[[^\]]*\]", ""), @"([A-Za-z]:\\|https?://|www\.)\S+", " ");
                foreach (Match w in Regex.Matches(text, @"\p{L}{4,}"))
                {
                    theirs[w.Value.ToLowerInvariant()] = w.Value;
                    string before = text.Substring(0, w.Index).TrimEnd(' ', '\t');
                    if (w.Length > 4 && char.IsUpper(w.Value[0]) && char.IsLower(w.Value[1]) && before.Length > 0 && ".!?:\n\r".IndexOf(before[before.Length - 1]) < 0) names[w.Value.ToLowerInvariant()] = w.Value;
                }
            }
            for (int i = 0; i < words.Count; i++)
            {
                string w = words[i].Text.Trim().Trim('.', ',', '!', '?', ':', ';', '"', '\u2026'), low = w.ToLowerInvariant();
                if (w.Length < 5 || theirs.ContainsKey(low) || job.Spelling.ContainsKey(w) || !Regex.IsMatch(w, @"^\p{L}+$")) continue;
                string right = null;
                foreach (string u in theirs.Keys) if (u[0] == low[0] && Folded(u) == Folded(low)) right = char.IsUpper(w[0]) ? char.ToUpper(u[0], CultureInfo.InvariantCulture) + u.Substring(1) : u;
                if (right == null && i > 0 && !words[i - 1].Ends && char.IsUpper(w[0]))
                    foreach (KeyValuePair<string, string> n in names) if (n.Key[0] == low[0] && Steps(n.Key, low) <= (low.Length < 6 ? 1 : 2)) right = n.Value;
                if (right == null) continue;
                job.Spelling[w] = right;
                job.Notes.Add("The captions say \"" + right + "\" for \"" + w + "\", as the user writes it.");
            }
        }

        static string Spelled(FilmJob job, string text)
        {
            foreach (KeyValuePair<string, string> kv in job.Spelling)
                text = Regex.Replace(text, @"(?<![\p{L}\p{Nd}])" + Regex.Replace(Regex.Escape(kv.Key), @"(\\ )+", @"\s+") + @"(?![\p{L}\p{Nd}])", delegate(Match m)
                {
                    string now = kv.Value;
                    bool begins = m.Index == 0 || Regex.IsMatch(text.Substring(0, m.Index), @"[.!?]\s*$");
                    return begins && now.Length > 0 && now == now.ToLowerInvariant() && char.IsUpper(m.Value[0]) ? char.ToUpper(now[0], CultureInfo.CurrentCulture) + now.Substring(1) : now;
                }, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return text;
        }

        static bool Same(string shown, string said)
        {
            string a = Regex.Replace(shown.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", ""), b = Regex.Replace(said.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", "");
            return a.Length > 0 && b.Length <= a.Length * 1.3 && b.Contains(a);
        }
        static readonly Dictionary<string, byte[]> cutouts = new Dictionary<string, byte[]>();

        static void Pictures(ToolContext ctx, FilmJob job)
        {
            List<Scene> want = job.Scenes.FindAll(delegate(Scene s) { return s.Image != null && s.Clip == null; });
            int most = (int)(Math.Max(job.Plan.Width, job.Plan.Height) * 1.7);
            Dictionary<string, Dictionary<string, object>> done = new Dictionary<string, Dictionary<string, object>>();
            List<Thread> asks = new List<Thread>();
            Dictionary<string, double[]> boxes = new Dictionary<string, double[]>();
            int n = 0;
            foreach (Scene s in want)
            {
                if (ctx.Ct.IsCancelled) throw new MediaException("stopped");
                foreach (string file in new[] { s.Image, s.Second })
                {
                    if (file == null) continue;
                    string key = file + "|" + (s.Kind == "screen");
                    Dictionary<string, object> pic;
                    if (!done.TryGetValue(key, out pic))
                    {
                        job.Phase("Reading " + Path.GetFileName(file));
                        Workspace.Picture p;
                        try { p = Workspace.Picture.Load(file); }
                        catch (Exception e) { job.Trouble.Add(Path.GetFileName(file) + " can't be read: " + e.Message); continue; }
                        using (p)
                        {
                            bool sharp = s.Kind == "screen" || PageComposer.Screenshot(p.Bitmap);
                            if (Math.Max(p.Width, p.Height) < 480) job.Notes.Add(Path.GetFileName(file) + " is only " + p.Width + "x" + p.Height + " and will look soft.");
                            using (Bitmap b = PageComposer.Copy(p.Bitmap, sharp ? 4000 : most)) pic = Kept(job, b, "p" + n++, sharp);
                            if (s.Kind != "screen" && !sharp && file == s.Image && SecondLook.Able(ctx) && ctx.Cfg.Vision)
                            {
                                string id = file + "|" + File.GetLastWriteTimeUtc(file).Ticks;
                                bool kept;
                                lock (cutouts) kept = cutouts.ContainsKey(id);
                                if (!kept && (s.Kind == "title" || s.J.ContainsKey("text")))
                                {
                                    ImageData small = ImageTools.Encode(p.Bitmap, 1024);
                                    Thread t = new Thread(delegate() { try { double[] box = SecondLook.Box(ctx, small); lock (boxes) boxes[file] = box; } catch (Exception) { } });
                                    t.IsBackground = true;
                                    t.Start();
                                    asks.Add(t);
                                }
                            }
                            if (s.Kind == "screen") Spots(s, p.Bitmap, job);
                        }
                        done[key] = pic;
                    }
                    else if (s.Kind == "screen" && file == s.Image && s.Spots.Count > 0) using (Workspace.Picture p = Workspace.Picture.Load(file)) Spots(s, p.Bitmap, job);
                    s.J[file == s.Second && file != s.Image ? "second" : "picture"] = pic;
                    if (s.Second == s.Image) s.J["second"] = pic;
                }
            }
            if (asks.Count > 0) job.Phase("Looking at the pictures");
            foreach (Thread t in asks) while (!t.Join(200)) if (ctx.Ct.IsCancelled) throw new MediaException("stopped");
            foreach (Scene s in want)
            {
                if (s.Kind == "screen" || !s.J.ContainsKey("picture")) continue;
                string id = s.Image + "|" + File.GetLastWriteTimeUtc(s.Image).Ticks;
                byte[] png;
                lock (cutouts) cutouts.TryGetValue(id, out png);
                double[] box;
                if (png == null && boxes.TryGetValue(s.Image, out box))
                {
                    png = new byte[0];
                    if (box != null)
                        using (Workspace.Picture p = Workspace.Picture.Load(s.Image))
                        using (Bitmap front = PageComposer.Copy(p.Bitmap, Math.Min(most, 2400)))
                        {
                            double share;
                            if (Workspace.Cutout.Best(front, box[0], box[1], box[2], box[3], delegate(string phase) { if (ctx.Ui != null) ctx.Ui.Phase(phase); }, ctx.Ct, out share) == null && share > 0.01 && share < 0.8)
                                using (MemoryStream ms = new MemoryStream()) { front.Save(ms, ImageFormat.Png); png = ms.ToArray(); }
                        }
                    lock (cutouts) { if (cutouts.Count > 24) cutouts.Clear(); cutouts[id] = png; }
                }
                if (png == null || png.Length == 0) continue;
                string at = Path.Combine(job.Temp, "front" + n++ + ".png");
                File.WriteAllBytes(at, png);
                using (MemoryStream ms = new MemoryStream(png))
                using (Bitmap f = new Bitmap(ms)) s.J["front"] = Json.O("src", new Uri(at).AbsoluteUri, "small", PageComposer.Small(f, ImageFormat.Png));
            }
        }

        static string Bare(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", " ").Trim(); }

        static void Spots(Scene s, Bitmap shot, FilmJob job)
        {
            if (s.Spots.Count == 0) return;
            List<OcrLine> lines = null;
            List<object> made = new List<object>();
            for (int i = 0; i < s.Spots.Count && i < 6; i++)
            {
                Dictionary<string, object> p = s.Spots[i];
                string text = Whole(Str(p, "text", "title", "label")), at = Str(p, "at", "on", "words", "find");
                double x = Num(p, "x", -1), y = Num(p, "y", -1), w = Num(p, "w", Num(p, "width", 34)), h = Num(p, "h", Num(p, "height", 34));
                if (at != null && (x < 0 || y < 0))
                {
                    if (lines == null)
                    {
                        string used;
                        try { using (MemoryStream ms = new MemoryStream()) { shot.Save(ms, ImageFormat.Png); lines = WinRt.Ocr(ms.ToArray(), null, out used); } } catch (Exception) { }
                        lines = lines ?? new List<OcrLine>();
                    }
                    string want = Bare(at);
                    OcrLine hit = lines.Find(delegate(OcrLine l) { return Bare(l.Text) == want; }) ?? lines.Find(delegate(OcrLine l) { return want.Length > 2 && (" " + Bare(l.Text) + " ").Contains(" " + want + " "); }) ?? lines.Find(delegate(OcrLine l) { return want.Length > 3 && Bare(l.Text).Contains(want); });
                    if (hit == null)
                    {
                        List<string> there = new List<string>();
                        foreach (OcrLine l in lines) if (l.Text.Trim().Length > 2 && there.Count < 24) there.Add("\"" + OfficeXml.Short(l.Text.Trim(), 30) + "\"");
                        job.Trouble.Add("\"" + at + "\" was not found on " + Path.GetFileName(s.Image) + "." + (there.Count > 0 ? " Words that are there: " + string.Join(", ", there.ToArray()) + "." : "") + " Or give the place as x, y, w, h in percent of the picture.");
                        continue;
                    }
                    double cx = (hit.X + hit.Width / 2) * 100 / shot.Width, cy = (hit.Y + hit.Height / 2) * 100 / shot.Height;
                    w = Math.Min(100, Math.Max(26, hit.Width * 100 / shot.Width * 1.5));
                    h = Math.Min(100, Math.Max(26, hit.Height * 100 / shot.Height * 5));
                    x = Math.Max(0, Math.Min(100 - w, cx - w / 2));
                    y = Math.Max(0, Math.Min(100 - h, cy - h / 2));
                }
                else if (x < 0 || y < 0) { job.Trouble.Add("spot " + (i + 1) + " on " + Path.GetFileName(s.Image) + " needs at (words that stand there) or x, y, w, h in percent"); continue; }
                made.Add(Json.O("x", x, "y", y, "w", w, "h", h, "text", text));
            }
            s.J["spots"] = made;
        }

        static string Links(List<SavedFace> faces)
        {
            List<string> l = new List<string>();
            foreach (SavedFace f in faces) if (f.Sheet != null && !l.Contains(f.Sheet)) l.Add(f.Sheet);
            return string.Join("", l.ConvertAll(delegate(string f) { return "<link rel=\"stylesheet\" href=\"" + new Uri(f).AbsoluteUri + "\">"; }).ToArray());
        }

        static string Script(object v) { return Json.Write(v).Replace("</", "<\\/"); }

        string Compose(ToolContext ctx, FilmJob job, BrowserPane pane)
        {
            MediaPlan plan = job.Plan;
            int seed = PageComposer.Seed(job.Name + Path.GetFileName(plan.Output));
            List<SavedFace> faces = new List<SavedFace>();
            if (job.Fonts != null || ctx.Session.Faces.Count > 0 || job.Captions.Count > 0 || job.Scenes.Exists(delegate(Scene s) { return s.Kind != "page" || s.J.ContainsKey("captions"); }))
            {
                string none = null;
                if (job.Fonts == null && ctx.Session.Faces.Count > 0) faces.AddRange(ctx.Session.Faces);
                else { job.Phase("Getting the typefaces"); faces = WebFonts.Keep(job.Fonts ?? FilmFaces[seed % FilmFaces.Length], ctx.Ct, out none); }
                if (faces.Count == 0 && job.Fonts != null) return none ?? "the typefaces could not be loaded";
            }
            Dictionary<string, object> hf = Json.O("family", "Segoe UI Semibold", "weight", 600), tf = Json.O("family", "Segoe UI", "weight", 400);
            if (faces.Count > 0)
            {
                SavedFace head = faces[0], text = faces.Count > 1 && !Regex.IsMatch(faces[1].Name, @"\b(Mono|Code|Courier)\b", RegexOptions.IgnoreCase) ? faces[1] : head;
                hf = Json.O("family", head.Name, "weight", head.Heavy, "track", -0.02);
                if (head.Stretch.Length > 0) hf["stretch"] = head.Stretch;
                tf = Json.O("family", text.Name, "weight", text.Plain);
            }
            List<object> scenes = new List<object>(), kept = new List<object>();
            foreach (Scene s in job.Scenes)
            {
                if (s.Script != null) s.J["real"] = true;
                if (s.Script != null && !s.J.ContainsKey("width")) s.J["width"] = plan.Height > plan.Width * 1.2 ? 412 : plan.Width > plan.Height * 1.2 ? 1280 : 900;
                Dictionary<string, object> j = new Dictionary<string, object>(s.J);
                if (job.Aside) j.Remove("captions");
                scenes.Add(j);
            }
            List<object> overs = new List<object>();
            foreach (Layer l in job.Layers) { int a = l.First == null ? -1 : job.Scenes.IndexOf(l.First), b = a; while (a >= 0 && b + 1 < job.Scenes.Count && job.Scenes[b + 1].Joined) b++; overs.Add(Json.O("first", a, "last", b, "at", l.At, "seconds", l.Length)); }
            Dictionary<string, object> spec = Json.O("overs", overs, "w", plan.Width, "h", plan.Height, "seed", seed % 997, "name", job.Name, "head", hf, "text", tf, "colours", job.Colours, "captions", job.Aside ? kept : job.Captions, "scenes", scenes);
            List<double> beats = job.Music == null ? new List<double>() : job.Music.Track.Grid(1200);
            List<object> grid = new List<object>();
            foreach (double b in beats) if (grid.Count < 1500) grid.Add(Math.Round(b, 3));
            if (grid.Count > 0) spec["beats"] = grid;
            string links = Links(faces), host = Path.Combine(job.Temp, "host.html");
            File.WriteAllText(host, "<!doctype html><meta charset=\"utf-8\">" + links + "<body>", Encoding.UTF8);
            Flashes(job);
            job.Phase("Laying out the scenes");
            object found;
            Bitmap shot;
            string err = pane.Work(host, 1200, 800, "(async()=>{" + ComposeScript.Code + "\n" + ComposeScript.Film + "\nreturn await film(" + Json.Write(spec) + ");})()", false, ctx.Ct, out found, out shot);
            if (err != null) return err;
            foreach (object o in Json.List(found, "problems") ?? new List<object>()) job.Trouble.Add(Regex.Replace(o as string ?? "", @"^scene (\d+)", delegate(Match m) { return "clip " + job.No(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) - 1); }));
            if (job.Trouble.Count > 0) return null;
            List<object> laid = Json.List(found, "scenes") ?? new List<object>(), docs = new List<object>();
            for (int i = 0; i < job.Scenes.Count && i < laid.Count; i++)
            {
                Scene s = job.Scenes[i];
                object r = laid[i];
                s.At = Json.Num(r, "at"); s.Length = Json.Num(r, "seconds"); s.Shows = Json.Num(r, "from"); s.Goes = Json.Num(r, "to"); s.Cut = Json.Str(r, "cut") ?? "cut";
                MediaPlan.Clip c = s.Clip;
                if (c != null)
                {
                    c.Start = s.At; c.Length = s.Length; c.ShowFrom = s.Shows; c.ShowTo = s.Goes; c.Enter = s.Cut == "dip" ? "cut" : s.Cut;
                    List<object> crop = Json.List(r, "crop");
                    if (c.CropA == null && c.Fit == "cover" && crop != null && crop.Count == 2) { c.CropA = Four(crop[0]); c.CropB = Four(crop[1]); }
                }
                if (s.Page == null) continue;
                List<object> words = new List<object>();
                if (s.Voice != null) foreach (SaidWord w in s.Voice.Words) words.Add(new List<object> { w.Text, Math.Round(w.From + s.Lead, 3), Math.Round(w.To + s.Lead, 3) });
                docs.Add(Json.O("scene", i, "real", s.Script != null, "html", (s.Script == null ? FromPage(ctx, Illustrated(ctx, File.ReadAllText(s.Page))) : File.ReadAllText(s.Page)) + (s.Script == null ? "" : "\n<script data-drive>(function(){" + Regex.Replace(s.Script, @"</(script)", "<\\/$1", RegexOptions.IgnoreCase) + "\n})();</script>"), "base", new Uri(Path.GetDirectoryName(s.Page) + Path.DirectorySeparatorChar).AbsoluteUri, "words", words));
            }
            for (int i = 0; i < job.Layers.Count; i++) docs.Add(Json.O("scene", job.Scenes.Count + i, "html", FromPage(ctx, Illustrated(ctx, File.ReadAllText(job.Layers[i].Page))), "base", new Uri(Path.GetDirectoryName(job.Layers[i].Page) + Path.DirectorySeparatorChar).AbsoluteUri, "words", job.Layers[i].Words));
            job.Times = laid;
            plan.Total = job.Seconds = Json.Num(found, "seconds");
            job.Html = Path.Combine(job.Temp, "film.html");
            File.WriteAllText(job.Html, "<!doctype html><html lang=\"en\"><meta charset=\"utf-8\">" + links + "<style>" + Json.Str(found, "css") + "</style><body>" + Json.Str(found, "html") + "<script>" + ComposeScript.Player + "\nFilm.load(" +
                Script(Json.O("scenes", laid, "safe", Json.Get(found, "safe"), "anims", Json.List(found, "anims"), "captions", Json.List(found, "captions"), "dips", Json.List(found, "dips"), "seconds", plan.Total, "w", plan.Width, "h", plan.Height, "fps", Math.Round(plan.FpsNum / (double)plan.FpsDen, 4), "beats", grid)) + "," +
                Script(docs) + "," + Script(links) + "," + Script(ComposeScript.Clock + "\n" + ComposeScript.Stage + "\nwindow.film=film;") + ");</script>", Encoding.UTF8);
            return null;
        }

        static double[] Four(object o)
        {
            List<object> l = o as List<object>;
            double[] v = new double[4];
            for (int i = 0; l != null && i < 4 && i < l.Count; i++) v[i] = Convert.ToDouble(l[i], CultureInfo.InvariantCulture);
            return v;
        }

        static bool Trimmed(MediaPlan.Clip c)
        {
            List<double> cuts;
            if (c == null || c.Kind != "video" || c.Info == null || c.Length <= 0 || (cuts = Changes(c.Path)) == null || cuts.Count == 0) return false;
            Heard h = Heard.Known(c.Path);
            double a = c.From, b = a + c.Length, want = c.Length, step = Math.Max(0.067, c.Info.Seconds / 1500) + 0.005, top = 0, end = c.Info.Seconds;
            if (!c.Mute && h != null && h.Speaks(a, b)) return false;
            foreach (double x in cuts) if (x > a + 0.005 && x - a < 0.9 && b - x > 0.7) a = x;
            foreach (double x in cuts) if (x - step < b && b - x < 0.9 && x - step - a > 0.7) { b = x - step; break; }
            if (Math.Abs(a - c.From) < 1e-6 && Math.Abs(b - c.From - want) < 1e-6) return false;
            foreach (double x in cuts) { if (x <= a + 0.005) top = Math.Max(top, x); if (x - step >= b - 0.005) end = Math.Min(end, x - step); }
            if (b - a < want) b = Math.Max(b, Math.Min(end, a + want));
            if (b - a < want) a = Math.Min(a, Math.Max(top, b - want));
            c.From = a;
            c.Length = b - a;
            return true;
        }

        static void Flashes(FilmJob job)
        {
            foreach (Scene s in job.Scenes)
            {
                List<double> cuts;
                if (s.Clip == null || s.Clip.Kind != "video" || (cuts = Changes(s.Clip.Path)) == null) continue;
                double a = s.Clip.From, b = a + s.Clip.Length * s.Clip.Speed;
                foreach (double x in cuts)
                {
                    bool early = x > a + 0.02 && x - a < 0.7 && b - x > 0.7, late = x < b - 0.02 && b - x < 0.7 && x - a > 0.7;
                    if (early || late) job.Flash.Add("clip " + s.No + " shows a flash of another shot of " + Path.GetFileName(s.Clip.Path) + " at its " + (early ? "beginning" : "end") + ", because the recording changes at " + Clock(x) + (early ? ": begin there, or cover it with another picture" : ": end there, or cover it with another picture"));
                }
            }
        }

        static void Sequence(FilmJob job)
        {
            const double E = 0.42;
            double t = 0;
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Scene s = job.Scenes[i];
                s.At = t;
                s.Length = s.Clip != null ? s.Clip.Length : Math.Max(s.Length, Json.Num(s.J, "least"));
                s.Cut = i == 0 ? "cut" : Json.Str(s.J, "enter") ?? "cut";
                t += s.Length;
            }
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Scene s = job.Scenes[i], next = i + 1 < job.Scenes.Count ? job.Scenes[i + 1] : null;
                MediaPlan.Clip c = s.Clip;
                s.Shows = s.Cut == "up" || s.Cut == "side" ? s.At - E * 0.6 : s.Cut == "fade" ? s.At - E * 1.2 : s.At;
                s.Goes = next == null ? s.At + s.Length + 1 : next.Cut == "up" || next.Cut == "side" ? next.At + E * 0.8 : next.Cut == "fade" ? next.At + 0.02 : s.At + s.Length;
                if (c == null) continue;
                c.Start = s.At;
                c.ShowFrom = s.Shows;
                c.ShowTo = s.Goes;
                c.Enter = s.Cut == "dip" ? "cut" : s.Cut;
                if (s.Cut == "dip") { c.FadeIn = 0.34; if (i > 0) job.Scenes[i - 1].Clip.FadeOut = 0.32; }
            }
            job.Plan.Total = job.Seconds = t;
        }

        void Open(ToolContext ctx, FilmJob job, ReelPage page, out List<object> asked)
        {
            MediaPlan plan = job.Plan;
            asked = new List<object>();
            List<object> found = page.Get("Film.open()") as List<object> ?? new List<object>(), metas = new List<object>(), lasts = new List<object>();
            long size = 0;
            plan.Insets.Clear();
            for (int k = 0; k < found.Count; k++)
            {
                object o = found[k];
                Inset n = new Inset { K = k, Scene = Json.Int(o, "scene"), From = Math.Max(0, Json.Num(o, "from")), Speed = Math.Max(0.1, Math.Min(16, Json.Num(o, "speed"))), Volume = Math.Max(0, Math.Min(3, Json.Num(o, "volume"))), Mute = Json.Bool(o, "muted") };
                object s = job.Times[n.Scene];
                double begins = Json.Num(s, "at"), lasts2 = Json.Num(s, "seconds");
                string where = "clip " + job.No(n.Scene) + " (" + job.File(n.Scene) + "): ", src = Json.Str(o, "src") ?? "";
                Uri u;
                if (!Uri.TryCreate(src, UriKind.Absolute, out u) || !u.IsFile || !File.Exists(u.LocalPath)) { job.Trouble.Add(where + "the recording " + Regex.Replace(src, @"^file:/+", "") + " is not on this PC"); metas.Add(null); lasts.Add(0); continue; }
                n.Path = u.LocalPath;
                n.Info = MediaInfo.Probe(n.Path);
                if (!n.Info.HasVideo) { job.Trouble.Add(where + Path.GetFileName(n.Path) + " has no picture"); metas.Add(null); lasts.Add(0); continue; }
                double left = Math.Max(0.05, n.Info.Seconds - n.From), to = Json.Num(o, "to"), secs = Json.Num(o, "seconds"), at = Math.Max(0, Json.Num(o, "at"));
                if (n.Info.Seconds > 0 && n.From >= n.Info.Seconds) job.Trouble.Add(where + Path.GetFileName(n.Path) + " is only " + MediaSheet.Stamp(n.Info.Seconds) + " long, so data-from=\"" + Sec(n.From) + "\" is past its end");
                n.Length = Math.Min(Math.Min(left, to > n.From ? to - n.From : left) / n.Speed, secs > 0 ? secs : 1e9);
                n.At = begins + at;
                n.Length = Math.Min(n.Length, Math.Max(0.05, begins + lasts2 - n.At));
                n.Shows = Json.Num(s, "from");
                n.Goes = Json.Num(s, "to");
                double most = Math.Max(plan.Width, plan.Height), q = Math.Min(1, most / Math.Max(n.Info.ShownWidth, n.Info.ShownHeight));
                n.W = Math.Max(2, (int)Math.Round(n.Info.ShownWidth * q) & ~1);
                n.H = Math.Max(2, (int)Math.Round(n.Info.ShownHeight * q) & ~1);
                long need = (long)n.W * n.H * 4;
                n.Offset = -1;
                foreach (Inset b in plan.Insets) if (n.Offset < 0 && b.Goes < n.Shows && (long)b.W * b.H * 4 >= need && !plan.Insets.Exists(delegate(Inset x) { return x != b && x.Offset == b.Offset && x.Goes >= n.Shows; })) n.Offset = b.Offset;
                if (n.Offset < 0) { n.Offset = size; size += need; }
                plan.Insets.Add(n);
                metas.Add(Json.O("w", n.W, "h", n.H, "seconds", n.Info.Seconds));
                lasts.Add(n.Length);
            }
            if (job.Trouble.Count > 0) return;
            if (size > 0) page.Share(size);
            object info = page.Get("Film.begin(" + Json.Write(metas) + ")");
            page.Get("Film.last(" + Json.Write(lasts) + ")");
            asked = Json.List(info, "sounds") ?? asked;
            foreach (object o in Json.List(info, "trouble") ?? new List<object>())
            {
                int i = Json.Int(o, "scene");
                foreach (object w in Json.List(o, "what") ?? new List<object>()) job.Trouble.Add("clip " + job.No(i) + " (" + job.File(i) + "): " + w);
            }
        }

        static void Waits(ToolContext ctx, FilmJob job)
        {
            if (job.Shorter) return;
            List<string> l = new List<string>();
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Scene s = job.Scenes[i];
                List<MediaPlan.Clip> parts = s.Under ?? (s.Clip != null && s.Clip.Kind == "video" ? new List<MediaPlan.Clip> { s.Clip } : null);
                if (parts == null || s.Voice != null || s.Under == null && s.Joined || parts[0].Mute || !parts[0].Info.HasAudio) continue;
                foreach (MediaPlan.Clip c in parts)
                {
                    double stop = c.From + c.Length * c.Speed, last = c.From;
                    Heard h = Heard.Known(c.Path);
                    if (h == null || !h.Speaks(c.From, stop)) continue;
                    List<SaidWord> words = h.Words(c.From, stop);
                    if (words.Count < 3) continue;
                    foreach (SaidWord w in words)
                    {
                        double a = s.At + c.Start + (last - c.From) / c.Speed, gap = (w.From - last) / c.Speed;
                        if (gap > 0.95 && !job.Scenes.Exists(delegate(Scene k) { return k.Joined && k.Clip != null && k.Clip.Path != c.Path && k.At < a + gap * 0.5 && k.At + k.Length > a + gap * 0.5; })) l.Add(s.No + " " + gap.ToString("0.0", CultureInfo.InvariantCulture) + " s at " + Clock(a));
                        last = Math.Max(last, w.To);
                    }
                }
            }
            if (l.Count > 0) job.Faults.Add("nobody speaks in these pauses: clip " + Some(l) + ". cut_pauses: true takes them out, or lay another picture over them");
        }

        static double Noted(object o) { List<object> l = o as List<object>; return l == null || l.Count == 0 ? 0 : Convert.ToDouble(l[0], CultureInfo.InvariantCulture); }

        static void Late(FilmJob job, ReelPage page, List<object> others)
        {
            List<object> all = new List<object>(page.Get("Film.trouble()") as List<object> ?? new List<object>());
            all.AddRange(others);
            foreach (object o in all)
            {
                int i = Json.Int(o, "scene");
                foreach (object w in Json.List(o, "what") ?? new List<object>())
                {
                    string s = "clip " + job.No(i) + " (" + job.File(i) + "): " + w;
                    if (!job.Faults.Contains(s)) job.Faults.Add(s);
                }
            }
        }

        string Staged(ToolContext ctx, FilmJob job, BrowserPane pane, Func<ReelPage, List<object>, string> work)
        {
            return MediaThread.Run<string>(delegate
            {
                if (pane == null) return work(null, new List<object>());
                return pane.Reel(job.Html, job.Plan.Width, job.Plan.Height, ctx.Ct, delegate(ReelPage page)
                {
                    List<object> asked;
                    Open(ctx, job, page, out asked);
                    return job.Trouble.Count > 0 ? null : work(page, asked);
                });
            }, job.Stop);
        }

        static List<Thread> More(ToolContext ctx, FilmJob job, int count, Action<ReelPage> work)
        {
            List<Thread> l = new List<Thread>();
            BrowserPane mine = ctx.Browser as BrowserPane;
            for (int i = 0; i < count && mine != null && job.Plan.Insets.Count == 0; i++)
            {
                Thread t = new Thread(delegate()
                {
                    BrowserPane own = null;
                    try
                    {
                        own = mine.Studio;
                        if (own == null) return;
                        MediaThread.Run<string>(delegate
                        {
                            return own.Reel(job.Html, job.Plan.Width, job.Plan.Height, ctx.Ct, delegate(ReelPage p)
                            {
                                p.Get("Film.open()");
                                p.Get("Film.begin([])");
                                p.Get("Film.last([])");
                                work(p);
                                return null;
                            });
                        }, job.Stop);
                    }
                    catch (Exception) { }
                    finally { if (own != null) own.Retire(); }
                });
                t.IsBackground = true;
                t.Start();
                l.Add(t);
            }
            return l;
        }

        static List<Bitmap> Stills(string file, List<double> times, Func<bool> stop)
        {
            Bitmap[] got = new Bitmap[times.Count];
            double end = MediaThread.Run<double>(delegate { return Math.Max(0, MediaInfo.Probe(file).Seconds - 0.1); }, stop);
            int next = -1;
            ThreadStart work = delegate
            {
                try
                {
                    MediaThread.Run<bool>(delegate
                    {
                        for (int i = Interlocked.Increment(ref next); i < times.Count && !stop(); i = Interlocked.Increment(ref next))
                        {
                            double t = Math.Min(times[i], end);
                            using (VideoSource v = new VideoSource(file, t, 0)) { Bitmap f = v.At(t); if (f != null) got[i] = Upright(f, 0, 640); }
                        }
                        return true;
                    }, stop);
                }
                catch (MediaException) { }
            };
            List<Thread> hands = new List<Thread>();
            for (int i = 1; i < Math.Min(4, Math.Min(Environment.ProcessorCount, times.Count)); i++) { Thread t = new Thread(work); t.IsBackground = true; t.Start(); hands.Add(t); }
            work();
            foreach (Thread t in hands) t.Join();
            return new List<Bitmap>(Array.FindAll(got, delegate(Bitmap b) { return b != null; }));
        }

        static int Spare(int most) { return Math.Max(0, Math.Min(most, Environment.ProcessorCount / 4)); }

        static string Alike(FilmJob job)
        {
            StringBuilder sb = new StringBuilder(File.ReadAllText(job.Html).Replace(Path.GetFileName(job.Temp), ""));
            foreach (Scene s in job.Scenes)
            {
                MediaPlan.Clip c = s.Clip;
                sb.Append('|').Append(Sec(s.At)).Append(' ').Append(Sec(s.Length)).Append(' ').Append(s.Cut);
                if (c != null) sb.Append(' ').Append(c.Path).Append(' ').Append(Sec(c.From)).Append(' ').Append(Sec(c.Speed)).Append(' ').Append(Sec(c.Turn));
            }
            using (SHA256 h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
        }

        static string Clock(double t) { return MediaSheet.Stamp(t); }

        static string Lines(FilmJob job)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Scene s = job.Scenes[i];
                if (s.Joined) continue;
                double stop = s.At + s.Length;
                List<string> over = new List<string>();
                for (int k = i; k < job.Scenes.Count && (k == i || job.Scenes[k].Joined); k++)
                {
                    Scene p = job.Scenes[k];
                    stop = p.At + p.Length;
                    if (s.Under == null || p.Clip != null && p.Clip.Path == s.Under[0].Path) continue;
                    double begins = p.At;
                    while (k + 1 < job.Scenes.Count && job.Scenes[k + 1].Joined && p.Clip != null && job.Scenes[k + 1].Clip != null && job.Scenes[k + 1].Clip.Path == p.Clip.Path) { k++; stop = job.Scenes[k].At + job.Scenes[k].Length; }
                    over.Add((p.Name.Length > 0 ? p.Name : p.Kind) + " over it from " + Clock(begins) + " to " + Clock(stop));
                }
                foreach (Layer l in job.Layers) if (l.First == s) over.Add(Path.GetFileName(l.Page) + " on top" + (l.At > 0 || l.Length > 0 && l.Length < stop - s.At - 0.1 ? " from " + Clock(s.At + l.At) + " to " + Clock(l.Length > 0 ? s.At + l.At + l.Length : stop) : ""));
                sb.Append(s.No).Append(". ").Append(Clock(s.At)).Append(" to ").Append(Clock(stop)).Append(' ').Append(s.Under != null ? Path.GetFileName(s.Under[0].Path) + " " + Ranged(s.Under) : s.Clip != null && s.Clip.Kind == "video" ? s.Clip.Label : s.Name.Length > 0 ? s.Name : job.Plan.AudioOnly ? "spoken" : s.Kind);
                if (s.Clip == null && s.Kind != "page") sb.Append(" (").Append(job.Plan.AudioOnly ? "\"" + OfficeXml.Short(Narrator.Bare(s.Say), 50) + "\"" : s.Kind).Append(')');
                if (s.Under != null && s.Under.Count > 0)
                {
                    MediaPlan.Clip still = s.Under[s.Under.Count - 1];
                    int cut = s.Under.Count - (still.Speed < 0.001 ? 1 : 0);
                    if (cut > 1) sb.Append(", ").Append(cut).Append(" pieces without the pauses");
                    if (still.Speed < 0.001) sb.Append(", then its last picture stands still for ").Append(still.Length.ToString("0.0", CultureInfo.InvariantCulture)).Append(" s");
                }
                foreach (string o in over) sb.Append(", ").Append(o);
                if (s.Aimed != null) sb.Append(", ").Append(s.Aimed).Append(" (focus moves it, follow stays with one thing, fit: blur or contain shows the whole width)");
                if (s.Cut != "cut" && i > 0) sb.Append(", comes in with ").Append(s.Cut);
                if (s.Voice != null) sb.Append(", voice ").Append(s.Voice.Seconds.ToString("0.0", CultureInfo.InvariantCulture)).Append(" s");
                sb.Append('\n');
            }
            return sb.ToString();
        }

        static Bitmap Moment(FilmJob job, ReelPage page, MediaRender.Composer comp, InsetFeed feed, double t)
        {
            Bitmap shown = null;
            if (page != null)
            {
                byte[] data;
                bool hole = job.Plan.Clips.Exists(delegate(MediaPlan.Clip c) { return t >= c.ShowFrom - 1e-6 && t < c.ShowTo - 1e-6; });
                string frames = feed == null ? "" : feed.At(t), err = null;
                data = null;
                for (int tries = 0; tries < 3 && data == null; tries++)
                {
                    if (tries > 0) Thread.Sleep(300 * tries);
                    err = page.Shoot("Film.look(" + Sec(t) + (frames.Length > 0 ? "," + frames : "") + ")", hole, out data);
                }
                if (data == null) throw new MediaException("the scenes could not be filmed: " + err);
                shown = FilmReel.Read(data);
                if (!hole) return shown;
            }
            using (shown) return new Bitmap(comp.Over(t, shown));
        }

        static Bitmap Contact(List<Bitmap> shots, List<string> names, bool upright, int from, int count)
        {
            int cols = upright ? 6 : 3, gap = 8, head = 24, cw = upright ? 252 : 512, rows = (count + cols - 1) / cols, ch = 0;
            for (int i = from; i < from + count; i++) ch = Math.Max(ch, (int)Math.Round(cw * (double)shots[i].Height / shots[i].Width));
            Bitmap b = new Bitmap(cols * (cw + gap) + gap, rows * (ch + head + gap) + gap, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            using (Font font = new Font(MinGent.Captions.Family(false), 13, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush ink = new SolidBrush(Color.FromArgb(230, 232, 236)))
            {
                g.Clear(Color.FromArgb(24, 26, 30));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                for (int i = 0; i < count; i++)
                {
                    int x = gap + i % cols * (cw + gap), y = gap + i / cols * (ch + head + gap), h = (int)Math.Round(cw * (double)shots[from + i].Height / shots[from + i].Width);
                    g.DrawString(names[from + i], font, ink, x, y + 3);
                    g.DrawImage(shots[from + i], new Rectangle(x, y + head, cw, h));
                }
            }
            return b;
        }

        List<ImageData> Sheets(ToolContext ctx, FilmJob job, List<Bitmap> shots, List<string> names)
        {
            List<string> files = new List<string>();
            int per = job.Upright ? 18 : 12;
            for (int i = 0; i < shots.Count && files.Count < 3; i += per)
                using (Bitmap b = Contact(shots, names, job.Upright, i, Math.Min(per, shots.Count - i))) { string f = Temp("film"); b.Save(f, ImageFormat.Png); files.Add(f); }
            return Show(ctx, files, 3);
        }

        void Times(FilmJob job, List<double> times, List<string> names, int most)
        {
            List<double[]> spans = new List<double[]>();
            double all = 0;
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Scene s = job.Scenes[i];
                bool cover = s.Joined && (s.Clip == null || s.Clip.Path != job.Scenes[i - 1].Clip.Path && s.Quiet);
                if (s.Joined && !cover) continue;
                double stop = s.At + s.Length;
                if (!cover) for (int k = i + 1; k < job.Scenes.Count && job.Scenes[k].Joined; k++) stop = job.Scenes[k].At + job.Scenes[k].Length;
                bool plain = s.Clip != null && !s.J.ContainsKey("text");
                spans.Add(new[] { s.No, s.At, stop, cover ? 1 : plain ? 2 : 3, s.Cut != "cut" ? 0.25 : 0 });
                all += stop - s.At;
            }
            double want = 0;
            foreach (double[] x in spans) want += x[3];
            int skip = Math.Max(1, (int)Math.Ceiling(spans.Count / (double)most));
            double less = Math.Min(1, most / Math.Max(1, want)), every = Math.Max(4, all / Math.Max(1, most - want));
            for (int k = 0; k < spans.Count; k += skip)
            {
                double[] x = spans[k];
                double len = x[2] - x[1];
                int n = Math.Max(1, less < 1 ? (int)Math.Floor(x[3] * less + 0.01) : (int)Math.Max(x[3], x[3] > 1 ? Math.Floor(len / every) + 1 : 1));
                double first = x[1] + Math.Min(0.3, len * 0.12) + x[4], last = x[2] - Math.Min(0.4, len * 0.12);
                for (int i = 0; i < n && times.Count < most + 4; i++) { double t = n == 1 ? x[1] + len / 2 : n == 2 && x[3] == 2 ? i == 0 ? first : x[1] + len * 0.6 : first + (last - first) * i / (n - 1); times.Add(t); names.Add(x[0] + "   " + Clock(t)); }
            }
            double[] keys = times.ToArray();
            string[] said = names.ToArray();
            Array.Sort(keys, said);
            times.Clear(); names.Clear();
            times.AddRange(keys); names.AddRange(said);
        }

        static List<WordLine> Worded(FilmJob job)
        {
            List<WordLine> l = new List<WordLine>();
            foreach (Line x in job.Read) if (Regex.IsMatch(x.Text, @"\p{L}{2}") && !(x.Scene < job.Scenes.Count && job.Scenes[x.Scene].Script != null)) l.Add(new WordLine(x.Text.Split(' ').Length < 10 ? "heading" : "text", x.Text));
            foreach (Scene s in job.Scenes)
                if (s.Voice != null) foreach (string part in s.Say.Split('\n')) if (part.Trim().Length > 0) l.Add(new WordLine("voice", part.Trim()));
            return l;
        }

        ToolOutcome Board(ToolContext ctx, FilmJob job, BrowserPane pane, Dictionary<string, object> a)
        {
            MediaPlan plan = job.Plan;
            List<Bitmap> shots = new List<Bitmap>();
            List<string> names = new List<string>();
            List<double> times = new List<double>();
            Times(job, times, names, 24);
            try
            {
                job.Phase("Drawing the storyboard");
                string err = Staged(ctx, job, pane, delegate(ReelPage page, List<object> asked)
                {
                    Dictionary<string, Blot> blots = new Dictionary<string, Blot>();
                    Dictionary<int, Ground> grounds = new Dictionary<int, Ground>();
                    Bitmap[] got = new Bitmap[times.Count];
                    int next = -1;
                    Action<ReelPage, bool> take = delegate(ReelPage p, bool main)
                    {
                        using (MediaRender.Composer comp = new MediaRender.Composer(plan))
                        using (InsetFeed feed = plan.Insets.Count == 0 ? null : new InsetFeed(plan.Insets, p))
                        {
                            double t = 0;
                            for (int i = Interlocked.Increment(ref next); i < times.Count && !job.Stop(); i = Interlocked.Increment(ref next))
                            {
                                for (; p != null && t < times[i]; t += 0.2) p.Get((main ? "Film.look(" : "Film.seek(") + Sec(t) + ")");
                                Bitmap b = Moment(job, p, comp, feed, times[i]);
                                if (p != null && Settled(job, times[i])) Look(job, p, comp, feed, times[i], b, blots, grounds);
                                got[i] = b;
                            }
                            if (!main || p == null) return;
                            for (; t < plan.Total - 0.05 && !job.Stop(); t += 0.2) p.Get("Film.look(" + Sec(t) + ")");
                            Blank(job, p, comp, feed);
                        }
                    };
                    List<Thread> more = page == null || times.Count < 6 ? new List<Thread>() : More(ctx, job, Spare(2), delegate(ReelPage p) { take(p, false); });
                    try { take(page, true); }
                    finally { foreach (Thread x in more) x.Join(); }
                    if (job.Stop()) { foreach (Bitmap b in got) if (b != null) b.Dispose(); return "Stopped."; }
                    if (Array.Exists(got, delegate(Bitmap b) { return b == null; }))
                        using (MediaRender.Composer comp = new MediaRender.Composer(plan))
                            for (int i = 0; i < got.Length; i++) if (got[i] == null) got[i] = Moment(job, page, comp, null, times[i]);
                    shots.AddRange(got);
                    if (page != null) { Measure(job, page.Get("Film.notes") as List<object>, null); Saw(job, blots, page.Get("Film.signs()") as List<object>, grounds); Slides(job, grounds); Stands(job, page); Stays(job, page, shots, times); Unreal(job); Late(job, page, new List<object>()); }
                    return null;
                });
                if (job.Trouble.Count > 0) return Wrong(job);
                if (err != null) return ToolOutcome.Fail(err);
                List<ImageData> pictures = Sheets(ctx, job, shots, names);
                Joined(job);
                Stands(job);
                Hollow(job);
                Dwells(job);
                Missed(ctx, job);
                Card(job, shots);
                if (!Whole(job)) Lasts(ctx, job);
                bool whole = Whole(job);
                if (!whole) Waits(ctx, job);
                foreach (string x in job.Flash) if (!job.Faults.Contains(x)) job.Faults.Add(x);
                string known = job.Final.ToLowerInvariant();
                if (job.Left.Count > 0) ctx.Session.FilmLeft[known] = job.Left; else ctx.Session.FilmLeft.Remove(known);
                if (!job.Weak && job.Left.Count == 0) ctx.Session.FilmWeak.Remove(known); else if (!ctx.Session.FilmWeak.ContainsKey(known)) ctx.Session.FilmWeak[known] = 0;
                string story = Lines(job), told = "Storyboard of " + Path.GetFileName(job.Final) + ", nothing is filmed yet: " + Clock(plan.Total) + ", " + plan.Width + "x" + plan.Height + ".\n" + story + (job.Notes.Count > 0 ? string.Join("\n", job.Notes.ToArray()) + "\n" : "") + FlatCheck.Faults(job.Faults);
                string look = "film:" + job.Final.ToLowerInvariant(), edit = "";
                List<WordLine> words = Worded(job);
                Thread reader = new Thread(delegate() { try { edit = Wording.Edit(ctx, "film", words); } catch (Exception) { edit = ""; } });
                reader.IsBackground = true;
                reader.Start();
                told += Wording.Note(Wording.Signs(words, ctx));
                if (!whole && pictures.Count > 0 && !Piece(ctx, job) && SecondLook.Wanted(ctx, look))
                {
                    told += SecondLook.See(ctx, look, "the film", SecondLook.Critic("video"), SecondLook.CriticAsk("video"), "The storyboard of a film: for each clip its first moment, its middle and its end, with the time. Length " + Clock(plan.Total) + ".\n" + story + FlatCheck.Faults(job.Faults) + (string.IsNullOrEmpty(ctx.Session.FilmPlan) ? "" : "\nThe plan it comes from, which the maker was free to change:\n" + OfficeXml.Short(ctx.Session.FilmPlan, 2600)), pictures, pictures[0]);
                }
                while (!reader.Join(200)) if (job.Stop()) return ToolOutcome.Fail("Stopped.");
                told += edit;
                ToolOutcome o = ToolOutcome.Ok(told.TrimEnd() + "\n\nChange the pages or clips that need it. Then send only output, draft: false and what is different in the call; the rest is kept." + (whole ? "" : FilmGuide.Late(ctx)), "drew a storyboard");
                if (ctx.Cfg.Vision) o.Images = pictures;
                return o;
            }
            finally { foreach (Bitmap b in shots) b.Dispose(); }
        }

        static string Made(FilmJob job)
        {
            StringBuilder sb = new StringBuilder(job.Final.ToLowerInvariant());
            foreach (Scene s in job.Scenes)
                foreach (string p in new[] { s.Page, s.Top }) if (p != null && File.Exists(p)) sb.Append('|').Append(p).Append(File.GetLastWriteTimeUtc(p).Ticks);
            return sb.ToString();
        }

        ToolOutcome Shoot(ToolContext ctx, FilmJob job, BrowserPane pane)
        {
            MediaPlan plan = job.Plan;
            ToolOutcome fail;
            if (Output(ctx, job.Final, null, out fail) == null) return fail;
            List<Bitmap> shots = new List<Bitmap>();
            List<string> names = new List<string>();
            double loud = -100;
            bool whole = false;
            string weak = null, known = job.Final.ToLowerInvariant();
            int pushed;
            try
            {
                string err = Staged(ctx, job, pane, delegate(ReelPage page, List<object> asked)
                {
                    if (page != null && ctx.Session.FilmWeak.TryGetValue(known, out pushed) && pushed < 2)
                    {
                        job.Phase("Looking at the scenes again");
                        List<string> left;
                        ctx.Session.FilmLeft.TryGetValue(known, out left);
                        using (MediaRender.Composer comp = new MediaRender.Composer(plan))
                        using (InsetFeed feed = plan.Insets.Count == 0 ? null : new InsetFeed(plan.Insets, page)) weak = StillWeak(job, page, comp, feed, left, ref pushed);
                        if (weak != null) { ctx.Session.FilmWeak[known] = pushed; return null; }
                        if (!job.Stop()) ctx.Session.FilmWeak.Remove(known);
                    }
                    Score(ctx, job, asked);
                    if (job.Trouble.Count > 0) return null;
                    FilmReel reel = null;
                    List<Thread> more = new List<Thread>();
                    string how = null;
                    try
                    {
                        if (page != null)
                        {
                            long frames = (long)Math.Ceiling(plan.Total * plan.FpsNum / plan.FpsDen - 1e-6);
                            how = page.Get("Film.plan(" + Sec(plan.FpsNum / (double)plan.FpsDen) + "," + frames + ")") as string;
                            if (string.IsNullOrEmpty(how)) return "the film could not be planned";
                            Still(job, how);
                            List<double[]> spans = new List<double[]>();
                            foreach (object place in job.Times) spans.Add(new[] { Json.Num(place, "from"), Json.Num(place, "to") });
                            reel = plan.Reel = new FilmReel(page, how, plan.FpsNum / (double)plan.FpsDen, ctx.Ct, plan.Insets, spans);
                            FilmReel all = reel;
                            reel.Start();
                            more = More(ctx, job, Math.Min(Spare(2), reel.Shares - 1), delegate(ReelPage p) { all.Work(p, false); });
                        }
                        if (page == null && Straight(job)) { whole = true; if (job.Notes.RemoveAll(delegate(string n) { return n.StartsWith("HDR", StringComparison.Ordinal); }) > 0) job.Notes.Add("It is still an HDR video, like the recording."); return null; }
                        bool fits = job.Most > 0 && page == null && !job.Gif && !plan.Output.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
                        if (fits) Fit(plan, job.Most, plan.Tracks.Count + plan.Sounds.Count > 0 || plan.Music != null);
                        Within(plan, fits ? job.Most : 0, job.Stop, job.Phase);
                        loud = plan.Loud;
                        if (page != null)
                        {
                            Dictionary<string, Blot> blots = new Dictionary<string, Blot>();
                            reel.Rest();
                            List<object> notes = page.Get("Film.notes") as List<object> ?? new List<object>();
                            notes.AddRange(reel.Notes);
                            notes.Sort(delegate(object x, object y) { return Noted(x).CompareTo(Noted(y)); });
                            string was;
                            bool seenIt = job.Html != null && ctx.Session.FilmSeen.TryGetValue(known, out was) && was == Alike(job);
                            if (!seenIt) job.Phase("Checking the film");
                            if (!seenIt) using (MediaRender.Composer comp = new MediaRender.Composer(plan))
                            using (InsetFeed feed = plan.Insets.Count == 0 ? null : new InsetFeed(plan.Insets, page))
                            {
                                List<double> moments = new List<double>();
                                Times(job, moments, new List<string>(), 12);
                                foreach (double t in moments)
                                {
                                    if (!Settled(job, t)) continue;
                                    if (job.Stop()) return "Stopped.";
                                    using (Bitmap seen = Moment(job, page, comp, feed, t)) Look(job, page, comp, feed, t, seen, blots, null);
                                }
                            }
                            Measure(job, notes, how);
                            Saw(job, blots, null, new Dictionary<int, Ground>());
                            Late(job, page, reel.Trouble);
                        }
                    }
                    finally { if (reel != null) reel.Close(); plan.Reel = null; foreach (Thread x in more) x.Join(); }
                    return null;
                });
                if (job.Trouble.Count > 0) return Wrong(job);
                if (err != null) return ToolOutcome.Fail(err);
                if (job.Left.Count > 0) { ctx.Session.FilmLeft[known] = job.Left; if (!ctx.Session.FilmWeak.ContainsKey(known)) ctx.Session.FilmWeak[known] = 1; } else if (weak == null) ctx.Session.FilmLeft.Remove(known);
                if (weak != null) return ToolOutcome.Fail("Not filmed yet, because this is still there:\n- " + weak + "\nPut this right and send the call again. If the user asked for exactly this, send it again as it is.");
                if (job.Gif || job.Most > 0 && !plan.AudioOnly) MediaThread.Run<bool>(delegate { if (job.Gif) Looped(job); else Smaller(job); return true; }, job.Stop);
                List<double> times = new List<double>();
                if (!plan.AudioOnly && ctx.Cfg.Vision)
                {
                    Times(job, times, names, 12);
                    if (job.Gif)
                        using (FileStream f = File.OpenRead(job.Final))
                        using (Image g = Image.FromStream(f))
                            foreach (double t in times)
                            {
                                g.SelectActiveFrame(FrameDimension.Time, Math.Min(g.GetFrameCount(FrameDimension.Time) - 1, (int)(t * 100 / job.Tick)));
                                using (Bitmap one = new Bitmap(g)) shots.Add(Upright(one, 0, 640));
                            }
                    else shots.AddRange(Stills(plan.Output, times, job.Stop));
                }
                if (job.Aside) Beside(job);
                StringBuilder sb = new StringBuilder("Saved " + Rel(ctx, job.Final) + ": " + Clock(plan.Total));
                if (!plan.AudioOnly) sb.Append(", ").Append(job.Gif ? job.GifWidth : plan.Width).Append('x').Append(job.Gif ? job.GifHeight : plan.Height).Append(" at ").Append(Math.Round(job.Gif ? 100.0 / job.Tick : (double)plan.FpsNum / plan.FpsDen, 2).ToString(CultureInfo.InvariantCulture)).Append(" fps");
                sb.Append(", ").Append((new FileInfo(job.Final).Length / 1e6).ToString("0.0", CultureInfo.InvariantCulture)).Append(" MB");
                if (job.Most > 0) sb.Append(" (").Append(job.Most.ToString("0.##", CultureInfo.InvariantCulture)).Append(" allowed)");
                if (whole) sb.Append(", cut without encoding anything again, so picture and sound are exactly the recording's");
                else if (double.IsNaN(loud)) sb.Append(", the sound as it was recorded");
                else if (!job.Gif) sb.Append(loud < -60 ? ", no sound" : ", loudness " + loud.ToString("0", CultureInfo.InvariantCulture) + " LUFS" + (plan.Raw ? ", as it was recorded" : ""));
                sb.Append(".\n").Append(Lines(job));
                Hollow(job);
                Card(job, shots);
                foreach (string x in job.Flash) if (!job.Faults.Contains(x)) job.Faults.Add(x);
                foreach (string n in job.Notes) sb.Append(n).Append('\n');
                if (job.Credits.Count > 0) sb.Append("Credit to name where the film is shown: ").Append(string.Join("; ", job.Credits.ToArray())).Append(".\n");
                sb.Append(FlatCheck.Faults(job.Faults));
                ToolOutcome o = ToolOutcome.Ok(sb.ToString().TrimEnd(), "made " + Path.GetFileName(job.Final));
                o.Paths = new List<string> { job.Final };
                ctx.Session.FilmBoards.Remove(job.Final);
                foreach (Scene s in job.Scenes)
                {
                    if (s.Clip != null) ctx.Changes.Used(s.Clip.Path);
                    foreach (MediaPlan.Clip c in s.Under ?? new List<MediaPlan.Clip>()) ctx.Changes.Used(c.Path);
                }
                if (job.Music != null) ctx.Changes.Used(job.Music.Path);
                foreach (FilmSound s in job.Effects) ctx.Changes.Used(s.Path);
                if (shots.Count > 0) { o.Images = Sheets(ctx, job, shots, names.GetRange(0, shots.Count)); o.Text += "\nThe pictures are from the saved file, read back from the disk."; }
                return o;
            }
            finally { foreach (Bitmap b in shots) b.Dispose(); }
        }

        static void Beside(FilmJob job)
        {
            List<MediaPlan.Caption> l = new List<MediaPlan.Caption>();
            foreach (Scene s in job.Scenes)
                foreach (object o in Json.List(s.J, "captions") ?? new List<object>()) l.Add(new MediaPlan.Caption { From = s.At + Json.Num(o, "from"), To = s.Under != null ? s.At + Json.Num(o, "to") : Math.Min(s.At + s.Length, s.At + Json.Num(o, "to")), Text = Json.Str(o, "text") ?? "" });
            foreach (object o in job.Captions) l.Add(new MediaPlan.Caption { From = Json.Num(o, "from"), To = Json.Num(o, "to"), Text = Json.Str(o, "text") ?? "" });
            if (l.Count == 0) return;
            string file = Path.ChangeExtension(job.Final, ".srt");
            File.WriteAllText(file, Narrator.Srt(l), new UTF8Encoding(true));
            job.Notes.Add("Captions are in " + Path.GetFileName(file) + ", for YouTube and players that load them.");
        }
    }
}
